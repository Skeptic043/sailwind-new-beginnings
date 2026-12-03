using System;
using System.Linq;
using NewBeginnings;
using UnityEngine;

static class EquipmentStateChecks
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (var packed in new[] { true, false })
        {
            var start = EquipmentChecks.Setup(crateUi: packed);
            var native = new GameObject("native fishing rod").AddComponent<ShipItemFishingRod>();
            native.gameObject.AddComponent<SaveablePrefab>();
            native.transform.SetParent(start.StarterSet.transform, true);
            var selection = AdditionalEquipment.GetCatalog().Single(entry => entry.Index == 95);
            start.Options.EquipmentQuantities[selection.Key] = 2;
            check(AdditionalEquipment.Append(start, EquipmentChecks.Children(start)), "fishing rod append failed");
            var extras = EquipmentChecks.Children(start).OfType<ShipItemFishingRod>().Where(AdditionalEquipment.IsExtra).ToArray();
            AdditionalEquipment.CompleteLoosePurchases();
            check(extras.All(rod => rod.purchaseCalls == 0), "purchase called before native ownership");
            EquipmentChecks.NativeInitialize(start);
            GameState.currentlyLoading = true;
            AdditionalEquipment.CompleteLoosePurchases();
            check(extras.All(rod => rod.purchaseCalls == 0), "loose purchase ran while loading");
            GameState.currentlyLoading = false;
            check(AdditionalEquipment.TryPack(start, _ => { }, out _), "fishing rod packing stalled");
            AdditionalEquipment.CompleteLoosePurchases();
            AdditionalEquipment.CompleteLoosePurchases();
            AdditionalEquipment.TryPack(start, _ => { }, out _);
            check(extras.Length == 2 && extras.All(rod => rod.purchaseCalls == 1), "extra rod purchase not completed exactly once");
            check(native.purchaseCalls == 0, "native rod received extra-equipment purchase callback");
            check(extras.All(rod => AdditionalEquipment.IsPacked(rod) == packed), "rod did not follow packing capability");
            AdditionalEquipment.Reset();
            AdditionalEquipment.CompleteLoosePurchases();
            check(extras.All(rod => rod.purchaseCalls == 1), "released rod received another purchase callback");
        }

        PackingFailurePreservesNativeMembership(check);
        ResetAllowsNewStart(check);
        CatalogNamingAndCategoryChecks(check);
    }

    static void CatalogNamingAndCategoryChecks(Action<bool, string> check)
    {
        EquipmentChecks.Setup();
        var directory = PrefabsDirectory.instance.directory;
        GameObject AddPrefab<T>(int index, string prefabName, string itemName, TransactionCategory category, bool isGood = false)
            where T : ShipItem, new()
        {
            var go = new GameObject(prefabName);
            var item = go.AddComponent<T>();
            item.name = itemName;
            item.category = category;
            var save = go.AddComponent<SaveablePrefab>();
            save.prefabIndex = index;
            go.AddComponent<Rigidbody>();
            go.AddComponent<Collider>();
            go.AddComponent<MeshFilter>().sharedMesh = new Mesh();
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { new Material { shader = new Shader() } };
            if (isGood) go.AddComponent<Good>();
            directory[index] = go;
            return go;
        }

        AddPrefab<ShipItemStove>(105, "105 stove_small_M", "stove", TransactionCategory.furniture);
        AddPrefab<ShipItemStove>(377, "377 smoking rack A", "smoker", TransactionCategory.furniture);
        AddPrefab<ShipItemTotem>(163, "163 totem sun", "sun totem", TransactionCategory.otherItems);
        AddPrefab<ShipItemTotem>(164, "164 totem rain", "rain totem", TransactionCategory.otherItems);
        AddPrefab<ShipItem>(232, "232 (62) coffee", "coffee", TransactionCategory.otherItems, isGood: true);
        AddPrefab<ShipItemTea>(373, "373 coffee box", "coffee", TransactionCategory.otherItems);
        AddPrefab<ShipItemCrate>(211, "211 (41) tobacco blue (big)", "blue tobacco", TransactionCategory.otherItems, isGood: true);
        AddPrefab<ShipItemCrate>(319, "319 crate of tobacco blue", "blue tobacco", TransactionCategory.otherItems);

        var catalog = AdditionalEquipment.GetCatalog();

        var water = catalog.Single(e => e.Index == 10);
        check(water.Category == EquipmentCategory.Supplies && water.AlsoInCargo, "barrel of water must be in both Food (Supplies) and Cargo");

        var stove = catalog.Single(e => e.Index == 105);
        check(stove.Category == EquipmentCategory.Supplies, "stove must be in Food (Supplies)");

        var smoker = catalog.Single(e => e.Index == 377);
        check(smoker.Category == EquipmentCategory.Supplies, "smoker must be in Food (Supplies)");

        var sunTotem = catalog.Single(e => e.Index == 163);
        var rainTotem = catalog.Single(e => e.Index == 164);
        check(sunTotem.Category == EquipmentCategory.Tools && rainTotem.Category == EquipmentCategory.Tools, "sun and rain totems must be in Tools");

        var coffeeTrade = catalog.Single(e => e.Index == 232);
        check(coffeeTrade.DisplayName == "Coffee (trade good)" && coffeeTrade.Category == EquipmentCategory.Cargo,
            $"unexpected coffee trade good entry: {coffeeTrade.DisplayName} ({coffeeTrade.Category})");

        var coffeeBox = catalog.Single(e => e.Index == 373);
        check(coffeeBox.DisplayName == "Coffee box" && coffeeBox.Category == EquipmentCategory.Supplies,
            $"unexpected coffee box entry: {coffeeBox.DisplayName} ({coffeeBox.Category})");

        var tobaccoTrade = catalog.Single(e => e.Index == 211);
        check(tobaccoTrade.DisplayName == "Crate of blue tobacco (trade good)" && tobaccoTrade.Category == EquipmentCategory.Cargo,
            $"unexpected tobacco trade good entry: {tobaccoTrade.DisplayName} ({tobaccoTrade.Category})");

        var tobaccoCrate = catalog.Single(e => e.Index == 319);
        check(tobaccoCrate.DisplayName == "Crate of blue tobacco" && tobaccoCrate.Category == EquipmentCategory.Supplies,
            $"unexpected tobacco crate entry: {tobaccoCrate.DisplayName} ({tobaccoCrate.Category})");
    }

    static void PackingFailurePreservesNativeMembership(Action<bool, string> check)
    {
        foreach (var afterMembership in new[] { false, true })
        {
            var start = EquipmentChecks.Setup();
            var selection = AdditionalEquipment.GetCatalog().Single(entry => entry.Key == "native:40:40 empty bottle");
            start.Options.EquipmentQuantities[selection.Key] = 3;
            check(AdditionalEquipment.Append(start, EquipmentChecks.Children(start)), "failure fixture append failed");
            EquipmentChecks.NativeInitialize(start);
            var items = EquipmentChecks.Children(start).ToArray();
            var carrier = items.Single(AdditionalEquipment.IsCarrier);
            var inventory = carrier.GetComponent<CrateInventory>();
            CrateInventory.failOnInsertCall = 2;
            CrateInventory.failAfterInsert = afterMembership;
            check(!AdditionalEquipment.TryPack(start, _ => { }, out _), "injected insertion failure succeeded");
            var contents = inventory.containedItems.ToArray();
            check(contents.Length == (afterMembership ? 2 : 1), "partial native insertion was rolled back or lost");
            check(contents.All(item => EquipmentChecks.InventoryContains(item, new[] { carrier })), "partial insertion lost saved native membership");
            check(items.All(item => !item.destroyed && !item.gameObject.destroyed), "insertion failure destroyed legitimate supplies");
            CrateInventory.failOnInsertCall = 0;
            check(!AdditionalEquipment.TryPack(start, _ => { }, out _) && CrateInventory.insertCalls == 2, "uncertain insertion retried");
            check(inventory.containedItems.SequenceEqual(contents), "retry duplicated or removed native contents");
            AdditionalEquipment.Reset();
            check(inventory.containedItems.SequenceEqual(contents), "reset removed partial native contents");
        }
    }

    static void ResetAllowsNewStart(Action<bool, string> check)
    {
        var previous = EquipmentChecks.Setup();
        var selection = AdditionalEquipment.GetCatalog().Single(entry => entry.Index == 95);
        previous.Options.EquipmentQuantities[selection.Key] = 1;
        AdditionalEquipment.Append(previous, EquipmentChecks.Children(previous));
        EquipmentChecks.NativeInitialize(previous);
        AdditionalEquipment.TryPack(previous, _ => { }, out _);
        var previousItems = EquipmentChecks.Children(previous).ToArray();
        var previousInventory = previousItems.Single(AdditionalEquipment.IsCarrier).GetComponent<CrateInventory>();
        var contents = previousInventory.containedItems.ToArray();
        AdditionalEquipment.Reset();
        var next = new ResolvedStart
        {
            StarterSet = new GameObject("next starter").AddComponent<StarterSet>(),
            Options = new StartingOptionsSettings()
        };
        next.Options.EquipmentQuantities[selection.Key] = 1;
        check(AdditionalEquipment.Append(next, Array.Empty<ShipItem>()), "next start could not append after reset");
        EquipmentChecks.NativeInitialize(next);
        check(AdditionalEquipment.TryPack(next, _ => { }, out _), "next start retained prior completion or failure state");
        var nextItems = EquipmentChecks.Children(next).ToArray();
        var nextRod = nextItems.OfType<ShipItemFishingRod>().Single();
        check(nextRod.purchaseCalls == 1 && EquipmentChecks.InventoryContains(nextRod, nextItems.Where(AdditionalEquipment.IsCarrier)), "next start did not initialize its own equipment");
        check(previousItems.All(item => !AdditionalEquipment.IsAdditional(item) && !AdditionalEquipment.IsPacked(item)), "previous start ownership leaked");
        check(previousInventory.containedItems.SequenceEqual(contents), "next start changed previous native inventory");
    }
}
