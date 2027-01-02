using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using BlackBoxReports;

namespace NewBeginnings
{
    // What Sailwind Black Box puts in a problem report for New Beginnings, when
    // the player has it installed. Without Black Box every call is a no-op.
    internal static class ProblemReports
    {
        private static BlackBoxClient.Mod box;
        private static BlackBoxClient.Buffer startup;
        private static string lastChosenStart;

        internal static void Register(ConfigFile config)
        {
            box = BlackBoxClient.Register(Plugin.Id);
            if (config != null) box.IncludeConfig(config);
            startup = box.Buffer("startup.log", maxMegabytes: 0.5, timestamps: true);
            box.AddSummary(Summary);
            box.AddFile("state.txt", State, inSessions: true);
        }

        internal static void Log(string level, string message)
        {
            if (startup == null || !startup.Enabled || string.IsNullOrEmpty(message)) return;
            startup.Write("[" + level + "] " + message);
        }

        internal static void Mark(string label)
        {
            if (box == null || string.IsNullOrEmpty(label)) return;
            box.Mark(label);
        }

        internal static void RecordChoice(StartPair pair)
        {
            if (pair == null) return;
            var port = pair.Port != null ? pair.Port.DisplayName + " (" + pair.Port.Key + ")" : "none";
            var boat = pair.Boat != null ? pair.Boat.DisplayName + " (#" + pair.Boat.Index + ")" : "none";
            lastChosenStart = port + " | " + boat +
                (pair.UseShipyardBerth ? " | shipyard-berth" : "") +
                (pair.StartingShipyard ? " | starting-shipyard" : "");
            Mark("New Beginnings start chosen: " + lastChosenStart);
        }

        internal static string Summary()
        {
            var plugin = Plugin.Instance;
            if (plugin == null) return "New Beginnings plugin inactive";
            var lines = new List<string>
            {
                "canSelect=" + FixedStart.CanSelect +
                ", nativeMenu=" + plugin.NativeMenu +
                ", scenario=" + (plugin.ActiveScenario != null ? plugin.ActiveScenario.Name : "none") +
                ", scrambledSeas=" + (ScrambledSeasIntegration.IsInstalled
                    ? (ScrambledSeasIntegration.CanSelect ? "patched" : "suspended")
                    : "absent")
            };
            var integrations = DetectedIntegrations();
            lines.Add("integrations=" + (integrations.Count > 0 ? string.Join(", ", integrations) : "none"));
            if (!string.IsNullOrEmpty(lastChosenStart))
                lines.Add("lastStart=" + lastChosenStart);
            if (OffshoreHold.TryGetHold(out var body, out var frame, out var pos, out var yaw))
                lines.Add("offshoreHold=" + (body != null ? body.name : "null") + " in " +
                    (frame != null ? frame.name : "null") + " at " + pos.ToString("F1") + " yaw " + yaw.ToString("F1"));
            return string.Join("\n", lines);
        }

        internal static string State()
        {
            var sb = new StringBuilder();
            sb.AppendLine(Summary());
            sb.AppendLine();
            var plugin = Plugin.Instance;
            if (plugin == null) return sb.ToString();
            try
            {
                var catalog = SelectionCatalog.Discover(plugin.Overrides);
                sb.AppendLine("Ports (" + catalog.Ports.Count + "):");
                foreach (var p in catalog.Ports)
                {
                    sb.Append("  ").Append(p.DisplayName)
                        .Append(" [key=").Append(p.Key)
                        .Append(", idx=").Append(p.Index)
                        .Append(", region=").Append(p.Region)
                        .Append(", modded=").Append(p.IsModded)
                        .Append(", yard=").Append(p.HasShipyard)
                        .AppendLine("]");
                }
                sb.AppendLine("Boats (" + catalog.Boats.Count + "):");
                foreach (var b in catalog.Boats)
                {
                    sb.Append("  ").Append(b.DisplayName)
                        .Append(" [idx=").Append(b.Index)
                        .Append(", size=").Append(b.Size.HasValue ? b.Size.Value.ToString() : "unknown")
                        .Append(", origin=").Append(b.OriginGroup ?? "")
                        .Append(", name=").Append(b.IdentityName)
                        .AppendLine("]");
                }
                if (catalog.Rejections.Count > 0)
                {
                    sb.AppendLine("Rejections (" + catalog.Rejections.Count + "):");
                    foreach (var r in catalog.Rejections) sb.Append("  ").AppendLine(r);
                }
            }
            catch (Exception exception)
            {
                sb.AppendLine("Catalog discovery unavailable: " + exception.Message);
            }
            try
            {
                var registered = StartPorts.Snapshot();
                if (registered.Length > 0)
                {
                    sb.AppendLine("StartPorts registrations (" + registered.Length + "):");
                    foreach (var entry in registered)
                        sb.Append("  ").Append(entry.Key).Append(" -> ")
                            .AppendLine(entry.Port != null ? entry.Port.GetPortName() : "null");
                }
            }
            catch (Exception exception)
            {
                sb.AppendLine("StartPorts snapshot unavailable: " + exception.Message);
            }
            return sb.ToString();
        }

        private static List<string> DetectedIntegrations()
        {
            var found = new List<string>();
            if (ModIntegrations.HasClimate) found.Add("Climate");
            if (ModIntegrations.HasSailDamage) found.Add("SailDamage");
            if (ModIntegrations.HasFurstMate) found.Add("FurstMate");
            if (ModIntegrations.HasShipShuffle) found.Add("ShipShuffle");
            if (ModIntegrations.HasVirtualCrew) found.Add("VirtualCrew");
            return found;
        }
    }
}
