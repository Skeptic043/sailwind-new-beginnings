using System;
using System.Collections.Generic;

namespace NewBeginnings
{
    // Where a scenario puts the boat: at the chosen location as usual, or out
    // at sea from that location's island, near land, far from it, or anywhere
    // in the open ocean more than 3 degrees from any land.
    internal enum ScenarioPlace { Port, NearLand, FarAtSea, OpenOcean }

    internal sealed class Scenario
    {
        internal string Id, Name, Description;
        internal ScenarioPlace Place;
        // Hull damage set once after the start settles; zero keeps the normal one-time repair.
        internal float HullDamage;
        // Default sail damage percentage when Sail Damage is installed and the player leaves it at Off/None.
        internal int DefaultSailDamage;
        // Drunkenness set once when play begins; zero leaves it alone.
        internal float Alcohol;
        internal bool RegionalCompass;
        // Random Port chooses only islands without a port.
        internal bool Portless;
        // Fill the free deck space with rum barrels (at-sea starts only).
        internal bool FillWithRum;
        // Allow Bone Isle even when the player has secret islands off in main settings.
        internal bool AllowBoneIsle;
        internal readonly Dictionary<string, int> Guaranteed = new Dictionary<string, int>(StringComparer.Ordinal);
        internal bool SmallBoat, NoMoney, StandardSupplies;
        internal bool AtSea => Place != ScenarioPlace.Port;

        internal string SetupNotice => "Temporary: port, boat, supplies" +
            (Portless ? ", port filters" : "") + (SmallBoat ? ", boat sizes" : "") +
            (NoMoney ? ", cash amounts" : "") + ". Other settings are shared.";

        internal void Defaults(SelectionSettings selection, StartingOptionsSettings options)
        {
            selection.RandomPort = !AllowBoneIsle;
            if (AllowBoneIsle) selection.DestinationKey = KnownSites.BoneIsleKey;
            if (Portless)
            {
                selection.NoShipyardPorts = true;
                selection.PortPools.UnionWith(new[] { PortPool.AlAnkh, PortPool.Emerald, PortPool.Aestrin,
                    PortPool.FireFishLagoon, PortPool.SmallIslands });
            }
            selection.RandomBoat = true;
            if (SmallBoat)
            {
                selection.BoatSizes.Clear();
                selection.BoatSizes.Add(BoatSize.Small);
            }
            if (NoMoney)
                for (var i = 0; i < options.CurrencyOverrides.Length; i++) options.CurrencyOverrides[i] = 0;

            options.RandomLoadout = false;
            options.StandardSupplies = StandardSupplies;
            options.EquipmentQuantities.Clear();
            foreach (var item in Supplies) options.EquipmentQuantities[item.Key] = item.Value;
        }

        internal readonly Dictionary<string, int> Supplies = new Dictionary<string, int>(StringComparer.Ordinal);
    }

    internal static class Scenarios
    {
        internal static readonly Scenario[] All =
        {
            new Scenario
            {
                Id = "shipwrecked", Name = "Shipwrecked",
                Description = "Stranded on an island without a port. Your boat is badly damaged, but you have a bucket.",
                HullDamage = .8f, DefaultSailDamage = 50, Portless = true, StandardSupplies = true, Guaranteed = { { StartLoadout.BucketKey, 1 } }
            },
            new Scenario
            {
                Id = "fishermans-luck", Name = "Fisherman's Luck",
                Description = "A small boat, a rod and hooks, a barrel of water and a compass. No food and no money.",
                RegionalCompass = true,
                Guaranteed = { { StartLoadout.WaterBarrelKey, 1 }, { StartLoadout.FishingRodKey, 1 }, { StartLoadout.FishingHooksKey, 1 } },
                SmallBoat = true, NoMoney = true
            },
            new Scenario
            {
                Id = "poor-drunk", Name = "Poor Drunk",
                Description = "Your last coin went on rum. An empty rum barrel, a bottle of water, a compass and a fuzzy head.",
                RegionalCompass = true, Alcohol = 50f,
                Guaranteed = { { AdditionalEquipment.EmptyRumBarrelKey, 1 }, { AdditionalEquipment.LargeWaterBottleKey, 1 } },
                NoMoney = true
            },
            new Scenario
            {
                Id = "lost-at-sea", Name = "Adrift",
                Description = "Adrift at sea with a compass and a few supplies.",
                Place = ScenarioPlace.FarAtSea, RegionalCompass = true,
                Supplies = { { StartLoadout.WaterBarrelKey, 1 }, { StartLoadout.SalmonKey, 1 }, { StartLoadout.OrangesKey, 1 } }
            },
            new Scenario
            {
                Id = "drunk-and-lost", Name = "Drunk at Sea",
                Description = "At sea within sight of land, already drunk, with a hold full of rum and one barrel of water lost somewhere among it.",
                Place = ScenarioPlace.NearLand, Alcohol = 80f, FillWithRum = true,
                Guaranteed = { { StartLoadout.WaterBarrelKey, 1 } }
            },
            new Scenario
            {
                Id = "boned", Name = "Boned",
                Description = "Stranded on Bone Isle with a small boat, one bottle of water, one uncooked eel and no money.",
                AllowBoneIsle = true,
                Guaranteed = { { AdditionalEquipment.LargeWaterBottleKey, 1 }, { StartLoadout.EelKey, 1 } },
                SmallBoat = true, NoMoney = true
            },
            new Scenario
            {
                Id = "good-luck", Name = "Good Luck",
                Description = "Completely random spawn in the open ocean, more than 3 degrees from any land.",
                Place = ScenarioPlace.OpenOcean, RegionalCompass = true,
                Supplies = { { StartLoadout.WaterBarrelKey, 1 }, { StartLoadout.SalmonKey, 1 } }
            },
        };
    }
}
