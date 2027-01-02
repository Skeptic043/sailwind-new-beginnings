using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    // GoPointer resolves the button on the hit collider, which is the native
    // "bg+trigger" child. This component is attached there, not to the visual root.
    internal sealed class MenuUiButton : GoPointerButton
    {
        private static readonly FieldInfo OutlineField = AccessTools.Field(typeof(GoPointerButton), "outline");
        internal Action Clicked;
        internal Action<RaycastHit> Hit;
        internal float TextScaleOverride;

        public override void Start()
        {
            // The source button may already have its runtime outline when cloned.
            // GoPointerButton.UpdateColor reads its private outline field, so reuse
            // that component and initialize this instance's field explicitly.
            var existing = GetComponent("Outline");
            if (existing == null) base.Start();
            else OutlineField?.SetValue(this, existing);
        }

        public override void OnActivateHit(RaycastHit hit)
        {
            if (!unclickable) Hit?.Invoke(hit);
        }

        public override void OnActivate()
        {
            if (!unclickable) Clicked?.Invoke();
        }
    }

    internal sealed class MenuUi : MonoBehaviour
    {
        private static readonly FieldInfo ChoiceUiField = AccessTools.Field(typeof(StartMenu), "chooseIslandUI");
        private static readonly FieldInfo LogoField = AccessTools.Field(typeof(StartMenu), "logo");
        private static readonly FieldInfo LogoSmallScaleField = AccessTools.Field(typeof(StartMenu), "logoSmallScale");
        private static readonly FieldInfo LogoSmallPosField = AccessTools.Field(typeof(StartMenu), "logoSmallPos");
        private StartMenu menu;
        private SelectionSettings settings;
        private Func<SelectionOverrides> overrides;
        private IndividualExclusions individualExclusions;
        private IndividualExclusions editorDraft;
        private Plugin reloadSource;
        private Action changed;
        private SelectionCatalog catalog;
        private GameObject buttonTemplate;
        private TextMesh titleTemplate;
        private TextMesh buttonFont;
        private Transform panel;
        private Transform confirm;
        private Transform back;
        private StartMenuButton nativeConfirm;
        private bool continueAvailable = true;
        private bool catalogUnavailable;
        private string catalogUnavailableReason;
        private const string CatalogUnavailableReason = "No New Beginnings start is available.";
        private bool catalogFaultLogged;
        private TextMesh portValue;
        private GameObject portValuePanel;
        private TextMesh boatValue;
        private TextMesh status;
        private MenuUiButton randomPort;
        private MenuUiButton shipyardPortsOnly;
        private MenuUiButton noShipyardPorts;
        private MenuUiButton useShipyardBerth;
        private MenuUiButton startingShipyard;
        private MenuUiButton itemsOnBoat;
        private MenuUiButton secretIslands;
        private MenuUiButton includeModPorts;
        private MenuUiButton randomBoat;
        private MenuUiButton portPrevious;
        private MenuUiButton portNext;
        private MenuUiButton boatPrevious;
        private MenuUiButton boatNext;
        private MenuUiButton[] portPools;
        private MenuUiButton[] boatSizes;
        private MenuUiButton portExclusions;
        private MenuUiButton boatExclusions;
        private readonly List<GameObject> mainControls = new List<GameObject>();
        private GameObject editorRoot;
        private TextMesh editorTitle;
        private TextMesh editorSummary;
        private MenuUiButton editorIslands;
        private MenuUiButton editorBoats;
        private MenuUiButton[] editorRows;
        private MenuUiButton editorPrevious;
        private MenuUiButton editorNext;
        private MenuUiButton editorClear;
        private StartingOptionsUi startingOptions;
        private ProfilesUi profiles;
        private MenuUiButton scenariosButton;
        private MenuUiButton menuSwitchButton;
        private MenuUiButton nativeScenarios;
        private MenuUiButton nativeSwitch;
        private GameObject pickerRoot;
        private TextMesh pickerName;
        private TextMesh pickerDescription;
        private MenuUiButton chooseScenario;
        private bool picking;
        private bool pickerFromNative;
        private bool? lastReplaceSetting;
        // Toward the camera from Sailwind's parchment, in this panel's local Z.
        private float frontSign = -1f;
        internal float FrontSign => frontSign;
        private float textDepth;
        private float parchmentDepth;
        private bool logoSaved;
        private bool logoCompactApplied;
        private Vector3 origLogoSmallScale;
        private Vector3 origLogoSmallPos;
        private const float CompactLogoScale = 0.65f;
        private const float CompactLogoRaiseY = 0.17f;
        private static int pickerIndex;
        private bool EditingAny => editing || picking || startingOptions != null && startingOptions.IsOpen ||
            profiles != null && profiles.IsOpen;
        private bool editing;
        private bool editingBoats;
        private bool confirmWasActive;
        private bool backWasActive;
        private bool titleWasActive;
        private int editorPage;
        private bool built;
        private NativeMenuState nativeMenu;
        // Null until first applied; then whether this panel currently replaces Sailwind's.
        private bool? replacing;
        private bool seasLayout;
        private float nextDiscoveryRefresh;
        private int registrationRevision = -1;
        internal const float StartingOptionsOffsetY = .35f;
        private const float VerticalOffset = 1.15f;
        private const float SeasMenuOffsetX = 1.12f;
        private const float StandaloneMenuOffsetX = .18f;
        private const float SeasContentWidth = .90f;
        private const int EditorRowsPerPage = 4;

        // Secret islands are controlled separately from the geographic pools.
        private static readonly PortPool[] PoolOrder =
            { PortPool.AlAnkh, PortPool.Emerald, PortPool.Aestrin,
              PortPool.FireFishLagoon, PortPool.SmallIslands };
        private static readonly BoatSize[] SizeOrder =
            { BoatSize.Small, BoatSize.Medium, BoatSize.Large };
        private static readonly string[] PoolLabels =
            { "Al'Ankh", "Emerald", "Aestrin", "FFL", "Small Islands" };
        private static readonly Color Ink = new Color(.06f, .035f, .02f, 1f);
        private static readonly Color MutedInk = new Color(.30f, .23f, .19f, 1f);
        private static readonly Color WarningInk = new Color(.30f, .055f, .025f, 1f);

        // Call from a StartMenu.Awake postfix ordered after Scrambled Seas' UI
        // postfix. RefreshCatalog may also be called when the menu is reopened.
        internal static MenuUi Attach(StartMenu startMenu, SelectionSettings current,
            Func<SelectionOverrides> currentOverrides, IndividualExclusions randomExclusions,
            Action onChanged)
        {
            var choice = startMenu != null ? ChoiceUiField?.GetValue(startMenu) as GameObject : null;
            if (choice == null || current == null)
                return null;
            // StartMenu.Start hides this panel with a 0.2-second fade, after
            // our Awake postfix has populated it. Conceal the whole panel now
            // so its controls cannot flash during the initial main-menu fade.
            // EnableIslandMenu later reactivates it for a chosen new game.
            choice.SetActive(false);
            var ui = choice.GetComponent<MenuUi>() ?? choice.AddComponent<MenuUi>();
            ui.Initialize(startMenu, current, currentOverrides, randomExclusions, onChanged);
            return ui;
        }

        private void Initialize(StartMenu startMenu, SelectionSettings current,
            Func<SelectionOverrides> currentOverrides, IndividualExclusions randomExclusions,
            Action onChanged)
        {
            menu = startMenu;
            settings = current;
            overrides = currentOverrides;
            individualExclusions = randomExclusions;
            changed = onChanged;
            seasLayout = ScrambledSeasIntegration.IsInstalled;
            if (!built)
            {
                var choiceRoot = (ChoiceUiField.GetValue(menu) as GameObject).transform;
                var confirm = choiceRoot.Find("button confirm");
                var title = choiceRoot.Find("text title");
                var confirmButton = confirm != null
                    ? confirm.GetComponentInChildren<StartMenuButton>(true) : null;
                if (confirm == null || title == null ||
                    confirmButton == null ||
                    title.GetComponent<TextMesh>() == null)
                    throw new InvalidOperationException("Sailwind's starting menu button/text templates were not found.");
                buttonTemplate = confirm.gameObject;
                nativeConfirm = confirmButton;
                titleTemplate = title.GetComponent<TextMesh>();
                buttonFont = confirm.Find("text")?.GetComponent<TextMesh>();
                if (buttonFont == null)
                    throw new InvalidOperationException("Sailwind's native button font was not found.");
                this.confirm = confirm;
                back = choiceRoot.Find("button back");
                panel = choiceRoot.Find("bg");
                if (panel != null)
                {
                    parchmentDepth = panel.localPosition.z;
                    textDepth = titleTemplate.transform.localPosition.z;
                    if (Math.Abs(textDepth - parchmentDepth) > .0001f) frontSign = Math.Sign(textDepth - parchmentDepth);
                }
                else
                {
                    textDepth = titleTemplate.transform.localPosition.z;
                }
                Build(choiceRoot);
                foreach (Transform child in choiceRoot)
                    if (child.name.StartsWith("New Beginnings ", StringComparison.Ordinal))
                        mainControls.Add(child.gameObject);
                BuildEditor(choiceRoot);
                BuildPicker(choiceRoot);
                BuildNativeButtons(choiceRoot);
                startingOptions = StartingOptionsUi.Create(this, choiceRoot);
                profiles = ProfilesUi.Create(this, choiceRoot);
                built = true;
            }
            // Sailwind's own panel is left untouched until it opens (OnEnable),
            // after StartMenu.Start and Save Slots Plus have laid it out.
        }

        // Applies ReplaceNewGameMenu and returns it. On records Sailwind's panel
        // as it is now, before our layout changes it, and shows our controls for
        // the caller's usual refresh. Off closes our editors, hides our controls
        // and puts that record back.
        private bool UpdateReplacement()
        {
            var replace = FixedStart.Active;
            if (replacing == replace) return replace;
            replacing = replace;
            StopMenuModeSlides();
            if (replace)
            {
                nativeMenu = NativeMenuState.Capture(transform, confirm, back, nativeConfirm, titleTemplate);
                ApplyLogoSize(true);
            }
            else
            {
                if (editing) CloseEditor();
                if (picking) ClosePicker();
                startingOptions?.Close(false);
                profiles?.Close();
                StopMenuModeSlides();
                ApplyLogoSize(false);
            }
            foreach (var control in mainControls) control.SetActive(replace);
            if (!replace)
            {
                nativeMenu?.Restore();
                nativeMenu = null;
            }
            PlaceNativeButtons(!replace);
            return replace;
        }

        // Applies a change of panel or profile made from this menu.
        private void ApplyMenuMode()
        {
            if (!built || settings == null) return;
            var previous = replacing;
            var replace = UpdateReplacement();
            if (replace)
            {
                HideNativeRegionChoice();
                RefreshCatalog();
            }
            if (previous.HasValue && previous.Value != replace)
                SlideMenuMode(replace);
        }

        private void ApplyLogoSize(bool compact)
        {
            if (menu == null || LogoSmallScaleField == null || LogoSmallPosField == null) return;
            if (!logoSaved)
            {
                var scale = (Vector3)LogoSmallScaleField.GetValue(menu);
                if (scale.sqrMagnitude < 0.0001f) return;
                origLogoSmallScale = scale;
                origLogoSmallPos = (Vector3)LogoSmallPosField.GetValue(menu);
                logoSaved = true;
            }
            if (logoSaved && logoCompactApplied == compact) return;
            var targetScale = compact ? origLogoSmallScale * CompactLogoScale : origLogoSmallScale;
            var targetPos = compact ? origLogoSmallPos + new Vector3(0f, CompactLogoRaiseY, 0f) : origLogoSmallPos;
            LogoSmallScaleField.SetValue(menu, targetScale);
            LogoSmallPosField.SetValue(menu, targetPos);
            logoCompactApplied = compact;
            var logo = LogoField?.GetValue(menu) as GameObject;
            var choice = ChoiceUiField?.GetValue(menu) as GameObject;
            if (logo != null && logo.activeSelf && choice != null && choice.activeInHierarchy)
            {
                logo.transform.localScale = targetScale;
                logo.transform.localPosition = targetPos;
            }
        }

        private void StopMenuModeSlides()
        {
            foreach (var control in mainControls) MenuSlide.StopAndSnap(control);
            if (panel != null) MenuSlide.StopAndSnap(panel.gameObject);
            foreach (var target in NativePanelObjects()) MenuSlide.StopAndSnap(target);
        }

        private void SlideMenuMode(bool toNewBeginnings)
        {
            var offset = new Vector3(toNewBeginnings ? MenuSlide.HorizontalDistance : -MenuSlide.HorizontalDistance, 0f, 0f);
            if (toNewBeginnings)
            {
                foreach (var control in mainControls)
                    if (control != null && control.activeInHierarchy)
                        MenuSlide.PlayHorizontal(control, offset.x, MenuSlide.HorizontalDuration);
                if (panel != null && panel.gameObject.activeInHierarchy)
                    MenuSlide.PlayTo(panel.gameObject, panel.localPosition, offset,
                        MenuSlide.HorizontalDuration, MenuSlide.Ease.ExponentialInOut);
                var saveName = (ChoiceUiField?.GetValue(menu) as GameObject)?.transform.Find("bg (1)")?.gameObject;
                foreach (var shared in new[] { confirm?.gameObject, back?.gameObject, titleTemplate?.gameObject, saveName })
                    if (shared != null && shared.activeInHierarchy)
                        MenuSlide.PlayTo(shared, shared.transform.localPosition, offset,
                            MenuSlide.HorizontalDuration, MenuSlide.Ease.ExponentialInOut);
                return;
            }
            foreach (var target in NativePanelObjects())
                if (target != null && target.activeInHierarchy)
                    MenuSlide.PlayTo(target, target.transform.localPosition, offset,
                        MenuSlide.HorizontalDuration, MenuSlide.Ease.ExponentialInOut);
        }

        private IEnumerable<GameObject> NativePanelObjects()
        {
            var choice = menu != null ? ChoiceUiField?.GetValue(menu) as GameObject : null;
            if (choice != null)
            {
                var root = choice.transform;
                foreach (var name in new[] { "button left", "button right", "start deco Al'Ankh",
                    "start deco Emerald", "start deco Medi", "bg (1)", "bg" })
                {
                    var found = root.Find(name);
                    if (found != null) yield return found.gameObject;
                }
            }
            if (confirm != null) yield return confirm.gameObject;
            if (back != null) yield return back.gameObject;
            if (titleTemplate != null) yield return titleTemplate.gameObject;
            if (nativeScenarios != null) yield return nativeScenarios.transform.parent.gameObject;
            if (nativeSwitch != null) yield return nativeSwitch.transform.parent.gameObject;
        }

        private void OnProfileChanged()
        {
            var plugin = Plugin.Instance;
            if (plugin == null) return;
            settings = plugin.Settings;
            individualExclusions = plugin.Exclusions;
            ApplyMenuMode();
            profiles?.Refresh();
        }

        private void OnEnable()
        {
            var plugin = Plugin.Instance;
            if (plugin != null)
            {
                // Each opening starts from the player's own choices and panel.
                plugin.DeactivateScenario();
                settings = plugin.Settings;
                individualExclusions = plugin.Exclusions;
                // Pick up hand edits to the file; Configuration Manager changes
                // arrive through SettingsReloaded while the menu is shown.
                plugin.ReloadConfigFile();
                plugin.NativeMenu = !plugin.MainSettings.ReplaceNewGameMenu;
                lastReplaceSetting = plugin.MainSettings.ReplaceNewGameMenu;
                plugin.SettingsReloaded -= OnSettingsReloaded;
                plugin.SettingsReloaded += OnSettingsReloaded;
                plugin.ProfileChanged -= OnProfileChanged;
                plugin.ProfileChanged += OnProfileChanged;
                reloadSource = plugin;
            }
            if (built && settings != null && UpdateReplacement())
            {
                HideNativeRegionChoice();
                RefreshCatalog();
            }
        }

        private void OnDisable()
        {
            if (reloadSource != null)
            {
                reloadSource.SettingsReloaded -= OnSettingsReloaded;
                reloadSource.ProfileChanged -= OnProfileChanged;
            }
            reloadSource = null;
            if (editing) CloseEditor();
            if (picking) ClosePicker();
            startingOptions?.Close(false);
            profiles?.Close();
            StopMenuModeSlides();
            ApplyLogoSize(false);
        }

        // Settings changed outside the menu: an open panel reloads from the saved values and discards its pending edits.
        // Turning replacement off closes the editor with that saved copy.
        private void OnSettingsReloaded()
        {
            if (!built || settings == null) return;
            // A changed ReplaceNewGameMenu entry switches the panel now.
            var plugin = Plugin.Instance;
            if (plugin != null && lastReplaceSetting != plugin.MainSettings.ReplaceNewGameMenu)
            {
                lastReplaceSetting = plugin.MainSettings.ReplaceNewGameMenu;
                plugin.NativeMenu = !plugin.MainSettings.ReplaceNewGameMenu;
                if (plugin.NativeMenu) plugin.DeactivateScenario();
            }
            if (editing && individualExclusions != null) editorDraft = individualExclusions.Copy();
            if (!UpdateReplacement()) return;
            HideNativeRegionChoice();
            startingOptions?.ApplyExternalChange();
            profiles?.Refresh();
            nativeScenarios.description = ScenariosDescription();
            if (picking) RefreshPicker();
            RefreshCatalog();
        }

        private void Update()
        {
            if (!built) return;
            if (Input.GetKeyDown(KeyCode.Escape)) StepBack();
            if (replacing != true) return;
            // Optional providers can initialize after the menu opens. Keep the
            // catalog live only while this panel is active, without saving settings.
            if (registrationRevision != StartPorts.Revision || Time.realtimeSinceStartup >= nextDiscoveryRefresh)
            {
                RefreshCatalog();
            }
            var scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > .01f)
            {
                var step = scroll < 0f ? 1 : -1;
                if (editing) ChangeEditorPage(step);
                else if (picking) ChangeScenario(step);
            }
            HideNativeRegionChoice();
            ApplyContinueState();
            if (EditingAny)
            {
                if (confirm != null) Hide(confirm);
                if (back != null) Hide(back);
            }
        }

        // Catalog discovery is deliberately refreshed at each menu opening:
        // Port/Recovery registration and boat purchase UIs may not exist in Awake.
        internal void RefreshCatalog()
        {
            if (!built || settings == null) return;
            try
            {
                catalog = SelectionCatalog.Discover(overrides?.Invoke());
                if (catalog.Ports.Count == 0 || catalog.Boats.Count == 0)
                {
                    var reason = catalog.Rejections.FirstOrDefault() ??
                        "No playable ports or boats were available.";
                    ShowCatalogUnavailable(reason);
                    // The first refresh runs from StartMenu.Awake while this
                    // panel is hidden and before ports register. Only an empty
                    // catalog on a shown menu is worth a warning.
                    if (!gameObject.activeInHierarchy)
                    {
                        Plugin.Instance?.DebugLog("New Beginnings catalog not ready at menu creation; it refreshes when the start menu opens. " + reason);
                    }
                    else if (!catalogFaultLogged)
                    {
                        catalogFaultLogged = true;
                        Plugin.Instance?.Warn("New Beginnings catalog has no usable start; Continue is blocked. " + reason);
                    }
                    return;
                }
                RefreshDisplay();
                if (editing) RefreshEditor();
                catalogUnavailable = false;
            }
            catch (Exception exception)
            {
                ShowCatalogUnavailable(exception.Message);
                if (catalogFaultLogged) return;
                catalogFaultLogged = true;
                Plugin.Instance?.Error("New Beginnings catalog is unavailable; Continue is blocked.", exception);
            }
            finally
            {
                // Opening the panel or changing settings already refreshed it.
                // Do not repeat discovery during the same opening animation.
                registrationRevision = StartPorts.Revision;
                nextDiscoveryRefresh = Time.realtimeSinceStartup + 2f;
            }
        }

        // Continue stays blocked until a later refresh finds a usable start.
        // A confirmed New Beginnings start is never replaced by Sailwind's own.
        internal void ShowCatalogUnavailable(string reason)
        {
            catalog = null;
            catalogUnavailable = true;
            catalogUnavailableReason = string.IsNullOrEmpty(reason) ? CatalogUnavailableReason : reason;
            continueAvailable = false;
            var shown = FixedStart.TryGetStartBlock(out var blocked) ? blocked : catalogUnavailableReason;
            try
            {
                if (portValue != null) portValue.text = "Unavailable";
                if (boatValue != null) boatValue.text = "Unavailable";
                if (status != null) status.text = Trim(shown, 58);
                ApplyContinueState();
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("New Beginnings unavailable display could not be updated: " +
                    exception.Message);
            }
        }

        internal bool CanStart(out string reason)
        {
            reason = null;
            if (FixedStart.TryGetStartBlock(out reason)) return false;
            if (EditingAny)
            {
                reason = "Finish editing your starting options before continuing.";
                return false;
            }
            if (Plugin.Instance?.StartOptions != null &&
                (!Plugin.Instance.StartOptions.TryValidate(out reason) ||
                 !AdditionalEquipment.TryValidateSelection(Plugin.Instance.StartOptions.EquipmentQuantities.Keys, out reason))) return false;
            RefreshCatalog();
            if (catalogUnavailable)
            {
                reason = catalogUnavailableReason;
                return false;
            }
            if (catalog != null && catalog.TryChoose(settings, individualExclusions,
                    new System.Random(1), out _, out reason)) return true;
            if (catalog == null) reason = "The start catalog is not ready.";
            return false;
        }

        internal static MenuUi ActiveFor(StartMenu startMenu)
        {
            var choice = startMenu != null
                ? ChoiceUiField?.GetValue(startMenu) as GameObject : null;
            if (choice == null || !choice.activeInHierarchy) return null;
            var ui = choice.GetComponent<MenuUi>();
            return ui != null && ui.built && ui.replacing == true && ui.isActiveAndEnabled ? ui : null;
        }

        internal void ShowBlockedStart(string reason)
        {
            if (status != null) status.text = Trim(reason, 58);
            continueAvailable = false;
            ApplyContinueState();
        }

        private void ApplyContinueState()
        {
            if (nativeConfirm != null)
            {
                nativeConfirm.unclickable = !continueAvailable;
                nativeConfirm.lookText = continueAvailable ? "Continue" : "No valid start";
            }
            var text = confirm != null ? confirm.Find("text")?.GetComponent<TextMesh>() : null;
            if (text != null) text.color = continueAvailable ? Ink : MutedInk;
        }

        private void HideNativeRegionChoice()
        {
            if (menu != null && !EditingAny)
                ModIntegrations.DismissRealisticSkiesScenario(menu);
            var choice = menu != null ? ChoiceUiField?.GetValue(menu) as GameObject : null;
            if (choice == null) return;
            var root = choice.transform;
            Hide(root.Find("button left"));
            Hide(root.Find("button right"));
            Hide(root.Find("start deco Al'Ankh"));
            Hide(root.Find("start deco Emerald"));
            Hide(root.Find("start deco Medi"));
            var regionNameScroll = root.Find("bg (1)");
            var hasSaveNameInput = SaveSlotsPlusIntegration.TryLayoutNameInput(regionNameScroll, !EditingAny);
            if (!hasSaveNameInput)
                Hide(regionNameScroll);
            var actionOffset = hasSaveNameInput ? .12f : 0f;
            // The parchment mesh is rotated: its local Y is screen horizontal,
            // local Z is screen vertical, and local X is depth. The wider,
            // shorter sheet backs the selectors, leaving native actions below.
            if (panel != null)
            {
                var showMainPanel = !EditingAny;
                if (panel.gameObject.activeSelf != showMainPanel)
                    panel.gameObject.SetActive(showMainPanel);
                if (showMainPanel && !MenuSlide.IsAnimating(panel.gameObject))
                {
                    // Bigger sheet with room for Difficulty and Scrambled Seas;
                    // Sailwind's top logo shrinks while New Beginnings is shown.
                    // Push slightly behind parchmentDepth so Save Slots Plus's
                    // save-name scroll stays cleanly in front.
                    panel.localPosition = new Vector3(MenuX(0f),
                        .16f + VerticalOffset, parchmentDepth - frontSign * 0.16f);
                    panel.localScale = seasLayout
                        ? new Vector3(1.32f, 2.85f, 3.55f)
                        : new Vector3(1.32f, 3.65f, 3.55f);
                }
            }
            ApplyLogoSize(true);
            // Keep the native button and StartMenuButton intact: it still calls
            // StartNewGame, whose prefix chooses the selected/random port pair.
            if (confirm != null)
            {
                if (!MenuSlide.IsAnimating(confirm.gameObject))
                    confirm.localPosition = new Vector3(0f,
                        .10f - actionOffset,
                        confirm.localPosition.z);
                var text = confirm.Find("text")?.GetComponent<TextMesh>();
                if (text != null)
                {
                    text.text = "Continue";
                    text.color = continueAvailable ? Ink : MutedInk;
                }
            }
            if (back != null)
            {
                if (!MenuSlide.IsAnimating(back.gameObject))
                    back.localPosition = new Vector3(0f,
                        -.23f - actionOffset,
                        back.localPosition.z);
                foreach (var text in back.GetComponentsInChildren<TextMesh>(true))
                    text.color = Ink;
            }
            if (titleTemplate != null)
            {
                UseNativeButtonFont(titleTemplate, buttonFont);
                titleTemplate.text = Plugin.Instance?.ActiveScenario?.Name ?? "New Beginnings";
                if (!MenuSlide.IsAnimating(titleTemplate.transform.gameObject))
                {
                    var position = titleTemplate.transform.localPosition;
                    titleTemplate.transform.localPosition = new Vector3(
                        MenuX(0f),
                        .76f + VerticalOffset, position.z);
                }
                titleTemplate.transform.localScale = Vector3.one * .017f;
                titleTemplate.color = Ink;
            }
        }

        private static void Hide(Transform target)
        {
            if (target != null && target.gameObject.activeSelf) target.gameObject.SetActive(false);
        }

        private static void UseNativeButtonFont(TextMesh text, TextMesh nativeText)
        {
            if (nativeText == null)
                throw new InvalidOperationException("Sailwind's native button font was not found.");
            // The installed title template uses italic IMMORTAL; native menu
            // buttons use its bold face. Copy the actual font/style and atlas
            // together so cloned headings and values match the game's controls.
            text.font = nativeText.font;
            text.fontStyle = nativeText.fontStyle;
            text.fontSize = nativeText.fontSize;
            text.characterSize = nativeText.characterSize;
            text.GetComponent<Renderer>().sharedMaterial = nativeText.GetComponent<Renderer>().sharedMaterial;
        }

        private void Build(Transform root)
        {
            MakeLabel(root, "Port heading", "Starting Port", -1.05f, .57f, .012f);
            MakeLabel(root, "Boat heading", "Starting Boat", 1.05f, .57f, .012f);
            randomPort = MakeButton(root, "Random port", -1.05f, .38f, .92f, .58f,
                () => { settings.RandomPort = !settings.RandomPort; Changed(); });
            randomBoat = MakeButton(root, "Random boat", 1.05f, .38f, .92f, .58f,
                () => { settings.RandomBoat = !settings.RandomBoat; Changed(); });

            portPrevious = MakeButton(root, "Previous port", -1.83f, .19f, .28f, .52f,
                () => CyclePort(-1));
            portValue = MakeValuePanel(root, "Selected port", -1.05f, .19f, out portValuePanel);
            portNext = MakeButton(root, "Next port", -.27f, .19f, .28f, .52f,
                () => CyclePort(1));
            boatPrevious = MakeButton(root, "Previous boat", .27f, .19f, .28f, .52f,
                () => CycleBoat(-1));
            boatValue = MakeValuePanel(root, "Selected boat", 1.05f, .19f, out _);
            boatNext = MakeButton(root, "Next boat", 1.83f, .19f, .28f, .52f,
                () => CycleBoat(1));

            includeModPorts = MakeButton(root, "Include mod ports", -.41f, -.16f, .60f, .44f,
                ToggleModPorts);
            includeModPorts.description = "Include detected mod locations regardless of region. Keep another starting pool enabled before turning this off.";
            var poolX = new[] { -1.69f, -1.05f, -.41f, -1.77f, -1.13f };
            var poolY = new[] { 0f, 0f, 0f, -.16f, -.16f };
            var poolWidth = new[] { .60f, .60f, .60f, .44f, .74f };
            portPools = new MenuUiButton[PoolOrder.Length];
            for (var i = 0; i < portPools.Length; ++i)
            {
                var index = i;
                portPools[i] = MakeButton(root, "Port pool " + PoolLabels[i],
                    poolX[i], poolY[i], poolWidth[i], .44f,
                    () => TogglePortPool(PoolOrder[index]));
            }
            var sizeX = new[] { .45f, 1.05f, 1.65f };
            boatSizes = new MenuUiButton[SizeOrder.Length];
            for (var i = 0; i < boatSizes.Length; ++i)
            {
                var index = i;
                boatSizes[i] = MakeButton(root, "Boat size " + SizeOrder[i],
                    sizeX[i], 0f, .55f, .44f,
                    () => ToggleBoatSize(SizeOrder[index]));
            }
            var options = MakeButton(root, "Starting options", -.37f, -.40f, 1.0f, .52f,
                () => startingOptions?.Open());
            SetButtonText(options, "Starting options...");
            options.description = "Starting money, reputation, equipment and spawn settings.";
            var profilesButton = MakeButton(root, "Profiles", .54f, -.40f, .66f, .52f,
                () => profiles?.Open());
            profilesButton.description = "Save your setup under a name, or load a saved one.";
            scenariosButton = MakeButton(root, "Scenarios", -1.40f, -.40f, .90f, .52f, () =>
            {
                var plugin = Plugin.Instance;
                if (plugin?.ActiveScenario == null) { OpenPicker(); return; }
                // Leave the scenario for your own New Beginnings start.
                plugin.DeactivateScenario();
            });
            menuSwitchButton = MakeButton(root, "Sailwind menu", 1.40f, -.40f, .90f, .52f, () =>
            {
                var plugin = Plugin.Instance;
                if (plugin == null) return;
                plugin.NativeMenu = true;
                plugin.DeactivateScenario();
                ApplyMenuMode();
            });
            menuSwitchButton.description = "Use Sailwind's regular new-game menu this time. New Beginnings opens again next time.";
            // Shown above the title, clear of the lower controls.
            status = MakeLabel(root, "Selection status", "", 0f, .88f, .009f);
            status.color = WarningInk;
        }

        internal void BuildSpawnOptions(Transform page)
        {
            itemsOnBoat = MakeButton(page, "Items on boat", -.90f, .21f,
                1.55f, .44f, () => { settings.ItemsOnBoat = !settings.ItemsOnBoat; Changed(); }, textScale: .011f);
            itemsOnBoat.description = "Place starter supplies and chosen equipment directly aboard the starting boat (hold first, then deck). Overflow items are placed ashore around you.";
            startingShipyard = MakeButton(page, "Free starting shipyard", .90f, .21f,
                1.55f, .44f, () => { settings.StartingShipyard = !settings.StartingShipyard; Changed(); }, textScale: .011f);
            startingShipyard.description = "Open a free, one-time shipyard after spawning, using the nearest shipyard's sails and colors.";
            portExclusions = MakeButton(page, "Island exclusions", -.90f, -.05f,
                1.55f, .44f, () => OpenEditor(false), textScale: .011f);
            boatExclusions = MakeButton(page, "Boat exclusions", .90f, -.05f,
                1.55f, .44f, () => OpenEditor(true), textScale: .011f);
            portExclusions.description = "Choose which islands can be selected by Random Port.";
            boatExclusions.description = "Choose which boats can be selected by Random Boat.";
            shipyardPortsOnly = MakeButton(page, "Shipyard ports only", -.90f, -.31f, 1.55f, .44f,
                ToggleShipyardPortsOnly, textScale: .011f);
            shipyardPortsOnly.description = "Detected shipyards in the enabled starting pools. Ignores individual island exclusions without changing them. Secret island settings still apply.";
            useShipyardBerth = MakeButton(page, "Use shipyard berth", .90f, -.31f, 1.55f, .44f,
                () => { settings.UseShipyardBerth = !settings.UseShipyardBerth; Changed(); }, textScale: .011f);
            useShipyardBerth.description = "Start at the selected shipyard's berth when one is available.";
            noShipyardPorts = MakeButton(page, "No shipyard ports", -.90f, -.57f, 1.55f, .44f,
                ToggleNoShipyardPorts, textScale: .011f);
            noShipyardPorts.description = "Random Port never chooses a location with a detected shipyard. Individual island exclusions and secret island settings still apply.";
            secretIslands = MakeButton(page, "Secret islands", .90f, -.57f, 1.55f, .44f,
                ToggleSecretIslands, textScale: .011f);
            secretIslands.description = "Include secret islands in manual and random starting locations.";
        }

        internal GameObject AddScroll(Transform parent, string name, MenuScroll.Variant variant,
            float centerY, float width, float height) =>
            MenuScroll.Create(menu, parent, name, variant,
                MenuX(0f), centerY + VerticalOffset,
                width * (seasLayout ? SeasContentWidth : 1f), height,
                textDepth, frontSign);

        private void BuildEditor(Transform root)
        {
            editorRoot = new GameObject("New Beginnings exclusion editor");
            editorRoot.transform.SetParent(root, false);
            editorRoot.transform.localPosition = Vector3.up * StartingOptionsOffsetY;
            editorRoot.SetActive(false);
            AddScroll(editorRoot.transform, "Exclusion editor scroll", MenuScroll.Variant.MissionSheet,
                .02f, 4.75f, 2.65f);
            MenuSlide.AttachHorizontal(editorRoot);
            var page = editorRoot.transform;
            editorTitle = MakeLabel(page, "Exclusion editor title", "Random Start Exclusions",
                0f, .78f, .016f);
            editorIslands = MakeButton(page, "Islands tab", -.55f, .54f, .82f, .48f,
                () => ShowEditorTab(false));
            editorBoats = MakeButton(page, "Boats tab", .55f, .54f, .82f, .48f,
                () => ShowEditorTab(true));
            editorSummary = MakeLabel(page, "Exclusion count", "", 0f, .35f, .010f);
            editorRows = new MenuUiButton[EditorRowsPerPage];
            for (var i = 0; i < editorRows.Length; ++i)
            {
                var row = i;
                editorRows[i] = MakeButton(page, "Exclusion row " + (i + 1),
                    0f, .18f - .16f * i, 3.25f, .43f, () => ToggleEditorRow(row));
            }
            editorPrevious = MakeButton(page, "Previous exclusions page", -1.18f,
                -.51f, .45f, .45f, () => ChangeEditorPage(-1));
            editorNext = MakeButton(page, "Next exclusions page", 1.18f,
                -.51f, .45f, .45f, () => ChangeEditorPage(1));
            editorClear = MakeButton(page, "Clear exclusions", 0f, -.51f,
                1.40f, .45f, ClearEditorExclusions, textScale: .011f);
            editorClear.description = "Allow every listed entry on this tab in random starts.";
            var done = MakeButton(page, "Done editing exclusions", 0f, -.76f,
                .82f, .64f, CloseEditor);
            SetButtonText(done, "Done");
            done.description = "Save individual island and boat exclusions.";
        }

        // Shown with Sailwind's own panel, beside its Continue button.
        private void BuildNativeButtons(Transform root)
        {
            nativeScenarios = MakeButton(root, "Native scenarios", 0f, 0f, .90f, .52f, () => OpenPicker(fromNative: true));
            nativeSwitch = MakeButton(root, "Native switch", 0f, 0f, .90f, .52f, () =>
            {
                if (Plugin.Instance != null) Plugin.Instance.NativeMenu = false;
                ApplyMenuMode();
            });
            // Other mods and Sailwind lay parchment over this panel; keep these on top.
            foreach (var renderer in nativeScenarios.transform.parent.GetComponentsInChildren<Renderer>(true)
                .Concat(nativeSwitch.transform.parent.GetComponentsInChildren<Renderer>(true)))
                renderer.sortingOrder = 50;
            nativeSwitch.description = "Choose your starting port, boat and options with New Beginnings.";
            SetButtonText(nativeScenarios, "Scenarios");
            SetButtonText(nativeSwitch, "New Beginnings");
            PlaceNativeButtons(false);
        }

        private void PlaceNativeButtons(bool visible)
        {
            nativeScenarios.description = ScenariosDescription();
            PlaceNativeButton(nativeScenarios, -1.25f, visible);
            PlaceNativeButton(nativeSwitch, 1.25f, visible);
        }

        private void PlaceNativeButton(MenuUiButton button, float offset, bool visible)
        {
            if (button == null) return;
            var visual = button.transform.parent;
            visual.gameObject.SetActive(visible && confirm != null);
            if (!visible || confirm == null) return;
            var native = confirm.localPosition;
            visual.localPosition = new Vector3(native.x + offset, native.y, NativeFrontDepth(visual.parent, native.z));
        }

        // In front of every Sailwind sheet on this panel, such as the region
        // description scroll beside Continue, within a short distance so the
        // buttons keep their size.
        private float NativeFrontDepth(Transform root, float nativeDepth)
        {
            var front = 0f;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.GetComponent<TextMesh>() != null || OwnControl(root, renderer.transform)) continue;
                var ahead = (root.InverseTransformPoint(renderer.transform.position).z - nativeDepth) * frontSign;
                if (ahead > front) front = ahead;
            }
            return nativeDepth + frontSign * Mathf.Clamp(front + .08f, .15f, .6f);
        }

        private static bool OwnControl(Transform root, Transform item)
        {
            for (; item != null && item != root; item = item.parent)
                if (item.parent == root) return item.name.StartsWith("New Beginnings", StringComparison.Ordinal);
            return false;
        }

        private void BuildPicker(Transform root)
        {
            pickerRoot = new GameObject("New Beginnings scenario picker");
            pickerRoot.transform.SetParent(root, false);
            pickerRoot.transform.localPosition = Vector3.up * StartingOptionsOffsetY;
            pickerRoot.SetActive(false);
            AddScroll(pickerRoot.transform, "Scenario picker scroll", MenuScroll.Variant.Parchment,
                .08f, 5.25f, 2.45f);
            MenuSlide.AttachVertical(pickerRoot);
            var page = pickerRoot.transform;
            MakeLabel(page, "Scenario picker title", "Scenarios", 0f, .78f, .016f);
            // Beside Continue and Back, so choosing and confirming stay together.
            var previous = MakeButton(page, "Previous scenario", -1.45f, -.62f, .45f, .45f, () => ChangeScenario(-1));
            var next = MakeButton(page, "Next scenario", 1.45f, -.62f, .45f, .45f, () => ChangeScenario(1));
            SetButtonText(previous, "<");
            SetButtonText(next, ">");
            pickerName = MakeLabel(page, "Scenario name", "", 0f, .45f, .014f);
            pickerDescription = MakeLabel(page, "Scenario description", "", 0f, .10f, .0095f);
            chooseScenario = MakeButton(page, "Choose scenario", -.55f, -.62f, .95f, .58f, () =>
            {
                var chosen = Scenarios.All[pickerIndex];
                ClosePicker();
                Plugin.Instance?.ActivateScenario(chosen);
            });
            SetButtonText(chooseScenario, "Continue");
            var back = MakeButton(page, "Leave scenario picker", .55f, -.62f, .82f, .58f, LeavePicker);
            SetButtonText(back, "Back");
        }

        private void LeavePicker()
        {
            ClosePicker();
            var plugin = Plugin.Instance;
            if (plugin == null || plugin.ActiveScenario != null || !pickerFromNative) return;
            // Opened from Sailwind's own panel: go back to it.
            plugin.NativeMenu = true;
            ApplyMenuMode();
        }

        // Escape steps back one level: the innermost open page leaves as its own
        // Done, Cancel or Back button does, and the main panel (ours or Sailwind's)
        // takes Sailwind's own Back to the main menu.
        private void StepBack()
        {
            if (editing) CloseEditor();
            else if (startingOptions != null && startingOptions.IsOpen) startingOptions.StepBack();
            else if (profiles != null && profiles.IsOpen) profiles.StepBack();
            else if (picking) LeavePicker();
            else menu.ButtonClick(StartMenuButtonType.Back);
        }

        private static string ScenariosDescription() =>
            "Scenarios share your setup and temporarily change your start.";

        private void OpenPicker() => OpenPicker(false);

        private void OpenPicker(bool fromNative)
        {
            var plugin = Plugin.Instance;
            if (plugin == null || pickerRoot == null || EditingAny) return;
            pickerFromNative = fromNative;
            plugin.NativeMenu = false;
            if (!UpdateReplacement()) return;
            HideNativeRegionChoice();
            picking = true;
            var active = plugin.ActiveScenario;
            if (active != null) pickerIndex = Math.Max(0, Array.IndexOf(Scenarios.All, active));
            ShowStartingOptions(true);
            pickerRoot.SetActive(true);
            RefreshPicker();
        }

        private void ClosePicker()
        {
            if (!picking) return;
            picking = false;
            pickerRoot.SetActive(false);
            ShowStartingOptions(false);
        }

        private void ChangeScenario(int direction)
        {
            var count = Scenarios.All.Length;
            pickerIndex = ((pickerIndex + direction) % count + count) % count;
            RefreshPicker();
        }

        private void RefreshPicker()
        {
            var scenario = Scenarios.All[pickerIndex];
            pickerName.text = scenario.Name;
            pickerDescription.text = Wrap(scenario.Description, 46);
            chooseScenario.description = "Review this start.";
        }

        // TextMesh has no word wrap.
        internal static string Wrap(string text, int width)
        {
            var lines = new List<string>();
            var line = "";
            foreach (var word in (text ?? "").Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width) { lines.Add(line); line = word; }
                else line = line.Length == 0 ? word : line + " " + word;
            }
            if (line.Length > 0) lines.Add(line);
            return string.Join("\n", lines.ToArray());
        }

        internal void ShowStartingOptions(bool visible)
        {
            if (visible)
            {
                confirmWasActive = confirm != null && confirm.gameObject.activeSelf;
                backWasActive = back != null && back.gameObject.activeSelf;
                titleWasActive = titleTemplate != null && titleTemplate.gameObject.activeSelf;
            }
            var returning = !visible && mainControls.Count > 0 && !mainControls[0].activeSelf;
            foreach (var control in mainControls) control.SetActive(!visible);
            if (confirm != null) confirm.gameObject.SetActive(!visible && confirmWasActive);
            if (back != null) back.gameObject.SetActive(!visible && backWasActive);
            if (titleTemplate != null) titleTemplate.gameObject.SetActive(!visible && titleWasActive);
            HideNativeRegionChoice();
            if (!visible) RefreshDisplay();
            if (returning) SlideMainControls();
        }

        private void SlideMainControls()
        {
            foreach (var control in mainControls)
                if (control != null && control.activeInHierarchy)
                    MenuSlide.PlayVertical(control);
            if (panel != null && panel.gameObject.activeInHierarchy)
                MenuSlide.PlayTo(panel.gameObject, panel.localPosition,
                    new Vector3(0f, MenuSlide.ReturnDistance, 0f),
                    MenuSlide.ReturnDuration, MenuSlide.Ease.ExponentialInOut);
            var saveName = (ChoiceUiField?.GetValue(menu) as GameObject)?.transform.Find("bg (1)")?.gameObject;
            foreach (var shared in new[] { confirm?.gameObject, back?.gameObject, titleTemplate?.gameObject, saveName })
                if (shared != null && shared.activeInHierarchy)
                    MenuSlide.PlayTo(shared, shared.transform.localPosition,
                        new Vector3(0f, MenuSlide.ReturnDistance, 0f),
                        MenuSlide.ReturnDuration, MenuSlide.Ease.ExponentialInOut);
        }

        internal void RefreshSpawnOptions() => RefreshDisplay();

        internal void CloseExclusions() => CloseEditor();

        private void OpenEditor(bool boats)
        {
            if (startingOptions == null || !startingOptions.SpawnTabOpen || editing || settings == null ||
                individualExclusions == null || editorRoot == null) return;
            RefreshCatalog();
            // Keep edits isolated until the editor closes, then save them together.
            editorDraft = individualExclusions.Copy();
            editing = true;
            editingBoats = boats;
            editorPage = 0;
            startingOptions.ShowExclusionEditor(true);
            // Prepare the draft before activating either exclusion tab.
            RefreshEditor();
            editorRoot.SetActive(true);
            HideNativeRegionChoice();
        }

        private void CloseEditor()
        {
            if (!editing) return;
            editing = false;
            individualExclusions?.ReplaceWith(editorDraft);
            editorDraft = null;
            editorRoot.SetActive(false);
            startingOptions?.ShowExclusionEditor(false);
            HideNativeRegionChoice();
            RefreshDisplay();
            changed?.Invoke();
        }

        private void ShowEditorTab(bool boats)
        {
            if (!editing || editingBoats == boats) return;
            editingBoats = boats;
            editorPage = 0;
            RefreshEditor();
        }

        private void ChangeEditorPage(int direction)
        {
            if (!editing) return;
            editorPage += direction;
            RefreshEditor();
        }

        private PortChoice[] EditorPorts() => catalog == null ? new PortChoice[0] :
            catalog.VisiblePorts(settings).Where(item => item.Pool.HasValue || item.IsModded).ToArray();

        private BoatChoice[] EditorBoats() => catalog == null ? new BoatChoice[0] :
            catalog.Boats.Where(item => item.Size.HasValue).ToArray();

        private void ToggleEditorRow(int row)
        {
            if (!editing || editorDraft == null) return;
            var index = editorPage * EditorRowsPerPage + row;
            if (editingBoats)
            {
                var boats = EditorBoats();
                if (index >= boats.Length) return;
                var boat = boats[index];
                editorDraft.SetBoatExcluded(boat,
                    !editorDraft.IsBoatExcluded(boat));
            }
            else
            {
                var ports = EditorPorts();
                if (index >= ports.Length) return;
                var port = ports[index];
                editorDraft.SetPortExcluded(port,
                    !editorDraft.IsPortExcluded(port));
            }
            RefreshEditor();
        }

        // Clears only the listed entries. Saved exclusions for hidden secret
        // islands or missing mods stay, matching the allowed count shown.
        private void ClearEditorExclusions()
        {
            if (!editing || editorDraft == null) return;
            if (editingBoats)
                foreach (var boat in EditorBoats()) editorDraft.SetBoatExcluded(boat, false);
            else
                foreach (var port in EditorPorts()) editorDraft.SetPortExcluded(port, false);
            RefreshEditor();
        }

        private void RefreshEditor()
        {
            if (!editing || catalog == null || editorDraft == null) return;
            var ports = editingBoats ? null : EditorPorts();
            var boats = editingBoats ? EditorBoats() : null;
            var count = editingBoats ? boats.Length : ports.Length;
            var excluded = editingBoats
                ? boats.Count(editorDraft.IsBoatExcluded)
                : ports.Count(editorDraft.IsPortExcluded);
            var pages = Math.Max(1, (count + EditorRowsPerPage - 1) / EditorRowsPerPage);
            editorPage = (editorPage % pages + pages) % pages;
            editorTitle.text = editingBoats ? "Random Boat Exclusions" : "Random Island Exclusions";
            SetEnabled(editorIslands, editingBoats);
            SetEnabled(editorBoats, !editingBoats);
            SetButtonText(editorIslands, editingBoats ? "Islands" : "[Islands]");
            SetButtonText(editorBoats, editingBoats ? "[Boats]" : "Boats");
            editorSummary.text = (count - excluded) + " of " + count + " " +
                (editingBoats ? "boats" : "islands") + " allowed - page " +
                (editorPage + 1) + "/" + pages;
            for (var row = 0; row < EditorRowsPerPage; ++row)
            {
                var button = editorRows[row];
                var index = editorPage * EditorRowsPerPage + row;
                var visible = index < count || count == 0 && row == 0;
                button.transform.parent.gameObject.SetActive(visible);
                if (!visible) continue;
                if (count == 0)
                {
                    SetButtonText(button, "No random-eligible " +
                        (editingBoats ? "boats" : "islands") + " available");
                    SetEnabled(button, false);
                    continue;
                }
                var name = editingBoats ? boats[index].DisplayName : ports[index].DisplayName;
                var isExcluded = editingBoats
                    ? editorDraft.IsBoatExcluded(boats[index])
                    : editorDraft.IsPortExcluded(ports[index]);
                var label = (isExcluded ? "[ ] " : "[x] ") + Trim(name, 34);
                SetButtonText(button, label);
                var text = ButtonText(button);
                text.transform.localScale = Vector3.one *
                    (.012f * Mathf.Min(1f, 34f / Math.Max(34, label.Length)));
                text.color = isExcluded ? MutedInk : Ink;
                button.unclickable = false;
                button.lookText = (isExcluded ? "Include " : "Exclude ") + name +
                    " in random starts";
                button.description = editingBoats ? boats[index].OriginGroup : "Random island selection";
            }
            SetButtonText(editorPrevious, "<");
            SetButtonText(editorNext, ">");
            SetEnabled(editorPrevious, pages > 1);
            SetEnabled(editorNext, pages > 1);
            SetButtonText(editorClear, "Clear exclusions");
            SetEnabled(editorClear, excluded > 0);
        }

        internal MenuUiButton MakeButton(Transform root, string name, float x, float y,
            float width, float height, Action onClick, float textScale = 0f)
        {
            var visual = MakeButtonVisual(root, name, x, y, width, height, out var surface);
            var target = surface.gameObject.AddComponent<MenuUiButton>();
            target.Clicked = onClick;
            target.TextScaleOverride = textScale;
            target.lookText = name;
            target.description = "New Beginnings";
            target.gameObject.name = "New Beginnings trigger " + name;
            visual.SetActive(true);
            SetButtonText(target, name);
            ButtonText(target).color = Ink;
            return target;
        }

        private TextMesh MakeValuePanel(Transform root, string name, float x, float y, out GameObject visual)
        {
            visual = MakeButtonVisual(root, name, x, y, 1.14f, .52f, out var surface);
            // Keep the native panel/text appearance, but no pointer target or
            // collider: these display fields must never intercept arrow clicks.
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
                Destroy(collider);
            }
            var outline = surface.GetComponent("Outline") as Behaviour;
            if (outline != null)
            {
                outline.enabled = false;
                Destroy(outline);
            }
            var text = visual.GetComponentInChildren<TextMesh>(true);
            text.text = "";
            text.transform.localScale = Vector3.one * .012f;
            text.color = Ink;
            visual.SetActive(true);
            return text;
        }

        private GameObject MakeButtonVisual(Transform root, string name, float x, float y,
            float width, float height, out Transform surface)
        {
            var visual = Instantiate(buttonTemplate, root, false);
            visual.name = "New Beginnings " + name;
            visual.SetActive(false);
            visual.transform.localPosition = new Vector3(MenuX(x), y + VerticalOffset,
                buttonTemplate.transform.localPosition.z);
            visual.transform.localRotation = buttonTemplate.transform.localRotation;
            // Scale the button surface, not its root. A nonuniform root scale
            // squeezes the TextMesh glyphs and makes native lettering illegible.
            visual.transform.localScale = Vector3.one;
            var native = visual.GetComponentInChildren<StartMenuButton>(true);
            if (native == null) throw new InvalidOperationException("Cloned start button has no pointer target.");
            surface = native.transform;
            var surfaceScale = surface.localScale;
            surface.localScale = new Vector3(surfaceScale.x * width * (seasLayout ? SeasContentWidth : 1f),
                surfaceScale.y * height, surfaceScale.z);
            native.unclickable = true;
            native.enabled = false;
            Destroy(native);
            var labels = visual.GetComponentsInChildren<TextMesh>(true);
            if (labels.Length == 0) throw new InvalidOperationException("Cloned start button has no text.");
            for (var i = 1; i < labels.Length; ++i) labels[i].gameObject.SetActive(false);
            return visual;
        }

        internal TextMesh MakeLabel(Transform root, string name, string value,
            float x, float y, float scale)
        {
            var visual = Instantiate(titleTemplate.gameObject, root, false);
            visual.name = "New Beginnings " + name;
            visual.transform.localPosition = new Vector3(MenuX(x), y + VerticalOffset,
                titleTemplate.transform.localPosition.z);
            visual.transform.localRotation = titleTemplate.transform.localRotation;
            visual.transform.localScale = Vector3.one * scale;
            var text = visual.GetComponent<TextMesh>();
            UseNativeButtonFont(text, buttonFont);
            text.text = value;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Ink;
            return text;
        }

        private float MenuX(float x) => seasLayout
            ? x * SeasContentWidth + SeasMenuOffsetX
            : x + StandaloneMenuOffsetX;

        internal static TextMesh ButtonText(MenuUiButton button)
        {
            return button != null ? button.transform.parent.GetComponentInChildren<TextMesh>(true) : null;
        }

        internal static void SetButtonText(MenuUiButton button, string value)
        {
            var text = ButtonText(button);
            if (text == null) return;
            text.text = value;
            // Keep a control's chosen label size through state refreshes.
            // About 12 full-size characters fit a .72-wide button; wider buttons
            // hold proportionally more before a long label has to shrink.
            var width = button.transform.localScale.x;
            var capacity = 12f * Mathf.Max(1f, width / .72f);
            var shrink = Mathf.Min(1f, capacity / Math.Max(1, value.Length));
            var size = button.TextScaleOverride > 0f ? button.TextScaleOverride :
                .014f * shrink * Mathf.Min(1f, width / .72f);
            text.transform.localScale = Vector3.one * size;
        }

        internal static void SetEnabled(MenuUiButton button, bool enabled)
        {
            if (button == null) return;
            button.unclickable = !enabled;
            var text = ButtonText(button);
            if (text != null) text.color = enabled ? Ink : MutedInk;
        }

        private static void SetButtonVisible(MenuUiButton button, bool visible)
        {
            if (button != null) button.transform.parent.gameObject.SetActive(visible);
        }

        private void CyclePort(int direction)
        {
            if (settings.RandomPort || catalog == null) return;
            var ports = catalog.VisiblePorts(settings).ToList();
            if (ports.Count == 0) return;
            var current = ports.FindIndex(IsSelectedPort);
            if (current < 0) current = direction > 0 ? -1 : 0;
            var selected = ports[(current + direction + ports.Count) % ports.Count];
            settings.DestinationKey = selected.Key;
            settings.PortIndex = selected.Index;
            Changed();
        }

        private bool IsSelectedPort(PortChoice port) =>
            string.IsNullOrEmpty(settings.DestinationKey)
                ? port.SiteIdentity == null && port.Index == settings.PortIndex
                : port.MatchesKey(settings.DestinationKey);

        private void CycleBoat(int direction)
        {
            if (settings.RandomBoat || catalog == null || catalog.Boats.Count == 0) return;
            var current = catalog.Boats.FindIndex(item => item.Index == settings.BoatSceneIndex);
            if (current < 0) current = direction > 0 ? -1 : 0;
            settings.BoatSceneIndex = catalog.Boats[(current + direction + catalog.Boats.Count) % catalog.Boats.Count].Index;
            Changed();
        }

        private void TogglePortPool(PortPool pool)
        {
            if (!settings.RandomPort) return;
            if (settings.SetPortPool(pool, !settings.PortPools.Contains(pool))) Changed();
        }

        private void ToggleModPorts()
        {
            if (!settings.RandomPort || catalog == null || !catalog.Ports.Any(item => item.IsModded)) return;
            if (!settings.CanUncheckModPorts) return;
            settings.IncludeModPorts = !settings.IncludeModPorts;
            Changed();
        }

        private void ToggleBoatSize(BoatSize size)
        {
            if (!settings.RandomBoat) return;
            if (settings.SetBoatSize(size, !settings.BoatSizes.Contains(size))) Changed();
        }

        private void ToggleSecretIslands()
        {
            settings.SetSecretIslands(!settings.SecretIslandsEnabled);
            Changed();
        }

        private void ToggleShipyardPortsOnly()
        {
            settings.ShipyardPortsOnly = !settings.ShipyardPortsOnly;
            Changed();
        }

        private void ToggleNoShipyardPorts()
        {
            settings.NoShipyardPorts = !settings.NoShipyardPorts;
            Changed();
        }

        private void Changed()
        {
            changed?.Invoke();
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            if (catalog == null) return;
            var visiblePorts = catalog.VisiblePorts(settings).ToList();
            var port = visiblePorts.FirstOrDefault(IsSelectedPort);
            var boat = catalog.Boats.FirstOrDefault(item => item.Index == settings.BoatSceneIndex);
            if (port != null && port.MatchesKey(settings.DestinationKey))
                settings.DestinationKey = port.Key;
            portValue.text = port != null ? Trim(port.DisplayName, 19) : "Unavailable";
            boatValue.text = boat != null ? Trim(boat.DisplayName, 19) : "No boat";
            portValue.color = settings.RandomPort ? MutedInk : Ink;
            boatValue.color = settings.RandomBoat ? MutedInk : Ink;
            portValuePanel.SetActive(!EditingAny);
            SetButtonVisible(portPrevious, !EditingAny);
            SetButtonVisible(portNext, !EditingAny);
            var showSpawnOptions = startingOptions != null && startingOptions.SpawnTabOpen && !editing;
            var atSeaScenario = Plugin.Instance?.ActiveScenario?.AtSea == true;
            SetButtonVisible(itemsOnBoat, showSpawnOptions);
            SetEnabled(itemsOnBoat, !atSeaScenario);
            SetButtonText(itemsOnBoat, ((atSeaScenario || settings.ItemsOnBoat) ? "[x] " : "[ ] ") + "Spawn items on boat");
            SetButtonVisible(startingShipyard, showSpawnOptions);
            SetButtonText(startingShipyard, (settings.StartingShipyard ? "[x] " : "[ ] ") + "Free starting shipyard");
            SetButtonVisible(shipyardPortsOnly, showSpawnOptions);
            SetEnabled(shipyardPortsOnly, !atSeaScenario);
            SetButtonText(shipyardPortsOnly, (settings.ShipyardPortsOnly ? "[x] " : "[ ] ") + "Shipyard ports only");
            SetButtonVisible(noShipyardPorts, showSpawnOptions);
            SetEnabled(noShipyardPorts, !atSeaScenario);
            SetButtonText(noShipyardPorts, (settings.NoShipyardPorts ? "[x] " : "[ ] ") + "No shipyard ports");
            SetButtonVisible(useShipyardBerth, showSpawnOptions);
            SetEnabled(useShipyardBerth, !atSeaScenario);
            SetButtonText(useShipyardBerth, (settings.UseShipyardBerth ? "[x] " : "[ ] ") + "Use shipyard berth");
            SetButtonVisible(secretIslands, showSpawnOptions);
            SetButtonText(secretIslands, (settings.SecretIslandsEnabled ? "[x] " :
                settings.AnySecretIslandsEnabled ? "[~] " : "[ ] ") + "Secret islands");
            var hasModPorts = catalog.Ports.Any(item => item.IsModded);
            SetButtonVisible(includeModPorts, !EditingAny && hasModPorts);
            SetEnabled(includeModPorts, settings.RandomPort && hasModPorts && settings.CanUncheckModPorts);
            SetButtonText(includeModPorts, (settings.IncludeModPorts ? "[x] " : "[ ] ") + "Mod ports");
            SetEnabled(portPrevious, !settings.RandomPort && (visiblePorts.Count > 1 || port == null && visiblePorts.Count > 0));
            SetEnabled(portNext, !settings.RandomPort && (visiblePorts.Count > 1 || port == null && visiblePorts.Count > 0));
            SetEnabled(boatPrevious, !settings.RandomBoat && catalog.Boats.Count > 1);
            SetEnabled(boatNext, !settings.RandomBoat && catalog.Boats.Count > 1);
            SetButtonText(portPrevious, "<");
            SetButtonText(portNext, ">");
            SetButtonText(boatPrevious, "<");
            SetButtonText(boatNext, ">");
            SetButtonText(randomPort, settings.RandomPort ? "Random Port: ON" : "Random Port: OFF");
            var scenario = Plugin.Instance?.ActiveScenario;
            SetButtonText(scenariosButton, scenario != null ? "Leave scenario" : "Scenarios");
            scenariosButton.description = scenario == null ? ScenariosDescription() :
                "Remove the scenario presets and return to your shared setup.";
            SetButtonText(menuSwitchButton, "Sailwind menu");
            // A scenario is left with its own button; the switch belongs to your own start.
            SetButtonVisible(menuSwitchButton, !EditingAny && scenario == null);
            SetButtonText(randomBoat, settings.RandomBoat ? "Random Boat: ON" : "Random Boat: OFF");

            for (var i = 0; i < portPools.Length; ++i)
            {
                var checkedPool = settings.PortPools.Contains(PoolOrder[i]);
                SetButtonText(portPools[i], (checkedPool ? "[x] " : "[ ] ") + PoolLabels[i]);
                SetEnabled(portPools[i], settings.RandomPort && settings.CanUncheckPortPool(PoolOrder[i]));
            }
            for (var i = 0; i < boatSizes.Length; ++i)
            {
                var checkedSize = settings.BoatSizes.Contains(SizeOrder[i]);
                SetButtonText(boatSizes[i], (checkedSize ? "[x] " : "[ ] ") + SizeOrder[i]);
                SetEnabled(boatSizes[i], settings.RandomBoat &&
                    (!checkedSize || settings.BoatSizes.Count > 1));
            }
            SetButtonText(portExclusions, "Island exclusions...");
            SetButtonText(boatExclusions, "Boat exclusions...");
            // RefreshCatalog can also run with the editor open. Keep these
            // controls hidden then, including their native pointer colliders.
            SetButtonVisible(portExclusions, showSpawnOptions);
            SetButtonVisible(boatExclusions, showSpawnOptions);
            SetEnabled(portExclusions, individualExclusions != null);
            SetEnabled(boatExclusions, individualExclusions != null);

            continueAvailable = !FixedStart.TryGetStartBlock(out var reason) &&
                catalog.TryChoose(settings, individualExclusions, new System.Random(1), out _, out reason, availabilityOnly: true);
            ApplyContinueState();
            if (continueAvailable)
            {
                status.text = "";
            }
            else if (catalog.Rejections.Count > 0 && catalog.Ports.Count == 0 && catalog.Boats.Count == 0)
                status.text = Trim(catalog.Rejections[0], 58);
            else
                status.text = Trim(reason, 58);
        }

        private static string Trim(string value, int maximum)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Length <= maximum ? value : value.Substring(0, maximum - 1) + "…";
        }
    }
}
