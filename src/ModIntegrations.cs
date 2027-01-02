using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    // Optional reflection-based integrations with other mods.
    // None of these are hard dependencies; absent mods are skipped silently and
    // unexpected signature mismatches log a warning without blocking the start.
    internal static class ModIntegrations
    {
        internal const string ClimateId = "com.raddude.climate";
        internal const string SailDamageId = "kap.saildamage";
        internal const string FurstMateId = "com.roy.furstmate";
        internal const string ShipShuffleId = "com.skeptic043.sailwind.shipshuffle";
        internal const string VirtualCrewId = "com.zorkinian.virtualcrew";
        internal const string RealisticSkiesId = "com.kingcam16.realisticskies";

        internal static bool HasClimate => IsLoaded(ClimateId);
        internal static bool HasSailDamage => IsLoaded(SailDamageId);
        internal static bool HasFurstMate => IsLoaded(FurstMateId);
        internal static bool HasShipShuffle => ShipShuffleEnabledEntry() != null;
        internal static bool HasVirtualCrew => IsLoaded(VirtualCrewId);
        internal static bool HasAny => HasClimate || HasSailDamage || HasFurstMate || HasShipShuffle || HasVirtualCrew;

        private static bool IsLoaded(string guid) =>
            Chainloader.PluginInfos != null &&
            Chainloader.PluginInfos.TryGetValue(guid, out var info) &&
            info?.Instance != null;

        private static Assembly PluginAssembly(string guid) =>
            Chainloader.PluginInfos != null &&
            Chainloader.PluginInfos.TryGetValue(guid, out var info) &&
            info?.Instance != null
                ? info.Instance.GetType().Assembly : null;

        private static ConfigEntry<bool> ShipShuffleEnabledEntry()
        {
            if (Chainloader.PluginInfos == null ||
                !Chainloader.PluginInfos.TryGetValue(ShipShuffleId, out var info) ||
                info?.Instance?.Config == null)
                return null;
            return info.Instance.Config.TryGetEntry<bool>(
                new ConfigDefinition("General", "Enabled"), out var entry)
                ? entry : null;
        }

        internal static bool GetShipShuffleEnabled() =>
            ShipShuffleEnabledEntry()?.Value ?? false;

        internal static void SetShipShuffleEnabled(bool enabled)
        {
            var entry = ShipShuffleEnabledEntry();
            if (entry == null || entry.Value == enabled) return;
            entry.Value = enabled;
            Plugin.Instance?.Report($"Ship Shuffle {(enabled ? "enabled" : "disabled")} from the Mods panel.");
        }

        // Computes the starting GameState.day for a Climate season (1=Winter..4=Autumn).
        internal static int SeasonStartDay(int season, int yearLength)
        {
            if (yearLength == 365)
            {
                switch (season)
                {
                    case 1: return 355;
                    case 2: return 81;
                    case 3: return 172;
                    case 4: return 264;
                    default: return 0;
                }
            }
            switch (season)
            {
                case 1: return 0;
                case 2: return 23;
                case 3: return 46;
                case 4: return 69;
                default: return 0;
            }
        }

        internal static void ApplyClimateSeason(StartingOptionsSettings options)
        {
            if (options == null || options.StartingSeason <= 0) return;
            var assembly = PluginAssembly(ClimateId);
            if (assembly == null) return;
            try
            {
                var yearLength = 92;
                var configsType = assembly.GetType("Climate.Configs", false);
                var yearEntry = configsType != null
                    ? AccessTools.Field(configsType, "yearLength")?.GetValue(null) as ConfigEntry<int>
                    : null;
                if (yearEntry != null && yearEntry.Value > 0) yearLength = yearEntry.Value;

                var targetDay = SeasonStartDay(options.StartingSeason, yearLength);
                GameState.day = targetDay;

                var windType = assembly.GetType("Climate.WindService", false);
                AccessTools.Method(windType, "UpdateDailyWindField")?.Invoke(null, null);

                var dateUiType = assembly.GetType("Climate.DateTextUI", false);
                var textMesh = dateUiType != null
                    ? AccessTools.Field(dateUiType, "textMesh")?.GetValue(null) as TextMesh
                    : null;
                if (textMesh != null)
                    AccessTools.Method(dateUiType, "UpdateDateText")?.Invoke(null, null);

                Plugin.Instance?.Report($"Climate starting season set to {StartingOptionsSettings.SeasonNames[options.StartingSeason]} (day {targetDay}, {yearLength}-day year).");
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("Climate starting season could not be applied: " + exception.Message);
            }
        }

        internal static int EffectiveSailDamage(StartingOptionsSettings options, Scenario scenario)
        {
            var configured = options?.StartingSailDamage ?? 0;
            if (configured > 0) return configured;
            return scenario?.DefaultSailDamage ?? 0;
        }

        internal static void ApplySailDamage(ResolvedStart selected)
        {
            var percent = EffectiveSailDamage(selected?.Options, selected?.Scenario);
            if (percent <= 0 || selected?.Body == null) return;
            var assembly = PluginAssembly(SailDamageId);
            if (assembly == null) return;
            try
            {
                var modelType = assembly.GetType("SailDamage.DamageModel", false);
                var instance = modelType != null ? AccessTools.Field(modelType, "Instance")?.GetValue(null) : null;
                var boatSailsMethod = modelType != null
                    ? AccessTools.Method(modelType, "BoatSails", new[] { typeof(Transform) })
                    : null;
                var setDamageMethod = modelType != null
                    ? AccessTools.Method(modelType, "SetDamage", new[] { typeof(Sail), typeof(float) })
                    : null;
                if (instance == null || boatSailsMethod == null || setDamageMethod == null)
                {
                    Plugin.Instance?.Warn("Sail Damage integration could not find DamageModel methods; starting sail damage was skipped.");
                    return;
                }
                var sails = boatSailsMethod.Invoke(null, new object[] { selected.Body.transform }) as Sail[];
                if (sails == null || sails.Length == 0)
                {
                    Plugin.Instance?.Warn("Starting sail damage skipped: no sails were found on the starting boat.");
                    return;
                }
                // Never apply 100% damage.
                var fraction = Mathf.Clamp(percent / 100f, 0f, 0.75f);
                var applied = 0;
                foreach (var sail in sails)
                {
                    if (sail == null) continue;
                    setDamageMethod.Invoke(instance, new object[] { sail, fraction });
                    applied++;
                }
                Plugin.Instance?.Report($"Applied {percent}% starting sail damage to {applied} sail(s) via Sail Damage.");
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("Starting sail damage could not be applied: " + exception.Message);
            }
        }

        internal static void ApplyFurstMatePets(ResolvedStart selected)
        {
            var options = selected?.Options;
            if (options == null || selected.Body == null) return;
            if (!options.StartWithShepherd && !options.StartWithCat && !options.StartWithBooby) return;
            var assembly = PluginAssembly(FurstMateId);
            if (assembly == null) return;

            var boatRefs = selected.Body.GetComponentInParent<BoatRefs>() ??
                selected.Body.GetComponentInChildren<BoatRefs>(true);
            if (boatRefs == null)
            {
                Plugin.Instance?.Warn("FurstMate starting pets skipped: BoatRefs was not found on the starting boat.");
                return;
            }

            if (options.StartWithShepherd) TrySpawnShepherd(assembly, boatRefs);
            if (options.StartWithCat) TrySpawnCat(assembly, boatRefs);
            if (options.StartWithBooby) TrySpawnBooby(assembly, boatRefs);
        }

        private static void TrySpawnShepherd(Assembly assembly, BoatRefs boatRefs)
        {
            try
            {
                var pluginType = assembly.GetType("FurstMate.FurstMatePlugin", false);
                var commandType = assembly.GetType("FurstMate.Command", false);
                var instance = pluginType != null ? AccessTools.Field(pluginType, "Instance")?.GetValue(null) : null;
                var spawn = pluginType != null && commandType != null
                    ? AccessTools.Method(pluginType, "Spawn", new[]
                        { typeof(BoatRefs), typeof(Vector3?), commandType, typeof(Vector3?) })
                    : null;
                if (instance == null || spawn == null)
                {
                    Plugin.Instance?.Warn("FurstMate shepherd could not be spawned: FurstMatePlugin.Spawn was not found.");
                    return;
                }
                AccessTools.Field(pluginType, "Food")?.SetValue(instance, 100f);
                AccessTools.Field(pluginType, "BoughtDay")?.SetValue(instance, GameState.day);
                var heel = Enum.ToObject(commandType, 0);
                spawn.Invoke(instance, new object[] { boatRefs, null, heel, null });
                Plugin.Instance?.Report("Spawned starting Aestrin Shepherd aboard via FurstMate.");
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("FurstMate shepherd could not be spawned: " + exception.Message);
            }
        }

        private static void TrySpawnCat(Assembly assembly, BoatRefs boatRefs)
        {
            try
            {
                var keeperType = assembly.GetType("FurstMate.CatKeeper", false);
                var instance = keeperType != null ? AccessTools.Field(keeperType, "Instance")?.GetValue(null) : null;
                var spawn = keeperType != null
                    ? AccessTools.Method(keeperType, "Spawn", new[]
                        { typeof(BoatRefs), typeof(Vector3?), typeof(Vector3?) })
                    : null;
                if (instance == null || spawn == null)
                {
                    Plugin.Instance?.Warn("FurstMate cat could not be spawned: CatKeeper.Spawn was not found.");
                    return;
                }
                AccessTools.Field(keeperType, "Food")?.SetValue(instance, 100f);
                spawn.Invoke(instance, new object[] { boatRefs, null, null });
                Plugin.Instance?.Report("Spawned starting Tavern Cat aboard via FurstMate.");
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("FurstMate cat could not be spawned: " + exception.Message);
            }
        }

        private static void TrySpawnBooby(Assembly assembly, BoatRefs boatRefs)
        {
            try
            {
                var keeperType = assembly.GetType("FurstMate.BirdKeeper", false);
                var instance = keeperType != null ? AccessTools.Field(keeperType, "Instance")?.GetValue(null) : null;
                var tame = keeperType != null ? AccessTools.Method(keeperType, "Tame", Type.EmptyTypes) : null;
                var come = keeperType != null
                    ? AccessTools.Method(keeperType, "Come", new[] { typeof(BoatRefs), typeof(bool) })
                    : null;
                if (instance == null || tame == null || come == null)
                {
                    Plugin.Instance?.Warn("FurstMate booby could not be spawned: BirdKeeper methods were not found.");
                    return;
                }
                tame.Invoke(instance, null);
                come.Invoke(instance, new object[] { boatRefs, true });
                Plugin.Instance?.Report("Spawned starting Wild Booby aboard via FurstMate.");
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("FurstMate booby could not be spawned: " + exception.Message);
            }
        }

        private static bool realisticSkiesResolved;
        private static FieldInfo lostAtSeaSelectedField;
        private static MethodInfo lostAtSeaShowMethod;
        private static MethodInfo lostAtSeaLeaveMethod;

        // Realistic Skies adds a "Lost at Sea" stop to Sailwind's native region
        // carousel without resetting it on Back. If the player viewed that stop
        // and returned to New Beginnings, clear its selection and restore the
        // native confirm button and preview ship before New Beginnings starts.
        internal static bool DismissRealisticSkiesScenario(StartMenu menu)
        {
            if (!realisticSkiesResolved)
            {
                realisticSkiesResolved = true;
                var assembly = PluginAssembly(RealisticSkiesId);
                if (assembly != null)
                {
                    var menuType = assembly.GetType("RealisticSkies.LostAtSeaMenu", false);
                    lostAtSeaSelectedField = menuType != null ? AccessTools.Field(menuType, "Selected") : null;
                    lostAtSeaShowMethod = menuType != null
                        ? AccessTools.Method(menuType, "Show", new[] { typeof(bool), typeof(StartMenu) }) : null;
                    var startType = assembly.GetType("RealisticSkies.LostAtSeaStart", false);
                    lostAtSeaLeaveMethod = startType != null
                        ? AccessTools.Method(startType, "LeaveScene", Type.EmptyTypes) : null;
                }
            }
            if (lostAtSeaSelectedField == null) return false;
            try
            {
                if (!(lostAtSeaSelectedField.GetValue(null) is bool selected) || !selected)
                    return false;
                lostAtSeaSelectedField.SetValue(null, false);
                if (menu != null)
                    lostAtSeaShowMethod?.Invoke(null, new object[] { false, menu });
                lostAtSeaLeaveMethod?.Invoke(null, null);
                Plugin.Instance?.DebugLog("Cleared Realistic Skies Lost at Sea selection on return to New Beginnings.");
                return true;
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("Realistic Skies Lost at Sea state could not be cleared: " + exception.Message);
                return false;
            }
        }

        private static readonly System.Random VirtualCrewRng = new System.Random();
        private static readonly string[] FallbackCrewNames =
        {
            "Silas", "Edmund", "Barnabas", "Gideon", "Margit", "Clara", "Tobias", "Hanna",
            "Callum", "Nora", "Rowan", "Maren", "Arthur", "Beatrice", "Jude", "Elin"
        };

        private static Assembly VirtualCrewCoreAssembly()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (string.Equals(asm.GetName().Name, "SailwindVirtualCrew.Core", StringComparison.OrdinalIgnoreCase))
                    return asm;
            }
            return null;
        }

        internal static string PickRandomVirtualCrewName()
        {
            try
            {
                var core = VirtualCrewCoreAssembly();
                var rosterType = core?.GetType("SailwindVirtualCrew.Core.CrewRoster", false);
                var pool = rosterType != null
                    ? AccessTools.Field(rosterType, "NamePool")?.GetValue(null) as string[]
                    : null;
                if (pool != null && pool.Length > 0)
                {
                    var picked = StartingCrewMember.CleanName(pool[VirtualCrewRng.Next(pool.Length)]);
                    if (picked.Length > 0) return picked;
                }
            }
            catch (Exception) { }
            return FallbackCrewNames[VirtualCrewRng.Next(FallbackCrewNames.Length)];
        }

        internal static IEnumerator ApplyVirtualCrew(ResolvedStart selected, Func<bool> current)
        {
            var assembly = PluginAssembly(VirtualCrewId);
            if (assembly == null) yield break;

            var managerType = assembly.GetType("SailwindVirtualCrew.VirtualCrewManager", false);
            var resolver = assembly.GetType("SailwindVirtualCrew.CrewBoatContextResolver", false);
            var activeBoat = resolver == null ? null : AccessTools.Method(resolver, "GetActiveTopBoat", Type.EmptyTypes);
            var activeKey = resolver == null ? null : AccessTools.Method(resolver, "GetActiveVesselKey", Type.EmptyTypes);
            var currentKey = managerType == null ? null : AccessTools.Property(managerType, "CurrentVesselKey");
            var instance = managerType == null ? null : AccessTools.Property(managerType, "Instance");
            if (instance == null || activeBoat == null || activeKey == null || currentKey == null)
            {
                Plugin.Instance?.Warn("Virtual Crew could not identify the starting vessel. Starting crew was skipped.");
                yield break;
            }

            var remaining = 90f;
            var last = Time.realtimeSinceStartup;
            var nextAttempt = 0f;
            var requestedScan = false;
            var added = new List<object>();
            Func<int> place = null;
            var placed = 0;
            while (current() && selected.Boat.isPurchased())
            {
                var now = Time.realtimeSinceStartup;
                var elapsed = now - last;
                last = now;
                if (place != null && !GameState.playing) yield break;
                // The shipyard and the initial input prompt can stay open indefinitely.
                if (StartupShipyard.IsPendingOrOpen || StartArrival.WaitingForPlayerInput())
                {
                    yield return null;
                    continue;
                }
                remaining -= elapsed;
                if (remaining <= 0f)
                {
                    Plugin.Instance?.Warn($"Virtual Crew startup timed out: {added.Count} joined, {placed} assigned resting spots aboard.");
                    yield break;
                }
                if (!GameState.playing || selected.Body.isKinematic ||
                    !selected.Body.gameObject.activeInHierarchy || now < nextAttempt)
                {
                    yield return null;
                    continue;
                }

                nextAttempt = now + 1f;
                try
                {
                    // The live boat can change before Virtual Crew finishes scanning it.
                    // Check both identities before adding anyone or updating rest locations.
                    if (activeBoat.Invoke(null, null) as Transform != selected.Saveable.transform)
                        continue;
                    if (!requestedScan)
                    {
                        RequestCrewScan(assembly);
                        requestedScan = true;
                    }
                    var manager = instance.GetValue(null, null);
                    var key = activeKey.Invoke(null, null) as string;
                    if (manager == null || string.IsNullOrEmpty(key) || key != currentKey.GetValue(manager, null) as string)
                        continue;
                    if (place == null)
                    {
                        place = AddStartingCrew(assembly, manager, selected, added);
                        if (place == null) yield break;
                        remaining = 30f;
                    }
                    placed = place();
                    if (placed == added.Count)
                    {
                        Plugin.Instance?.Report($"Virtual Crew: {added.Count} joined, {placed} assigned resting spots aboard.");
                        yield break;
                    }
                }
                catch (Exception exception)
                {
                    Plugin.Instance?.Warn($"Virtual Crew startup stopped after adding {added.Count}: " +
                        exception.GetBaseException().Message);
                    yield break;
                }
                yield return null;
            }
        }

        private static void RequestCrewScan(Assembly assembly)
        {
            var vcPluginType = assembly.GetType("SailwindVirtualCrew.Plugin", false);
            var vcPlugin = vcPluginType == null ? null : AccessTools.Property(vcPluginType, "Instance")?.GetValue(null, null);
            if (vcPlugin != null)
                AccessTools.Method(vcPluginType, "RequestVesselScan", Type.EmptyTypes)?.Invoke(vcPlugin, null);
        }

        private static Func<int> AddStartingCrew(Assembly assembly, object manager, ResolvedStart selected, List<object> added)
        {
            var roster = selected.Options.VirtualCrew;
            var core = VirtualCrewCoreAssembly() ?? assembly;
            var managerType = manager.GetType();
            var crewmanType = core.GetType("SailwindVirtualCrew.Crewman", false)
                ?? assembly.GetType("SailwindVirtualCrew.Crewman", false);
            var shipRoleType = core.GetType("SailwindVirtualCrew.ShipRole", false)
                ?? assembly.GetType("SailwindVirtualCrew.ShipRole", false);
            var crewShiftType = core.GetType("SailwindVirtualCrew.CrewShift", false)
                ?? assembly.GetType("SailwindVirtualCrew.CrewShift", false);
            var addToRoster = crewmanType == null ? null :
                AccessTools.Method(managerType, "AddToRoster", new[] { crewmanType });
            var crewRoster = AccessTools.Property(managerType, "Roster")?.GetValue(manager, null);
            var canJoin = crewRoster != null && shipRoleType != null
                ? AccessTools.Method(crewRoster.GetType(), "CanJoin",
                    new[] { shipRoleType, typeof(string).MakeByRefType() })
                : null;
            var ctor = crewmanType != null && shipRoleType != null && crewShiftType != null
                ? crewmanType.GetConstructor(new[]
                {
                    typeof(string), shipRoleType,
                    typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int),
                    typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int),
                    typeof(float), typeof(string), typeof(int), crewShiftType, typeof(bool)
                })
                : null;
            var setStaminaMax = crewmanType != null
                ? AccessTools.Method(crewmanType, "SetStaminaToMax", Type.EmptyTypes)
                : null;
            if (addToRoster == null || ctor == null || canJoin == null)
            {
                Plugin.Instance?.Warn("Virtual Crew integration could not find VirtualCrewManager or Crewman members; starting crew was skipped.");
                return null;
            }

            foreach (var spec in roster)
            {
                if (spec == null) continue;
                var roleValue = Enum.ToObject(shipRoleType, spec.Role);
                var shiftValue = Enum.ToObject(crewShiftType, spec.Shift);
                var args = new object[] { roleValue, null };
                if (!(bool)canJoin.Invoke(crewRoster, args))
                {
                    Plugin.Instance?.Warn("Virtual Crew skipped starting crew member " +
                        (string.IsNullOrEmpty(spec.Name) ? spec.RoleLabel : spec.Name) + ": " +
                        (args[1] as string ?? "cannot join roster"));
                    continue;
                }
                var name = StartingCrewMember.CleanName(spec.Name);
                if (name.Length == 0) name = PickRandomVirtualCrewName();
                var str = StartingCrewMember.ClampStat(spec.Strength);
                var dex = StartingCrewMember.ClampStat(spec.Dexterity);
                var con = StartingCrewMember.ClampStat(spec.Constitution);
                var intel = StartingCrewMember.ClampStat(spec.Intelligence);
                var wis = StartingCrewMember.ClampStat(spec.Wisdom);
                var cha = StartingCrewMember.ClampStat(spec.Charisma);
                var crewman = ctor.Invoke(new object[]
                {
                    name, roleValue,
                    str, dex, con, intel, wis, cha,
                    str, dex, con, intel, wis, cha,
                    -1f, null, -1, shiftValue, false
                });
                setStaminaMax?.Invoke(crewman, null);
                addToRoster.Invoke(manager, new[] { crewman });
                added.Add(crewman);
            }
            if (added.Count == 0) return null;

            // Use the resting-spot step of BringAboard. Custom crew have no
            // port recruit body to transfer, and do not need a trader transaction.
            var aboard = AccessTools.Method(crewRoster.GetType(), "IsAboard", new[] { crewmanType });
            var ensure = AccessTools.Method(managerType, "EnsureRestSpotAboard", new[] { crewmanType });
            var hasSpot = AccessTools.Method(managerType, "TryGetCrewRestLocation",
                new[] { crewmanType, typeof(Vector3).MakeByRefType(), typeof(Quaternion).MakeByRefType() });
            if (aboard == null || ensure == null || hasSpot == null)
            {
                Plugin.Instance?.Warn($"Virtual Crew: {added.Count} joined. Resting spot assignment is unavailable.");
                return null;
            }

            var pending = new List<object>(added);
            return () =>
            {
                for (var i = pending.Count - 1; i >= 0; --i)
                {
                    var member = pending[i];
                    if (!(bool)aboard.Invoke(crewRoster, new[] { member })) continue;
                    var args = new object[] { member, null, null };
                    if (!(bool)hasSpot.Invoke(manager, args))
                    {
                        ensure.Invoke(manager, new[] { member });
                        if (!(bool)hasSpot.Invoke(manager, args)) continue;
                    }
                    pending.RemoveAt(i);
                }
                return added.Count - pending.Count;
            };
        }
    }
}
