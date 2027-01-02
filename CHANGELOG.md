# Changelog

## 1.11.6

### New

- Added [Black Box](https://github.com/JohnGilb/SailwindBlackBox) integration
- Recognize [The Starling](https://github.com/Dixiecapt/The-Starling) by name in boat selection

### Fixed

- Returning from [Fluffy's Realistic Skies](https://github.com/FluffyJesus/Realistic-Skies)' `Lost at Sea` start to the normal New Beginnings menu now clears its menu overlay and restores `Continue`

## 1.11.5

### Fixed

- `Random Port` now only picks Pondering Peak when `Small Islands` is enabled (thanks Dixit on Discord)
- Page number now increases in the Virtual Crew submenu (thanks to Knights Who Say on discord)

## 1.11.4

### Fixed

- `Random Port` now only picks Pondering Peak when `Small Islands` is enabled (thanks Dixit on Discord)

## 1.11.3

### New

- `Escape` steps back through the New Beginnings menus to the main menu

### Fixed

- Cleaned up [Dangerous Waters](https://github.com/Dixiecapt/Dangerous-Waters) items names in `Items & Cargo`
- The [Swan](https://github.com/Regnion/Swan-class_Sloop-of-War)'s 6-pounder, carronade and 6 lb shot now appear in `Items & Cargo` (thanks Knights Who Say on Discord)

## 1.11.0

### New

- Slide-in animations to match the main menu

### Fixed

- Starter crates no longer end up in the [Swan](https://github.com/Regnion/Swan-class_Sloop-of-War)'s sealed lower hold under the berth deck
- The [Swan](https://github.com/Regnion/Swan-class_Sloop-of-War) no longer slips back to Aestra Abbey at the start of a new game
- Clicking a save slot after choosing `New Game` no longer flashes black behind the New Beginnings menu

## 1.10.6

### Changed

- Crew you add to the [Virtual Crew](https://github.com/JohnGilb/SailwindVirtualCrew) roster now appear aboard your starting boat without waiting for their first job

### Fixed

- Pressing the pickup key (`F` by default) while typing a crew name no longer selects the whole name or activates the button under your cursor
- If an item can't be placed aboard your starting boat, it now spawns ashore along with anything stacked on top of it

## 1.10.4

### New

- `Virtual Crew` roster creator in the `Mods` tab when [Virtual Crew](https://github.com/JohnGilb/SailwindVirtualCrew) is installed
- Gave [San Juan](https://github.com/FluffyJesus/San_Juan) and Cagafuego from [Age of Exploration](https://github.com/winterspices/AgeOfExploration) names until mod authors add their own

### Fixed

- Offshore-held starting boats no longer drift away after exiting the free starting shipyard
- Starter supply tweaks to fix on boat supplies sometimes not spawning below decks when ample room is available

## 1.10.0

### New

- Added `Profiles` which let you save and switch between premade loadouts. Profiles also save your [Sailwind Difficulty](https://github.com/NANDbrew/SailwindDifficulty) and [Scrambled Seas](https://github.com/NANDbrew/scrambled-seas) settings

### Changed

- Scenarios now share settings with the normal menu. Previously, scenarios had their own saved settings.

### Fixed

- Pressing `Exit shipyard` while your boat is still moving into the free starting shipyard no longer leaves you stuck there
- The free starting shipyard waits until you unpause before opening
- Leaving the free starting shipyard with [RadFixes](https://github.com/bryon82/SailwindRadFixes) installed no longer keeps your boat immune to impact damage
- Starter supplies no longer flood the log while the shipyard is open or trigger a warning when you start without supplies

## 1.9.1

### New

- Optional `Free starting shipyard` toggle on the `Spawn` tab to customize your starting boat once for free right after spawning, using the nearest shipyard's sails and colors

## 1.8.7

### New

- Added support for spawns with the Galleon or at the island Huelva from [Age of Exploration](https://github.com/winterspices/AgeOfExploration)
- `Ship Shuffle` toggle in the `Mods` tab when [Ship Shuffle](https://github.com/Skeptic043/ship-shuffle) is installed (thanks hydro on Discord for the suggestion)

### Fixed

- Mod-added island ports now resolve dry dock placement for the player and starter supplies instead of falling back to the water recovery marker

## 1.8.2

### Fixed

- On Sailwind 1.0, the menu no longer keeps turning after starting a new game

## 1.8.1

### Changed

- `Barrel of water` now appears in both `Food` and `Cargo`
- Stoves and smokers moved from `Decor` to `Food`
- Sun and rain totems moved from `Decor` to `Tools`
- Trade-good tobacco crates and `Coffee (trade good)` moved to `Cargo`, and cleaned up duplicate labels on tobacco crates and `Coffee box`
- Increased the text size on the `Items & Cargo` tab button

### Fixed

- On-boat item placement no longer puts items into unreachable voids or sealed wall spaces on the Brig and other boats

## 1.8.0

### New

- `Spawn items on boat` option in the `Spawn` tab (on by default) to stow starter supplies and chosen items directly aboard the starting boat, filling holds first and placing any overflow ashore around you
- Dynamic discovery of all valid vanilla and mod items in the renamed `Items & Cargo` menu (previously `Equipment`), including furniture, trade cargo and larger items
- Category filter tabs (`All`, `Tools`, `Food`, `Decor`, `Cargo`, `Mod S`, `Mod L`, `Chosen`) and live search bar in `Items & Cargo`
- Mouse scroll-wheel paging across menus and scroll-wheel support on sliders
- `Good Luck` scenario in `Scenarios`: completely random open-ocean start more than 3 degrees from any land

### Changed

- Renamed `Equipment` to `Items & Cargo`
- Moved the `Standard supplies` and `Random loadout` buttons in `Items & Cargo` beside `Done`
- Cleaned up vanilla and mod item names in the list
- At-sea starts now use the walk-collider deck and hold packer to place items and drop overflow items into the water around the boat

### Fixed

- At-sea starts on hulls like the Jong and [Sh'ba](https://github.com/TheOriginOfAllEvil/Shroud-Small-Standalone) now embark the player directly on deck instead of dropping them into the water

## 1.7.4

### Fixed

- Starting boat no longer spawns inside [San Juan](https://github.com/FluffyJesus/San_Juan) at Al'Nilem or the [Age of Exploration](https://github.com/winterspices/AgeOfExploration) Asturias at Eastwind

## 1.7.2

### Added

- `Uncooked eel` in the `Equipment` menu
- Guaranteed items with custom quantities for `Random loadout` (toggle between `List: Exclusions` and `List: Guaranteed` in the `Equipment` tab)
- `Mods` tab in `Starting options` when [Climate](https://github.com/bryon82/SailwindClimate), [Sail Damage](https://github.com/FluffyJesus/Sail-Damage) or [FurstMate](https://github.com/Dixiecapt/FurstMate) is installed
- Optional `Climate starting season` selector for [Climate](https://github.com/bryon82/SailwindClimate), advancing the starting day to match (credit to hydro on Discord for the suggestion)
- Optional `Starting Sail Damage` setting (Off, 25%, 50% or 75%) for [Sail Damage](https://github.com/FluffyJesus/Sail-Damage), with `Shipwrecked` defaulting to 50% (credit to HerpDerp on Discord for the suggestion)
- Optional starting pets (`Shepherd`, `Cat`, `Booby`) for [FurstMate](https://github.com/Dixiecapt/FurstMate) (credit to HerpDerp on Discord for the suggestion)
- Large speakers and woofers from [Sailwind-Radio](https://github.com/Skeptic043/Sailwind-Radio) in the `Equipment` menu
- `Boned` scenario in `Scenarios`: survival start with a small boat, one large bottle of water, one uncooked eel and no money

### Fixed

- Selected and random-loadout maps now pack into starter crates instead of spawning loose on the ground

## 1.6.4

### Added

- `Scenarios` in the new-game menu with five preset starts: Shipwrecked, Fisherman's Luck, Poor Drunk, Adrift and Drunk at Sea (Shipwrecked scenario credit to hydro on Discord, Adrift scenario credit to @DogEggz01 and @FluffyJesus)
- Each scenario has individual customization settings
- `Random loadout` in the `Equipment` tab to roll random equipment within a selected budget
- `No shipyard ports` option in the `Spawn` tab
- `Clear exclusions` button in the island and boat exclusion lists
- `Sailwind menu` and `New Beginnings` buttons to switch between Sailwind's normal new-game menu and New Beginnings menu
- Isle of Clear Mind and Lion's Fang as starting locations in the small islands
- Pondering Peak as a starting location in the Emerald Archipelago (how did I miss this one for so long...?)

### Changed

- Oracle Island is now in the `Small Islands` pool (Small islands won the poll on Discord about where Oracle belongs)

### Fixed

- Starter supplies that do not fit near the player now stack rather than spreading out one crate at a time

### Known Issues

- Scenario spawns at sea with the Jong are known to spawn the player underwater. Practice your swimming :)

## 1.5.11

### Added

- Oracle Island as a starting location in Aestrin
- Small and large bottles were added to the equipment menu, with options to spawn empty or full of water
- `ReplaceNewGameMenu` config option to use Sailwind's regular new-game menu

### Fixed

- More mod items should be automatically detected for use in the equipment menu

## 1.5.9

### Changed

- New Beginnings no longer checks winches every frame for an entire session

## Changed

- Stopped checking every winch on every frame for the whole session, which was only needed for a few seconds after a Leopard start

## 1.5.8

### Added

<details>
<summary>Spoiler: new starting location</summary>

- Bone Isle joins the secret islands pool, enabled in the config

</details>

### Fixed

- Starter items from New Beginnings can hang on hooks again with HooksHangMore
- The Age of Exploration Asturias now shows its proper name

<details>
<summary>Spoiler: renamed starting location</summary>

- Pirate Island now uses its proper name, Eleann Island

</details>

## 1.5.3

### Fixed

- Starter equipment crates no longer fly away when opened

## 1.5.1

### Added

- Automatic starting-location discovery for mod ports
- A `Mod ports` checkbox as one of the options for Random Port pool checkboxes when mod locations are detected
- A `Use shipyard berth` option that starts the game with the selected boat at the port's shipyard berth. It applies to manual and random starts and is disabled by default
- A `Spawn` tab in Starting options menu that contains boat/island exclusions, shipyard settings and a Secret islands toggle. Existing settings carry over
- Fort Juniper is an added starting location when [Old Chronian](https://github.com/Aquilarts/OldChronian) is installed. Fort Juniper also qualifies for Shipyard ports only spawning
- Bottleneck Isle is an added starting location when [Better Ports](https://github.com/winterspices/BetterPorts) is installed
- Boat authors can register the player-facing name used in the boat selector and exclusion list using the new [boat author API](BOAT_AUTHORS.md)
- Port authors can supply optional dock, berth, shore, mooring and shipyard details for an automatically discovered native port using the new [port author API](PORT_AUTHORS.md)

<details>
<summary>Spoilers: additional starting locations</summary>

- Chronos is now included in Small Islands randomization if enabled, and can be enabled or disabled in the new `Spawn` tab
- Pirate Island and Saffron Island are now optional Small Islands starts when enabled in the `Spawn` tab
- Pirate Island uses one of its existing docks for Small boats when they can moor there. Larger boats that don't fit well at the dock wait offshore until the player boards them (make sure to drop the anchor when you board to prevent the ship floating away)
- At Saffron, the player and supplies start on dry land near the water while the boat waits offshore until the player boards (make sure to drop the anchor when you board to prevent the ship floating away)

</details>

### Changed

- Shipyard ports only uses detected shipyards instead of a fixed list of vanilla ports
- Exclusions and shipyard settings can be edited from the new Spawn tab without enabling random selection first. Port controls, Spawn labels and menu messages have also been rearranged for readability
- Starting supplies favor the space nearest the player and suitable crates can begin in short stacks up to 3 items high
- Starting mooring lines receive up to one metre of extra slack on every boat (down from 3)
- Siren Song can now be used with any boat

## 1.2.3

### Added

- The [Santa Maria](https://github.com/winterspices/AgeOfExploration) is now recognized as a medium boat

### Changed

- Boats from mods that New Beginnings doesn't already know are now sorted into Small, Medium or Large by hull size when possible, so they join the matching Random Boat pool and the exclusion list instead of being manual selection only
- [FFL Paraw](https://github.com/alesparise/FFLParaw-Sailwind-Mod) is now labeled Paraw in the boat selector and exclusion list

### Fixed

- The log no longer shows a false "catalog has no usable start" warning at every launch
- Changes made in [Configuration Manager](https://github.com/BepInEx/BepInEx.ConfigurationManager) now apply while the game is running instead of being overwritten by the new-game menu

## 1.2.2

### Added

- A Shipyard ports only option for Random Port. It limits starts to Gold Rock City, Dragon Cliffs, Fort Aestrin and Kicia Bay within the checked regions

### Changed

- The Baghlah is now labeled Baghlah (Bigbuq) in the boat selector and exclusion list

### Fixed

- Normal regional starter maps now pack into supply crates instead of being left on the ground

## 1.2.1

### Changed

- Boats starting at their original port now keep their existing berth, moorings and anchor when available instead of being moved to the port's recovery location. This change includes mod boats that use the game's native mooring setup

### Fixed

- Fixed fishing rods selected as starting equipment failing to cast

## 1.2.0

### Added

- A Standard supplies toggle in the equipment menu
- Box of wall hooks, Box of salmon, Box of oranges, Barrel of water, Barrel of rum and Single cheese in the equipment menu. Each box of wall hooks contains 12 hooks for hanging items on walls

### Changed

- Replaced equipment checkboxes with quantity controls
- Replaced the single lantern candle with Box of candles
- Adjusted the equipment menu spacing to keep labels and controls separate while retaining ten items per page

### Fixed

- Restored missing [Kemy Navigation Tools](https://github.com/Kemylar/KemyNavigationTools) items in the equipment menu
- Addressed a crate-allocation error that could prevent selected equipment from being placed

### Known issues

- Large starting loadouts can cause the game to hitch and take longer to place. Small ports may not have enough clear ground for all your crates and barrels, so supplies may fail to appear. Try fewer items or a larger port if this happens

## 1.1.0

### Added

Starting Options:

- A starting-money multiplier from 0x to 100x, with optional custom amounts for each of the four currencies
- A starting-region reputation slider and separate overrides for all three regions
- A paged equipment checklist that adds one of each selected item alongside your normal supplies
- Automatic discovery of eligible small mod equipment items

### Changed

- Eligible starting supplies and selected equipment are packed into crates beside the player

## 1.0.1

### Changed

- Moved Continue and Back slightly lower when Save Slots Plus is installed to leave more room for its save-name field
- Added startup error handling to keep unexpected compatibility failures from leaving the new-game menu blocked

### Fixed

- Fixed an error that prevented starting a new game on Sailwind’s stable branch
- Fixed incompatibility with [Save Slots Plus](https://github.com/bryon82/SailwindSaveSlotsPlus)
- Improved handling of incompatible boat entries so other valid starts remain available

## 1.0.0

New Beginnings adds port and boat selection to Sailwind's new-game menu. Choose both, randomize either one, or roll the dice on both.

### Added

- Independent Random Port and Random Boat options, with regional port pools and boat size filters
- Separate island and boat exclusion lists that let you prevent starting with specific boats or at certain ports
- Starter supplies placed near the player, with the selected region and [difficulty](https://github.com/NANDbrew/SailwindDifficulty) reflected in the supplies you receive
- Extra mooring slack and clearance for larger ships at spawn to avoid issues, followed by one hull repair after the boat settles
- A stock medium lateen starter sail for an unfitted [HMS Leopard](https://github.com/winterspices/HMSLeopard)

### Known issues

- HMS Leopard's attached lateen starter sail can briefly flash fully deployed when unfurling before returning to its actual state
