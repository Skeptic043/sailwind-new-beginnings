using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace NewBeginnings
{
    internal static partial class StarterCargo
    {
        static readonly HashSet<ShipItem> Captured = new();
        static Quaternion CupUprightRotation(Quaternion rotation) => rotation;
        static int checks;
        static void Check(bool ok, string text)
        {
            if (!ok)
                throw new Exception(text);
            checks++;
        }

        static bool Near(float a, float b) => MathF.Abs(a - b) < .0015f;
        static bool Near(Vector3 a, Vector3 b) => (a - b).magnitude < .002f;
        static bool Near(Bounds a, Bounds b) => Near(a.center, b.center) && Near(a.size, b.size);
        static ShipItem Item(bool inactive = false)
        {
            var i = new GameObject().Add<ShipItem>();
            i.gameObject.activeSelf = !inactive;
            return i;
        }

        static ItemRigidbody Body(ShipItem i)
        {
            var b = new GameObject().Add<ItemRigidbody>();
            i.Body = b;
            b.Item = i;
            return b;
        }

        static BoxCollider Box(Component c, Vector3 center, Vector3 size)
        {
            var b = c.gameObject.Add<BoxCollider>();
            b.center = center;
            b.size = size;
            return b;
        }

        static Collider Obstacle(Vector3 center, Vector3 size, bool embark = false)
        {
            var c = new GameObject().Add<Collider>();
            c.rawWorldBounds = new(center, size);
            c.isTrigger = embark;
            if (embark)
                c.gameObject.tag = "EmbarkCol";
            Physics.obstacles.Add(c);
            return c;
        }

        static Bounds Bounds(ShipItem i)
        {
            Check(StarterCargoGeometry.TryBounds(i, i.Planned, out var b), "shape unavailable");
            return b;
        }

        static void Main()
        {
            // Installed carrier prefab104 exact BoxCollider dimensions, projected from a stale native body.
            var i = Item(true);
            i.transform.position = new(1000, 50, -2000);
            i.Planned = Quaternion.Euler(0, 90, 0);
            var body = Body(i);
            body.transform.position = new(-800, 600, 500);
            body.transform.rotation = Quaternion.Euler(0, 37, 0);
            body.gameObject.activeSelf = false;
            var box = Box(body, new(.001874f, .174686f, 0), new(1.05562f, .462466f, .626068f));
            var inactive = Bounds(i);
            Check(Near(inactive.center, new(1000, 50.174686f, -2000.001874f)) && Near(inactive.size, new(.626068f, .462466f, 1.05562f)), "inactive body box was not projected through the planned yaw");
            var radius = FootprintRadius(i);
            var floor = new Vector3(3, 1.8f, 5);
            var placed = PutBottomOnSurface(i, floor, i.Planned);
            Check(Near(placed.y, 1.8f + .462466f / 2 - .174686f + .04f), "inactive item was dropped from fallback height or embedded in floor");
            Check(IsInsideEmbarkVolume(i, floor, i.Planned) == false, "empty scene has an embark overlap");
            var query = Physics.LastQuery;
            Check(query.size.x > .6f && query.size.z > 1f && Near(query.center.x, 3), "inactive embark query collapsed or queried the old origin");
            Physics.obstacles.Clear();
            Obstacle(new(3.3f, 2.0f, 5), new(.15f, .4f, .2f));
            Check(!HasCargoClearance(i, floor, i.Planned, null), "inactive carrier accepted an intersecting fixture");
            var solidQuery = Physics.LastQuery;
            i.gameObject.activeSelf = true;
            body.gameObject.activeSelf = true;
            Check(Near(Bounds(i), inactive) && Near(radius, FootprintRadius(i)) && Near(placed, PutBottomOnSurface(i, floor, i.Planned)), "activation changed authored bounds, spacing or floor placement");
            Check(!HasCargoClearance(i, floor, i.Planned, null) && Near(solidQuery, Physics.LastQuery), "activation changed collision clearance query");
            box.enabled = false;
            Check(Near(Bounds(i), inactive), "temporarily disabled native collider lost its physical shape");
            Physics.obstacles.Clear();
            Obstacle(new(3.3f, 2.0f, 5), new(.15f, .4f, .2f), true);
            Check(IsInsideEmbarkVolume(i, floor, i.Planned), "crate inside embark volume was accepted");
            Check(HasCargoClearance(i, floor, i.Planned, null), "trigger was incorrectly treated as a solid fixture");
            var reserved = new List<GroundSlot>
            {
                new()
                {
                    Point = floor,
                    Radius = radius
                }
            };
            Check(!IsSlotClear(new() { Point = floor + Vector3.right * .6f, Radius = radius }, reserved), "two full carrier shapes still fit an overlapping0.6m spacing");
            Check(!IsSlotClear(new() { Point = floor + new Vector3(.6f, 0, 1f), Radius = radius }, reserved), "neighboring carrier corners overlap when centre spacing is reduced");
            Check(IsSlotClear(new() { Point = floor + Vector3.right * (2 * radius + .05f), Radius = radius }, reserved), "separate carrier shapes were rejected");
            // Native body's child collider offset, rotation and nonuniform scale survive its unrelated world pose.
            var j = Item(true);
            j.Planned = Quaternion.Euler(0, 90, 0);
            var jb = Body(j);
            jb.transform.position = new(80, 200, -40);
            jb.transform.rotation = Quaternion.Euler(0, -25, 0);
            Box(jb, Vector3.zero, Vector3.one * .2f);
            var child = new GameObject();
            child.transform.SetParent(jb.transform);
            child.transform.localPosition = new(4, 1, 0);
            child.transform.localRotation = Quaternion.Euler(0, 90, 0);
            child.transform.localScale = new(2, .5f, 1);
            Box(child.transform, new(.25f, .2f, .4f), new(1, 2, 3));
            var childBounds = Bounds(j);
            Check(Near(childBounds.min, new(-1.5f, -.1f, -5.9f)) && Near(childBounds.max, new(.5f, 1.6f, .1f)), "child offset, rotation or scale omitted");
            // Before native AddCollider runs, read supported authored geometry without activation.
            var k = Item(true);
            k.Planned = Quaternion.Euler(0, 90, 0);
            k.transform.localScale = new(2, .5f, 3);
            var mesh = k.gameObject.Add<MeshCollider>();
            mesh.sharedMesh = new()
            {
                bounds = new(new(.2f, .3f, .4f), new(1, 2, 3))
            };
            var meshBounds = Bounds(k);
            Check(Near(meshBounds.center, new(1.2f, .15f, -.4f)) && Near(meshBounds.size, new(9, 1, 2)), "authored mesh bounds or scale omitted");
            var cap = Item(true);
            cap.transform.localScale = new(3, 2, 4);
            var c = cap.gameObject.Add<CapsuleCollider>();
            c.radius = .2f;
            c.height = 2;
            c.direction = 1;
            var capsule = Bounds(cap);
            Check(Near(capsule.size, new(1.6f, 4, 1.6f)), "capsule radius did not use perpendicular scale");
            var nativeSub = new GameObject();
            nativeSub.tag = "ItemSubcollider";
            nativeSub.transform.SetParent(cap.transform);
            nativeSub.transform.localPosition = new(3, 0, 0);
            Box(nativeSub.transform, Vector3.zero, Vector3.one);
            Check(Bounds(cap).max.x > 10, "authored native subcollider missing before initialization");
            Check(!StarterCargoGeometry.TryBounds(Item(true), Quaternion.identity, out _), "missing shape fabricated bounds");
            RunStackChecks();
            RunBoatCargoReachabilityChecks();
            CheckBoatRecovery();
            RunRangeParkingChecks();
            Console.WriteLine($"PASS {checks} actual cargo geometry/placement checks: inactive/active, stale body, planned yaw, child offsets and scales, native shapes, floor, solid and embark volume, neighbor separation, boat cargo reachability. Managed scene doubles; no live PhysX acceptance.");
        }

        static void RunBoatCargoReachabilityChecks()
        {
            // Model a double-hull boat (like the Brig):
            // - Open main deck at y=4.0 (ix 0..7, iz 0..7)
            // - Companionway stairs stepping down at ix=3..4, iz=0..3 (y=3.5, 3.0, 2.5, 2.0)
            // - Real cabin sole at y=2.0, ceiling=3.9 (ix 0..7, iz 3..7)
            // - Sealed bilge void between hull and sole at y=1.2, ceiling=1.95 (ix 0..7, iz 3..7)
            // - Hollow wall/bulkhead cavity at y=2.0, ceiling=3.9 (ix 8..10, iz 3..7) separated by a wall at ix=7|8
            var cells = new List<BoatDeckCell>();
            BoatDeckCell MakeCell(int ix, int iz, float floorY, float ceilingY, bool openDeck) => new()
            {
                Ix = ix,
                Iz = iz,
                X = ix * 0.25f,
                Z = iz * 0.25f,
                FloorY = floorY,
                CeilingY = ceilingY,
                Level = (int)MathF.Round(floorY / 0.5f),
                OpenDeck = openDeck,
                StrictInterior = true
            };

            for (var ix = 0; ix <= 7; ix++)
            for (var iz = 0; iz <= 7; iz++)
                cells.Add(MakeCell(ix, iz, 4.0f, float.PositiveInfinity, true));

            // Companionway stairs from deck (y=4.0) down to hold sole (y=2.0)
            for (var ix = 3; ix <= 4; ix++)
            {
                cells.Add(MakeCell(ix, 0, 3.5f, float.PositiveInfinity, true));
                cells.Add(MakeCell(ix, 1, 3.0f, 4.8f, false));
                cells.Add(MakeCell(ix, 2, 2.5f, 4.3f, false));
            }

            // Real hold sole + bilge void directly underneath the sole
            for (var ix = 0; ix <= 7; ix++)
            for (var iz = 3; iz <= 7; iz++)
            {
                cells.Add(MakeCell(ix, iz, 2.0f, 3.9f, false));
                cells.Add(MakeCell(ix, iz, 1.2f, 1.95f, false)); // bilge void between hull and sole
            }

            // Sealed wall/bulkhead cavity at hold height, blocked by a wall between ix=7 and ix=8
            for (var ix = 8; ix <= 10; ix++)
            for (var iz = 3; iz <= 7; iz++)
                cells.Add(MakeCell(ix, iz, 2.0f, 3.9f, false));

            var reachable = BoatCargoPlanner.FilterReachableCells(cells, (a, b, _) =>
                (a.Ix == 7 && b.Ix == 8) || (a.Ix == 8 && b.Ix == 7));

            Check(reachable.TrueForAll(c => c.FloorY >= 1.99f), "bilge void cell beneath the sole leaked through reachability filter");
            Check(reachable.TrueForAll(c => c.Ix <= 7), "sealed bulkhead cavity behind wall leaked through reachability filter");
            Check(reachable.Exists(c => !c.OpenDeck && MathF.Abs(c.FloorY - 2.0f) < 0.01f), "real hold sole reachable via stairs was dropped");

            var smallCrates = new List<BoatCargoItemSpec>();
            for (var idx = 0; idx < 6; idx++)
                smallCrates.Add(new BoatCargoItemSpec
                {
                    Index = idx,
                    Width = 0.50f,
                    Height = 0.45f,
                    Depth = 0.50f,
                    StackableBase = true,
                    CanStackOnCrate = true
                });

            var plan = new BoatCargoPlanner(reachable).Plan(smallCrates);
            Check(plan.Placed.Count == 6 && plan.Overflow.Count == 0, "small crates failed to pack into reachable hold");
            Check(plan.Placed.TrueForAll(s => s.LocalBottomCenter.y >= 2.0f && s.LocalBottomCenter.x <= 7 * 0.25f),
                "a small crate was placed in the bilge void or behind a bulkhead wall");

            // Closed-hatch ship (e.g., Swan): no open stairs from top deck, full-height
            // berth deck below (1.9 m headroom, 64 cells) plus low-headroom sub-hatch
            // hold (1.05 m headroom) and a tiny isolated compartment (9 cells).
            var closedHatchCells = new List<BoatDeckCell>();
            for (var ix = 0; ix <= 7; ix++)
            for (var iz = 0; iz <= 7; iz++)
            {
                closedHatchCells.Add(MakeCell(ix, iz, 4.0f, float.PositiveInfinity, true));
                closedHatchCells.Add(MakeCell(ix, iz, 2.0f, 3.9f, false)); // berth deck (1.9 m headroom, 64 cells)
                closedHatchCells.Add(MakeCell(ix, iz, 0.9f, 1.95f, false)); // sub-hatch compartment (1.05 m headroom)
            }
            for (var ix = 10; ix <= 12; ix++)
            for (var iz = 1; iz <= 3; iz++)
                closedHatchCells.Add(MakeCell(ix, iz, 2.0f, 3.9f, false)); // tiny isolated cubby (9 cells)

            var closedReachable = BoatCargoPlanner.FilterReachableCells(closedHatchCells);
            Check(closedReachable.Exists(c => !c.OpenDeck && MathF.Abs(c.FloorY - 2.0f) < 0.01f && c.Ix <= 7),
                "full-height below-deck room under a closed hatch was dropped");
            Check(closedReachable.TrueForAll(c => c.FloorY >= 1.99f),
                "low-headroom sub-hatch compartment leaked into reachable cells");
            Check(closedReachable.TrueForAll(c => c.Ix <= 7),
                "tiny isolated compartment leaked into reachable cells");

            var closedPlan = new BoatCargoPlanner(closedReachable).Plan(smallCrates);
            Check(closedPlan.Placed.Count == 6 && closedPlan.Placed.TrueForAll(s => s.LocalBottomCenter.y < 3.9f),
                "cargo on a closed-hatch ship was placed on top deck instead of below deck");

            // Swan's lower hold: a second sealed level under the closed berth deck,
            // reached only through closed scuttles. Its keel trough has standing
            // headroom, but it lies under the berth deck, not under reachable space.
            var stackedCells = new List<BoatDeckCell>();
            for (var ix = 0; ix <= 7; ix++)
            for (var iz = 0; iz <= 7; iz++)
            {
                stackedCells.Add(MakeCell(ix, iz, 4.0f, float.PositiveInfinity, true));
                // Berth deck under the open deck; fittings filter out its floor at iz 0..3.
                if (iz >= 4) stackedCells.Add(MakeCell(ix, iz, 2.0f, 3.9f, false));
                stackedCells.Add(MakeCell(ix, iz, 0.2f, 1.95f, false)); // lower hold under the berth deck
            }
            var stackedReachable = BoatCargoPlanner.FilterReachableCells(stackedCells);
            Check(stackedReachable.Exists(c => !c.OpenDeck && MathF.Abs(c.FloorY - 2.0f) < 0.01f),
                "closed berth deck under the open deck was dropped beside a lower hold");
            Check(stackedReachable.TrueForAll(c => c.FloorY >= 1.99f),
                "sealed lower hold under a closed berth deck leaked into reachable cells");
            var stackedPlan = new BoatCargoPlanner(stackedReachable).Plan(smallCrates);
            Check(stackedPlan.Placed.Count == 6 && stackedPlan.Placed.TrueForAll(s =>
                    s.LocalBottomCenter.y >= 1.99f && s.LocalBottomCenter.y < 3.9f),
                "small crates were stowed in the sealed lower hold instead of the berth deck");
        }

        static bool InvokeDestroyPrefix(ShipItem item)
        {
            var patch = typeof(StarterCargo).GetNestedType("ProtectNativeStarterItemsPatch", BindingFlags.NonPublic);
            var prefix = patch?.GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic);
            Check(prefix != null, "ProtectNativeStarterItemsPatch.Prefix not found");
            return (bool)prefix.Invoke(null, new object[] { item });
        }

        static void RunRangeParkingChecks()
        {
            var savedArmed = armed;
            var savedRecovering = GameState.recovering;
            var savedScope = difficultyAdjustmentScope;
            var savedRosterFinalized = rosterFinalized;
            try
            {
                armed = new ResolvedStart();
                difficultyAdjustmentScope = null;
                rosterFinalized = false;
                GameState.recovering = false;
                Captured.Clear();

                // 1. Blocked removal parks the item.
                var parkedItem = Item();
                parkedItem.sold = true;
                var parkedBody = Body(parkedItem);
                parkedBody.OutOfRange = true;
                parkedBody.DestroyFrames = 11;
                parkedBody.DistanceTimer = 0f;
                Captured.Add(parkedItem);

                Check(!InvokeDestroyPrefix(parkedItem), "armed out-of-range starter item removal was not blocked");
                Check(!parkedBody.OutOfRange, "blocked starter item remained marked out of range");
                Check(parkedBody.DestroyFrames == 0, "blocked starter item kept nonzero destroy frame counter");
                Check(parkedBody.DistanceTimer > 1000f, "blocked starter item did not park distance check timer");

                // 2. Placement restores it.
                ResetPackedDistance(parkedItem);
                Check(!parkedBody.OutOfRange && parkedBody.DestroyFrames == 0 && parkedBody.DistanceTimer == 0f,
                    "placement reset did not restore range check timer to zero");

                // 3. Disarm without placement restores it.
                parkedBody.OutOfRange = true;
                parkedBody.DestroyFrames = 11;
                parkedBody.DistanceTimer = 0f;
                Check(!InvokeDestroyPrefix(parkedItem), "re-parked starter item removal was not blocked");
                Check(parkedBody.DistanceTimer > 1000f, "re-parked starter item did not park distance check timer");
                Disarm();
                Check(parkedBody.DistanceTimer == 0f, "Disarm without placement did not restore parked distance check timer");

                // 4. No effect on other items.
                armed = new ResolvedStart();
                Captured.Clear();

                var uncaptured = Item();
                uncaptured.sold = true;
                var uncapturedBody = Body(uncaptured);
                uncapturedBody.OutOfRange = true;
                uncapturedBody.DestroyFrames = 11;
                uncapturedBody.DistanceTimer = 2f;
                Check(InvokeDestroyPrefix(uncaptured), "uncaptured item removal was blocked");
                Check(uncapturedBody.OutOfRange && uncapturedBody.DestroyFrames == 11 && uncapturedBody.DistanceTimer == 2f,
                    "uncaptured item range state was modified");

                var inRange = Item();
                inRange.sold = true;
                var inRangeBody = Body(inRange);
                inRangeBody.OutOfRange = false;
                inRangeBody.DestroyFrames = 0;
                inRangeBody.DistanceTimer = 3f;
                Captured.Add(inRange);
                Check(InvokeDestroyPrefix(inRange), "in-range captured item removal was blocked");
                Check(!inRangeBody.OutOfRange && inRangeBody.DestroyFrames == 0 && inRangeBody.DistanceTimer == 3f,
                    "in-range captured item range state was modified");

                var onBoat = Item();
                onBoat.sold = true;
                onBoat.currentWalkCol = new GameObject().transform;
                var onBoatBody = Body(onBoat);
                onBoatBody.OutOfRange = true;
                onBoatBody.DestroyFrames = 5;
                onBoatBody.DistanceTimer = 4f;
                Captured.Add(onBoat);
                Check(InvokeDestroyPrefix(onBoat), "embarked captured item removal was blocked");
                Check(onBoatBody.OutOfRange && onBoatBody.DestroyFrames == 5 && onBoatBody.DistanceTimer == 4f,
                    "embarked captured item range state was modified");
            }
            finally
            {
                Captured.Clear();
                armed = savedArmed;
                GameState.recovering = savedRecovering;
                difficultyAdjustmentScope = savedScope;
                rosterFinalized = savedRosterFinalized;
            }
        }
    }
}
