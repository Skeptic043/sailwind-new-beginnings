using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;

namespace NewBeginnings
{
    internal sealed class StartingOptionsConfig
    {
        private readonly ConfigFile file;
        private readonly ConfigEntry<float> multiplier;
        private readonly ConfigEntry<int> startingReputation;
        private readonly ConfigEntry<string>[] currencies = new ConfigEntry<string>[4];
        private readonly ConfigEntry<int>[] factions = new ConfigEntry<int>[3];
        private readonly ConfigEntry<string> equipment;
        private readonly ConfigEntry<bool> standardSupplies;
        private readonly ConfigEntry<bool> randomLoadout;
        private readonly ConfigEntry<int> randomBudget;
        private readonly ConfigEntry<bool> randomModItems;
        private readonly ConfigEntry<bool> randomMultiples;
        private readonly ConfigEntry<string> randomExclusions;
        private readonly ConfigEntry<string> randomGuaranteed;
        private readonly ConfigEntry<string> startingSeason;
        private readonly ConfigEntry<int> startingSailDamage;
        private readonly ConfigEntry<bool> startWithShepherd;
        private readonly ConfigEntry<bool> startWithCat;
        private readonly ConfigEntry<bool> startWithBooby;
        private readonly ConfigEntry<string> virtualCrew;
        private readonly ConfigWarnings warnings = new ConfigWarnings();
        private static readonly string[] Keys = { "AlAnkh", "Emerald", "Aestrin", "Gold" };

        internal StartingOptionsSettings Settings { get; } = new StartingOptionsSettings();

        internal StartingOptionsConfig(ConfigFile file)
        {
            this.file = file;
            multiplier = file.Bind("Starting Options", "CurrencyMultiplier", 1f,
                "Multiply the resolved starting faction's currency after other startup adjustments. Range 0 to 100.");
            startingReputation = file.Bind("Starting Options", "StartingFactionReputation", 0,
                "Starting faction reputation level, 1 to 10. Zero leaves the normal reputation unchanged.");
            for (var i = 0; i < currencies.Length; i++)
                currencies[i] = file.Bind("Starting Currency Overrides", Keys[i], "",
                    "Final starting balance for this currency. Blank uses the multiplier for the starting faction's currency and leaves other currencies unchanged; zero is valid.");
            for (var i = 0; i < factions.Length; i++)
                factions[i] = file.Bind("Starting Reputation Overrides", Keys[i], 0,
                    "Faction reputation level, 1 to 10. Zero uses the starting faction slider here if applicable, otherwise leaves reputation unchanged.");
            equipment = file.Bind("Starting Options", "AdditionalEquipment", "",
                "Encoded equipment IDs with =quantity, separated by semicolons. Legacy IDs without a quantity mean one. Whole-number range 0 to 2147483647; zero removes a selection. Edit with the new-game menu.");
            standardSupplies = file.Bind("Starting Options", "StandardSupplies", true,
                "Include the normal regional starter supplies. Disable to start with only the equipment quantities chosen here.");
            randomLoadout = file.Bind("Random Loadout", "Enabled", false,
                "Replace the chosen equipment and standard supplies with random equipment rolled when the game starts. A compass, a barrel of water and a crate of food are always included.");
            randomBudget = file.Bind("Random Loadout", "Budget", StartingOptionsSettings.DefaultRandomBudget,
                new ConfigDescription("Total base shop value of the random equipment, on top of the guaranteed items.",
                    new AcceptableValueRange<int>(0, StartingOptionsSettings.MaximumRandomBudget)));
            randomModItems = file.Bind("Random Loadout", "IncludeModItems", false,
                "Allow equipment added by other mods in the random roll.");
            randomMultiples = file.Bind("Random Loadout", "AllowMultiples", true,
                "Allow the random roll to pick the same item more than once.");
            randomExclusions = file.Bind("Random Loadout", "Exclusions", "",
                "Encoded equipment IDs the random roll never picks, separated by semicolons. Edit with the new-game menu.");
            randomGuaranteed = file.Bind("Random Loadout", "Guaranteed", "",
                "Encoded equipment IDs with =quantity that always spawn with Random Loadout, separated by semicolons. Edit with the new-game menu.");
            startingSeason = file.Bind("Mod Integrations", "StartingSeason", "Default",
                new ConfigDescription("Starting season when Climate is installed. Advances the starting day to match the chosen season.",
                    new AcceptableValueList<string>(StartingOptionsSettings.SeasonNames)));
            startingSailDamage = file.Bind("Mod Integrations", "StartingSailDamage", 0,
                new ConfigDescription("Starting sail damage percentage when Sail Damage is installed (0, 25, 50 or 75).",
                    new AcceptableValueList<int>(StartingOptionsSettings.ValidSailDamageLevels)));
            startWithShepherd = file.Bind("Mod Integrations", "StartWithShepherd", false,
                "Start with an Aestrin Shepherd aboard when FurstMate is installed.");
            startWithCat = file.Bind("Mod Integrations", "StartWithCat", false,
                "Start with a Tavern Cat aboard when FurstMate is installed.");
            startWithBooby = file.Bind("Mod Integrations", "StartWithBooby", false,
                "Start with a tamed Wild Booby aboard when FurstMate is installed.");
            virtualCrew = file.Bind("Mod Integrations", "VirtualCrewRoster", "",
                "Starting crew members when Virtual Crew is installed. Encoded as name|role|shift|str|dex|con|int|wis|cha, separated by semicolons. Edit with the new-game menu.");
            Read();
        }

