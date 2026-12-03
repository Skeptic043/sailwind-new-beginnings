using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    internal enum EquipmentCategory
    {
        Tools,
        Supplies,
        Furniture,
        Cargo,
        Mods
    }

    internal sealed class EquipmentEntry
    {
        internal readonly string Key;
        internal readonly string DisplayName;
        internal readonly int Index;
        internal readonly string PrefabName;
        internal readonly string ItemType;
        internal readonly bool IsModded;
        internal readonly bool AllowScaledPacking;
        internal readonly bool IsBig;
        internal bool IsCrateOrBarrel;
        internal readonly bool AlsoInCargo;
        internal readonly string SourceName = "";
        internal readonly string SourceId = "";
        // Bottles only: true fills with water, false empties, null keeps the authored contents.
        internal readonly bool? Water;
        internal EquipmentCategory Category;

        internal EquipmentEntry(int index, string prefabName, string itemType, string displayName, string key = null,
            bool? water = null, bool allowScaledPacking = false, EquipmentCategory category = EquipmentCategory.Tools,
            bool isBig = false, bool isCrateOrBarrel = false, bool alsoInCargo = false)
        {
            Index = index;
            PrefabName = prefabName;
            ItemType = itemType;
            DisplayName = displayName;
            Key = key ?? "native:" + index + ":" + prefabName;
            Water = water;
            AllowScaledPacking = allowScaledPacking;
            Category = category;
            IsBig = isBig;
            IsCrateOrBarrel = isCrateOrBarrel;
            AlsoInCargo = alsoInCargo;
        }

        internal EquipmentEntry(int index, string prefabName, string itemType, string displayName,
            string sourceId, string sourceName, bool allowScaledPacking = false, bool isBig = false)
            : this(index, prefabName, itemType, displayName, allowScaledPacking: allowScaledPacking, isBig: isBig)
        {
            IsModded = true;
            SourceId = sourceId;
            SourceName = sourceName;
            Category = EquipmentCategory.Mods;
            Key = "mod:" + Uri.EscapeDataString(sourceId) + ":" +
                Uri.EscapeDataString(ModEquipment.CanonicalName(prefabName)) + ":" + Uri.EscapeDataString(itemType);
        }
    }

    // A catalog entry offered to the random loadout roll, priced at its base shop value.
    internal sealed class RandomCandidate
    {
        internal string Key;
        internal int Price;
        internal bool IsModded;
    }

    // Adds ordinary native prefabs to the regional startup roster. The native
    // starter coroutine initializes ownership; native crates own their contents.
    internal static class AdditionalEquipment
    {
        internal const string WallHooksKey = "bundle:wallhooks";
        internal const string LargeWaterBottleKey = "fill:40:water";
        internal const string SmallEmptyBottleKey = "fill:55:empty";
        internal const string EmptyRumBarrelKey = "fill:11:empty";
        private const int WallHooksPerBox = 12;
        private const float HookRowOffset = -4.5f;
        private static readonly EquipmentEntry[] Definitions = {
            new EquipmentEntry(1, "1 crate salmon (E)", "ShipItemCrate", "Box of salmon"),
            new EquipmentEntry(10, "10 barrel water", "ShipItemBottle", "Barrel of water", alsoInCargo: true),
            new EquipmentEntry(11, "11 barrel rum", "ShipItemBottle", "Barrel of rum"),
            new EquipmentEntry(11, "11 barrel rum", "ShipItemBottle", "Barrel of rum (empty)", EmptyRumBarrelKey, water: false),
            new EquipmentEntry(34, "34 eel (E)", "ShipItemFood", "Uncooked eel"),
            new EquipmentEntry(52, "52 cheese", "ShipItemFood", "Single cheese"),
            // Each bottle size comes empty or full of water; the native key keeps its authored contents.
            new EquipmentEntry(40, "40 empty bottle", "ShipItemBottle", "Bottle (large, empty)"),
            new EquipmentEntry(40, "40 empty bottle", "ShipItemBottle", "Bottle (large, water)", LargeWaterBottleKey, water: true),
            new EquipmentEntry(55, "55 water bottle", "ShipItemBottle", "Bottle (small, water)"),
            new EquipmentEntry(55, "55 water bottle", "ShipItemBottle", "Bottle (small, empty)", SmallEmptyBottleKey, water: false),
            new EquipmentEntry(70, "70 bucket", "ShipItemBottle", "Bucket"),
            new EquipmentEntry(108, "108 crate of firewood", "ShipItemCrate", "Crate of firewood"),
            new EquipmentEntry(80, "80 compass A", "ShipItemCompass", "Compass (Al'Ankh)"),
            new EquipmentEntry(81, "81 compass E", "ShipItemCompass", "Compass (Emerald)"),
            new EquipmentEntry(82, "82 compass M", "ShipItemCompass", "Compass (Aestrin)"),
            new EquipmentEntry(83, "83 chronometer A", "ShipItemCompass", "Chronocompass (Al'Ankh)"),
            new EquipmentEntry(84, "84 chronometer E", "ShipItemCompass", "Chronocompass (Emerald)"),
            new EquipmentEntry(85, "85 chronometer M", "ShipItemCompass", "Chronocompass (Aestrin)"),
            new EquipmentEntry(86, "86 sun compass A", "ShipItemCompass", "Sun compass"),
            new EquipmentEntry(90, "90 quadrant", "ShipItemQuadrant", "Quadrant"),
            new EquipmentEntry(92, "92 chip log M", "ShipItemChipLog", "Chip log (Aestrin)"),
            new EquipmentEntry(93, "93 chip log E", "ShipItemChipLog", "Chip log (Emerald)"),
            new EquipmentEntry(94, "94 broom", "ShipItemBroom", "Broom"),
            new EquipmentEntry(95, "95 fishing rod 1", "ShipItemFishingRod", "Fishing rod"),
            new EquipmentEntry(104, "104 crate of fishing hooks", "ShipItemCrate", "Box of fishing hooks"),
            new EquipmentEntry(104, "104 crate of fishing hooks", "ShipItemCrate", "Box of wall hooks", WallHooksKey),
            new EquipmentEntry(100, "100 mug wood", "ShipItemBottle", "Mug (wood)"),
            new EquipmentEntry(101, "101 mug clay", "ShipItemBottle", "Mug (clay)"),
            new EquipmentEntry(102, "102 mug metal", "ShipItemBottle", "Mug (metal)"),
            new EquipmentEntry(103, "103 mug metal gold", "ShipItemBottle", "Mug (gold)"),
            new EquipmentEntry(110, "110 lantern A", "ShipItemLight", "Lantern (Al'Ankh)"),
            new EquipmentEntry(111, "111 lantern E yellow", "ShipItemLight", "Lantern (yellow)"),
            new EquipmentEntry(112, "112 lantern E red", "ShipItemLight", "Lantern (red)"),
            new EquipmentEntry(113, "113 lantern E green", "ShipItemLight", "Lantern (green)"),
            new EquipmentEntry(114, "114 lantern M", "ShipItemLight", "Lantern (Aestrin)"),
            new EquipmentEntry(115, "115 map ocean", "ShipItemFoldable", "Ocean map", allowScaledPacking: true),
            new EquipmentEntry(116, "116 map A", "ShipItemFoldable", "Al'Ankh map", allowScaledPacking: true),
            new EquipmentEntry(117, "117 map E", "ShipItemFoldable", "Emerald Archipelago map", allowScaledPacking: true),
            new EquipmentEntry(118, "118 map M", "ShipItemFoldable", "Aestrin map", allowScaledPacking: true),
            new EquipmentEntry(119, "119 map L", "ShipItemFoldable", "Fire Fish Lagoon map", allowScaledPacking: true),
            new EquipmentEntry(131, "131 lantern candle crate", "ShipItemCrate", "Box of candles"),
            new EquipmentEntry(132, "132 lantern oil bottle", "ShipItemLanternFuel", "Lamp oil"),
            new EquipmentEntry(133, "133 lantern M big", "ShipItemLight", "Lantern (large Aestrin)"),
            new EquipmentEntry(134, "134 lantern E blu", "ShipItemLight", "Lantern (blue)"),
            new EquipmentEntry(156, "156 pot", "ShipItemSoup", "Cooking pot"),
            new EquipmentEntry(157, "157 pot big", "ShipItemSoup", "Large cooking pot"),
            new EquipmentEntry(159, "159 hammer", "ShipItemHammer", "Hammer"),
            new EquipmentEntry(160, "160 spyglass big", "ShipItemSpyglass", "Spyglass (large)"),
            new EquipmentEntry(161, "161 spyglass small", "ShipItemSpyglass", "Spyglass (small)"),
            new EquipmentEntry(162, "162 spyglass tiny", "ShipItemSpyglass", "Spyglass (tiny)"),
            new EquipmentEntry(165, "165 map mirage mountain", "ShipItemFoldable", "Mirage Mountain map", allowScaledPacking: true),
            new EquipmentEntry(166, "166 oakum", "ShipItemOakum", "Oakum"),
            new EquipmentEntry(167, "167 ink set", "ShipItemInkSet", "Charting kit"),
            new EquipmentEntry(168, "168 oar", "ShipItemOar", "Oar"),
            new EquipmentEntry(170, "170 clock A", "ShipItemClock", "Chronometer (Al'Ankh)"),
            new EquipmentEntry(171, "171 clock E", "ShipItemClock", "Chronometer (Emerald)"),
            new EquipmentEntry(172, "172 clock M", "ShipItemClock", "Chronometer (Aestrin)"),
            new EquipmentEntry(213, "213 (43) crate oranges", "ShipItemCrate", "Box of oranges"),
            new EquipmentEntry(370, "370 slicing knife A", "ShipItemKnife", "Knife (Al'Ankh)"),
            new EquipmentEntry(371, "371 slicing knife E", "ShipItemKnife", "Knife (Emerald)"),
            new EquipmentEntry(372, "372 slicing knife M", "ShipItemKnife", "Knife (Aestrin)"),
            new EquipmentEntry(382, "382 kettle A", "ShipItemKettle", "Kettle (Al'Ankh)"),
            new EquipmentEntry(383, "383 kettle E", "ShipItemKettle", "Kettle (Emerald)"),
            new EquipmentEntry(384, "384 kettle M", "ShipItemKettle", "Kettle (Aestrin)"),
        };
        private static readonly HashSet<ShipItem> Extras = new HashSet<ShipItem>();
        private static readonly HashSet<ShipItem> PackingCandidates = new HashSet<ShipItem>();
        private static readonly HashSet<ShipItem> ScaledPackingTools = new HashSet<ShipItem>();
        private static readonly HashSet<ShipItem> ScaledStarterMaps = new HashSet<ShipItem>();
        private static readonly List<ShipItem> Carriers = new List<ShipItem>();
        private static readonly Dictionary<ShipItem, ShipItem> Packed = new Dictionary<ShipItem, ShipItem>();
        private static readonly Dictionary<ShipItem, ShipItem> WallHooks = new Dictionary<ShipItem, ShipItem>();
        private static readonly HashSet<ShipItem> WallHookBoxes = new HashSet<ShipItem>();
        private static readonly HashSet<ShipItem> Purchased = new HashSet<ShipItem>();
        private static ResolvedStart owner;
        private static bool appended;
        private static bool appendSucceeded;
        private static bool packingComplete;
        private static string failure;
        private static UnityEngine.Object crateUi;

        private static readonly Type CrateType = typeof(ShipItem).Assembly.GetType("CrateInventory");
        private static readonly Type CrateUiType = typeof(ShipItem).Assembly.GetType("CrateInventoryUI");
        private static readonly MethodInfo Insert = CrateType == null ? null :
            AccessTools.Method(CrateType, "InsertItem", new[] { typeof(ShipItem) });
        private static readonly FieldInfo Contents = CrateType == null ? null : AccessTools.Field(CrateType, "containedItems");
        private static readonly FieldInfo CrateId = AccessTools.Field(typeof(SaveablePrefab), "currentCrateId");
        private static readonly FieldInfo UiMeshes = CrateUiType == null ? null : AccessTools.Field(CrateUiType, "containerMeshes");
        private static readonly FieldInfo UiButtons = CrateUiType == null ? null : AccessTools.Field(CrateUiType, "buttons");
        private static readonly FieldInfo BodyBoxes = AccessTools.Field(typeof(ItemRigidbody), "subcolliders");

        private static PrefabsDirectory Directory => PrefabsDirectory.instance ??
            Resources.FindObjectsOfTypeAll<PrefabsDirectory>().FirstOrDefault();

        // Native prefabs that are internal templates, quest/mail items, or
        // superseded by crate/bundle definitions.
        private static readonly HashSet<int> ExcludedNativeIndices = new HashSet<int>
        {
            71,  // fuel wood (normalized to 108 crate of firewood)
            79,  // lamp hanger generic (offered via Box of wall hooks)
            91,  // scroll (generic)
            99,  // fishing hook (normalized to 104 crate of fishing hooks)
            130, // lantern candle (normalized to 131 lantern candle crate)
            139, // map F (unused)
            221, // mail
            330, // quest0 letter
            331, // quest0 cargo
            381  // brining jar small (unusable in game)
        };

        internal static EquipmentEntry[] GetCatalog()
        {
            var directory = Directory;
            var vanilla = new List<EquipmentEntry>();
            var coveredIndices = new HashSet<int>();
            foreach (var entry in Definitions)
            {
                var prefab = Resolve(directory, entry);
                if (prefab == null) continue;
                var item = prefab.GetComponent<ShipItem>();
                entry.Category = ClassifyNativeCategory(prefab, item, entry);
                entry.IsCrateOrBarrel = IsCrateOrBarrelPrefab(prefab, item);
                vanilla.Add(entry);
                coveredIndices.Add(entry.Index);
            }

            if (directory?.directory != null)
            {
                var limit = Math.Min(directory.directory.Length, ModEquipment.NativeDirectoryLength);
                var discovered = new List<(int index, GameObject prefab, ShipItem item, string title)>();
                for (var index = 0; index < limit; index++)
                {
                    if (coveredIndices.Contains(index) || ExcludedNativeIndices.Contains(index)) continue;
                    var prefab = directory.directory[index];
                    if (prefab == null) continue;
                    if (!ModEquipment.IsTemplate(prefab, index, out var item)) continue;
                    if (!ModEquipment.HasVisibleMesh(prefab) || !ModEquipment.ValidScale(prefab.transform.localScale)) continue;
                    if (IsExcludedNativeName(prefab.name)) continue;
                    var title = RawNativeTitle(prefab, item);
                    discovered.Add((index, prefab, item, title));
                }

                var duplicateTitles = new HashSet<string>(
                    discovered.Select(d => d.title)
                        .Concat(vanilla.Select(v => v.DisplayName))
                        .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
                        .Where(g => g.Count() > 1)
                        .Select(g => g.Key),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var d in discovered)
                {
                    var displayName = duplicateTitles.Contains(d.title)
                        ? DisambiguateNativeTitle(d.title, d.prefab.name, d.index)
                        : d.title;
                    var allowScaled = d.item is ShipItemFoldable;
                    var isBig = d.item.big || !CanPack(d.item, allowScaled);
                    var entry = new EquipmentEntry(
                        d.index, d.prefab.name, d.item.GetType().FullName, displayName,
                        allowScaledPacking: allowScaled,
                        category: ClassifyNativeCategory(d.prefab, d.item, null),
                        isBig: isBig,
                        isCrateOrBarrel: IsCrateOrBarrelPrefab(d.prefab, d.item));
                    vanilla.Add(entry);
                }
            }

            return vanilla
                .OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
                .Concat(ModEquipment.Discover(directory))
                .ToArray();
        }

        private static bool IsCrateOrBarrelPrefab(GameObject prefab, ShipItem item) =>
            item is ShipItemCrate ||
            (prefab != null && prefab.name != null &&
             prefab.name.IndexOf("barrel", StringComparison.OrdinalIgnoreCase) >= 0);

        private static bool IsExcludedNativeName(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName)) return true;
            var lower = prefabName.Trim().ToLowerInvariant();
            return lower.EndsWith(" slice", StringComparison.Ordinal) ||
                   lower.Contains("no mesh") ||
                   lower.Contains("quest0");
        }

        private static string RawNativeTitle(GameObject prefab, ShipItem item)
        {
            var raw = !string.IsNullOrWhiteSpace(item.name)
                ? item.name.Trim()
                : ModEquipment.CanonicalName(prefab.name).Trim();
            raw = raw.Replace('_', ' ');
            while (raw.Contains("  ")) raw = raw.Replace("  ", " ");
            if (raw.Length == 0) raw = "Item " + prefab.name;

            var lower = raw.ToLowerInvariant();
            var prefabLower = (prefab.name ?? "").ToLowerInvariant();
            var isTradeGood = prefab.GetComponent<Good>() != null;
            if (prefabLower.Contains("coffee box"))
            {
                return "Coffee box";
            }
            if (isTradeGood && prefabLower.Contains("coffee") && !prefabLower.Contains("barrel"))
            {
                return "Coffee (trade good)";
            }
            if (item is ShipItemCrate && !lower.Contains("crate") && !lower.Contains("box"))
            {
                raw = "Crate of " + char.ToLowerInvariant(raw[0]) + raw.Substring(1);
                if (isTradeGood && prefabLower.Contains("tobacco"))
                    raw += " (trade good)";
            }
            else if (prefabLower.Contains("barrel") && !lower.Contains("barrel"))
            {
                raw = "Barrel of " + char.ToLowerInvariant(raw[0]) + raw.Substring(1);
            }
            return char.ToUpperInvariant(raw[0]) + raw.Substring(1);
        }

        private static string DisambiguateNativeTitle(string title, string prefabName, int index)
        {
            var canonical = ModEquipment.CanonicalName(prefabName);
            if (canonical.StartsWith("(", StringComparison.Ordinal))
            {
                var close = canonical.IndexOf(')');
                if (close > 0 && close + 1 < canonical.Length)
                    canonical = canonical.Substring(close + 1).Trim();
            }
            var tokens = canonical.Split(new[] { ' ', '_' }, StringSplitOptions.RemoveEmptyEntries);
            var region = "";
            foreach (var token in tokens)
            {
                if (token == "A") { region = "Al'Ankh"; break; }
                if (token == "E") { region = "Emerald"; break; }
                if (token == "M") { region = "Aestrin"; break; }
                if (token == "L") { region = "Fire Fish Lagoon"; break; }
            }
            var qualifier = region.Length > 0 ? region : canonical;
            if (string.Equals(qualifier, title, StringComparison.OrdinalIgnoreCase))
                qualifier = "#" + index;
            else if (region.Length > 0 && canonical.IndexOf("small", StringComparison.OrdinalIgnoreCase) >= 0 &&
                     title.IndexOf("small", StringComparison.OrdinalIgnoreCase) < 0)
                qualifier = region + ", small";
            else if (region.Length > 0 && (canonical.IndexOf("large", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     canonical.IndexOf("big", StringComparison.OrdinalIgnoreCase) >= 0) &&
                     title.IndexOf("large", StringComparison.OrdinalIgnoreCase) < 0 &&
                     title.IndexOf("big", StringComparison.OrdinalIgnoreCase) < 0)
                qualifier = region + ", large";
            else if (region.Length > 0 && canonical.IndexOf("painting", StringComparison.OrdinalIgnoreCase) >= 0)
                qualifier = region + " #" + index;
            return title + " (" + qualifier + ")";
        }

        private static EquipmentCategory ClassifyNativeCategory(GameObject prefab, ShipItem item, EquipmentEntry curated)
        {
            if (curated != null && curated.Key == WallHooksKey) return EquipmentCategory.Tools;
            if (item == null) return EquipmentCategory.Tools;
            var typeName = item.GetType().Name;
            var prefabLower = (prefab.name ?? "").ToLowerInvariant();
            var isTradeGood = prefab.GetComponent<Good>() != null;

            if (typeName == "ShipItemStove" ||
                prefabLower.Contains("stove") ||
                prefabLower.Contains("smoking rack"))
                return EquipmentCategory.Supplies;

            if (item.category == TransactionCategory.furniture ||
                typeName == "ShipItemBed" ||
                typeName == "ShipItemPainting" || typeName == "ShipItemFurniture" ||
                prefabLower.Contains("table") || prefabLower.Contains("chair") ||
                prefabLower.Contains("shelf") || prefabLower.Contains("shelves") ||
                prefabLower.Contains("flower pot") || prefabLower.Contains("painting") ||
                prefabLower.Contains("drying rack") ||
                prefabLower.Contains("bed ") ||
                prefabLower.Contains("wind chimes") || prefabLower.Contains("model ship") ||
                prefabLower.Contains("basket"))
                return EquipmentCategory.Furniture;

            if (item is ShipItemFood || item is ShipItemBottle ||
                typeName == "ShipItemSoup" || typeName == "ShipItemKettle" ||
                typeName == "ShipItemTea" || typeName == "ShipItemSalt" ||
                typeName == "ShipItemTobacco" || typeName == "ShipItemElixir" ||
                typeName == "ShipItemRandomElixir" || typeName == "ShipItemPipe" ||
                prefabLower.Contains("firewood") || prefabLower.Contains("brining jar") ||
                prefabLower.Contains("pipe ") ||
                (!isTradeGood && prefabLower.Contains("tobacco")) ||
                (!isTradeGood && prefabLower.Contains("coffee")) ||
                prefabLower.Contains("tea box"))
                return EquipmentCategory.Supplies;

            if (item is ShipItemCrate crate)
            {
                if (prefabLower.Contains("fishing hooks") || prefabLower.Contains("candle"))
                    return EquipmentCategory.Tools;
                if (isTradeGood && prefabLower.Contains("tobacco"))
                    return EquipmentCategory.Cargo;
                if (prefabLower.Contains("firewood") || prefabLower.Contains("tobacco"))
                    return EquipmentCategory.Supplies;
                var contained = crate.GetContainedPrefab();
                if (contained != null && contained.GetComponent<ShipItemFood>() != null)
                    return EquipmentCategory.Supplies;
                if (isTradeGood)
                    return EquipmentCategory.Cargo;
                return EquipmentCategory.Supplies;
            }

            if (isTradeGood)
                return EquipmentCategory.Cargo;

            return EquipmentCategory.Tools;
        }

        // Random loadout candidates priced by native base shop value. The wall
        // hook bundle and bulk trade cargo are left out of random rolls.
        internal static RandomCandidate[] RandomCatalog()
        {
            var directory = Directory;
            return GetCatalog()
                .Where(entry => entry.Key != WallHooksKey && entry.Category != EquipmentCategory.Cargo)
                .Select(entry => new RandomCandidate
                {
                    Key = entry.Key, IsModded = entry.IsModded,
                    Price = Resolve(directory, entry)?.GetComponent<ShipItem>()?.value ?? 0
                }).ToArray();
        }

        // The prefab and catalog entry for a selected key, or null when unavailable.
        internal static GameObject ResolveKey(string key, out EquipmentEntry entry)
        {
            entry = GetCatalog().FirstOrDefault(candidate => candidate.Key == key);
            return entry == null ? null : Resolve(Directory, entry);
        }

        private static GameObject Resolve(PrefabsDirectory directory, EquipmentEntry entry)
        {
            if (directory?.directory == null || entry.Index >= directory.directory.Length) return null;
            var prefab = directory.directory[entry.Index];
            if (prefab == null || prefab.name != entry.PrefabName) return null;
            var item = prefab.GetComponent<ShipItem>();
            var saveable = prefab.GetComponent<SaveablePrefab>();
            if (entry.Key == WallHooksKey && !CanCreateWallHookBox(directory, prefab)) return null;
            return item != null && item.GetType().FullName == entry.ItemType &&
                saveable != null && saveable.prefabIndex == entry.Index ? prefab : null;
        }

        private static GameObject WallHookPrefab(PrefabsDirectory directory) => Resolve(directory,
            new EquipmentEntry(79, "79 lamp hanger generic", "ShipItemLampHook", ""));

        private static bool CanCreateWallHookBox(PrefabsDirectory directory, GameObject crate)
        {
            var hooks = WallHookPrefab(directory);
            return hooks != null && CanPack(hooks.GetComponent<ShipItem>()) &&
                CarrierCapacity(crate) >= WallHooksPerBox;
        }

        private static void AppendWallHookBox(Transform staging, Vector3 origin, List<GameObject> created)
        {
            var directory = Directory;
            var box = Clone(Resolve(directory, new EquipmentEntry(104,
                "104 crate of fishing hooks", "ShipItemCrate", "")), staging, origin, created.Count);
            created.Add(box.gameObject);
            // Save index 104 remains an ordinary empty crate. Real native hook
            // objects and their crate IDs persist through the native save path.
            box.amount = 0f;
            Extras.Add(box);
            WallHookBoxes.Add(box);
            var hookPrefab = WallHookPrefab(directory);
            // A lantern or kettle hangs on any hook it touches during its first
            // physics frames, even before packing. Keep hooks in their own row.
            var hookOrigin = origin + new Vector3(0f, 0f, HookRowOffset);
            for (var index = 0; index < WallHooksPerBox; index++)
            {
                var hook = Clone(hookPrefab, staging, hookOrigin, WallHooks.Count);
                created.Add(hook.gameObject);
                Extras.Add(hook);
                WallHooks.Add(hook, box);
            }
        }

        internal static bool TryValidateSelection(IEnumerable<string> selected, out string reason)
        {
            reason = null;
            var keys = new HashSet<string>(selected ?? Array.Empty<string>(), StringComparer.Ordinal);
            NormalizeSelection(keys);
            if (keys.Count == 0) return true;
            var directory = Directory;
            var catalog = GetCatalog();
            foreach (var key in keys)
            {
                var entry = catalog.FirstOrDefault(candidate => candidate.Key == key);
                if (entry == null || Resolve(directory, entry) == null)
                {
                    reason = "Additional equipment is unavailable in this game version: " + (entry?.DisplayName ?? key) + ". Clear that selection before starting.";
                    return false;
                }
            }
            return true;
        }

        internal static void NormalizeSelection(HashSet<string> selected)
        {
            selected.Remove("native:139:139 map F");
            selected.Remove("native:381:381 brining jar small");
            if (selected.Remove("native:71:71 fuel wood")) selected.Add("native:108:108 crate of firewood");
            if (selected.Remove("native:99:99 fishing hook")) selected.Add("native:104:104 crate of fishing hooks");
            if (selected.Remove("native:130:130 lantern candle")) selected.Add("native:131:131 lantern candle crate");
        }

        internal static void Reset()
        {
            owner = null;
            appended = false;
            appendSucceeded = false;
            packingComplete = false;
            failure = null;
            crateUi = null;
            Extras.Clear();
            PackingCandidates.Clear();
            ScaledPackingTools.Clear();
            ScaledStarterMaps.Clear();
            Carriers.Clear();
            Packed.Clear();
            WallHooks.Clear();
            WallHookBoxes.Clear();
            Purchased.Clear();
        }

        // Native StarterSet marks its children sold without calling OnBuy.
        // ShipItemFishingRod.OnLoad hides the physical bobber while unsold and
        // only OnBuy restores it, so an added rod could never cast. Complete
        // that purchase step once, before packing or after final placement.
        private static void CompletePurchase(ShipItem item)
        {
            if (item == null || !(item is ShipItemFishingRod) || !Extras.Contains(item) ||
                !item.sold || !Purchased.Add(item)) return;
            try
            {
                item.OnBuy();
            }
            catch (Exception exception)
            {
                Plugin.Instance?.Error("Could not finish setting up a starter fishing rod. It may not be able to cast.", exception);
            }
        }

        internal static void CompleteLoosePurchases()
        {
            if (GameState.currentlyLoading) return;
            foreach (var item in Extras.ToArray())
                if (!Packed.ContainsKey(item)) CompletePurchase(item);
        }

        internal static bool IsExtra(ShipItem item) => !ReferenceEquals(item, null) && Extras.Contains(item);
        internal static bool IsCarrier(ShipItem item) => !ReferenceEquals(item, null) &&
            (Carriers.Contains(item) || WallHookBoxes.Contains(item));
        internal static bool IsAdditional(ShipItem item) => IsExtra(item) ||
            IsCarrier(item);
        internal static bool IsPacked(ShipItem item) => !ReferenceEquals(item, null) && Packed.ContainsKey(item);

        internal static bool Append(ResolvedStart selected, IEnumerable<ShipItem> nativeCandidates)
        {
            if (appended) return appendSucceeded;
            owner = selected;
            appended = true;
            PackingCandidates.UnionWith(nativeCandidates.Where(item => item != null));
            ScaledStarterMaps.UnionWith(PackingCandidates.Where(IsNativeStarterMap));
            var options = selected.Options?.Copy() ?? new StartingOptionsSettings();
            options.NormalizeEquipment();
            var valid = options.TryValidate(out var selectionReason) &&
                TryValidateSelection(options.EquipmentQuantities.Keys, out selectionReason);
            if (!valid)
            {
                Plugin.Instance?.Warn(selectionReason + " The normal starter supplies will still be placed.");
                packingComplete = true;
                return false;
            }
            var directory = Directory;
            var choices = GetCatalog().Where(entry => options.EquipmentQuantities.ContainsKey(entry.Key)).ToArray();
            var created = new List<GameObject>();
            GameObject staging = null;
            try
            {
                // Inactive staging prevents Awake from running until the native
                // coroutine activates each direct child of StarterSet.
                staging = new GameObject("NewBeginnings equipment staging");
                staging.SetActive(false);
                var origin = selected.StarterSet.transform.position;
                var existing = selected.StarterSet.GetComponentsInChildren<ShipItem>(true).FirstOrDefault();
                if (existing != null) origin = existing.transform.position;
                foreach (var choice in choices)
                for (var quantity = 0; quantity < options.EquipmentQuantities[choice.Key]; quantity++)
                {
                    if (choice.Key == WallHooksKey)
                    {
                        AppendWallHookBox(staging.transform, origin, created);
                        continue;
                    }
                    var item = Clone(Resolve(directory, choice), staging.transform, origin, created.Count);
                    if (choice.Water.HasValue) SetWater((ShipItemBottle)item, choice.Water.Value);
                    created.Add(item.gameObject);
                    Extras.Add(item);
                    if (choice.AllowScaledPacking) ScaledPackingTools.Add(item);
                    PackingCandidates.Add(item);
                }
                var carrierPrefab = Resolve(directory, new EquipmentEntry(104, "104 crate of fishing hooks", "ShipItemCrate", ""));
                var capacity = CarrierCapacity(carrierPrefab);
                // Decide the roster once, before native activation. Native
                // ItemRigidbody.LateUpdate resets loose root scales to one;
                // reclassifying those items later can exceed the carrier count
                // and accidentally pack scaled items outside explicit support.
                PackingCandidates.IntersectWith(PackingCandidates.Where(CanPack).ToArray());
                if (capacity > 0)
                {
                    var count = PackingCandidates.Count;
                    for (var index = 0; index < (count + (long)capacity - 1) / capacity; index++)
                    {
                        var item = Clone(carrierPrefab, staging.transform, origin, created.Count);
                        created.Add(item.gameObject);
                        item.amount = 0f;
                        Carriers.Add(item);
                    }
                }
                else if (PackingCandidates.Count > 0)
                    Plugin.Instance?.Warn("Native starter crates are unavailable; starter supplies will use dockside ground placement.");
                foreach (var gameObject in created)
                    gameObject.transform.SetParent(selected.StarterSet.transform, true);
                appendSucceeded = true;
                return true;
            }
            catch (Exception exception)
            {
                // All clones are still inactive, so no native ownership was
                // registered. Preserve the untouched native starter roster.
                foreach (var gameObject in created)
                {
                    gameObject.SetActive(false);
                    gameObject.transform.SetParent(staging == null ? null : staging.transform, true);
                    UnityEngine.Object.Destroy(gameObject);
                }
                Reset();
                // A repeated Append for this start reports the same failure,
                // and packing treats it as finished.
                owner = selected;
                appended = true;
                packingComplete = true;
                Plugin.Instance?.Error("Starter crate and additional equipment initialization failed; normal supplies will use dockside ground placement.", exception);
                return false;
            }
            finally
            {
                if (staging != null) UnityEngine.Object.Destroy(staging);
            }
        }

        private static ShipItem Clone(GameObject prefab, Transform staging, Vector3 origin, int ordinal)
        {
            var clone = UnityEngine.Object.Instantiate(prefab, staging, false);
            clone.SetActive(false);
            // Native trade templates serialize mission index zero. These new
            // player supplies have no delivery assignment; clear that state
            // before OnLoad reads PlayerMissions or initializes crate inventory.
            clone.GetComponent<Good>()?.RegisterAsMissionless();
            clone.transform.SetPositionAndRotation(origin + new Vector3(ordinal % 8 * 0.5f, 2f + ordinal / 8 * 0.5f, 1.5f), Quaternion.identity);
            return clone.GetComponent<ShipItem>();
        }

        // Set on the inactive clone, before native activation reads the contents.
        // Liquid index 1 is water; health is the number of units held.
        private static void SetWater(ShipItemBottle bottle, bool full)
        {
            bottle.amount = full ? 1f : 0f;
            bottle.health = full ? bottle.GetCapacity() : 0f;
        }

        // The empty crate that packs loose starter items, and how many it holds.
        internal static GameObject CarrierPrefab(out int capacity)
        {
            var prefab = Resolve(Directory, new EquipmentEntry(104, "104 crate of fishing hooks", "ShipItemCrate", ""));
            capacity = CarrierCapacity(prefab);
            return prefab;
        }

        internal static bool CanPackPrefab(GameObject prefab, EquipmentEntry entry) =>
            prefab != null && CanPack(prefab.GetComponent<ShipItem>(), entry.AllowScaledPacking);

        private static int CarrierCapacity(GameObject prefab)
        {
            if (prefab == null || Insert == null || Contents == null || CrateId == null || UiMeshes == null || UiButtons == null ||
                BodyBoxes == null) return 0;
            // Reuse the live UI instead of scanning every loaded object for
            // each packed item. Read its current arrays and this crate's mesh
            // each time so native capacity changes still take effect.
            if (crateUi == null) crateUi = Resources.FindObjectsOfTypeAll(CrateUiType).FirstOrDefault();
            if (crateUi == null) return 0;
            var meshes = UiMeshes.GetValue(crateUi) as Mesh[];
            var buttons = UiButtons.GetValue(crateUi) as Array;
            var mesh = prefab.GetComponent<MeshFilter>()?.sharedMesh;
            if (meshes == null || buttons == null || mesh == null) return 0;
            var index = Array.IndexOf(meshes, mesh);
            var capacity = index == 0 ? 12 : index == 1 ? 20 : index == 2 ? 30 : index == 3 ? 8 : 0;
            return Math.Min(capacity, buttons.Length);
        }

        private static bool IsNativeStarterMap(ShipItem item)
        {
            if (item == null || item.GetType() != typeof(ShipItemFoldable)) return false;
            var saveable = item.GetComponent<SaveablePrefab>();
            if (saveable == null) return false;
            switch (saveable.prefabIndex)
            {
                case 116: return item.gameObject.name == "116 map A";
                case 117: return item.gameObject.name == "117 map E";
                case 118: return item.gameObject.name == "118 map M";
                default: return false;
            }
        }

        private static bool CanPack(ShipItem item) =>
            CanPack(item, ScaledPackingTools.Contains(item) || ScaledStarterMaps.Contains(item));

        // Shared with ModEquipment's catalogue gate. Native withdrawal resets
        // the root scale to one; Append records the supported scale exceptions
        // for this loadout.
        internal static bool CanPack(ShipItem item, bool allowScaledPacking)
        {
            return item != null && !item.big &&
                ((item.transform.localScale - Vector3.one).sqrMagnitude < 0.000001f ||
                 (allowScaledPacking && ModEquipment.ValidScale(item.transform.localScale)));
        }

        internal static bool TryPack(ResolvedStart selected, Action<ShipItem> prepare, out string reason)
        {
            reason = failure;
            if (failure != null) return false;
            if (!ReferenceEquals(owner, selected) || packingComplete) return true;
            try
            {
                foreach (var pair in WallHooks)
                {
                    if (Packed.ContainsKey(pair.Key)) continue;
                    var item = pair.Key;
                    var crate = pair.Value;
                    if (item.held != null || crate.held != null)
                    { reason = "a wall-hook box was picked up before packing"; return false; }
                    var inventory = crate.GetComponent(CrateType);
                    if (!item.sold || !crate.sold || crate.GetComponent<SaveablePrefab>().instanceId <= 0 || inventory == null)
                    { reason = "waiting for native wall-hook box ownership"; return false; }
                    var contents = (IList)Contents.GetValue(inventory);
                    if (contents.Count >= CarrierCapacity(crate.gameObject))
                        throw new InvalidOperationException("wall-hook box has no free native inventory slot");
                    prepare(item);
                    item.transform.SetPositionAndRotation(crate.transform.position, crate.transform.rotation);
                    PrepareLikeHeld(item);
                    Insert.Invoke(inventory, new object[] { item });
                    Packed.Add(item, crate);
                }
                if (Carriers.Count == 0) { packingComplete = true; return true; }
                foreach (var item in PackingCandidates.Where(CanPack))
                {
                    if (Packed.ContainsKey(item)) continue;
                    if (item.held != null) { reason = "a starter item was picked up before packing"; return false; }
                    var crate = Carriers.FirstOrDefault(candidate => candidate != null && candidate.held == null &&
                        candidate.GetComponent(CrateType) != null &&
                        ((IList)Contents.GetValue(candidate.GetComponent(CrateType))).Count < CarrierCapacity(candidate.gameObject));
                    if (crate == null) { reason = "waiting for an available native equipment crate"; return false; }
                    if (!item.sold || !crate.sold || crate.GetComponent<SaveablePrefab>().instanceId <= 0)
                    { reason = "waiting for native starter-item ownership"; return false; }
                    CompletePurchase(item);
                    prepare(item);
                    item.transform.SetPositionAndRotation(crate.transform.position, crate.transform.rotation);
                    PrepareLikeHeld(item);
                    Insert.Invoke(crate.GetComponent(CrateType), new object[] { item });
                    Packed.Add(item, crate);
                }
                packingComplete = true;
                return true;
            }
            catch (Exception exception)
            {
                // An insertion may have partly completed; never retry it or
                // create replacements without a known native relationship.
                failure = reason = "native equipment packing failed: " + exception.Message;
                return false;
            }
        }

        // Native insertion stops updating the body, so it keeps the state it had.
        // A player insert is held: frozen, with any extra body boxes (such as
        // Radio's) as triggers. Solid boxes inside the crate would push it.
        private static void PrepareLikeHeld(ShipItem item)
        {
            item.ResetRigidbody();
            if (BodyBoxes.GetValue(item.GetItemRigidbody()) is List<Collider> boxes)
                foreach (var box in boxes)
                    if (box != null) box.isTrigger = true;
        }

        internal static void MovePacked(Action<ShipItem> resetDistance)
        {
            foreach (var pair in Packed)
            {
                pair.Key.transform.SetPositionAndRotation(pair.Value.transform.position, pair.Value.transform.rotation);
                // Native crate updates move only the visible item off-boat.
                pair.Key.ResetRigidbody();
                pair.Key.GetItemRigidbody().ForceRigidbodyToWalkCol();
                resetDistance(pair.Key);
            }
        }
    }
}
