// Named setup profiles with BepInEx 5.4.23.5's real ConfigFile: saving copies
// the current setup into a profile file, loading copies it back onto the
// current setup through the production Plugin members, and the main file's
// global settings never travel with a profile.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using NewBeginnings;

internal static class ProfileChecks
{
    private static Action<bool, string> check;

    private static void Set(Plugin plugin, string section, string key, object value) =>
        plugin.Config[new ConfigDefinition(section, key)].BoxedValue = value;

    private static object Get(ConfigFile file, string section, string key) =>
        file[new ConfigDefinition(section, key)].BoxedValue;

    private static string Setup(SelectionSettings s, IndividualExclusions e, StartingOptionsSettings o) => string.Join("|", new object[]
    {
        s.PortIndex, s.DestinationKey, s.RandomPort, s.ShipyardPortsOnly, s.UseShipyardBerth, s.StartingShipyard, s.ItemsOnBoat,
        s.IncludeModPorts, s.BoatSceneIndex, s.RandomBoat, string.Join(",", s.PortPools.OrderBy(x => x)),
        string.Join(",", s.BoatSizes.OrderBy(x => x)), e.SavePorts(), e.SaveBoats(),
        o.CurrencyMultiplier.ToString("R", CultureInfo.InvariantCulture), o.StartingReputation,
        string.Join(",", o.CurrencyOverrides.Select(v => v?.ToString(CultureInfo.InvariantCulture) ?? "-")),
        string.Join(",", o.FactionReputation), o.StandardSupplies, StartingOptionsConfig.WriteEquipment(o),
        o.RandomLoadout, o.RandomBudget, o.StartWithCat, o.StartingSailDamage,
        StartingOptionsConfig.WriteVirtualCrew(o.VirtualCrew)
    });

    private static string Setup(Plugin p) => Setup(p.Settings, p.Exclusions, p.StartOptions);

