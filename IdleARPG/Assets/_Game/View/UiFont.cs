using System.Collections.Generic;
using UnityEngine;

namespace Lanternkeeper.View
{
    public static class UiFont
    {
        public const string PrefKey = "ui_font";
        public static readonly string[] SetNames = { "명조", "돋움", "픽셀" };
        public const int DefaultSet = 1;
        static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();
        static readonly HashSet<Font> Titles = new HashSet<Font>();
        public static int Set { get; private set; } = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, DefaultSet), 0, SetNames.Length - 1);

        public static void Cycle()
        {
            Set = (Set + 1) % SetNames.Length;
            PlayerPrefs.SetInt(PrefKey, Set);
            PlayerPrefs.Save();
            GameLanguage.RefreshText();
        }

        public static Font Body => Load(Set == 0 ? "Fonts/NanumMyeongjo-Regular" : Set == 1 ? "Fonts/GowunDodum-Regular" : "Fonts/Galmuri11");
        public static Font Title
        {
            get
            {
                var font = Load(Set == 2 ? "Fonts/Galmuri14" : "Fonts/GowunBatang-Bold");
                Titles.Add(font);
                return font;
            }
        }

        internal static bool IsTitle(Font font) => Titles.Contains(font);

        internal static Font Load(string path)
        {
            if (Fonts.TryGetValue(path, out var cached)) return cached;
            var f = Resources.Load<Font>(path);
            if (!f) return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Fonts.Add(path, f);
            var mode = path.Contains("Galmuri") || path.Contains("Pixel") ? FilterMode.Point : FilterMode.Bilinear;
            void ApplyFilter(Font rebuilt)
            {
                if (rebuilt == f && f.material.mainTexture) f.material.mainTexture.filterMode = mode;
            }
            ApplyFilter(f);
            Font.textureRebuilt += ApplyFilter;
            return f;
        }
    }
}
