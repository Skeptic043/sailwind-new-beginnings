using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    // Pure boat-local cargo space representation, kept free of Unity scene
    // physics so offline tests can exercise hold-first packing, headroom,
    // stacking caps and overflow directly.
    internal sealed class BoatDeckCell
    {
        internal int Ix;
        internal int Iz;
        internal float X;
        internal float Z;
        internal float FloorY;
        internal float CeilingY;
        internal int Level;
        internal bool OpenDeck;
        internal bool StrictInterior;
    }

    internal sealed class BoatCargoItemSpec
    {
        internal int Index;
        internal float Width;
        internal float Height;
        internal float Depth;
        internal bool StackableBase;
        internal bool CanStackOnCrate;
        internal bool AllowQuarterTurn = true;
        internal int Priority;
    }

    internal sealed class BoatCargoPlacementResult
    {
        internal readonly List<BoatCargoSlot> Placed = new List<BoatCargoSlot>();
        internal readonly List<int> Overflow = new List<int>();
    }

    internal sealed class BoatCargoSlot
    {
        internal int ItemIndex;
        internal Vector3 LocalBottomCenter;
        internal float YawDegrees;
        internal int Level;
        internal bool Stacked;
        internal int SupportIndex = -1;
    }

    internal sealed class BoatCargoPlanner
    {
        internal const float DefaultCellSize = 0.25f;
        internal const float HorizontalGap = 0.02f;
        internal const float VerticalGap = 0.02f;
        internal const float HeadroomMargin = 0.04f;
        internal const float MaxFloorSlopeDelta = 0.25f;
        internal const float MinWalkableHeadroom = 1.10f;
        internal const float MinEnclosedDeckHeadroom = 1.50f;
        internal const int MinEnclosedDeckCells = 24;
        internal const float MaxEnclosedCeilingGap = 0.50f;
        internal const float MaxWalkStepHeight = 0.70f;
        internal const float MinTransitOverlap = 0.90f;
        internal const float MinReachOverlap = 0.50f;
        internal const int MaxHoldStackItems = 4;
        internal const float MaxHoldStackHeight = 2.4f;
        internal const int MaxDeckStackItems = 3;
        // Allows double-stacking full barrels (~1.92 m) or 2-3 crates on the top deck.
        internal const float MaxDeckStackHeight = 2.05f;

        private sealed class StackColumn
        {
            internal int TopItemIndex;
            internal float CenterX;
            internal float CenterZ;
            internal float Width;
            internal float Depth;
            internal float BaseY;
            internal float TopY;
            internal float CeilingY;
            internal int Level;
            internal bool OpenDeck;
            internal int Count;
            internal float YawDegrees;
        }

        private readonly float cellSize;
        private readonly List<BoatDeckCell> cells;
        private readonly Dictionary<long, List<BoatDeckCell>> grid = new Dictionary<long, List<BoatDeckCell>>();
        private readonly List<int> levels;
        private readonly Vector2 center;

        internal BoatCargoPlanner(IEnumerable<BoatDeckCell> deckCells, float cellSize = DefaultCellSize)
        {
            this.cellSize = Mathf.Max(0.05f, cellSize);
            cells = (deckCells ?? Array.Empty<BoatDeckCell>()).ToList();
            foreach (var cell in cells)
            {
                var key = CellKey(cell.Ix, cell.Iz);
                if (!grid.TryGetValue(key, out var list))
                {
                    list = new List<BoatDeckCell>(2);
                    grid[key] = list;
                }
                list.Add(cell);
            }
            levels = cells.Select(c => c.Level).Distinct().OrderBy(l => l).ToList();
            if (cells.Count > 0)
                center = new Vector2(cells.Average(c => c.X), cells.Average(c => c.Z));
        }

        internal static long CellKey(int ix, int iz) => ((long)ix << 32) | (uint)iz;

        // Keeps only deck and hold cells reachable from open-deck seeds without
        // passing through walls or sealed cavities (such as the bilge gap between
        // a boat's outer hull and its cabin sole).
        internal static List<BoatDeckCell> FilterReachableCells(
            List<BoatDeckCell> allCells,
            Func<BoatDeckCell, BoatDeckCell, float, bool> isBlockedBetween = null)
        {
            if (allCells == null || allCells.Count == 0)
                return new List<BoatDeckCell>();

            var byColumn = new Dictionary<long, List<BoatDeckCell>>();
            for (var i = 0; i < allCells.Count; i++)
            {
                var cell = allCells[i];
                var key = CellKey(cell.Ix, cell.Iz);
                if (!byColumn.TryGetValue(key, out var list))
                {
                    list = new List<BoatDeckCell>(2);
                    byColumn[key] = list;
                }
                list.Add(cell);
            }

            var seeds = allCells.Where(c => c.OpenDeck && c.StrictInterior).ToList();
            if (seeds.Count == 0)
                seeds = allCells.Where(c => c.OpenDeck).ToList();
            if (seeds.Count == 0)
                return new List<BoatDeckCell>(allCells);

            var reached = new HashSet<BoatDeckCell>();
            var queue = new Queue<BoatDeckCell>();
            for (var i = 0; i < seeds.Count; i++)
            {
                var seed = seeds[i];
                if (reached.Add(seed))
                    queue.Enqueue(seed);
            }

            var dx = new[] { -1, 1, 0, 0 };
            var dz = new[] { 0, 0, -1, 1 };

            void FloodFrom(Queue<BoatDeckCell> pending, HashSet<BoatDeckCell> target)
            {
                while (pending.Count > 0)
                {
                    var current = pending.Dequeue();
                    var currentHeadroom = current.CeilingY - current.FloorY;
                    if (currentHeadroom < MinWalkableHeadroom)
                        continue;

                    for (var d = 0; d < 4; d++)
                    {
                        var key = CellKey(current.Ix + dx[d], current.Iz + dz[d]);
                        if (!byColumn.TryGetValue(key, out var neighbors))
                            continue;

                        for (var j = 0; j < neighbors.Count; j++)
                        {
                            var next = neighbors[j];
                            if (target.Contains(next) || reached.Contains(next))
                                continue;
                            if (Mathf.Abs(next.FloorY - current.FloorY) > MaxWalkStepHeight)
                                continue;

                            var overlapBottom = Mathf.Max(current.FloorY, next.FloorY);
                            var overlapTop = Mathf.Min(current.CeilingY, next.CeilingY);
                            var overlap = overlapTop - overlapBottom;
                            var nextHeadroom = next.CeilingY - next.FloorY;
                            var requiredOverlap = nextHeadroom >= MinWalkableHeadroom
                                ? MinTransitOverlap
                                : MinReachOverlap;
                            if (overlap < requiredOverlap)
                                continue;

                            var probeY = overlapBottom + Mathf.Min(0.45f, overlap * 0.5f);
                            if (isBlockedBetween != null && isBlockedBetween(current, next, probeY))
                                continue;

                            if (target.Add(next) && nextHeadroom >= MinWalkableHeadroom)
                                pending.Enqueue(next);
                        }
                    }
                }
            }

            FloodFrom(queue, reached);

            // Ships whose companionways or main hatches spawn closed (such as Swan)
            // seal off real standing-headroom below-deck rooms from open-deck seeds.
            // Admit an unreached interior component only when it has a substantial
            // standing-headroom floor (>= 1.50 m headroom, >= 24 interior cells),
            // leaving sealed bilges and tiny sub-hatch compartments excluded.
            // The room must lie directly under space reached from the open deck,
            // so a hold under a closed berth deck (Swan's scuttles) stays out.
            var deckReached = new HashSet<BoatDeckCell>(reached);
            bool UnderDeckReached(BoatDeckCell cell)
            {
                BoatDeckCell above = null;
                foreach (var other in byColumn[CellKey(cell.Ix, cell.Iz)])
                    if (other.FloorY > cell.FloorY && (above == null || other.FloorY < above.FloorY))
                        above = other;
                // The ceiling must be that floor's underside, not a dropped floor between.
                return above != null && deckReached.Contains(above) &&
                    above.FloorY - cell.CeilingY <= MaxEnclosedCeilingGap;
            }
            var visitedEnclosed = new HashSet<BoatDeckCell>();
            for (var i = 0; i < allCells.Count; i++)
            {
                var start = allCells[i];
                if (start.OpenDeck || !start.StrictInterior || reached.Contains(start) || visitedEnclosed.Contains(start))
                    continue;
                if (start.CeilingY - start.FloorY < MinEnclosedDeckHeadroom)
                    continue;

                var component = new HashSet<BoatDeckCell> { start };
                var componentQueue = new Queue<BoatDeckCell>();
                componentQueue.Enqueue(start);
                FloodFrom(componentQueue, component);
                visitedEnclosed.UnionWith(component);

                var standingInteriorCount = 0;
                foreach (var cell in component)
                    if (!cell.OpenDeck && cell.StrictInterior && cell.CeilingY - cell.FloorY >= MinEnclosedDeckHeadroom &&
                        UnderDeckReached(cell))
                        standingInteriorCount++;

                if (standingInteriorCount >= MinEnclosedDeckCells)
                    reached.UnionWith(component);
            }

            return allCells.Where(reached.Contains).ToList();
        }

        internal BoatCargoPlacementResult Plan(
            IList<BoatCargoItemSpec> items,
            Func<Bounds, bool> isStructureClear = null,
            Vector3? playerExclusion = null,
            float playerExclusionRadius = 1.25f)
        {
            var result = new BoatCargoPlacementResult();
            if (items == null || items.Count == 0) return result;
            if (cells.Count == 0)
            {
                for (var i = 0; i < items.Count; i++) result.Overflow.Add(items[i].Index);
                return result;
            }

            var placedBounds = new List<Bounds>();
            var stacks = new List<StackColumn>();

            // Place larger and stackable items first so crates form neat bases
            // and bulky furniture claims open floor before small items fragment it.
            var ordered = items
                .OrderBy(item => item.Priority)
                .ThenByDescending(item => item.StackableBase)
                .ThenByDescending(item => item.Width * item.Depth)
                .ThenByDescending(item => item.Height)
                .ToList();

            foreach (var item in ordered)
            {
                if (TryPlaceItem(item, placedBounds, stacks, isStructureClear, playerExclusion, playerExclusionRadius, out var slot))
                    result.Placed.Add(slot);
                else
                    result.Overflow.Add(item.Index);
            }
            return result;
        }

        private bool TryPlaceItem(
            BoatCargoItemSpec item,
            List<Bounds> placedBounds,
            List<StackColumn> stacks,
            Func<Bounds, bool> isStructureClear,
            Vector3? playerExclusion,
            float playerExclusionRadius,
            out BoatCargoSlot slot)
        {
            slot = null;
            var yaws = item.AllowQuarterTurn && Mathf.Abs(item.Width - item.Depth) > 0.04f
                ? new[] { 0f, 90f }
                : new[] { 0f };

            // Fill each level bottom-up: hold first, stacking in the hold before
            // moving up to the next deck level.
            foreach (var level in levels)
            {
                if (item.CanStackOnCrate &&
                    TryStackOnLevel(item, level, yaws, placedBounds, stacks, isStructureClear, out slot))
                    return true;

                if (TryFloorOnLevel(item, level, yaws, placedBounds, stacks, isStructureClear,
                        playerExclusion, playerExclusionRadius, strictOnly: true, out slot))
                    return true;

                if (TryFloorOnLevel(item, level, yaws, placedBounds, stacks, isStructureClear,
                        playerExclusion, playerExclusionRadius, strictOnly: false, out slot))
                    return true;
            }
            return false;
        }

        private bool TryStackOnLevel(
            BoatCargoItemSpec item,
            int level,
            float[] yaws,
            List<Bounds> placedBounds,
            List<StackColumn> stacks,
            Func<Bounds, bool> isStructureClear,
            out BoatCargoSlot slot)
        {
            slot = null;
            var candidates = stacks
                .Where(s => s.Level == level)
                .OrderBy(s => s.Count)
                .ThenBy(s => s.TopY)
                .ToList();

            foreach (var column in candidates)
            {
                var maxItems = column.OpenDeck ? MaxDeckStackItems : MaxHoldStackItems;
                var maxHeight = column.OpenDeck ? MaxDeckStackHeight : MaxHoldStackHeight;
                if (column.Count >= maxItems) continue;

                var bottomY = column.TopY + VerticalGap;
                var topY = bottomY + item.Height;
                if (topY - column.BaseY > maxHeight) continue;
                if (topY + HeadroomMargin > column.CeilingY) continue;

                foreach (var yaw in yaws)
                {
                    var w = yaw == 0f ? item.Width : item.Depth;
                    var d = yaw == 0f ? item.Depth : item.Width;
                    // Stacked item footprint must stay reasonably supported by the column base.
                    if (w > column.Width + 0.14f || d > column.Depth + 0.14f) continue;

                    var bounds = MakeBounds(column.CenterX, bottomY, column.CenterZ, w, item.Height, d);
                    if (OverlapsAny(bounds, placedBounds)) continue;
                    if (isStructureClear != null && !isStructureClear(bounds)) continue;

                    placedBounds.Add(ExpandHorizontal(bounds, HorizontalGap * 0.5f));
                    column.TopY = topY;
                    column.Count++;
                    if (item.StackableBase)
                    {
                        column.Width = Mathf.Min(column.Width, w);
                        column.Depth = Mathf.Min(column.Depth, d);
                    }
                    else
                    {
                        // Non-stackable top item closes this column from further stacking.
                        column.Count = maxItems;
                    }
                    slot = new BoatCargoSlot
                    {
                        ItemIndex = item.Index,
                        LocalBottomCenter = new Vector3(column.CenterX, bottomY, column.CenterZ),
                        YawDegrees = yaw,
                        Level = level,
                        Stacked = true,
                        SupportIndex = column.TopItemIndex
                    };
                    column.TopItemIndex = item.Index;
                    return true;
                }
            }
            return false;
        }

        private bool TryFloorOnLevel(
            BoatCargoItemSpec item,
            int level,
            float[] yaws,
            List<Bounds> placedBounds,
            List<StackColumn> stacks,
            Func<Bounds, bool> isStructureClear,
            Vector3? playerExclusion,
            float playerExclusionRadius,
            bool strictOnly,
            out BoatCargoSlot slot)
        {
            slot = null;
            var levelCells = cells
                .Where(c => c.Level == level && (!strictOnly || c.StrictInterior))
                // Pack from the center/forward inward so cargo sits neatly in the hull.
                .OrderBy(c => (new Vector2(c.X, c.Z) - center).sqrMagnitude)
                .ToList();

            foreach (var cell in levelCells)
            {
                if (playerExclusion.HasValue)
                {
                    var p = playerExclusion.Value;
                    var dx = cell.X - p.x;
                    var dz = cell.Z - p.z;
                    if (Mathf.Abs(cell.FloorY - p.y) < 1.5f &&
                        dx * dx + dz * dz < playerExclusionRadius * playerExclusionRadius)
                        continue;
                }

                foreach (var yaw in yaws)
                {
                    var w = yaw == 0f ? item.Width : item.Depth;
                    var d = yaw == 0f ? item.Depth : item.Width;
                    if (!TryFootprintSupport(cell, w, d, strictOnly, out var floorY, out var ceilingY, out var openDeck))
                        continue;
                    if (floorY + item.Height + HeadroomMargin > ceilingY)
                        continue;

                    var bottomY = floorY + VerticalGap;
                    var bounds = MakeBounds(cell.X, bottomY, cell.Z, w, item.Height, d);
                    if (OverlapsAny(bounds, placedBounds)) continue;
                    if (isStructureClear != null && !isStructureClear(bounds)) continue;

                    placedBounds.Add(ExpandHorizontal(bounds, HorizontalGap * 0.5f));
                    if (item.StackableBase)
                    {
                        stacks.Add(new StackColumn
                        {
                            TopItemIndex = item.Index,
                            CenterX = cell.X,
                            CenterZ = cell.Z,
                            Width = w,
                            Depth = d,
                            BaseY = floorY,
                            TopY = bottomY + item.Height,
                            CeilingY = ceilingY,
                            Level = level,
                            OpenDeck = openDeck,
                            Count = 1,
                            YawDegrees = yaw
                        });
                    }
                    slot = new BoatCargoSlot
                    {
                        ItemIndex = item.Index,
                        LocalBottomCenter = new Vector3(cell.X, bottomY, cell.Z),
                        YawDegrees = yaw,
                        Level = level,
                        Stacked = false
                    };
                    return true;
                }
            }
            return false;
        }

        private bool TryFootprintSupport(
            BoatDeckCell origin,
            float width,
            float depth,
            bool strictOnly,
            out float maxFloor,
            out float minCeiling,
            out bool openDeck)
        {
            maxFloor = origin.FloorY;
            minCeiling = origin.CeilingY;
            openDeck = origin.OpenDeck;

            var halfX = Mathf.FloorToInt((width * 0.5f) / cellSize);
            var halfZ = Mathf.FloorToInt((depth * 0.5f) / cellSize);
            for (var dx = -halfX; dx <= halfX; dx++)
            for (var dz = -halfZ; dz <= halfZ; dz++)
            {
                if (!TryFindMatchingCell(origin.Ix + dx, origin.Iz + dz, origin.FloorY, out var match))
                    return false;
                if (strictOnly && !match.StrictInterior)
                    return false;
                if (match.FloorY > maxFloor) maxFloor = match.FloorY;
                if (match.CeilingY < minCeiling) minCeiling = match.CeilingY;
                if (!match.OpenDeck) openDeck = false;
            }
            return true;
        }

        private bool TryFindMatchingCell(int ix, int iz, float referenceY, out BoatDeckCell match)
        {
            match = null;
            if (!grid.TryGetValue(CellKey(ix, iz), out var list)) return false;
            var bestDelta = float.PositiveInfinity;
            foreach (var cell in list)
            {
                var delta = Mathf.Abs(cell.FloorY - referenceY);
                if (delta <= MaxFloorSlopeDelta && delta < bestDelta)
                {
                    bestDelta = delta;
                    match = cell;
                }
            }
            return match != null;
        }

        private static Bounds MakeBounds(float cx, float bottomY, float cz, float width, float height, float depth) =>
            new Bounds(new Vector3(cx, bottomY + height * 0.5f, cz), new Vector3(width, height, depth));

        private static Bounds ExpandHorizontal(Bounds bounds, float margin)
        {
            bounds.Expand(new Vector3(margin * 2f, 0f, margin * 2f));
            return bounds;
        }

        private static bool OverlapsAny(Bounds candidate, List<Bounds> existing)
        {
            for (var i = 0; i < existing.Count; i++)
                if (existing[i].Intersects(candidate)) return true;
            return false;
        }
    }

    // Unity walk-collider scanner and live-embarkation helper shared by port
    // and at-sea starts.
    internal static class BoatCargoPlacement
    {
        private const float CellSize = BoatCargoPlanner.DefaultCellSize;
        private const float MinimumHeadroom = 0.45f;
        private const float DeckBand = 2.0f;
        private const float HorizontalClearanceInset = 0.06f;
        // Lift obstacle checks above the supporting deck so cambered or sloped
        // hull floors never reject their own cargo slots.
        private const float FloorClearanceLift = 0.18f;

        private static readonly MethodInfo EnterBoatMethod =
            AccessTools.Method(typeof(ShipItem), "EnterBoat");
        private static readonly MethodInfo ExitBoatMethod =
            AccessTools.Method(typeof(ShipItem), "ExitBoat");
        private static readonly FieldInfo StayedEmbarkField =
            AccessTools.Field(typeof(ShipItem), "currentlyStayedEmbarkCol");

        internal sealed class BoatSpace
        {
            internal Transform BoatRoot;
            internal Transform WorldBoat;
            internal Transform WalkCollider;
            internal Collider EmbarkCollider;
            internal int? SaveParentIndex;
            internal HashSet<Collider> StructureColliders;
            internal List<BoatDeckCell> Cells;
            internal Vector3 PlayerSpot;
        }

        internal static bool TryScan(ResolvedStart selected, out BoatSpace space)
        {
            space = null;
            if (selected?.Saveable == null) return false;
            Physics.SyncTransforms();
            var embarks = selected.Saveable.GetComponentsInChildren<BoatEmbarkCollider>(true)
                .Where(e => e != null && e.walkCollider != null).ToArray();
            if (embarks.Length == 0) return false;

            // ItemRigidbody.EnterBoat calls embarkCol.transform.parent.parent.GetComponent<BoatMass>().
            // Prefer an EmbarkCol whose grandparent actually owns BoatMass (on the Jong,
            // an extra EmbarkCol sits at a different depth and throws NRE in EnterBoat).
            var itemEmbark = embarks.FirstOrDefault(e =>
            {
                var c = e.GetComponent<Collider>();
                return c != null && c.CompareTag("EmbarkCol") && HasEnterBoatMass(e);
            }) ?? embarks.FirstOrDefault(HasEnterBoatMass) ?? embarks.FirstOrDefault(e =>
            {
                var c = e.GetComponent<Collider>();
                return c != null && c.CompareTag("EmbarkCol");
            }) ?? embarks[0];
            var walk = itemEmbark.walkCollider;
            var worldBoat = itemEmbark.transform.parent ?? selected.Saveable.transform;
            var boatRoot = selected.Saveable.transform;

            var structure = new HashSet<Collider>(
                walk.GetComponentsInChildren<Collider>(true)
                    .Where(c => c != null && c.enabled && !c.isTrigger &&
                                c.GetComponentInParent<ItemRigidbody>() == null &&
                                c.GetComponentInParent<ShipItem>() == null));
            if (structure.Count == 0) return false;

            var bounds = default(Bounds);
            var hasBounds = false;
            foreach (var c in structure)
            {
                if (!hasBounds) { bounds = c.bounds; hasBounds = true; }
                else bounds.Encapsulate(c.bounds);
            }

            var rawColumns = new Dictionary<long, List<Vector3>>();
            var columnsX = Mathf.CeilToInt(bounds.size.x / CellSize);
            var columnsZ = Mathf.CeilToInt(bounds.size.z / CellSize);
            var maxRay = bounds.size.y + 4f;

            for (var ix = 0; ix < columnsX; ix++)
            for (var iz = 0; iz < columnsZ; iz++)
            {
                var origin = new Vector3(
                    bounds.min.x + (ix + 0.5f) * CellSize,
                    bounds.max.y + 2f,
                    bounds.min.z + (iz + 0.5f) * CellSize);
                var floors = new List<Vector3>(3);
                for (var step = 0; step < 10; step++)
                {
                    if (!Physics.Raycast(origin, Vector3.down, out var hit, maxRay, 1 << 8,
                            QueryTriggerInteraction.Ignore))
                        break;
                    if (structure.Contains(hit.collider) && hit.normal.y > 0.8f)
                        floors.Add(hit.point);
                    origin = hit.point + Vector3.down * 0.05f;
                }
                if (floors.Count > 0) rawColumns[BoatCargoPlanner.CellKey(ix, iz)] = floors;
            }
            if (rawColumns.Count == 0) return nullBool(out space);

            // Most common top-surface height is the main deck; exclude cabin
            // roofs and mastheads above the deck band.
            var mainDeckWorldY = rawColumns.Values
                .GroupBy(f => Mathf.Round(f[0].y * 2f) / 2f)
                .OrderByDescending(g => g.Count())
                .First().Key;

            var embarkCol = itemEmbark.GetComponent<Collider>();
            var embarkBounds = default(Bounds);
            var hasEmbarkBounds = false;
            foreach (var embark in embarks)
            {
                var cols = embark.GetComponents<Collider>();
                for (var ci = 0; ci < cols.Length; ci++)
                {
                    var c = cols[ci];
                    if (c == null || !c.enabled || c.bounds.size.sqrMagnitude <= 0.01f) continue;
                    if (!hasEmbarkBounds) { embarkBounds = c.bounds; hasEmbarkBounds = true; }
                    else embarkBounds.Encapsulate(c.bounds);
                }
            }

            var cells = new List<BoatDeckCell>();
            var standing = new List<Vector3>();
            var openDeckAll = new List<Vector3>();
            var holdCount = 0;
            var deckCount = 0;

            foreach (var pair in rawColumns)
            {
                int ix = (int)(pair.Key >> 32);
                int iz = (int)(pair.Key & 0xffffffff);
                var floors = pair.Value;
                for (var i = 0; i < floors.Count; i++)
                {
                    var floorWorld = floors[i];
                    if (floorWorld.y > mainDeckWorldY + DeckBand) continue;

                    // Probe upward to find the real underside of any deck/beam above.
                    var ceilingWorldY = float.PositiveInfinity;
                    var probeStart = floorWorld + Vector3.up * 0.06f;
                    var maxUp = i == 0 ? 4.0f : Mathf.Max(0.2f, floors[i - 1].y - floorWorld.y + 0.2f);
                    if (Physics.Raycast(probeStart, Vector3.up, out var upHit, maxUp, 1 << 8,
                            QueryTriggerInteraction.Ignore) && structure.Contains(upHit.collider))
                    {
                        ceilingWorldY = upHit.point.y;
                    }
                    else if (i > 0)
                    {
                        ceilingWorldY = floors[i - 1].y - 0.12f;
                    }

                    var headroom = ceilingWorldY - floorWorld.y;
                    var boatLocal = WalkWorldToBoatLocal(boatRoot, worldBoat, walk, floorWorld);

                    // Reject surfaces outside the boat's own embark trigger volume
                    // so items stay embarked and never land on underwater hull faces.
                    if (hasEmbarkBounds)
                    {
                        var worldPos = boatRoot.TransformPoint(boatLocal);
                        if (worldPos.y < embarkBounds.min.y - 0.15f ||
                            worldPos.y > embarkBounds.max.y + 0.50f ||
                            worldPos.x < embarkBounds.min.x - 0.15f ||
                            worldPos.x > embarkBounds.max.x + 0.15f ||
                            worldPos.z < embarkBounds.min.z - 0.15f ||
                            worldPos.z > embarkBounds.max.z + 0.15f)
                            continue;
                    }

                    var openDeck = float.IsPositiveInfinity(ceilingWorldY);
                    var isMainDeck = i == 0 && openDeck && Mathf.Abs(floorWorld.y - mainDeckWorldY) < 0.75f;
                    if (i == 0 && openDeck) openDeckAll.Add(boatLocal);

                    var neighbors = CountNeighbors(rawColumns, ix, iz, floorWorld.y);
                    if (neighbors < 2) continue; // Skip isolated rail / gunwale edge cells.
                    var strictInterior = neighbors >= 3;
                    if (isMainDeck && neighbors == 4) standing.Add(boatLocal);
                    if (headroom < MinimumHeadroom) continue;

                    var localCeilingY = openDeck ? float.PositiveInfinity : boatLocal.y + headroom;
                    if (openDeck) deckCount++; else holdCount++;
                    cells.Add(new BoatDeckCell
                    {
                        Ix = ix,
                        Iz = iz,
                        X = boatLocal.x,
                        Z = boatLocal.z,
                        FloorY = boatLocal.y,
                        CeilingY = localCeilingY,
                        Level = Mathf.RoundToInt(boatLocal.y / 0.5f),
                        OpenDeck = openDeck,
                        StrictInterior = strictInterior
                    });
                }
            }

            var rawCellCount = cells.Count;
            cells = BoatCargoPlanner.FilterReachableCells(cells, (from, to, probeY) =>
                IsStructureWallBetween(boatRoot, worldBoat, walk, structure, from, to, probeY));
            var filteredOut = rawCellCount - cells.Count;
            holdCount = cells.Count(c => !c.OpenDeck);
            deckCount = cells.Count(c => c.OpenDeck);

            if (standing.Count == 0 && openDeckAll.Count > 0)
            {
                var aboveWater = openDeckAll.Where(p => p.y > 0f).ToList();
                var pool = aboveWater.Count > 0 ? aboveWater : openDeckAll;
                var topY = pool.Max(p => p.y);
                standing.AddRange(pool.Where(p => p.y >= topY - 1.0f));
            }
            if (standing.Count == 0 && cells.Count > 0)
            {
                var aboveWater = cells.Where(c => c.FloorY > 0f).ToList();
                var pool = aboveWater.Count > 0 ? aboveWater : cells;
                var topY = pool.Max(c => c.FloorY);
                standing.AddRange(pool.Where(c => c.FloorY >= topY - 1.0f)
                    .Select(c => new Vector3(c.X, c.FloorY, c.Z)));
            }
            if (standing.Count == 0) return nullBool(out space);

            var aboveStanding = standing.Where(p => p.y > 0f).ToList();
            if (aboveStanding.Count > 0) standing = aboveStanding;

            var avg = new Vector3(standing.Average(p => p.x), 0f, standing.Average(p => p.z));
            var playerSpot = standing.OrderBy(p => FlatSqr(p - avg)).First();

            Plugin.Instance?.DebugLog(
                $"Boat cargo scan on {boatRoot.name}: {cells.Count} cells ({holdCount} hold, {deckCount} deck, {filteredOut} unreachable filtered), " +
                $"playerSpot={playerSpot}, embark={(embarkCol != null ? embarkCol.name + " [" + embarkCol.tag + "]" : "<none>")}, structure={structure.Count}.");

            // A deck can be surveyed without the owners required by native
            // EnterBoat and ExitBoat. Only use such a survey for non-cargo work.
            var saveParent = HasEnterBoatMass(itemEmbark)
                ? worldBoat.parent.GetComponent<SaveableObject>() : null;
            space = new BoatSpace
            {
                BoatRoot = boatRoot,
                WorldBoat = worldBoat,
                WalkCollider = walk,
                EmbarkCollider = embarkCol,
                SaveParentIndex = saveParent != null ? (int?)saveParent.sceneIndex : null,
                StructureColliders = structure,
                Cells = cells,
                PlayerSpot = playerSpot
            };
            return true;
        }

        internal static bool IsStructureClear(BoatSpace space, Bounds boatLocalBounds)
        {
            if (space == null || space.WalkCollider == null) return false;
            var floorLift = Mathf.Min(FloorClearanceLift, boatLocalBounds.size.y * 0.4f);
            var minY = boatLocalBounds.min.y + floorLift;
            var maxY = boatLocalBounds.max.y - 0.03f;
            var height = maxY - minY;
            if (height <= 0.02f) return true;
            var half = new Vector3(
                boatLocalBounds.extents.x - HorizontalClearanceInset,
                height * 0.5f,
                boatLocalBounds.extents.z - HorizontalClearanceInset);
            if (half.x <= 0.01f || half.z <= 0.01f) return true;
            var center = new Vector3(boatLocalBounds.center.x, minY + height * 0.5f, boatLocalBounds.center.z);
            var walkCenter = BoatLocalToWalkWorld(space, center);
            var walkRot = BoatLocalToWalkRotation(space, Quaternion.identity);
            var hits = Physics.OverlapBox(walkCenter, half, walkRot, 1 << 8, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < hits.Length; i++)
                if (space.StructureColliders.Contains(hits[i])) return false;
            return true;
        }

        internal static bool TryEmbarkAndPosition(
            BoatSpace space,
            ShipItem item,
            ItemRigidbody body,
            Vector3 boatLocalPosition,
            Quaternion boatLocalRotation)
        {
            if (space == null || !space.SaveParentIndex.HasValue || space.EmbarkCollider == null || EnterBoatMethod == null ||
                ExitBoatMethod == null || StayedEmbarkField == null ||
                item == null || body == null)
                return false;

            var worldPos = space.BoatRoot.TransformPoint(boatLocalPosition);
            var worldRot = space.BoatRoot.rotation * boatLocalRotation;

            if (item.currentActualBoat != null)
                ExitBoatMethod.Invoke(item, null);

            // Place the item at its world-boat pose before invoking EnterBoat
            // so native embark computes the matching boat-local offset.
            body.attached = false;
            var rb = body.GetBody();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            item.transform.SetPositionAndRotation(worldPos, worldRot);

            EnterBoatMethod.Invoke(item, new object[] { space.EmbarkCollider });
            if (item.currentActualBoat != space.WorldBoat || item.currentWalkCol != space.WalkCollider ||
                item.transform.parent != space.WorldBoat || body.transform.parent != space.WalkCollider ||
                item.GetComponent<SaveablePrefab>().GetParentObject() != space.SaveParentIndex.Value)
                return false;

            // The model and body live in different world spaces. Match their
            // local poses before releasing the item to native physics.
            item.transform.SetPositionAndRotation(worldPos, worldRot);
            body.ForceRigidbodyToWalkCol();
            const float positionTolerance = 0.01f;
            var offset = item.transform.localPosition - body.transform.localPosition;
            var aligned = offset.sqrMagnitude <= positionTolerance * positionTolerance &&
                item.transform.localRotation == body.transform.localRotation;
            if (!aligned)
                return false;

            // Prevent native FixedUpdate from exiting before OnTriggerStay runs.
            StayedEmbarkField.SetValue(item, space.EmbarkCollider);
            item.frameCounter = 0;
            return true;
        }

        internal static Vector3 WalkWorldToBoatLocal(Transform boatRoot, Transform worldBoat, Transform walk, Vector3 walkWorld) =>
            boatRoot.InverseTransformPoint(worldBoat.TransformPoint(walk.InverseTransformPoint(walkWorld)));

        internal static Vector3 BoatLocalToWalkWorld(BoatSpace space, Vector3 boatLocal) =>
            space.WalkCollider.TransformPoint(
                space.WorldBoat.InverseTransformPoint(
                    space.BoatRoot.TransformPoint(boatLocal)));

        internal static Quaternion BoatLocalToWalkRotation(BoatSpace space, Quaternion boatLocalRot) =>
            space.WalkCollider.rotation *
            (Quaternion.Inverse(space.WorldBoat.rotation) * (space.BoatRoot.rotation * boatLocalRot));

        private static bool IsStructureWallBetween(
            Transform boatRoot,
            Transform worldBoat,
            Transform walk,
            HashSet<Collider> structure,
            BoatDeckCell from,
            BoatDeckCell to,
            float probeLocalY)
        {
            var a = walk.TransformPoint(worldBoat.InverseTransformPoint(boatRoot.TransformPoint(
                new Vector3(from.X, probeLocalY, from.Z))));
            var b = walk.TransformPoint(worldBoat.InverseTransformPoint(boatRoot.TransformPoint(
                new Vector3(to.X, probeLocalY, to.Z))));
            if (Physics.Linecast(a, b, out var hitForward, 1 << 8, QueryTriggerInteraction.Ignore) &&
                structure.Contains(hitForward.collider))
                return true;
            if (Physics.Linecast(b, a, out var hitBack, 1 << 8, QueryTriggerInteraction.Ignore) &&
                structure.Contains(hitBack.collider))
                return true;
            return false;
        }

        private static int CountNeighbors(Dictionary<long, List<Vector3>> columns, int ix, int iz, float y)
        {
            var count = 0;
            if (HasNeighbor(columns, ix - 1, iz, y)) count++;
            if (HasNeighbor(columns, ix + 1, iz, y)) count++;
            if (HasNeighbor(columns, ix, iz - 1, y)) count++;
            if (HasNeighbor(columns, ix, iz + 1, y)) count++;
            return count;
        }

        private static bool HasNeighbor(Dictionary<long, List<Vector3>> columns, int ix, int iz, float y) =>
            columns.TryGetValue(BoatCargoPlanner.CellKey(ix, iz), out var list) &&
            list.Any(p => Mathf.Abs(p.y - y) < 0.45f);

        private static bool HasEnterBoatMass(BoatEmbarkCollider embark) =>
            embark != null && embark.transform.parent != null &&
            embark.transform.parent.parent != null &&
            embark.transform.parent.parent.GetComponent<BoatMass>() != null;

        private static float FlatSqr(Vector3 v) => v.x * v.x + v.z * v.z;
        private static bool nullBool(out BoatSpace space) { space = null; return false; }
    }
}