    internal static void Run(string path, Action<bool, string> checkResult)
    {
        check = checkResult;
        var plugin = Plugin.Start(path);
        // A real loadout: every kind of menu choice.
        Set(plugin, "Selection", "RandomPort", true);
        Set(plugin, "Selection", "LastSelectedBoat", 20);
        Set(plugin, "Selection", "StartingShipyard", true);
        Set(plugin, "Random Port Pools", "FireFishLagoon", true);
        Set(plugin, "Random Boat Sizes", "Large", false);
        Set(plugin, "Individual Random Exclusions", "Ports", "Neverdin");
        Set(plugin, "Starting Options", "AdditionalEquipment", "native%3A71%3A71%20fuel%20wood=2");
        Set(plugin, "Starting Options", "CurrencyMultiplier", 2.5f);
        Set(plugin, "Starting Currency Overrides", "Gold", "500");
        Set(plugin, "Starting Reputation Overrides", "Emerald", 6);
        Set(plugin, "Random Loadout", "Budget", 1500);
        Set(plugin, "Mod Integrations", "StartWithCat", true);
        Set(plugin, "Mod Integrations", "VirtualCrewRoster", "Silas|2|1|3|4|3|2|5|3;Hanna%20Vane|3|2|4|3|4|5|4|5");
        var starts = new SelectionCatalog();
        starts.Ports.Add(new PortChoice { IdentityName = "Island", Pool = PortPool.AlAnkh });
        starts.Ports.Add(new PortChoice { IdentityName = "Bone Isle", Key = KnownSites.BoneIsleKey, Hidden = HiddenSite.BoneIsle });
        starts.Boats.Add(new BoatChoice { IdentityName = "Dhow", Size = BoatSize.Small });
        var normal = Setup(plugin);
        foreach (var scenario in Scenarios.All)
        {
            plugin.ActivateScenario(scenario);
            check(plugin.ActiveScenario == scenario && plugin.Settings.StartingShipyard && plugin.StartOptions.StartWithCat,
                scenario.Name + " must inherit Free starting shipyard and mod options");
            foreach (var enabled in new[] { true, false, true })
            {
                plugin.Settings.StartingShipyard = enabled;
                plugin.MenuSave();
                check(starts.TryChoose(plugin.Settings, plugin.Exclusions, new Random(42), out var pair, out var reason)
                    && pair.StartingShipyard == enabled && !pair.UseShipyardBerth,
                    scenario.Name + " must carry the free shipyard choice to a start without a shipyard berth. " + reason);
            }
            plugin.SaveStartingOptions();
            plugin.DeactivateScenario();
            check(Setup(plugin) == normal, scenario.Name + " defaults must not replace the normal setup");
        }
        var real = Setup(plugin);
        var saved = plugin.SaveSetupProfile("  Real loadout ");
        check(saved.Name == "Real loadout" && File.Exists(saved.Path), "saving a profile must write a file under its trimmed name");
        var savedText = File.ReadAllText(saved.Path);
        check(!savedText.Contains("ReplaceNewGameMenu") && !savedText.Contains("ScenariosShareSetup") &&
            !savedText.Contains("BoatSizeOverrides"), "a profile must not carry the main file's menu, scenario or compatibility settings");

        // A different testing setup, plus global settings a profile must leave alone.
        Set(plugin, "Selection", "RandomPort", false);
        Set(plugin, "Selection", "LastSelectedBoat", 10);
        Set(plugin, "Selection", "StartingShipyard", false);
        Set(plugin, "Random Port Pools", "FireFishLagoon", false);
        Set(plugin, "Individual Random Exclusions", "Ports", "");
        Set(plugin, "Starting Options", "AdditionalEquipment", "");
        Set(plugin, "Starting Currency Overrides", "Gold", "99999");
        Set(plugin, "Mod Integrations", "StartWithCat", false);
        Set(plugin, "Mod Integrations", "VirtualCrewRoster", "");
        var testing = Setup(plugin);
        check(testing != real, "fixture: the testing setup must differ from the real one");
        var testingProfile = plugin.SaveSetupProfile("Testing");
        check(string.Join(",", plugin.ListSetupProfiles().Select(p => p.Name)) == "Real loadout,Testing",
            "saved profiles must be listed by name");
        Set(plugin, "Spoilers", "EnableBoneIsle", true);
        Set(plugin, "General", "ReplaceNewGameMenu", false);

        var reloads = plugin.ReloadEvents;
        plugin.LoadSetupProfile(plugin.FindSetupProfile("real LOADOUT"));
        check(Setup(plugin) == real, "loading a profile must restore every saved choice: " + Setup(plugin) + " vs " + real);
        check(plugin.ReloadEvents == reloads + 1, "loading a profile must refresh the open menu exactly once");
        check(plugin.MainSettings.EnableBoneIsle && !plugin.MainSettings.ReplaceNewGameMenu,
            "loading a profile must keep spoiler reveals and the menu switch");
        var restarted = Plugin.Start(path);
        check(Setup(restarted) == real, "a loaded profile must be saved to the main file");

        // Back to testing, and over the same name in another case.
        restarted.LoadSetupProfile(restarted.FindSetupProfile("Testing"));
        check(Setup(restarted) == testing, "swapping to another profile must load that profile");
        Set(restarted, "Starting Currency Overrides", "Gold", "42");
        var overwritten = restarted.SaveSetupProfile("TESTING");
        check(overwritten.Path == testingProfile.Path && restarted.ListSetupProfiles().Count == 2,
            "saving under an existing name must replace that profile");
        check(File.ReadAllLines(overwritten.Path).Contains("Gold = 42"),
            "an overwritten profile must hold the new setup");
        var sameStem = restarted.SaveSetupProfile("Testing!");
        check(sameStem.Path != overwritten.Path && restarted.ListSetupProfiles().Count == 3,
            "a different name with the same file name must get its own file");
        restarted.DeleteSetupProfile(sameStem);
        check(!File.Exists(sameStem.Path) && restarted.FindSetupProfile("Testing!") == null &&
            restarted.ListSetupProfiles().Count == 2, "deleting a profile must remove only that profile");

        restarted.ActivateScenario(Scenarios.All.Single(s => s.AllowBoneIsle));
        restarted.LoadSetupProfile(restarted.FindSetupProfile("Real loadout"));
        check(restarted.Settings.DestinationKey == KnownSites.BoneIsleKey && restarted.Settings.ScenarioBoneIsle &&
            restarted.StartOptions.CurrencyOverrides.All(v => v == 0) && restarted.Settings.StartingShipyard,
            "loading a profile must reapply Boned over the shared setup");
        restarted.StartOptions.EquipmentQuantities["extra"] = 2;
        restarted.Settings.RandomBoat = false;
        restarted.SaveStartingOptions();
        restarted.MenuSave();
        Set(restarted, "Selection", "StartingShipyard", false);
        check(!restarted.Settings.StartingShipyard && !restarted.Settings.RandomBoat &&
            restarted.StartOptions.EquipmentQuantities.ContainsKey("extra"),
            "changing the shared shipyard setting must preserve temporary scenario edits");
        restarted.MenuSave();
        restarted.SaveStartingOptions();
        restarted.DeactivateScenario();
        check(!restarted.Settings.StartingShipyard && !restarted.Settings.ScenarioBoneIsle &&
            restarted.StartOptions.CurrencyOverrides[3] == 500, "only shared changes should survive leaving Boned");
        restarted.Settings.StartingShipyard = true;
        check(Setup(restarted) == real, "leaving must restore the newly loaded setup");

        // A profile saved before a setting existed loads that setting's default.
        File.WriteAllLines(Path.Combine(path + ".profiles", "old.cfg"),
            new[] { "[Profile]", "Name = Old", "[Starting Currency Overrides]", "Gold = 7" });
        restarted.LoadSetupProfile(restarted.FindSetupProfile("old"));
        check(restarted.StartOptions.CurrencyOverrides[3] == 7 && !restarted.Settings.RandomPort &&
            !restarted.StartOptions.StartWithCat, "an older profile must load with defaults for settings it lacks");

        // A shared scenario's Bone Isle rule is never saved into the main file.
        restarted.ActivateScenario(Scenarios.All.Single(s => s.AllowBoneIsle));
        Set(restarted, "Spoilers", "EnableBoneIsle", false);
        restarted.MenuSave();
        check(!(bool)Get(restarted.Config, "Spoilers", "EnableBoneIsle"), "a scenario's Bone Isle rule must not be saved as a spoiler setting");
        var catalog = new SelectionCatalog();
        catalog.Ports.Add(new PortChoice { IdentityName = "Bone Isle", Hidden = HiddenSite.BoneIsle });
        check(catalog.VisiblePorts(restarted.Settings).Count() == 1, "a scenario's Bone Isle rule must make it available");
        restarted.DeactivateScenario();
        check(!catalog.VisiblePorts(restarted.Settings).Any(), "without the rule or the spoiler setting, Bone Isle stays hidden");
        CheckMenuControls(restarted, path);
    }

