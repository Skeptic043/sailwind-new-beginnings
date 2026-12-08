using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NewBeginnings
{
    // Optional one-off free shipyard opened shortly after spawning so the player
    // can rig sails and parts before their supplies arrive and damage finalizes.
    internal static class StartupShipyard
    {
        private const float ReadinessTimeout = 90f;
        private const float AuxiliaryWaitTimeout = 5f;
        // Let the world settle before the yard opens, and the released boat
        // settle before the starter supplies are placed.
        private const float OpenHoldSeconds = 1f;
        private const float SupplyHoldSeconds = 2.5f;
        private static readonly FieldInfo BoatsInTriggerField =
            AccessTools.Field(typeof(Shipyard), "boatsInTrigger");

        private static int generation;
        private static Shipyard activeYard;
        private static Transform previousCurrentBoat;
        private static bool suppressUnmoor;
        private static bool suppressDayLog;
        private static float releasedAt = float.NegativeInfinity;

        internal static bool IsPending { get; private set; }
        internal static bool IsOpen => activeYard != null && ReferenceEquals(GameState.currentShipyard, activeYard);
        internal static bool IsPendingOrOpen => IsPending || IsOpen;
        internal static bool HoldsSupplies =>
            IsPendingOrOpen || Time.realtimeSinceStartup - releasedAt < SupplyHoldSeconds;
        internal static bool IsActiveYard(Shipyard yard) => yard != null && ReferenceEquals(yard, activeYard);

        internal static void Cancel()
        {
            ++generation;
            IsPending = false;
            suppressUnmoor = false;
            suppressDayLog = false;
            var yard = activeYard;
            var priorBoat = previousCurrentBoat;
            activeYard = null;
            previousCurrentBoat = null;
            if (yard == null) return;
            try
            {
                if (ReferenceEquals(GameState.currentShipyard, yard))
                {
                    yard.DischargeShip();
                    GameState.shipyardUpdatingOrder = false;
                    if (priorBoat != null) GameState.currentBoat = priorBoat;
                }
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("Startup shipyard could not discharge cleanly during cancellation: " + exception.Message);
            }
            try
            {
                if (yard != null && yard.gameObject != null) Object.Destroy(yard.gameObject);
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("Startup shipyard object could not be destroyed during cancellation: " + exception.Message);
            }
        }

        internal static void Arm(StartMenu menu, ResolvedStart selected)
        {
            Cancel();
            releasedAt = float.NegativeInfinity;
            if (selected == null || Plugin.Instance == null) return;
            IsPending = true;
            var token = generation;
            try
            {
                Plugin.Instance.StartCoroutine(OpenWhenReady(menu, selected, token));
            }
            catch (Exception exception)
            {
                IsPending = false;
                Plugin.Instance.Warn("Free starting shipyard could not be scheduled: " + exception.Message);
            }
        }

        private static IEnumerator OpenWhenReady(StartMenu menu, ResolvedStart selected, int token)
        {
            var gameplayWait = 0f;
            var auxiliaryWait = 0f;
            var openHold = 0f;
            var lastTick = Time.realtimeSinceStartup;
            while (token == generation && Plugin.Instance != null)
            {
                if (GameState.currentlyLoading || !FixedStart.IsSelectionStillActive(menu, selected))
                {
                    if (token == generation) IsPending = false;
                    yield break;
                }

                var now = Time.realtimeSinceStartup;
                var elapsed = Math.Max(0f, now - lastTick);
                lastTick = now;

                var awaitingInput = StartArrival.WaitingForPlayerInput();
                if (GameState.playing && !awaitingInput)
                    gameplayWait += elapsed;

                if (gameplayWait >= ReadinessTimeout)
                {
                    Plugin.Instance.Warn("Free starting shipyard timed out waiting for startup readiness.");
                    if (token == generation) IsPending = false;
                    yield break;
                }

                var baseReady = GameState.playing && !GameState.currentlyLoading && !GameState.justStarted &&
                    selected.Boat != null && selected.Boat.isPurchased() &&
                    !awaitingInput && !StartArrival.IsHoldingControl &&
                    // A yard opened under the pause menu leaves its buttons unusable.
                    Time.timeScale > 0f;

                var ready = false;
                if (baseReady)
                {
                    var leopardBusy = FixedStart.IsLeopardStart(selected) && LeopardStarterRig.IsPending;
                    var atSeaAwaitingEmbark = selected.Berth?.Mode == StartBerthMode.AtSea && GameState.currentBoat == null;
                    if (!leopardBusy && !atSeaAwaitingEmbark) ready = true;
                    else
                    {
                        auxiliaryWait += elapsed;
                        ready = auxiliaryWait >= AuxiliaryWaitTimeout;
                    }
                }
                openHold = ready ? openHold + elapsed : 0f;
                if (openHold >= OpenHoldSeconds) break;

                yield return null;
            }

            if (token != generation || Plugin.Instance == null) yield break;
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            if (token != generation || Plugin.Instance == null) yield break;
            if (GameState.currentlyLoading || !GameState.playing || !FixedStart.IsSelectionStillActive(menu, selected))
            {
                IsPending = false;
                yield break;
            }
            Open(selected);
        }

        private static void Open(ResolvedStart selected)
        {
            IsPending = false;
            if (selected?.Saveable == null || selected.Body == null ||
                ShipyardUI.instance == null || BoatCamera.instance == null ||
                PrefabsDirectory.instance == null || BoatsInTriggerField == null)
            {
                Plugin.Instance?.Warn("Free starting shipyard skipped: required game components are unavailable.");
                return;
            }
            if (GameState.currentShipyard != null)
            {
                Plugin.Instance?.Warn("Free starting shipyard skipped: another shipyard is already active.");
                return;
            }

            GameObject go = null;
            try
            {
                var ship = selected.Saveable.gameObject;
                var stock = StartupShipyardCatalog.ResolveLiveStock(ship.transform.position, selected.Region);

                go = new GameObject(stock.YardName);
                go.SetActive(false);
                go.transform.SetParent(ship.transform.parent, false);
                go.transform.SetPositionAndRotation(ship.transform.position, ship.transform.rotation);

                var editedPos = new GameObject("EditedShipPosition").transform;
                editedPos.SetParent(go.transform, false);
                var releasePos = new GameObject("ShipReleasePosition").transform;
                releasePos.SetParent(go.transform, false);

                var yard = go.AddComponent<Shipyard>();
                var sailInstaller = go.AddComponent<ShipyardSailInstaller>();
                var partsInstaller = go.AddComponent<ShipyardPartsInstaller>();
                var rotator = go.AddComponent<ShipyardCameraRotator>();
                rotator.enabled = false;

                yard.sailInstaller = sailInstaller;
                yard.partsInstaller = partsInstaller;
                yard.region = stock.Region;
                yard.availableSailColors = (int[])stock.Colors.Clone();
                yard.sailPrefabs = stock.SailPrefabs ?? Array.Empty<GameObject>();
                yard.editedShipPosition = editedPos;
                yard.shipReleasePosition = releasePos;
                BoatsInTriggerField.SetValue(yard, new List<GameObject> { ship });

                go.SetActive(true);

                previousCurrentBoat = GameState.currentBoat;
                activeYard = yard;

                suppressUnmoor = true;
                try { yard.ActivateDocuments(); }
                finally { suppressUnmoor = false; }

                if (!ReferenceEquals(GameState.currentShipyard, yard))
                {
                    Plugin.Instance?.Warn("Free starting shipyard did not admit the starting boat.");
                    activeYard = null;
                    previousCurrentBoat = null;
                    Object.Destroy(go);
                    return;
                }

                Plugin.Instance?.Report($"Opened free starting shipyard (region {yard.region}, {yard.sailPrefabs.Length} sails).");
            }
            catch (Exception exception)
            {
                activeYard = null;
                previousCurrentBoat = null;
                if (go != null) Object.Destroy(go);
                Plugin.Instance?.Warn("Free starting shipyard could not be opened: " + exception.Message);
            }
        }

        // Coroutines started on the yard as it discharges run on the yard and
        // stop if it is destroyed. The native release move finishes at once,
        // but other mods start longer ones: RadFixes grants five seconds of
        // impact immunity and would leave it on. Remove the yard after them.
        private const float DischargeGraceSeconds = 10f;

        private static IEnumerator DestroyAfterDischarge(GameObject target)
        {
            yield return new WaitForSeconds(DischargeGraceSeconds);
            GameState.shipyardUpdatingOrder = false;
            if (target != null) Object.Destroy(target);
        }

        [HarmonyPatch(typeof(BoatMooringRopes), "UnmoorAllRopes")]
        private static class PreserveMooringPatch
        {
            private static bool Prefix() => !suppressUnmoor;
        }

        [HarmonyPatch(typeof(Shipyard), "AddRefund")]
        private static class FreeRefundPatch
        {
            private static bool Prefix(Shipyard __instance) => !IsActiveYard(__instance);
        }

        [HarmonyPatch(typeof(Shipyard), "UpdateOrder", new[] { typeof(bool) })]
        private static class FreeOrderPatch
        {
            private static void Postfix(Shipyard __instance, ref int ___currentOrderTotal, ref string ___currentOrderText)
            {
                if (!IsActiveYard(__instance)) return;
                ___currentOrderTotal = 0;
                ___currentOrderText = "TOTAL: FREE";
                var orderText = ShipyardUI.instance != null ? ShipyardUI.instance.shipyardOrderText : null;
                if (orderText == null) return;
                orderText.SetTotalLine("TOTAL: FREE");
                orderText.DisplayCurrentText();
            }
        }

        [HarmonyPatch(typeof(Shipyard), "ConfirmOrder")]
        private static class FreeConfirmPatch
        {
            private static void Prefix(Shipyard __instance, ref int ___currentOrderTotal)
            {
                if (!IsActiveYard(__instance)) return;
                ___currentOrderTotal = 0;
                suppressDayLog = true;
            }

            private static Exception Finalizer(Exception __exception)
            {
                suppressDayLog = false;
                return __exception;
            }
        }

        [HarmonyPatch(typeof(DayLog), "LogTransaction", new[] { typeof(int), typeof(TransactionCategory) })]
        private static class SuppressDayLogPatch
        {
            private static bool Prefix() => !suppressDayLog;
        }

        [HarmonyPatch(typeof(Shipyard), "DischargeShip")]
        private static class DischargeCleanupPatch
        {
            private static void Postfix(Shipyard __instance)
            {
                // Native DischargeShip ignores Exit while the boat is still
                // moving into the yard, leaving the yard current and its UI
                // open. Keep the visit, so a later Exit discharges normally.
                if (!IsActiveYard(__instance) || ReferenceEquals(GameState.currentShipyard, __instance)) return;
                if (previousCurrentBoat != null)
                    GameState.currentBoat = previousCurrentBoat;
                activeYard = null;
                previousCurrentBoat = null;
                releasedAt = Time.realtimeSinceStartup;
                if (Plugin.Instance != null && __instance != null && __instance.gameObject != null)
                    Plugin.Instance.StartCoroutine(DestroyAfterDischarge(__instance.gameObject));
            }
        }
    }
}
