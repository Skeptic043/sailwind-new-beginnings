using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NewBeginnings
{
    internal sealed class YardStock
    {
        internal readonly string YardName;
        internal readonly int Region;
        internal readonly int[] Colors;
        internal readonly int[] SailPrefabIndices;
        internal readonly GameObject[] SailPrefabs;

        internal YardStock(int region, int[] colors, int[] sailPrefabIndices, GameObject[] sailPrefabs = null, string yardName = null)
        {
            YardName = string.IsNullOrEmpty(yardName) ? "New Beginnings Startup Shipyard" : yardName;
            Region = region;
            Colors = colors ?? Array.Empty<int>();
            SailPrefabIndices = sailPrefabIndices ?? Array.Empty<int>();
            SailPrefabs = sailPrefabs;
        }
    }

    internal static class StartupShipyardCatalog
    {
        private static readonly YardStock GoldRock = new YardStock(
            0,
            new[] { 12, 13, 14, 15, 16, 17 },
            new[] { 4, 0, 1, 3, 9, 7, 8, 6, 10, 12, 11, 2, 15, 16, 14, 13, 59, 60, 61, 70, 71, 72, 75, 76, 77, 80, 81, 82, 78, 79, 73, 62, 63 },
            yardName: "shipyard Al'Ankh");

        private static readonly YardStock DragonCliffs = new YardStock(
            1,
            new[] { 0, 1, 2, 3, 4, 5 },
            new[] { 24, 25, 20, 21, 22, 29, 28, 27, 26, 17, 18, 19, 23, 53, 95, 96, 97, 98, 90, 91, 100, 101, 102, 106, 107, 103, 92, 93 },
            yardName: "shipyard E DragonCliffs");

        private static readonly YardStock FortAestrin = new YardStock(
            2,
            new[] { 6, 7, 8, 9, 10, 11 },
            new[] { 37, 36, 30, 5, 39, 38, 34, 31, 40, 41, 42, 43, 33, 44, 45, 32, 48, 49, 50, 51, 52, 47, 46, 119, 120, 110, 111, 121, 114, 115, 117, 118, 116, 113 },
            yardName: "shipyard Aestrin");

        private static readonly YardStock KiciaBay = new YardStock(
            1,
            new[] { 18, 19, 20, 21, 22, 23 },
            new[] { 17, 18, 24, 25, 53, 95, 96, 97, 98, 27, 28, 29, 100, 101, 102, 107, 128, 127, 129, 130, 103 },
            yardName: "shipyard Lagoon");

        internal static readonly KeyValuePair<int, YardStock>[] VanillaPorts =
        {
            new KeyValuePair<int, YardStock>(KnownSites.GoldRockPort, GoldRock),
            new KeyValuePair<int, YardStock>(KnownSites.DragonCliffsPort, DragonCliffs),
            new KeyValuePair<int, YardStock>(KnownSites.FortAestrinPort, FortAestrin),
            new KeyValuePair<int, YardStock>(KnownSites.KiciaBayPort, KiciaBay),
        };

        internal static YardStock FallbackForRegion(int region)
        {
            switch (region)
            {
                case 0: return GoldRock;
                case 1: return DragonCliffs;
                case 2: return FortAestrin;
                default: return GoldRock;
            }
        }

        internal static bool TrySelectNearest<T>(Vector3 boatPosition, IEnumerable<KeyValuePair<Vector3, T>> candidates, out T nearest)
        {
            nearest = default;
            if (!IsFinite(boatPosition) || candidates == null) return false;
            var bestDistance = float.PositiveInfinity;
            var found = false;
            foreach (var candidate in candidates)
            {
                if (!IsFinite(candidate.Key)) continue;
                var dx = candidate.Key.x - boatPosition.x;
                var dz = candidate.Key.z - boatPosition.z;
                var distance = dx * dx + dz * dz;
                if (float.IsNaN(distance) || float.IsInfinity(distance) || distance >= bestDistance) continue;
                bestDistance = distance;
                nearest = candidate.Value;
                found = true;
            }
            return found;
        }

        internal static YardStock ResolveLiveStock(Vector3 boatPosition, int fallbackRegion, Shipyard excludeYard = null)
        {
            var candidates = new List<KeyValuePair<Vector3, YardStock>>();
            var loadedYards = Resources.FindObjectsOfTypeAll<Shipyard>();
            if (loadedYards != null)
            {
                foreach (var yard in loadedYards)
                {
                    if (yard == null || ReferenceEquals(yard, excludeYard)) continue;
                    if (!yard.gameObject.scene.isLoaded || !yard.enabled) continue;
                    var hasColors = yard.availableSailColors != null && yard.availableSailColors.Length > 0;
                    var hasSails = yard.sailPrefabs != null && yard.sailPrefabs.Length > 0;
                    if (!hasColors && !hasSails) continue;
                    candidates.Add(new KeyValuePair<Vector3, YardStock>(
                        yard.transform.position,
                        new YardStock(
                            yard.region,
                            hasColors ? (int[])yard.availableSailColors.Clone() : FallbackForRegion(yard.region).Colors,
                            Array.Empty<int>(),
                            hasSails ? yard.sailPrefabs.Where(item => item != null).ToArray() : null,
                            yard.gameObject.name)));
                }
            }

            var ports = Port.ports;
            if (ports != null)
            {
                foreach (var entry in VanillaPorts)
                {
                    var index = entry.Key;
                    if (index < 0 || index >= ports.Length) continue;
                    var port = ports[index];
                    if (port == null || !port.gameObject.scene.isLoaded) continue;
                    candidates.Add(new KeyValuePair<Vector3, YardStock>(port.transform.position, entry.Value));
                }
            }

            var selected = TrySelectNearest(boatPosition, candidates, out var nearest)
                ? nearest
                : FallbackForRegion(fallbackRegion);
            return MaterializePrefabs(selected);
        }

        private static YardStock MaterializePrefabs(YardStock stock)
        {
            if (stock.SailPrefabs != null && stock.SailPrefabs.Length > 0) return stock;
            var directory = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.sails : null;
            if (directory == null || directory.Length == 0)
                return new YardStock(stock.Region, stock.Colors, stock.SailPrefabIndices, Array.Empty<GameObject>(), stock.YardName);
            var prefabs = new List<GameObject>(stock.SailPrefabIndices.Length);
            foreach (var index in stock.SailPrefabIndices)
            {
                if (index >= 0 && index < directory.Length && directory[index] != null)
                    prefabs.Add(directory[index]);
            }
            return new YardStock(stock.Region, stock.Colors, stock.SailPrefabIndices, prefabs.ToArray(), stock.YardName);
        }

        private static bool IsFinite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
            !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
            !float.IsNaN(value.z) && !float.IsInfinity(value.z);
    }
}
