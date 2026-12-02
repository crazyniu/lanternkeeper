using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 도감 (GDD §12.5, 재기획 §5.9, plan E4) on the GUI canvas, four tabs and one job each (희승 11-24: "한 탭에서는 하나의
    /// 기능만"). 적: a portrait grid per act (the monster walks in place; never-killed ones are black silhouettes), kills and
    /// medal gems, lore on hover. 스킬 진화: a card per tree skill with its evolution, the practice bar to 10 and whether the
    /// evolution node is taken. 공명: the mastery tier of each resonance. 도전 과제: a grid of goals, gold when done.
    /// J opens it on 적 and closes it.
    /// </summary>
    public sealed class CodexPanel
    {
        const float W = 888f, H = 554f, Top = 85f, PageW = W - 40f;
        const int Tabs = 4;
        const float ScrollWidth = PageW - 12f;
        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _win, _actRow;
        readonly RectTransform[] _roots = new RectTransform[Tabs]; // one container per tab, rebuilt only while shown
        readonly Text[] _tabText = new Text[Tabs];
        readonly Image[] _tabBar = new Image[Tabs];
        readonly Text[] _actText;
        readonly Text _info;
        readonly ScrollRect _evolutions, _achievements;
        readonly List<GameObject> _bits = new List<GameObject>();
        readonly List<(Image img, string key)> _walkers = new List<(Image, string)>();
        RectTransform _page; // the active tab's container
        public bool Visible { get; private set; }

        int _tab, _act, _stamp = -1;
        float _refresh, _walkT = -1f;
        string _hint = "";

        static readonly string[] TabNames = { "적", "스킬 진화", "공명", "도전 과제" };
        // Opaque dark card colours: the GUI blends in linear space, so even 3% white over the near-black body reads mid-grey.
        static readonly Color Card = new Color(0.075f, 0.068f, 0.062f, 0.95f), CardLit = new Color(0.17f, 0.12f, 0.06f, 0.95f), CardBoss = new Color(0.12f, 0.075f, 0.065f, 0.95f);

        public CodexPanel(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _win = ui.Window("Codex Panel", W, H, "도감", Close, out _, "ui/ui2_window_iron");
            const float tabWidth = (PageW - 18f) / Tabs;
            for (int i = 0; i < Tabs; i++)
            {
                int tab = i;
                float x = 20f + i * (tabWidth + 6f);
                var button = ui.Button(_win, TabNames[i], x, 43f, tabWidth, 30f, () => { _tab = tab; _stamp = -1; });
                _tabText[i] = button.GetComponentInChildren<Text>();
                _tabText[i].fontSize = 17;
                _tabBar[i] = UiKit.Fill(_win, "active tab", x, 72f, tabWidth, 2f, UiKit.Gold);
                _roots[i] = UiKit.Rect(_win, "tab " + TabNames[i], 20f, Top, PageW, H - Top - 46f);
            }
            int acts = EnemyRoster.Acts.Length;
            _actRow = UiKit.Rect(_roots[0], "acts", PageW - acts * 75f, 0f, acts * 75f, 28f);
            _actText = new Text[acts];
            for (int a = 0; a < acts; a++)
            {
                int act = a;
                var button = ui.Button(_actRow, "막 " + EnemyRoster.Acts[a].Numeral, a * 75f, 0f, 71f, 27f, () => { _act = act; _stamp = -1; });
                _actText[a] = button.GetComponentInChildren<Text>();
                _actText[a].fontSize = 15;
            }
            _evolutions = EntryList(_roots[1], "skill entries", H - Top - 89f);
            _achievements = EntryList(_roots[3], "achievements", H - Top - 60f);
            _info = UiKit.Label(_win, "", 20f, H - 45f, PageW, 40f, 15, TextAnchor.MiddleLeft, UiKit.Ink);
            SetVisible(false);
        }

        /// <summary>J: open on the enemy tab, or close.</summary>
        public void Toggle() { if (!Visible) _tab = 0; SetVisible(!Visible); }

        /// <summary>Esc and other panels close it outright.</summary>
        public void Close() { if (Visible) SetVisible(false); }

        void SetVisible(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (v) { _win.SetAsLastSibling(); _act = Mathf.Min(_world.ActLoop, EnemyRoster.Acts.Length - 1); }
            _stamp = -1;
        }

        public void Render(float dt)
        {
            if (!Visible) return;
            var room = _ui.Size;
            _win.localScale = Vector3.one * Mathf.Min(1f, (room.x - 24f) / W, (room.y - 32f) / H);
            _win.anchoredPosition = new Vector2(0f, Mathf.Min(UiKit.Lift(H), (room.y - H * _win.localScale.y) * 0.5f - 16f));
            // Monsters walk in place, eight frames a second.
            float t = Mathf.Floor(Time.unscaledTime * 8f) / 8f;
            if (t != _walkT)
            {
                _walkT = t;
                foreach (var (img, key) in _walkers) img.sprite = _ui.Catalog.GetAnim(key, "walk", 0, t, true, 0.7f, out _);
            }
            _refresh -= dt;
            var h = _world.Hero;
            int stamp = unchecked(_tab * 1000003 + _act * 10007 + h.Evolved.Count * 101 + h.Achieved.Count * 7 + h.TreeNodes.Count + h.LanternColor * 47);
            if (stamp == _stamp && (_refresh > 0f || _tab == 3)) return; // goals change only through the stamp
            _stamp = stamp;
            _refresh = 2f; // kills, practice and resonance counts tick up while it is open
            Rebuild();
        }

        T Keep<T>(T c) where T : Component { _bits.Add(c.gameObject); return c; }

        void Rebuild()
        {
            foreach (var g in _bits) { g.SetActive(false); Object.Destroy(g); }
            _bits.Clear();
            _walkers.Clear();
            _hint = "";
            _page = _roots[_tab];
            for (int i = 0; i < Tabs; i++)
            {
                _tabText[i].color = i == _tab ? UiKit.Gold : UiKit.Ink;
                _tabBar[i].enabled = i == _tab;
                _roots[i].gameObject.SetActive(i == _tab);
            }
            for (int a = 0; a < _actText.Length; a++) _actText[a].color = a == _act ? UiKit.Gold : UiKit.Ink;
            if (_tab == 0) Enemies();
            else if (_tab == 1) Evolutions();
            else if (_tab == 2) Resonances();
            else Achievements();
            _info.text = _hint;
        }

        // ---------- 적 ----------

        void Enemies()
        {
            var act = EnemyRoster.Acts[_act];
            var defs = new List<EnemyDef>(act.Ranks) { act.Elite, act.Boss };
            Keep(UiKit.Label(_page, "막 " + act.Numeral + " · " + act.Name, 0f, 0f, PageW - _actText.Length * 75f - 8f, 28f, 18, TextAnchor.MiddleLeft, UiKit.Gold, title: true));
            _hint = "메달: 100 · 1,000 · 10,000 처치, 메달당 해당 적에게 주는 피해 +1%";
            const float cw = (PageW - 3f * 8f) / 4f, ch = 178f;
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                float x = (i % 4) * (cw + 8f), y = 42f + (i / 4) * (ch + 8f);
                int kills = _world.KillsOf(d.Id);
                int medal = SimWorld.MedalOf(kills);
                bool known = kills > 0, boss = d == act.Boss, elite = d == act.Elite;
                var card = Keep(UiKit.Fill(_page, "enemy card", x, y, cw, ch, boss ? CardBoss : Card));
                card.raycastTarget = true;
                var pool = Keep(UiKit.Fill(_page, "pool", x + 23f, y + 6f, 160f, 140f, new Color(1f, 0.72f, 0.4f, known ? 0.16f : 0.05f)));
                pool.sprite = UiKit.Glow(_ui, 64);
                string key = WorldView.EnemyArt(_ui.Catalog, d.Id, out var tint, out _);
                var img = Keep(_ui.Sprite(_page, _ui.Catalog.Has(key) ? key : "ui/dot", x + (cw - 120f) / 2f, y + 3f, 120f, 120f));
                img.color = known ? tint : new Color(0f, 0f, 0f, 0.9f);
                if (known) _walkers.Add((img, key));
                string name = known ? d.Name : "미발견";
                Keep(UiKit.Label(_page, (boss ? "<color=#ff9a7a>" : elite ? "<color=#ffcf5a>" : "") + name + (boss || elite ? "</color>" : ""),
                    x + 5f, y + 123f, cw - 10f, 27f, 18, TextAnchor.MiddleCenter, UiKit.Ink));
                Keep(UiKit.Label(_page, known ? "처치 " + kills.ToString("N0") + "회" : "", x + 4f, y + 149f, cw - 8f, 22f, 15, TextAnchor.MiddleCenter, UiKit.Ink));
                if (medal > 0)
                {
                    var gem = Keep(_ui.Sprite(_page, "ui/ui2_gem", x + cw - 22f, y + 8f, 14f, 14f));
                    gem.color = medal == 3 ? new Color(1f, 0.83f, 0.4f) : medal == 2 ? new Color(0.85f, 0.88f, 0.95f) : new Color(0.82f, 0.55f, 0.36f);
                }
                if (boss || elite) Keep(UiKit.Label(_page, boss ? "보스" : "정예", x + 8f, y + 7f, 56f, 23f, 15, TextAnchor.UpperLeft, boss ? new Color(1f, 0.6f, 0.48f) : UiKit.Gold));
                var p = card.gameObject.AddComponent<UiPointer>();
                string lore = known ? d.Lore : "아직 처치하지 못했다.";
                p.Enter = () => _info.text = "<color=#e8dcc8>" + name + "</color>  <i>" + lore + "</i>";
                p.Exit = () => _info.text = _hint;
            }
        }

        // ---------- 스킬 진화 ----------

        void Evolutions()
        {
            var h = _world.Hero;
            var cards = new List<TreeNode>();
            foreach (var n in SkillTree.For(h.ClassId).Nodes) if (n.Kind == TreeNodeKind.Evolution) cards.Add(n);
            int done = 0;
            foreach (var n in cards) if (SkillTree.Has(h, n.Id)) done++;
            Keep(UiKit.Label(_page, "진화 조건 · 숙련 " + SkillTree.EvoMastery + "   ·   스킬 트리 진화 칸 습득",
                0f, 0f, PageW - 130f, 29f, 16, TextAnchor.MiddleLeft, UiKit.Ink));
            Keep(UiKit.Label(_page, done + " / " + cards.Count, PageW - 124f, 0f, 124f, 29f, 18, TextAnchor.MiddleRight, UiKit.Gold));
            const float cw = (ScrollWidth - 8f) / 2f, ch = 72f;
            _page = ScrollGrid(_evolutions, cards.Count, ch);
            for (int i = 0; i < cards.Count; i++)
            {
                var node = cards[i];
                var skill = SkillBook.Get(node.SkillId);
                if (skill == null) continue;
                var evo = skill.EvolveTo != null ? SkillBook.Get(skill.EvolveTo) : null;
                float x = (i % 2) * (cw + 8f), y = i / 2 * (ch + 8f);
                bool taken = SkillTree.Has(h, node.Id);
                int mastery = SkillTree.MasteryOf(h, node.SkillId);
                var card = Keep(UiKit.Fill(_page, "evo card", x, y, cw, ch, taken ? CardLit : Card));
                card.raycastTarget = true;
                Keep(UiKit.Fill(_page, "edge", x, y + ch - 1f, cw, 1f, taken ? new Color(1f, 0.8f, 0.4f, 0.5f) : UiKit.Line));
                Icon("icon/skill_" + skill.Id, x + 12f, y + 20f, Color.white);
                Keep(UiKit.Label(_page, "→", x + 46f, y + 22f, 20f, 24f, 15, TextAnchor.MiddleCenter, UiKit.Ink));
                Icon("icon/skill_" + (evo?.Id ?? skill.Id), x + 69f, y + 20f, taken ? Color.white : new Color(0.55f, 0.55f, 0.52f), "icon/skill_" + skill.Id);
                Frame(x + 69f, y + 20f, 32f, 32f, taken ? UiKit.Gold : UiKit.Dim);
                if (!taken) Lock(x + 90f, y + 40f);
                string evoName = evo?.Name ?? skill.Name;
                Keep(UiKit.Label(_page, skill.Name + " → " + evoName, x + 114f, y + 5f, cw - 123f, 25f, 17, TextAnchor.MiddleLeft, taken ? UiKit.Gold : UiKit.Ink));
                float k = Mathf.Clamp01(mastery / (float)SkillTree.EvoMastery);
                Keep(UiKit.Fill(_page, "bar back", x + 114f, y + 35f, cw - 130f, 4f, new Color(0.23f, 0.2f, 0.17f)));
                Keep(UiKit.Fill(_page, "bar", x + 114f, y + 35f, (cw - 130f) * k, 4f, k >= 1f ? UiKit.Gold : new Color(0.6f, 0.8f, 1f)));
                string state = taken ? "<color=#9fd28a>진화 완료</color>" : mastery >= SkillTree.EvoMastery ? "<color=#ffcf5a>트리에서 습득 가능</color>" : "숙련 " + mastery + " / " + SkillTree.EvoMastery;
                Keep(UiKit.Label(_page, state, x + 114f, y + 45f, cw - 122f, 20f, 15, TextAnchor.MiddleLeft, UiKit.Ink));
                var p = card.gameObject.AddComponent<UiPointer>();
                p.Enter = () => _info.text = "<color=#ffcf5a>" + evoName + "</color>  " + skill.Name + "의 진화 · 숙련 " + mastery + " / " + SkillTree.EvoMastery;
                p.Exit = () => _info.text = _hint;
            }
        }

        void Frame(float x, float y, float w, float h, Color c)
        {
            Keep(UiKit.Fill(_page, "frame", x, y, w, 1f, c));
            Keep(UiKit.Fill(_page, "frame", x, y + h - 1f, w, 1f, c));
            Keep(UiKit.Fill(_page, "frame", x, y, 1f, h, c));
            Keep(UiKit.Fill(_page, "frame", x + w - 1f, y, 1f, h, c));
        }

        /// <summary>A small lock drawn from rectangles (no lock art, and the font may not carry the glyph).</summary>
        void Lock(float x, float y)
        {
            var c = new Color(0.86f, 0.82f, 0.74f);
            Keep(UiKit.Fill(_page, "lock shackle", x + 2f, y, 5f, 1f, c));
            Keep(UiKit.Fill(_page, "lock shackle", x + 2f, y, 1f, 4f, c));
            Keep(UiKit.Fill(_page, "lock shackle", x + 6f, y, 1f, 4f, c));
            Keep(UiKit.Fill(_page, "lock back", x - 1f, y + 4f, 11f, 8f, new Color(0f, 0f, 0f, 0.7f)));
            Keep(UiKit.Fill(_page, "lock body", x, y + 5f, 9f, 6f, c));
        }

        /// <summary>An evolution without its own art borrows its base skill's (a white square read as unfinished, UX audit #23).</summary>
        void Icon(string key, float x, float y, Color tint, string fallback = null)
        {
            string use = _ui.Catalog.Has(key) ? key : fallback != null && _ui.Catalog.Has(fallback) ? fallback : null;
            if (use == null) return;
            var img = Keep(_ui.Sprite(_page, use, x, y, 32f, 32f));
            img.color = tint;
        }

        // ---------- 공명 ----------

        void Resonances()
        {
            var h = _world.Hero;
            Keep(UiKit.Label(_page, "공명 숙련", 0f, 0f, 200f, 28f, 19, TextAnchor.UpperLeft, UiKit.Gold, title: true));
            Keep(UiKit.Label(_page, "횟수를 채우면 그 공명의 피해가 I단계 +15%, II단계부터 +30%", 0f, 32f, PageW, 26f, 16, TextAnchor.UpperLeft, UiKit.Ink));
            var res = new[] { Resonance.Shatter, Resonance.Overload, Resonance.Plague, Resonance.Devour, Resonance.Collapse };
            int[] steps = { 300, 2000, 10000 }; // Elements.MasteryTier's thresholds
            string[] roman = { "I", "II", "III" };
            const float rh = 63f, bx = 235f, bw = 427f;
            for (int i = 0; i < res.Length; i++)
            {
                float y = 70f + i * (rh + 7f);
                int n = h.ResonanceCounts[(int)res[i]];
                int tier = Elements.MasteryTier(n);
                Keep(UiKit.Fill(_page, "res card", 0f, y, PageW, rh, tier > 0 ? CardLit : Card));
                Keep(UiKit.Label(_page, (tier > 0 ? "<color=#ffcf5a>" : "<color=#cfc6b8>") + FxView.ResonanceName(res[i]) + "</color>",
                    16f, y + 7f, 210f, 25f, 18, TextAnchor.UpperLeft, UiKit.Ink));
                Keep(UiKit.Label(_page, tier == 0 ? "단계 없음" : roman[tier - 1] + "단계 · 피해 +" + (tier == 1 ? 15 : 30) + "%", 16f, y + 35f, 210f, 22f, 15, TextAnchor.UpperLeft,
                    tier > 0 ? UiKit.Gold : UiKit.Ink));
                float k = tier >= 3 ? 1f : Mathf.Clamp01(n / (float)steps[tier]);
                Keep(UiKit.Fill(_page, "bar back", bx, y + 16f, bw, 6f, new Color(0f, 0f, 0f, 0.6f)));
                Keep(UiKit.Fill(_page, "bar", bx, y + 16f, bw * k, 6f, tier >= 3 ? UiKit.Gold : new Color(0.6f, 0.8f, 1f)));
                Keep(UiKit.Label(_page, tier >= 3 ? "최대 단계" : n.ToString("N0") + " / " + steps[tier].ToString("N0"), bx, y + 31f, bw, 23f, 16, TextAnchor.UpperLeft, UiKit.Ink));
                if (tier < 3)
                    Keep(UiKit.Label(_page, "→ " + roman[tier] + "단계", bx + bw + 8f, y + 10f, PageW - bx - bw - 16f, 28f, 16, TextAnchor.UpperRight, UiKit.Ink));
            }
        }

        ScrollRect EntryList(RectTransform parent, string name, float height)
        {
            var scroll = UiKit.ReadingColumn(parent, name, 0f, 39f, ScrollWidth, height);
            var track = UiKit.Fill(parent, "scroll track", PageW - 8f, 39f, 8f, height, new Color(0.16f, 0.14f, 0.13f));
            track.raycastTarget = true;
            var thumb = UiKit.Fill(track.transform, "scroll handle", 0f, 0f, 0f, 0f, new Color(0.62f, 0.48f, 0.32f));
            thumb.rectTransform.anchorMin = Vector2.zero;
            thumb.rectTransform.anchorMax = Vector2.one;
            thumb.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = thumb.rectTransform;
            bar.targetGraphic = thumb;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        RectTransform ScrollGrid(ScrollRect scroll, int count, float cardHeight)
        {
            float height = ((count + 1) / 2) * (cardHeight + 8f) - 8f;
            var grid = Keep(UiKit.Rect(scroll.content, "entries", 0f, 0f, ScrollWidth, height));
            grid.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return grid;
        }

        // ---------- 도전 과제 ----------

        void Achievements()
        {
            var h = _world.Hero;
            var all = SimWorld.Achievements;
            int done = 0;
            foreach (var a in all) if (h.Achieved.Contains(a.Id)) done++;
            Keep(UiKit.Label(_page, "도전 과제  " + done + " / " + all.Length, 0f, 0f, 300f, 29f, 18, TextAnchor.MiddleLeft, UiKit.Gold));
            Keep(UiKit.Label(_page, "등불 색 [X]: " + SimWorld.LanternColors[h.LanternColor].name,
                300f, 0f, PageW - 300f, 29f, 16, TextAnchor.MiddleRight, UiKit.Ink));
            const float cw = (ScrollWidth - 8f) / 2f, ch = 68f;
            _page = ScrollGrid(_achievements, all.Length, ch);
            for (int i = 0; i < all.Length; i++)
            {
                var a = all[i];
                bool ok = h.Achieved.Contains(a.Id);
                float x = i % 2 * (cw + 8f), y = i / 2 * (ch + 8f);
                Keep(UiKit.Fill(_page, "goal", x, y, cw, ch, ok ? CardLit : Card));
                var mark = Keep(UiKit.Fill(_page, "mark", x + 12f, y + 15f, 12f, 12f, ok ? UiKit.Gold : new Color(0.3f, 0.28f, 0.26f)));
                mark.sprite = UiKit.Diamond(_ui, 14);
                Keep(UiKit.Label(_page, ok ? "<color=#ffcf5a>" + a.Name + "</color>" : a.Name, x + 35f, y + 7f, cw - 46f, 25f, 18, TextAnchor.UpperLeft, UiKit.Ink));
                Keep(UiKit.Label(_page, a.Text + (a.Lantern > 0 ? " · 등불 색 " + SimWorld.LanternColors[a.Lantern].name : ""), x + 35f, y + 34f, cw - 46f, 31f, 15, TextAnchor.UpperLeft, UiKit.Ink));
            }
        }
    }
}
