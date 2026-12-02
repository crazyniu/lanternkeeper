using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>A timed room choice in the hunt statistics slot below the map.</summary>
    public sealed class EventPrompt
    {
        const float Width = MinimapView.DockWidth, Inset = 10f;
        readonly MinimapView _map;
        readonly RectTransform _box, _track, _timeLeft;
        readonly Text _title, _countdown;
        readonly Button[] _buttons = new Button[3];
        readonly Text[] _labels = new Text[3];
        SimWorld.OfferedEvent _shown;
        int _seconds;
        bool _chinese;

        public bool Visible => _box.gameObject.activeSelf;

        public EventPrompt(UiKit ui, SimWorld world, MinimapView map)
        {
            _map = map;
            _box = UiKit.Rect(ui.Root, "Event Prompt", 0f, 0f, Width, 0f);
            _box.anchorMin = _box.anchorMax = _box.pivot = Vector2.one;
            var back = _box.gameObject.AddComponent<Image>();
            back.color = new Color(0.065f, 0.052f, 0.048f, 0.96f);
            UiKit.Fill(_box, "brass edge", 0f, 0f, Width, 2f, new Color(0.75f, 0.55f, 0.28f));
            _title = UiKit.Label(_box, "", Inset, 8f, Width - 2f * Inset, 28f, 20, color: UiKit.Gold, title: true);

            for (int i = 0; i < _buttons.Length; i++)
            {
                int choice = i;
                float rowWidth = Width - 2f * Inset;
                var button = _buttons[i] = ui.Button(_box, "", Inset, 0f, rowWidth, 36f, () => world.ChooseEvent(choice));
                var label = _labels[i] = button.GetComponentInChildren<Text>();
                label.fontSize = 16;
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(34f, 0f);
                label.rectTransform.offsetMax = new Vector2(-12f, 0f);
                var key = UiKit.Label(button.transform, (i + 1).ToString(), 9f, 0f, 19f, 0f, 15, TextAnchor.MiddleCenter, UiKit.Gold);
                key.rectTransform.anchorMin = Vector2.zero;
            }

            _countdown = UiKit.Label(_box, "", Inset, 0f, Width - 2f * Inset, 24f, 15,
                TextAnchor.MiddleRight, new Color(0.84f, 0.80f, 0.74f));
            _track = UiKit.Fill(_box, "timer track", Inset, 0f, Width - 2f * Inset, 3f,
                new Color(0.24f, 0.20f, 0.16f)).rectTransform;
            _timeLeft = UiKit.Fill(_track, "time left", 0f, 0f, 0f, 0f, UiKit.Gold).rectTransform;
            _timeLeft.anchorMin = Vector2.zero;
            _box.gameObject.SetActive(false);
        }

        public void Render(SimWorld world, bool hidden)
        {
            var offer = world.PendingEvent;
            if (hidden || offer == null)
            {
                if (Visible) _box.gameObject.SetActive(false);
                _shown = null;
                return;
            }

            int ticks = offer.DeadlineTick - world.TickCount;
            int seconds = Mathf.CeilToInt(ticks * SimWorld.Dt);
            if (!Visible) _box.gameObject.SetActive(true);
            float top = MinimapView.Margin + (_map.Docked ? MinimapView.DockHeight + 6f : 0f);
            _box.anchoredPosition = new Vector2(-MinimapView.Margin, -top);
            _timeLeft.anchorMax = new Vector2(Mathf.Clamp01((float)ticks / SimWorld.EventDecisionTicks), 1f);
            if (_shown != offer || _chinese != GameLanguage.Chinese)
            {
                Layout(offer);
                _seconds = -1;
                _shown = offer;
                _chinese = GameLanguage.Chinese;
            }
            if (seconds == _seconds) return;
            _seconds = seconds;
            _countdown.text = seconds + "초 뒤 기본값";
        }

        void Layout(SimWorld.OfferedEvent offer)
        {
            _title.text = offer.Title;
            float y = 16f + Mathf.Ceil(_title.preferredHeight);
            for (int i = 0; i < _buttons.Length; i++)
            {
                var button = _buttons[i];
                button.gameObject.SetActive(i < offer.Options.Length);
                if (i >= offer.Options.Length) continue;
                bool automatic = i == offer.Default;
                var label = _labels[i];
                label.text = offer.Options[i] + (automatic ? "   <color=#e8bc73>기본 선택</color>" : "");
                float height = Mathf.Max(36f, Mathf.Ceil(label.preferredHeight) + 12f);
                var row = (RectTransform)button.transform;
                row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                row.anchoredPosition = new Vector2(Inset, -y);
                y += height + 4f;
            }
            _countdown.rectTransform.anchoredPosition = new Vector2(Inset, -y);
            _track.anchoredPosition = new Vector2(Inset, -y - 26f);
            _box.sizeDelta = new Vector2(Width, y + 38f);
        }
    }
}
