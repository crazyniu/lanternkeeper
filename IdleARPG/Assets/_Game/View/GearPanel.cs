using System;
using System.Collections.Generic;
using System.Text;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>Equipped gear, bag items by slot, and the rune hoard share one inventory window.</summary>
    public sealed class GearPanel
    {
        const float W = 596f, H = 594f, Cell = 50f, Pitch = 55f;
        const int Cols = Bag.Cols, Rows = Bag.Capacity / Bag.Cols;
        static readonly Slot?[] Parts = { null, Slot.Weapon, Slot.Helm, Slot.Armor, Slot.Gloves, Slot.Boots, Slot.Belt, Slot.Ring, Slot.Amulet };
        readonly Button[] _parts = new Button[Parts.Length];
        readonly List<Item> _filtered = new List<Item>(Bag.Capacity);
        int _part;

        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _win, _bagContent;
        readonly Text _bagCount, _ash, _emptyPart;
        readonly Image _hero;
        readonly SlotView[] _spots = new SlotView[9];
        readonly List<SlotView> _cells = new List<SlotView>();
        readonly RectTransform _doll;
        // 자동 분해 (희승 11-22): off, or every drop up to common / magic / rare goes to ash as it falls.
        readonly Button[] _junk = new Button[4];
        static readonly string[] JunkNames = { "끔", "일반", "마법 이하", "희귀 이하" };
        readonly Text _hint;
        readonly GameObject _undoButton;
        readonly Button[] _autoEquip = new Button[2];
        RectTransform _legend, _settings;
        /// <summary>When a one-off message in the hint line gives way to the hand controls again (0 = none up).</summary>
        float _hintUntil;
        readonly ItemTooltip _tip, _compare;
        readonly HashSet<int> _seen = new HashSet<int>();
        public bool Visible { get; private set; }

        // ---------- 룬 보관함 (재기획 §5.7) ----------
        RectTransform _bagView, _runePage;
        bool _runeTab;
        Text _bagTabText, _runeTabText;
        Image _bagTabBar, _runeTabBar;
        RectTransform _bagHead;
        readonly Image[] _runeIcon = new Image[Runes.Count];
        readonly Text[] _runeCount = new Text[Runes.Count];
        readonly Text[] _wordName = new Text[Runes.Words.Length];
        readonly Text[] _recipes = new Text[Runes.Words.Length];
        Text _runeInfo;

        /// <summary>Each rune's colour (its element where it has one).</summary>
        static Color RuneColor(Rune r)
        {
            switch (r)
            {
                case Rune.Ash: return new Color(1f, 0.55f, 0.25f);
                case Rune.Frost: return new Color(0.6f, 0.85f, 1f);
                case Rune.Thunder: return new Color(1f, 0.92f, 0.4f);
                case Rune.Rot: return new Color(0.6f, 0.9f, 0.35f);
                case Rune.Void: return new Color(0.72f, 0.5f, 1f);
                case Rune.Lantern: return new Color(1f, 0.88f, 0.62f);
                case Rune.Oath: return new Color(1f, 0.8f, 0.35f);
                case Rune.Blood: return new Color(0.95f, 0.3f, 0.3f);
                case Rune.Star: return new Color(0.8f, 0.78f, 1f);
                case Rune.Wind: return new Color(0.5f, 0.95f, 0.8f);
                case Rune.Bone: return new Color(0.92f, 0.88f, 0.78f);
                default: return new Color(0.62f, 0.68f, 0.8f); // 문
            }
        }

        Button ActionButton(Transform parent, string label, float x, float y, float width, float height, Action click, int size = 16)
        {
            var button = _ui.Button(parent, label, x, y, width, height, click);
            button.GetComponentInChildren<Text>().fontSize = size;
            return button;
        }

        void BuildRunePage()
        {
            var bagTab = ActionButton(_win, "장비", 24f, 40f, 100f, 29f, () => ShowRunes(false));
            var runeTab = ActionButton(_win, "룬 보관함", 130f, 40f, 126f, 29f, () => ShowRunes(true));
            _bagTabText = bagTab.GetComponentInChildren<Text>();
            _runeTabText = runeTab.GetComponentInChildren<Text>();
            UiKit.Fill(_win, "tabs", 24f, 70f, W - 48f, 1f, UiKit.Line);
            _bagTabBar = UiKit.Fill(_win, "active tab", 24f, 68f, 100f, 2f, UiKit.Gold);
            _runeTabBar = UiKit.Fill(_win, "active tab", 130f, 68f, 126f, 2f, UiKit.Gold);

            _runePage = UiKit.Rect(_win, "rune page", 24f, 84f, W - 48f, 490f);
            UiKit.Label(_runePage, "보유 룬", 0f, 0f, 220f, 28f, 18, color: UiKit.Gold, title: true);
            UiKit.Label(_runePage, "룬어", 254f, 0f, 200f, 28f, 18, color: UiKit.Gold, title: true);
            UiKit.Fill(_runePage, "divider", 239f, 2f, 1f, 432f, UiKit.Line);
            for (int i = 1; i < Runes.Count; i++)
            {
                float x = (i - 1) % 2 * 116f, y = 35f + (i - 1) / 2 * 58f;
                var rune = (Rune)i;
                int index = i;
                var cell = UiKit.Fill(_runePage, "rune", x, y, 110f, 51f, new Color(0.095f, 0.082f, 0.078f));
                cell.raycastTarget = true;
                _runeIcon[i] = _ui.Sprite(cell.transform, "icon/item_rune", 6f, 8f, 34f, 34f);
                UiKit.Label(cell.transform, Runes.Name(rune), 44f, 4f, 65f, 25f, 16, TextAnchor.MiddleLeft);
                _runeCount[i] = UiKit.Label(cell.transform, "", 45f, 27f, 64f, 21f, 14, TextAnchor.MiddleLeft, UiKit.Gold);
                var pointer = cell.gameObject.AddComponent<UiPointer>();
                pointer.Enter = () =>
                {
                    var (stat, value) = Runes.StatOf(rune);
                    _runeInfo.text = Runes.Name(rune) + " 룬   " + ItemStyle.Line(new AffixRoll { Stat = stat, Value = value }, false)
                        + "   보유 " + _world.Bag.RuneCounts[index];
                };
                pointer.Exit = () => _runeInfo.text = RuneHint;
                pointer.LeftClick = () => Hold(rune);
            }

            for (int w = 0; w < Runes.Words.Length; w++)
            {
                int captured = w;
                float y = 33f + w * 40f;
                var row = UiKit.Fill(_runePage, "runeword", 254f, y, 294f, 39f, new Color(0.1f, 0.088f, 0.079f, w % 2 == 0 ? 1f : 0.42f));
                row.raycastTarget = true;
                _wordName[w] = UiKit.Label(row.transform, "", 8f, 0f, 277f, 21f, 16, TextAnchor.MiddleLeft);
                _recipes[w] = UiKit.Label(row.transform, "", 8f, 20f, 277f, 18f, 14, TextAnchor.MiddleLeft, UiKit.Ink);
                var pointer = row.gameObject.AddComponent<UiPointer>();
                pointer.Enter = () => _runeInfo.text = Runes.Words[captured].Name + "   " + Runes.Words[captured].Text
                    + "   소켓 " + Runes.Words[captured].Recipe.Length + "칸 장비";
                pointer.Exit = () => _runeInfo.text = RuneHint;
            }
            UiKit.Fill(_runePage, "foot", 0f, 443f, 548f, 1f, UiKit.Line);
            _runeInfo = UiKit.Label(_runePage, RuneHint, 0f, 453f, 548f, 40f, 15, color: UiKit.Ink);
            _runePage.gameObject.SetActive(false);
        }

        const string RuneHint = "룬을 클릭해 집은 뒤 장비를 클릭하면 빈 소켓에 꽂힙니다";
        /// <summary>The hand controls, told once in the "?" box (11-24: a line at the window's foot every time it opened).</summary>
        const string HandControls = "클릭 · 우클릭: 장착 · Shift+클릭: 잠금 · Ctrl+클릭: 분해 · Z: 분해 되돌리기";
        /// <summary>The foot line is empty unless it has something to say (a held rune, a refusal, an undo).</summary>
        const string HandHint = "";

        /// <summary>A rune picked from the hoard, waiting for a piece of gear to be clicked (Diablo: the rune on the cursor).</summary>
        Rune _held = Rune.None;

        void Hold(Rune r)
        {
            if (_world.Bag.RuneCounts[(int)r] <= 0) { _runeInfo.text = Runes.Name(r) + " 룬이 없습니다"; return; }
            _held = r;
            ShowRunes(false);
            _hint.text = "<color=#" + ColorUtility.ToHtmlStringRGB(RuneColor(r)) + ">" + Runes.Name(r) + " 룬</color>을 꽂을 장비를 클릭하세요 · 우클릭: 취소";
        }

        void Release()
        {
            _held = Rune.None;
            _hint.text = HandHint;
        }

        void SocketHeld(SlotView cell)
        {
            var it = cell.Item;
            if (it == null) return;
            if (it.Sockets == 0) { Hover(cell, Array.IndexOf(_spots, cell) >= 0, "<color=#ffb070>소켓이 없는 장비입니다</color>"); return; }
            if (it.RuneSlots.Count >= it.Sockets) { Hover(cell, Array.IndexOf(_spots, cell) >= 0, "<color=#ffb070>소켓이 모두 찼습니다</color>"); return; }
            if (!_world.SocketRune(it, _held)) return;
            Release();
            Changed();
            Hover(cell, Array.IndexOf(_spots, cell) >= 0);
        }

        void ShowRunes(bool on)
        {
            _runeTab = on;
            _bagView.gameObject.SetActive(!on);
            _doll.gameObject.SetActive(!on);
            _bagHead.gameObject.SetActive(!on);
            _runePage.gameObject.SetActive(on);
            if (on)
            {
                _tip.Hide();
                _compare.Hide();
                _hovered = null;
                foreach (var cell in _cells) cell.ClearHover();
                foreach (var cell in _spots) cell.ClearHover();
            }
            _runeInfo.text = RuneHint;
            _stamp = -1;
        }

        void RebuildRunes()
        {
            var counts = _world.Bag.RuneCounts;
            var h = _world.Hero;
            for (int i = 1; i < Runes.Count; i++)
            {
                int n = counts[i];
                // Seen = in the hoard now, or part of a runeword already found.
                bool seen = n > 0;
                if (!seen) foreach (var w in Runes.Words) if (h.RunewordsFound.Contains(w.Id) && Array.IndexOf(w.Recipe, (Rune)i) >= 0) seen = true;
                var c = RuneColor((Rune)i);
                _runeIcon[i].color = seen ? Color.Lerp(Color.white, c, 0.55f) : new Color(0.40f, 0.36f, 0.32f, 0.85f);
                _runeCount[i].text = "×" + n;
            }
            var equipped = new HashSet<string>();
            foreach (var it in h.Gear.Spots) if (it?.Runeword != null) equipped.Add(it.Runeword.Id);
            for (int w = 0; w < Runes.Words.Length; w++)
            {
                var def = Runes.Words[w];
                bool worn = equipped.Contains(def.Id);
                var left = (int[])counts.Clone();
                int have = 0;
                var recipe = new StringBuilder();
                for (int c = 0; c < def.Recipe.Length; c++)
                {
                    int r = (int)def.Recipe[c];
                    bool lit = worn || left[r] > 0;
                    if (!worn && left[r] > 0) left[r]--;
                    if (lit) have++;
                    if (c > 0) recipe.Append("  ·  ");
                    recipe.Append("<color=").Append(lit ? "#F2D39A" : "#ABA398").Append(">")
                        .Append(Runes.Name(def.Recipe[c])).Append("</color>");
                }
                _recipes[w].text = recipe.ToString();
                bool found = h.RunewordsFound.Contains(def.Id);
                string state = worn ? "  <color=#9fd28a>장착 중</color>" : "  <color=#8a8178>(" + have + "/" + def.Recipe.Length + ")</color>";
                _wordName[w].text = (found ? "<color=#ffcf5a>" + def.Name + "</color>" : def.Name) + state;
            }
        }

        int _stamp = -1;
        SlotView _hovered;
        int _salvageArmedUid = -1;
        float _salvageArmedAt;

        static readonly EquipSpot[] DollOrder =
        {
            EquipSpot.Weapon, EquipSpot.Helm, EquipSpot.Armor, EquipSpot.Gloves, EquipSpot.Boots,
            EquipSpot.Belt, EquipSpot.Amulet, EquipSpot.Ring1, EquipSpot.Ring2,
        };


        public GearPanel(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _win = ui.Window("Gear Panel", W, H, "가방", Toggle, out var title, "ui/ui2_window_iron");
            title.fontSize = 21;
            var settings = ActionButton(_win, "설정", W - 176f, 5f, 64f, 25f, ToggleSettings, 15);
            Tip(settings.gameObject, "설정: 자동 장착 · 자동 분해");
            var help = ActionButton(_win, "조작법", W - 108f, 5f, 72f, 25f, ToggleLegend, 15);
            Tip(help.gameObject, "등급 색 · 화살표 · 조작법");

            _doll = UiKit.Rect(_win, "equipped", 24f, 82f, W - 48f, 166f);
            UiKit.Fill(_doll, "portrait", 0f, 0f, 106f, 160f, new Color(0.10f, 0.082f, 0.07f));
            var pool = UiKit.Fill(_doll, "light pool", 6f, 9f, 94f, 105f, new Color(1f, 0.73f, 0.38f, 0.32f));
            pool.sprite = UiKit.Glow(ui, 64);
            ui.Sprite(_doll, "ui/ui2_plinth", 14f, 88f, 78f, 27f);
            _hero = ui.Sprite(_doll, "hero/" + world.Hero.ClassId, 10f, 12f, 86f, 86f);
            UiKit.Label(_doll, SkillBook.ClassName(world.Hero.ClassId), 2f, 119f, 102f, 29f, 16, TextAnchor.MiddleCenter, UiKit.Gold);
            for (int i = 0; i < DollOrder.Length; i++)
            {
                var spot = DollOrder[i];
                float x = 115f + i % 5 * 86f, y = i / 5 * 82f;
                var sv = new SlotView(ui, _doll, x + 15f, y, 52f, 52f, SlotStyle.Socket, "ui/ui2_cell", "ui/ui2_cell_hover", slicedFrame: true, iconSize: 42f);
                string slotName = spot == EquipSpot.Ring1 ? "반지 1" : spot == EquipSpot.Ring2 ? "반지 2" : ItemStyle.SpotName(spot);
                UiKit.Label(_doll, slotName, x, y + 55f, 82f, 21f, 15, TextAnchor.MiddleCenter, UiKit.Ink);
                _spots[(int)spot] = sv;
                var captured = sv;
                sv.Pointer.Enter += () => Hover(captured, worn: true);
                sv.Pointer.Exit += () => Unhover(captured);
                sv.Pointer.LeftClick += () =>
                {
                    if (_held != Rune.None) { SocketHeld(captured); return; }
                    if (Shift && captured.Item != null) { _world.ToggleLock(captured.Item.Uid); Changed(); }
                };
                sv.Pointer.RightClick += () => { if (_held != Rune.None) Release(); };
            }

            const float bx = 24f, by = 327f, bw = Pitch * (Cols - 1) + Cell;
            _bagHead = UiKit.Rect(_win, "bag tools", 0f, 0f, W, H);
            UiKit.Fill(_bagHead, "section", bx, 249f, W - 48f, 1f, UiKit.Line);
            _bagCount = UiKit.Label(_bagHead, "", bx, 254f, 259f, 29f, 17, TextAnchor.MiddleLeft, UiKit.Ink);
            var undo = ActionButton(_bagHead, "직전 교체 되돌리기", 304f, 253f, 124f, 27f, Undo, 14);
            _undoButton = undo.gameObject;
            var undoHover = undo.gameObject.AddComponent<UiPointer>();
            undoHover.Enter = () => { if (_held == Rune.None) { _hint.text = UndoPreview(); _hintUntil = 0f; } };
            undoHover.Exit = () => { if (_held == Rune.None && _hintUntil <= 0f) _hint.text = HandHint; };
            var sort = ActionButton(_bagHead, "정렬", 434f, 253f, 51f, 27f, SortBag, 15);
            Tip(sort.gameObject, "좋은 것부터: ▲ · ⇄ · 등급 순");
            var salvage = ActionButton(_bagHead, "일괄 분해", 491f, 253f, 81f, 27f, SalvageAll, 15);
            salvage.GetComponentInChildren<Text>().color = new Color(1f, 0.65f, 0.56f);
            Tip(salvage.gameObject, "잠근 것 · ★ · 전설 이상은 남기고 분해");

            for (int i = 0; i < Parts.Length; i++)
            {
                int part = i;
                string label = Parts[i].HasValue ? ItemTooltip.SlotName(Parts[i].Value) : "전체";
                _parts[i] = ActionButton(_bagHead, label, bx + i * 61f, 288f, 58f, 28f, () => SelectPart(part), 15);
            }
            _bagView = UiKit.Rect(_win, "bag view", bx, by, bw, Pitch * Rows);
            _bagContent = UiKit.Rect(_bagView, "bag cells", 0f, 0f, bw, Pitch * Rows);
            _emptyPart = UiKit.Label(_bagView, "이 부위의 장비가 없습니다", 0f, 46f, bw, 40f, 17, TextAnchor.MiddleCenter, UiKit.Ink);
            for (int i = 0; i < Bag.Capacity; i++) AddCell();

            ui.Sprite(_win, "icon/item_gold", W - 54f, 42f, 25f, 25f);
            _ash = UiKit.Label(_win, "", 324f, 41f, 210f, 26f, 16, TextAnchor.MiddleRight, UiKit.Gold);
            _hint = UiKit.Label(_bagHead, HandHint, bx, 551f, W - 48f, 37f, 15, TextAnchor.UpperLeft, UiKit.Ink);
            BuildRunePage();
            BuildSettings();

            _tip = new ItemTooltip(ui, "Item Tooltip");
            _compare = new ItemTooltip(ui, "Compare Tooltip");
            foreach (var it in world.Bag.Items) _seen.Add(it.Uid);
            SetVisible(false);
        }

        static bool Shift
        {
            get
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                return kb != null && kb.shiftKey.isPressed;
            }
        }

        static bool Ctrl
        {
            get
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                return kb != null && kb.ctrlKey.isPressed;
            }
        }

        public void Toggle() => SetVisible(!Visible);

        void SetVisible(bool v)
        {
            if (Visible && !v) foreach (var it in _world.Bag.Items) _seen.Add(it.Uid); // closing marks the bag as seen
            Visible = v;
            _win.gameObject.SetActive(v);
            if (!v)
            {
                if (_held != Rune.None) Release();
                if (_legend != null) _legend.gameObject.SetActive(false);
                _settings.gameObject.SetActive(false);
                if (_confirm != null) _confirm.gameObject.SetActive(false);
                _tip.Hide();
                _compare.Hide();
                _hovered = null;
                foreach (var c in _cells) c.ClearHover();
                foreach (var s in _spots) s.ClearHover();
            }
            else _win.SetAsLastSibling();
            _stamp = -1;
        }

        /// <summary>The name of an 자동 분해 step (−1 off … <see cref="SimWorld.AutoSalvageMax"/>).</summary>
        public static string SalvageName(int step) => JunkNames[Mathf.Clamp(step + 1, 0, JunkNames.Length - 1)];

        /// <summary>F: the next 자동 분해 step (끔 → 일반 → 마법 이하 → 희귀 이하 → 끔).</summary>
        public void CycleFilter()
        {
            _world.AutoSalvage = _world.AutoSalvage >= SimWorld.AutoSalvageMax ? -1 : _world.AutoSalvage + 1;
            Changed();
        }

        /// <summary>Raised after a hand change (equip, lock, salvage, sort, filter) so the game saves soon.</summary>
        public Action OnChanged;

        void Changed()
        {
            _stamp = -1;
            OnChanged?.Invoke();
        }

        // ---------- per frame ----------

        public void Render(bool characterOpen = false)
        {
            if (!Visible) return;
            var room = _ui.Size;
            float scale = Mathf.Min(1f, Mathf.Min((room.x - 24f) / W, (room.y - 32f) / H));
            _win.localScale = Vector3.one * scale;
            float x = characterOpen ? (room.x - W * scale) * 0.5f - 20f : 0f;
            _win.anchoredPosition = new Vector2(x,
                Mathf.Min(UiKit.Lift(H), (room.y - H * scale) * 0.5f - 16f));
            float t = Time.unscaledTime;
            // The hero breathes on the plinth (facing the viewer).
            _hero.sprite = _ui.Catalog.GetAnim("hero/" + _world.Hero.ClassId, "idle", 0, t, true, 1f, out _);
            foreach (var c in _cells) if (c.Root.gameObject.activeSelf) c.Tick(t);
            if (_hintUntil > 0f && t > _hintUntil) { _hintUntil = 0f; if (_held == Rune.None) _hint.text = HandHint; }
            int stamp = Stamp();
            if (stamp == _stamp) return;
            _stamp = stamp;
            Rebuild();
            if (_hovered != null) Hover(_hovered, Array.IndexOf(_spots, _hovered) >= 0); // a drop or swap under the cursor
        }

        int Stamp()
        {
            unchecked
            {
                var h = _world.Hero;
                int s = 17;
                foreach (var it in _world.Bag.Items) s = s * 31 + it.Uid * (it.Locked ? 3 : 1) + it.RuneSlots.Count * 7 + it.Masterwork;
                foreach (var it in h.Gear.Spots)
                    s = s * 31 + (it == null ? 0 : it.Uid * (it.Locked ? 3 : 1) + it.RuneSlots.Count * 7 + it.Masterwork);
                // Level, ember, talents and runewords move the numbers without touching an item (review 11-21).
                s = s * 31 + h.Level;
                s = s * 31 + h.EmberLevel;
                s = s * 31 + Mathf.RoundToInt(h.Stats.MaxHp);
                s = s * 31 + Mathf.RoundToInt(h.Stats.Damage * 10f);
                s = s * 31 + h.IntegratedLevel;
                s = s * 31 + h.WickLevel;
                s = s * 31 + _world.AutoSalvage;
                s = s * 31 + (_world.AutoEquip ? 1 : 0);
                s = s * 31 + (_world.CanUndoAutoEquip ? 1 : 0);
                s = s * 31 + _world.Bag.AshShards;
                s = s * 31 + (_runeTab ? 1 : 0);
                foreach (int n in _world.Bag.RuneCounts) s = s * 31 + n;
                s = s * 31 + h.RunewordsFound.Count;
                return s;
            }
        }

        void Rebuild()
        {
            var h = _world.Hero;
            _undoButton.SetActive(_world.CanUndoAutoEquip && !_runeTab);

            foreach (var spot in DollOrder) _spots[(int)spot].Show(h.Gear.Spots[(int)spot], EmptyIcon(spot));

            var bag = _world.Bag.Items;
            Slot? filter = Parts[_part];
            _filtered.Clear();
            foreach (var item in bag)
                if (!filter.HasValue || item.Slot == filter.Value) _filtered.Add(item);
            _emptyPart.enabled = filter.HasValue && _filtered.Count == 0;
            bool nearFull = bag.Count >= NearFull;
            // Orange from 36 and a word when full (critique 6: 40/40 said nothing); the ⚙ box says what a full bag does.
            string capacity = "가방  " + bag.Count + " / " + Bag.Capacity + (bag.Count >= Bag.Capacity ? "  가득 참" : "");
            _bagCount.text = filter.HasValue ? ItemTooltip.SlotName(filter.Value) + "  " + _filtered.Count + "    " + capacity : capacity;
            _bagCount.color = nearFull ? Warn : UiKit.Ink;
            for (int i = 0; i < Parts.Length; i++)
            {
                var label = _parts[i].GetComponentInChildren<Text>();
                label.color = _part == i ? UiKit.Gold : UiKit.Ink;
                var colors = _parts[i].colors;
                colors.normalColor = colors.selectedColor = _part == i ? new Color(0.31f, 0.22f, 0.12f) : new Color(0.09f, 0.08f, 0.075f);
                _parts[i].colors = colors;
            }
            for (int i = 0; i < _cells.Count; i++)
            {
                var cell = _cells[i];
                cell.Root.gameObject.SetActive(!filter.HasValue || i < _filtered.Count);
                if (i >= _filtered.Count)
                {
                    // An emptied place gets no pointer exit: forget its item, and drop the tooltip if it was the one hovered.
                    cell.Show(null, null);
                    cell.Clear();
                    if (_hovered == cell) { _hovered = null; _tip.Hide(); _compare.Hide(); }
                    continue;
                }
                var it = _filtered[i];
                // The same compare the tooltip and auto-equip use (UX plan §3.0 다): a cell's arrow never disagrees with them.
                var arrow = HeroStats.Compare(h, it).Arrow;
                // Only what is worth a look gets a mark, as in Diablo IV (critique 5: a red ▼ on all forty cells was noise):
                // ▲▲ ▲ better, ⇄ a trade; weaker and the same carry none.
                var mark = arrow == GearArrow.Down ? GearArrow.Same : arrow;
                cell.Show(it, null, mark, !_seen.Contains(it.Uid), usable: arrow != GearArrow.Locked, showSame: false);
            }

            // The ⚙ box: the chosen step of each choice gets a bright body and a ✓, not only brighter text (UX plan A7 ⑥).
            for (int i = 0; i < _junk.Length; i++) Choice(_junk[i], JunkNames[i], _world.AutoSalvage == i - 1);
            Choice(_autoEquip[0], "켬", _world.AutoEquip);
            Choice(_autoEquip[1], "끔", !_world.AutoEquip);
            _ash.text = "잿 파편   " + _world.Bag.AshShards.ToString("N0");
            if (_runeTab) RebuildRunes();
            _bagTabText.color = _runeTab ? UiKit.Dim : UiKit.Gold;
            _runeTabText.color = _runeTab ? UiKit.Gold : UiKit.Dim;
            _bagTabBar.enabled = !_runeTab;
            _runeTabBar.enabled = _runeTab;
        }

        void SelectPart(int part)
        {
            _part = part;
            if (_hovered != null) Unhover(_hovered);
            _stamp = -1;
        }

        void AddCell()
        {
            int i = _cells.Count;
            var cell = new SlotView(_ui, _bagContent, (i % Cols) * Pitch, (i / Cols) * Pitch, Cell, Cell, SlotStyle.Cell, "ui/ui2_cell", "ui/ui2_cell_hover", iconSize: 40f);
            cell.Pointer.Enter += () => Hover(cell, worn: false);
            cell.Pointer.Exit += () => Unhover(cell);
            cell.Pointer.LeftClick += () => ClickBag(cell);
            cell.Pointer.RightClick += () => RightClickBag(cell);
            _cells.Add(cell);
        }

        // ---------- hand actions ----------

        void ClickBag(SlotView cell)
        {
            var it = cell.Item;
            if (it == null) return;
            if (_held != Rune.None) { SocketHeld(cell); return; }
            if (Ctrl) { SalvageOne(cell); return; }
            if (Shift) _world.ToggleLock(it.Uid);
            else if (!EquipCell(cell)) return;
            _seen.Add(it.Uid);
            Changed();
        }

        bool EquipCell(SlotView cell)
        {
            var it = cell.Item;
            if (_world.EquipFromBag(it.Uid)) return true;
            Hover(cell, false, !HeroStats.FitsClass(it, _world.Hero.ClassId) ? "<color=#ff6b61>다른 직업 전용 장비입니다</color>" : "<color=#ff6b61>요구 레벨 " + it.ReqLevel + "에 미달합니다</color>");
            return false;
        }

        /// <summary>Right click equips like a click (UX plan A7; it used to salvage with no way back); with a rune held it puts the rune back.</summary>
        void RightClickBag(SlotView cell)
        {
            if (_held != Rune.None) { Release(); return; }
            var it = cell.Item;
            if (it == null || !EquipCell(cell)) return;
            _seen.Add(it.Uid);
            Changed();
        }

        /// <summary>Raised after a hand salvage so the game can post the 5 s notice (Z takes it back).</summary>
        public Action<Item> OnSalvaged;
        /// <summary>A plain line for the player (undo refusals), shown as a notice.</summary>
        public Action<string> OnNotice;
        float _salvagedAt = -10f;

        /// <summary>
        /// Z within five seconds of a hand salvage puts the piece back. True when the key was used (also on a refusal,
        /// which says why), so the minimap toggle that shares Z stays put.
        /// </summary>
        public bool TryUndoSalvage()
        {
            if (_world.LastSalvaged == null || Time.unscaledTime - _salvagedAt > 5f) return false;
            var it = _world.LastSalvaged;
            if (!_world.UndoSalvage())
            {
                OnNotice?.Invoke(_world.Bag.Items.Count >= Bag.Capacity ? "되돌릴 수 없습니다 · 가방이 가득 찼습니다" : "되돌릴 수 없습니다 · 잿 파편을 이미 썼습니다");
                _salvagedAt = -10f;
                return true;
            }
            _salvagedAt = -10f;
            _seen.Add(it.Uid); // it comes back as seen, not as a new find
            OnNotice?.Invoke("되돌렸습니다 · " + it.Name);
            Changed();
            return true;
        }

        void SalvageOne(SlotView cell)
        {
            var it = cell.Item;
            if (it == null) return;
            if (it.Locked) { Hover(cell, false, "<color=#ffd38a>잠긴 장비는 분해되지 않습니다</color>"); return; }
            bool precious = it.Rarity >= Rarity.Legendary || it.GreaterCount > 0;
            if (precious && (_salvageArmedUid != it.Uid || Time.unscaledTime - _salvageArmedAt > 1.5f))
            {
                _salvageArmedUid = it.Uid;
                _salvageArmedAt = Time.unscaledTime;
                Hover(cell, false, "<color=#ffb070>한 번 더 Ctrl+클릭하면 분해됩니다</color>");
                return;
            }
            _salvageArmedUid = -1;
            if (_world.SalvageFromBag(it.Uid))
            {
                _tip.Hide();
                _compare.Hide();
                _salvagedAt = Time.unscaledTime;
                OnSalvaged?.Invoke(it);
                Changed();
            }
        }

        /// <summary>The 일괄 분해 button: asks first (UX plan A7 ④); the box's own 분해 button is the second click.</summary>
        void SalvageAll()
        {
            var counts = _world.BulkSalvageCounts();
            int n = 0;
            foreach (int c in counts) n += c;
            if (n == 0) { Say("분해할 장비 없음"); return; }
            if (_confirm == null) BuildConfirm();
            var sb = new StringBuilder("<color=#ffd38a>가방 전체에서 분해 · " + n + "개</color>\n");
            for (int r = 0; r < counts.Length; r++)
            {
                if (counts[r] == 0) continue;
                sb.Append("<color=").Append(ItemStyle.Hex((Rarity)r)).Append('>').Append(ItemStyle.RarityName((Rarity)r)).Append("</color>  ").Append(counts[r]).Append("개\n");
            }
            sb.Append("<color=#8a8178>잠근 것 · ★ 있는 것 · 전설 이상은 남깁니다</color>");
            // Legendaries and uniques enter the set only when this class can never wear them; the box says so in red.
            if (counts[(int)Rarity.Legendary] + counts[(int)Rarity.Unique] > 0)
            {
                sb.Append("\n<color=#FF5A4D>다른 직업 전용 전설·고유 ").Append(counts[(int)Rarity.Legendary] + counts[(int)Rarity.Unique]).Append("개 포함 · 되돌릴 수 없습니다</color>");
            }
            _confirmText.text = sb.ToString();
            float textH = Mathf.Ceil(_confirmText.preferredHeight);
            float boxH = 12f + textH + 8f + 29f + 12f;
            _confirm.sizeDelta = new Vector2(ConfirmW, boxH);
            _confirmEdges[0].rectTransform.anchoredPosition = new Vector2(0f, -(boxH - 1f));
            _confirmEdges[1].rectTransform.sizeDelta = _confirmEdges[2].rectTransform.sizeDelta = new Vector2(1f, boxH);
            _confirmText.rectTransform.sizeDelta = new Vector2(ConfirmW - 24f, textH);
            foreach (var b in _confirmButtons) b.anchoredPosition = new Vector2(b.anchoredPosition.x, -(12f + textH + 8f));
            _confirm.gameObject.SetActive(true);
            _confirm.SetAsLastSibling();
            _tip.Hide();
            _compare.Hide();
        }

        const float ConfirmW = 376f;
        RectTransform _confirm;
        Text _confirmText;
        readonly List<RectTransform> _confirmButtons = new List<RectTransform>();
        readonly Image[] _confirmEdges = new Image[3]; // bottom, left, right

        void BuildConfirm()
        {
            _confirm = UiKit.Rect(_win, "salvage confirm", (W - ConfirmW) / 2f, 190f, ConfirmW, 120f);
            var back = _confirm.gameObject.AddComponent<Image>();
            back.color = new Color(0.035f, 0.032f, 0.045f, 1f); // opaque, and it takes the clicks meant for the bag under it
            var edge = new Color(1f, 0.83f, 0.5f, 0.45f);
            // bottom, left, right edges are resized to the text each time the box opens
            UiKit.Fill(_confirm, "edge", 0f, 0f, ConfirmW, 1f, edge);
            for (int i = 0; i < 3; i++) _confirmEdges[i] = UiKit.Fill(_confirm, "edge", i == 2 ? ConfirmW - 1f : 0f, 0f, i == 0 ? ConfirmW : 1f, 1f, edge);
            _confirmText = UiKit.Label(_confirm, "", 12f, 12f, ConfirmW - 24f, 60f, 16, TextAnchor.UpperLeft, UiKit.Ink);
            _confirmText.lineSpacing = 1.15f;
            var yes = ActionButton(_confirm, "분해", 12f, 0f, 168f, 29f, () =>
            {
                _world.SalvageAll();
                _confirm.gameObject.SetActive(false);
                Changed();
            });
            var no = ActionButton(_confirm, "취소", ConfirmW - 180f, 0f, 168f, 29f, () => _confirm.gameObject.SetActive(false));
            _confirmButtons.Add((RectTransform)yes.transform);
            _confirmButtons.Add((RectTransform)no.transform);
            _confirm.gameObject.SetActive(false);
        }

        void SortBag()
        {
            // ▲▲ ▲ first, then ⇄, then the rest (UX plan A8); the same compare the cell arrows use. Ranked once per item.
            var h = _world.Hero;
            var rank = new Dictionary<int, int>();
            foreach (var it in _world.Bag.Items)
            {
                var arrow = HeroStats.Compare(h, it).Arrow;
                rank[it.Uid] = arrow == GearArrow.BigUp ? 0 : arrow == GearArrow.Up ? 1 : arrow == GearArrow.Trade ? 2 : 3;
            }
            _world.Bag.Items.Sort((a, b) =>
            {
                int c = rank[a.Uid].CompareTo(rank[b.Uid]);
                if (c != 0) return c;
                c = b.Rarity.CompareTo(a.Rarity);
                if (c != 0) return c;
                c = b.GreaterCount.CompareTo(a.GreaterCount);
                if (c != 0) return c;
                c = a.Slot.CompareTo(b.Slot);
                if (c != 0) return c;
                c = b.Ilvl.CompareTo(a.Ilvl);
                return c != 0 ? c : a.Uid.CompareTo(b.Uid);
            });
            Changed();
        }

        // ---------- tooltips ----------

        void Hover(SlotView cell, bool worn, string note = null)
        {
            _hovered = cell;
            var it = cell.Item;
            if (it == null) { _tip.Hide(); _compare.Hide(); return; }
            ItemTooltip.HeroClass = _world.Hero.ClassId;
            var h = _world.Hero;
            var foot = new StringBuilder();
            if (worn)
            {
                // The band says "착용 중" and the corner says 잠김: no foot line left to repeat them.
                _tip.Show(it, note ?? "", it.Locked ? "잠김" : null, band: "착용 중");
                _tip.PlaceLeftOf(_win);
                _compare.Hide();
                return;
            }
            // "Is this better?" is the tooltip's own answer line now, under the name (UX plan A4); the foot keeps only
            // what the hand just did. The hand controls live once at the foot of the window, not in every tooltip.
            var cmp = HeroStats.Compare(h, it);
            var wornThere = h.Gear.Spots[(int)cmp.Spot];
            if (cmp.Arrow == GearArrow.Locked && HeroStats.FitsClass(it, h.ClassId)) foot.Append("<color=#8a8178>지금 통합 레벨 ").Append(h.IntegratedLevel).Append("</color>");
            if (note != null) foot.Insert(0, foot.Length > 0 ? note + "\n" : note);
            _tip.Show(it, foot.ToString(), it.Locked ? "잠김" : null, cmp, wornThere, band: "가방");
            // Fixed left of the window (UX loop 2 P0-1): beside the cell they covered the bag, the orb and the skill bar.
            _tip.PlaceLeftOf(_win);
            if (wornThere != null)
            {
                _compare.Show(wornThere, "", band: "착용 중"); // the band at the top says which one is worn (loop 2 #8)
                float sideSpace = (_ui.Size.x - _win.rect.width * _win.localScale.x) * 0.5f;
                if (_win.anchoredPosition.x == 0f && sideSpace >= ItemTooltip.Width + 10f)
                    _compare.PlaceBeside(_win);
                else _compare.PlaceLeftOrBelow(_tip);
            }
            else _compare.Hide();
        }

        void Unhover(SlotView cell)
        {
            if (_hovered != cell) return;
            _hovered = null;
            _tip.Hide();
            _compare.Hide();
        }

        // ---------- the head: auto-equip, its undo, the legend (UX plan A2, A6) ----------

        /// <summary>The bag count turns orange from here (four places left).</summary>
        const int NearFull = Bag.Capacity - 4;
        static readonly Color Warn = new Color(1f, 0.69f, 0.44f);
        /// <summary>A hover line in the foot for a small control (what ⚙, ?, 정렬, 일괄 분해 do) — no extra text on the window.</summary>
        void Tip(GameObject go, string text)
        {
            var p = go.GetComponent<UiPointer>() ?? go.AddComponent<UiPointer>();
            p.Enter += () => { if (_held == Rune.None) { _hint.text = text; _hintUntil = 0f; } };
            p.Exit += () => { if (_held == Rune.None && _hintUntil <= 0f) _hint.text = HandHint; };
        }

        /// <summary>One option of a choice row: the chosen one bright with a ✓.</summary>
        static void Choice(Button b, string name, bool on)
        {
            var label = b.GetComponentInChildren<Text>();
            label.text = on ? "✓ " + name : name;
            label.color = on ? UiKit.Gold : UiKit.Ink;
            var cb = b.colors;
            cb.normalColor = cb.selectedColor = on ? new Color(0.42f, 0.31f, 0.12f, 1f) : new Color(0.09f, 0.08f, 0.075f, 0.95f);
            cb.highlightedColor = on ? new Color(0.52f, 0.39f, 0.16f, 1f) : new Color(0.2f, 0.16f, 0.11f, 0.98f);
            b.colors = cb;
        }

        void ToggleSettings()
        {
            bool on = !_settings.gameObject.activeSelf;
            _settings.gameObject.SetActive(on);
            if (on)
            {
                if (_legend != null) _legend.gameObject.SetActive(false);
                _settings.SetAsLastSibling();
                _tip.Hide(); _compare.Hide(); _hovered = null;
            }
        }

        /// <summary>
        /// The ⚙ box (11-24): what the bag does on its own, one setting a block — a title, the choice, one plain sentence.
        /// Laid over the doll, opaque; × or ⚙ again closes it.
        /// </summary>
        void BuildSettings()
        {
            const float sw = W - 64f, pad = 18f, sh = 366f;
            _settings = UiKit.Rect(_win, "gear settings", 32f, 40f, sw, sh);
            var back = _settings.gameObject.AddComponent<Image>();
            back.color = new Color(0.045f, 0.04f, 0.05f, 1f);
            var edge = new Color(1f, 0.83f, 0.5f, 0.45f);
            UiKit.Fill(_settings, "edge", 0f, 0f, sw, 1f, edge);
            UiKit.Fill(_settings, "edge", 0f, sh - 1f, sw, 1f, edge);
            UiKit.Fill(_settings, "edge", 0f, 0f, 1f, sh, edge);
            UiKit.Fill(_settings, "edge", sw - 1f, 0f, 1f, sh, edge);
            UiKit.Label(_settings, "가방 설정", pad, 12f, 250f, 30f, 21, color: UiKit.Gold, title: true);
            ActionButton(_settings, "×", sw - 44f, 12f, 30f, 27f, ToggleSettings);

            float y = 61f;
            UiKit.Label(_settings, "자동 장착", pad, y, 145f, 28f, 18, title: true);
            _autoEquip[0] = ActionButton(_settings, "켬", sw - pad - 168f, y - 3f, 80f, 29f, () => { _world.AutoEquip = true; Changed(); });
            _autoEquip[1] = ActionButton(_settings, "끔", sw - pad - 80f, y - 3f, 80f, 29f, () => { _world.AutoEquip = false; Changed(); });
            UiKit.Label(_settings, "더 좋은 장비(<color=#5BD66B>▲</color>)를 주우면 바로 낍니다.",
                pad, y + 32f, sw - 2f * pad, 23f, 15, color: UiKit.Ink);

            y = 142f;
            UiKit.Fill(_settings, "divider", pad, y - 14f, sw - 2f * pad, 1f, UiKit.Line);
            UiKit.Label(_settings, "자동 분해", pad, y, 140f, 25f, 18, title: true);
            float bw = (sw - 2f * pad - 18f) / 4f;
            for (int i = 0; i < _junk.Length; i++)
            {
                int level = i - 1;
                _junk[i] = ActionButton(_settings, JunkNames[i], pad + i * (bw + 6f), y + 31f, bw, 29f, () => { _world.AutoSalvage = level; Changed(); });
            }
            UiKit.Label(_settings, "고른 등급 이하는 줍자마자 잿 파편이 됩니다. [F]로도 바꿉니다.\n"
                + "전설 이상 · ★ · 소켓 2칸 이상 · 잠근 장비는 지킵니다.",
                pad, y + 71f, sw - 2f * pad, 47f, 15, color: UiKit.Ink);

            y = 283f;
            UiKit.Fill(_settings, "divider", pad, y - 14f, sw - 2f * pad, 1f, UiKit.Line);
            UiKit.Label(_settings, "가방이 가득 차면", pad, y, 250f, 26f, 17, title: true);
            UiKit.Label(_settings, "가장 약한 장비부터 분해해 자리를 냅니다.\n아끼는 장비는 Shift+클릭으로 잠그세요.",
                pad, y + 27f, sw - 2f * pad, 47f, 15, color: UiKit.Ink);
            _settings.gameObject.SetActive(false);
        }

        /// <summary>A one-off line where the hand controls stand; they come back after a few seconds.</summary>
        void Say(string text)
        {
            _hint.text = text;
            _hintUntil = Time.unscaledTime + 4f;
        }

        void Undo()
        {
            var s = _world.LastAutoSwap;
            if (!_world.UndoAutoEquip()) { Say("되돌릴 자동 교체가 없습니다"); return; }
            Say("되돌렸습니다 · <color=" + ItemStyle.Hex(s.New.Rarity) + ">" + s.New.Name + "</color> — 이제 자동으로 끼지 않습니다");
            Changed();
        }

        /// <summary>What the undo button would do, shown in the hint line while the pointer is on it.</summary>
        string UndoPreview()
        {
            var s = _world.LastAutoSwap;
            if (s == null || !_world.CanUndoAutoEquip) return "되돌릴 자동 교체가 없습니다";
            string line = "되돌리기: " + s.New.Name + " → " + (s.Old != null ? s.Old.Name + " 다시 착용" : "빈 칸");
            // The old piece went to ash on the spot (자동 분해): undo buys it back for what it gave.
            if (s.Old != null && !_world.Bag.Items.Contains(s.Old)) line += " · 잿 파편 " + s.AshPaid + " 반환";
            return line;
        }

        void ToggleLegend()
        {
            if (_legend == null) BuildLegend();
            else _legend.gameObject.SetActive(!_legend.gameObject.activeSelf);
            if (_legend.gameObject.activeSelf) { _settings.gameObject.SetActive(false); _legend.SetAsLastSibling(); _tip.Hide(); _compare.Hide(); _hovered = null; }
        }

        /// <summary>
        /// The rarity legend (UX plan A2, audit #3: five colours and no word on their order). Highest on top: a swatch,
        /// the ◆ count, the name and what the rarity carries (GameText), then the sentence that sends the reader to the
        /// arrows and what each arrow means. Laid over the doll, built on first use; a click on it closes it.
        /// </summary>
        void BuildLegend()
        {
            const float lw = W - 64f, pad = 16f;
            _legend = UiKit.Rect(_win, "legend", 32f, 40f, lw, 100f);
            var back = _legend.gameObject.AddComponent<Image>();
            back.color = new Color(0.035f, 0.032f, 0.045f, 1f); // opaque, and it takes the clicks meant for the doll under it
            _legend.gameObject.AddComponent<UiPointer>().LeftClick = ToggleLegend;
            UiKit.Label(_legend, "장비 등급", pad, 10f, 224f, 28f, 20, TextAnchor.UpperLeft, UiKit.Gold, title: true);
            UiKit.Label(_legend, "클릭: 닫기", lw - 118f, 12f, 100f, 23f, 15, TextAnchor.UpperRight, UiKit.Dim);
            float y = 51f;
            for (int r = (int)Rarity.Unique; r >= (int)Rarity.Common; r--)
            {
                var rarity = (Rarity)r;
                UiKit.Fill(_legend, "swatch", pad, y + 2f, 10f, 10f, ItemStyle.Color(rarity));
                UiKit.Label(_legend, ItemStyle.Tag(rarity), pad + 16f, y, 126f, 22f, 15);
                // GameText opens each line with the rarity's name and a dash; the tag beside it already says the name.
                string text = GameText.Rarity(rarity);
                int cut = text.IndexOf(" — ", StringComparison.Ordinal);
                var what = UiKit.Label(_legend, cut >= 0 ? text.Substring(cut + 3) : text, pad + 148f, y, lw - pad * 2f - 148f, 22f, 15, TextAnchor.UpperLeft, UiKit.Ink);
                y += Mathf.Max(22f, Mathf.Ceil(what.preferredHeight)) + 7f;
            }
            UiKit.Fill(_legend, "rule", pad, y, lw - pad * 2f, 1f, UiKit.Line);
            y += 6f;
            var foot = UiKit.Label(_legend,
                "위로 갈수록 드물고 옵션이 많습니다. 내게 더 좋은지는 <color=#5BD66B>▲</color>가 알려 줍니다.\n"
                + "<color=#5BD66B>▲▲</color> 전투력 +10% 이상 · <color=#5BD66B>▲</color> +1% 이상 · 표시 없음: 지금 장비보다 약하거나 비슷함\n"
                + "<color=#FFD24D>⇄</color> 교환: 공격과 생존 중 하나는 늘고 하나는 줍니다. 자동으로 끼지 않으니 직접 고르세요.\n"
                + "<color=#8A8178>지금 장비·레벨 기준 예상치입니다. 스킬 구성과 트리 효과는 넣지 않았습니다.</color>\n"
                + "<color=#ffd38a>조작</color>  " + HandControls,
                pad, y, lw - pad * 2f, 25f, 15);
            foot.lineSpacing = 1.15f;
            y += Mathf.Ceil(foot.preferredHeight) + 8f;
            _legend.sizeDelta = new Vector2(lw, y);
            var edge = new Color(1f, 0.83f, 0.5f, 0.45f);
            UiKit.Fill(_legend, "edge", 0f, 0f, lw, 1f, edge);
            UiKit.Fill(_legend, "edge", 0f, y - 1f, lw, 1f, edge);
            UiKit.Fill(_legend, "edge", 0f, 0f, 1f, y, edge);
            UiKit.Fill(_legend, "edge", lw - 1f, 0f, 1f, y, edge);
        }

        static string EmptyIcon(EquipSpot s)
        {
            switch (s)
            {
                case EquipSpot.Weapon: return "icon/item_sword";
                case EquipSpot.Helm: return "icon/item_helm";
                case EquipSpot.Armor: return "icon/item_armor";
                case EquipSpot.Gloves: return "icon/item_gloves";
                case EquipSpot.Boots: return "icon/item_boots";
                case EquipSpot.Belt: return "icon/item_belt";
                case EquipSpot.Ring1:
                case EquipSpot.Ring2: return "icon/item_ring";
                default: return "icon/item_amulet";
            }
        }

    }
}
