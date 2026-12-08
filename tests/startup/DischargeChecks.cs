// The free starting shipyard's exit: native DischargeShip ignores Exit while
// the boat is still moving in, and other mods start coroutines on the yard as
// it discharges (RadFixes runs five seconds of impact immunity on it).
// Starter supplies wait for the yard and a short hold after it closes.
using System;
using System.Collections;

namespace DischargeBoundary
{
    internal static class DischargeChecks
    {
        internal static void Run(Action<bool, string> check)
        {
            var yard = new Shipyard();
            var priorBoat = new Transform();
            StartupShipyard.activeYard = yard;
            StartupShipyard.previousCurrentBoat = priorBoat;
            Plugin.Instance.Started.Clear();

            // The game ignored Exit, so the yard is still current and its UI open.
            GameState.currentShipyard = yard;
            StartupShipyard.Discharged(yard);
            check(StartupShipyard.IsActiveYard(yard) && Plugin.Instance.Started.Count == 0 && !yard.gameObject.Destroyed,
                "an Exit the game ignored must keep the free shipyard open and alive");
            Time.realtimeSinceStartup = 100f;
            check(StartupShipyard.HoldsSupplies, "starter supplies must wait while the free shipyard is open");

            // A later Exit discharges.
            GameState.currentShipyard = null;
            GameState.currentBoat = null;
            StartupShipyard.Discharged(yard);
            check(!StartupShipyard.IsActiveYard(yard) && GameState.currentBoat == priorBoat,
                "a completed exit must end the free shipyard and restore the current boat");
            check(Plugin.Instance.Started.Count == 1, "a completed exit must schedule the yard's removal once");
            Time.realtimeSinceStartup = 102f;
            check(StartupShipyard.HoldsSupplies, "starter supplies must wait a moment after the free shipyard closes");
            Time.realtimeSinceStartup = 103f;
            check(!StartupShipyard.HoldsSupplies, "starter supplies must follow shortly after the free shipyard closes");
            var removal = Plugin.Instance.Started[0];
            check(removal.MoveNext() && removal.Current is WaitForSeconds wait && wait.Seconds > 5f && !yard.gameObject.Destroyed,
                "the yard must outlive coroutines started on it at discharge, such as RadFixes' five seconds of impact immunity");
            GameState.shipyardUpdatingOrder = true;
            check(!removal.MoveNext() && yard.gameObject.Destroyed && !GameState.shipyardUpdatingOrder,
                "the temporary yard must be removed after the grace period");

            // A normal shipyard is not ours to clean up.
            var normal = new Shipyard();
            Plugin.Instance.Started.Clear();
            StartupShipyard.Discharged(normal);
            check(Plugin.Instance.Started.Count == 0 && !normal.gameObject.Destroyed, "a normal shipyard's exit must be left alone");
        }
    }
}
