using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    public sealed class LocalizedLabel : Text
    {
        bool title;
        bool firstLetter;
        public string Source { get; private set; }

        public void Configure(bool titleFont, bool initialOnly)
        {
            title = titleFont;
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
            font = GameLanguage.DisplayFont(title);
            string value = GameLanguage.Display(Source);
            base.text = firstLetter && !string.IsNullOrEmpty(value) ? value.Substring(0, 1) : value;
        }
    }
}
