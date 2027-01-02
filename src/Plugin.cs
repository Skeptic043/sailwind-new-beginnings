using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    [BepInPlugin(Id, "New Beginnings", "1.11.6")]
    [BepInDependency(ScrambledSeasIntegration.Id, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.nandbrew.sailwinddifficulty", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.johngilb.blackbox", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "com.skeptic043.sailwind.newbeginnings";
        private Harmony harmony;
        internal Harmony Harmony => harmony;
        private SelectionConfig selection;
        private StartingOptionsConfig startingOptions;
        private readonly System.Random random = new System.Random();
        private SetupProfiles setupProfiles;
        private MenuUi menuUi;
        internal IEnumerable<object> ProfileControls => menuUi == null
            ? Array.Empty<MonoBehaviour>() : menuUi.GetComponentsInChildren<MonoBehaviour>(true);

        internal static Plugin Instance { get; private set; }
        internal SelectionSettings MainSettings => selection.Settings;
        internal SelectionSettings Settings => selection.Settings;
        internal IndividualExclusions Exclusions => selection.IndividualExclusions;
        internal SelectionOverrides Overrides => selection.Overrides;
        internal StartingOptionsSettings StartOptions => startingOptions.Settings;
        internal Scenario ActiveScenario { get; private set; }
        // Sailwind's own panel is shown for this opening of the new-game menu.
        // Each opening starts from ReplaceNewGameMenu; the menu's buttons
        // switch it for that opening only.
        internal bool NativeMenu { get; set; }
        internal event Action SettingsReloaded;
        internal event Action ProfileChanged;
        private int configWrites;

        private void Awake()
        {
            Instance = this;
            try
            {
                selection = new SelectionConfig(Config);
                startingOptions = new StartingOptionsConfig(Config);
                ProblemReports.Register(Config);
                setupProfiles = new SetupProfiles(System.IO.Path.Combine(Paths.ConfigPath, Id + ".profiles"));
                harmony = new Harmony(Id);
                harmony.PatchAll(typeof(Plugin).Assembly);
                ScrambledSeasIntegration.Initialize(harmony);
                // Subscribe last, so a failed initialization leaves no handler.
                Config.SettingChanged += OnConfigSettingChanged;
                if (FixedStart.CanSelect)
                    Logger.LogInfo("New Beginnings loaded with port and boat selection.");
                else
                    Logger.LogWarning("New Beginnings is inactive for this game build (see the warnings above); Sailwind's normal new-game menu is used.");
            }
            catch (Exception exception)
            {
                // PatchAll may have installed earlier patches before a changed
                // Sailwind method causes a later one to fail. Leave the native
                // start path alone instead of running with an incomplete set.
                Instance = null;
                enabled = false;
                try { harmony?.UnpatchSelf(); }
                catch (Exception unpatchException)
                {
                    Logger.LogError("New Beginnings could not remove its partial patches: " +
                        unpatchException);
                }
                Logger.LogError("New Beginnings disabled after initialization failed; " +
                    "check game/mod compatibility and configuration: " + exception);
            }
        }

        [HarmonyPatch(typeof(StartMenu), "Awake")]
        [HarmonyAfter("com.nandbrew.scrambledseas")]
        private static class MenuPatch
        {
            private static void Postfix(StartMenu __instance)
            {
                var plugin = Instance;
                if (plugin == null) return;
                // An unhooked start sequence or unknown Scrambled Seas build
                // keeps Sailwind's own menu and new game untouched.
                if (!FixedStart.CanSelect) return;
                try
                {
                    plugin.menuUi = MenuUi.Attach(__instance, plugin.Settings, () => plugin.Overrides,
                        plugin.Exclusions,
                        plugin.SaveSelection);
                    if (plugin.menuUi == null)
                        plugin.Warn("Start menu controls could not be attached; saved settings remain available.");
                }
                catch (Exception exception)
                {
                    plugin.Error("Start menu controls could not be built; saved settings remain available.", exception);
                }
            }
        }

        private void SaveSelection() => WriteConfig(() => selection.Save(ActiveScenario));
        internal void SaveStartingOptions() => WriteConfig(() => startingOptions.Save(ActiveScenario));

        internal void ActivateScenario(Scenario scenario)
        {
            ActiveScenario = scenario;
            ReadSetup();
            ProfileChanged?.Invoke();
        }

        internal void DeactivateScenario()
        {
            if (ActiveScenario != null) ActivateScenario(null);
        }

        // Read the shared setup first. Scenario presets live only in the menu
        // objects and are reapplied when loading a profile during a scenario.
        private void ReadSetup()
        {
            selection.Read();
            startingOptions.Read();
            Settings.PortlessOnly = ActiveScenario?.Portless == true;
            Settings.ScenarioBoneIsle = ActiveScenario?.AllowBoneIsle == true;
            ActiveScenario?.Defaults(Settings, StartOptions);
        }

        internal List<SetupProfile> ListSetupProfiles() => setupProfiles.List();
        internal SetupProfile FindSetupProfile(string name) => setupProfiles.Find(name);

        // Profiles are snapshots of your own setup; a scenario's setup can
        // carry restrictions, so it can load a profile but not save one.
        internal bool CanSaveSetupProfile => ActiveScenario == null;

        internal SetupProfile SaveSetupProfile(string name)
        {
            if (!CanSaveSetupProfile) throw new InvalidOperationException("Profiles can't be saved from a scenario.");
            // Write the current choices first, so the snapshot matches the menu.
            SaveSelection();
            SaveStartingOptions();
            return setupProfiles.Save(name, Config);
        }

        internal void LoadSetupProfile(SetupProfile profile)
        {
            var target = Config;
            var saveOnSet = target.SaveOnConfigSet;
            WriteConfig(() =>
            {
                target.SaveOnConfigSet = false;
                try
                {
                    setupProfiles.Load(profile, target);
                    target.Save();
                }
                finally { target.SaveOnConfigSet = saveOnSet; }
            });
            ReloadSettings(reapplyScenario: true);
        }

        internal void DeleteSetupProfile(SetupProfile profile) => setupProfiles.Delete(profile);

        // Each entry assignment raises SettingChanged synchronously. Our own
        // saves assign entries one by one from settings already in memory, so
        // ignore those notifications instead of rereading a half-written mix.
        private void WriteConfig(Action save)
        {
            configWrites++;
            try { save(); }
            finally { configWrites--; }
        }

        // Configuration Manager assigns entries at runtime. Reread them into the
        // shared settings objects, so the menu and the next start use the change
        // and a later menu save writes it back instead of the startup value.
        private void OnConfigSettingChanged(object sender, SettingChangedEventArgs args)
        {
            if (configWrites != 0) return;
            WriteConfig(() => selection.KeepShipyardFiltersExclusive(args.ChangedSetting));
            ReloadSettings();
        }

        private void ReloadSettings(bool reapplyScenario = false)
        {
            try
            {
                if (reapplyScenario) ReadSetup();
                else
                {
                    // A live shared edit must not reset customized scenario choices.
                    selection.Read(ActiveScenario);
                    startingOptions.Read(ActiveScenario);
                }
                SettingsReloaded?.Invoke();
            }
            catch (Exception exception)
            {
                Error("New Beginnings could not apply changed settings.", exception);
            }
        }

        // Called when the new-game menu opens, to pick up hand edits made to the
        // file while the game runs. Config.Reload assigns changed entries one by
        // one; suppress those notifications and the file rewrite each would
        // trigger, then reread once. Unchanged entries raise nothing.
        internal void ReloadConfigFile()
        {
            var saveOnSet = Config.SaveOnConfigSet;
            configWrites++;
            try
            {
                if (!System.IO.File.Exists(Config.ConfigFilePath)) return;
                Config.SaveOnConfigSet = false;
                Config.Reload();
            }
            catch (Exception exception)
            {
                Warn("New Beginnings could not reread its configuration file; current settings remain in use. " +
                    exception.Message);
            }
            finally
            {
                Config.SaveOnConfigSet = saveOnSet;
                configWrites--;
            }
            ReloadSettings();
        }

        internal bool TryChooseStart(out StartPair pair, out string reason)
        {
            pair = null;
            reason = null;
            // Overrides are current: every entry change and file reload rereads them.
            var catalog = SelectionCatalog.Discover(selection.Overrides);
            if (catalog.TryChoose(Settings, Exclusions, random, out pair, out reason))
            {
                ProblemReports.RecordChoice(pair);
                return true;
            }
            if (catalog.Rejections.Count > 0)
                reason += " " + catalog.Rejections[0];
            return false;
        }

        private void Update()
        {
            if (GameState.currentlyLoading) FixedStart.ClearStartTiming();
            else if (GameState.playing || StartArrival.WaitingForPlayerInput()) FixedStart.ReportGameplayReached();
            if (StartArrival.HasSite && GameState.currentlyLoading)
            {
                // A cargo anchor can outlive the temporary player target.
                // Loading any save must invalidate both lifetimes before the
                // old scene and its recovery marker disappear.
                StartArrival.CancelTracking();
                StartArrival.ClearSite();
            }
            StartArrival.Tick();
            StarterCargo.Tick();
            ScenarioAlcohol.Tick();
        }

        internal void Report(string message)
        {
            Logger.LogInfo(message);
            ProblemReports.Log("Info", message);
        }
        internal void DebugLog(string message) => Logger.LogDebug(message);
        internal void Warn(string message)
        {
            Logger.LogWarning(message);
            ProblemReports.Log("Warn", message);
        }
        internal void Error(string message, Exception exception)
        {
            var text = exception == null ? message : message + " " + exception;
            Logger.LogError(text);
            ProblemReports.Log("Error", text);
        }

        private void OnDestroy()
        {
            Config.SettingChanged -= OnConfigSettingChanged;
            FixedStart.CancelStartWork();
            harmony?.UnpatchSelf();
            if (ReferenceEquals(Instance, this)) Instance = null;
        }
    }
}
