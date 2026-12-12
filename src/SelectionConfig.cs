using BepInEx.Configuration;

namespace NewBeginnings
{
    internal sealed class SelectionConfig
    {
        private readonly ConfigFile file;
        private readonly ConfigEntry<bool> replaceNewGameMenu;
        private readonly ConfigEntry<int> lastPort;
        private readonly ConfigEntry<string> lastDestination;
        private readonly ConfigEntry<bool> randomPort;
        private readonly ConfigEntry<bool> shipyardPortsOnly;
        private readonly ConfigEntry<bool> noShipyardPorts;
        private readonly ConfigEntry<bool> useShipyardBerth;
        private readonly ConfigEntry<bool> startingShipyard;
        private readonly ConfigEntry<bool> itemsOnBoat;
        private readonly ConfigEntry<bool> includeModPorts;
        private readonly ConfigEntry<bool> enablePirateIsland;
        private readonly ConfigEntry<bool> enableSaffronIsland;
        private readonly ConfigEntry<bool> enableBoneIsle;
        private readonly ConfigEntry<bool> alAnkh;
        private readonly ConfigEntry<bool> emerald;
        private readonly ConfigEntry<bool> aestrin;
        private readonly ConfigEntry<bool> fireFishLagoon;
        private readonly ConfigEntry<bool> smallIslands;
        private readonly ConfigEntry<bool> chronos;
        private readonly ConfigEntry<int> lastBoat;
        private readonly ConfigEntry<bool> randomBoat;
        private readonly ConfigEntry<bool> smallBoats;
        private readonly ConfigEntry<bool> mediumBoats;
        private readonly ConfigEntry<bool> largeBoats;
        private readonly ConfigEntry<string> excludedRandomPorts;
        private readonly ConfigEntry<string> excludedRandomBoats;
        private readonly ConfigEntry<string> boatSizeOverrides;
        private readonly ConfigEntry<string> portPoolOverrides;
        private readonly ConfigWarnings warnings = new ConfigWarnings();

        internal SelectionSettings Settings { get; } = new SelectionSettings();
        internal IndividualExclusions IndividualExclusions { get; } =
            new NewBeginnings.IndividualExclusions();
        internal SelectionOverrides Overrides { get; private set; }

