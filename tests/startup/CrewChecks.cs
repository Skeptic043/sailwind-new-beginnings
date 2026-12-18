using System.Reflection;
using NewBeginnings;
using UnityEngine;
using CrewManager = SailwindVirtualCrew.VirtualCrewManager;

static partial class Checks
{
    static Fixture BeginCrewStart(bool atSea)
    {
        CrewManager.Instance = new();
        SailwindVirtualCrew.Plugin.Instance.Scans = 0;
        GameState.playing = true;
        var f = new Fixture(beforeBegin: x =>
        {
            x.Selected.Options = new() { StandardSupplies = false };
            x.Selected.Options.VirtualCrew.Add(new() { Name = "Geoffrey", Role = 2, Shift = 1, Strength = 5 });
            x.Selected.Options.VirtualCrew.Add(new() { Name = "Faye" });
            if (atSea) x.Selected.Scenario = new() { Place = ScenarioPlace.FarAtSea };
        });
        f.Finish();
        Check(f.Selected.Boat.purchased, "crew fixture did not grant boat");
        return f;
    }

    static void StepCrew()
    {
        Time.realtimeSinceStartup += 1;
        Plugin.Instance.Routines.RemoveAll(r => !r.MoveNext());
    }

    static void StartingCrewAtDock() => CheckStartingCrew(false);
    static void StartingCrewAtSea() => CheckStartingCrew(true);

    static void CheckStartingCrew(bool atSea)
    {
        var f = BeginCrewStart(atSea);
        var vc = CrewManager.Instance;
        if (atSea)
        {
            StepCrew();
            Check(vc.Members.Count == 0, "crew placed before native physics release");
            f.Selected.Body.isKinematic = false; // BoatHorizon releases the at-sea hull.
        }
        StartupShipyard.Armed = true;
        StepCrew();
        Check(vc.Members.Count == 0, "crew spawned in shipyard");
        StartupShipyard.Armed = false;
        GameState.lastOwnedBoat = f.OldOwned;
        StepCrew();
        Check(vc.Members.Count == 0, "joined on wrong boat");
        GameState.lastOwnedBoat = f.Selected.Saveable.transform;
        vc.CurrentVesselKey = "previous";
        StepCrew();
        Check(vc.Members.Count == 0 && vc.Rest.Count == 0, "crew added under a stale vessel key");
        vc.CurrentVesselKey = "starter";
        StepCrew();
        Check(vc.Members.Count == 2 && vc.Rest.Count == 1, "expected starting crew and first rest spot without hull repair or supplies");
        vc.Ready = true;
        StepCrew();
        StepCrew();
        Check(vc.Members.Count == 2 && vc.Rest.Count == 2 && vc.Attempts == 3, "crew duplicated or failed to retry only missing spots");
        Check(SailwindVirtualCrew.Plugin.Instance.Scans == 1, "wrong vessel scan count");
        var first = vc.Members[0];
        Check(first.Name == "Geoffrey" && (int)first.Role == 2 && (int)first.Shift == 1 && first.Strength == 5, "crew settings lost");
    }

    static void StartingCrewTimeout()
    {
        BeginCrewStart(false);
        StepCrew();
        Time.realtimeSinceStartup += 31;
        StepCrew();
        var vc = CrewManager.Instance;
        Check(vc.Members.Count == 2 && vc.Rest.Count == 1 && Plugin.Instance.Routines.Count == 0 &&
            Plugin.Instance.Warnings.Any(w => w.Contains("timed out")), "placement timeout lost roster or left retries running");
    }

    static void StartingCrewCancelled()
    {
        BeginCrewStart(false);
        FixedStart.CancelStartWork();
        StepCrew();
        Check(CrewManager.Instance.Members.Count == 0, "cancelled roster added");

        BeginCrewStart(false);
        StepCrew();
        var vc = CrewManager.Instance;
        vc.Ready = true;
        GameState.currentlyLoading = true;
        StepCrew();
        Check(vc.Rest.Count == 1 && Plugin.Instance.Routines.Count == 0, "crew placement continued into saved-game loading");
        GameState.currentlyLoading = false;
    }
}

namespace NewBeginnings
{
    internal static partial class ModIntegrations
    {
        internal static bool HasVirtualCrew => true;
        const string VirtualCrewId = "crew";
        static Assembly PluginAssembly(string guid) => typeof(CrewManager).Assembly;
        static Assembly VirtualCrewCoreAssembly() => typeof(CrewManager).Assembly;
        static string PickRandomVirtualCrewName() => "Random";
    }
}

namespace SailwindVirtualCrew
{
    enum ShipRole { }
    enum CrewShift { }
    class Crewman
    {
        internal string Name;
        internal ShipRole Role;
        internal CrewShift Shift;
        internal int Strength;
        public Crewman(string name, ShipRole role, int str, int dex, int con, int intel, int wis, int cha,
            int a, int b, int c, int d, int e, int f, float stamina, string id, int model, CrewShift shift, bool crash)
            => (Name, Role, Strength, Shift) = (name, role, str, shift);
    }

    static class CrewBoatContextResolver
    {
        internal static Transform GetActiveTopBoat() => GameState.lastOwnedBoat;
        internal static string GetActiveVesselKey() => "starter";
    }

    class Plugin
    {
        public static Plugin Instance { get; } = new();
        internal int Scans;
        internal void RequestVesselScan() => Scans++;
    }

    class VirtualCrewManager
    {
        public static VirtualCrewManager Instance { get; set; }
        public VirtualCrewManager Roster => this;
        public string CurrentVesselKey { get; set; } = "starter";
        internal List<Crewman> Members = new();
        internal HashSet<Crewman> Rest = new();
        internal bool Ready;
        internal int Attempts;
        public bool CanJoin(ShipRole role, out string reason) { reason = null; return true; }
        public void AddToRoster(Crewman c) => Members.Add(c);
        public bool IsAboard(Crewman c) => Members.Contains(c);
        private void EnsureRestSpotAboard(Crewman c)
        {
            Attempts++;
            if (Ready || c == Members[0]) Rest.Add(c);
        }
        public bool TryGetCrewRestLocation(Crewman c, out Vector3 pos, out Quaternion rot)
        {
            pos = default;
            rot = default;
            return Rest.Contains(c);
        }
    }
}
