using System;
using System.Collections.Generic;
using System.Text;

namespace NewBeginnings
{
    internal sealed class StartingCrewMember
    {
        internal const int FirstOfficerRole = 3;
        internal const int MaxFirstOfficers = 2;
        internal const int MinStat = 1;
        internal const int MaxStat = 5;
        internal const int MaximumNameLength = 32;

        // Matches SailwindVirtualCrew.ShipRole enum values 0..8.
        internal static readonly string[] RoleNames =
        {
            "Deckhand", "Navigator", "Pilot", "First Officer", "Chef",
            "Quartermaster", "Supercargo", "Lookout", "Steward"
        };

        internal static readonly string[] StatShortNames = { "STR", "DEX", "CON", "INT", "WIS", "CHA" };
        internal static readonly string[] StatFullNames =
        {
            "Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma"
        };

        // Matches SailwindVirtualCrew.BuiltInRoles primary stat pairs per ShipRole (0..8).
        private static readonly int[,] RolePrimaryStats =
        {
            { 0, 1 }, // Deckhand: STR, DEX
            { 1, 3 }, // Navigator: DEX, INT
            { 3, 2 }, // Pilot: INT, CON
            { 4, 5 }, // First Officer: WIS, CHA
            { 1, 4 }, // Chef: DEX, WIS
            { 0, 4 }, // Quartermaster: STR, WIS
            { 3, 5 }, // Supercargo: INT, CHA
            { 1, 4 }, // Lookout: DEX, WIS
            { 1, 4 }  // Steward: DEX, WIS
        };

        // Matches SailwindVirtualCrew.CrewShift enum values 0..2.
        internal static readonly string[] ShiftNames = { "Ad-Hoc", "Day", "Night" };

        internal string Name { get; set; } = "";
        internal int Role { get; set; }
        internal int Shift { get; set; }
        internal int Strength { get; set; } = 3;
        internal int Dexterity { get; set; } = 3;
        internal int Constitution { get; set; } = 3;
        internal int Intelligence { get; set; } = 3;
        internal int Wisdom { get; set; } = 3;
        internal int Charisma { get; set; } = 3;

        internal StartingCrewMember Copy() => new StartingCrewMember
        {
            Name = Name,
            Role = Role,
            Shift = Shift,
            Strength = Strength,
            Dexterity = Dexterity,
            Constitution = Constitution,
            Intelligence = Intelligence,
            Wisdom = Wisdom,
            Charisma = Charisma
        };

        internal static string CleanName(string raw)
        {
            var builder = new StringBuilder();
            foreach (var character in (raw ?? "").Trim())
                if (!char.IsControl(character)) builder.Append(character);
            var clean = builder.ToString().Trim();
            return clean.Length <= MaximumNameLength ? clean : clean.Substring(0, MaximumNameLength).TrimEnd();
        }

        internal static int ClampStat(int value) =>
            value < MinStat ? MinStat : value > MaxStat ? MaxStat : value;

        internal static void GetRoleStatIndices(int role, out int first, out int second)
        {
            var r = role >= 0 && role < RoleNames.Length ? role : 0;
            first = RolePrimaryStats[r, 0];
            second = RolePrimaryStats[r, 1];
        }

        internal int GetStat(int index)
        {
            switch (index)
            {
                case 0: return Strength;
                case 1: return Dexterity;
                case 2: return Constitution;
                case 3: return Intelligence;
                case 4: return Wisdom;
                case 5: return Charisma;
                default: return 3;
            }
        }

        internal void SetStat(int index, int value)
        {
            var clamped = ClampStat(value);
            switch (index)
            {
                case 0: Strength = clamped; break;
                case 1: Dexterity = clamped; break;
                case 2: Constitution = clamped; break;
                case 3: Intelligence = clamped; break;
                case 4: Wisdom = clamped; break;
                case 5: Charisma = clamped; break;
            }
        }

        internal string RoleLabel => Role >= 0 && Role < RoleNames.Length ? RoleNames[Role] : RoleNames[0];
        internal string ShiftLabel => Shift >= 0 && Shift < ShiftNames.Length ? ShiftNames[Shift] : ShiftNames[0];

