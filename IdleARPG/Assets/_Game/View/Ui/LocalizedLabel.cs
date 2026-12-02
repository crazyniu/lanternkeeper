using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    public sealed class LocalizedLabel : Text
    {
        Font originalFont;
        bool firstLetter;
        public string Source { get; private set; }

        public void Configure(Font koreanFont, bool initialOnly)
        {
            originalFont = koreanFont;
            firstLetter = initialOnly;
            Refresh();
        }

        public override string text
        {
            get => base.text;
            set
            {
                if (Source == value) return;
                Source = value;
                Refresh();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            GameLanguage.Changed += Refresh;
            Refresh();
        }

        protected override void OnDisable()
        {
            GameLanguage.Changed -= Refresh;
            base.OnDisable();
        }

        void Refresh()
        {
            if (!originalFont) return;
            font = GameLanguage.DisplayFont(originalFont);
            string value = GameLanguage.Display(Source);
            base.text = firstLetter && !string.IsNullOrEmpty(value) ? value.Substring(0, 1) : value;
        }
    }
}