        // A profile holds only the setup. The menu
        // switch, spoiler drawer and compatibility records stay in the main file.
        internal SelectionConfig(ConfigFile file, bool profile = false)
        {
            this.file = file;
            if (!profile)
                replaceNewGameMenu = file.Bind("General", "ReplaceNewGameMenu", true,
                    "Use New Beginnings' port and boat selection for new games. Turn off to open Sailwind's regular new-game menu first; your New Beginnings choices are kept, and the menu can still switch between the two.");
            lastPort = file.Bind("Selection", "LastSelectedPort", 2,
                "Last manually selected port index. Default: Neverdin.");
            lastDestination = file.Bind("Selection", "LastSelectedDestination", "",
                "Stable identity of the last manually selected starting location. Empty uses LastSelectedPort. Missing locations retain their selection until you choose another.");
            randomPort = file.Bind("Selection", "RandomPort", false,
                "Choose a random starting location from checked geographic pools and mod ports. Spoiler options filter locations inside those pools.");
            shipyardPortsOnly = file.Bind("Selection", "ShipyardPortsOnly", false,
                "When Random Port is enabled, limit eligible locations to detected shipyards. Ignore individual island exclusions without changing them. Spoiler location options still apply. Turning this on turns off NoShipyardPorts.");
            noShipyardPorts = file.Bind("Selection", "NoShipyardPorts", false,
                "When Random Port is enabled, never choose a location with a detected shipyard. Individual island exclusions and spoiler location options still apply. Turning this on turns off ShipyardPortsOnly.");
            useShipyardBerth = file.Bind("Selection", "UseShipyardBerth", false,
                "Place the starting boat at the selected shipyard's release berth when available, with the player and supplies ashore. Applies to manual and random starts. Does not enter shipyard service automatically.");
            startingShipyard = file.Bind("Selection", "StartingShipyard", false,
                "Open a free, one-time shipyard for your starting boat right after spawning, using the nearest shipyard's sail and color options. Applies to manual, random and at-sea starts.");
            itemsOnBoat = file.Bind("Selection", "ItemsOnBoat", true,
                "Place starter supplies and chosen equipment directly aboard the starting boat (hold first, then main deck), placing any overflow ashore around the player. Turn off to place all supplies ashore on port starts.");
            includeModPorts = file.Bind("Random Port Pools", "IncludeModPorts", false,
                "Include detected mod starting locations in random starts regardless of their geographic pool. Shipyard, spoiler and placement requirements still apply.");
            enablePirateIsland = file.Bind("Spoilers", "EnablePirateIsland", false,
                Hidden("Enable this hidden location for manual starts and for random starts when Small Islands is checked."));
            enableSaffronIsland = file.Bind("Spoilers", "EnableSaffronIsland", false,
                Hidden("Enable this hidden location for manual starts and for random starts when Small Islands is checked."));
            enableBoneIsle = file.Bind("Spoilers", "EnableBoneIsle", false,
                Hidden("Enable this hidden location for manual starts and for random starts when Small Islands is checked."));
            // Same key as before, so existing choices carry over. Shown only in the spoiler drawer.
            chronos = file.Bind("Random Port Pools", "Chronos", false,
                Hidden("Enable this hidden location for manual starts and for random starts when Small Islands is checked. Its separate mod location follows IncludeModPorts."));
            var spoilerMenu = new SpoilerSettingsMenu(Settings, enablePirateIsland, enableSaffronIsland, enableBoneIsle, chronos);
            if (!profile)
                file.Bind("Advanced", "SpoilerOptions", "",
                new ConfigDescription("Reveal optional hidden starting locations.", null,
                    new ConfigurationManagerAttributes { CustomDrawer = spoilerMenu.Draw, Category = "Advanced",
                        DispName = "Spoiler options", HideSettingName = true, HideDefaultButton = true }));
            alAnkh = file.Bind("Random Port Pools", "AlAnkh", true, "Include Al'Ankh ports.");
            emerald = file.Bind("Random Port Pools", "EmeraldArchipelago", true,
                "Include Emerald Archipelago ports.");
            aestrin = file.Bind("Random Port Pools", "Aestrin", true, "Include Aestrin ports.");
            fireFishLagoon = file.Bind("Random Port Pools", "FireFishLagoon", false,
                "Include Fire Fish Lagoon ports.");
            smallIslands = file.Bind("Random Port Pools", "SmallIslands", false,
                "Include geographically separate small islands.");
            lastBoat = file.Bind("Selection", "LastSelectedBoat", 10,
                "Last manually selected boat scene index. Default: small dhow.");
            randomBoat = file.Bind("Selection", "RandomBoat", false,
                "Choose a random boat from the checked size pools.");
            smallBoats = file.Bind("Random Boat Sizes", "Small", true, "Include small boats.");
            mediumBoats = file.Bind("Random Boat Sizes", "Medium", true, "Include medium boats.");
            largeBoats = file.Bind("Random Boat Sizes", "Large", true, "Include large boats.");
            excludedRandomPorts = file.Bind("Individual Random Exclusions", "Ports", "",
                "Exact runtime port names or stable site identities excluded from random starts, encoded and separated by semicolons. Edit with the new-game menu.");
            excludedRandomBoats = file.Bind("Individual Random Exclusions", "Boats", "",
                "Exact runtime names of boats excluded from random starts, encoded and separated by semicolons. Edit with the new-game menu.");
            if (!profile)
            {
                boatSizeOverrides = file.Bind("Compatibility", "BoatSizeOverrides", "",
                    "Semicolon-separated sceneIndex|exactGameObjectName|Small/Medium/Large records.");
                portPoolOverrides = file.Bind("Compatibility", "PortPoolOverrides", "",
                    "Semicolon-separated portIndex|exactGameObjectName|AlAnkh/Emerald/Aestrin/FireFishLagoon/SmallIslands records. The legacy Chronos value is accepted only for its original exact port identity.");
            }

            Read();
            Save();
        }

        // Turning one shipyard filter on in Configuration Manager turns the
        // other off, so the file and the menu never show both on. File rereads
        // skip this and leave a conflicting pair to Read.
        internal void KeepShipyardFiltersExclusive(ConfigEntryBase changed)
        {
            if (changed == shipyardPortsOnly && shipyardPortsOnly.Value)
                noShipyardPorts.Value = false;
            else if (changed == noShipyardPorts && noShipyardPorts.Value)
                shipyardPortsOnly.Value = false;
        }

        // Spoiler reveals belong to the main file for every setup, so profiles never carry their own copy.
        internal static bool IsSpoilerSetting(ConfigDefinition definition) =>
            definition.Section == "Spoilers" ||
            definition.Section == "Random Port Pools" && definition.Key == "Chronos";

        private static ConfigDescription Hidden(string description) => new ConfigDescription(description, null,
            new ConfigurationManagerAttributes { Browsable = false });

