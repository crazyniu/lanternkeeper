using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 사냥 성과 (docs/research/1122_idle_satisfaction.md P0 — "진행이 안 보인다"): under the minimap, what the hunt is making
    /// right now, measured over the last 60 s — kills a minute, experience and ash an hour, damage a second — each with
    /// an arrow against a minute ago; and right after a new piece or a card, the hero's damage change for a few seconds
    /// (a gain under ~20% is not felt, so the number says it).
    /// </summary>
    public sealed class HuntPanel
    {
        const float W = MinimapView.DockWidth, H = 112f;
        readonly MinimapView _minimap;
        bool _docked;
        readonly RectTransform _root;
        readonly Text[] _values = new Text[4], _trends = new Text[4];
        readonly Text _delta;
        readonly Queue<(float t, int kills, long xp, int ash)> _samples = new Queue<(float, int, long, int)>();
        float _sampleAt, _deltaFor, _lastDps;
        bool _changed;
        float _prevKpm, _prevXph, _prevAph, _prevDps, _prevAt;
        public bool Visible = true;

        public HuntPanel(UiKit ui, MinimapView minimap)
        {
            _minimap = minimap;
            _root = UiKit.Rect(ui.Root, "Hunt Panel", 0f, 0f, W, H);
            _root.anchorMin = _root.anchorMax = _root.pivot = Vector2.one;
            Place();

            var plate = _root.gameObject.AddComponent<Image>();
            plate.color = new Color(0.055f, 0.05f, 0.043f, 0.92f);
            plate.raycastTarget = false;
            UiKit.Fill(_root, "top edge", 0f, 0f, W, 1f, new Color(0.65f, 0.50f, 0.30f, 0.80f));
            UiKit.Fill(_root, "bottom edge", 0f, H - 1f, W, 1f, new Color(0.65f, 0.50f, 0.30f, 0.45f));
            string[] labels = { "분당 처치", "시간당 경험치", "시간당 잿 파편", "초당 피해(예상)" };
            for (int i = 0; i < labels.Length; i++)
            {
                float y = 6f + i * 25f;
                UiKit.Label(_root, labels[i], 12f, y, 122f, 25f, 15, TextAnchor.MiddleLeft, UiKit.Ink);
                _values[i] = UiKit.Label(_root, "", 134f, y, 67f, 25f, 17, TextAnchor.MiddleRight, UiKit.Gold);
                _trends[i] = UiKit.Label(_root, "", 205f, y, 16f, 25f, 14, TextAnchor.MiddleCenter);
            }
            _delta = UiKit.Label(_root, "", 0f, H + 2f, W, 23f, 16, TextAnchor.MiddleRight, UiKit.Good);
        }

        void Place()
        {
            _docked = _minimap.Docked;
            float top = MinimapView.Margin + (_docked ? MinimapView.DockHeight + 6f : 0f);
            _root.anchoredPosition = new Vector2(-MinimapView.Margin, -top);
        }

        /// <summary>A new piece, a card or a level: the next frame says what it did to the damage (a buff's swing does not).</summary>
        public void OnTick(List<SimEvent> events)
        {
            foreach (var ev in events)
                if (ev.Type == SimEventType.Equip || ev.Type == SimEventType.AugmentChosen || ev.Type == SimEventType.LevelUp
                    || ev.Type == SimEventType.Runeword || ev.Type == SimEventType.Rebirth) _changed = true;
        }

        public void Update(SimWorld w, float dt, bool show)
        {
            _root.gameObject.SetActive(show && Visible);
            if (_docked != _minimap.Docked) Place();
            float now = Time.unscaledTime;
            float dps = HeroStats.Dps(w.Hero);
            if (_changed && _lastDps > 0f && Mathf.Abs(dps - _lastDps) / _lastDps >= 0.02f)
            {
                float pct = (dps - _lastDps) / _lastDps * 100f;
                _delta.text = (pct >= 0f ? "<color=#9fd28a>초당 피해 +" : "<color=#ff8a7a>초당 피해 ") + pct.ToString("0") + "%</color>";
                _deltaFor = 3f;
            }
            if (_changed || _deltaFor <= 0f) _lastDps = dps;
            _changed = false;
            _deltaFor -= dt;
            var dc = _delta.color; dc.a = Mathf.Clamp01(_deltaFor / 0.6f); _delta.color = dc;

            if (now < _sampleAt) return;
            _sampleAt = now + 1f;
            _samples.Enqueue((now, w.Kills, w.TotalXp, w.Bag.AshShards));
            while (_samples.Count > 2 && now - _samples.Peek().t > 60f) _samples.Dequeue();
            var first = _samples.Peek();
            float span = Mathf.Max(1f, now - first.t);
            float kpm = (w.Kills - first.kills) / span * 60f;
            float xph = (w.TotalXp - first.xp) / span * 3600f;
            float aph = Mathf.Max(0f, (w.Bag.AshShards - first.ash) / span * 3600f);
            // Arrows against the reading a minute ago.
            if (_prevAt == 0f || now - _prevAt >= 60f) { _prevKpm = kpm; _prevXph = xph; _prevAph = aph; _prevDps = dps; _prevAt = now; }
            SetReading(0, kpm, _prevKpm, kpm.ToString("0"));
            SetReading(1, xph, _prevXph, DamageNumbers.Short(xph));
            SetReading(2, aph, _prevAph, DamageNumbers.Short(aph));
            SetReading(3, dps, _prevDps, DamageNumbers.Short(dps));
        }

        void SetReading(int row, float value, float before, string text)
        {
            _values[row].text = value <= 0f ? "0" : text;
            var trend = _trends[row];
            trend.text = before <= 0f || Mathf.Abs(value - before) / Mathf.Max(1f, before) < 0.05f
                ? "" : value > before ? "▲" : "▼";
            trend.color = value >= before ? UiKit.Good : UiKit.Bad;
        }
    }

    /// <summary>Starred finds below legendary rarity wait their turn beneath the boss bar.</summary>
    public sealed class LootBanner
    {
        const float Width = 320f, Top = 82f;
        const float In = 0.15f, Hold = 1.9f, Out = 0.45f;

        readonly UiKit _ui;
        readonly RectTransform _root;
        readonly CanvasGroup _group;
        readonly Text _name, _detail;
        readonly Image _icon;
        readonly Queue<Item> _queue = new Queue<Item>();
        float _t = -1f;

        public LootBanner(UiKit ui)
        {
            _ui = ui;
            _root = UiKit.Rect(ui.Root, "Starred drop", 0f, Top, Width, 0f);
            _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0.5f, 1f);
            _root.SetAsFirstSibling();
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            var plate = _root.gameObject.AddComponent<Image>();
            plate.color = new Color(0.065f, 0.052f, 0.048f, 0.94f);
            plate.raycastTarget = false;

            var layout = _root.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(64, 12, 8, 10);
            layout.spacing = 2f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            _root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var iconFrame = ui.Sprite(_root, "ui/ui2_cell", 10f, 0f, 44f, 44f, sliced: true);
            iconFrame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var cell = iconFrame.rectTransform;
            cell.anchorMin = cell.anchorMax = cell.pivot = new Vector2(0f, 0.5f);
            _icon = ui.Sprite(cell, "ui/dot", 4f, 4f, 36f, 36f);
            _detail = UiKit.Label(_root, "", 0f, 0f, 0f, 0f, 15, color: UiKit.Gold);
            _name = UiKit.Label(_root, "", 0f, 0f, 0f, 0f, 21, title: true);
            _root.gameObject.SetActive(false);
        }

        public void OnTick(List<SimEvent> events)
        {
            foreach (var ev in events)
                if (ev.Type == SimEventType.Drop && ev.Item != null && ev.Item.GreaterCount > 0 &&
                    ev.Item.Rarity < Rarity.Legendary && _queue.Count < 3)
                    _queue.Enqueue(ev.Item);
        }

        public void Update(float dt, bool hidden)
        {
            if (hidden)
            {
                _root.gameObject.SetActive(false);
                return;
            }
            if (_t < 0f)
            {
                if (_queue.Count == 0) return;
                var item = _queue.Dequeue();
                _icon.sprite = _ui.Catalog.Get(ItemStyle.Icon(item));
                _name.text = item.Name;
                _name.color = ItemStyle.Color(item.Rarity);
                _detail.text = ItemStyle.RarityName(item.Rarity) + "   " + new string('★', item.GreaterCount);
                _t = 0f;
            }
            _root.gameObject.SetActive(true);
            _t += dt;
            if (_t >= In + Hold + Out)
            {
                _root.gameObject.SetActive(false);
                _t = -1f;
                return;
            }
            float entry = Mathf.Clamp01(_t / In);
            _group.alpha = Mathf.Min(entry, (In + Hold + Out - _t) / Out);

            float screenWidth = _ui.Size.x;
            float left = Mathf.Min(352f, screenWidth * 0.31f) + 28f;
            float right = screenWidth - MinimapView.Margin - MinimapView.DockWidth - 12f;
            float room = right - left;
            bool belowSidePanels = room < 190f;
            float width = belowSidePanels ? Mathf.Min(Width, screenWidth - 32f) : Mathf.Min(Width, room);
            float center = belowSidePanels ? screenWidth * 0.5f
                : Mathf.Clamp(screenWidth * 0.5f, left + width * 0.5f, right - width * 0.5f);
            _root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            _root.anchoredPosition = new Vector2(center - screenWidth * 0.5f, -(belowSidePanels ? 284f : Top) + (1f - entry) * 4f);
        }
    }
}