    private static void CheckMenuControls(Plugin plugin, string path)
    {
        var config = new ConfigFile(path + ".difficulty", false);
        var level = SailwindDifficulty.Plugin.difficulty = config.Bind("Game", "Level", SailwindDifficulty.Difficulty.Hard, "");
        var button = new SailwindDifficulty.DifficultyButton();
        var sea = new ScrambledSeas.GPButtonSliderScale { type = 0 };
        var arch = new ScrambledSeas.GPButtonSliderScale { type = 1 };
        var controls = plugin.ProfileControls = new object[] { button, arch, sea };
        sea.SetFromValue(3.7f);
        arch.SetFromValue(3.4f);
        var saved = plugin.SaveSetupProfile("Expanded");
        level.Value = SailwindDifficulty.Difficulty.Easy;
        sea.SetFromValue(.5f);
        arch.SetFromValue(1);
        plugin.LoadSetupProfile(saved);
        check(level.Value == SailwindDifficulty.Difficulty.Hard && button.display == level.Value &&
            sea.value == 3.7f && arch.value == 3.4f, "profile must restore difficulty and both fractional sliders");

        plugin.ProfileControls = Array.Empty<object>();
        plugin.SaveSetupProfile("Expanded");
        plugin.ProfileControls = controls;
        ScrambledSeas.Main.borderExpander = false;
        arch.gameObject.activeInHierarchy = false;
        plugin.LoadSetupProfile(saved);
        check(sea.value == 1, "initial 4x maximum cannot bypass provider detection");
        arch.SetFromValue(1); // First Awake initializes the hidden slider.
        arch.gameObject.Activate();
        check(arch.value == 3, "restore the hidden archipelago slider after its first Awake");
        sea.max = 1;
        arch.max = 3;
        plugin.LoadSetupProfile(saved);
        check(sea.value == 1 && arch.value == 3, "missing mods on overwrite must preserve sizes, clamped to live limits on load");
        sea.SetFromValue(.7f);
        arch.SetFromValue(2);
        level.Value = SailwindDifficulty.Difficulty.Easy;
        plugin.LoadSetupProfile(plugin.FindSetupProfile("old"));
        check(sea.value == .7f && arch.value == 2 && level.Value == SailwindDifficulty.Difficulty.Easy,
            "old profiles must leave optional menu choices alone");
        ScrambledSeas.Main.loadExternal = true;
        plugin.LoadSetupProfile(saved);
        check(sea.value == .7f && arch.value == 2 && level.Value == SailwindDifficulty.Difficulty.Hard,
            "selected XML must leave sizes untouched while difficulty still loads");
    }
}

namespace SailwindDifficulty
{
    internal enum Difficulty { Casual, Easy, Normal, Hard }
    internal static class Plugin { internal static ConfigEntry<Difficulty> difficulty; }
    internal class DifficultyButton
    {
        public Difficulty difficulty, display;
        public void UpdateButtonText() => display = difficulty;
    }
}

namespace ScrambledSeas
{
    internal static class Main
    {
        public static bool loadExternal, borderExpander = true;
        public static Container saveContainer { get; } = new Container();
    }
    internal class Container
    {
        public int minArchipelagoSeparation { get; set; }
        public int islandSpread { get; set; }
    }
    internal class GPButtonSliderScale : UnityEngine.MonoBehaviour
    {
        public int type;
        public float min = .5f, max = 4, value;
        public void SetFromValue(float scale)
        {
            value = scale;
            if (type == 0) Main.saveContainer.minArchipelagoSeparation = (int)(30000 * scale);
            else Main.saveContainer.islandSpread = (int)(5000 * scale);
        }
    }
}

namespace UnityEngine
{
    internal class MonoBehaviour
    {
        public bool enabled;
        public SliderObject gameObject = new SliderObject();
    }

    internal class SliderObject
    {
        public bool activeInHierarchy = true;
        private object component;
        public T GetComponent<T>() where T : class => component as T;
        public T AddComponent<T>() where T : class, new() => (T)(component = new T());
        public void Activate()
        {
            activeInHierarchy = true;
            component?.GetType().GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(component, null);
        }
    }
}
