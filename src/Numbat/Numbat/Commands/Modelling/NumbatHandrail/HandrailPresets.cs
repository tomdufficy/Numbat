using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Numbat.Commands.Modelling.NumbatHandrail
{
    /// <summary>
    /// Saved handrail configurations, for this Windows user across all files: one small JSON file each in Numbat's
    /// settings folder ("Handrail presets"). A preset holds the style and all its values in millimetres, so it works in
    /// any model unit. Presets can be exported and imported as files to share them with colleagues.
    /// </summary>
    internal static class HandrailPresets
    {
        public const string Extension = ".json";
        private const string Marker = "numbat-handrail-preset";

        public sealed class Preset
        {
            public string Name;
            public string File;
            public HandrailSettings Settings;
        }

        /// <summary>The presets folder, created if needed.</summary>
        public static string Folder
        {
            get
            {
                string root = NumbatPlugin.Instance?.SettingsDirectory;
                if (string.IsNullOrEmpty(root))
                    root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Numbat");
                string folder = Path.Combine(root, "Handrail presets");
                Directory.CreateDirectory(folder);
                return folder;
            }
        }

        /// <summary>All readable presets, by name. Files that aren't presets are skipped.</summary>
        public static List<Preset> All()
        {
            var list = new List<Preset>();
            try
            {
                foreach (string file in Directory.GetFiles(Folder, "*" + Extension))
                {
                    Preset p = Read(file);
                    if (p != null) list.Add(p);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return list.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static bool Exists(string name) => File.Exists(PathFor(name));

        /// <summary>Saves a preset under a name, replacing one of the same name. Returns the file.</summary>
        public static string Save(string name, HandrailSettings settings)
        {
            string file = PathFor(name);
            Write(file, name, settings);
            return file;
        }

        public static void Delete(Preset preset)
        {
            if (preset?.File != null && File.Exists(preset.File)) File.Delete(preset.File);
        }

        /// <summary>Writes a preset to any file (Export).</summary>
        public static void Write(string file, string name, HandrailSettings settings)
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append($"  \"format\": \"{Marker}\",\n");
            sb.Append("  \"version\": 1,\n");
            sb.Append($"  \"name\": \"{Escape(name)}\",\n");
            sb.Append("  \"units\": \"mm\",\n");
            sb.Append("  \"values\": {\n");
            List<KeyValuePair<string, string>> values = settings.ToValues();
            for (int i = 0; i < values.Count; i++)
            {
                string v = values[i].Value;
                bool literal = v == "true" || v == "false" || double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _);
                sb.Append($"    \"{values[i].Key}\": {(literal ? v : "\"" + Escape(v) + "\"")}{(i < values.Count - 1 ? "," : string.Empty)}\n");
            }
            sb.Append("  }\n}\n");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>Reads a preset file; null if it isn't one.</summary>
        public static Preset Read(string file)
        {
            string text;
            try { text = File.ReadAllText(file); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            if (!text.Contains(Marker)) return null;

            // A flat reader for the format written above: "key": value pairs, strings, numbers and booleans.
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(text, "\"(?<k>[A-Za-z0-9_]+)\"\\s*:\\s*(?:\"(?<s>(?:[^\"\\\\]|\\\\.)*)\"|(?<v>[-+0-9.eE]+|true|false))"))
                values[m.Groups["k"].Value] = m.Groups["s"].Success ? Unescape(m.Groups["s"].Value) : m.Groups["v"].Value;
            HandrailSettings settings = HandrailSettings.FromValues(values);
            if (settings == null) return null;
            values.TryGetValue("name", out string name);
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(file);
            return new Preset { Name = name, File = file, Settings = settings };
        }

        /// <summary>Copies a preset file into the folder (Import) and returns it, or null if the file isn't a preset.</summary>
        public static Preset Import(string file)
        {
            Preset p = Read(file);
            if (p == null) return null;
            p.File = Save(p.Name, p.Settings);
            return p;
        }

        /// <summary>The file for a name: characters Windows doesn't allow in file names become "_".</summary>
        private static string PathFor(string name)
        {
            char[] bad = Path.GetInvalidFileNameChars();
            string safe = new string(name.Trim().Select(c => bad.Contains(c) ? '_' : c).ToArray());
            if (safe.Length == 0) safe = "Preset";
            return Path.Combine(Folder, safe + Extension);
        }

        private static string Escape(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static string Unescape(string s) => Regex.Replace(s, "\\\\(.)", "$1");
    }
}
