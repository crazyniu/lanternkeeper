using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Lanternkeeper.View
{
    public static class GameLanguage
    {
        const string Preference = "lanternkeeper.language";
        static bool? chinese;
        static Font sans, serif, pixel;
        static Dictionary<char, List<(string source, string translation)>> phrases;

        public static bool Chinese => chinese ??= PlayerPrefs.GetString(Preference, "zh-Hans") == "zh-Hans";
        public static event Action Changed;

        public static void Toggle()
        {
            chinese = !Chinese;
            PlayerPrefs.SetString(Preference, Chinese ? "zh-Hans" : "ko");
            PlayerPrefs.Save();
            RefreshText();
        }

        internal static void RefreshText() => Changed?.Invoke();

        public static Font DisplayFont(bool title)
        {
            if (!Chinese) return title ? UiFont.Title : UiFont.Body;
            if (UiFont.Set == 2) return pixel ??= UiFont.Load("Fonts/LanternPixelSC");
            if (UiFont.Set == 0 || title)
                return serif ??= UiFont.Load("Fonts/LanternSerifSC");
            return sans ??= UiFont.Load("Fonts/LanternSC");
        }

        static Dictionary<char, List<(string source, string translation)>> LoadPhrases()
        {
            var groups = new Dictionary<char, List<(string source, string translation)>>();
            foreach (var line in Resources.Load<TextAsset>("zh-Hans").text.Split('\n'))
            {
                if (line.Length == 0) continue;
                int tab = line.IndexOf('\t');
                string source = line.Substring(0, tab);
                if (!groups.TryGetValue(source[0], out var group))
                    groups[source[0]] = group = new List<(string source, string translation)>();
                group.Add((source, line.Substring(tab + 1).TrimEnd('\r')));
            }
            // A complete description takes precedence over individual names in a generated message.
            foreach (var group in groups.Values)
                group.Sort((a, b) => b.source.Length.CompareTo(a.source.Length));
            return groups;
        }

        public static string Display(string source)
        {
            if (!Chinese || string.IsNullOrEmpty(source)) return source;
            phrases ??= LoadPhrases();
            StringBuilder result = null;
            int copied = 0;
            for (int i = 0; i < source.Length; i++)
            {
                if (!phrases.TryGetValue(source[i], out var group)) continue;
                foreach (var entry in group)
                {
                    int length = entry.source.Length;
                    if (length > source.Length - i || string.CompareOrdinal(source, i, entry.source, 0, length) != 0)
                        continue;
                    result ??= new StringBuilder(source.Length);
                    string translated = entry.translation;
                    if (entry.source == "시간" && i > 0 && char.IsDigit(source[i - 1]))
                        translated = "小时";
                    result.Append(source, copied, i - copied).Append(translated);
                    copied = i + length;
                    if (copied < source.Length && source[copied] == '.' &&
                        (copied + 1 == source.Length || char.IsWhiteSpace(source[copied + 1]) || source[copied + 1] == '<'))
                    {
                        result.Append('。');
                        copied++;
                    }
                    i = copied - 1;
                    break;
                }
            }
            return result == null ? source : result.Append(source, copied, source.Length - copied).ToString();
        }
    }
}
