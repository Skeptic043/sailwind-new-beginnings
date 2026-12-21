using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using NewBeginnings;
using UnityEngine;

static class ModChecks
{
    static Type GenericComponent, CustomItem;
    static void Reset()
    {
        EquipmentChecks.Reset();
        var go = new GameObject("directory");
        PrefabsDirectory.instance = go.AddComponent<PrefabsDirectory>();
        PrefabsDirectory.instance.directory = new GameObject[1000];
    }

    static void Provider(string id, object instance)
    {
        BepInEx.Bootstrap.Chainloader.PluginInfos[id] = new()
        {
            Instance = instance,
            Metadata = new()
            {
                GUID = id,
                Name = id
            }
        };
    }

    static void Visual(GameObject go)
    {
        go.AddComponent<MeshFilter>().sharedMesh = new Mesh();
        go.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            new Material
            {
                shader = new Shader()
            }
        };
    }

    static GameObject Tool(int id, string name, TransactionCategory category = TransactionCategory.toolsAndSupplies, Type itemType = null)
    {
        var go = new GameObject(name);
        var item = (ShipItem)go.AddComponent(itemType ?? typeof(ShipItem));
        item.name = name;
        item.category = category;
        var save = go.AddComponent<SaveablePrefab>();
        save.prefabIndex = id;
        go.AddComponent<Rigidbody>();
        go.AddComponent<Collider>();
        Visual(go);
        PrefabsDirectory.instance.directory[id] = go;
        return go;
    }

    static void GenericProvider()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("TestMod" + Guid.NewGuid()), AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule("main");
        GenericComponent = module.DefineType("TestMod.Tool", TypeAttributes.Public, typeof(MonoBehaviour)).CreateType();
        CustomItem = module.DefineType("TestMod.Instrument", TypeAttributes.Public, typeof(ShipItem)).CreateType();
        var plugin = module.DefineType("TestMod.Plugin", TypeAttributes.Public).CreateType();
        Provider("test.tools", Activator.CreateInstance(plugin));
    }

    internal static void Run(Action<bool, string> check)
    {
        SelectionMigration(check);
        GenericProviderIdentity(check);
        NavigationProvider(check);
        PropellerContract(check);
        WindIndicatorEligibility(check);
        RegisteredNativeTools(check);
        FurnitureExclusion(check);
        AmbiguousProviderIdentity(check);
        GenericScaleEligibility(check);
        CustomItemOwnership(check);
        SharedAssemblyOwnership(check);
        VisibleGeometry(check);
        NavigationDisplayName(check);
        InternalPrefabNames(check);
        DynamicNativeDiscovery(check);
    }

    static void SelectionMigration(Action<bool, string> check)
    {
        var ids = new HashSet<string>
        {
            "native:139:139 map F",
            "native:381:381 brining jar small",
            "native:71:71 fuel wood",
            "native:99:99 fishing hook",
            "native:104:104 crate of fishing hooks",
            "unchanged"
        };
        AdditionalEquipment.NormalizeSelection(ids);
        check(ids.SetEquals(new[] { "native:108:108 crate of firewood", "native:104:104 crate of fishing hooks", "unchanged" }), "retired native selection migration/deduplication");
        AdditionalEquipment.NormalizeSelection(ids);
        check(ids.Count == 3, "migration idempotence");
    }

    static void GenericProviderIdentity(Action<bool, string> check)
    {
        Reset();
        GenericProvider();
        var tool = Tool(800, "800 compass");
        tool.AddComponent(GenericComponent);
        var entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1 && entries[0].IsModded && entries[0].SourceId == "test.tools", "generic verified provenance discovery");
        var key = entries[0].Key;
        PrefabsDirectory.instance.directory[800] = null;
        PrefabsDirectory.instance.directory[850] = tool;
        tool.name = "850 compass";
        tool.GetComponent<SaveablePrefab>().prefabIndex = 850;
        entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1 && entries[0].Key == key && entries[0].Index == 850, "mod key changed after index shift");
        var start = new ResolvedStart
        {
            StarterSet = new GameObject("start").AddComponent<StarterSet>(),
            Options = new StartingOptionsSettings()
        };
        start.Options.EquipmentQuantities[key] = 1;
        AdditionalEquipment.Append(start, Array.Empty<ShipItem>());
        var spawned = start.StarterSet.transform.children.Single().gameObject;
        check(spawned.GetComponent<SaveablePrefab>().prefabIndex == 850 && spawned.GetComponent(GenericComponent) != null && !spawned.activeSelf, "mod spawning lost runtime index, companion component, or native initialization boundary");
        check(spawned.transform.localScale.x == 1, "mod spawning changed authored template scale");
        AdditionalEquipment.Reset();
        tool.transform.localScale = new Vector3(.4f, .4f, .4f);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "valid scaled generic item omitted");
        tool.transform.localScale = Vector3.one;
        tool.GetComponent<ShipItem>().big = true;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "big generic item omitted");
        tool.GetComponent<ShipItem>().big = false;
        var duplicate = Tool(860, "860 compass");
        duplicate.AddComponent(GenericComponent);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "ambiguous duplicate mod key accepted");
        PrefabsDirectory.instance.directory[860] = null;
        tool.scene = new Scene
        {
            valid = true
        };
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "scene/shop clone offered");
        tool.scene = new Scene();
        tool.GetComponent<SaveablePrefab>().instanceId = 1;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "registered owned item offered as template");
        tool.GetComponent<SaveablePrefab>().instanceId = 0;
        tool.GetComponent<ShipItem>().category = TransactionCategory.furniture;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "generic furniture omitted");
        tool.GetComponent<ShipItem>().category = TransactionCategory.otherItems;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "native item type in other items omitted");
        tool.GetComponent<ShipItem>().category = TransactionCategory.toolsAndSupplies;
        tool.AddComponent<Good>();
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "mod trade good omitted");
        Reset();
        GenericProvider();
        tool = Tool(100, "100 native-like");
        tool.AddComponent(GenericComponent);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "native range mislabeled as mod");
    }

    static void NavigationProvider(Action<bool, string> check)
    {
        Reset();
        Provider("com.larsonlogistics.sailwind.navsuite", new KemyNavTools.TestPlugin());
        var tool = Tool(830, "Inclinometer", TransactionCategory.retailFood);
        KemyNavTools.PreloadDirectoryPatch.inclinometerPrefab = tool;
        tool.transform.localScale = new Vector3(.4f, .4f, .4f);
        var entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1, "verified authored-scale Kemy item omitted");
        tool.transform.localScale = Vector3.one;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "verified small unit-scale inclinometer not offered");
        var other = Tool(840, "Imposter", TransactionCategory.retailFood);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 2, "valid food item in mod range omitted");
        PrefabsDirectory.instance.directory[840] = null;
        tool.transform.localScale = new Vector3(.4f, .4f, .4f);
        var kemyKey = ModEquipment.Discover(PrefabsDirectory.instance).Single().Key;
        var kemyStart = new ResolvedStart
        {
            StarterSet = new GameObject("kemy start").AddComponent<StarterSet>(),
            Options = new StartingOptionsSettings()
        };
        kemyStart.Options.EquipmentQuantities[kemyKey] = 2;
        check(AdditionalEquipment.Append(kemyStart, Array.Empty<ShipItem>()), "scaled Kemy clones refused");
        var kemyClones = kemyStart.StarterSet.transform.children.Select(t => t.gameObject.GetComponent<ShipItem>()).ToArray();
        check(kemyClones.Length == 2 && kemyClones.All(i => i.transform.localScale.x == .4f && !i.gameObject.activeSelf), "scaled Kemy quantity or authored scale lost");
        check(AdditionalEquipment.TryPack(kemyStart, _ =>
        {
            throw new Exception("scaled Kemy packed");
        }, out _), "loose Kemy packing stalled");
        AdditionalEquipment.Reset();
        tool.GetComponent<ShipItem>().big = true;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "verified big Kemy omitted");
        tool.GetComponent<ShipItem>().big = false;
        tool.transform.localScale = new Vector3(float.NaN, 1, 1);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "invalid Kemy scale admitted");
        tool.transform.localScale = Vector3.one;
    }

    static void PropellerContract(Action<bool, string> check)
    {
        Reset();
        Provider("DogEggz.JetPump", new JetPump.TestPlugin());
        var tool = Tool(604, "604 propeller", TransactionCategory.furniture);
        JetPump.PumpAssets.Pump = tool;
        JetPump.Plugin.Ready = true;
        var marker = new GameObject("JetPumpAssetContract_v13");
        marker.transform.SetParent(tool.transform, true);
        var entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1 && entries[0].SourceId == "DogEggz.JetPump", "verified propeller not attributed to JetPump");
    }

    static void WindIndicatorEligibility(Action<bool, string> check)
    {
        Reset();
        Provider("com.nandbrew.Windicators", new Windicators.TestPlugin());
        var tool = Tool(505, "505 weathervane A large", TransactionCategory.furniture);
        Windicators.AssetTools.itemPrefabs.Clear();
        Windicators.AssetTools.itemPrefabs[505] = tool;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "known-provider weathervane offered");
        tool.name = "505 wind compass A";
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "display-name weathervane bypassed exclusion");
        tool.GetComponent<ShipItem>().name = "wind compass A";
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "small wind compass not offered");
        tool.GetComponent<ShipItem>().big = true;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "big wind indicator omitted");
        tool.GetComponent<ShipItem>().big = false;
        check(!AdditionalEquipment.TryValidateSelection(new[] { "mod:removed:tool:ShipItem" }, out _), "missing mod selection silently substituted");
        var native = new GameObject("80 compass A");
        native.AddComponent<ShipItemCompass>();
        native.AddComponent<SaveablePrefab>().prefabIndex = 80;
        PrefabsDirectory.instance.directory[80] = native;
        BepInEx.Bootstrap.Chainloader.PluginInfos["broken"] = new()
        {
            Instance = new object(),
            Metadata = null
        };
        check(AdditionalEquipment.GetCatalog().Any(e => !e.IsModded && e.Index == 80), "optional provider discovery failure hid vanilla equipment");
    }

    static void RegisteredNativeTools(Action<bool, string> check)
    {
        Reset();
        GenericProvider();
        var tool = Tool(800, "800 native component tool");
        var entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1 && entries[0].SourceId == "registered" && entries[0].SourceName == "Other mod items", "ownerless native-component tool not discovered");
        var key = entries[0].Key;
        PrefabsDirectory.instance.directory[800] = null;
        PrefabsDirectory.instance.directory[899] = tool;
        tool.name = "899 native component tool";
        tool.GetComponent<SaveablePrefab>().prefabIndex = 899;
        entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Single().Key == key, "ownerless stable identity changed after registry shift");
        var other = Tool(900, "900 native component tool");
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "duplicate ownerless identity offered");
        PrefabsDirectory.instance.directory[900] = null;
        tool.scene = new Scene
        {
            valid = true
        };
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "ownerless scene clone offered");
        tool.scene = new Scene();
        tool.GetComponent<SaveablePrefab>().currentCrateId = 42;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "ownerless crated item offered");
        tool.GetComponent<SaveablePrefab>().currentCrateId = 0;
        tool.name = "WEATHER VANE M small";
        tool.GetComponent<ShipItem>().name = "tool";
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "explicit exclusion bypassed: WEATHER VANE M small");

        foreach (var name in new[] { "899 Small Speaker", "large speaker", "SPEAKER_LARGE", "899 Speaker", "Turbo-Woofer" })
        {
            tool.name = name;
            check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "radio speaker or woofer excluded: " + name);
        }
        tool.name = "tool";
        tool.GetComponent<ShipItem>().name = "WEATHER VANE M small";
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "explicit display-name exclusion bypassed");
        tool.GetComponent<ShipItem>().name = "tool";
        tool.GetComponent<ShipItem>().category = TransactionCategory.furniture;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "ownerless furniture omitted");
        tool.GetComponent<ShipItem>().category = TransactionCategory.toolsAndSupplies;
        tool.AddComponent(GenericComponent);
        // Two plugins from one DLL are one mod: with no dependency between
        // them the item is named after the first GUID.
        Provider("test.ambiguous", BepInEx.Bootstrap.Chainloader.PluginInfos["test.tools"].Instance);
        entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1 && entries[0].SourceId == "test.ambiguous", "shared-DLL provenance omitted or named unstably");
    }

    static void FurnitureExclusion(Action<bool, string> check)
    {
        Reset();
        Provider("com.kemy.kemyfurniture", new KemyFurniture.FurniturePlugin());
        var tool = Tool(850, "850 kemy chair", TransactionCategory.furniture);
        tool.AddComponent<KemyFurniture.FurnitureComponent>();
        var entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1, "Kemy furniture item omitted");
    }

    static void AmbiguousProviderIdentity(Action<bool, string> check)
    {
        Reset();
        Provider("com.larsonlogistics.sailwind.navsuite", new KemyNavTools.TestPlugin());
        Provider("com.nandbrew.Windicators", new Windicators.TestPlugin());
        var tool = Tool(830, "wind compass conflicting provider");
        KemyNavTools.PreloadDirectoryPatch.compassPrefab = tool;
        Windicators.AssetTools.itemPrefabs.Clear();
        Windicators.AssetTools.itemPrefabs[830] = tool;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "two known provider identities fell back to generic");
    }

    static void GenericScaleEligibility(Action<bool, string> check)
    {
        Reset();
        GenericProvider();
        var tool = Tool(800, "800 scale predicate probe");
        foreach (var big in new[] { false, true })
            foreach (var scale in new[] { 0f, .4f, .9999f, 1f, 1.01f, float.NaN, float.PositiveInfinity })
            {
                tool.GetComponent<ShipItem>().big = big;
                tool.transform.localScale = new Vector3(scale, scale, scale);
                var eligible = scale > 0f && !float.IsNaN(scale) && !float.IsInfinity(scale);
                check((ModEquipment.Discover(PrefabsDirectory.instance).Length == 1) == eligible, "invalid scale admitted or valid scale rejected");
            }
    }

    // One DLL holding two plugins, the second depending on the first (Swan
    // ships com.swan.ship and com.swan.jollyboat in Swan.dll): its items are one
    // mod's items, named after the plugin the other depends on.
    static void SharedAssemblyOwnership(Action<bool, string> check)
    {
        Reset();
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("SharedMod" + Guid.NewGuid()), AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule("main");
        var gun = module.DefineType("SharedMod.Gun", TypeAttributes.Public, typeof(ShipItem)).CreateType();
        var part = module.DefineType("SharedMod.Part", TypeAttributes.Public, typeof(MonoBehaviour)).CreateType();
        var main = module.DefineType("SharedMod.Plugin", TypeAttributes.Public).CreateType();
        var boat = module.DefineType("SharedMod.BoatPlugin", TypeAttributes.Public).CreateType();
        Provider("test.shared.boat", Activator.CreateInstance(boat));
        Provider("test.shared", Activator.CreateInstance(main));
        BepInEx.Bootstrap.Chainloader.PluginInfos["test.shared.boat"].Dependencies =
            new[] { new BepInEx.BepInDependency { DependencyGUID = "test.shared" } };
        Tool(820, "PEG_SixPounder", TransactionCategory.furniture, gun).AddComponent(part);
        Tool(821, "PEG_Crate", TransactionCategory.otherItems).AddComponent(part);
        var entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 2 && entries.All(entry => entry.SourceId == "test.shared"),
            "items of a DLL with two plugins omitted or named after the dependent plugin");
        // Code from two different mods on one item still has no single owner.
        GenericProvider();
        Tool(822, "PEG_Mixed", TransactionCategory.furniture, gun).AddComponent(GenericComponent);
        entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 2 && entries.All(entry => entry.Index != 822), "item mixing two mods' DLLs offered");
    }

    static void CustomItemOwnership(Action<bool, string> check)
    {
        Reset();
        GenericProvider();
        var tool = Tool(820, "820 custom instrument", itemType: CustomItem);
        var entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1 && entries[0].SourceId == "test.tools" && entries[0].ItemType == CustomItem.FullName, "custom ShipItem with exact provider omitted");
        var key = entries[0].Key;
        var start = new ResolvedStart
        {
            StarterSet = new GameObject("start").AddComponent<StarterSet>(),
            Options = new StartingOptionsSettings()
        };
        start.Options.EquipmentQuantities[key] = 1;
        AdditionalEquipment.Append(start, Array.Empty<ShipItem>());
        var spawned = start.StarterSet.transform.children.Single().gameObject;
        check(spawned.GetComponent<ShipItem>().GetType() == CustomItem && !spawned.activeSelf, "custom item clone changed type or activated prematurely");
        AdditionalEquipment.Reset();
        tool.GetComponent<ShipItem>().category = TransactionCategory.furniture;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "custom furniture item omitted");
        // A plugin's runtime-built item: cloned from a native scroll (other
        // items) and kept inactive under a DontDestroyOnLoad holder.
        tool.GetComponent<ShipItem>().category = TransactionCategory.otherItems;
        var holder = new GameObject("runtime holder");
        holder.SetActive(false);
        tool.transform.SetParent(holder.transform, false);
        tool.scene = new Scene { valid = true };
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "runtime-built custom item in an inactive holder omitted");
        holder.SetActive(true);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "active scene instance offered as template");
        tool.transform.SetParent(null, false);
        tool.scene = new Scene();
        tool.GetComponent<ShipItem>().category = TransactionCategory.toolsAndSupplies;
        var customOwner = BepInEx.Bootstrap.Chainloader.PluginInfos["test.tools"].Instance;
        BepInEx.Bootstrap.Chainloader.PluginInfos.Clear();
        Provider("other.plugin", new object());
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "custom root used ownerless fallback");
        Provider("test.tools", customOwner);
        Provider("ambiguous.custom", customOwner);
        entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Length == 1 && entries[0].SourceId == "ambiguous.custom", "custom root from a shared DLL omitted or named unstably");
    }

    static void VisibleGeometry(Action<bool, string> check)
    {
        Reset();
        GenericProvider();
        var tool = Tool(830, "830 visibility probe");
        var renderer = tool.GetComponent<MeshRenderer>();
        var filter = tool.GetComponent<MeshFilter>();
        renderer.sharedMaterials = new Material[]
        {
            null
        };
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "all-null material template offered");
        renderer.sharedMaterials = new[] { new Material() };
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "shaderless template offered");
        renderer.sharedMaterials = new[]
        {
            new Material
            {
                shader = new Shader()
            }
        };
        filter.sharedMesh = null;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "all-null mesh template offered");
        var child = new GameObject("valid child");
        child.transform.SetParent(tool.transform, true);
        Visual(child);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "valid child visual rejected for empty root mesh");
        child.SetActive(false);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "inactive child visual admitted invisible root");
        child.SetActive(true);
        child.GetComponent<MeshRenderer>().enabled = false;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "disabled child renderer admitted invisible root");
        var skin = child.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = new Mesh();
        skin.sharedMaterials = new[]
        {
            new Material
            {
                shader = new Shader()
            }
        };
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "valid skinned item omitted");
        tool.SetActive(false);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "inactive root rejected despite native activation and active child");
        renderer.sharedMaterials = new Material[]
        {
            null
        };
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "root null material permitted despite native Outline dereference");
        renderer.enabled = false;
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 0, "disabled root null material bypassed Outline gate");
        renderer.sharedMaterials = Array.Empty<Material>();
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "empty root materials blocked valid child geometry");
        tool.components.Remove(renderer);
        check(ModEquipment.Discover(PrefabsDirectory.instance).Length == 1, "absent root renderer blocked valid child geometry");
    }

    static void NavigationDisplayName(Action<bool, string> check)
    {
        Reset();
        Provider("com.larsonlogistics.sailwind.navsuite", new KemyNavTools.TestPlugin());
        var tool = Tool(831, "BearingCompass");
        tool.transform.localScale = new Vector3(.3f, .3f, .3f);
        KemyNavTools.PreloadDirectoryPatch.compassPrefab = tool;
        var entries = ModEquipment.Discover(PrefabsDirectory.instance);
        check(entries.Single().DisplayName == "Bearing Compass", "Bearing Compass label not cleaned");
        check(entries.Single().Key == "mod:com.larsonlogistics.sailwind.navsuite:BearingCompass:ShipItem", "Bearing Compass label changed stable selection key");
    }

    // Dangerous Waters (DW_PREFAB_) and Swan (PEG_) prefab names are internal:
    // the item's own name is the label, and the two swivel guns stay apart.
    static void InternalPrefabNames(Action<bool, string> check)
    {
        foreach (var (id, prefab, name, label) in new[]
        {
            ("com.roy.dangerouswaters", "DW_PREFAB_GunSmasher", "Smasher (carronade)", "Smasher (carronade)"),
            ("com.roy.dangerouswaters", "DW_PREFAB_SwivelGun", "swivel gun", "Swivel gun"),
            ("com.roy.dangerouswaters", "DW_PREFAB_SwivelGunRail", "swivel gun (rail mount)", "Swivel gun (rail mount)"),
            ("com.swan.ship", "PEG_SixPounder", "6-pounder", "6-pounder"),
            ("test.tools", "PEG_SixPounder", "6-pounder", "6-pounder (PEG SixPounder)")
        })
        {
            Reset();
            Provider(id, new object());
            var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Named" + Guid.NewGuid()), AssemblyBuilderAccess.Run);
            var module = assembly.DefineDynamicModule("main");
            var type = module.DefineType("Named.Item", TypeAttributes.Public, typeof(ShipItem)).CreateType();
            BepInEx.Bootstrap.Chainloader.PluginInfos[id].Instance = Activator.CreateInstance(module.DefineType("Named.Plugin", TypeAttributes.Public).CreateType());
            Tool(830, prefab, TransactionCategory.furniture, type).GetComponent<ShipItem>().name = name;
            var entries = ModEquipment.Discover(PrefabsDirectory.instance);
            check(entries.Length == 1 && entries[0].DisplayName == label, "label for " + prefab + " from " + id + " is not " + label);
            check(entries.Length == 1 && entries[0].Key.Contains(prefab), "label cleanup changed the selection key for " + prefab);
        }
    }

    static void DynamicNativeDiscovery(Action<bool, string> check)
    {
        Reset();
        var bed = Tool(60, "60 bed A", TransactionCategory.furniture);
        bed.GetComponent<ShipItem>().big = true;
        var iron = Tool(21, "21 crate iron", TransactionCategory.otherItems);
        iron.AddComponent<Good>();
        var slice = Tool(342, "342 baguette slice", TransactionCategory.retailFood);
        var genericScroll = Tool(91, "91 scroll (generic)", TransactionCategory.otherItems);
        var briningJar = Tool(381, "381 brining jar small", TransactionCategory.toolsAndSupplies);
        var singleGoat = Tool(53, "53 goat cheese", TransactionCategory.retailFood);
        singleGoat.GetComponent<ShipItem>().name = "goat cheese";
        var crateGoat = Tool(8, "8 crate goat cheese (good)", TransactionCategory.retailFood, typeof(ShipItemCrate));
        crateGoat.GetComponent<ShipItem>().name = "goat cheese";
        GenericProvider();
        var modStove = Tool(810, "810 tiny cast iron stove", TransactionCategory.furniture);
        modStove.GetComponent<ShipItem>().name = "cast iron stove";
        modStove.GetComponent<ShipItem>().big = true;
        modStove.AddComponent(GenericComponent);

        var catalog = AdditionalEquipment.GetCatalog();
        var bedEntry = catalog.FirstOrDefault(e => e.Index == 60);
        var ironEntry = catalog.FirstOrDefault(e => e.Index == 21);
        var singleGoatEntry = catalog.FirstOrDefault(e => e.Index == 53);
        var crateGoatEntry = catalog.FirstOrDefault(e => e.Index == 8);
        var modStoveEntry = catalog.FirstOrDefault(e => e.Index == 810);
        check(bedEntry != null && !bedEntry.IsModded && bedEntry.Category == EquipmentCategory.Furniture, "dynamic vanilla furniture (bed) not discovered");
        check(ironEntry != null && !ironEntry.IsModded && ironEntry.Category == EquipmentCategory.Cargo, "dynamic vanilla trade cargo not discovered");
        check(!catalog.Any(e => e.Index == 342), "sliced food fragment admitted to catalog");
        check(!catalog.Any(e => e.Index == 91), "internal generic scroll admitted to catalog");
        check(!catalog.Any(e => e.Index == 381), "unusable brining jar admitted to catalog");
        check(singleGoatEntry != null && singleGoatEntry.DisplayName == "Goat cheese" && !singleGoatEntry.IsCrateOrBarrel, "single goat cheese name/crate flag wrong: " + singleGoatEntry?.DisplayName);
        check(crateGoatEntry != null && crateGoatEntry.DisplayName == "Crate of goat cheese" && crateGoatEntry.IsCrateOrBarrel, "crated goat cheese name/crate flag wrong: " + crateGoatEntry?.DisplayName);
        check(modStoveEntry != null && modStoveEntry.DisplayName == "Tiny cast iron stove" && modStoveEntry.IsBig, "redundant mod stove name or big flag wrong: " + modStoveEntry?.DisplayName);

        var random = AdditionalEquipment.RandomCatalog();
        check(random.Any(r => r.Key == bedEntry.Key), "furniture omitted from random catalog");
        check(!random.Any(r => r.Key == ironEntry.Key), "heavy trade cargo admitted to random catalog");
    }
}
