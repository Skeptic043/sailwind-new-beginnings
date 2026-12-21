using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    internal static class ModEquipment
    {
        // The inspected stable and beta native directories have 390 entries.
        // Recheck this boundary when Sailwind adds native prefabs. Registered
        // tools without detectable plugin provenance use a separate identity.
        internal const int NativeDirectoryLength = 390;
        private const string NavigationProvider = "com.larsonlogistics.sailwind.navsuite";
        private const string RadioProvider = "local.sailwind.radio";
        // Title and variant pairs whose authored prefab name only restates the item.
        private static readonly string[][] RedundantVariants =
        {
            new[] { "Propeller Controller", "Pump Controller" },
            new[] { "Celestial Atlas", "star atlas" }
        };
        private static readonly Provider Unattributed = new Provider
        { Id = "registered", Name = "Other mod items" };
        private static readonly FieldInfo CurrentCrate = AccessTools.Field(typeof(SaveablePrefab), "currentCrateId");
        private sealed class Provider
        {
            internal string Id;
            internal string Name;
            internal Assembly Assembly;
            internal string Directory;
            internal string[] Dependencies;
        }

        internal static string CanonicalName(string name)
        {
            var index = 0;
            while (index < name.Length && char.IsDigit(name[index])) index++;
            return index > 0 && index < name.Length && char.IsWhiteSpace(name[index]) ?
                name.Substring(index).TrimStart() : name;
        }

        internal static EquipmentEntry[] Discover(PrefabsDirectory directory)
        {
            try { return DiscoverCore(directory); }
            catch (Exception exception)
            {
                // Provider reflection is optional. Its failure must never hide
                // the vanilla catalogue or stop an ordinary new game.
                Plugin.Instance?.DebugLog("Mod equipment discovery unavailable: " + exception.Message);
                return Array.Empty<EquipmentEntry>();
            }
        }

        private static EquipmentEntry[] DiscoverCore(PrefabsDirectory directory)
        {
            if (directory?.directory == null) return Array.Empty<EquipmentEntry>();
            var providers = Chainloader.PluginInfos.Values.Where(info => info.Instance != null)
                .Select(info => new Provider
                {
                    Id = info.Metadata.GUID,
                    Name = info.Metadata.Name,
                    Assembly = info.Instance.GetType().Assembly,
                    Directory = info.Instance.GetType().Assembly.IsDynamic ? null :
                        Path.GetDirectoryName(info.Instance.GetType().Assembly.Location),
                    Dependencies = info.Dependencies?.Select(dependency => dependency.DependencyGUID).ToArray() ??
                        Array.Empty<string>()
                }).ToArray();
            if (providers.Length == 0) return Array.Empty<EquipmentEntry>();
            var found = new List<EquipmentEntry>();
            for (var index = NativeDirectoryLength; index < directory.directory.Length; index++)
            {
                var prefab = directory.directory[index];
                var entry = Classify(prefab, index, providers, out var rejection);
                if (entry != null) found.Add(entry);
                else if (rejection != null)
                    Plugin.Instance?.DebugLog($"Mod equipment skipped {index} {prefab.name}: {rejection}.");
            }
            return found.GroupBy(entry => entry.Key, StringComparer.Ordinal)
                .Where(group => group.Count() == 1).Select(group => group.Single())
                .OrderBy(entry => entry.SourceName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        // One directory entry: the offered equipment, or null with the reason
        // it was skipped (null reason for an empty slot).
        private static EquipmentEntry Classify(GameObject prefab, int index, Provider[] providers, out string rejection)
        {
            rejection = null;
            if (prefab == null) return null;
            if (!IsTemplate(prefab, index, out var item)) return Reject("not an unowned item template", out rejection);
            if (!HasVisibleMesh(prefab)) return Reject("no visible mesh", out rejection);
            if (!ValidScale(prefab.transform.localScale)) return Reject("invalid scale", out rejection);
            if (ExcludedName(prefab.name) || ExcludedName(item.name)) return Reject("excluded by name", out rejection);
            var owners = OnePerAssembly(Owners(prefab, providers).Distinct()).ToArray();
            var itemAssembly = item.GetType().Assembly;
            var modItemType = itemAssembly != typeof(ShipItem).Assembly;
            if (modItemType && (owners.Length != 1 || owners[0].Assembly != itemAssembly))
                return Reject("item type not owned by exactly one plugin", out rejection);
            Provider owner = null;
            var knownEquipment = false;
            foreach (var provider in providers)
            {
                bool known;
                try { known = KnownEquipment(provider, prefab); }
                catch (Exception) { continue; }
                if (!known) continue;
                if (owner != null) { owner = null; break; }
                owner = provider;
                knownEquipment = true;
            }
            if (!knownEquipment)
            {
                if (owners.Length > 1) return Reject("more than one possible owner", out rejection);
                owner = owners.Length == 1 ? owners[0] : Unattributed;
            }
            if (owner == null) return Reject("ambiguous known-equipment owner", out rejection);
            var scaledPacking = knownEquipment && owner.Id == NavigationProvider && !item.big &&
                (MatchesField(owner.Assembly.GetType("KemyNavTools.PreloadDirectoryPatch", false), "compassPrefab", prefab) ||
                 MatchesField(owner.Assembly.GetType("KemyNavTools.PreloadDirectoryPatch", false), "inclinometerPrefab", prefab));
            var isBig = item.big || !AdditionalEquipment.CanPack(item, allowScaledPacking: scaledPacking);
            var title = string.IsNullOrWhiteSpace(item.name) ? CanonicalName(prefab.name) : item.name;
            return new EquipmentEntry(index, prefab.name, item.GetType().FullName,
                DisplayName(owner.Id, title, CanonicalName(prefab.name)), owner.Id, owner.Name, scaledPacking, isBig);
        }

        private static EquipmentEntry Reject(string reason, out string rejection)
        {
            rejection = reason;
            return null;
        }

        // Optional manual display-name overrides for mod prefabs with awkward authored names.
        private static readonly Dictionary<string, string> ManualModNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "BearingCompass", "Bearing Compass" }
            };

        // The authored variant name distinguishes same-name gauges, compasses
        // and telltales without exposing a mutable save index. Known mod items
        // get a fixed title and no suffix that only repeats the item.
        // Prefab names that are internal code names, not variants: Dangerous
        // Waters' DW_PREFAB_<kind> and Swan's PEG_<piece>. The item's own name
        // is the label (DW's swivel gun and swivel gun (rail mount) stay apart).
        private static readonly Dictionary<string, string> InternalPrefabPrefixes =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "com.roy.dangerouswaters", "DW_PREFAB_" },
                { "com.swan.ship", "PEG_" }
            };

        private static string DisplayName(string providerId, string title, string variant)
        {
            if (providerId == NavigationProvider && variant == "BearingCompass") return "Bearing Compass";
            if (!string.IsNullOrWhiteSpace(title) && InternalPrefabPrefixes.TryGetValue(providerId, out var prefix) &&
                (variant ?? "").StartsWith(prefix, StringComparison.Ordinal))
                return Capitalize(CleanLabel(title));
            if (!string.IsNullOrWhiteSpace(variant) && ManualModNames.TryGetValue(variant.Trim(), out var manual))
                return manual;
            var cleanTitle = CleanLabel(title);
            var cleanVariant = CleanLabel(variant);
            if (providerId == RadioProvider && !string.IsNullOrWhiteSpace(cleanTitle))
                return Capitalize(cleanTitle);
            if (string.IsNullOrWhiteSpace(cleanTitle))
                return Capitalize(cleanVariant);
            if (string.IsNullOrWhiteSpace(cleanVariant) || SameName(cleanTitle, cleanVariant) ||
                RedundantVariants.Any(pair => SameName(cleanTitle, pair[0]) && SameName(cleanVariant, pair[1])))
                return Capitalize(cleanTitle);

            var normTitle = NormalizeForComparison(cleanTitle);
            var normVariant = NormalizeForComparison(cleanVariant);
            if (normVariant.Length > 0 && normTitle.Length > 0)
            {
                // Avoid redundant "Cast iron stove (tiny cast iron stove)" by
                // keeping the more specific phrase directly.
                if (normVariant.Contains(normTitle)) return Capitalize(cleanVariant);
                if (normTitle.Contains(normVariant)) return Capitalize(cleanTitle);
            }
            return Capitalize(cleanTitle) + " (" + cleanVariant + ")";
        }

        private static readonly string[] StrippedModTags =
        {
            "(sailwind farming)",
            "(vittles)"
        };

        private static string CleanLabel(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            var cleaned = value.Replace('_', ' ');
            foreach (var tag in StrippedModTags)
            {
                var idx = cleaned.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
                while (idx >= 0)
                {
                    cleaned = cleaned.Remove(idx, tag.Length);
                    idx = cleaned.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
                }
            }
            cleaned = cleaned.Trim();
            while (cleaned.Contains("  ")) cleaned = cleaned.Replace("  ", " ");
            return cleaned;
        }

        private static string Capitalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            var trimmed = value.Trim();
            return char.ToUpperInvariant(trimmed[0]) + trimmed.Substring(1);
        }

        private static string NormalizeForComparison(string value) =>
            new string((value ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

        private static bool SameName(string left, string right) =>
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        internal static bool HasVisibleMesh(GameObject prefab)
        {
            // Native GoPointerButton creates a root Outline, whose render pass
            // dereferences every root material slot even without a root mesh.
            var rootRenderer = prefab.GetComponent<Renderer>();
            if (rootRenderer != null && rootRenderer.sharedMaterials.Any(material => material == null)) return false;
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || !renderer.enabled) continue;
                // StarterSet activates the root. Authored inactive descendants
                // remain inactive and cannot supply the object's visible mesh.
                var active = true;
                for (var current = renderer.transform; current != null && current != prefab.transform; current = current.parent)
                    if (!current.gameObject.activeSelf) { active = false; break; }
                if (!active) continue;
                var skinned = renderer as SkinnedMeshRenderer;
                var mesh = skinned != null ? skinned.sharedMesh :
                    renderer is MeshRenderer ? renderer.GetComponent<MeshFilter>()?.sharedMesh : null;
                if (mesh != null && renderer.sharedMaterials.Any(material => material != null && material.shader != null)) return true;
            }
            return false;
        }

        internal static bool ValidScale(Vector3 scale) => ValidScaleAxis(scale.x) &&
            ValidScaleAxis(scale.y) && ValidScaleAxis(scale.z);

        private static bool ValidScaleAxis(float value) => value > 0f &&
            !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool ExcludedName(string name)
        {
            var compact = new string(CanonicalName(name ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
            return compact.Contains("weathervane");
        }

        internal static bool IsTemplate(GameObject prefab, int index, out ShipItem item)
        {
            item = null;
            // Registered templates only: an asset, or an object a mod keeps
            // inactive in a holder (the Realistic Skies fork builds its items
            // that way). An active scene object such as a shop instance can
            // carry state and live controllers even while its sold flag is false.
            if (prefab == null || prefab.scene.IsValid() && prefab.activeInHierarchy) return false;
            item = prefab.GetComponent<ShipItem>();
            var saveable = prefab.GetComponent<SaveablePrefab>();
            return item != null &&
                !item.sold && saveable != null && saveable.prefabIndex == index && saveable.instanceId == 0 &&
                (CurrentCrate == null || (int)CurrentCrate.GetValue(saveable) == 0) &&
                prefab.GetComponent<Rigidbody>() != null && prefab.GetComponent<Collider>() != null;
        }

        private static IEnumerable<Provider> Owners(GameObject prefab, Provider[] providers)
        {
            foreach (var component in prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null) continue;
                var assembly = component.GetType().Assembly;
                if (assembly == typeof(ShipItem).Assembly) continue;
                var owners = providers.Where(provider => provider.Assembly == assembly).ToArray();
                if (owners.Length == 0)
                {
                    var location = assembly.IsDynamic ? null : Path.GetDirectoryName(assembly.Location);
                    if (string.IsNullOrEmpty(location)) continue;
                    owners = providers.Where(provider => string.Equals(provider.Directory, location,
                        StringComparison.OrdinalIgnoreCase)).ToArray();
                }
                // Preserve ambiguous ownership so callers cannot mistake it
                // for an ownerless native-component template.
                foreach (var owner in owners) yield return owner;
            }
        }

        // Plugins built into one DLL are one mod (Swan.dll holds com.swan.ship and
        // com.swan.jollyboat). Its items are named after the plugin the others in
        // that DLL depend on, else the first GUID, so the saved key stays stable.
        private static IEnumerable<Provider> OnePerAssembly(IEnumerable<Provider> owners) =>
            owners.GroupBy(owner => owner.Assembly).Select(group =>
            {
                var ids = new HashSet<string>(group.Select(owner => owner.Id), StringComparer.Ordinal);
                return group.OrderBy(owner => owner.Dependencies.Any(ids.Contains) ? 1 : 0)
                    .ThenBy(owner => owner.Id, StringComparer.Ordinal).First();
            });

        private static bool KnownEquipment(Provider provider, GameObject prefab)
        {
            if (provider.Id == NavigationProvider)
            {
                var type = provider.Assembly.GetType("KemyNavTools.PreloadDirectoryPatch", false);
                return MatchesField(type, "inclinometerPrefab", prefab) ||
                    MatchesField(type, "compassPrefab", prefab) || MatchesField(type, "binnaclePrefab", prefab);
            }
            if (provider.Id == "com.nandbrew.Windicators")
            {
                var name = CanonicalName(prefab.name);
                if (!new[] { "telltale", "wind compass", "anemometer", "barometer" }
                    .Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))) return false;
                var type = provider.Assembly.GetType("Windicators.AssetTools", false);
                var field = type == null ? null : AccessTools.Field(type, "itemPrefabs");
                var items = field != null && field.IsStatic ? field.GetValue(null) as IDictionary : null;
                return items != null && items.Values.Cast<object>().Any(value => ReferenceEquals(value, prefab));
            }
            if (provider.Id == "DogEggz.JetPump")
            {
                var plugin = provider.Assembly.GetType("JetPump.Plugin", false);
                var ready = plugin == null ? null : AccessTools.Field(plugin, "Ready");
                if (ready == null || ready.FieldType != typeof(bool) || !(bool)ready.GetValue(null) ||
                    prefab.transform.Find("JetPumpAssetContract_v13") == null) return false;
                var type = provider.Assembly.GetType("JetPump.PumpAssets", false);
                return MatchesField(type, "Pump", prefab) || MatchesField(type, "Controller", prefab) ||
                    MatchesField(type, "HugePump", prefab);
            }
            return false;
        }

        private static bool MatchesField(Type type, string name, GameObject prefab)
        {
            var field = type == null ? null : AccessTools.Field(type, name);
            return field != null && field.IsStatic && field.FieldType == typeof(GameObject) &&
                ReferenceEquals(field.GetValue(null), prefab);
        }
    }
}
