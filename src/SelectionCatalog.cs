using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    internal enum BoatSize { Small = 1, Medium = 2, Large = 3 }
    internal enum PortPool { AlAnkh, Emerald, Aestrin, FireFishLagoon, SmallIslands }

    internal sealed class PortChoice
    {
        internal Port Port;
        internal RecoveryPort Recovery;
        internal PortPool? Pool; // null means manual selection only unless this is an enabled mod site.
        internal string DisplayName;
        internal string Key;
        internal string SiteIdentity;
        internal string LegacySiteKey;
        internal IslandHorizon Island;
        internal Transform DockRoot, Marker, ShoreMarker, SceneryRoot;
        internal GPButtonDockMooring PreferredFront, PreferredBack;
        internal Shipyard Yard;
        internal int Region;
        internal bool IsModded, HasShipyard, HasAuthoredBerth, HasAuthoredYardScope;
        internal HiddenSite Hidden;
        // True when the location has no ordinary native recovery berth, so the planner surveys one.
        internal bool NeedsPlannedBerth => Recovery == null || SiteIdentity != null || HasAuthoredBerth || KnownSites.IsSirenSong(this);
        internal int Index => Port != null ? Port.portIndex : -1;
        internal string IdentityName => SiteIdentity ?? (Port != null ? Port.gameObject.name : Key);
        internal bool MatchesKey(string saved) => !string.IsNullOrEmpty(saved) &&
            (string.Equals(Key, saved, StringComparison.Ordinal) ||
             string.Equals(LegacySiteKey, saved, StringComparison.Ordinal));
        internal bool MatchesIdentity(string saved) => !string.IsNullOrEmpty(saved) &&
            (string.Equals(IdentityName, saved, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(LegacySiteKey, saved, StringComparison.OrdinalIgnoreCase));
    }

    internal sealed class BoatChoice
    {
        internal PurchasableBoat Boat;
        internal SaveableObject Saveable;
        internal BoatSize? Size; // An unknown boat remains available for explicit selection.
        internal string DisplayName;
        internal string OriginGroup;
        internal int Index => Saveable.sceneIndex;
        internal string IdentityName => Boat.gameObject.name;
    }

    internal sealed class StartPair
    {
        internal PortChoice Port;
        internal BoatChoice Boat;
        internal bool UseShipyardBerth;
        internal bool StartingShipyard;
        internal bool ItemsOnBoat = true;
    }

    internal sealed class SelectionCatalog
    {
        internal readonly List<PortChoice> Ports = new List<PortChoice>();
        internal readonly List<BoatChoice> Boats = new List<BoatChoice>();
        internal readonly List<string> Rejections = new List<string>();

        private static readonly FieldInfo RecoveryPortsField = AccessTools.Field(typeof(Recovery), "ports");
        private static readonly FieldInfo SaveableField = AccessTools.Field(typeof(PurchasableBoat), "saveable");
        private static readonly FieldInfo PurchaseUiField = AccessTools.Field(typeof(PurchasableBoat), "purchaseUI");
        private static readonly HashSet<string> LoggedBoatInspectionFailures = new HashSet<string>();
        private static readonly HashSet<string> LoggedHullSizes = new HashSet<string>();

        // PurchasableBoat also backs beta houses. Identify a hull by its native
        // boat components instead of a version-specific house flag. One component
        // is enough here so a damaged or incomplete boat still reserves its save
        // index before the full placement checks below.
        internal static bool IsBoatLike(SaveableObject saveable) =>
            saveable != null && (saveable.GetComponent<Rigidbody>() != null ||
                saveable.GetComponent<BoatDamage>() != null ||
                saveable.GetComponent("BoatProbes") != null ||
                saveable.GetComponent<BoatMooringRopes>() != null);

        // These names and indexes came from the installed level24. A name check protects
        // geography and sizing if another mod reuses an index for a different object.
        // Unknown ports remain manual-only until a user classifies their geography.
        private static readonly Dictionary<int, Tuple<string, BoatSize>> OfficialSizes =
            new Dictionary<int, Tuple<string, BoatSize>>
            {
                { 10, Tuple.Create("BOAT dhow small (10)", BoatSize.Small) },
                { 20, Tuple.Create("BOAT dhow medium (20)", BoatSize.Medium) },
                { 30, Tuple.Create("BOAT dhow large (30)", BoatSize.Large) },
                { 40, Tuple.Create("BOAT medi small (40)", BoatSize.Small) },
                { 50, Tuple.Create("BOAT medi medium (50)", BoatSize.Medium) },
                { 70, Tuple.Create("BOAT junk large (70)", BoatSize.Large) },
                { 80, Tuple.Create("BOAT junk medium (80)", BoatSize.Medium) },
                { 90, Tuple.Create("BOAT junk small singleroof(90)", BoatSize.Small) }
            };

        private static readonly Dictionary<int, string> OfficialBoatNames =
            new Dictionary<int, string>
            {
                { 10, "Dhow" }, { 20, "Sanbuq" }, { 30, "Baghlah (Bigbuq)" },
                { 40, "Cog" }, { 50, "Brig" }, { 70, "Jong" },
                { 80, "Junk" }, { 90, "Kakam" }
            };

        // Match mod boats by both scene index and complete runtime object name.
        // The Shattered Seas prefabs declare Clipper as Shroud Large (153) and
        // Sh'ba as Shroud Small (160); Sh'ba's cloned name is also live-logged.
        // Old Chronian identities come from its distributed prefabs and loader;
        // Santa Maria's and Asturias's cloned names and San Juan's name are live-logged;
        // Cagafuego's follows Age of Exploration's prefab name and clone pattern. A null
        // size keeps the hull measurement. Other detected boats are sized from their
        // hull. Leopard's separate cutter remains manual-only.
        private const string UnknownBoatOrigin = "Other / unclassified";
        private static readonly Dictionary<int, Tuple<string, BoatSize?, string, string>> ModBoats =
            new Dictionary<int, Tuple<string, BoatSize?, string, string>>
            {
                { 144, Tuple.Create<string, BoatSize?, string, string>("BOAT happybayboat (144)(Clone)", BoatSize.Medium, "Happy Bay Boat", "Happy Bay Boat") },
                { 153, Tuple.Create<string, BoatSize?, string, string>("BOAT Shroud Large(Clone)", BoatSize.Large, "Clipper", "Shattered Seas") },
                { 160, Tuple.Create<string, BoatSize?, string, string>("BOAT Shroud Small (160)(Clone)", BoatSize.Medium, "Sh'ba", "Shattered Seas") },
                { 182, Tuple.Create<string, BoatSize?, string, string>("BOAT GLORIANA (182)(Clone)", BoatSize.Large, "Gloriana", "Old Chronian") },
                { 187, Tuple.Create<string, BoatSize?, string, string>("BOAT CHRONIAN (187)(Clone)", BoatSize.Large, "Aelasyl", "Old Chronian") },
                { 192, Tuple.Create<string, BoatSize?, string, string>("BOAT CAELANOR (192)(Clone)", BoatSize.Medium, "Caelanor", "Old Chronian") },
                { 197, Tuple.Create<string, BoatSize?, string, string>("BOAT GALLUS (197)(Clone)", BoatSize.Small, "Gallus", "Old Chronian") },
                { KnownSites.LeopardIndex, Tuple.Create<string, BoatSize?, string, string>(KnownSites.LeopardName, BoatSize.Large, "HMS Leopard", "HMS Leopard") },
                { 222, Tuple.Create<string, BoatSize?, string, string>("BOAT SANTA MARIA (222)(Clone)", BoatSize.Medium, "Santa Maria", "Age of Exploration") },
                { 227, Tuple.Create<string, BoatSize?, string, string>("BOAT ASTURIAS (227)(Clone)", BoatSize.Large, "Asturias", "Age of Exploration") },
                { 232, Tuple.Create<string, BoatSize?, string, string>("BOAT CAGAFUEGO (232)(Clone)", null, "Cagafuego", "Age of Exploration") },
                { 242, Tuple.Create<string, BoatSize?, string, string>("BOAT swan_class (242)", BoatSize.Large, "Swan", "Swan") },
                { 260, Tuple.Create<string, BoatSize?, string, string>("BOAT SAN JUAN (260)", BoatSize.Large, "San Juan", "San Juan") },
                { 275, Tuple.Create<string, BoatSize?, string, string>("FFL Paraw", BoatSize.Small, "Paraw", "Paraw") },
                { 1309, Tuple.Create<string, BoatSize?, string, string>("BOAT The Starling (1309)", null, "The Starling", "The Starling") }
            };

        // The three stock boat families are sold in these home archipelagos.
        // Match the exact scene object before applying this ordering to avoid
        // assigning a mod boat with a reused scene index to the wrong group.
        private static readonly Dictionary<int, PortPool> OfficialBoatHomes =
            new Dictionary<int, PortPool>
            {
                { 10, PortPool.AlAnkh }, { 20, PortPool.AlAnkh },
                { 30, PortPool.AlAnkh }, { 90, PortPool.Emerald },
                { 80, PortPool.Emerald }, { 70, PortPool.Emerald },
                { 40, PortPool.Aestrin }, { 50, PortPool.Aestrin }
            };

        private static readonly Dictionary<int, Tuple<string, PortPool?>> KnownPorts =
            new Dictionary<int, Tuple<string, PortPool?>>
            {
                { 0, Tuple.Create<string, PortPool?>("port A0 (Gold Rock)", PortPool.AlAnkh) },
                { 1, Tuple.Create<string, PortPool?>("port A1 (Alnilem)", PortPool.AlAnkh) },
                { 2, Tuple.Create<string, PortPool?>("port A2 (Neverdin)", PortPool.AlAnkh) },
                { 3, Tuple.Create<string, PortPool?>("port A3 (Fish Island)", PortPool.AlAnkh) },
                { 4, Tuple.Create<string, PortPool?>("port A4 (alchemist)", PortPool.AlAnkh) },
                { 5, Tuple.Create<string, PortPool?>("port A5 (Academy)", PortPool.AlAnkh) },
                { 6, Tuple.Create<string, PortPool?>("port A/M 6 (Oasis)", PortPool.SmallIslands) },
                { 9, Tuple.Create<string, PortPool?>("port E 9 (Dragon cliffs)", PortPool.Emerald) },
                { 10, Tuple.Create<string, PortPool?>("port E 10 sanctuary", PortPool.Emerald) },
                { 11, Tuple.Create<string, PortPool?>("port E 11 crab beach", PortPool.Emerald) },
                { 12, Tuple.Create<string, PortPool?>("port E 12 New Port", PortPool.Emerald) },
                { 13, Tuple.Create<string, PortPool?>("port E 13 Sage Hills", PortPool.Emerald) },
                { 14, Tuple.Create<string, PortPool?>("port E 14 Serpent Isle", PortPool.Emerald) },
                { 15, Tuple.Create<string, PortPool?>("port M 15 Fort", PortPool.Aestrin) },
                { 16, Tuple.Create<string, PortPool?>("port M 16 Sunspire", PortPool.Aestrin) },
                { 17, Tuple.Create<string, PortPool?>("port M 17 Mount Malefic", PortPool.Aestrin) },
                { 18, Tuple.Create<string, PortPool?>("port M 18 Siren Song", PortPool.Aestrin) },
                { 19, Tuple.Create<string, PortPool?>("port M 19 (Eastwind)", PortPool.Aestrin) },
                { 20, Tuple.Create<string, PortPool?>("port M/E 20 Happy Bay", PortPool.SmallIslands) },
                { 21, Tuple.Create<string, PortPool?>("port 21 M chronos", PortPool.SmallIslands) },
                { 22, Tuple.Create<string, PortPool?>("port L 22 Lagoon Bay", PortPool.FireFishLagoon) },
                { 23, Tuple.Create<string, PortPool?>("port L 23 Lagoon Fire Fish Town", PortPool.FireFishLagoon) },
                { 24, Tuple.Create<string, PortPool?>("port L 24 Lagoon Onna", PortPool.FireFishLagoon) },
                { 25, Tuple.Create<string, PortPool?>("port L 25 Lagoon Senna", PortPool.FireFishLagoon) },
                { 26, Tuple.Create<string, PortPool?>("port M 26 (Monastery)", PortPool.Aestrin) },
                { 27, Tuple.Create<string, PortPool?>("port M 27 (Valley)", PortPool.Aestrin) },
                { 28, Tuple.Create<string, PortPool?>("port M 28 (Cave)", PortPool.Aestrin) },
                { 29, Tuple.Create<string, PortPool?>("port E 29 (jungle)", PortPool.Emerald) },
                { 30, Tuple.Create<string, PortPool?>("port E 30 (swamp)", PortPool.Emerald) },
                { 31, Tuple.Create<string, PortPool?>("port A 31 (coffee)", PortPool.AlAnkh) },
                { 32, Tuple.Create<string, PortPool?>("port A 32 (mirage mountain)", PortPool.SmallIslands) },
                { 33, Tuple.Create<string, PortPool?>("port A 33 (flower)", PortPool.SmallIslands) }
            };

        internal static SelectionCatalog Discover(SelectionOverrides overrides)
        {
            var result = new SelectionCatalog();
            if (RecoveryPortsField == null || SaveableField == null || PurchaseUiField == null)
            {
                result.Rejections.Add("Sailwind ownership or recovery fields were not found in this game build.");
                return result;
            }

            var registered = RecoveryPortsField.GetValue(null) as List<RecoveryPort>;
            var seenPortIndexes = new HashSet<int>();
            var scenePorts = Resources.FindObjectsOfTypeAll<Port>();
            if (Port.ports == null)
                result.Rejections.Add("Ports have not registered yet.");
            else
            {
                foreach (var port in Port.ports.Where(item => item != null))
                {
                    var index = port.portIndex;
                    if (KnownSites.IsTestPort(port))
                    {
                        result.Rejections.Add("Port 7 is a scene test port, not a playable destination.");
                        continue;
                    }
                    if (!seenPortIndexes.Add(index))
                    {
                        result.Rejections.Add($"Port index {index} is registered more than once.");
                        continue;
                    }
                    // Island performance switching can deactivate a distant port after
                    // Port.Start registered it. Registration and a loaded scene are the
                    // stable identity checks; activeInHierarchy is camera-dependent.
                    if (!port.gameObject.scene.IsValid() ||
                        !port.gameObject.scene.isLoaded || !port.enabled)
                    {
                        result.Rejections.Add($"Port {index} is disabled or outside the loaded scene.");
                        continue;
                    }
                    if (index < 0 || index >= Port.ports.Length || !ReferenceEquals(Port.ports[index], port))
                    {
                        result.Rejections.Add($"Port {index} does not match Port.ports registration.");
                        continue;
                    }
                    if (!StartDestinations.ValidPort(port, scenePorts))
                    {
                        result.Rejections.Add($"Port {index} has an unsupported starter region.");
                        continue;
                    }
                    var berths = (registered ?? new List<RecoveryPort>()).Where(item => item != null && item.parentPort == port &&
                        item.gameObject.scene.IsValid() && item.gameObject.scene.isLoaded && item.enabled &&
                        item.boatPos != null && item.mooringFront != null && item.mooringBack != null).ToArray();
                    if (berths.Length > 1)
                    {
                        result.Rejections.Add($"Port {index} has {berths.Length} complete direct recovery berths; expected one.");
                        continue;
                    }
                    var name = port.GetPortName();
                    result.Ports.Add(new PortChoice
                    {
                        Port = port,
                        Recovery = berths.FirstOrDefault(),
                        Pool = FindPool(port, overrides),
                        DisplayName = string.IsNullOrEmpty(name) ? port.gameObject.name : name
                    });
                }
            }

            StartDestinations.Complete(result);
            var seenBoatIndexes = new HashSet<int>();
            foreach (var boat in Resources.FindObjectsOfTypeAll<PurchasableBoat>())
            {
                try
                {
                    if (boat == null || !boat.gameObject.scene.IsValid() ||
                        !boat.gameObject.scene.isLoaded || !boat.gameObject.activeInHierarchy || !boat.enabled)
                        continue;
                    var saveable = SaveableField.GetValue(boat) as SaveableObject;
                    if (!IsBoatLike(saveable)) continue;
                    var index = saveable.sceneIndex;
                    // Reserve every active boat identity before component validation. A second
                    // object with the same index makes native save ownership ambiguous even if
                    // only one of the two would otherwise pass this catalog's checks.
                    if (index >= 0 && !seenBoatIndexes.Add(index))
                    {
                        result.Rejections.Add($"Boat scene index {index} is ambiguous.");
                        result.Boats.RemoveAll(item => item.Index == index);
                        continue;
                    }
                    if (index < 0 || saveable.gameObject != boat.gameObject ||
                        PurchaseUiField.GetValue(boat) as GameObject == null || boat.isPurchased())
                    {
                        result.Rejections.Add($"Boat {boat.gameObject.name} ({index}) lacks normal unowned purchase state.");
                        continue;
                    }
                    var body = saveable.GetComponent<Rigidbody>();
                    var ropes = saveable.GetComponent<BoatMooringRopes>();
                    if (body == null ||
                        saveable.GetComponent<BoatDamage>() == null ||
                        saveable.GetComponent<BoatLocalItems>() == null ||
                        ropes == null || ropes.ropes == null || ropes.ropes.Length == 0 ||
                        ropes.ropes.Any(item => item == null) || ropes.GetAnchorController() == null)
                    {
                        result.Rejections.Add($"Boat {boat.gameObject.name} ({index}) lacks placement, mooring, or save components.");
                        continue;
                    }
                    var name = boat.gameObject.name;
                    var metadata = ResolveBoatMetadata(index, name, overrides,
                        () => MeasureHullSize(body, index, name));
                    result.Boats.Add(new BoatChoice
                    {
                        Boat = boat, Saveable = saveable, Size = metadata.Size,
                        DisplayName = BoatNames.DisplayName(boat, metadata.DisplayName),
                        OriginGroup = metadata.OriginGroup
                    });
                }
                catch (Exception exception)
                {
                    // A broken optional candidate must not hide other playable boats.
                    // A boat-like candidate already reserved its index above.
                    var failure = exception.GetType().Name + ": " + exception.Message;
                    result.Rejections.Add("A purchasable boat candidate could not be inspected: " + failure);
                    if (LoggedBoatInspectionFailures.Add(failure))
                        Plugin.Instance?.Warn("A purchasable boat candidate was skipped: " + failure);
                }
            }
            // Show native ports first, then mod locations. Keep geographic and
            // name ordering within each group, with unclassified ports last.
            result.Ports.Sort((left, right) =>
            {
                var byMod = left.IsModded.CompareTo(right.IsModded);
                if (byMod != 0) return byMod;
                var byPool = PoolSortKey(left.Pool).CompareTo(PoolSortKey(right.Pool));
                return byPool != 0 ? byPool : string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            result.Boats.Sort(CompareBoats);
            return result;
        }

        // Measure an unlisted boat as Ship Shuffle does: its single root hull
        // capsule along Z, including authored geometry that distance hiding has
        // disabled. Any failure leaves the boat manual-only, never rejected.
        private static BoatSize? MeasureHullSize(Rigidbody body, int index, string name)
        {
            BoatSize? size = null;
            string outcome;
            try
            {
                var hulls = BerthClearance.RootHulls(body, true);
                var scale = body.transform.lossyScale;
                if (hulls.Length != 1 || hulls[0].direction != 2)
                    outcome = $"it has {hulls.Length} root hull capsules; exactly one along Z is required";
                else if (!(hulls[0].radius > 0f) || !(hulls[0].height > 0f) ||
                    scale.x == 0f || scale.y == 0f || scale.z == 0f)
                    outcome = "its root hull capsule has invalid geometry";
                else
                {
                    var hull = BerthClearance.Measure(hulls[0], scale);
                    size = BoatSizing.FromHull(hull.Length, hull.Radius);
                    outcome = size.HasValue
                        ? $"as {size.Value} from its hull ({hull.Length:0.0} m x {2f * hull.Radius:0.0} m)"
                        : "its root hull capsule has invalid geometry";
                }
            }
            catch (Exception exception)
            {
                outcome = "its hull could not be read: " + exception.GetType().Name + ": " + exception.Message;
            }
            // Catalog refreshes repeat this check; report each identity once.
            if (LoggedHullSizes.Add(index + "|" + name))
                Plugin.Instance?.DebugLog(size.HasValue
                    ? $"Sized detected boat {name} ({index}) {outcome}."
                    : $"Detected boat {name} ({index}) stays manual-only because {outcome}.");
            return size;
        }

        private static int CompareBoats(BoatChoice left, BoatChoice right) =>
            CompareBoatOrder(left.Index, left.IdentityName, left.Size, left.OriginGroup,
                right.Index, right.IdentityName, right.Size, right.OriginGroup);

        private static int CompareBoatOrder(int leftIndex, string leftName, BoatSize? leftSize,
            string leftOrigin, int rightIndex, string rightName, BoatSize? rightSize, string rightOrigin)
        {
            var leftHome = OfficialBoatHome(leftIndex, leftName);
            var rightHome = OfficialBoatHome(rightIndex, rightName);
            var byHome = PoolSortKey(leftHome).CompareTo(PoolSortKey(rightHome));
            if (byHome != 0) return byHome;
            if (!leftHome.HasValue)
            {
                // Exact known origins are grouped after vanilla. A reused index
                // or unrecognized prefab stays in an explicit final group.
                var leftGroup = leftOrigin ?? UnknownBoatOrigin;
                var rightGroup = rightOrigin ?? UnknownBoatOrigin;
                var byKnownOrigin = (leftGroup == UnknownBoatOrigin ? 1 : 0).CompareTo(
                    rightGroup == UnknownBoatOrigin ? 1 : 0);
                if (byKnownOrigin != 0) return byKnownOrigin;
                var byOrigin = StringComparer.OrdinalIgnoreCase.Compare(leftGroup, rightGroup);
                if (byOrigin != 0) return byOrigin;
            }
            var bySize = (leftSize.HasValue ? (int)leftSize.Value : int.MaxValue).CompareTo(
                rightSize.HasValue ? (int)rightSize.Value : int.MaxValue);
            return bySize != 0 ? bySize : leftIndex.CompareTo(rightIndex);
        }

        private static PortPool? OfficialBoatHome(int index, string name)
        {
            if (OfficialSizes.TryGetValue(index, out var official) &&
                string.Equals(name, official.Item1, StringComparison.OrdinalIgnoreCase) &&
                OfficialBoatHomes.TryGetValue(index, out var home))
                return home;
            return null;
        }

        private static int PoolSortKey(PortPool? pool)
        {
            switch (pool)
            {
                case PortPool.AlAnkh: return 0;
                case PortPool.Emerald: return 1;
                case PortPool.Aestrin: return 2;
                case PortPool.FireFishLagoon: return 3;
                case PortPool.SmallIslands: return 4;
                default: return 5;
            }
        }

        private static PortPool? FindPool(Port port, SelectionOverrides overrides)
        {
            if (overrides != null && overrides.TryPortPool(port.portIndex, port.gameObject.name, out var pool))
                return pool;
            if (KnownPorts.TryGetValue(port.portIndex, out var known) &&
                string.Equals(port.gameObject.name, known.Item1, StringComparison.OrdinalIgnoreCase))
                return known.Item2;
            return null;
        }

        private struct BoatMetadata
        {
            internal BoatSize? Size;
            internal string DisplayName;
            internal string OriginGroup;
        }

        private static BoatMetadata ResolveBoatMetadata(int index, string name,
            SelectionOverrides overrides, Func<BoatSize?> measureHull = null)
        {
            var metadata = new BoatMetadata { DisplayName = name, OriginGroup = UnknownBoatOrigin };
            var recognized = true;
            if (OfficialSizes.TryGetValue(index, out var official) &&
                string.Equals(name, official.Item1, StringComparison.OrdinalIgnoreCase))
            {
                metadata.Size = official.Item2;
                metadata.DisplayName = OfficialBoatNames[index];
                metadata.OriginGroup = "Sailwind";
            }
            else if (ModBoats.TryGetValue(index, out var modBoat) &&
                string.Equals(name, modBoat.Item1, StringComparison.OrdinalIgnoreCase))
            {
                metadata.Size = modBoat.Item2;
                metadata.DisplayName = modBoat.Item3;
                metadata.OriginGroup = modBoat.Item4;
                recognized = modBoat.Item2.HasValue;
            }
            // Leopard's loader also instantiates its separate onboard cutter.
            // Group its exact identity without adding a random size class.
            else if (index == 212 && string.Equals(name, "BOAT CUTTER (212)(Clone)",
                StringComparison.OrdinalIgnoreCase))
                metadata.OriginGroup = "HMS Leopard";
            else if (IsDinghy(index, name))
            {
                metadata.Size = BoatSize.Small;
                metadata.DisplayName = "Cutter";
                metadata.OriginGroup = "Dinghies";
            }
            else recognized = false;
            // A user override wins without measuring. Only an unrecognized boat
            // is measured; a failed measurement keeps it manual-only.
            if (overrides != null && overrides.TryBoatSize(index, name, out var overrideSize))
                metadata.Size = overrideSize;
            else if (!recognized && measureHull != null)
                metadata.Size = measureHull();
            return metadata;
        }

        private static bool IsDinghy(int index, string name)
        {
            // Dinghies 1.0.11 replaces the prefab's serialized index 130 with the
            // first free save index before cloning it. Match the complete cloned
            // name and the loader's own assignment, not a fixed index observed in
            // one save. If its internals change, the boat is sized by its hull.
            if (index <= 0 || !string.Equals(name, "DNG Cutter(Clone)",
                StringComparison.OrdinalIgnoreCase)) return false;
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(item =>
                string.Equals(item.GetName().Name, "Dinghies", StringComparison.Ordinal));
            var type = assembly?.GetType("Dinghies.IndexManager", false);
            var field = type?.GetField("indexMap", BindingFlags.Public | BindingFlags.Static);
            var assigned = field?.GetValue(null) as Dictionary<string, int>;
            return assigned != null && assigned.TryGetValue("DNG Cutter", out var dinghyIndex) &&
                dinghyIndex == index;
        }

        internal static bool IsKnownPort(Port port) => port != null &&
            KnownPorts.TryGetValue(port.portIndex, out var known) &&
            string.Equals(port.name, known.Item1, StringComparison.OrdinalIgnoreCase);

        private static bool IsShipyardPort(PortChoice port) => port.HasShipyard;

        private static bool InRandomPool(PortChoice port, SelectionSettings settings) =>
            port.IsModded ? settings.IncludeModPorts :
                port.Pool.HasValue && settings.IsPoolEnabled(port.Pool.Value);

        internal IEnumerable<PortChoice> VisiblePorts(SelectionSettings settings) => Ports.Where(item =>
            item.Hidden != HiddenSite.Pirate || settings.EnablePirateIsland).Where(item =>
            item.Hidden != HiddenSite.Saffron || settings.EnableSaffronIsland).Where(item =>
            item.Hidden != HiddenSite.BoneIsle || settings.EnableBoneIsle || settings.ScenarioBoneIsle).Where(item =>
            !KnownSites.IsChronos(item) || settings.EnableChronos);

        internal bool TryChoose(SelectionSettings settings,
            IndividualExclusions individualExclusions, System.Random random,
            out StartPair chosen, out string reason, bool availabilityOnly = false)
        {
            chosen = null;
            reason = null;
            if (settings == null || random == null)
            {
                reason = "Selection settings or random source are missing.";
                return false;
            }
            if (settings.RandomPort && !settings.HasRandomPortSource ||
                settings.RandomBoat && settings.BoatSizes.Count == 0)
            {
                reason = "At least one random port pool and boat size pool must remain selected.";
                return false;
            }
            var ports = settings.RandomPort
                ? VisiblePorts(settings).Where(item => InRandomPool(item, settings) &&
                    (!settings.PortlessOnly || item.Port == null) &&
                    (settings.ShipyardPortsOnly ? IsShipyardPort(item) :
                     !(settings.NoShipyardPorts && IsShipyardPort(item)) &&
                     (individualExclusions == null || !individualExclusions.IsPortExcluded(item)))).ToArray()
                : VisiblePorts(settings).Where(item => string.IsNullOrEmpty(settings.DestinationKey)
                    ? item.SiteIdentity == null && item.Index == settings.PortIndex
                    : item.MatchesKey(settings.DestinationKey)).ToArray();
            var boats = settings.RandomBoat
                ? Boats.Where(item => item.Size.HasValue && settings.BoatSizes.Contains(item.Size.Value) &&
                    (individualExclusions == null || !individualExclusions.IsBoatExcluded(item))).ToArray()
                : Boats.Where(item => item.Index == settings.BoatSceneIndex).ToArray();
            if (ports.Length == 0)
            {
                reason = settings.RandomPort && settings.PortlessOnly
                    ? "No island without a port matches the enabled pools and exclusions."
                    : settings.RandomPort && settings.ShipyardPortsOnly
                    ? "No shipyard starting locations match the enabled pools."
                    : settings.RandomPort && settings.NoShipyardPorts
                    ? "No non-shipyard starting locations match the enabled pools and exclusions."
                    : settings.RandomPort && VisiblePorts(settings).Any(item => InRandomPool(item, settings))
                    ? "Every island in the checked pools is individually excluded from random starts."
                    : settings.RandomPort ? "No starting locations match the enabled pools."
                    : "The selected starting location is unavailable or disabled.";
                return false;
            }
            if (boats.Length == 0)
            {
                reason = settings.RandomBoat && Boats.Any(item => item.Size.HasValue &&
                    settings.BoatSizes.Contains(item.Size.Value))
                    ? "Every boat in the checked sizes is individually excluded from random starts."
                    : settings.RandomBoat ? "No classified, validated boats match the checked size pools."
                    : $"Selected boat {settings.BoatSceneIndex} is not a validated boat.";
                return false;
            }

            // Sample uniformly among structurally usable choices without
            // allocating the full boat/port cross-product.
            var count = 0;
            foreach (var port in ports)
                foreach (var boat in boats)
                {
                    if (!FixedStart.IsPairViable(port, boat)) continue;
                    // Displaying availability needs one usable pair. Actual
                    // selection still samples the complete set uniformly.
                    if (availabilityOnly)
                    {
                        chosen = new StartPair { Port = port, Boat = boat,
                            UseShipyardBerth = settings.UseShipyardBerth && ShipyardStart.Available(port),
                            StartingShipyard = settings.StartingShipyard,
                            ItemsOnBoat = settings.ItemsOnBoat };
                        return true;
                    }
                    ++count;
                    if (random.Next(count) == 0)
                        chosen = new StartPair { Port = port, Boat = boat,
                            UseShipyardBerth = settings.UseShipyardBerth && ShipyardStart.Available(port),
                            StartingShipyard = settings.StartingShipyard,
                            ItemsOnBoat = settings.ItemsOnBoat };
                }
            if (chosen != null)
            {
                if (!settings.RandomPort && chosen.Port.MatchesKey(settings.DestinationKey))
                    settings.DestinationKey = chosen.Port.Key;
                return true;
            }
            reason = settings.RandomPort && settings.ShipyardPortsOnly
                ? "No selected boat has a usable berth at the checked shipyard ports."
                : "No selected boat and location pair has a usable starting berth.";
            return false;
        }
    }

    internal sealed class SelectionSettings
    {
        // Off leaves Sailwind's own new-game menu and start untouched.
        internal bool ReplaceNewGameMenu { get; set; } = true;
        internal bool RandomPort { get; set; }
        // The two shipyard filters are opposites: turning one on turns the
        // other off, so at most one applies.
        private bool shipyardPortsOnly, noShipyardPorts;
        internal bool ShipyardPortsOnly
        {
            get => shipyardPortsOnly;
            set { shipyardPortsOnly = value; if (value) noShipyardPorts = false; }
        }
        internal bool NoShipyardPorts
        {
            get => noShipyardPorts;
            set { noShipyardPorts = value; if (value) shipyardPortsOnly = false; }
        }
        internal bool UseShipyardBerth { get; set; }
        internal bool StartingShipyard { get; set; }
        internal bool ItemsOnBoat { get; set; } = true;
        // Set by a scenario, never saved: Random Port picks only sites without a Port.
        internal bool PortlessOnly { get; set; }
        // Set by a scenario, never saved: Bone Isle is available whatever the spoiler setting.
        internal bool ScenarioBoneIsle { get; set; }
        internal bool RandomBoat { get; set; }
        internal int PortIndex { get; set; }
        internal string DestinationKey { get; set; }
        internal bool IncludeModPorts { get; set; }
        internal bool EnablePirateIsland { get; set; }
        internal bool EnableSaffronIsland { get; set; }
        internal bool EnableBoneIsle { get; set; }
        internal bool EnableChronos { get; set; }
        internal int BoatSceneIndex { get; set; }
        // Geographic pools only. Spoiler settings filter individual locations.
        internal readonly HashSet<PortPool> PortPools = new HashSet<PortPool>
            { PortPool.AlAnkh, PortPool.Emerald, PortPool.Aestrin };
        internal readonly HashSet<BoatSize> BoatSizes = new HashSet<BoatSize>
            { BoatSize.Small, BoatSize.Medium, BoatSize.Large };

        internal bool SecretIslandsEnabled => EnablePirateIsland && EnableSaffronIsland && EnableBoneIsle && EnableChronos;
        internal bool AnySecretIslandsEnabled => EnablePirateIsland || EnableSaffronIsland || EnableBoneIsle || EnableChronos;

        // A random start needs at least one geographic pool or mod-port source.
        // Spoiler flags filter locations within those sources.
        private int RandomPortSourceCount => PortPools.Count + (IncludeModPorts ? 1 : 0);
        internal bool HasRandomPortSource => RandomPortSourceCount > 0;
        // A checked source can be unchecked unless it is the last one.
        internal bool CanUncheckPortPool(PortPool pool) => !PortPools.Contains(pool) || RandomPortSourceCount > 1;
        internal bool CanUncheckModPorts => !IncludeModPorts || RandomPortSourceCount > 1;

        internal bool IsPoolEnabled(PortPool pool) => PortPools.Contains(pool);

        internal void SetSecretIslands(bool enabled)
        {
            EnablePirateIsland = EnableSaffronIsland = EnableBoneIsle = EnableChronos = enabled;
            if (!HasRandomPortSource) PortPools.Add(PortPool.AlAnkh);
        }

        internal bool SetPortPool(PortPool pool, bool enabled)
        {
            if (!enabled && !CanUncheckPortPool(pool)) return false;
            if (enabled) PortPools.Add(pool); else PortPools.Remove(pool);
            return true;
        }

        internal bool SetBoatSize(BoatSize size, bool enabled)
        {
            if (!enabled && BoatSizes.Count == 1 && BoatSizes.Contains(size)) return false;
            if (enabled) BoatSizes.Add(size); else BoatSizes.Remove(size);
            return true;
        }
    }

    internal sealed class SelectionOverrides
    {
        // Config strings use semicolon-separated records. Boat sizes:
        // sceneIndex|exactGameObjectName|Small (or Medium/Large).
        // Geographic pools: portIndex|exactGameObjectName|AlAnkh (or Emerald,
        // Aestrin, FireFishLagoon, SmallIslands). The former Chronos value is
        // accepted only for the exact ordinary Chronos identity and normalized.
        // Exact names guard against future index reuse.

        private readonly Dictionary<int, Tuple<string, BoatSize>> boatSizes =
            new Dictionary<int, Tuple<string, BoatSize>>();
        private readonly Dictionary<int, Tuple<string, PortPool>> portPools =
            new Dictionary<int, Tuple<string, PortPool>>();
        internal readonly List<string> Errors = new List<string>();

        internal static SelectionOverrides Parse(string boatSizeRecords,
            string portPoolRecords = null)
        {
            var result = new SelectionOverrides();
            foreach (var record in SplitRecords(boatSizeRecords))
            {
                var parts = record.Split('|');
                if (parts.Length != 3 || !int.TryParse(parts[0].Trim(), out var index) || index < 0 ||
                    string.IsNullOrWhiteSpace(parts[1]) || !Enum.TryParse(parts[2].Trim(), true, out BoatSize size) ||
                    !Enum.IsDefined(typeof(BoatSize), size) || result.boatSizes.ContainsKey(index))
                {
                    result.Errors.Add("Invalid or duplicate boat size override: " + record);
                    continue;
                }
                result.boatSizes.Add(index, Tuple.Create(parts[1].Trim(), size));
            }
            foreach (var record in SplitRecords(portPoolRecords))
            {
                var parts = record.Split('|');
                var index = -1;
                var validIndex = parts.Length == 3 && int.TryParse(parts[0].Trim(), out index) && index >= 0;
                var name = parts.Length == 3 ? parts[1].Trim() : "";
                var poolName = parts.Length == 3 ? parts[2].Trim() : "";
                var legacyChronos = string.Equals(poolName, "Chronos", StringComparison.OrdinalIgnoreCase);
                var pool = default(PortPool);
                var validPool = legacyChronos
                    ? index == 21 && string.Equals(name, "port 21 M chronos", StringComparison.OrdinalIgnoreCase)
                    : Enum.TryParse(poolName, true, out pool) && Enum.IsDefined(typeof(PortPool), pool);
                if (!validIndex || string.IsNullOrWhiteSpace(name) || !validPool || result.portPools.ContainsKey(index))
                {
                    result.Errors.Add("Invalid or duplicate port pool override: " + record);
                    continue;
                }
                result.portPools.Add(index, Tuple.Create(name, legacyChronos ? PortPool.SmallIslands : pool));
            }
            return result;
        }

        private static IEnumerable<string> SplitRecords(string text)
        {
            return (text ?? "").Split(new[] { ';', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries).Select(item => item.Trim())
                .Where(item => item.Length > 0);
        }

        internal bool TryBoatSize(int index, string name, out BoatSize size)
        {
            size = default;
            if (!boatSizes.TryGetValue(index, out var entry) ||
                !string.Equals(name, entry.Item1, StringComparison.OrdinalIgnoreCase)) return false;
            size = entry.Item2;
            return true;
        }

        internal bool TryPortPool(int index, string name, out PortPool pool)
        {
            pool = default;
            if (!portPools.TryGetValue(index, out var entry) ||
                !string.Equals(name, entry.Item1, StringComparison.OrdinalIgnoreCase)) return false;
            pool = entry.Item2;
            return true;
        }

    }
}
