![New Beginnings icon](https://raw.githubusercontent.com/Skeptic043/sailwind-new-beginnings/main/icon.png)

# New Beginnings

New Beginnings adds full port and boat customization or randomization to your new game start. Choose both, randomize either, or roll the dice on everything. You can adjust your starting money, reputation, items/cargo, and ship setup before setting sail.

## Install

### Mod managers

Install New Beginnings through [Sailwind Mod Synchronizer](https://github.com/foxyv/SailwindModSynchronizer/releases/latest), r2modman or Thunderstore Mod Manager, then launch Sailwind through your manager. Dependencies are installed automatically.

### Manual installation

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in your Sailwind game folder, following its installation instructions.
2. Download and extract the [New Beginnings ZIP](https://github.com/Skeptic043/sailwind-new-beginnings/releases/latest). Copy its `BepInEx/plugins/NewBeginnings` folder into `BepInEx/plugins` in your Sailwind folder.
3. Launch Sailwind normally.

## How it works

![New Beginnings new-game menu](https://raw.githubusercontent.com/Skeptic043/sailwind-new-beginnings/main/assets/new-game-menu.jpg)

Choose a port and boat or randomize either or both, then press `Continue` to start a new game. The `Sailwind menu` button switches to Sailwind's new-game menu, while the `Scenarios` button takes you to the scenario selection screen. Use `New Beginnings` on Sailwind's menu or `Leave scenario` on a scenario start to return to New Beginnings' normal menu. The starting options menu allows you to adjust your starting money, reputation and items, among other options. The money menu allows you to multiply your starting cash, with overrides to set a specific amount of each currency. For reputation, you can select your starting region reputation level and/or set specific levels for each region. By default, starting supplies and chosen items spawn directly aboard your boat (hold first, then main deck), with smaller items packed into crates and any overflow placed ashore around you. Turn off `Spawn items on boat` in the `Spawn` tab to place all supplies ashore on port starts.

In the `Items & Cargo` tab, you can filter by category or search by name, and scroll through pages and sliders with the mouse wheel. `Random loadout` replaces your chosen equipment and standard supplies with random equipment rolled when the game starts, spending up to your set budget at each item's base shop value. A barrel of water, a crate of food and, unless the roll already included one, a compass for your region are always added on top. The roll gives only one compass, chronocompass or chronometer of each kind until everything else has been picked at least once. Items can be excluded from the roll or guaranteed with custom quantities in the list using the `List: Exclusions` / `List: Guaranteed` toggle.

When [Climate](https://github.com/bryon82/SailwindClimate), [Sail Damage](https://github.com/FluffyJesus/Sail-Damage), [FurstMate](https://github.com/Dixiecapt/FurstMate) or [Ship Shuffle](https://github.com/Skeptic043/ship-shuffle) is installed, a `Mods` tab appears in `Starting options` with optional `Climate starting season`, `Starting Sail Damage`, `Ship Shuffle` toggle and starting-pet settings. Choosing a Climate starting season advances the starting day to match.

Ports added by other mods are discovered automatically for spawning. When added ports are detected, `Mod ports` includes them in Random Port, or you can select one manually.

<details>
<summary>Spoilers: additional starting locations</summary>

Bone Isle, Chronos, Eleann Island and Saffron Island can be enabled in the `Spawn` tab. When enabled, they are available for manual selection and join `Small Islands` randomization. The `Boned` scenario starts on Bone Isle even when secret islands are disabled in normal settings.

</details>

## Scenarios

`Scenarios` in the new-game menu offers preset starts with their own rules. Pick one and press `Continue` to review its port, boat and starting options, then press `Continue` again to set sail. Any changes you make are kept for that scenario only, unless you turn on `ScenariosShareSetup` in the configuration, which makes scenarios use and change your normal setup so entering one keeps your current loadout. The scenario's own rules, such as starting at sea or on an island without a port, still apply either way.

- **Shipwrecked:** a random island without a port, with a badly damaged boat and a bucket to bail it.
- **Fisherman's Luck:** a small boat with a fishing rod, hooks, a barrel of water and a compass, but no food or money.
- **Poor Drunk:** an empty rum barrel, a bottle of water, a compass, no money and a fuzzy head.
- **Adrift:** out at sea, far from the nearest island, with a compass, water and a little food.
- **Drunk at Sea:** at sea within sight of land, very drunk, with a hold full of rum and a single barrel of water somewhere among it.
- **Boned:** a survival start with a small boat, one large bottle of water, one uncooked eel and no money.
- **Good Luck:** a completely random open-ocean start more than 3 degrees from any land.

## Profiles

`Profiles` in the new-game menu saves your whole setup under a name, including port and boat choices, exclusions, money, reputation, items and the `Spawn` and `Mods` tab options, so you can swap between something like a real loadout and a testing one. Type a name and press `Save` to keep your current setup, or select a saved profile and press `Load` to replace your current setup with it. Saving under an existing name and deleting a profile each ask for a second click. You can load a profile into a scenario to use its setup there, but profiles are only saved from your normal setup.

## Configuration

The new-game menu saves choices, exclusions and starting options in `BepInEx/config/com.skeptic043.sailwind.newbeginnings.cfg`, each scenario's settings in its own file under `BepInEx/config/com.skeptic043.sailwind.newbeginnings.scenarios`, and each profile in its own file under `BepInEx/config/com.skeptic043.sailwind.newbeginnings.profiles`. After launching once, you can also change settings in that file or in game using [BepInEx Configuration Manager](https://github.com/BepInEx/BepInEx.ConfigurationManager).

## Compatibility and limitations

For the `Items & Cargo` tab, New Beginnings discovers valid vanilla and mod items automatically, including larger items and furniture. It can find items from untested mods, but cannot guarantee automatic inclusion of every mod item. Equipment in the following mods is tested working and compatible:

- [SailwindClimate](https://github.com/bryon82/SailwindClimate)
- [Windicators](https://github.com/NANDbrew/Windicators)
- [Propeller](https://github.com/DogEggz01/Propeller)
- [Realistic-Skies](https://github.com/KingCam77/Realistic-Skies)
- [KemyNavigationTools](https://github.com/Kemylar/KemyNavigationTools)
- [Sailwind-Radio](https://github.com/Skeptic043/Sailwind-Radio)

Port and boat selection has been tested with [Scrambled Seas: NANDbrew Edition](https://github.com/NANDbrew/scrambled-seas), [Sailwind Difficulty](https://github.com/NANDbrew/SailwindDifficulty), and [SaveSlotsPlus](https://github.com/bryon82/SailwindSaveSlotsPlus). The following mods that add boats have also been tested with port and boat selection:

- [HMS Leopard](https://github.com/winterspices/HMSLeopard)
- Happy Bay Boat
- [Clipper](https://github.com/TheOriginOfAllEvil/Shattered-Seas-Expansion/releases/tag/b1.2.8)
- [Sh'ba](https://github.com/TheOriginOfAllEvil/Shroud-Small-Standalone)
- [Paraw](https://github.com/alesparise/FFLParaw-Sailwind-Mod)
- [Old Chronian](https://github.com/Aquilarts/OldChronian)
- [Dinghies](https://github.com/alesparise/Dinghies-Sailwind-Mod)
- [Age of Exploration](https://github.com/winterspices/AgeOfExploration)

Boats from other mods that aren't on this list are sorted into Small, Medium or Large by hull size when possible so they can come up in random boat selection. Any that can't be measured stay available for manual selection.

Each original vanilla port has been tested with at least one large boat, but this does not mean every hull fits every port, particularly HMS Leopard. Large ships can take a moment to settle, and some ports don't have enough room for them. Use `Island exclusions` to leave cramped ports out of random starts, exclude particular boats, or disable the Large size pool. Ports with limited room for large ship spawns include (but are not limited to):

- Sage Hills
- Mirage Mountain
- Aestra Abbey
- Old Ankh Town

HMS Leopard is especially large and can struggle at ports that work for other large ships. She has grounded at Neverdin on spawn in my testing and may be difficult to free there. She also ships without default sails. Because of this, on a new start with an unfitted Leopard, New Beginnings adds one stock medium lateen to its central main mast.

## Known issues

- HMS Leopard's starter sail can briefly flash fully deployed when unfurling, then return to its actual reefing position.

## Mod authors

New Beginnings finds added ports and boats automatically, and mods can optionally register extra details for them. [Describing a starting port](https://github.com/Skeptic043/sailwind-new-beginnings/blob/main/PORT_AUTHORS.md) covers preferred docks, berths, mooring pairs, shore locations and shipyards, and [Naming a boat](https://github.com/Skeptic043/sailwind-new-beginnings/blob/main/BOAT_AUTHORS.md) covers display names for added boats.

## AI Use

AI was used to write all of the code in this project. The original concept, design direction, testing, debugging, and release decisions are my own. If you prefer not to use mods developed with AI assistance, I understand and respect that choice.

## Links

[Report an issue](https://github.com/Skeptic043/sailwind-new-beginnings/issues) · [Source code](https://github.com/Skeptic043/sailwind-new-beginnings) · [Release notes](https://github.com/Skeptic043/sailwind-new-beginnings/blob/main/CHANGELOG.md) · [Build instructions](https://github.com/Skeptic043/sailwind-new-beginnings/blob/main/BUILDING.md) · [License](https://github.com/Skeptic043/sailwind-new-beginnings/blob/main/LICENSE) · [Support on Ko-fi](https://ko-fi.com/skeptic043) · skeptic043
