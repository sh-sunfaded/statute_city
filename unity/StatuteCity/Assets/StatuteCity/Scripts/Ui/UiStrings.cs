using System;
using System.Collections.Generic;
using System.Globalization;
using StatuteCity.Core;
using StatuteCity.Slm;
using UnityEngine;

namespace StatuteCity.Game.Ui
{
    /// <summary>
    /// UI text table (Resources/Ui/strings.json, D10, UI spec §14). The only strings translated are the game's UI labels
    /// (header, ledger, buttons, settings, warnings, toasts, map title/legend, zone names, indicators and interpretation);
    /// statute free text, the RIA keyword dictionary and the SLM newspaper narration stay Japanese.
    /// Main thread only.
    /// </summary>
    public static class UiStrings
    {
        [Serializable]
        private sealed class Entry
        {
            public string key;
            public string value;
        }

        [Serializable]
        private sealed class LocaleTable
        {
            public string code;
            public Entry[] entries;
        }

        [Serializable]
        private sealed class Table
        {
            public LocaleTable[] locales;
        }

        private static Dictionary<string, Dictionary<string, string>> _locales;
        private static readonly HashSet<string> Warned = new HashSet<string>();

        private static void Load()
        {
            if (_locales != null) return;
            _locales = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            var asset = Resources.Load<TextAsset>("Ui/strings");
            if (asset == null)
            {
                Debug.LogWarning("[StatuteCity] Ui/strings.json is missing");
                return;
            }
            try
            {
                Table table = JsonUtility.FromJson<Table>(asset.text);
                if (table != null && table.locales != null)
                {
                    foreach (LocaleTable lt in table.locales)
                    {
                        if (lt == null || string.IsNullOrEmpty(lt.code)) continue;
                        var map = new Dictionary<string, string>(StringComparer.Ordinal);
                        if (lt.entries != null)
                        {
                            foreach (Entry e in lt.entries)
                            {
                                if (e != null && e.key != null) map[e.key] = e.value ?? "";
                            }
                        }
                        _locales[lt.code] = map;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[StatuteCity] Ui/strings.json could not be read: " + ex.Message);
            }
        }

        private static Dictionary<string, string> MapFor(string locale)
        {
            Load();
            if (_locales.TryGetValue(locale, out Dictionary<string, string> map)) return map;
            if (_locales.TryGetValue("en", out map)) return map;
            return null;
        }

        public static bool Has(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            Dictionary<string, string> map = MapFor(UiSettings.Locale);
            return map != null && map.ContainsKey(key);
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            Dictionary<string, string> map = MapFor(UiSettings.Locale);
            if (map != null && map.TryGetValue(key, out string value)) return value;
            if (!Warned.Contains(key))
            {
                Warned.Add(key);
                Debug.LogWarning("[StatuteCity] UI string missing: " + key);
            }
            return key;
        }

        public static string T(string key, params object[] args)
        {
            string template = T(key);
            if (args == null || args.Length == 0) return template;
            return string.Format(CultureInfo.InvariantCulture, template, args);
        }

        public static string AxisName(int axis)
        {
            string key = "axis." + axis.ToString(CultureInfo.InvariantCulture);
            if (Has(key)) return T(key);
            return SlmPrompts.AxisName(axis);
        }

        public static string AxisShort(int axis)
        {
            string key = "axis.short." + axis.ToString(CultureInfo.InvariantCulture);
            if (Has(key)) return T(key);
            string name = AxisName(axis);
            int slash = name.IndexOf('/');
            string first = slash > 0 ? name.Substring(0, slash) : name;
            if (UiSettings.Locale == "ja") return first.Length > 2 ? first.Substring(0, 2) : first;
            return first.Length > 4 ? first.Substring(0, 4) : first;
        }

        public static string ZoneName(string role)
        {
            string key = "zone." + (role ?? "");
            if (Has(key)) return T(key);
            return SlmPrompts.ZoneName(role);
        }

        /// <summary>Ending name from data/endings.json, translated through the UI table when present.</summary>
        public static string EndingName(CoreData data, int id)
        {
            string key = "ending." + id.ToString(CultureInfo.InvariantCulture);
            if (Has(key)) return T(key);
            return SlmPrompts.EndingName(data, id);
        }
    }
}
