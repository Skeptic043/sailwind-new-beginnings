using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace NewBeginnings
{
    // A disabled scramble panel can still be waiting for the sliders' Awake,
    // which sets them to 1x. Apply the last request after that initialization.
    internal sealed class PendingProfileScale : MonoBehaviour
    {
        internal float Value;
        internal Action Restore;

        private void LateUpdate()
        {
            enabled = false;
            var restore = Restore;
            Restore = null;
            restore?.Invoke();
        }
    }

    // Resolve optional controls only under this new-game panel, including
    // hidden tabs. An absent provider leaves existing profile keys unbound.
    internal static class ProfileMenuSettings
    {
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static void Save(ConfigFile file, IEnumerable<object> controls) => Transfer(file, controls, true);
        internal static void Load(ConfigFile file, IEnumerable<object> controls) => Transfer(file, controls, false);

        private static void Transfer(ConfigFile file, IEnumerable<object> controls, bool saving)
        {
            foreach (var control in controls)
                TransferControl(file, control, saving);
        }

        private static void TransferControl(ConfigFile file, object control, bool saving)
        {
            var type = control?.GetType();
            try
            {
                switch (type?.FullName)
                {
                    case "SailwindDifficulty.DifficultyButton":
                        Difficulty(file, control, type, saving);
                        break;
                    case "ScrambledSeas.GPButtonSliderScale":
                        Scale(file, control, type, saving);
                        break;
                }
            }
            catch (Exception error)
            {
                Plugin.Instance.Warn("Profile skipped " + type.Name + " (" + error.GetBaseException().GetType().Name + ").");
            }
        }

        private static void Difficulty(ConfigFile file, object button, Type type, bool saving)
        {
            var plugin = type.Assembly.GetType("SailwindDifficulty.Plugin", true);
            var entry = (ConfigEntryBase)plugin.GetField("difficulty", Static).GetValue(null);
            var level = file.Bind("Sailwind Difficulty", "Difficulty", "", "New game difficulty level.");
            if (saving)
            {
                level.Value = entry.BoxedValue.ToString();
                return;
            }

            var field = type.GetField("difficulty", Instance);
            var refresh = type.GetMethod("UpdateButtonText", Instance, null, Type.EmptyTypes, null);
            if (string.IsNullOrEmpty(level.Value) || field == null || refresh == null ||
                field.FieldType != entry.SettingType || !Enum.IsDefined(field.FieldType, level.Value)) return;
            var value = Enum.Parse(field.FieldType, level.Value);
            // Let Difficulty handle its own level-change callbacks. Its button
            // also caches the current level for the next click.
            if (!Equals(entry.BoxedValue, value)) entry.BoxedValue = value;
            field.SetValue(button, value);
            refresh.Invoke(button, null);
        }

        private static void Scale(ConfigFile file, object slider, Type type, bool saving)
        {
            var main = type.Assembly.GetType("ScrambledSeas.Main", true);
            if ((bool)main.GetField("loadExternal", Static).GetValue(null)) return;
            var index = (int)type.GetField("type", Instance).GetValue(slider);
            if (index != 0 && index != 1) return;
            var sea = index == 0;
            var scale = file.Bind("Scrambled Seas", sea ? "SeaSize" : "ArchipelagoSize", 0f,
                "New game size multiplier. Zero leaves the slider unchanged.");
            var component = (MonoBehaviour)slider;
            var pending = component.gameObject.GetComponent<PendingProfileScale>();
            if (saving)
            {
                if (pending != null && pending.Restore != null)
                {
                    scale.Value = pending.Value;
                    return;
                }
                // The provider's scale getters divide integers before casting,
                // dropping fractional steps. Recover the displayed two decimals.
                var state = main.GetProperty("saveContainer", Static).GetValue(null);
                var property = state.GetType().GetProperty(sea ? "minArchipelagoSeparation" : "islandSpread", Instance);
                var units = (int)property.GetValue(state);
                scale.Value = (float)Math.Round(units / (sea ? 30000d : 5000d), 2);
                return;
            }

            var value = scale.Value;
            if (!(value > 0) || float.IsInfinity(value)) return;
            var min = (float)type.GetField("min", Instance).GetValue(slider);
            var max = (float)type.GetField("max", Instance).GetValue(slider);
            // Hidden controls can still have their initial 4x maximum before
            // Awake. Use the provider's own Border Expander detection too.
            if (!(bool)main.GetField("borderExpander", Static).GetValue(null))
                max = Math.Min(max, sea ? 1f : 3f);
            if (!(min > 0 && min <= max)) return;
            value = Math.Max(min, Math.Min(max, value));
            if (!component.gameObject.activeInHierarchy)
            {
                if (pending == null) pending = component.gameObject.AddComponent<PendingProfileScale>();
                pending.Value = value;
                pending.Restore = () => TransferControl(file, slider, false);
                pending.enabled = true;
                return;
            }
            if (pending != null) pending.Restore = null;
            var apply = type.GetMethod("SetFromValue", Instance, null, new[] { typeof(float) }, null);
            // This updates the bar, labels, world bounds and both separations.
            apply.Invoke(slider, new object[] { value });
        }
    }
}