        // Startup and live reloads (Configuration Manager or a reread file) share
        // this read, so validation, fallbacks and warnings are identical.
        internal void Read(Scenario preserve = null)
        {
            warnings.Begin();
            if (preserve?.NoMoney != true)
            {
                for (var i = 0; i < currencies.Length; i++)
                {
                    Settings.CurrencyOverrides[i] = null;
                    if (string.IsNullOrWhiteSpace(currencies[i].Value)) continue;
                    if (int.TryParse(currencies[i].Value, NumberStyles.None, CultureInfo.InvariantCulture,
                        out var amount) && amount >= 0) Settings.CurrencyOverrides[i] = amount;
                    else warnings.Warn("Ignored invalid starting currency override: " + Keys[i] + ".");
                }
            }
            for (var i = 0; i < factions.Length; i++)
                Settings.FactionReputation[i] = ValidLevel(factions[i].Value, Keys[i]);
            if (preserve == null)
            {
                ReadEquipment(equipment.Value, Settings, warnings.Warn);
                Settings.StandardSupplies = standardSupplies.Value;
                Settings.RandomLoadout = randomLoadout.Value;
            }
            Settings.RandomBudget = Math.Max(0, Math.Min(StartingOptionsSettings.MaximumRandomBudget, randomBudget.Value));
            Settings.RandomModItems = randomModItems.Value;
            Settings.RandomMultiples = randomMultiples.Value;
            Settings.RandomExclusions.Clear();
            foreach (var token in (randomExclusions.Value ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                try { Settings.RandomExclusions.Add(Uri.UnescapeDataString(token)); }
                catch (UriFormatException) { warnings.Warn("Ignored malformed random loadout exclusion."); }
            ReadQuantities(randomGuaranteed.Value, Settings.RandomGuaranteed, warnings.Warn, normalize: false);
            try { Settings.NormalizeEquipment(); }
            catch (InvalidOperationException exception)
            {
                warnings.Warn(exception.Message + ". Correct these equipment entries before starting.");
            }
            var seasonIndex = Array.FindIndex(StartingOptionsSettings.SeasonNames,
                name => string.Equals(name, startingSeason.Value, StringComparison.OrdinalIgnoreCase));
            if (seasonIndex >= 0) Settings.StartingSeason = seasonIndex;
            else
            {
                Settings.StartingSeason = 0;
                warnings.Warn("Invalid starting season; using Default.");
            }
            if (Array.IndexOf(StartingOptionsSettings.ValidSailDamageLevels, startingSailDamage.Value) >= 0)
                Settings.StartingSailDamage = startingSailDamage.Value;
            else
            {
                Settings.StartingSailDamage = 0;
                warnings.Warn("Invalid starting sail damage; using 0.");
            }
            Settings.StartWithShepherd = startWithShepherd.Value;
            Settings.StartWithCat = startWithCat.Value;
            Settings.StartWithBooby = startWithBooby.Value;
            ReadVirtualCrew(virtualCrew.Value, Settings.VirtualCrew, warnings.Warn);
            Settings.CurrencyMultiplier = multiplier.Value;
            if (float.IsNaN(multiplier.Value) || float.IsInfinity(multiplier.Value) ||
                multiplier.Value < 0f || multiplier.Value > 100f)
            {
                Settings.CurrencyMultiplier = 1f;
                warnings.Warn("Invalid starting currency multiplier; using 1x.");
            }
            Settings.StartingReputation = ValidLevel(startingReputation.Value, "starting faction");
            warnings.End();
        }

        private int ValidLevel(int value, string name)
        {
            if (value >= 0 && value <= 10) return value;
            warnings.Warn("Invalid reputation level for " + name + "; using default.");
            return 0;
        }

        internal static void ReadEquipment(string value, StartingOptionsSettings settings,
            Action<string> warn = null)
        {
            ReadQuantities(value, settings.EquipmentQuantities, warn, normalize: false);
            try { settings.NormalizeEquipment(); }
            catch (InvalidOperationException exception)
            {
                // Keep the original entries visible for correction, rather than clipping quantities.
                (warn ?? (message => Plugin.Instance?.Warn(message)))(exception.Message + ". Correct these equipment entries before starting.");
            }
        }

        private static void ReadQuantities(string value, Dictionary<string, int> target,
            Action<string> warn, bool normalize)
        {
            warn = warn ?? (message => Plugin.Instance?.Warn(message));
            target.Clear();
            foreach (var token in (value ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var separator = token.LastIndexOf('=');
                var encoded = separator < 0 ? token : token.Substring(0, separator);
                var count = 1;
                if (separator >= 0 && (!int.TryParse(token.Substring(separator + 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out count) || count < 0))
                {
                    warn("Ignored invalid equipment quantity.");
                    continue;
                }
                if (count == 0) continue;
                try
                {
                    // Uri.UnescapeDataString preserves broken percent escapes; reject them explicitly.
                    for (var index = 0; index < encoded.Length; index++)
                        if (encoded[index] == '%' && (index + 2 >= encoded.Length ||
                            !Uri.IsHexDigit(encoded[index + 1]) || !Uri.IsHexDigit(encoded[index + 2])))
                            throw new UriFormatException();
                        else if (encoded[index] == '%') index += 2;
                    var id = Uri.UnescapeDataString(encoded);
                    if (id.Length == 0) continue;
                    // Duplicate legacy checkbox IDs still mean one selected item.
                    target[id] = Math.Max(count, target.TryGetValue(id, out var prior) ? prior : 0);
                }
                catch (UriFormatException) { warn("Ignored malformed additional equipment ID."); }
            }
        }

        internal static string WriteEquipment(StartingOptionsSettings settings) =>
            WriteQuantities(settings.EquipmentQuantities);

        internal static void ReadVirtualCrew(string value, List<StartingCrewMember> target,
            Action<string> warn = null)
        {
            warn = warn ?? (message => Plugin.Instance?.Warn(message));
            target.Clear();
            var firstOfficers = 0;
            foreach (var token in (value ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split('|');
                if (parts.Length != 9)
                {
                    warn("Ignored malformed Virtual Crew entry.");
                    continue;
                }
                string name;
                try { name = StartingCrewMember.CleanName(Uri.UnescapeDataString(parts[0])); }
                catch (UriFormatException)
                {
                    warn("Ignored Virtual Crew entry with malformed name.");
                    continue;
                }
                if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var role) ||
                    role < 0 || role >= StartingCrewMember.RoleNames.Length ||
                    !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var shift) ||
                    shift < 0 || shift >= StartingCrewMember.ShiftNames.Length ||
                    !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var str) ||
                    !int.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var dex) ||
                    !int.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out var con) ||
                    !int.TryParse(parts[6], NumberStyles.None, CultureInfo.InvariantCulture, out var intel) ||
                    !int.TryParse(parts[7], NumberStyles.None, CultureInfo.InvariantCulture, out var wis) ||
                    !int.TryParse(parts[8], NumberStyles.None, CultureInfo.InvariantCulture, out var cha))
                {
                    warn("Ignored Virtual Crew entry with invalid role, shift or stats.");
                    continue;
                }
                if (role == StartingCrewMember.FirstOfficerRole)
                {
                    if (firstOfficers >= StartingCrewMember.MaxFirstOfficers)
                    {
                        warn("Ignored extra First Officer in Virtual Crew roster (maximum two allowed).");
                        continue;
                    }
                    firstOfficers++;
                }
                target.Add(new StartingCrewMember
                {
                    Name = name,
                    Role = role,
                    Shift = shift,
                    Strength = StartingCrewMember.ClampStat(str),
                    Dexterity = StartingCrewMember.ClampStat(dex),
                    Constitution = StartingCrewMember.ClampStat(con),
                    Intelligence = StartingCrewMember.ClampStat(intel),
                    Wisdom = StartingCrewMember.ClampStat(wis),
                    Charisma = StartingCrewMember.ClampStat(cha)
                });
            }
        }

