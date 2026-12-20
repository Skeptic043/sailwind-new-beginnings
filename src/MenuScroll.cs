using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace NewBeginnings
{
    // Builds per-menu parchment/scroll backgrounds from Sailwind's existing
    // StartMenu meshes so each sliding menu moves its own scroll with its text.
    internal static class MenuScroll
    {
        internal enum Variant
        {
            Parchment,    // choose island UI/bg (notification_UI)
            OpenScroll,   // start UI/bg (scroll_open)
            MissionSheet  // settings UI/_panel mid/bg (mission_list_UI_bg)
        }

        private static readonly FieldInfo StartUiField = AccessTools.Field(typeof(StartMenu), "startUI");
        private static readonly FieldInfo SettingsUiField = AccessTools.Field(typeof(StartMenu), "settingsUI");
        private static readonly FieldInfo ChoiceUiField = AccessTools.Field(typeof(StartMenu), "chooseIslandUI");

        internal static GameObject Create(StartMenu menu, Transform parent, string name, Variant variant,
            float centerX, float centerY, float width, float height, float textDepth, float frontSign)
        {
            var donor = FindDonor(menu, variant) ?? FindDonor(menu, Variant.Parchment);
            if (donor == null) return null;
            var donorFilter = donor.GetComponent<MeshFilter>();
            var donorRenderer = donor.GetComponent<MeshRenderer>();
            if (donorFilter == null || donorFilter.sharedMesh == null || donorRenderer == null) return null;

            var mesh = donorFilter.sharedMesh;
            var go = new GameObject("New Beginnings " + name);
            go.layer = donor.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();

            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = donorRenderer.sharedMaterials;
            renderer.shadowCastingMode = donorRenderer.shadowCastingMode;
            renderer.receiveShadows = donorRenderer.receiveShadows;
            renderer.lightProbeUsage = donorRenderer.lightProbeUsage;
            renderer.reflectionProbeUsage = donorRenderer.reflectionProbeUsage;

            var rot = donor.localRotation;
            go.transform.localRotation = rot;

            // Map each parent screen axis (X=width, Y=height, Z=depth) to whichever
            // local mesh axis aligns with it after the donor's rotation.
            var size = mesh.bounds.size;
            var scale = donor.localScale;
            var widthAxis = BestLocalAxis(rot, Vector3.right);
            var heightAxis = BestLocalAxis(rot, Vector3.up);
            var depthAxis = BestLocalAxis(rot, Vector3.forward);
            SetAxisScale(ref scale, widthAxis, size, width);
            SetAxisScale(ref scale, heightAxis, size, height);
            go.transform.localScale = scale;

            var rotatedCenter = rot * Vector3.Scale(mesh.bounds.center, scale);
            var depthHalf = 0.5f * Mathf.Abs(GetAxis(size, depthAxis) * GetAxis(scale, depthAxis));
            // Keep the entire scroll mesh strictly behind the text/button plane
            // and clear of Save Slots Plus's save-name scroll.
            var z = textDepth - frontSign * (depthHalf + 0.22f) - rotatedCenter.z;
            go.transform.localPosition = new Vector3(centerX - rotatedCenter.x, centerY - rotatedCenter.y, z);
            return go;
        }

        private static Transform FindDonor(StartMenu menu, Variant variant)
        {
            if (menu == null) return null;
            switch (variant)
            {
                case Variant.OpenScroll:
                    return (StartUiField?.GetValue(menu) as GameObject)?.transform.Find("bg");
                case Variant.MissionSheet:
                    return (SettingsUiField?.GetValue(menu) as GameObject)?.transform.Find("_panel mid/bg");
                default:
                    return (ChoiceUiField?.GetValue(menu) as GameObject)?.transform.Find("bg");
            }
        }

        private static int BestLocalAxis(Quaternion rot, Vector3 target)
        {
            var ax = Mathf.Abs(Vector3.Dot(rot * Vector3.right, target));
            var ay = Mathf.Abs(Vector3.Dot(rot * Vector3.up, target));
            var az = Mathf.Abs(Vector3.Dot(rot * Vector3.forward, target));
            if (ax >= ay && ax >= az) return 0;
            if (ay >= az) return 1;
            return 2;
        }

        private static float GetAxis(Vector3 v, int axis) => axis == 0 ? v.x : axis == 1 ? v.y : v.z;

        private static void SetAxisScale(ref Vector3 scale, int axis, Vector3 size, float target)
        {
            var extent = Mathf.Abs(GetAxis(size, axis));
            if (extent < 0.0001f) return;
            var value = target / extent;
            if (axis == 0) scale.x = scale.x < 0f ? -value : value;
            else if (axis == 1) scale.y = scale.y < 0f ? -value : value;
            else scale.z = scale.z < 0f ? -value : value;
        }
    }
}
