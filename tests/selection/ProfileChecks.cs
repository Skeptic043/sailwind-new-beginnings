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
        o.RandomLoadout, o.RandomBudget, o.StartWithCat, o.StartingSailDamage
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
        var testing = Setup(plugin);
        check(testing != real, "fixture: the testing setup must differ from the real one");
        var testingProfile = plugin.SaveSetupProfile("Testing");
        check(string.Join(",", plugin.ListSetupProfiles().Select(p => p.Name)) == "Real loadout,Testing",
            "saved profiles must be listed by name");
        Set(plugin, "Spoilers", "EnableBoneIsle", true);
        Set(plugin, "General", "ReplaceNewGameMenu", false);
        Set(plugin, "General", "ScenariosShareSetup", true);
        check(plugin.MainSettings.ScenariosShareSetup, "ScenariosShareSetup must apply when changed in Configuration Manager");

        var reloads = plugin.ReloadEvents;
        plugin.LoadSetupProfile(plugin.FindSetupProfile("real LOADOUT"));
        check(Setup(plugin) == real, "loading a profile must restore every saved choice: " + Setup(plugin) + " vs " + real);
        check(plugin.ReloadEvents == reloads + 1, "loading a profile must refresh the open menu exactly once");
        check(plugin.MainSettings.EnableBoneIsle && !plugin.MainSettings.ReplaceNewGameMenu && plugin.MainSettings.ScenariosShareSetup,
            "loading a profile must keep spoiler reveals, the menu switch and the scenario setting");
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

        // A scenario keeps its own file, bound like this; loading fills it the same way.
        var scenarioFile = new ConfigFile(path + ".scenario.cfg", false) { SaveOnConfigSet = false };
        var scenarioSelection = new SelectionConfig(scenarioFile, scenario: true);
        var scenarioOptions = new StartingOptionsConfig(scenarioFile);
        new SetupProfiles(path + ".profiles").Load(restarted.FindSetupProfile("Real loadout"), scenarioFile);
        scenarioSelection.Read();
        scenarioOptions.Read();
        check(Setup(scenarioSelection.Settings, scenarioSelection.IndividualExclusions, scenarioOptions.Settings) == real,
            "loading a profile into a scenario's own setup must restore every saved choice");

        // A profile saved before a setting existed loads that setting's default.
        File.WriteAllLines(Path.Combine(path + ".profiles", "old.cfg"),
            new[] { "[Profile]", "Name = Old", "[Starting Currency Overrides]", "Gold = 7" });
        restarted.LoadSetupProfile(restarted.FindSetupProfile("old"));
        check(restarted.StartOptions.CurrencyOverrides[3] == 7 && !restarted.Settings.RandomPort &&
            !restarted.StartOptions.StartWithCat, "an older profile must load with defaults for settings it lacks");

        // A shared scenario's Bone Isle rule is never saved into the main file.
        restarted.Settings.ScenarioBoneIsle = true;
        Set(restarted, "Spoilers", "EnableBoneIsle", false);
        restarted.MenuSave();
        check(!(bool)Get(restarted.Config, "Spoilers", "EnableBoneIsle"), "a scenario's Bone Isle rule must not be saved as a spoiler setting");
        var catalog = new SelectionCatalog();
        catalog.Ports.Add(new PortChoice { IdentityName = "Bone Isle", Hidden = HiddenSite.BoneIsle });
        check(catalog.VisiblePorts(restarted.Settings).Count() == 1, "a scenario's Bone Isle rule must make it available");
        restarted.Settings.ScenarioBoneIsle = false;
        check(!catalog.VisiblePorts(restarted.Settings).Any(), "without the rule or the spoiler setting, Bone Isle stays hidden");
    }
}
