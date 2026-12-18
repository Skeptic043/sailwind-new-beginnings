from pathlib import Path
here = Path(__file__).resolve().parent
source = (here.parents[1] / 'src/StarterCargo.cs').read_text(encoding='utf-8')

def method(marker):
    start = source.index(marker)
    end = source.index('{', start) + 1
    depth = 1
    if '=>' in source[start:end]:
        return source[start:source.index(';', start) + 1]
    while depth:
        depth += (source[end] == '{') - (source[end] == '}')
        end += 1
    return source[start:end]
markers = [
    'private static Vector3 OarBaseGround(',
    'private static bool HasOarBaseSupport(',
    'private static Quaternion PlacementRotation(',
    '[HarmonyPatch(typeof(ShipItem), "DestroyItem")]',
    'private sealed class CargoMove',
    'private sealed class CrateColumn',
    'private sealed class CargoShape',
    'private static bool TryCargoBounds(',
    'private static bool TryStackBounds(',
    'private static float StackBaseArea(',
    'private static CrateColumn NewCrateColumn(',
    'private static void AddToColumn(',
    'private static bool TryStackCrate(',
    'private static bool OverlapsEmbarkVolume(',
    'private static Vector3 BestEffortGround(',
    'private static Bounds PlanningBounds(',
    'private static void ResetPackedDistance(',
    'private static void ParkRangeCheck(',
    'private static void ResetRangeCheck(',
    'private static void UnparkRemainingRangeChecks(',
    'private static bool TryPlaceAll(',
    'private static bool PlanAndPlaceAll(',
    'private static ShipItem[] PlaceBoatItems(',
    'private static Quaternion BoatLocalBaseRotation(',
    'private static bool TryChooseGround(',
    'private static bool TryChooseLooseGround(',
    'private static Vector3[] GroundDirections(',
    'private static IEnumerable<Vector3> CompactGroundSamples(',
    'private static bool NearerToFood(',
    'private static bool HasSupportFootprint(',
    'private static IEnumerator PlaceCapturedCore(',
    'private sealed class GroundSlot',
    'private static Vector3 PutBottomOnSurface(',
    'private static float FootprintRadius(',
    'private static bool IsSlotClear(',
    'private static bool HasCargoClearance(',
    'private static Bounds CargoClearanceBounds(',
    'private static bool IsInsideEmbarkVolume('
]
boat_source = (here.parents[1] / 'src/BoatCargoPlacement.cs').read_text(encoding='utf-8')
def extract_block(text, marker):
    start = text.index(marker)
    end = text.index('{', start) + 1
    depth = 1
    while depth:
        depth += (text[end] == '{') - (text[end] == '}')
        end += 1
    return text[start:end]
boat_types = [
    'internal sealed class BoatDeckCell',
    'internal sealed class BoatCargoItemSpec',
    'internal sealed class BoatCargoPlacementResult',
    'internal sealed class BoatCargoSlot',
    'internal sealed class BoatCargoPlanner',
]
boat_code = 'internal static partial class BoatCargoPlacement {\n' + extract_block(boat_source, 'internal static bool TryEmbarkAndPosition(') + '\n}\n'
boat_code += '\n'.join(extract_block(boat_source, m) for m in boat_types)
(here / 'Production.generated.cs').write_text('using System;using System.Collections;using System.Collections.Generic;using System.Linq;using HarmonyLib;using UnityEngine;namespace NewBeginnings {\n' + boat_code + '\ninternal static partial class StarterCargo {\n' + '\n'.join((method(x) for x in markers)) + '\n' + '\n'.join((source[source.index(x):source.index(';', source.index(x)) + 1] for x in ['private const int MaxColumnItems', 'private const float MaxColumnHeight', 'private const float ParkedDistanceTimerSeconds'])) + '\n}}', encoding='utf-8')
# The real empty-roster readiness rule, beside the fixture's permissive stub.
ready = method('private static bool NativeItemsReady(').replace('NativeItemsReady(', 'ProductionNativeItemsReady(', 1)
p = here / 'Production.generated.cs'
head = 'internal static partial class StarterCargo {\n'
p.write_text(p.read_text(encoding='utf-8').replace(head, head + ready + '\n', 1), encoding='utf-8')
print('Extracted actual cargo floor, footprint, spacing, solid and embark query methods')
