using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Configuration;

namespace NewBeginnings
{
    internal sealed class SetupProfile
    {
        internal string Name;
        internal string Path;
    }

    // Named snapshots of a setup, one file each. A profile holds the
    // choices from the new-game menu,
    // without the main file's menu switch, spoiler reveals or compatibility
    // records. Saving copies the current setup's entries into the profile;
    // loading copies them back onto the current setup.
    internal sealed class SetupProfiles
    {
        internal const int MaximumNameLength = 32;
        private const string Section = "Profile";
        private const string NameKey = "Name";
        private readonly string directory;

        internal SetupProfiles(string directory) => this.directory = directory;

        internal List<SetupProfile> List()
        {
            var result = new List<SetupProfile>();
            if (!Directory.Exists(directory)) return result;
            foreach (var path in Directory.GetFiles(directory, "*.cfg"))
            {
                var file = new ConfigFile(path, false) { SaveOnConfigSet = false };
                var name = CleanName(BindName(file).Value);
                result.Add(new SetupProfile
                {
                    Name = name.Length > 0 ? name : System.IO.Path.GetFileNameWithoutExtension(path),
                    Path = path
                });
            }
            result.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
            return result;
        }

        internal SetupProfile Find(string name)
        {
            name = CleanName(name);
            return List().FirstOrDefault(profile => string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        // Saves over a profile with the same name, or creates a new one.
        internal SetupProfile Save(string name, ConfigFile source)
        {
            name = CleanName(name);
            if (name.Length == 0) throw new ArgumentException("A profile needs a name.");
            var path = Find(name)?.Path ?? NewPath(name);
            Directory.CreateDirectory(directory);
            var file = Open(path);
            BindName(file).Value = name;
            Copy(source, file);
            ProfileMenuSettings.Save(file, Plugin.Instance.ProfileControls);
            file.Save();
            return new SetupProfile { Name = name, Path = path };
        }

        // The caller saves and rereads the target.
        internal void Load(SetupProfile profile, ConfigFile target)
        {
            if (!File.Exists(profile.Path)) throw new FileNotFoundException("The profile file is missing.", profile.Path);
            var file = Open(profile.Path);
            Copy(file, target);
            ProfileMenuSettings.Load(file, Plugin.Instance.ProfileControls);
        }

        internal void Delete(SetupProfile profile)
        {
            if (File.Exists(profile.Path)) File.Delete(profile.Path);
        }

        internal static string CleanName(string name)
        {
            var builder = new StringBuilder();
            foreach (var character in (name ?? "").Trim())
                if (!char.IsControl(character)) builder.Append(character);
            var clean = builder.ToString().Trim();
            return clean.Length <= MaximumNameLength ? clean : clean.Substring(0, MaximumNameLength).TrimEnd();
        }

        // Binds the setup's entries, so an older profile file gains settings
        // added since it was saved, with their defaults.
        private static ConfigFile Open(string path)
        {
            var file = new ConfigFile(path, false) { SaveOnConfigSet = false };
            new SelectionConfig(file, profile: true);
            new StartingOptionsConfig(file);
            return file;
        }

        private static ConfigEntry<string> BindName(ConfigFile file) =>
            file.Bind(Section, NameKey, "", "Name shown in the New Beginnings Profiles menu.");

        // Copies every setup entry the two files share. Spoiler reveals stay
        // with the main file, and the profile name stays with the profile.
        private static void Copy(ConfigFile from, ConfigFile to)
        {
            foreach (var definition in from.Keys.ToArray())
            {
                if (definition.Section == Section || SelectionConfig.IsSpoilerSetting(definition) ||
                    !to.ContainsKey(definition)) continue;
                var target = to[definition];
                var value = from[definition].BoxedValue;
                if (!Equals(target.BoxedValue, value)) target.BoxedValue = value;
            }
        }

        private string NewPath(string name)
        {
            var builder = new StringBuilder();
            foreach (var character in name.ToLowerInvariant())
            {
                if (character < 128 && char.IsLetterOrDigit(character)) builder.Append(character);
                else if (builder.Length > 0 && builder[builder.Length - 1] != '-') builder.Append('-');
            }
            var stem = builder.ToString().Trim('-');
            if (stem.Length == 0) stem = "profile";
            var path = System.IO.Path.Combine(directory, stem + ".cfg");
            for (var number = 2; File.Exists(path); number++)
                path = System.IO.Path.Combine(directory, stem + "-" + number + ".cfg");
            return path;
        }
    }
}
