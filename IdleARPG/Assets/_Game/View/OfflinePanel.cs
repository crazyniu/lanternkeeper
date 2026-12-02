using System;
using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Return summary (GDD §13, 재기획 §7.2 귀환 전리품 개봉식) on the GUI canvas: how long the lantern burned alone, then
    /// the best finds opened one by one (a dark cell, then the piece in a burst of its rarity's light), and the tallies
    /// rolling up — kills, experience, levels, ash, practice, wick. The first key or click opens everything at once; the
    /// next closes it (or it closes by itself after 25 s).
    /// </summary>
    public sealed class OfflinePanel
    {
        const float W = 736f, H = 352f, DecisionH = 136f, Reveal = 0.55f, Roll = 1.2f;
        readonly RectTransform _win, _veil;
        readonly Text _away, _gains, _foot, _more;
        readonly Text[] _totals = new Text[4];
        readonly SlotView[] _cells = new SlotView[5];
        readonly Image[] _burst = new Image[5];
        readonly ItemTooltip _tip;
        readonly List<Item> _best = new List<Item>();
        OfflineReport _r;
        float _shownFor, _skipAt = -1f;
        int _opened, _talliesKey = -1;
        bool _closing, _clicked; // _clicked: a click off the cards (희승 11-23: 클릭해도 꺼지게)
        public bool Visible { get; private set; }

        // ---------- 결정 카드 (재기획 §7.3): choices that came up while away, the recommended one ready on a button ----------
        readonly UiKit _ui;
        readonly RectTransform _cards;
        readonly List<GameObject> _cardBits = new List<GameObject>();
        /// <summary>Raised after a card's action changed the world (the game saves soon).</summary>
        public Action OnChanged;
        /// <summary>The cards are showing: clicks go to them, not to closing the summary.</summary>
        public bool CardsUp => Visible && _cards.gameObject.activeSelf;

        public OfflinePanel(UiKit ui)
        {
            _ui = ui;
            // A dark veil under the window: while it is up, clicks never reach the HUD or the world.
            _veil = UiKit.Rect(ui.Root, "Offline Veil", 0f, 0f, 0f, 0f);
            _veil.anchorMin = Vector2.zero; _veil.anchorMax = Vector2.one;
            _veil.offsetMin = _veil.offsetMax = Vector2.zero;
            _veil.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            _veil.gameObject.AddComponent<UiPointer>().LeftClick += () => _clicked = true;
            _win = UiKit.Centered(ui.Root, "Offline Panel", W, H);
            var body = _win.gameObject.AddComponent<Image>();
            body.color = new Color(0.065f, 0.061f, 0.057f);
            _win.gameObject.AddComponent<UiPointer>().LeftClick += () => _clicked = true;
            var frame = ui.Sprite(_win, "ui/ui2_window_iron", 0f, 0f, 0f, 0f, sliced: true);
            frame.fillCenter = false;
            frame.rectTransform.anchorMin = Vector2.zero;
            frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.offsetMin = new Vector2(-4f, -4f);
            frame.rectTransform.offsetMax = new Vector2(4f, 4f);
            UiKit.Label(_win, "오프라인 사냥 결산", 24f, 12f, 360f, 46f, 29, TextAnchor.MiddleLeft, UiKit.Ink, title: true);
            _away = UiKit.Label(_win, "", 374f, 12f, W - 398f, 48f, 17, TextAnchor.MiddleRight, UiKit.Ink);
            UiKit.Fill(_win, "header rule", 24f, 66f, W - 48f, 1f, UiKit.Line);

            string[] metrics = { "처치", "경험치", "가방에 넣은 장비", "잿 파편" };
            float column = (W - 48f) / metrics.Length;
            for (int i = 0; i < metrics.Length; i++)
            {
                float x = 24f + column * i;
                UiKit.Label(_win, metrics[i], x, 80f, column, 23f, 16, color: UiKit.Ink);
                _totals[i] = UiKit.Label(_win, "", x, 106f, column - 6f, 36f, 24,
                    TextAnchor.MiddleLeft, UiKit.Gold, title: true);
            }
            _gains = UiKit.Label(_win, "", 24f, 148f, W - 48f, 27f, 17, TextAnchor.MiddleLeft, UiKit.Ink);
            UiKit.Fill(_win, "loot rule", 24f, 180f, W - 48f, 1f, UiKit.Line);
            UiKit.Label(_win, "주요 전리품", 24f, 190f, 200f, 27f, 19, color: UiKit.Gold, title: true);
            _tip = new ItemTooltip(ui, "Offline Tooltip");
            for (int i = 0; i < _cells.Length; i++)
            {
                float x = 24f + i * 77f;
                _burst[i] = UiKit.Fill(_win, "burst", x - 7f, 213f, 76f, 80f, Color.clear);
                _burst[i].sprite = UiKit.Glow(ui, 64);
                var sv = _cells[i] = new SlotView(ui, _win, x, 223f, 62f, 62f, SlotStyle.Socket, "ui/ui2_socket_medallion");
                sv.Pointer.Enter += () => { if (sv.Item != null) { _tip.Show(sv.Item, "가져온 전리품"); _tip.PlaceBeside(sv.Root); } };
                sv.Pointer.Exit += () => _tip.Hide();
            }
            _more = UiKit.Label(_win, "", 416f, 228f, W - 440f, 48f, 17, TextAnchor.MiddleLeft, UiKit.Ink);
            var next = ui.Button(_win, "", 0f, 0f, 160f, 38f, () => _clicked = true);
            var nextRect = (RectTransform)next.transform;
            nextRect.anchorMin = nextRect.anchorMax = nextRect.pivot = new Vector2(1f, 0f);
            nextRect.anchoredPosition = new Vector2(-24f, 15f);
            _foot = next.GetComponentInChildren<Text>();
            _foot.fontSize = 18;
            _cards = UiKit.Rect(_win, "cards", 24f, 302f, W - 48f, 128f);
            Hide();
        }

        public void Show(OfflineReport r, SimWorld world)
        {
            _r = r;
            BuildCards(world);
            var t = TimeSpan.FromSeconds(r.Seconds);
            _win.sizeDelta = new Vector2(W, H + (_cardBits.Count > 0 ? DecisionH : 0f));
            _away.text = "자리 비운 시간  " + Duration(t) + (r.Seconds > r.CappedSeconds
                ? "\n정산 시간  " + Duration(TimeSpan.FromSeconds(r.CappedSeconds)) : "");
            var gains = new List<string>();
            if (r.LevelAfter > r.LevelBefore) gains.Add("Lv " + r.LevelBefore + "  →  " + r.LevelAfter);
            if (r.SkillLevelsGained > 0) gains.Add("스킬 숙련  +" + r.SkillLevelsGained);
            if (r.WickLevelsGained > 0) gains.Add("심지  +" + r.WickLevelsGained);
            _gains.text = string.Join("     ·     ", gains);
            // The best finds: legendaries first (rarest, most ★ first), then new equips, five at most.
            _best.Clear();
            var all = new List<Item>(r.Legendaries);
            all.Sort((a, b) => b.Rarity != a.Rarity ? b.Rarity.CompareTo(a.Rarity) : b.GreaterCount.CompareTo(a.GreaterCount));
            foreach (var it in all) if (_best.Count < 5 && !_best.Contains(it)) _best.Add(it);
            foreach (var it in r.Equipped) if (_best.Count < 5 && !_best.Contains(it)) _best.Add(it);
            var distinct = new HashSet<Item>(r.Legendaries);
            distinct.UnionWith(r.Equipped); // a legendary still worn is in both lists
            int extra = distinct.Count - _best.Count;
            _more.rectTransform.anchoredPosition = new Vector2(_best.Count == 0 ? 24f : 416f, -228f);
            _more.text = _best.Count == 0 ? "주목할 만한 장비는 없었습니다" : extra > 0 ? "외 " + extra + "개" : "";
            for (int i = 0; i < 5; i++)
            {
                _cells[i].Root.gameObject.SetActive(i < _best.Count);
                _cells[i].Show(null, "icon/item_rune"); // closed: a faint shape until it opens
                _burst[i].color = Color.clear;
            }
            _opened = 0;
            _talliesKey = -1;
            _shownFor = 0f;
            _skipAt = -1f;
            _closing = false;
            _foot.text = "모두 공개";
            Visible = true;
            _clicked = false;
            _veil.gameObject.SetActive(true);
            _veil.SetAsLastSibling();
            _win.gameObject.SetActive(true);
            _win.SetAsLastSibling();
        }

        /// <summary>Up to three cards; doing nothing costs nothing (재기획 §7.3).</summary>
        void BuildCards(SimWorld w)
        {
            foreach (var g in _cardBits) UnityEngine.Object.Destroy(g);
            _cardBits.Clear();
            var cards = new List<(string title, string body, string button, Action act)>();
            // A better ring order (고리 시험 from this moment).
            List<RingTrial.Result> trial = null;
            if (SkillBook.SlotsAt(w.Hero.IntegratedLevel) > 1)
            {
                try { trial = RingTrial.Run(w); }
                catch (Exception e) { Debug.LogWarning("[Lanternkeeper] ring trial on return failed: " + e.Message); }
            }
            if (trial != null && trial.Count > 1)
            {
                var cur = new string[4];
                for (int i = 0; i < 4; i++) cur[i] = w.Hero.Ring.Slots[i]?.BaseId;
                string now = string.Join("|", cur);
                double baseDmg = 0;
                foreach (var t in trial) if (string.Join("|", t.Order) == now) baseDmg = t.Damage;
                var best = trial[0];
                double gain = baseDmg > 0 ? best.Damage / baseDmg - 1.0 : 0.0;
                if (gain >= 0.08 && string.Join("|", best.Order) != now)
                    cards.Add(("스킬 순서", "변경 시 피해 <color=#9fd28a>+" + (gain * 100).ToString("0") + "%</color>\n<color=#bcb3a2>순서 시험, 40초 기준</color>", "적용", () => w.SetCustomOrder(best.Order)));
            }
            // Points left in the tree with auto off.
            int left = SkillTree.Points(w.Hero) - SkillTree.Spent(w.Hero);
            if (!w.Hero.TreeAuto && left > 0)
                cards.Add(("스킬 트리", "남은 포인트 <color=#ffcf5a>" + left + "</color>\n<color=#bcb3a2>자동 분배가 꺼져 있다</color>", "자동 분배", () => w.SetTreeAuto(true)));
            // The bag overflowed.
            if (w.Bag.Items.Count > Bag.Capacity)
                cards.Add(("가방 초과", "<color=#ffb070>" + w.Bag.Items.Count + " / " + Bag.Capacity + "</color>\n<color=#bcb3a2>잠금 빼고 약한 것부터</color>", "일괄 분해", () => w.SalvageAll()));
            float cw = (W - 48f - 2 * 10f) / 3f;
            for (int i = 0; i < cards.Count && i < 3; i++)
            {
                var c = cards[i];
                float x = i * (cw + 10f);
                var back = UiKit.Fill(_cards, "card", x, 0f, cw, 125f, new Color(0.11f, 0.095f, 0.08f, 1f));
                _cardBits.Add(back.gameObject);
                var bar = UiKit.Fill(back.transform, "bar", 0f, 0f, cw, 2f, UiKit.Gold);
                UiKit.Label(back.transform, "<color=#ffcf5a>" + c.title + "</color>", 12f, 7f, cw - 24f, 25f, 18, TextAnchor.UpperLeft, UiKit.Ink);
                UiKit.Label(back.transform, c.body, 12f, 35f, cw - 24f, 52f, 16, TextAnchor.UpperLeft, UiKit.Ink);
                Button b = null;
                b = _ui.Button(back.transform, c.button, 12f, 87f, cw - 24f, 31f, () =>
                {
                    c.act();
                    b.interactable = false;
                    b.GetComponentInChildren<Text>().text = "완료";
                    bar.color = UiKit.Good;
                    OnChanged?.Invoke();
                });
                b.GetComponentInChildren<Text>().fontSize = 16;
            }
            _cards.gameObject.SetActive(false); // they come up once the finds are open
        }

        void Hide()
        {
            Visible = false;
            _tip.Hide();
            foreach (var c in _cells) c.ClearHover();
            _win.gameObject.SetActive(false);
            _veil.gameObject.SetActive(false);
        }

        static string Duration(TimeSpan t) =>
            t.TotalHours >= 1 ? $"{(int)t.TotalHours}시간 {t.Minutes}분" : $"{Math.Max(1, t.Minutes)}분";

        public void Update(float dt, bool anyInput)
        {
            if (!Visible) return;
            _shownFor += Mathf.Min(dt, 0.1f);
            float end = Mathf.Max(0.4f + _best.Count * Reveal, Roll + 0.2f);
            anyInput |= _clicked;
            _clicked = false;
            if (anyInput && _shownFor > 0.3f)
            {
                // The first press opens everything; a later one (after a beat) closes.
                if (_shownFor < end && _skipAt < 0f) { _skipAt = _shownFor = end; }
                else if (_skipAt < 0f || _shownFor - _skipAt > 0.3f) { Hide(); return; }
            }
            if (_shownFor > 25f) { Hide(); return; }

            // Open the finds one by one; each opens in a burst of its rarity's light that fades.
            for (int i = 0; i < _best.Count; i++)
            {
                float at = 0.4f + i * Reveal;
                if (i >= _opened && _shownFor >= at) { _cells[i].Show(_best[i], null); _opened = i + 1; }
                float k = _shownFor - at;
                var rc = ItemStyle.Color(_best[i].Rarity);
                float glow = k < 0f ? 0f : Mathf.Round(Mathf.Lerp(0.9f, 0.25f, Mathf.Clamp01(k / 0.5f)) * 10f) / 10f;
                var c = new Color(rc.r, rc.g, rc.b, glow);
                if (_burst[i].color != c) _burst[i].color = c;
            }
            // Tallies roll up over the first second, then hold.
            float roll = Mathf.Clamp01(_shownFor / Roll);
            int key = Mathf.RoundToInt(roll * 30f);
            if (key != _talliesKey)
            {
                _talliesKey = key;
                var r = _r;
                float e = 1f - (1f - roll) * (1f - roll);
                _totals[0].text = Mathf.RoundToInt(r.Kills * e).ToString("N0");
                _totals[1].text = "+" + ((long)(r.XpGained * (double)e)).ToString("N0");
                _totals[2].text = Mathf.RoundToInt(r.ItemsKept * e).ToString("N0");
                _totals[3].text = "+" + Mathf.RoundToInt(r.AshGained * e).ToString("N0");
            }
            if (!_closing && _shownFor >= end)
            {
                _closing = true;
                _foot.text = "사냥으로 돌아가기";
                _cards.gameObject.SetActive(_cardBits.Count > 0);
            }
        }
    }
}
