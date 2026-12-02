using System;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>Screen-space combat HUD for progression, boss health, hero resources and panel shortcuts.</summary>
    public sealed class HudBar
    {
        const float BarW = 660f, BarH = 92f, Orb = 80f;
        const float Slot = 54f, SlotGap = 6f, SlotY = 19f, SkillX = 213f;
        const float SkillRowW = Slot * 4f + SlotGap * 3f;
        const float BottomMargin = 14f, DropW = 154f, DropH = 84f;
        readonly RectTransform _dropRack;
        float _layoutWidth;
        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _root, _bar, _menu;
        public RectTransform ProgressPanel { get; }

        // lantern
        readonly RectTransform _lifeOrb, _waxOrb;
        readonly Image _blood, _heart, _igniteGlow, _wax;
        readonly Text _igniteText, _lifeText, _waxText;
        bool _hoverWax, _hoverHeat;
        readonly Image[] _todo = new Image[16];
        float _todoAt;

        /// <summary>
        /// Plan D3, every second: 가방 gets a dot when a bag piece is ▲ or ⇄ for the hero (auto-equip leaves those to the
        /// player), 스킬 트리 when points are left and 자동 분배 is off. Opening the window answers why.
        /// </summary>
        void RenderTodo()
        {
            if (Time.unscaledTime < _todoAt) return;
            _todoAt = Time.unscaledTime + 1f;
            var h = _world.Hero;
            bool bag = false;
            foreach (var it in _world.Bag.Items)
            {
                var a = HeroStats.Compare(h, it).Arrow;
                if (a == GearArrow.Up || a == GearArrow.BigUp || a == GearArrow.Trade) { bag = true; break; }
            }
            bool tree = !h.TreeAuto && SkillTree.Points(h) > SkillTree.Spent(h);
            for (int i = 0; i < Menu.Length && i < _todo.Length; i++)
                if (_todo[i] != null) _todo[i].enabled = (i == 0 && bag) || (i == 2 && tree);
        }
        Image _heatBack;
        int _lifeKey = -1, _waxKey = -1;
        static Sprite _square;
        float _hpShown = 1f, _xpShown;
        int _igniteKey = -1;

        // skills
        readonly Image[] _frame = new Image[4], _icon = new Image[4], _cd = new Image[4], _sigil = new Image[4], _lvBar = new Image[4];
        readonly Text[] _lv = new Text[4];
        readonly string[] _shown = new string[4];
        readonly Sigil[] _sigilShown = { (Sigil)(-1), (Sigil)(-1), (Sigil)(-1), (Sigil)(-1) };
        readonly int[] _lvShown = { -1, -1, -1, -1 };
        readonly Image _heat, _xp;
        float _gaugeShown;

        // drops
        readonly SlotView[] _drops = new SlotView[3];
        readonly Item[] _dropShown = new Item[3];
        readonly ItemTooltip _tip;

        // hover card (skills, lantern, menu)
        readonly RectTransform _card;
        readonly Text _cardText;
        int _hoverSkill = -1;
        bool _hoverVial;
        string _cardKey;

        // boss bar under the top line (the drawn horned frame, a red fill and a pale damage trail)
        const float BossW = 360f;
        readonly RectTransform _boss;
        readonly CanvasGroup _bossGroup;
        readonly Image _bossFill, _bossTrail;
        readonly Text _bossName;
        float _bossShown = 1f, _bossTrailShown = 1f, _bossAlpha;
        int _bossId = -1;

        // top line
        readonly Text _where, _eta, _goal;
        long _whereKey = -1;
        float _etaTimer;
        double _xpRate; // smoothed experience per second
        long _lastXpTotal = -1;
        float _lastXpAt;

        public Action<int> OpenMenu;

        static readonly (string label, string key, string icon)[] Menu =
        {
            ("가방", "I", "ui/ui3_menu_bag"), ("스킬 배치", "R", "ui/ui3_menu_ring"),
            ("스킬 트리", "T", "ui/ui3_menu_tree"), ("야영지", "Y", "ui/ui3_menu_camp"),
            ("도감", "J", "ui/ui3_menu_codex"), ("이야기", "U", "ui/ui3_menu_mail"),
            ("알림 기록", "G", "ui/ui3_menu_journal"), ("설정", "Esc", "ui/ui3_menu_settings"),
            ("도움말", "H", "ui/ui3_menu_help"), ("능력치", "C", "ui/ui3_menu_char"),
        };

        public HudBar(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _root = UiKit.Rect(ui.Root, "HUD", 0f, 0f, 0f, 0f);
            _root.anchorMin = Vector2.zero; _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;
            _root.pivot = new Vector2(0.5f, 0.5f); // the hover card places itself from the centre
            _root.SetAsFirstSibling(); // under every window

            // Life and resonance flank a single row of skills. All readouts share the dock's dark ground.
            _bar = UiKit.Rect(_root, "combat dock", 0f, 0f, BarW, BarH);
            _bar.anchorMin = _bar.anchorMax = new Vector2(0.5f, 0f);
            _bar.pivot = new Vector2(0.5f, 0f);
            _bar.anchoredPosition = new Vector2(0f, BottomMargin);
            var ground = new Color(0.065f, 0.052f, 0.048f, 0.94f);
            var brass = new Color(0.60f, 0.45f, 0.26f, 0.86f);
            UiKit.Fill(_bar, "iron", 0f, 0f, BarW, BarH, ground).raycastTarget = true;
            UiKit.Fill(_bar, "rim", 0f, 0f, BarW, 2f, brass);
            UiKit.Fill(_bar, "foot", 0f, BarH - 1f, BarW, 1f, UiKit.Line);
            if (_square == null) _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));

            _lifeOrb = UiKit.Rect(_bar, "life", 6f, 6f, SkillX - 16f, Orb);
            _lifeOrb.gameObject.AddComponent<Image>().color = Color.clear;
            var lp = _lifeOrb.gameObject.AddComponent<UiPointer>();
            lp.Enter = () => _hoverVial = true;
            lp.Exit = () => _hoverVial = false;
            lp.LeftClick = () => _world.Ignite();
            _igniteGlow = UiKit.Fill(_lifeOrb, "ignite glow", -8f, -8f, Orb + 16f, Orb + 16f, Color.clear);
            _igniteGlow.sprite = UiKit.Glow(ui, 64);
            var lifeBack = UiKit.Fill(_lifeOrb, "life back", 12.5f, 13.75f, 55f, 55f, new Color(0.07f, 0.01f, 0.02f, 1f));
            lifeBack.sprite = UiKit.Disc(ui, 88, 0);
            _blood = UiKit.Fill(_lifeOrb, "blood", 12.5f, 13.75f, 55f, 55f, new Color(0.6f, 0.04f, 0.06f));
            _blood.sprite = lifeBack.sprite;
            _blood.type = Image.Type.Filled;
            _blood.fillMethod = Image.FillMethod.Vertical;
            _blood.fillOrigin = (int)Image.OriginVertical.Bottom;
            _heart = ui.Sprite(_lifeOrb, "ui/hud_heart", 20f, 21f, 40f, 40f);
            ui.Sprite(_lifeOrb, "ui/hud_heart_frame", 0f, 0f, Orb, Orb);
            _lifeText = UiKit.Label(_lifeOrb, "", 82f, 8f, 116f, 30f, 21, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.78f));
            _lifeText.resizeTextForBestFit = true;
            _lifeText.resizeTextMinSize = 14;
            _lifeText.resizeTextMaxSize = 21;
            _igniteText = UiKit.Label(_lifeOrb, "", 82f, 39f, 118f, 36f, 15, TextAnchor.UpperLeft, UiKit.Ink);

            _waxOrb = UiKit.Rect(_bar, "resonance", BarW - Orb - 6f, 6f, Orb, Orb);
            var opening = CupOpening(ui.Catalog.Get("ui/hud_wax_frame"), out var box);
            var waxBack = UiKit.Fill(_waxOrb, "wax back", box.x, box.y, box.width, box.height, new Color(0.06f, 0.03f, 0.02f, 1f));
            waxBack.sprite = opening;
            _wax = UiKit.Fill(_waxOrb, "wax", box.x, box.y, box.width, box.height, new Color(1f, 0.55f, 0.15f));
            _wax.sprite = opening;
            _wax.type = Image.Type.Filled;
            _wax.fillMethod = Image.FillMethod.Vertical;
            _wax.fillOrigin = (int)Image.OriginVertical.Bottom;
            var cup = ui.Sprite(_waxOrb, "ui/hud_wax_frame", 0f, 0f, Orb, Orb);
            cup.raycastTarget = true;
            var wp = cup.gameObject.AddComponent<UiPointer>();
            wp.Enter = () => _hoverWax = true;
            wp.Exit = () => _hoverWax = false;
            _waxText = UiKit.Label(_waxOrb, "", -124f, 4f, 120f, 70f, 22, TextAnchor.MiddleRight, UiKit.Gold);

            _heatBack = UiKit.Fill(_bar, "resource track", SkillX, 8f, SkillRowW, 7f, new Color(0.24f, 0.20f, 0.16f));
            _heatBack.raycastTarget = true;
            var heatHit = _heatBack.gameObject.AddComponent<UiPointer>();
            heatHit.Enter = () => _hoverHeat = true;
            heatHit.Exit = () => _hoverHeat = false;
            _heat = UiKit.Fill(_bar, "resource", SkillX, 9f, 0f, 5f, Color.white);

            for (int i = 0; i < _frame.Length; i++)
            {
                float x = SkillX + i * (Slot + SlotGap);
                int slot = i;
                ui.Sprite(_bar, "ui/ui2_cell", x, SlotY, Slot, Slot, sliced: true);
                _icon[i] = ui.Sprite(_bar, "ui/dot", x + 4f, SlotY + 4f, Slot - 8f, Slot - 8f);
                _icon[i].enabled = false;
                _cd[i] = UiKit.Fill(_bar, "cooldown", x + 4f, SlotY + 4f, Slot - 8f, Slot - 8f, new Color(0f, 0f, 0f, 0.66f));
                _cd[i].sprite = _square;
                _cd[i].type = Image.Type.Filled;
                _cd[i].fillMethod = Image.FillMethod.Radial360;
                _cd[i].fillOrigin = (int)Image.Origin360.Top;
                _cd[i].fillClockwise = false;
                _frame[i] = ui.Sprite(_bar, "ui/ui2_cell_hover", x, SlotY, Slot, Slot, sliced: true);
                _frame[i].color = Color.clear;
                _frame[i].raycastTarget = true;
                _sigil[i] = ui.Sprite(_bar, "ui/dot", x + 2f, SlotY, 16f, 16f);
                _lvBar[i] = UiKit.Fill(_bar, "practice", x + 4f, SlotY + Slot - 4f, 0f, 2f, new Color(0.6f, 0.8f, 1f));
                _lv[i] = UiKit.Label(_bar, "", x + 4f, SlotY + Slot - 26f, Slot - 10f, 21f, 16, TextAnchor.LowerRight, UiKit.Ink);
                _lv[i].gameObject.AddComponent<Outline>().effectColor = Color.black;
                var hit = _frame[i].gameObject.AddComponent<UiPointer>();
                hit.Enter = () => _hoverSkill = slot;
                hit.Exit = () => { if (_hoverSkill == slot) _hoverSkill = -1; };
            }
            UiKit.Fill(_bar, "experience track", SkillX, 79f, SkillRowW, 5f, new Color(0.25f, 0.20f, 0.14f));
            _xp = UiKit.Fill(_bar, "experience", SkillX, 79f, 0f, 5f, new Color(1f, 0.74f, 0.32f));

            _dropRack = UiKit.Rect(_root, "recent drops", 0f, 0f, DropW, DropH);
            _dropRack.anchorMin = _dropRack.anchorMax = _dropRack.pivot = Vector2.zero;
            UiKit.Fill(_dropRack, "iron", 0f, 0f, DropW, DropH, ground);
            UiKit.Fill(_dropRack, "rim", 0f, 0f, DropW, 1f, brass);
            UiKit.Label(_dropRack, "최근 획득", 8f, 5f, DropW - 16f, 22f, 16, TextAnchor.MiddleLeft, UiKit.Ink);
            _tip = new ItemTooltip(ui, "hud drop tip");
            for (int i = 0; i < _drops.Length; i++)
            {
                var v = _drops[i] = new SlotView(ui, _dropRack, 8f + i * 48f, 32f, 42f, 42f, SlotStyle.Cell, "ui/ui2_cell", "ui/ui2_cell_hover");
                v.Root.gameObject.SetActive(false);
                v.Pointer.Enter += () => { if (v.Item != null) { _tip.Show(v.Item, "최근 획득"); _tip.PlaceBeside(v.Root); } };
                v.Pointer.Exit += () => _tip.Hide();
            }

            ProgressPanel = UiKit.Rect(_root, "Hunt progress", 16f, 16f, 352f, 0f);
            var scrim = ProgressPanel.gameObject.AddComponent<Image>();
            scrim.color = new Color(0.045f, 0.039f, 0.041f, 0.88f);
            scrim.raycastTarget = false;
            var stack = ProgressPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset(14, 14, 9, 11);
            stack.spacing = 4f;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            ProgressPanel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var rule = UiKit.Fill(ProgressPanel, "brass edge", 0f, 0f, 3f, 0f, new Color(0.75f, 0.55f, 0.28f));
            rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rule.rectTransform.anchorMin = Vector2.zero;
            _where = UiKit.Label(ProgressPanel, "", 0f, 0f, 0f, 0f, 22, title: true);
            _eta = UiKit.Label(ProgressPanel, "", 0f, 0f, 0f, 0f, 15, color: new Color(0.81f, 0.78f, 0.73f));
            _goal = UiKit.Label(ProgressPanel, "", 0f, 0f, 0f, 0f, 17, color: UiKit.Gold);

            // ---------- boss bar ----------
            _boss = UiKit.Rect(_root, "boss", 0f, 0f, BossW, 44f);
            _boss.anchorMin = _boss.anchorMax = new Vector2(0.5f, 1f);
            _boss.pivot = new Vector2(0.5f, 1f);
            _boss.anchoredPosition = new Vector2(0f, -12f);
            _bossGroup = _boss.gameObject.AddComponent<CanvasGroup>();
            _bossGroup.blocksRaycasts = false;
            _bossName = UiKit.Label(_boss, "", 0f, 0f, BossW, 26f, 19, TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.7f), title: true);
            // The frame's groove (fill_rect 27..113 × 8..14 of 128×24) is see-through: the fill sits behind it.
            UiKit.Fill(_boss, "boss back", 27f, 38f, BossW - 42f, 7f, new Color(0.08f, 0.06f, 0.08f, 0.9f));
            _bossTrail = UiKit.Fill(_boss, "boss trail", 27f, 38f, BossW - 42f, 7f, new Color(0.95f, 0.85f, 0.6f, 0.85f));
            _bossFill = UiKit.Fill(_boss, "boss fill", 27f, 38f, BossW - 42f, 7f, new Color(0.72f, 0.12f, 0.12f));
            if (ui.Catalog.Has(UiFrame.BossBar))
            {
                var bossFrame = ui.Sprite(_boss, UiFrame.BossBar, 0f, 30f, BossW, 24f, sliced: true);
                bossFrame.preserveAspect = false;
            }
            _bossGroup.alpha = 0f;

            const int columns = 5;
            const float cell = 40f, gap = 8f;
            float menuWidth = columns * (cell + gap) - gap;
            _menu = UiKit.Rect(_root, "Shortcuts", 0f, 0f, menuWidth, 2f * cell + gap);
            _menu.anchorMin = _menu.anchorMax = _menu.pivot = new Vector2(1f, 0f);
            var caption = UiKit.Fill(_menu, "Shortcut name", 0f, -32f, menuWidth, 28f,
                new Color(0.045f, 0.039f, 0.041f, 0.92f));
            var captionText = UiKit.Label(caption.transform, "", 6f, 0f, menuWidth - 12f, 28f, 16, TextAnchor.MiddleRight);
            caption.gameObject.SetActive(false);
            for (int i = 0; i < Menu.Length; i++)
            {
                int index = i;
                var entry = Menu[i];
                var back = ui.Sprite(_menu, "ui/ui2_cell", (i % columns) * (cell + gap),
                    (i / columns) * (cell + gap), cell, cell, sliced: true);
                back.raycastTarget = true;
                if (ui.Catalog.Has(entry.icon)) ui.Sprite(back.transform, entry.icon, 2f, 2f, 36f, 36f);
                else UiKit.Label(back.transform, entry.label, 0f, 0f, cell, cell, 16, TextAnchor.MiddleCenter, UiKit.Gold, initialOnly: true);
                var hover = ui.Sprite(back.transform, "ui/ui2_cell_hover", 0f, 0f, cell, cell, sliced: true);
                hover.enabled = false;
                var pointer = back.gameObject.AddComponent<UiPointer>();
                pointer.Enter = () =>
                {
                    hover.enabled = true;
                    captionText.text = entry.label + "   <color=#e8bc73>" + entry.key + "</color>";
                    caption.gameObject.SetActive(true);
                };
                pointer.Exit = () => { hover.enabled = false; caption.gameObject.SetActive(false); };
                pointer.LeftClick = () => OpenMenu?.Invoke(index);
                _todo[i] = UiKit.Fill(back.transform, "pending", cell - 10f, 2f, 8f, 8f, new Color(1f, 0.6f, 0.2f));
                _todo[i].sprite = UiKit.Disc(ui, 8, 0);
                _todo[i].enabled = false;
            }

            // ---------- hover card ----------
            _card = UiKit.Rect(_root, "hud card", 0f, 0f, 200f, 40f);
            _card.anchorMin = _card.anchorMax = new Vector2(0f, 0f);
            _card.pivot = new Vector2(0.5f, 0f);
            var cb = _card.gameObject.AddComponent<Image>();
            cb.color = new Color(0.04f, 0.035f, 0.05f, 0.95f);
            cb.raycastTarget = false;
            var frame = ui.Sprite(_card, ui.Catalog.Has("ui/ui_tooltip_frame") ? "ui/ui_tooltip_frame" : UiFrame.Window, -2f, -2f, 204f, 44f, sliced: true);
            frame.preserveAspect = false;
            frame.rectTransform.anchorMin = Vector2.zero; frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.offsetMin = new Vector2(-2f, -2f); frame.rectTransform.offsetMax = new Vector2(2f, 2f);
            _cardText = UiKit.Label(_card, "", 8f, 6f, 184f, 30f, 15, TextAnchor.UpperLeft, UiKit.Ink);
            _card.gameObject.SetActive(false);
        }

        public bool Visible { get => _root.gameObject.activeSelf; set { _root.gameObject.SetActive(value); if (!value) _tip.Hide(); } }

        bool _windowOpen;

        public void SetWindowOpen(bool open)
        {
            _windowOpen = open;
            if (ProgressPanel.gameObject.activeSelf == open) ProgressPanel.gameObject.SetActive(!open);
            if (open && _tip.Visible) _tip.Hide();
        }

        public void Render(float dt)
        {
            if (!Visible) return;
            if (_layoutWidth != _root.rect.width) Layout(_root.rect.width);
            var h = _world.Hero;
            float k = 1f - Mathf.Exp(-dt / 0.12f);
            // Pulses step eight times a second: the HUD shares the canvas with the windows, and a colour change every
            // frame would rebuild all of it every frame.
            float t = Mathf.Floor(Time.unscaledTime * 8f) / 8f;

            // life as the blood in the heart's cage; the heart beats faster as it drains, and low life pulses
            _hpShown = Mathf.Lerp(_hpShown, Mathf.Clamp01(h.Stats.Hp / h.Stats.MaxHp), k);
            _blood.fillAmount = _hpShown;
            _blood.color = _hpShown < 0.3f ? new Color(0.6f + 0.3f * Mathf.Abs(Mathf.Sin(t * 6f)), 0.04f, 0.06f) : new Color(0.6f, 0.04f, 0.06f);
            float bpm = Mathf.Lerp(150f, 60f, _hpShown), beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * bpm / 60f * Mathf.PI)), 8f);
            float hs = 1f + 0.08f * beat;
            _heart.rectTransform.localScale = new Vector3(hs, hs, 1f);
            _heart.color = Color.Lerp(new Color(0.45f, 0.35f, 0.35f), Color.white, 0.4f + 0.6f * _hpShown);
            int lifeKey = Mathf.CeilToInt(h.Stats.Hp) * 100000 + Mathf.CeilToInt(h.Stats.MaxHp);
            if (lifeKey != _lifeKey) { _lifeKey = lifeKey; _lifeText.text = Mathf.CeilToInt(h.Stats.Hp) + " / " + Mathf.CeilToInt(h.Stats.MaxHp); }

            // kindling: ready = breathing glow, burning = bright, recharging = a bar that fills
            bool on = _world.Ignited;
            float cdLeft = _world.IgniteCooldownLeft;
            _igniteGlow.color = new Color(1f, 0.8f, 0.45f, on ? 0.65f + 0.2f * Mathf.Sin(t * 10f) : cdLeft <= 0f ? 0.25f + 0.2f * Mathf.Sin(t * 3f) : 0f);
            int secs = Mathf.CeilToInt(on ? _world.IgniteLeft : cdLeft);
            int igniteKey = (on ? 100000 : cdLeft > 0f ? 0 : 200000) + secs;
            if (igniteKey != _igniteKey)
            {
                _igniteKey = igniteKey;
                // The key with the word (loop 2 P0: "점화 가능" said neither how nor what).
                _igniteText.text = on ? $"점화 중 {secs}초 · 피해 +15%" : cdLeft > 0f ? $"점화 {secs / 60}:{secs % 60:00}" : "점화 가능 [Space]";
            }
            _igniteText.color = on ? UiKit.Gold : cdLeft > 0f ? UiKit.Ink : new Color(1f, 0.8f, 0.45f, 0.75f + 0.25f * Mathf.Sin(t * 4f));

            RenderSkills(h, k, t);
            RenderDrops();
            RenderTodo();

            float xpTarget = Mathf.Clamp01((float)h.Xp / h.XpToNext);
            _xpShown = xpTarget < _xpShown - 0.5f ? xpTarget : Mathf.Lerp(_xpShown, xpTarget, k); // a level-up wraps at once
            _xp.rectTransform.sizeDelta = new Vector2(Mathf.Round(SkillRowW * _xpShown), 5f);

            RenderTop(h, dt);
            RenderBoss(dt, k);
            RenderCard();
        }

        void RenderSkills(Hero h, float k, float t)
        {
            var ring = h.Ring;
            var cat = _ui.Catalog;
            for (int i = 0; i < 4; i++)
            {
                var s = ring.Slots[i];
                if (s?.Id != _shown[i])
                {
                    _shown[i] = s?.Id;
                    _icon[i].enabled = s != null;
                    if (s != null)
                    {
                        string key = cat.Has("icon/skill_" + s.Id) ? "icon/skill_" + s.Id : "icon/skill_" + s.BaseId;
                        _icon[i].sprite = cat.Has(key) ? cat.Get(key) : UiKit.Disc(_ui, 16, 0);
                        _icon[i].color = cat.Has(key) ? Color.white : FxView.ElementColor(s.Elem);
                    }
                    _frame[i].color = s != null && s.IsEvolution ? new Color(1f, 0.72f, 0.4f) : Color.clear;
                }
                if (ring.Sigils[i] != _sigilShown[i])
                {
                    _sigilShown[i] = ring.Sigils[i];
                    string sk = "icon/sigil_" + ring.Sigils[i].ToString().ToLowerInvariant();
                    _sigil[i].enabled = ring.Sigils[i] != Sigil.None && cat.Has(sk);
                    if (_sigil[i].enabled) _sigil[i].sprite = cat.Get(sk);
                }
                int uses = s != null && h.SkillUses.TryGetValue(s.BaseId, out int u) ? u : 0;
                int lv = s == null ? 0 : SkillBook.SkillLevel(uses);
                if (lv != _lvShown[i])
                {
                    _lvShown[i] = lv;
                    _lv[i].text = lv > 0 ? lv.ToString() : "";
                    _lv[i].color = lv >= SkillBook.CopyEvery ? UiKit.Gold : new Color(0.85f, 0.9f, 1f);
                }
                float next = lv <= 0 || lv >= SkillBook.MaxSkillLevel ? 1f
                    : (uses - SkillBook.UsesFor(lv)) / (float)Mathf.Max(1, SkillBook.UsesFor(lv + 1) - SkillBook.UsesFor(lv));
                _lvBar[i].rectTransform.sizeDelta = new Vector2((Slot - 8f) * (s == null ? 0f : Mathf.Clamp01(next)), 2f);
                float cd = s == null || s.Cooldown <= 0f ? 0f : Mathf.Clamp01((float)ring.CooldownLeft(i, _world.Time) / s.Cooldown);
                _cd[i].enabled = cd > 0.001f;
                _cd[i].fillAmount = cd;
            }
            _gaugeShown = Mathf.Lerp(_gaugeShown, h.Gauge / SimWorld.GaugeMax, k);
            float g = Mathf.Clamp01(_gaugeShown);
            float full = g >= 0.999f ? 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * 8f)) : 1f;
            _wax.fillAmount = g;
            // molten wax, tinged toward the element the next great resonance will be
            var tint = Color.Lerp(new Color(1f, 0.48f, 0.1f), FxView.ElementColor(Elements.Next(h.LastResonanceMark)), 0.15f) * full;
            tint.a = 1f;
            _wax.color = tint;
            int waxKey = Mathf.FloorToInt(g * 100f);
            if (waxKey != _waxKey) { _waxKey = waxKey; _waxText.text = waxKey + "%\n<size=15>대공명</size>"; }
            _heat.rectTransform.sizeDelta = new Vector2(Mathf.Round(SkillRowW * Mathf.Clamp01(h.Heat / SimWorld.HeatMax)), 5f);
            _heat.color = h.ClassId == "oathknight" ? new Color(1f, 0.85f, 0.4f, 0.9f) : h.ClassId == "windhunter" ? new Color(0.55f, 0.95f, 0.75f, 0.9f)
                : h.ClassId == "starseer" ? new Color(0.65f, 0.6f, 1f, 0.9f) : new Color(1f, 0.45f, 0.15f, 0.9f);
        }

        void Layout(float width)
        {
            _layoutWidth = width;
            float progressWidth = Mathf.Min(352f, width * 0.31f);
            ProgressPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, progressWidth);
            float left = progressWidth + 28f;
            float right = width - MinimapView.DockWidth - MinimapView.Margin - 12f;
            float bossWidth = Mathf.Clamp(right - left, 0f, BossW);
            float bossCenter = Mathf.Clamp(width * 0.5f, left + bossWidth * 0.5f, right - bossWidth * 0.5f);
            _boss.localScale = Vector3.one * (bossWidth / BossW);
            _boss.anchoredPosition = new Vector2(bossCenter - width * 0.5f, -12f);

            float scale = Mathf.Min(1f, (width - 2f * BottomMargin) / BarW);
            _bar.localScale = new Vector3(scale, scale, 1f);
            float sideSpace = (width - BarW * scale) * 0.5f;
            float aboveBar = BottomMargin * 2f + BarH * scale;
            _dropRack.anchoredPosition = new Vector2(BottomMargin,
                sideSpace < DropW + 2f * BottomMargin ? aboveBar : BottomMargin);
            _menu.anchoredPosition = new Vector2(-16f,
                sideSpace < _menu.rect.width + 32f ? aboveBar : BottomMargin);
        }

        void RenderDrops()
        {
            bool show = !_windowOpen && _world.RecentDrops.Count > 0;
            if (_dropRack.gameObject.activeSelf != show)
            {
                _dropRack.gameObject.SetActive(show);
                if (!show)
                {
                    _tip.Hide();
                    foreach (var drop in _drops) drop.ClearHover();
                }
            }
            if (!show) return;
            for (int i = 0; i < _drops.Length; i++)
            {
                var item = i < _world.RecentDrops.Count ? _world.RecentDrops[i] : null;
                if (item == _dropShown[i]) continue;
                _dropShown[i] = item;
                _drops[i].Root.gameObject.SetActive(item != null);
                if (item == null)
                {
                    if (_drops[i].Hovering) _tip.Hide();
                    _drops[i].Clear();
                }
                else _drops[i].Show(item, null);
                // A new drop pushed the row along under the pointer: the tooltip follows the slot's new item.
                if (_drops[i].Hovering) { if (item != null) { _tip.Show(item, "최근 획득"); _tip.PlaceBeside(_drops[i].Root); } else _tip.Hide(); }
            }
            foreach (var d in _drops) d.Tick(Time.unscaledTime);
        }

        void RenderTop(Hero h, float dt)
        {
            long key = h.Level * 10000L + _world.FloorIndex + h.EmberLevel * 1000000L + h.WickLevel * 10000000000L + (_world.FastDescent ? 7L : 0L)
                + (_world.FloorLock ? 1L << 40 : 0L) + (_world.CodexFirst ? 1L << 41 : 0L) + (_world.TopLoop ? 1L << 42 : 0L);
            bool changed = key != _whereKey;
            if (changed)
            {
                _whereKey = key;
                var act = _world.ActNow;
                string floor = _world.IsActBossFloor ? "보스" : (_world.FloorInAct + 1) + " / " + SimWorld.ActLength + "층";
                string location = "막 " + act.Numeral + " · " + act.Name + " · " + floor;
                int lap = _world.ActLoop - (EnemyRoster.Acts.Length - 1);
                _where.text = lap > 0 ? location + " · " + (lap + 1) + "회차" : location;
            }

            // Next goal: the next level, timed from the experience of the last minute or so.
            long total = (long)h.Level * 1000000000L + h.Xp;
            float now = Time.unscaledTime;
            if (_lastXpTotal < 0 || total < _lastXpTotal) { _lastXpTotal = total; _lastXpAt = now; }
            _etaTimer += dt;
            if (!changed && _etaTimer < 1f) return;
            _etaTimer = 0f;
            float span = now - _lastXpAt;
            if (span >= 1f)
            {
                double gained = total - _lastXpTotal;
                if (gained >= 1000000000L) gained = h.Xp; // a level-up: count what came after it
                double rate = gained / span;
                _xpRate = _xpRate <= 0 ? rate : _xpRate + (rate - _xpRate) * 0.1;
                _lastXpTotal = total; _lastXpAt = now;
            }
            _goal.text = _world.NextGoal();
            string progress = "Lv " + h.Level;
            if (h.EmberLevel > 0) progress += " <color=#ffb060>+" + h.EmberLevel + "</color>";
            if (h.WickLevel > 0) progress += "   심지 " + h.WickLevel;
            if (h.Level >= SimWorld.LevelCap && _world.PendingEmber > 0)
                progress += "   다음 환생 시 잔불 +" + _world.PendingEmber;
            else if (h.Level < SimWorld.LevelCap && _xpRate > 0.01)
                progress += "   ·   Lv " + (h.Level + 1) + "까지 약 " + Duration((h.XpToNext - h.Xp) / _xpRate);
            if (_world.FastDescent) progress += "   고속 진행 ×" + _world.RepeatMul;
            if (_world.FloorLock) progress += "   층 고정";
            else if (_world.CodexFirst) progress += "   도감 우선";
            else if (_world.TopLoop) progress += "   최상층 반복";
            _eta.text = progress;
        }

        void RenderBoss(float dt, float k)
        {
            Enemy boss = null;
            foreach (var e in _world.Enemies) if (e.Boss && e.Aggro && e.Alive) { boss = e; break; }
            _bossAlpha = Mathf.MoveTowards(_bossAlpha, boss != null ? 1f : 0f, dt / 0.3f);
            float a = Mathf.Round(_bossAlpha * 8f) / 8f;
            if (!Mathf.Approximately(_bossGroup.alpha, a)) _bossGroup.alpha = a;
            if (boss == null)
            {
                if (_bossAlpha <= 0f) { _bossShown = _bossTrailShown = 1f; _bossId = -1; }
                return;
            }
            if (boss.Id != _bossId)
            {
                _bossId = boss.Id;
                _bossName.text = string.IsNullOrEmpty(boss.Def.Name) ? "보스" : boss.Def.Name;
                _bossShown = _bossTrailShown = Mathf.Clamp01(boss.Stats.Hp / boss.Stats.MaxHp);
            }
            float frac = Mathf.Clamp01(boss.Stats.Hp / boss.Stats.MaxHp);
            _bossShown = Mathf.Lerp(_bossShown, frac, k);
            _bossTrailShown = Mathf.MoveTowards(_bossTrailShown, frac, dt * 0.35f); // the pale trail drains after the hit
            float w = BossW - 42f;
            var fs = new Vector2(Mathf.Round(w * _bossShown), 7f);
            var ts = new Vector2(Mathf.Round(w * Mathf.Max(_bossShown, _bossTrailShown)), 7f);
            if (_bossFill.rectTransform.sizeDelta != fs) _bossFill.rectTransform.sizeDelta = fs;
            if (_bossTrail.rectTransform.sizeDelta != ts) _bossTrail.rectTransform.sizeDelta = ts;
        }

        static string Duration(double seconds)
        {
            if (seconds < 60) return Mathf.Max(1, (int)seconds) + "초";
            if (seconds < 3600) return (int)(seconds / 60) + "분";
            int hrs = (int)(seconds / 3600), mins = (int)(seconds % 3600 / 60);
            return mins > 0 ? hrs + "시간 " + mins + "분" : hrs + "시간";
        }

        void RenderCard()
        {
            string key = null, text = null;
            RectTransform anchor = null;
            var h = _world.Hero;
            // Under an open window no HUD card (critique 8 P0: a skill card leaked out below the codex).
            var hs = _hoverSkill >= 0 && !_windowOpen ? h.Ring.Slots[_hoverSkill] : null;
            if (hs != null)
            {
                h.SkillUses.TryGetValue(hs.BaseId, out int uses);
                int lv = SkillBook.SkillLevel(uses);
                key = "s" + _hoverSkill + hs.Id + uses;
                if (key != _cardKey)
                {
                    // The shared skill card, brief (UX plan B2): what it does, its numbers, the resonance it sets up, 숙련.
                    var conv = h.Ring.ModsFor(_hoverSkill).Convert;
                    text = SkillCard.Build(h, hs, brief: true, elem: conv, sigil: h.Ring.Sigils[_hoverSkill]);
                }
                anchor = _frame[_hoverSkill].rectTransform;
            }
            else if (_windowOpen) { }
            else if (_hoverVial)
            {
                key = "v" + Mathf.CeilToInt(h.Stats.Hp) + (_world.Ignited ? 1 : 0) + Mathf.CeilToInt(_world.IgniteCooldownLeft);
                if (key != _cardKey)
                    text = "<b>생명력</b>  " + Mathf.CeilToInt(h.Stats.Hp) + " / " + Mathf.CeilToInt(h.Stats.MaxHp)
                        + "\n<color=#8a8178>" + (_world.Ignited ? "점화 중: 더 밝고 넓게 비춘다" : _world.IgniteCooldownLeft > 0f ? "재사용 대기 중" : "클릭 또는 Space: 등불 점화") + "</color>";
                anchor = _lifeOrb;
            }
            else if (_hoverWax)
            {
                key = "w" + _waxKey;
                if (key != _cardKey)
                    text = "<b>대공명</b>  " + _waxKey + "%\n<color=#8a8178>원소가 서로 터질 때마다 촛농이 차오르고, 가득 차면 대공명이 터진다</color>";
                anchor = _waxOrb;
            }
            else if (_hoverHeat)
            {
                key = "h";
                if (key != _cardKey)
                    text = "<b>" + ClassSelectPanel.ResourceOf(h.ClassId) + "</b>  직업 자원\n<color=#8a8178>싸울수록 찹니다. 가득 차면 다음 스킬이 위력 1.5배 · 범위 +30%로 나갑니다</color>";
                anchor = _heatBack.rectTransform;
            }
            // The menu needs no card: each button shows its name beside it and its key on a badge (loop 3).
            if (key == null) { if (_cardKey != null) { _cardKey = null; _card.gameObject.SetActive(false); } return; }
            if (key == _cardKey) return;
            _cardKey = key;
            _cardText.text = text;
            float w = Mathf.Min(hs != null ? 370f : 290f, _cardText.preferredWidth + 2f); // a skill card carries sentences
            _cardText.rectTransform.sizeDelta = new Vector2(w, 30f);
            float hgt = _cardText.preferredHeight + 12f;
            _card.sizeDelta = new Vector2(w + 16f, hgt);
            // Above the hovered thing, kept on screen.
            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            var top = new Vector2((corners[1].x + corners[2].x) / 2f, corners[1].y);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, top, null, out var local);
            var size = _root.rect.size;
            float x = Mathf.Clamp(local.x + size.x / 2f, _card.sizeDelta.x / 2f + 4f, size.x - _card.sizeDelta.x / 2f - 4f);
            _card.anchoredPosition = new Vector2(x, local.y + size.y / 2f + 6f);
            _card.gameObject.SetActive(true);
        }

        /// <summary>
        /// The see-through pixels of the cup reachable from its middle — the opening the wax fills — as a white mask
        /// cropped to them, and where that crop sits in the frame (top-down, scaled to the displayed orb).
        /// </summary>
        static Sprite CupOpening(Sprite frame, out Rect box)
        {
            var tr = frame.textureRect;
            int w = (int)tr.width, h = (int)tr.height, ox = (int)tr.x, oy = (int)tr.y, tw = frame.texture.width;
            var px = frame.texture.GetPixels32();
            var inside = new bool[w * h];
            var todo = new System.Collections.Generic.Stack<Vector2Int>();
            todo.Push(new Vector2Int(w / 2, h / 2));
            int x0 = w, x1 = -1, y0 = h, y1 = -1;
            while (todo.Count > 0)
            {
                var p = todo.Pop();
                if (p.x < 0 || p.y < 0 || p.x >= w || p.y >= h || inside[p.y * w + p.x] || px[(oy + p.y) * tw + ox + p.x].a > 40) continue;
                inside[p.y * w + p.x] = true;
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
                todo.Push(new Vector2Int(p.x + 1, p.y)); todo.Push(new Vector2Int(p.x - 1, p.y));
                todo.Push(new Vector2Int(p.x, p.y + 1)); todo.Push(new Vector2Int(p.x, p.y - 1));
            }
            int mw = x1 - x0 + 1, mh = y1 - y0 + 1;
            var mask = new Texture2D(mw, mh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var cols = new Color32[mw * mh];
            for (int y = 0; y < mh; y++)
                for (int x = 0; x < mw; x++)
                    cols[y * mw + x] = inside[(y + y0) * w + x + x0] ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            mask.SetPixels32(cols);
            mask.Apply();
            float s = Orb / w;
            box = new Rect(x0 * s, (h - 1 - y1) * s, mw * s, mh * s);
            return Sprite.Create(mask, new Rect(0f, 0f, mw, mh), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