        internal string StatSummary
        {
            get
            {
                GetRoleStatIndices(Role, out var first, out var second);
                return $"{StatShortNames[first]} {GetStat(first)}, {StatShortNames[second]} {GetStat(second)}";
            }
        }
    }

    internal sealed class StartingOptionsSettings
    {
        internal float CurrencyMultiplier { get; set; } = 1f;
        internal int?[] CurrencyOverrides { get; } = new int?[4];
        internal int StartingReputation { get; set; }
        internal int[] FactionReputation { get; } = new int[3];
        internal bool StandardSupplies { get; set; } = true;
        internal Dictionary<string, int> EquipmentQuantities { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
        internal long EquipmentTotal => System.Linq.Enumerable.Sum(EquipmentQuantities.Values, value => (long)value);
        // Random loadout replaces the chosen equipment and standard supplies
        // with a roll from the catalog, made once when the game starts.
        internal bool RandomLoadout { get; set; }
        internal int RandomBudget { get; set; } = DefaultRandomBudget;
        internal bool RandomModItems { get; set; }
        internal bool RandomMultiples { get; set; } = true;
        internal HashSet<string> RandomExclusions { get; } = new HashSet<string>(StringComparer.Ordinal);
        internal Dictionary<string, int> RandomGuaranteed { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
        internal long RandomGuaranteedTotal => System.Linq.Enumerable.Sum(RandomGuaranteed.Values, value => (long)value);
        // Optional mod integrations (ignored when the corresponding mod is absent).
        // StartingSeason: 0 = Default, 1 = Winter, 2 = Spring, 3 = Summer, 4 = Autumn.
        internal int StartingSeason { get; set; }
        // StartingSailDamage: 0, 25, 50 or 75 percent (never 100%).
        internal int StartingSailDamage { get; set; }
        internal bool StartWithShepherd { get; set; }
        internal bool StartWithCat { get; set; }
        internal bool StartWithBooby { get; set; }
        internal List<StartingCrewMember> VirtualCrew { get; } = new List<StartingCrewMember>();
        internal const int DefaultRandomBudget = 1000, MaximumRandomBudget = 100000;
        internal static readonly int[] ValidSailDamageLevels = { 0, 25, 50, 75 };
        internal static readonly string[] SeasonNames = { "Default", "Winter", "Spring", "Summer", "Autumn" };

        internal void NormalizeEquipment()
        {
            NormalizeQuantities(EquipmentQuantities);
            NormalizeQuantities(RandomGuaranteed);
        }

        private static void NormalizeQuantities(Dictionary<string, int> quantities)
        {
            var normalized = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in quantities)
            {
                if (pair.Value == 0) continue;
                var keys = new HashSet<string>(StringComparer.Ordinal) { pair.Key };
                NewBeginnings.AdditionalEquipment.NormalizeSelection(keys);
                foreach (var key in keys)
                {
                    normalized.TryGetValue(key, out var prior);
                    var quantity = (long)prior + pair.Value;
                    if (quantity < 0 || quantity > int.MaxValue)
                        throw new InvalidOperationException("Combined equipment quantity is outside the whole-number range 0 to " + int.MaxValue + ": " + key);
                    normalized[key] = (int)quantity;
                }
            }
            quantities.Clear();
            foreach (var pair in normalized) quantities.Add(pair.Key, pair.Value);
        }

        internal StartingOptionsSettings Copy()
        {
            var copy = new StartingOptionsSettings();
            copy.ReplaceWith(this);
            return copy;
        }

        internal void ReplaceWith(StartingOptionsSettings other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (ReferenceEquals(this, other)) return;
            CurrencyMultiplier = other.CurrencyMultiplier;
            StartingReputation = other.StartingReputation;
            Array.Copy(other.CurrencyOverrides, CurrencyOverrides, CurrencyOverrides.Length);
            Array.Copy(other.FactionReputation, FactionReputation, FactionReputation.Length);
            StandardSupplies = other.StandardSupplies;
            EquipmentQuantities.Clear();
            foreach (var pair in other.EquipmentQuantities) EquipmentQuantities.Add(pair.Key, pair.Value);
            RandomLoadout = other.RandomLoadout;
            RandomBudget = other.RandomBudget;
            RandomModItems = other.RandomModItems;
            RandomMultiples = other.RandomMultiples;
            RandomExclusions.Clear();
            RandomExclusions.UnionWith(other.RandomExclusions);
            RandomGuaranteed.Clear();
            foreach (var pair in other.RandomGuaranteed) RandomGuaranteed.Add(pair.Key, pair.Value);
            StartingSeason = other.StartingSeason;
            StartingSailDamage = other.StartingSailDamage;
            StartWithShepherd = other.StartWithShepherd;
            StartWithCat = other.StartWithCat;
            StartWithBooby = other.StartWithBooby;
            VirtualCrew.Clear();
            foreach (var member in other.VirtualCrew)
                if (member != null) VirtualCrew.Add(member.Copy());
        }

        internal bool TryValidate(out string reason)
        {
            reason = null;
            if (float.IsNaN(CurrencyMultiplier) || float.IsInfinity(CurrencyMultiplier) ||
                CurrencyMultiplier < 0f || CurrencyMultiplier > 100f)
                reason = "Starting currency multiplier must be between 0 and 100.";
            else if (StartingReputation < 0 || StartingReputation > 10)
                reason = "Starting faction reputation must be between 0 and 10.";
            else if (RandomBudget < 0 || RandomBudget > MaximumRandomBudget)
                reason = "Random loadout budget must be between 0 and " + MaximumRandomBudget + ".";
            else if (StartingSeason < 0 || StartingSeason >= SeasonNames.Length)
                reason = "Starting season must be Default, Winter, Spring, Summer or Autumn.";
            else if (Array.IndexOf(ValidSailDamageLevels, StartingSailDamage) < 0)
                reason = "Starting sail damage must be 0, 25, 50 or 75.";
            foreach (var amount in CurrencyOverrides)
                if (amount.HasValue && amount.Value < 0)
                    reason = "Currency overrides must be whole numbers from 0 to 2147483647, or blank.";
            foreach (var level in FactionReputation)
                if (level < 0 || level > 10)
                    reason = "Faction reputation overrides must be between 0 and 10.";
            foreach (var pair in EquipmentQuantities)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value < 0)
                    reason = "Equipment quantities must be whole numbers from 0 to " + int.MaxValue + ". Zero removes the selection.";
            }
            foreach (var pair in RandomGuaranteed)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value < 0)
                    reason = "Guaranteed equipment quantities must be whole numbers from 0 to " + int.MaxValue + ". Zero removes the selection.";
            }
            var firstOfficers = 0;
            foreach (var member in VirtualCrew)
            {
                if (member == null) continue;
                if (member.Role < 0 || member.Role >= StartingCrewMember.RoleNames.Length)
                    reason = "Virtual Crew role is out of range.";
                else if (member.Shift < 0 || member.Shift >= StartingCrewMember.ShiftNames.Length)
                    reason = "Virtual Crew shift is out of range.";
                else if (member.Strength < StartingCrewMember.MinStat || member.Strength > StartingCrewMember.MaxStat ||
                         member.Dexterity < StartingCrewMember.MinStat || member.Dexterity > StartingCrewMember.MaxStat ||
                         member.Constitution < StartingCrewMember.MinStat || member.Constitution > StartingCrewMember.MaxStat ||
                         member.Intelligence < StartingCrewMember.MinStat || member.Intelligence > StartingCrewMember.MaxStat ||
                         member.Wisdom < StartingCrewMember.MinStat || member.Wisdom > StartingCrewMember.MaxStat ||
                         member.Charisma < StartingCrewMember.MinStat || member.Charisma > StartingCrewMember.MaxStat)
                    reason = "Virtual Crew stats must be between 1 and 5.";
                if (member.Role == StartingCrewMember.FirstOfficerRole) firstOfficers++;
            }
            if (reason == null && firstOfficers > StartingCrewMember.MaxFirstOfficers)
                reason = "No more than two First Officers may be in the starting crew.";
            if (reason == null)
                try { Copy().NormalizeEquipment(); }
                catch (InvalidOperationException exception) { reason = exception.Message; }
            return reason == null;
        }
    }
}
