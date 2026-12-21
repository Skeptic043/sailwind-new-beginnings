using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    internal sealed class EquipmentButtonRepeat
    {
        private float due;
        private int repeats;
        internal bool Active { get; private set; }
        internal void Start(float now) { Active = true; repeats = 0; due = now + .45f; }
        internal void Stop() { Active = false; }
        internal bool Tick(float now, bool held, bool focused)
        {
            if (!held || !focused) { Stop(); return false; }
            if (!Active || now < due) return false;
            repeats++;
            due = now + Math.Max(.045f, .16f - repeats * .015f);
            return true;
        }
    }

    // Uses the same world-space pointer targets as Sailwind's settings sliders.
    internal sealed class StartingOptionsSlider : MonoBehaviour
    {
        private static readonly FieldInfo UiCameraField = AccessTools.Field(typeof(MouseButtonPointer), "uiCam");
        internal MenuUiButton Button;
        internal Action<float> Changed;
        internal float Maximum;
        internal float Step;
        private bool dragging;
        private float value;
        private Camera dragCamera;
        private Transform thumb;
        private Material markerMaterial;
        private float trackWidth;

        internal void InitializeVisuals()
        {
            var surface = Button.transform;
            var collider = Button.GetComponent<BoxCollider>();
            trackWidth = Mathf.Abs(surface.localScale.x) * collider.size.x - .10f;
            markerMaterial = new Material(Button.GetComponent<Renderer>().sharedMaterial);
            var ink = new Color(.06f, .035f, .02f, 1f);
            markerMaterial.color = ink;
            markerMaterial.SetColor("_EmissionColor", ink);
            Marker("Track", trackWidth, .018f, .002f);
            thumb = Marker("Thumb", .055f, .09f, .003f);
            MenuUi.ButtonText(Button).text = "";
        }

        private Transform Marker(string name, float width, float height, float depth)
        {
            var surface = Button.transform;
            var marker = new GameObject(name);
            marker.layer = Button.gameObject.layer;
            marker.transform.SetParent(surface.parent, false);
            marker.transform.localPosition = surface.localPosition + new Vector3(0f, 0f, depth);
            marker.transform.localRotation = surface.localRotation;
            marker.transform.localScale = new Vector3(width, height, surface.localScale.z);
            marker.AddComponent<MeshFilter>().sharedMesh = Button.GetComponent<MeshFilter>().sharedMesh;
            marker.AddComponent<MeshRenderer>().sharedMaterial = markerMaterial;
            return marker.transform;
        }

        internal void Set(float next)
        {
            value = Mathf.Clamp(next, 0f, Maximum);
            if (thumb != null)
            {
                var position = thumb.localPosition;
                // The native visual root reverses X relative to the page.
                position.x = (.5f - value / Maximum) * trackWidth;
                thumb.localPosition = position;
            }
        }

        internal void Activate(RaycastHit hit)
        {
            SetPoint(hit.point);
            dragCamera = MouseButtonPointer.instance != null
                ? UiCameraField?.GetValue(MouseButtonPointer.instance) as Camera : null;
            dragging = dragCamera != null && Input.GetMouseButton(0);
        }

        internal void Nudge(int direction)
        {
            Apply(value + direction * Step);
        }

        private void Apply(float next)
        {
            next = Mathf.Clamp(Mathf.Round(next / Step) * Step, 0f, Maximum);
            Set(next);
            Changed?.Invoke(next);
        }

        private void SetPoint(Vector3 worldPoint)
        {
            var visual = Button.transform.parent;
            // Native button roots rotate 180 degrees around Y. Measure in the
            // page coordinates so increasing values follow the visible row.
            var localX = visual.parent.InverseTransformPoint(worldPoint).x - visual.localPosition.x;
            Apply((localX / trackWidth + .5f) * Maximum);
        }

        private void Update()
        {
            if (dragging)
            {
                if (!Input.GetMouseButton(0) || !Application.isFocused)
                {
                    dragging = false;
                    return;
                }
                if (dragCamera == null) { dragging = false; return; }
                var visual = Button.transform.parent;
                var ray = dragCamera.ScreenPointToRay(Input.mousePosition);
                var plane = new Plane(visual.forward, visual.position);
                if (plane.Raycast(ray, out var distance)) SetPoint(ray.GetPoint(distance));
                return;
            }
            if (!Application.isFocused || Button == null || Button.unclickable) return;
            var scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) <= .01f) return;
            var cam = MouseButtonPointer.instance != null
                ? UiCameraField?.GetValue(MouseButtonPointer.instance) as Camera : null;
            var col = Button.GetComponent<Collider>();
            if (cam != null && col != null && col.Raycast(cam.ScreenPointToRay(Input.mousePosition), out _, 100f))
                Nudge(scroll > 0f ? 1 : -1);
        }

        private void OnDisable() { dragging = false; dragCamera = null; }
        private void OnDestroy() { if (markerMaterial != null) Destroy(markerMaterial); }
    }

    internal enum EquipmentFilter
    {
        All,
        Tools,
        Supplies,
        Furniture,
        Cargo,
        ModsSmall,
        ModsLarge,
        Selected
    }

    internal sealed class StartingOptionsUi : MonoBehaviour
    {
        private static readonly string[] FactionNames = { "Al'Ankh", "Emerald Archipelago", "Aestrin" };
        private static readonly EquipmentFilter[] FilterOrder =
        {
            EquipmentFilter.All, EquipmentFilter.Tools, EquipmentFilter.Supplies,
            EquipmentFilter.Furniture, EquipmentFilter.Cargo, EquipmentFilter.ModsSmall,
            EquipmentFilter.ModsLarge, EquipmentFilter.Selected
        };
        private static readonly string[] FilterLabels =
        {
            "All", "Tools", "Food", "Decor", "Cargo", "Mod S", "Mod L", "Chosen"
        };
        private static readonly string[] FilterDescriptions =
        {
            "Show all available vanilla and mod items.",
            "Navigation instruments, lanterns, maps, rods and tools.",
            "Crated food and barrels first, then single food, drinks, stoves and smokers.",
            "Furniture, beds, drying racks and decor.",
            "Bulk trade cargo crates and barrels.",
            "Small and inventory items added by mods.",
            "Large items and furniture added by mods.",
            "Items currently in your starting loadout."
        };
        private const int EquipmentRows = 8;
        private MenuUi owner;
        private StartingOptionsSettings draft;
        private GameObject contentRoot;
        private GameObject moneyPage;
        private GameObject reputationPage;
        private GameObject equipmentPage;
        private GameObject spawnPage;
        private GameObject randomPage;
        private GameObject modsPage;
        private MenuUiButton randomOpen;
        private MenuUiButton randomToggle;
        // The random loadout settings replace the item list within the Equipment tab.
        private bool showingRandom;
        // When random loadout is on, the Equipment list toggles between exclusions and guaranteed items.
        private bool showingGuaranteed;
        private MenuUiButton randomModItems;
        private MenuUiButton randomMultiples;
        private StartingOptionsSlider randomBudget;
        private TextMesh randomBudgetLabel;
        private MenuUiButton seasonButton;
        private MenuUiButton sailDamageButton;
        private MenuUiButton shipShuffleButton;
        private MenuUiButton virtualCrewButton;
        private MenuUiButton shepherdButton;
        private MenuUiButton catButton;
        private MenuUiButton boobyButton;
        private VirtualCrewUi virtualCrewUi;
        private TextMesh message, scenarioNotice;
        private TextMesh multiplierLabel;
        private TextMesh equipmentSummary;
        private readonly MenuUiButton[] currencyFields = new MenuUiButton[4];
        private readonly string[] amounts = new string[4];
        private readonly TextMesh[] reputationLabels = new TextMesh[4];
        private readonly StartingOptionsSlider[] reputationSliders = new StartingOptionsSlider[4];
        private readonly TextMesh[] equipmentRows = new TextMesh[EquipmentRows];
        private readonly MenuUiButton[] equipmentCounts = new MenuUiButton[EquipmentRows];
        private readonly MenuUiButton[] equipmentMinus = new MenuUiButton[EquipmentRows];
        private readonly MenuUiButton[] equipmentPlus = new MenuUiButton[EquipmentRows];
        private MenuUiButton standardSupplies;
        private readonly MenuUiButton[] filterButtons = new MenuUiButton[8];
        private MenuUiButton searchField;
        private MenuUiButton searchClear;
        private StartingOptionsSlider multiplier;
        private MenuUiButton previous;
        private MenuUiButton next;
        private MenuUiButton clearEquipment;
        private MenuUiButton moneyTab;
        private MenuUiButton reputationTab;
        private MenuUiButton equipmentTab;
        private MenuUiButton spawnTab;
        private MenuUiButton modsTab;
        private EquipmentEntry[] equipment = new EquipmentEntry[0];
        private EquipmentEntry[] filteredEquipment = new EquipmentEntry[0];
        private EquipmentFilter equipmentFilter = EquipmentFilter.All;
        private string searchQuery = "";
        private bool focusedSearch;
        private int page;
        private int tab;
        private int focusedCurrency = -1;
        private int focusedEquipment = -1;
        private string equipmentInput = "";
        private int repeatingRow;
        private int repeatingDirection;
        private readonly EquipmentButtonRepeat equipmentRepeat = new EquipmentButtonRepeat();
        private bool selectAll;
        internal bool IsOpen { get; private set; }
        internal bool SpawnTabOpen => IsOpen && tab == 3;

        internal static StartingOptionsUi Create(MenuUi owner, Transform parent)
        {
            var root = new GameObject("New Beginnings Starting Options Editor");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, MenuUi.StartingOptionsOffsetY, 0f);
            var ui = root.AddComponent<StartingOptionsUi>();
            ui.owner = owner;
            ui.Build();
            MenuSlide.AttachVertical(root);
            return ui;
        }

        private GameObject Page(string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(contentRoot.transform, false);
            root.transform.localPosition = Vector3.up * .20f;
            return root;
        }

        private MenuUiButton Button(Transform root, string name, string label,
            float x, float y, float width, float height, Action action)
        {
            var button = owner.MakeButton(root, name, x, y, width, height,
                () => { Blur(); action(); });
            MenuUi.SetButtonText(button, label);
            return button;
        }

        private void Build()
        {
            contentRoot = new GameObject("Starting options content");
            contentRoot.transform.SetParent(transform, false);
            owner.AddScroll(contentRoot.transform, "Starting options scroll", MenuScroll.Variant.OpenScroll,
                .09f, 6.15f, 2.70f);
            MenuSlide.AttachVertical(contentRoot);
            var content = contentRoot.transform;
            owner.MakeLabel(content, "Starting options title", "Starting Options", 0f, .99f, .016f);
            scenarioNotice = owner.MakeLabel(content, "Scenario presets", "", 0f, .88f, .007f);
            if (ModIntegrations.HasAny)
            {
                moneyTab = Button(content, "Money tab", "Money", -1.66f, .75f, .64f, .47f, () => ShowTab(0));
                reputationTab = Button(content, "Reputation tab", "Reputation", -.93f, .75f, .76f, .47f, () => ShowTab(1));
                equipmentTab = Button(content, "Items & Cargo tab", "Items & Cargo", -.02f, .75f, 1.00f, .47f, () => { showingRandom = false; ShowTab(2); });
                MenuUi.ButtonText(equipmentTab).transform.localScale = Vector3.one * .0115f;
                spawnTab = Button(content, "Spawn tab", "Spawn", .88f, .75f, .68f, .47f, () => ShowTab(3));
                modsTab = Button(content, "Mods tab", "Mods", 1.60f, .75f, .64f, .47f, () => ShowTab(4));
            }
            else
            {
                moneyTab = Button(content, "Money tab", "Money", -1.54f, .75f, .74f, .47f, () => ShowTab(0));
                reputationTab = Button(content, "Reputation tab", "Reputation", -.62f, .75f, .88f, .47f, () => ShowTab(1));
                equipmentTab = Button(content, "Items & Cargo tab", "Items & Cargo", .44f, .75f, 1.12f, .47f, () => { showingRandom = false; ShowTab(2); });
                MenuUi.ButtonText(equipmentTab).transform.localScale = Vector3.one * .012f;
                spawnTab = Button(content, "Spawn tab", "Spawn", 1.50f, .75f, .76f, .47f, () => ShowTab(3));
            }
            message = owner.MakeLabel(content, "Starting options message", "", 0f, -.78f, .009f);
            // On the random loadout page, Done returns to the equipment list.
            Button(content, "Save starting options", "Done", 0f, -.97f, .82f, .64f, Done);
            spawnPage = Page("Spawn");
            owner.BuildSpawnOptions(spawnPage.transform);
            if (ModIntegrations.HasAny) BuildModsPage();

            moneyPage = Page("Money");
            multiplierLabel = owner.MakeLabel(moneyPage.transform, "Money multiplier value", "", 0f, .33f, .012f);
            multiplier = Slider(moneyPage.transform, "Starting money multiplier", 0f, .14f, 2.7f, 100f, .1f,
                value => { draft.CurrencyMultiplier = value; RefreshMoney(); });
            owner.MakeLabel(moneyPage.transform, "Money override explanation", "Custom amounts override multiplier setting", 0f, -.08f, .009f);
            for (var i = 0; i < 4; i++)
            {
                var index = i;
                var x = i % 2 == 0 ? -1.0f : 1.0f;
                var y = -.25f - .27f * (i / 2);
                owner.MakeLabel(moneyPage.transform, "Currency name " + i, PlayerGold.GetCurrencyName(i), x, y, .010f);
                currencyFields[i] = owner.MakeButton(moneyPage.transform, "Currency amount " + i,
                    x, y - .12f, 1.65f, .40f, () => Focus(index));
                currencyFields[i].description = "Enter a whole amount or leave blank. The multiplier affects only your starting region's currency. Zero is allowed.";
            }

            reputationPage = Page("Reputation");
            for (var i = 0; i < 4; i++)
            {
                var index = i;
                var y = .29f - .27f * i;
                reputationLabels[i] = owner.MakeLabel(reputationPage.transform, "Reputation value " + i,
                    "", -1.02f, y, .010f);
                reputationSliders[i] = Slider(reputationPage.transform, "Reputation slider " + i,
                    .80f, y, 1.58f, 10f, 1f, value =>
                    {
                        if (index == 0) draft.StartingReputation = Mathf.RoundToInt(value);
                        else draft.FactionReputation[index - 1] = Mathf.RoundToInt(value);
                        RefreshReputation();
                    });
            }
            owner.MakeLabel(reputationPage.transform, "Reputation explanation",
                "Regional levels override the starting region level", 0f, -.69f, .009f);

            randomPage = Page("Random Loadout");
            randomToggle = Button(randomPage.transform, "Random loadout", "", 0f, .36f, 2.4f, .40f,
                () => { draft.RandomLoadout = !draft.RandomLoadout; RefreshRandom(); });
            randomToggle.description = "Replace your chosen equipment and standard supplies with random equipment rolled when the game starts.";
            randomBudgetLabel = owner.MakeLabel(randomPage.transform, "Random budget value", "", 0f, .17f, .012f);
            randomBudget = Slider(randomPage.transform, "Random loadout budget", 0f, -.02f, 2.7f,
                StartingOptionsSettings.MaximumRandomBudget, 100f,
                value => { draft.RandomBudget = Mathf.RoundToInt(value); RefreshRandom(); });
            randomModItems = Button(randomPage.transform, "Random mod items", "", -.78f, -.27f, 1.45f, .38f,
                () => { draft.RandomModItems = !draft.RandomModItems; RefreshRandom(); });
            randomModItems.description = "Allow equipment added by other mods in the roll.";
            randomMultiples = Button(randomPage.transform, "Random multiples", "", .78f, -.27f, 1.45f, .38f,
                () => { draft.RandomMultiples = !draft.RandomMultiples; RefreshRandom(); });
            randomMultiples.description = "Allow the roll to pick the same item more than once.";
            owner.MakeLabel(randomPage.transform, "Random loadout guarantees",
                "A compass, a barrel of water and a food crate are always included.", 0f, -.50f, .009f);
            owner.MakeLabel(randomPage.transform, "Random loadout exclusions",
                "Exclude or guarantee items in the equipment list.", 0f, -.61f, .009f);

            equipmentPage = Page("Additional Equipment");
            // Standard supplies and Random loadout flank the Done button at the bottom.
            standardSupplies = Button(equipmentPage.transform, "Standard starter supplies", "", -1.24f, -1.17f, 1.48f, .44f, () =>
            {
                if (draft.RandomLoadout) showingGuaranteed = !showingGuaranteed;
                else draft.StandardSupplies = !draft.StandardSupplies;
                RefreshEquipment();
            });
            randomOpen = Button(equipmentPage.transform, "Random loadout settings", "", 1.24f, -1.17f, 1.48f, .44f,
                () => { showingRandom = true; ShowTab(2); });
            randomOpen.description = "Roll random equipment within a budget instead of choosing it.";
            standardSupplies.description = "Include the normal regional supplies, or start with only your chosen equipment.";
            for (var i = 0; i < FilterOrder.Length; i++)
            {
                var filter = FilterOrder[i];
                var col = i % 4;
                var row = i / 4;
                var x = -1.26f + col * .84f;
                var y = .40f - row * .17f;
                filterButtons[i] = Button(equipmentPage.transform, "Filter " + FilterLabels[i], FilterLabels[i],
                    x, y, .78f, .26f, () =>
                    {
                        equipmentFilter = filter;
                        page = 0;
                        RefreshEquipment();
                    });
                filterButtons[i].description = FilterDescriptions[i];
                MenuUi.ButtonText(filterButtons[i]).transform.localScale = Vector3.one * .0095f;
            }
            searchField = owner.MakeButton(equipmentPage.transform, "Equipment search", -.17f, .07f, 2.75f, .25f, FocusSearch);
            searchField.description = "Click and type to filter items by name or mod.";
            searchClear = Button(equipmentPage.transform, "Clear equipment search", "X", 1.41f, .07f, .30f, .25f, () =>
            {
                searchQuery = "";
                page = 0;
                RefreshEquipment();
            });
            searchClear.description = "Clear the search filter.";
            equipmentSummary = owner.MakeLabel(equipmentPage.transform, "Additional equipment count", "", 0f, -.03f, .0085f);
            for (var i = 0; i < EquipmentRows; i++)
            {
                var row = i;
                var x = i % 2 == 0 ? -1.01f : 1.01f;
                var y = -.13f - .18f * (i / 2);
                equipmentRows[i] = owner.MakeLabel(equipmentPage.transform, "Equipment name " + i, "", x, y, .010f);
                equipmentMinus[i] = Button(equipmentPage.transform, "Equipment decrease " + i, "-",
                    x - .50f, y - .090f, .28f, .26f, () => BeginEquipmentRepeat(row, -1));
                equipmentCounts[i] = owner.MakeButton(equipmentPage.transform, "Equipment quantity " + i,
                    x, y - .090f, .62f, .26f, () => EquipmentQuantityClicked(row));
                equipmentCounts[i].description = "Enter a whole quantity. Zero removes this item from your loadout.";
                equipmentPlus[i] = Button(equipmentPage.transform, "Equipment increase " + i, "+",
                    x + .50f, y - .090f, .28f, .26f, () => BeginEquipmentRepeat(row, 1));
            }
            previous = Button(equipmentPage.transform, "Previous equipment page", "<", -1.45f, -.90f, .44f, .42f,
                () => { page--; RefreshEquipment(); });
            next = Button(equipmentPage.transform, "Next equipment page", ">", 1.45f, -.90f, .44f, .42f,
                () => { page++; RefreshEquipment(); });
            clearEquipment = Button(equipmentPage.transform, "Clear additional equipment", "Clear selection", 0f, -.90f, 1.35f, .42f,
                ClearEquipmentSelection);
        }

        private void BuildModsPage()
        {
            modsPage = Page("Mods");
            var y = .34f;
            if (ModIntegrations.HasClimate)
            {
                seasonButton = Button(modsPage.transform, "Starting season", "", 0f, y, 2.60f, .38f, () =>
                {
                    draft.StartingSeason = (draft.StartingSeason + 1) % StartingOptionsSettings.SeasonNames.Length;
                    RefreshMods();
                });
                seasonButton.description = "Choose the starting season for Climate. Selecting a season advances the starting day to match.";
                y -= .22f;
            }
            if (ModIntegrations.HasSailDamage)
            {
                sailDamageButton = Button(modsPage.transform, "Starting sail damage", "", 0f, y, 2.60f, .38f, () =>
                {
                    var levels = StartingOptionsSettings.ValidSailDamageLevels;
                    var current = Array.IndexOf(levels, draft.StartingSailDamage);
                    draft.StartingSailDamage = levels[(current + 1) % levels.Length];
                    RefreshMods();
                });
                sailDamageButton.description = "Set starting sail wear for Sail Damage (Off, 25%, 50% or 75%).";
                y -= .22f;
            }
            if (ModIntegrations.HasShipShuffle)
            {
                shipShuffleButton = Button(modsPage.transform, "Ship Shuffle", "", 0f, y, 2.60f, .38f, () =>
                {
                    ModIntegrations.SetShipShuffleEnabled(!ModIntegrations.GetShipShuffleEnabled());
                    RefreshMods();
                });
                shipShuffleButton.description = "Toggle Ship Shuffle on or off for new games.";
                y -= .22f;
            }
            if (ModIntegrations.HasVirtualCrew)
            {
                virtualCrewUi = VirtualCrewUi.Create(owner, transform, () =>
                {
                    contentRoot.SetActive(true);
                    RefreshMods();
                });
                virtualCrewButton = Button(modsPage.transform, "Virtual Crew", "", 0f, y, 2.60f, .38f, () =>
                {
                    if (draft == null || virtualCrewUi == null) return;
                    contentRoot.SetActive(false);
                    virtualCrewUi.Open(draft.VirtualCrew);
                });
                virtualCrewButton.description = "Create and customize starting crew members for Virtual Crew.";
                y -= .22f;
            }
            if (ModIntegrations.HasFurstMate)
            {
                owner.MakeLabel(modsPage.transform, "Starting pets header", "Starting pets (FurstMate)", 0f, y + .04f, .010f);
                y -= .10f;
                shepherdButton = Button(modsPage.transform, "Start with Shepherd", "", -1.02f, y, .96f, .40f, () =>
                {
                    draft.StartWithShepherd = !draft.StartWithShepherd;
                    RefreshMods();
                });
                shepherdButton.description = "Start with an Aestrin Shepherd aboard your boat.";
                catButton = Button(modsPage.transform, "Start with Cat", "", 0f, y, .96f, .40f, () =>
                {
                    draft.StartWithCat = !draft.StartWithCat;
                    RefreshMods();
                });
                catButton.description = "Start with a Tavern Cat aboard your boat.";
                boobyButton = Button(modsPage.transform, "Start with Booby", "", 1.02f, y, .96f, .40f, () =>
                {
                    draft.StartWithBooby = !draft.StartWithBooby;
                    RefreshMods();
                });
                boobyButton.description = "Start with a tamed Wild Booby aboard your boat.";
            }
        }

        private void RefreshMods()
        {
            if (draft == null || modsPage == null) return;
            if (seasonButton != null)
            {
                MenuUi.SetButtonText(seasonButton, "Climate starting season: " + StartingOptionsSettings.SeasonNames[draft.StartingSeason]);
                MenuUi.ButtonText(seasonButton).transform.localScale = Vector3.one * .011f;
            }
            if (sailDamageButton != null)
            {
                var scenarioDefault = Plugin.Instance?.ActiveScenario?.DefaultSailDamage ?? 0;
                var label = draft.StartingSailDamage == 0
                    ? (scenarioDefault > 0 ? scenarioDefault + "% (default)" : "Off")
                    : draft.StartingSailDamage + "%";
                MenuUi.SetButtonText(sailDamageButton, "Starting Sail Damage: " + label);
                MenuUi.ButtonText(sailDamageButton).transform.localScale = Vector3.one * .011f;
            }
            if (shipShuffleButton != null)
            {
                MenuUi.SetButtonText(shipShuffleButton, "Ship Shuffle: " + (ModIntegrations.GetShipShuffleEnabled() ? "On" : "Off"));
                MenuUi.ButtonText(shipShuffleButton).transform.localScale = Vector3.one * .011f;
            }
            if (virtualCrewButton != null)
            {
                var count = draft.VirtualCrew.Count;
                var label = count == 0 ? "None" : count == 1 ? "1 crew" : count + " crew";
                MenuUi.SetButtonText(virtualCrewButton, "Virtual Crew: " + label);
                MenuUi.ButtonText(virtualCrewButton).transform.localScale = Vector3.one * .011f;
            }
            if (shepherdButton != null)
            {
                MenuUi.SetButtonText(shepherdButton, (draft.StartWithShepherd ? "[x] " : "[ ] ") + "Shepherd");
                MenuUi.ButtonText(shepherdButton).transform.localScale = Vector3.one * .010f;
            }
            if (catButton != null)
            {
                MenuUi.SetButtonText(catButton, (draft.StartWithCat ? "[x] " : "[ ] ") + "Cat");
                MenuUi.ButtonText(catButton).transform.localScale = Vector3.one * .010f;
            }
            if (boobyButton != null)
            {
                MenuUi.SetButtonText(boobyButton, (draft.StartWithBooby ? "[x] " : "[ ] ") + "Booby");
                MenuUi.ButtonText(boobyButton).transform.localScale = Vector3.one * .010f;
            }
        }

        private StartingOptionsSlider Slider(Transform parent, string name, float x, float y,
            float width, float maximum, float step, Action<float> change)
        {
            var button = Button(parent, name, "", x, y, width, .38f, () => { });
            var slider = button.gameObject.AddComponent<StartingOptionsSlider>();
            slider.Button = button;
            slider.Maximum = maximum;
            slider.Step = step;
            slider.Changed = change;
            slider.InitializeVisuals();
            button.Hit = slider.Activate;
            var decrease = Button(parent, name + " decrease", "-", x - width / 2f - .16f, y, .25f, .38f,
                () => slider.Nudge(-1));
            var increase = Button(parent, name + " increase", "+", x + width / 2f + .16f, y, .25f, .38f,
                () => slider.Nudge(1));
            MenuUi.ButtonText(decrease).transform.localScale = Vector3.one * .012f;
            MenuUi.ButtonText(increase).transform.localScale = Vector3.one * .012f;
            return slider;
        }

        internal void Open()
        {
            if (IsOpen || Plugin.Instance?.StartOptions == null) return;
            var scenario = Plugin.Instance.ActiveScenario;
            scenarioNotice.text = "";
            draft = Plugin.Instance.StartOptions.Copy();
            for (var i = 0; i < amounts.Length; i++)
                amounts[i] = AmountText(draft.CurrencyOverrides[i]);
            equipment = AdditionalEquipment.GetCatalog().OrderBy(entry => entry.IsModded)
                .ThenBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
            equipmentFilter = EquipmentFilter.All;
            searchQuery = "";
            focusedSearch = false;
            IsOpen = true;
            page = 0;
            focusedCurrency = -1;
            focusedEquipment = -1;
            equipmentRepeat.Stop();
            showingRandom = false;
            showingGuaranteed = false;
            owner.ShowStartingOptions(true);
            contentRoot.SetActive(true);
            gameObject.SetActive(true);
            ShowTab(0);
        }

        private void Done()
        {
            if (tab == 2 && showingRandom) { showingRandom = false; ShowTab(2); }
            else Close(true);
        }

        // Escape (MenuUi.StepBack): the Virtual Crew page first, then typing, then Done.
        internal void StepBack()
        {
            if (virtualCrewUi != null && virtualCrewUi.IsOpen) virtualCrewUi.StepBack();
            else if (focusedCurrency >= 0 || focusedEquipment >= 0 || focusedSearch) Blur();
            else Done();
        }

        internal void Close(bool save)
        {
            if (!IsOpen) return;
            if (virtualCrewUi != null && virtualCrewUi.IsOpen) virtualCrewUi.Close();
            owner.CloseExclusions();
            Blur();
            if (save)
            {
                if (!ReadAmounts())
                {
                    message.text = "Enter whole amounts between 0 and " + int.MaxValue + ".";
                    return;
                }
                if (!draft.TryValidate(out var reason))
                {
                    message.text = reason;
                    return;
                }
                Plugin.Instance.StartOptions.ReplaceWith(draft);
                Plugin.Instance.SaveStartingOptions();
            }
            IsOpen = false;
            draft = null;
            gameObject.SetActive(false);
            owner.ShowStartingOptions(false);
        }

        // Settings changed outside this panel: reload it from the saved values and discard pending edits.
        internal void ApplyExternalChange()
        {
            var saved = Plugin.Instance?.StartOptions;
            if (!IsOpen || saved == null) return;
            if (virtualCrewUi != null && virtualCrewUi.IsOpen) virtualCrewUi.Close();
            draft = saved.Copy();
            for (var i = 0; i < amounts.Length; i++)
                amounts[i] = AmountText(draft.CurrencyOverrides[i]);
            // ShowTab blurs any focused field, which would otherwise rewrite the draft from its text.
            ShowTab(tab);
        }

        private static string AmountText(int? amount) =>
            amount?.ToString(CultureInfo.InvariantCulture) ?? "";

        private void OnDisable()
        {
            focusedCurrency = -1;
            focusedEquipment = -1;
            focusedSearch = false;
            equipmentRepeat.Stop();
            selectAll = false;
            if (IsOpen) Close(false);
        }

        private void ShowTab(int index)
        {
            var previousTab = tab;
            var previousRandom = showingRandom;
            Blur();
            tab = index;
            moneyPage.SetActive(tab == 0);
            reputationPage.SetActive(tab == 1);
            spawnPage.SetActive(tab == 3);
            if (modsPage != null) modsPage.SetActive(tab == 4);
            equipmentPage.SetActive(tab == 2 && !showingRandom);
            randomPage.SetActive(tab == 2 && showingRandom);
            SlideTabPage(previousTab, previousRandom);
            MenuUi.SetEnabled(moneyTab, tab != 0);
            MenuUi.SetEnabled(reputationTab, tab != 1);
            MenuUi.SetEnabled(equipmentTab, tab != 2 || showingRandom);
            MenuUi.SetEnabled(spawnTab, tab != 3);
            if (modsTab != null) MenuUi.SetEnabled(modsTab, tab != 4);
            message.text = "";
            RefreshMoney();
            RefreshReputation();
            RefreshEquipment();
            RefreshRandom();
            RefreshMods();
            owner.RefreshSpawnOptions();
        }

        private void SlideTabPage(int previousTab, bool previousRandom)
        {
            if (tab == previousTab && showingRandom == previousRandom) return;
            var active = tab == 0 ? moneyPage
                : tab == 1 ? reputationPage
                : tab == 2 ? (showingRandom ? randomPage : equipmentPage)
                : tab == 3 ? spawnPage
                : modsPage;
            if (active == null) return;
            MenuSlide.PlayTab(active, tab == previousTab ? (showingRandom ? 1 : -1) : (tab > previousTab ? 1 : -1));
        }

        private void RefreshRandom()
        {
            if (draft == null) return;
            MenuUi.SetButtonText(randomToggle, "Random loadout: " + (draft.RandomLoadout ? "On" : "Off"));
            MenuUi.ButtonText(randomToggle).transform.localScale = Vector3.one * .011f;
            randomBudget.Set(draft.RandomBudget);
            randomBudgetLabel.text = "Budget: " + draft.RandomBudget.ToString(CultureInfo.InvariantCulture);
            randomBudgetLabel.color = draft.RandomLoadout ? new Color(.06f, .035f, .02f, 1f) : new Color(.30f, .23f, .19f, 1f);
            MenuUi.SetButtonText(randomModItems, (draft.RandomModItems ? "[x] " : "[ ] ") + "Mod items");
            MenuUi.SetButtonText(randomMultiples, (draft.RandomMultiples ? "[x] " : "[ ] ") + "Multiples");
            MenuUi.SetEnabled(randomModItems, draft.RandomLoadout);
            MenuUi.SetEnabled(randomMultiples, draft.RandomLoadout);
        }

        private bool EditingGuaranteed => draft != null && draft.RandomLoadout && showingGuaranteed;
        private System.Collections.Generic.Dictionary<string, int> ActiveQuantities =>
            EditingGuaranteed ? draft.RandomGuaranteed : draft.EquipmentQuantities;

        private void EquipmentQuantityClicked(int row)
        {
            if (draft == null || !draft.RandomLoadout || showingGuaranteed) { FocusEquipment(row); return; }
            var index = EquipmentPageStart + row;
            if (index < 0 || index >= EquipmentPageEnd) return;
            var key = filteredEquipment[index].Key;
            if (!draft.RandomExclusions.Remove(key)) draft.RandomExclusions.Add(key);
            RefreshEquipment();
        }

        internal void ShowExclusionEditor(bool visible)
        {
            Blur();
            // Keep this component active so nested editing preserves its draft.
            contentRoot.SetActive(!visible);
        }

        private void RefreshMoney()
        {
            multiplier.Set(draft.CurrencyMultiplier);
            multiplierLabel.text = "Starting money: " + draft.CurrencyMultiplier.ToString("0.0", CultureInfo.InvariantCulture) + "x";
            for (var i = 0; i < amounts.Length; i++)
            {
                var value = amounts[i].Length == 0 ? "No override" : amounts[i];
                if (focusedCurrency == i) value = (selectAll ? "[" + amounts[i] + "]" : amounts[i]) + "|";
                MenuUi.SetButtonText(currencyFields[i], value);
                MenuUi.ButtonText(currencyFields[i]).transform.localScale = Vector3.one * .012f;
            }
        }

        private void RefreshReputation()
        {
            for (var i = 0; i < reputationSliders.Length; i++)
            {
                var value = i == 0 ? draft.StartingReputation : draft.FactionReputation[i - 1];
                reputationSliders[i].Set(value);
                reputationLabels[i].text = (i == 0 ? "Starting region" : FactionNames[i - 1]) + "\n" +
                    (value == 0 ? "Default" : "Level " + value);
            }
        }

        private int EquipmentPageCount => Math.Max(1, (filteredEquipment.Length + EquipmentRows - 1) / EquipmentRows);
        private int EquipmentPageStart => page * EquipmentRows;
        private int EquipmentPageEnd => Math.Min(EquipmentPageStart + EquipmentRows, filteredEquipment.Length);

        internal static EquipmentEntry[] FilterEquipment(
            EquipmentEntry[] catalog,
            EquipmentFilter filter,
            string search,
            Dictionary<string, int> activeQuantities,
            HashSet<string> randomExclusions,
            bool excludeMode)
        {
            if (catalog == null || catalog.Length == 0) return Array.Empty<EquipmentEntry>();
            var query = (search ?? "").Trim();
            var result = new System.Collections.Generic.List<EquipmentEntry>(catalog.Length);
            for (var i = 0; i < catalog.Length; i++)
            {
                var entry = catalog[i];
                if (!MatchesFilter(entry, filter, activeQuantities, randomExclusions, excludeMode)) continue;
                if (query.Length > 0 && !MatchesSearch(entry, query)) continue;
                result.Add(entry);
            }
            if (filter == EquipmentFilter.Supplies)
            {
                // Show crated/barrelled food and drink first, then single items.
                return result
                    .OrderByDescending(e => e.IsCrateOrBarrel)
                    .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            return result.ToArray();
        }

        private static bool MatchesFilter(
            EquipmentEntry entry,
            EquipmentFilter filter,
            Dictionary<string, int> activeQuantities,
            HashSet<string> randomExclusions,
            bool excludeMode)
        {
            switch (filter)
            {
                case EquipmentFilter.All: return true;
                case EquipmentFilter.Tools: return !entry.IsModded && entry.Category == EquipmentCategory.Tools;
                case EquipmentFilter.Supplies: return !entry.IsModded && entry.Category == EquipmentCategory.Supplies;
                case EquipmentFilter.Furniture: return !entry.IsModded && entry.Category == EquipmentCategory.Furniture;
                case EquipmentFilter.Cargo: return !entry.IsModded && (entry.Category == EquipmentCategory.Cargo || entry.AlsoInCargo);
                case EquipmentFilter.ModsSmall: return entry.IsModded && !entry.IsBig;
                case EquipmentFilter.ModsLarge: return entry.IsModded && entry.IsBig;
                case EquipmentFilter.Selected:
                    if (excludeMode) return randomExclusions != null && randomExclusions.Contains(entry.Key);
                    return activeQuantities != null && activeQuantities.TryGetValue(entry.Key, out var qty) && qty > 0;
                default: return true;
            }
        }

        private static bool MatchesSearch(EquipmentEntry entry, string query)
        {
            if (entry.DisplayName != null && entry.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(entry.SourceName) && entry.SourceName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        private void RefreshEquipment()
        {
            var random = draft.RandomLoadout;
            var excludeMode = random && !showingGuaranteed;
            var quantities = ActiveQuantities;
            filteredEquipment = FilterEquipment(equipment, equipmentFilter, searchQuery, quantities, draft.RandomExclusions, excludeMode);
            var pages = EquipmentPageCount;
            page = (page % pages + pages) % pages;

            for (var i = 0; i < filterButtons.Length; i++)
            {
                var filter = FilterOrder[i];
                var label = filter == EquipmentFilter.Selected && excludeMode ? "Excl." : FilterLabels[i];
                MenuUi.SetButtonText(filterButtons[i], label);
                MenuUi.ButtonText(filterButtons[i]).transform.localScale = Vector3.one * .0095f;
                MenuUi.SetEnabled(filterButtons[i], equipmentFilter != filter);
            }

            var searchDisplay = focusedSearch
                ? "Search: " + (selectAll ? "[" + searchQuery + "]" : searchQuery) + "|"
                : (searchQuery.Length == 0 ? "Search items..." : "Search: " + searchQuery);
            MenuUi.SetButtonText(searchField, searchDisplay);
            MenuUi.ButtonText(searchField).transform.localScale = Vector3.one * .0095f;
            MenuUi.ButtonText(searchField).color = (!focusedSearch && searchQuery.Length == 0)
                ? new Color(.30f, .23f, .19f, 1f) : new Color(.06f, .035f, .02f, 1f);
            MenuUi.SetEnabled(searchClear, searchQuery.Length > 0);
            MenuUi.ButtonText(searchClear).transform.localScale = Vector3.one * .0095f;

            var filterName = FilterLabels[Array.IndexOf(FilterOrder, equipmentFilter)];
            equipmentSummary.text = filterName + " (" + filteredEquipment.Length + ")" +
                " - page " + (page + 1) + "/" + pages + " - " + (excludeMode
                    ? draft.RandomExclusions.Count + " excluded"
                    : EditingGuaranteed
                    ? draft.RandomGuaranteedTotal + " guaranteed"
                    : draft.EquipmentTotal + " chosen");
            var atSea = Plugin.Instance?.ActiveScenario?.AtSea == true;
            MenuUi.SetButtonText(standardSupplies, random
                ? (showingGuaranteed ? "List: Guaranteed" : "List: Exclusions")
                : atSea ? "Standard supplies: unavailable"
                : "Standard supplies: " + (draft.StandardSupplies ? "On" : "Off"));
            standardSupplies.description = random
                ? "Switch between excluding items from the random roll and guaranteeing items that always spawn."
                : "Include the normal regional supplies, or start with only your chosen equipment.";
            MenuUi.SetButtonText(randomOpen, "Random loadout: " + (random ? "On" : "Off") + " >");
            MenuUi.ButtonText(randomOpen).transform.localScale = Vector3.one * .010f;
            MenuUi.SetEnabled(standardSupplies, random || !atSea);
            MenuUi.ButtonText(standardSupplies).transform.localScale = Vector3.one * .010f;
            for (var row = 0; row < EquipmentRows; row++)
            {
                var index = EquipmentPageStart + row;
                var visible = index < EquipmentPageEnd;
                equipmentRows[row].gameObject.SetActive(visible);
                equipmentCounts[row].transform.parent.gameObject.SetActive(visible);
                equipmentMinus[row].transform.parent.gameObject.SetActive(visible);
                equipmentPlus[row].transform.parent.gameObject.SetActive(visible);
                if (index >= EquipmentPageEnd) continue;
                var entry = filteredEquipment[index];
                quantities.TryGetValue(entry.Key, out var quantity);
                equipmentRows[row].text = entry.DisplayName;
                equipmentMinus[row].transform.parent.gameObject.SetActive(visible && !excludeMode);
                equipmentPlus[row].transform.parent.gameObject.SetActive(visible && !excludeMode);
                if (excludeMode)
                {
                    var excluded = draft.RandomExclusions.Contains(entry.Key);
                    MenuUi.SetButtonText(equipmentCounts[row], excluded ? "Excluded" : "Allowed");
                    MenuUi.ButtonText(equipmentCounts[row]).transform.localScale = Vector3.one * .0085f;
                    MenuUi.ButtonText(equipmentCounts[row]).color = excluded ? new Color(.30f, .23f, .19f, 1f) : new Color(.06f, .035f, .02f, 1f);
                    equipmentCounts[row].description = (excluded ? "Allow " : "Exclude ") + entry.DisplayName + " in the random roll.";
                    equipmentRows[row].transform.localScale = Vector3.one *
                        (.010f * Mathf.Min(1f, 26f / Math.Max(26, entry.DisplayName.Length)));
                    continue;
                }
                equipmentCounts[row].description = EditingGuaranteed
                    ? "Enter a whole quantity guaranteed to spawn with Random loadout. Zero removes the guarantee."
                    : "Enter a whole quantity. Zero removes this item from your loadout.";
                MenuUi.ButtonText(equipmentCounts[row]).color = new Color(.06f, .035f, .02f, 1f);
                equipmentRows[row].transform.localScale = Vector3.one *
                    (.010f * Mathf.Min(1f, 26f / Math.Max(26, entry.DisplayName.Length)));
                var countText = focusedEquipment == row ?
                    (selectAll ? "[" + equipmentInput + "]" : equipmentInput) + "|" : quantity.ToString(CultureInfo.InvariantCulture);
                MenuUi.SetButtonText(equipmentCounts[row], countText);
                MenuUi.ButtonText(equipmentCounts[row]).transform.localScale = Vector3.one *
                    (.010f * Mathf.Min(1f, 7f / Math.Max(7, countText.Length)));
                MenuUi.SetEnabled(equipmentMinus[row], quantity > 0);
                MenuUi.SetEnabled(equipmentPlus[row], quantity < int.MaxValue);
                foreach (var button in new[] { equipmentMinus[row], equipmentPlus[row] })
                {
                    MenuUi.ButtonText(button).transform.localScale = Vector3.one * .010f;
                    button.lookText = entry.DisplayName;
                    button.description = (entry.IsModded ? entry.SourceName + ": " : "") + entry.DisplayName;
                }
            }
            MenuUi.SetEnabled(previous, pages > 1);
            MenuUi.SetEnabled(next, pages > 1);
            if (equipment.Length == 0) equipmentSummary.text = "No additional equipment is available yet.";
            var unavailable = UnavailableEquipmentKeys();
            MenuUi.SetButtonText(clearEquipment, excludeMode ? "Clear exclusions"
                : EditingGuaranteed ? "Clear guaranteed"
                : unavailable.Length > 0 ? "Clear unavailable" : "Clear selection");
            clearEquipment.description = excludeMode ? "Allow every item in the random roll."
                : EditingGuaranteed ? "Remove all guaranteed random-loadout items."
                : unavailable.Length > 0
                ? "Remove unavailable equipment selections and keep the rest."
                : "Remove all additional equipment selections.";
            if (tab == 2)
                message.text = !random && unavailable.Length > 0
                    ? unavailable.Length + " selected items unavailable. Clear unavailable to remove them."
                    : "";
        }

        private string[] UnavailableEquipmentKeys() => draft.EquipmentQuantities.Keys
            .Except(equipment.Select(entry => entry.Key), StringComparer.Ordinal).ToArray();

        private void ClearEquipmentSelection()
        {
            if (draft.RandomLoadout)
            {
                if (showingGuaranteed) draft.RandomGuaranteed.Clear();
                else draft.RandomExclusions.Clear();
                RefreshEquipment();
                return;
            }
            var unavailable = UnavailableEquipmentKeys();
            if (unavailable.Length == 0) draft.EquipmentQuantities.Clear();
            else foreach (var key in unavailable) draft.EquipmentQuantities.Remove(key);
            RefreshEquipment();
        }

        private void ChangeEquipment(int row, int direction)
        {
            var index = EquipmentPageStart + row;
            if (index < 0 || index >= EquipmentPageEnd) return;
            var key = filteredEquipment[index].Key;
            var quantities = ActiveQuantities;
            quantities.TryGetValue(key, out var quantity);
            if (direction > 0 && quantity == int.MaxValue || direction < 0 && quantity == 0) return;
            quantity += direction;
            if (quantity == 0) quantities.Remove(key);
            else quantities[key] = quantity;
            RefreshEquipment();
        }

        private void Focus(int index)
        {
            Blur();
            focusedCurrency = index;
            selectAll = true;
            RefreshMoney();
        }

        private void FocusSearch()
        {
            Blur();
            focusedSearch = true;
            selectAll = searchQuery.Length > 0;
            RefreshEquipment();
        }

        private void Blur()
        {
            focusedCurrency = -1;
            focusedEquipment = -1;
            focusedSearch = false;
            equipmentRepeat.Stop();
            selectAll = false;
            if (draft != null) { RefreshMoney(); RefreshEquipment(); }
        }

        private void BeginEquipmentRepeat(int row, int direction)
        {
            ChangeEquipment(row, direction);
            repeatingRow = row;
            repeatingDirection = direction;
            var button = direction > 0 ? equipmentPlus[row] : equipmentMinus[row];
            if (!button.unclickable && Application.isFocused && Input.GetMouseButton(0)) equipmentRepeat.Start(Time.realtimeSinceStartup);
        }

        private void FocusEquipment(int row)
        {
            Blur();
            var index = EquipmentPageStart + row;
            if (index < 0 || index >= EquipmentPageEnd) return;
            focusedEquipment = row;
            ActiveQuantities.TryGetValue(filteredEquipment[index].Key, out var quantity);
            equipmentInput = quantity.ToString(CultureInfo.InvariantCulture);
            selectAll = true;
            RefreshEquipment();
        }

        internal static bool TryReadQuantity(string text, out int quantity)
        {
            if (string.IsNullOrEmpty(text)) { quantity = 0; return true; }
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out quantity) && quantity >= 0;
        }

        private void SetEquipmentInput(string value)
        {
            if (!TryReadQuantity(value, out var quantity)) return;
            equipmentInput = value;
            var key = filteredEquipment[EquipmentPageStart + focusedEquipment].Key;
            var quantities = ActiveQuantities;
            if (quantity == 0) quantities.Remove(key);
            else quantities[key] = quantity;
        }

        private bool ReadAmounts()
        {
            for (var i = 0; i < amounts.Length; i++)
            {
                if (amounts[i].Length == 0) draft.CurrencyOverrides[i] = null;
                else if (int.TryParse(amounts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                    draft.CurrencyOverrides[i] = value;
                else return false;
            }
            return true;
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (!Application.isFocused) { Blur(); return; }
            var heldButton = repeatingDirection > 0 ? equipmentPlus[repeatingRow] : equipmentMinus[repeatingRow];
            if (equipmentRepeat.Active && (heldButton == null || heldButton.unclickable)) equipmentRepeat.Stop();
            if (equipmentRepeat.Tick(Time.realtimeSinceStartup, Input.GetMouseButton(0), Application.isFocused))
                ChangeEquipment(repeatingRow, repeatingDirection);
            if (tab == 2 && !showingRandom && EquipmentPageCount > 1)
            {
                var scroll = Input.mouseScrollDelta.y;
                if (scroll < -.01f) { Blur(); page++; RefreshEquipment(); }
                else if (scroll > .01f) { Blur(); page--; RefreshEquipment(); }
            }
            // MenuUi.StepBack owns Escape; no typing this frame.
            if (Input.GetKeyDown(KeyCode.Escape)) return;
            if (focusedSearch && tab == 2 && !showingRandom)
            {
                if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.A))
                    selectAll = true;
                var query = searchQuery;
                var changed = false;
                foreach (var character in Input.inputString)
                {
                    if (character == '\n' || character == '\r')
                    {
                        Blur();
                        return;
                    }
                    if (character == '\b')
                    {
                        query = selectAll || query.Length == 0 ? "" : query.Substring(0, query.Length - 1);
                        selectAll = false;
                        changed = true;
                    }
                    else if (!char.IsControl(character) && (selectAll ? 0 : query.Length) < 32)
                    {
                        query = (selectAll ? "" : query) + character;
                        selectAll = false;
                        changed = true;
                    }
                }
                if (Input.GetKeyDown(KeyCode.Delete))
                {
                    query = "";
                    selectAll = false;
                    changed = true;
                }
                if (changed)
                {
                    searchQuery = query;
                    page = 0;
                    RefreshEquipment();
                }
                return;
            }
            var editingEquipment = focusedEquipment >= 0 && tab == 2;
            if (!editingEquipment && (focusedCurrency < 0 || tab != 0)) return;
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                var backwards = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (editingEquipment)
                {
                    var visible = EquipmentPageEnd - EquipmentPageStart;
                    FocusEquipment((focusedEquipment + (backwards ? visible - 1 : 1)) % visible);
                }
                else Focus((focusedCurrency + (backwards ? 3 : 1)) % 4);
                return;
            }
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.A))
                selectAll = true;
            var value = editingEquipment ? equipmentInput : amounts[focusedCurrency];
            var originalValue = value;
            var rejected = false;
            foreach (var character in Input.inputString)
            {
                if (character == '\n' || character == '\r')
                {
                    if (rejected && editingEquipment)
                    {
                        RefreshEquipment();
                        message.text = "Enter a whole number from 0 to " + int.MaxValue + ".";
                        return;
                    }
                    if (editingEquipment) SetEquipmentInput(value);
                    else amounts[focusedCurrency] = value;
                    Blur();
                    return;
                }
                if (character == '\b')
                {
                    value = selectAll || value.Length == 0 ? "" : value.Substring(0, value.Length - 1);
                    selectAll = false;
                }
                else if (character >= '0' && character <= '9')
                {
                    var proposed = (selectAll ? "" : value) + character;
                    if (int.TryParse(proposed, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
                        value = parsed.ToString(CultureInfo.InvariantCulture);
                    else rejected = true;
                    selectAll = false;
                }
            }
            if (Input.GetKeyDown(KeyCode.Delete)) { value = ""; selectAll = false; }
            if (rejected && editingEquipment) value = originalValue;
            if (editingEquipment) { SetEquipmentInput(value); RefreshEquipment(); }
            else { amounts[focusedCurrency] = value; RefreshMoney(); }
            if (rejected) message.text = "Enter a whole number from 0 to " + int.MaxValue + ".";
        }
    }
}