        internal static string WriteVirtualCrew(List<StartingCrewMember> roster)
        {
            if (roster == null || roster.Count == 0) return "";
            var entries = new List<string>(roster.Count);
            foreach (var m in roster)
            {
                if (m == null) continue;
                entries.Add(string.Join("|", new[]
                {
                    Uri.EscapeDataString(StartingCrewMember.CleanName(m.Name)),
                    m.Role.ToString(CultureInfo.InvariantCulture),
                    m.Shift.ToString(CultureInfo.InvariantCulture),
                    StartingCrewMember.ClampStat(m.Strength).ToString(CultureInfo.InvariantCulture),
                    StartingCrewMember.ClampStat(m.Dexterity).ToString(CultureInfo.InvariantCulture),
                    StartingCrewMember.ClampStat(m.Constitution).ToString(CultureInfo.InvariantCulture),
                    StartingCrewMember.ClampStat(m.Intelligence).ToString(CultureInfo.InvariantCulture),
                    StartingCrewMember.ClampStat(m.Wisdom).ToString(CultureInfo.InvariantCulture),
                    StartingCrewMember.ClampStat(m.Charisma).ToString(CultureInfo.InvariantCulture)
                }));
            }
            return string.Join(";", entries.ToArray());
        }

        private static string WriteQuantities(Dictionary<string, int> quantities) =>
            string.Join(";", quantities.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => Uri.EscapeDataString(pair.Key) + "=" + pair.Value.ToString(CultureInfo.InvariantCulture)).ToArray());

        internal void Save(Scenario scenario = null)
        {
            if (!Settings.TryValidate(out var reason)) throw new InvalidOperationException(reason);
            Settings.NormalizeEquipment();
            if (!Settings.TryValidate(out reason)) throw new InvalidOperationException(reason);
            multiplier.Value = Settings.CurrencyMultiplier;
            startingReputation.Value = Settings.StartingReputation;
            if (scenario?.NoMoney != true)
            {
                for (var i = 0; i < currencies.Length; i++)
                    currencies[i].Value = Settings.CurrencyOverrides[i]?.ToString(CultureInfo.InvariantCulture) ?? "";
            }
            for (var i = 0; i < factions.Length; i++) factions[i].Value = Settings.FactionReputation[i];
            if (scenario == null)
            {
                equipment.Value = WriteEquipment(Settings);
                standardSupplies.Value = Settings.StandardSupplies;
                randomLoadout.Value = Settings.RandomLoadout;
            }
            randomBudget.Value = Settings.RandomBudget;
            randomModItems.Value = Settings.RandomModItems;
            randomMultiples.Value = Settings.RandomMultiples;
            randomExclusions.Value = string.Join(";", Settings.RandomExclusions.OrderBy(key => key, StringComparer.Ordinal)
                .Select(Uri.EscapeDataString).ToArray());
            randomGuaranteed.Value = WriteQuantities(Settings.RandomGuaranteed);
            startingSeason.Value = StartingOptionsSettings.SeasonNames[Settings.StartingSeason];
            startingSailDamage.Value = Settings.StartingSailDamage;
            startWithShepherd.Value = Settings.StartWithShepherd;
            startWithCat.Value = Settings.StartWithCat;
            startWithBooby.Value = Settings.StartWithBooby;
            virtualCrew.Value = WriteVirtualCrew(Settings.VirtualCrew);
            file.Save();
        }
    }

    // Startup reports every configuration problem. A later reload repeats only
    // problems absent from the previous read, so one bad value is not logged
    // again for each unrelated setting change.
    internal sealed class ConfigWarnings
    {
        private HashSet<string> previous = new HashSet<string>(StringComparer.Ordinal);
        private HashSet<string> current = new HashSet<string>(StringComparer.Ordinal);

        internal void Begin() => current = new HashSet<string>(StringComparer.Ordinal);

        internal void Warn(string message)
        {
            current.Add(message);
            if (!previous.Contains(message)) Plugin.Instance?.Warn(message);
        }

        internal void End() => previous = current;
    }
}
