using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NewBeginnings
{
    // Open-water point choice, kept free of Unity scene access for tests.
    internal static class OpenWaterPicker
    {
        internal const int Attempts = 200;
        internal const float UnitsPerDegree = 9000f;
        // 3 degrees from any land = 27,000 world units.
        internal const float OpenOceanClearance = 3f * UnitsPerDegree;
        internal const float OpenOceanMargin = 5f * UnitsPerDegree;

        // Distance band from the anchor island and the clearance every island
        // centre must keep, in metres, for each at-sea place.
        internal static void Band(ScenarioPlace place, out float minimum, out float maximum, out float clearance)
        {
            if (place == ScenarioPlace.NearLand) { minimum = 600f; maximum = 1500f; clearance = 500f; }
            else if (place == ScenarioPlace.OpenOcean) { minimum = OpenOceanClearance; maximum = OpenOceanClearance + OpenOceanMargin; clearance = OpenOceanClearance; }
            else { minimum = 2500f; maximum = 6000f; clearance = 2000f; }
        }

        // A random direction and distance from the anchor (or across the whole
        // ocean box for OpenOcean). The first point that keeps its clearance
        // and is open water wins; otherwise the open-water point farthest from
        // every island, so the start still goes ahead.
        internal static bool TryPick(Vector2 anchor, IList<Vector2> islands, ScenarioPlace place,
            Func<Vector2, bool> openWater, System.Random random, out Vector2 point, out bool keptClearance)
        {
            Band(place, out var minimum, out var maximum, out var clearance);
            point = default(Vector2);
            keptClearance = false;
            var best = float.NegativeInfinity;

            float minX = anchor.x - OpenOceanMargin, maxX = anchor.x + OpenOceanMargin;
            float minZ = anchor.y - OpenOceanMargin, maxZ = anchor.y + OpenOceanMargin;
            if (place == ScenarioPlace.OpenOcean && islands != null && islands.Count > 0)
            {
                // Stay strictly inside the island bounding box so the spawn
                // never lands outside Sailwind's or Border Expander's world border.
                minX = islands.Min(i => i.x);
                maxX = islands.Max(i => i.x);
                minZ = islands.Min(i => i.y);
                maxZ = islands.Max(i => i.y);
            }

            var tries = place == ScenarioPlace.OpenOcean ? Attempts * 2 : Attempts;
            for (var attempt = 0; attempt < tries; attempt++)
            {
                Vector2 candidate;
                if (place == ScenarioPlace.OpenOcean)
                {
                    candidate = new Vector2(
                        minX + (float)random.NextDouble() * (maxX - minX),
                        minZ + (float)random.NextDouble() * (maxZ - minZ));
                }
                else
                {
                    var angle = random.NextDouble() * Math.PI * 2;
                    var distance = minimum + (float)random.NextDouble() * (maximum - minimum);
                    candidate = anchor + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * distance;
                }
                var nearest = islands == null || islands.Count == 0 ? float.PositiveInfinity :
                    islands.Min(island => (island - candidate).magnitude);
                if (nearest <= best || !openWater(candidate)) continue;
                best = nearest;
                point = candidate;
                if (nearest >= clearance) { keptClearance = true; return true; }
            }
            return !float.IsNegativeInfinity(best);
        }
    }

    // A start on the boat's deck at an open-water point, with no mooring,
    // hold or shore landing. The boat keeps native physics throughout.
    internal static class AtSeaStart
    {
        // Room a barrel needs under a deck above it.
        private const float MinimumHeadroom = 1.3f;
        private const float FirstLayerHeight = .8f;
        private const int MaximumRumBarrels = 40;
        // Enough for any sensible loadout; a huge customized quantity would
        // otherwise stall the start building one record per item.
        private const int MaximumDeckItems = 500;
        private static readonly System.Reflection.FieldInfo CachedItemsField =
            HarmonyLib.AccessTools.Field(typeof(BoatLocalItems), "cachedItems");
        private static readonly System.Reflection.FieldInfo ItemsLoadedField =
            HarmonyLib.AccessTools.Field(typeof(BoatLocalItems), "itemsLoaded");
        private static readonly System.Reflection.FieldInfo EmbarkerObserverField =
            HarmonyLib.AccessTools.Field(typeof(PlayerEmbarkerNew), "playerObserver");
        private static readonly System.Reflection.FieldInfo EmbarkerControllerField =
            HarmonyLib.AccessTools.Field(typeof(PlayerEmbarkerNew), "playerController");
        private static readonly System.Reflection.MethodInfo PlayerEmbarkMethod =
            HarmonyLib.AccessTools.Method(typeof(PlayerEmbarkerNew), "PlayerEmbark");

        internal static bool TryPlan(ResolvedStart selected, ScenarioPlace place, out StartBerthPlan plan, out string reason)
        {
            plan = null;
            reason = null;
            var island = selected.Island;
            if (island == null) { reason = "the anchor island is unavailable"; return false; }
            var anchor = Flat(island.GetPosition());
            var islands = Resources.FindObjectsOfTypeAll<IslandHorizon>()
                .Where(item => item != null && item.gameObject.scene.isLoaded && item.gameObject.activeInHierarchy)
                .Select(item => Flat(item.GetPosition())).ToList();
            if (!StartBerthPlanner.TryHeight(selected.Body, out var height, out reason)) return false;
            var random = new System.Random();
            if (!OpenWaterPicker.TryPick(anchor, islands, place, point => OpenWater(point, height), random,
                out var picked, out var kept))
            {
                reason = "no open water was found around " + island.name;
                return false;
            }
            if (!kept)
                Plugin.Instance?.Warn("No open-water point kept its full distance from every island; using the clearest one found.");
            var position = new Vector3(picked.x, height, picked.y);
            var rotation = Quaternion.Euler(0f, (float)(random.NextDouble() * 360.0), 0f);
            var frame = island.transform;
            plan = new StartBerthPlan
            {
                Destination = selected.Destination, Frame = frame, Mode = StartBerthMode.AtSea,
                LocalPosition = frame.InverseTransformPoint(position),
                LocalShorePosition = frame.InverseTransformPoint(position),
                LocalRotation = Quaternion.Inverse(frame.rotation) * rotation
            };
            Plugin.Instance?.Report($"At-sea start {place} chosen {Vector2.Distance(anchor, picked):F0} m from {island.name}.");
            return true;
        }

        // Land, rock or seabed within a hull's draft rejects the point. Some
        // islands carry flat sea-level sheets kilometres wide (Clear Mind's
        // Plane colliders), which are not land.
        private static bool OpenWater(Vector2 point, float height) =>
            !Physics.RaycastAll(new Vector3(point.x, height + 400f, point.y), Vector3.down, 800f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Any(hit => hit.point.y > height - 8f && hit.collider.bounds.size.y > .1f);

        // A boat-root local place for one item, with the room above it.
        internal sealed class CargoSlot
        {
            internal Vector3 Point;
            internal float Headroom;
        }

        // Where the player stands and where cargo goes, from the boat's own
        // walk colliders, so modded boats work as long as they can be walked on.
        internal sealed class DeckSurvey
        {
            internal Vector3 Player;
            internal BoatCargoPlacement.BoatSpace Space;
            internal readonly List<CargoSlot> Slots = new List<CargoSlot>();
        }

        // Every upward floor in the fine walk-collider grid, lowest hold first.
        internal static DeckSurvey SurveyDeck(ResolvedStart selected)
        {
            if (!BoatCargoPlacement.TryScan(selected, out var space)) return null;
            var survey = new DeckSurvey { Player = space.PlayerSpot, Space = space };
            // Keep coarse slot estimates for fillWithRum barrel budgeting.
            foreach (var cell in space.Cells)
            {
                if (cell.StrictInterior && cell.Ix % 4 == 0 && cell.Iz % 4 == 0 &&
                    Flat(new Vector3(cell.X, cell.FloorY, cell.Z) - survey.Player).sqrMagnitude > 1.35f * 1.35f)
                {
                    var headroom = float.IsPositiveInfinity(cell.CeilingY) ? float.PositiveInfinity : cell.CeilingY - cell.FloorY;
                    if (headroom >= MinimumHeadroom)
                        survey.Slots.Add(new CargoSlot { Point = new Vector3(cell.X, cell.FloorY, cell.Z), Headroom = headroom });
                }
            }
            return survey;
        }

        private static Vector2 Flat(Vector3 value) => new Vector2(value.x, value.z);

        // Ensures the player actually embarks onto the boat's walk collider at
        // an at-sea start. On hulls whose world-space deck does not trigger
        // PlayerEmbarkerNew.OnTriggerEnter on frame 1 (such as Sh'ba), an
        // unembarked player would otherwise fall straight through into the sea.
        internal static System.Collections.IEnumerator EnsurePlayerAboard(ResolvedStart selected, DeckSurvey survey)
        {
            if (selected?.Saveable == null || survey?.Space == null || survey.Space.EmbarkCollider == null)
                yield break;
            var deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline &&
                   (Refs.charController == null || !Refs.charController.enabled) && !GameState.playing)
                yield return null;
            if (selected.Saveable == null || Refs.charController == null || Refs.observerMirror == null)
                yield break;
            if (GameState.currentBoat != null) yield break;

            var embarker = Resources.FindObjectsOfTypeAll<PlayerEmbarkerNew>()
                .FirstOrDefault(e => e != null && e.gameObject.scene.isLoaded &&
                                     EmbarkerObserverField?.GetValue(e) as Transform == Refs.observerMirror.transform &&
                                     EmbarkerControllerField?.GetValue(e) as Transform == Refs.charController.transform);
            if (embarker == null || PlayerEmbarkMethod == null) yield break;

            var cc = Refs.charController;
            var wasEnabled = cc.enabled;
            cc.enabled = false;
            try
            {
                var worldPos = survey.Space.BoatRoot.TransformPoint(survey.Player + Vector3.up * 0.95f);
                var bow = Vector3.ProjectOnPlane(survey.Space.BoatRoot.forward, Vector3.up);
                var worldRot = bow.sqrMagnitude > .01f ? Quaternion.LookRotation(bow) : survey.Space.BoatRoot.rotation;
                Refs.observerMirror.transform.SetPositionAndRotation(worldPos, worldRot);
                cc.transform.SetPositionAndRotation(worldPos, worldRot);
                embarker.ObserverTriggerEnter(survey.Space.EmbarkCollider);
                PlayerEmbarkMethod.Invoke(embarker, null);
                Plugin.Instance?.DebugLog($"At-sea start embarked player directly on {survey.Space.BoatRoot.name} at boat-local {survey.Player}.");
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Warn("At-sea direct player embark failed: " + exception.Message);
            }
            finally
            {
                cc.enabled = wasEnabled;
            }
        }

        // Parented to the boat, facing the bow. Native start code reads it once,
        // so it is removed shortly after.
        internal static Transform MakePlayerTarget(ResolvedStart selected, Vector3 player)
        {
            var marker = new GameObject("New Beginnings at-sea player target").transform;
            marker.SetParent(selected.Saveable.transform, false);
            marker.localPosition = player + Vector3.up * 1.05f;
            var bow = Vector3.ProjectOnPlane(selected.Saveable.transform.forward, Vector3.up);
            marker.rotation = bow.sqrMagnitude > .01f ? Quaternion.LookRotation(bow) : Quaternion.identity;
            UnityEngine.Object.Destroy(marker.gameObject, 30f);
            return marker;
        }

        private sealed class Cargo
        {
            internal SavePrefabData Data;
            internal GameObject Prefab;
            internal bool Packable, Rum;
        }

        // Hands the chosen equipment to the boat's native saved-item cache, the
        // same path a saved game uses to put cargo back aboard. Sailwind spawns
        // it while the hull is held still and owns it from then on. Small items
        // go into crates the way a saved crate's contents are restored.
        internal static void Stow(ResolvedStart selected, Dictionary<string, int> equipment, DeckSurvey survey, bool fillWithRum, bool dropOverflowInWater = true)
        {
            var items = selected.Saveable.GetComponent<BoatLocalItems>();
            if (items == null) { Plugin.Instance?.Warn("The starting boat has no native item cache; no deck cargo was added."); return; }
            var cargo = new List<Cargo>();
            if (equipment.Values.Sum(value => (long)value) > MaximumDeckItems)
                Plugin.Instance?.Warn($"More than {MaximumDeckItems} items were chosen for an at-sea start; only the first {MaximumDeckItems} are stowed.");
            foreach (var pair in equipment.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                var data = Template(pair.Key, out var packable, out var prefab);
                if (data == null) continue;
                for (var count = 0; count < pair.Value && cargo.Count < MaximumDeckItems; count++)
                    cargo.Add(new Cargo { Data = Copy(data), Prefab = prefab, Packable = packable });
            }
            var carrier = AdditionalEquipment.CarrierPrefab(out var capacity);
            var carrierIndex = carrier != null ? carrier.GetComponent<SaveablePrefab>()?.prefabIndex ?? -1 : -1;
            var loose = cargo.Where(item => item.Packable).ToList();
            var crates = new List<Cargo>();
            if (capacity > 0 && carrierIndex >= 0 && loose.Count > 0)
            {
                cargo.RemoveAll(item => item.Packable);
                var used = new HashSet<int>(SaveablePrefab.existingInstanceIds ?? new List<int>());
                var random = new System.Random();
                for (var index = 0; index < loose.Count; index += capacity)
                {
                    int id;
                    do id = random.Next(1, int.MaxValue); while (!used.Add(id));
                    var crate = new Cargo
                    {
                        Prefab = carrier,
                        Data = new SavePrefabData(Vector3.zero, Quaternion.identity, carrierIndex, true, false,
                            carrier.GetComponent<ShipItem>().health, 0f, -1, 0, -1, 0, 0, id)
                    };
                    crates.Add(crate);
                    foreach (var item in loose.Skip(index).Take(capacity)) item.Data.crateId = id;
                }
            }
            var rumCount = 0;
            if (fillWithRum)
            {
                var rum = Template(StartLoadout.RumBarrelKey, out _, out var rumPrefab);
                var free = Math.Min(MaximumRumBarrels, Math.Max(0, survey.Slots.Count - cargo.Count - crates.Count));
                for (; rum != null && rumCount < free; rumCount++) cargo.Add(new Cargo { Data = Copy(rum), Prefab = rumPrefab, Rum = true });
            }
            // The lowest places go first: rum and water mixed together for a
            // drunken hold, then barrels and other large items, then crates.
            var shuffle = new System.Random();
            var order = cargo.Where(item => item.Rum || fillWithRum && item.Data.prefabIndex == WaterBarrelIndex)
                .OrderBy(item => shuffle.Next())
                .Concat(cargo.Where(item => !(item.Rum || fillWithRum && item.Data.prefabIndex == WaterBarrelIndex)))
                .Concat(crates).ToList();

            var boatRot = selected.Saveable.transform.rotation;
            var placed = new List<Cargo>();
            if (survey.Space != null && survey.Space.Cells.Count > 0)
            {
                var specs = new List<BoatCargoItemSpec>(order.Count);
                var prefabBounds = new Bounds[order.Count];
                for (var i = 0; i < order.Count; i++)
                {
                    var shipItem = order[i].Prefab != null ? order[i].Prefab.GetComponent<ShipItem>() : null;
                    if (shipItem == null || !StarterCargoGeometry.TryBounds(shipItem, Quaternion.identity, out var b))
                        b = new Bounds(shipItem != null ? shipItem.transform.position : Vector3.zero, new Vector3(0.55f, 0.55f, 0.55f));
                    prefabBounds[i] = b;
                    var isCrate = shipItem is ShipItemCrate;
                    var isBarrel = order[i].Rum || order[i].Data.prefabIndex == WaterBarrelIndex ||
                        (order[i].Prefab != null && order[i].Prefab.name.IndexOf("barrel", StringComparison.OrdinalIgnoreCase) >= 0);
                    specs.Add(new BoatCargoItemSpec
                    {
                        Index = i,
                        Width = Mathf.Max(0.20f, b.size.x),
                        Height = Mathf.Max(0.15f, b.size.y),
                        Depth = Mathf.Max(0.20f, b.size.z),
                        StackableBase = (isCrate && shipItem != null && StarterCargoGeometry.IsUprightBox(shipItem, Quaternion.identity)) || isBarrel,
                        CanStackOnCrate = isCrate || isBarrel || (shipItem != null && !shipItem.big),
                        AllowQuarterTurn = true,
                        Priority = isBarrel ? 0 : isCrate ? 2 : 1
                    });
                }
                var planner = new BoatCargoPlanner(survey.Space.Cells);
                var plan = planner.Plan(specs, bounds => BoatCargoPlacement.IsStructureClear(survey.Space, bounds), survey.Player, 0.85f);
                foreach (var slot in plan.Placed)
                {
                    var entry = order[slot.ItemIndex];
                    var shipItem = entry.Prefab != null ? entry.Prefab.GetComponent<ShipItem>() : null;
                    var b = prefabBounds[slot.ItemIndex];
                    var pivotRef = shipItem != null ? shipItem.transform.position : Vector3.zero;
                    var yawRot = Quaternion.Euler(0f, slot.YawDegrees, 0f);
                    var pivotOffset = yawRot * new Vector3(b.center.x - pivotRef.x, b.min.y - pivotRef.y, b.center.z - pivotRef.z);
                    Add(items, selected, entry.Data, slot.LocalBottomCenter - pivotOffset, boatRot * yawRot);
                    placed.Add(entry);
                }
                if (plan.Overflow.Count > 0)
                {
                    if (dropOverflowInWater)
                    {
                        for (var k = 0; k < plan.Overflow.Count; k++)
                        {
                            var entry = order[plan.Overflow[k]];
                            var angle = (k % 14) * (Mathf.PI * 2f / 14f) + (k / 14) * 0.30f;
                            var radius = 4.2f + (k / 14) * 1.3f;
                            var waterLocal = new Vector3(Mathf.Cos(angle) * radius, 0.5f, Mathf.Sin(angle) * radius);
                            Add(items, selected, entry.Data, waterLocal, boatRot);
                            placed.Add(entry);
                        }
                        Plugin.Instance?.Report($"At-sea overflow: {plan.Overflow.Count} items dropped into the water around the boat.");
                    }
                    else
                    {
                        Plugin.Instance?.Warn($"The boat had room for {placed.Count} items; {plan.Overflow.Count} were left out.");
                    }
                }
            }
            else if (order.Count > 0)
            {
                var fallback = survey.Player + Vector3.up * FirstLayerHeight + Vector3.forward;
                Add(items, selected, order[0].Data, fallback, boatRot);
                placed.Add(order[0]);
                if (order.Count > 1)
                    Plugin.Instance?.Warn($"The boat has room for 1 item; {order.Count - 1} were left out.");
            }

            // Packed items load at their crate and are put inside it natively.
            foreach (var item in loose.Where(item => item.Data.crateId != 0))
            {
                var crate = placed.FirstOrDefault(entry => entry.Data.instanceId == item.Data.crateId);
                if (crate != null) Add(items, selected, item.Data, crate.Data.position, boatRot);
            }
            items.SetItemsLoaded(false);
            Plugin.Instance?.Report($"At-sea cargo: {placed.Count} items and crates ({loose.Count(item => item.Data.crateId != 0)} packed in {crates.Count} crates, {rumCount} rum barrels) on {survey.Space?.Cells.Count ?? 0} deck cells.");
        }

        private const int WaterBarrelIndex = 10;

        private static void Add(BoatLocalItems items, ResolvedStart selected, SavePrefabData data, Vector3 place, Quaternion rotation)
        {
            data.position = place;
            data.rotation = rotation;
            data.itemParentObject = selected.Saveable.sceneIndex;
            items.AddCachedItemFromSaveData(data);
        }

        // Undo Stow on a start cancelled before its cargo spawned, so a later
        // save load or start does not find these records in the boat's cache.
        internal static Action Snapshot(ResolvedStart selected)
        {
            var items = selected.Saveable != null ? selected.Saveable.GetComponent<BoatLocalItems>() : null;
            if (items == null || CachedItemsField == null || ItemsLoadedField == null) return () => { };
            var cached = CachedItemsField.GetValue(items) as List<SavePrefabData>;
            var previous = cached != null ? new List<SavePrefabData>(cached) : null;
            var loaded = (bool)ItemsLoadedField.GetValue(items);
            return () =>
            {
                if (items == null) return;
                CachedItemsField.SetValue(items, previous);
                ItemsLoadedField.SetValue(items, loaded);
            };
        }

        private static SavePrefabData Template(string key, out bool packable, out GameObject prefab)
        {
            packable = false;
            prefab = null;
            if (key == AdditionalEquipment.WallHooksKey)
            {
                Plugin.Instance?.Warn("A box of wall hooks cannot be stowed at sea; it was left out.");
                return null;
            }
            prefab = AdditionalEquipment.ResolveKey(key, out var entry);
            var item = prefab != null ? prefab.GetComponent<ShipItem>() : null;
            var saveable = prefab != null ? prefab.GetComponent<SaveablePrefab>() : null;
            if (item == null || saveable == null)
            {
                Plugin.Instance?.Warn("Starting equipment " + key + " is unavailable and was left out.");
                return null;
            }
            float health = item.health, amount = item.amount;
            if (entry.Water.HasValue && item is ShipItemBottle bottle)
            {
                amount = entry.Water.Value ? 1f : 0f;
                health = entry.Water.Value ? bottle.GetCapacity() : 0f;
            }
            packable = AdditionalEquipment.CanPackPrefab(prefab, entry);
            return new SavePrefabData(Vector3.zero, Quaternion.identity, saveable.prefabIndex, true, false,
                health, amount, -1, 0, -1, 0, 0, 0);
        }

        private static SavePrefabData Copy(SavePrefabData data) =>
            new SavePrefabData(Vector3.zero, Quaternion.identity, data.prefabIndex, true, false,
                data.itemHealth, data.itemAmount, -1, 0, -1, 0, 0, 0);

        // Native recovery returns the boat to the last visited port.
        internal static Port NearestRecoveryPort(Vector3 position, IEnumerable<RecoveryPort> ports) =>
            ports?.Where(port => port != null && port.parentPort != null && port.boatPos != null)
                .OrderBy(port => (port.transform.position - position).sqrMagnitude)
                .Select(port => port.parentPort).FirstOrDefault();
    }

    // Drunkenness set once when the player takes control of a scenario start.
    internal static class ScenarioAlcohol
    {
        private static float pending = -1f;

        internal static void Arm(float alcohol) => pending = alcohol > 0f ? alcohol : -1f;
        internal static void Cancel() => pending = -1f;

        internal static void Tick()
        {
            if (pending < 0f || !GameState.playing || GameState.currentlyLoading) return;
            PlayerNeeds.alcohol = pending;
            Plugin.Instance?.Report($"Scenario drunkenness set to {pending:F0}.");
            pending = -1f;
        }
    }
}