        // Startup and live reloads (Configuration Manager or a reread file) share
        // this read, so validation, fallbacks and warnings are identical. The
        // existing objects are updated in place for every holder.
        internal void Read(Scenario preserve = null)
        {
            warnings.Begin();
            // Read only: the menu's switch lasts for one opening and never saves it.
            Settings.ReplaceNewGameMenu = replaceNewGameMenu?.Value ?? true;
            if (preserve == null)
            {
                Settings.PortIndex = lastPort.Value;
                Settings.DestinationKey = lastDestination.Value ?? "";
                Settings.RandomPort = randomPort.Value;
            }
            if (preserve?.Portless != true)
            {
                // ShipyardPortsOnly is assigned last, so it wins if a hand-edited
                // file has both filters on.
                Settings.NoShipyardPorts = noShipyardPorts.Value;
                Settings.ShipyardPortsOnly = shipyardPortsOnly.Value;
                if (shipyardPortsOnly.Value && noShipyardPorts.Value)
                    warnings.Warn("ShipyardPortsOnly and NoShipyardPorts were both on; NoShipyardPorts was turned off.");
            }
            Settings.UseShipyardBerth = useShipyardBerth.Value;
            Settings.StartingShipyard = startingShipyard.Value;
            Settings.ItemsOnBoat = itemsOnBoat.Value;
            Settings.IncludeModPorts = includeModPorts.Value;
            Settings.EnablePirateIsland = enablePirateIsland.Value;
            Settings.EnableSaffronIsland = enableSaffronIsland.Value;
            Settings.EnableBoneIsle = enableBoneIsle.Value;
            Settings.EnableChronos = chronos.Value;
            if (preserve == null)
            {
                Settings.BoatSceneIndex = lastBoat.Value;
                Settings.RandomBoat = randomBoat.Value;
            }
            IndividualExclusions.ReplaceWith(NewBeginnings.IndividualExclusions.Load(
                excludedRandomPorts.Value, excludedRandomBoats.Value));
            if (preserve?.Portless != true)
            {
                Settings.PortPools.Clear();
                if (alAnkh.Value) Settings.PortPools.Add(PortPool.AlAnkh);
                if (emerald.Value) Settings.PortPools.Add(PortPool.Emerald);
                if (aestrin.Value) Settings.PortPools.Add(PortPool.Aestrin);
                if (fireFishLagoon.Value) Settings.PortPools.Add(PortPool.FireFishLagoon);
                if (smallIslands.Value) Settings.PortPools.Add(PortPool.SmallIslands);
            }
            if (preserve?.SmallBoat != true)
            {
                Settings.BoatSizes.Clear();
                if (smallBoats.Value) Settings.BoatSizes.Add(BoatSize.Small);
                if (mediumBoats.Value) Settings.BoatSizes.Add(BoatSize.Medium);
                if (largeBoats.Value) Settings.BoatSizes.Add(BoatSize.Large);
            }
            if (!Settings.HasRandomPortSource)
            {
                Settings.PortPools.Add(PortPool.AlAnkh);
                warnings.Warn("Every random port pool was disabled; Al'Ankh was restored.");
            }
            if (Settings.BoatSizes.Count == 0)
            {
                Settings.BoatSizes.Add(BoatSize.Small);
                warnings.Warn("Every random boat size was disabled; Small was restored.");
            }
            Overrides = SelectionOverrides.Parse(boatSizeOverrides?.Value ?? "",
                portPoolOverrides?.Value ?? "");
            foreach (var error in Overrides.Errors)
                warnings.Warn(error);
            warnings.End();
        }

        internal void Save(Scenario scenario = null)
        {
            if (scenario == null)
            {
                lastPort.Value = Settings.PortIndex;
                lastDestination.Value = Settings.DestinationKey ?? "";
                randomPort.Value = Settings.RandomPort;
            }
            if (scenario?.Portless != true)
            {
                shipyardPortsOnly.Value = Settings.ShipyardPortsOnly;
                noShipyardPorts.Value = Settings.NoShipyardPorts;
            }
            useShipyardBerth.Value = Settings.UseShipyardBerth;
            startingShipyard.Value = Settings.StartingShipyard;
            itemsOnBoat.Value = Settings.ItemsOnBoat;
            includeModPorts.Value = Settings.IncludeModPorts;
            enablePirateIsland.Value = Settings.EnablePirateIsland;
            enableSaffronIsland.Value = Settings.EnableSaffronIsland;
            enableBoneIsle.Value = Settings.EnableBoneIsle;
            chronos.Value = Settings.EnableChronos;
            if (scenario?.Portless != true)
            {
                alAnkh.Value = Settings.PortPools.Contains(PortPool.AlAnkh);
                emerald.Value = Settings.PortPools.Contains(PortPool.Emerald);
                aestrin.Value = Settings.PortPools.Contains(PortPool.Aestrin);
                fireFishLagoon.Value = Settings.PortPools.Contains(PortPool.FireFishLagoon);
                smallIslands.Value = Settings.PortPools.Contains(PortPool.SmallIslands);
            }
            if (scenario == null)
            {
                lastBoat.Value = Settings.BoatSceneIndex;
                randomBoat.Value = Settings.RandomBoat;
            }
            if (scenario?.SmallBoat != true)
            {
                smallBoats.Value = Settings.BoatSizes.Contains(BoatSize.Small);
                mediumBoats.Value = Settings.BoatSizes.Contains(BoatSize.Medium);
                largeBoats.Value = Settings.BoatSizes.Contains(BoatSize.Large);
            }
            excludedRandomPorts.Value = IndividualExclusions.SavePorts();
            excludedRandomBoats.Value = IndividualExclusions.SaveBoats();
            file.Save();
        }
    }
}
