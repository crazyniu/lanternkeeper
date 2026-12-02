using System;
using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// 희승 11-24 "전설이나 고유 아이템들도, 디아블로에서 먹었을때는 되게 기분 좋았는데, 이건 그렇지 않아": the find of a
    /// legendary or unique gets its own moment (docs/research/1124_legendary_drop_feel.md): the shaft stands on the floor
    /// first (DropView), and as the piece flies into the bag a card rises at the top of the screen — the item at 2×
    /// in a pool of its rarity's light, "전설 발견" / "고유 발견" (and 처음 발견 for a unique never seen), the name in the
    /// rarity's colour, what it is, its power in one sentence and what it means for the hero (worn, ▲, ⇄ or kept).
    /// One at a time, the rest queue; a click opens the bag.
    /// </summary>
    public sealed class LootReveal
    {
        const float MaxWidth = 476f, Top = 100f, Pad = 16f, TextX = 102f;
        const float Hold = 4.2f, In = 0.18f, Out = 0.45f;
        /// <summary>When the card follows the drop: the shaft's arc and lie (DropView: 0.35 s + 2.6 s for a jackpot).</summary>
        const float Delay = 2.6f;
        readonly UiKit _ui;
        readonly RectTransform _card;
        readonly CanvasGroup _group;
        readonly Image _glow, _icon, _edgeTop, _edgeBottom;
        readonly Text _kind, _name, _base, _power, _verdict;
        readonly Queue<(Item item, float at)> _queue = new Queue<(Item, float)>();
        Item _shown;
        float _t = -1f;
        public Action OnOpenBag;
        public bool Visible => _card.gameObject.activeSelf;
        float _canvasWidth;

        public LootReveal(UiKit ui)
        {
            _ui = ui;
            _card = UiKit.Rect(ui.Root, "Loot Reveal", 0f, 0f, MaxWidth, 0f);
            _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 1f);
            _card.pivot = new Vector2(0.5f, 1f);
            _group = _card.gameObject.AddComponent<CanvasGroup>();
            var back = _card.gameObject.AddComponent<Image>();
            back.color = new Color(0.03f, 0.025f, 0.035f, 0.94f);
            back.raycastTarget = true;
            var frame = ui.Sprite(_card, ui.Catalog.Has("ui/ui_tooltip_frame") ? "ui/ui_tooltip_frame" : UiFrame.Window,
                0f, 0f, 0f, 0f, sliced: true);
            frame.preserveAspect = false;
            frame.rectTransform.anchorMin = Vector2.zero;
            frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.offsetMin = new Vector2(-3f, -3f);
            frame.rectTransform.offsetMax = new Vector2(3f, 3f);

            _edgeTop = UiKit.Fill(_card, "edge", 0f, 0f, 0f, 2f, Color.white);
            _edgeTop.rectTransform.anchorMax = Vector2.one;
            _edgeBottom = UiKit.Fill(_card, "edge", 0f, 0f, 0f, 1f, Color.white);
            _edgeBottom.rectTransform.anchorMin = Vector2.zero;
            _edgeBottom.rectTransform.anchorMax = Vector2.right;
            _edgeBottom.rectTransform.pivot = Vector2.zero;

            _glow = UiKit.Fill(_card, "glow", 0f, 0f, 96f, 96f, Color.white);
            _glow.sprite = UiKit.Glow(ui, 64);
            UiKit.Fill(_card, "well", Pad, Pad, 72f, 72f, new Color(0.02f, 0.02f, 0.025f, 0.7f));
            _icon = ui.Sprite(_card, "ui/dot", Pad + 4f, Pad + 4f, 64f, 64f);
            _kind = UiKit.Label(_card, "", 0f, 0f, 0f, 0f, 16, color: UiKit.Gold);
            _name = UiKit.Label(_card, "", 0f, 0f, 0f, 0f, 24, color: Color.white, title: true);
            _base = UiKit.Label(_card, "", 0f, 0f, 0f, 0f, 16, color: new Color(0.81f, 0.78f, 0.73f));
            _power = UiKit.Label(_card, "", 0f, 0f, 0f, 0f, 17, color: UiKit.Gold);
            _verdict = UiKit.Label(_card, "", 0f, 0f, 0f, 0f, 16, color: UiKit.Ink);

            var clip = UiKit.Rect(_card, "shine clip", 0f, 0f, 0f, 0f);
            clip.anchorMin = Vector2.zero;
            clip.anchorMax = Vector2.one;
            clip.offsetMin = clip.offsetMax = Vector2.zero;
            clip.gameObject.AddComponent<RectMask2D>();
            _shine = UiKit.Fill(clip, "shine", -60f, 0f, 46f, 0f, new Color(1f, 0.95f, 0.8f, 0f));
            _shine.rectTransform.anchorMin = Vector2.zero;
            _shine.sprite = UiKit.Glow(ui, 64);

            _equip = ui.Button(_card, "장착", 0f, 0f, 84f, 34f, Equip);
            _look = ui.Button(_card, "가방에서 보기", 0f, 0f, 126f, 34f, () => { _t = Mathf.Max(_t, Hold + In); OnOpenBag?.Invoke(); });
            _equip.GetComponentInChildren<Text>().fontSize = 16;
            _look.GetComponentInChildren<Text>().fontSize = 16;
            var p = _card.gameObject.AddComponent<UiPointer>();
            p.LeftClick = () => { _t = Mathf.Max(_t, Hold + In); OnOpenBag?.Invoke(); };
            p.Enter = () => _hover = true; // the card stays while the pointer reads it
            p.Exit = () => _hover = false;
            _card.gameObject.SetActive(false);
            var flash = UiKit.Rect(ui.Root, "Loot Flash", 0f, 0f, 0f, 0f);
            flash.anchorMin = Vector2.zero; flash.anchorMax = Vector2.one;
            flash.offsetMin = flash.offsetMax = Vector2.zero;
            _flash = flash.gameObject.AddComponent<Image>();
            _flash.raycastTarget = false;
            _flash.enabled = false;
        }

        readonly Image _shine;
        readonly Button _equip, _look;
        SimWorld _world;
        bool _hover;

        void Equip()
        {
            if (_world == null || _shown == null || !_world.EquipFromBag(_shown.Uid)) return;
            _verdict.text = "<color=#9fd28a>착용했습니다</color>";
            _equip.gameObject.SetActive(false);
            Layout();
            OnEquipped?.Invoke();
        }

        /// <summary>Raised after the card's 장착 so the game saves soon.</summary>
        public Action OnEquipped;
        /// <summary>Raised as a card lands (its sting: GameBootstrap plays the sound).</summary>
        public Action<Item> OnShown;

        /// <summary>
        /// A full-screen wash of the rarity's colour, gone in 0.4 s (critique 7 #1: the find needed a flash, not only a card).
        /// Under the card, over the world and the HUD; it never takes a click.
        /// </summary>
        Image _flash;
        float _flashT = -1f;

        /// <summary>Takes this tick's drops; a legendary or unique gets a card once its shaft has stood a moment.</summary>
        public void OnTick(List<SimEvent> events)
        {
            foreach (var ev in events)
                if (ev.Type == SimEventType.Drop && ev.Item != null && ev.Item.Rarity >= Rarity.Legendary)
                    _queue.Enqueue((ev.Item, Time.unscaledTime + Delay));
        }

        public void Render(SimWorld world, bool hidden)
        {
            if (hidden)
            {
                _card.gameObject.SetActive(false);
                _hover = false;
                _flashT = -1f;
                _flash.enabled = false;
                DamageNumbers.Blocked = Rect.zero;
                return;
            }
            float dt = Time.unscaledDeltaTime;
            if (_flashT >= 0f)
            {
                _flashT += dt;
                float f = 1f - _flashT / 0.4f;
                if (f <= 0f) { _flashT = -1f; _flash.enabled = false; }
                else if (_shown != null) { var fc = ItemStyle.Color(_shown.Rarity); _flash.color = new Color(fc.r, fc.g, fc.b, 0.2f * f * f); }
            }
            if (_shown == null)
            {
                // A card waits while a window is open (it would cover the window's head) and shows when the view is clear.
                if (_queue.Count == 0 || _queue.Peek().at > Time.unscaledTime) { _card.gameObject.SetActive(false); return; }
                Show(world, _queue.Dequeue().item);
            }
            else if (!Visible || _canvasWidth != _ui.Size.x)
            {
                _card.gameObject.SetActive(true);
                Layout();
            }
            if (!(_hover && _t > In && _t < In + Hold)) _t += dt;
            float a = _t < In ? _t / In : _t < In + Hold ? 1f : 1f - (_t - In - Hold) / Out;
            // The sweep: once across, 0.15–0.75 s; the name and the item pop with it.
            float sweep = Mathf.Clamp01((_t - 0.15f) / 0.6f);
            _shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-60f, _card.rect.width + 20f, sweep), 0f);
            _shine.color = new Color(1f, 0.95f, 0.8f, sweep > 0f && sweep < 1f ? 0.35f : 0f);
            float pop = _t < 0.12f ? Mathf.Lerp(0.6f, 1.15f, _t / 0.12f) : _t < 0.3f ? Mathf.Lerp(1.15f, 1f, (_t - 0.12f) / 0.18f) : 1f;
            _icon.rectTransform.localScale = new Vector3(pop, pop, 1f);
            float namePop = _t < 0.25f ? Mathf.Lerp(1.035f, 1f, _t / 0.25f) : 1f;
            _name.rectTransform.localScale = new Vector3(namePop, namePop, 1f);
            if (a <= 0f && _t > In) { _shown = null; _card.gameObject.SetActive(false); DamageNumbers.Blocked = Rect.zero; return; }
            var size = _ui.Size;
            float rise = _t < In ? (1f - _t / In) * 10f : 0f;
            float y = Top + rise;
            var position = _card.anchoredPosition;
            _card.anchoredPosition = new Vector2(position.x, -y);
            float width = _card.rect.width;
            float height = _card.rect.height;
            DamageNumbers.Blocked = new Rect(0.5f + (position.x - width / 2f - 8f) / size.x,
                1f - (y + height + 8f) / size.y, (width + 16f) / size.x, (height + 16f) / size.y);
            _group.alpha = Mathf.Clamp01(a);
            var c = ItemStyle.Color(_shown.Rarity);
            _glow.color = new Color(c.r, c.g, c.b, 0.35f + 0.12f * Mathf.Sin(_t * 3f));
        }

        void Show(SimWorld world, Item it)
        {
            _shown = it;
            _world = world;
            _t = 0f;
            _hover = false;
            _card.gameObject.SetActive(true);
            _flash.transform.SetAsLastSibling();
            _card.SetAsLastSibling(); // over the HUD; a window opened later rises over it
            _flashT = 0f;
            _flash.enabled = true;
            OnShown?.Invoke(it);
            var c = ItemStyle.Color(it.Rarity);
            _edgeTop.color = _edgeBottom.color = new Color(c.r, c.g, c.b, 0.9f);
            _icon.sprite = _ui.Catalog.Get(ItemStyle.Icon(it));
            bool unique = it.Rarity == Rarity.Unique;
            bool first = unique && FirstFind(it.Name);
            _kind.text = "<color=" + ItemStyle.Hex(it.Rarity) + ">" + (unique ? "고유 발견" : "전설 발견") + "</color>"
                + (first ? "  <color=#ffe7a0>· 처음 발견!</color>" : "") + (it.GreaterCount > 0 ? "  <color=#ffd24d>" + new string('★', it.GreaterCount) + " 대옵션</color>" : "");
            _name.text = it.Name;
            _name.color = c;
            var b = ItemData.Base(it.BaseId);
            string baseText = (b != null ? b.Name + " · " : "") + "아이템 레벨 " + it.Ilvl;
            var ess = string.IsNullOrEmpty(it.EssenceId) ? null : ItemData.Essence(it.EssenceId);
            _power.text = ess != null ? (unique ? "고유 효과: " : "전설 효과: ") + ess.Text : "";
            // A unique's lore line under its name's facts, as D2 told it (11-24 UniqueDef.Flavor).
            var u = unique && !string.IsNullOrEmpty(it.UniqueId) ? ItemData.Unique(it.UniqueId) : null;
            bool lore = u != null && !string.IsNullOrEmpty(u.Flavor);
            _base.text = lore ? baseText + "\n<color=#c1af8c>“" + u.Flavor + "”</color>" : baseText;
            _verdict.text = Verdict(world, it);
            // 장착 only where it can be worn now and is not worn yet; the bag button always.
            bool inBag = world.Bag.Items.Contains(it);
            _equip.gameObject.SetActive(inBag && HeroStats.Compare(world.Hero, it).Arrow != GearArrow.Locked);
            Layout();
        }

        void Layout()
        {
            _canvasWidth = _ui.Size.x;
            float right = _canvasWidth - MinimapView.DockWidth - MinimapView.Margin - 8f;
            float width = Mathf.Min(MaxWidth, _canvasWidth - 2f * Pad, Mathf.Max(300f, right - Pad));
            // At narrower desktop sizes the card slides left to keep the minimap and hunt readings visible.
            float center = Mathf.Max(Pad + width / 2f, Mathf.Min(_canvasWidth / 2f, right - width / 2f));
            float headWidth = width - TextX - Pad;
            float y = PlaceText(_kind, TextX, Pad, headWidth) + 2f;
            y = PlaceText(_name, TextX, y, headWidth) + 4f;
            y = PlaceText(_base, TextX, y, headWidth);
            y = Mathf.Max(y, Pad + 72f) + 10f;
            float bodyWidth = width - 2f * Pad;
            if (_power.text.Length > 0) y = PlaceText(_power, Pad, y, bodyWidth) + 6f;
            y = PlaceText(_verdict, Pad, y, bodyWidth) + 12f;
            var look = (RectTransform)_look.transform;
            var equip = (RectTransform)_equip.transform;
            look.anchoredPosition = new Vector2(width - Pad - look.sizeDelta.x, -y);
            equip.anchoredPosition = new Vector2(look.anchoredPosition.x - 8f - equip.sizeDelta.x, -y);
            _card.sizeDelta = new Vector2(width, y + look.sizeDelta.y + Pad);
            _card.anchoredPosition = new Vector2(center - _canvasWidth / 2f, -Top);
        }

        static float PlaceText(Text label, float x, float top, float width)
        {
            var rect = label.rectTransform;
            rect.anchoredPosition = new Vector2(x, -top);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            float height = Mathf.Ceil(label.preferredHeight);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            return top + height;
        }

        /// <summary>What the find means now: worn already (auto-equip took it), better, a trade, or kept for later.</summary>
        static string Verdict(SimWorld world, Item it)
        {
            var h = world.Hero;
            foreach (var worn in h.Gear.Spots) if (worn == it) return "<color=#9fd28a>바로 착용했습니다</color>";
            if (!world.Bag.Items.Contains(it)) return "<color=#bcb5a9>가방이 가득 차 잿 파편이 되었습니다</color>";
            var cmp = HeroStats.Compare(h, it);
            float pct = (cmp.Power - 1f) * 100f;
            switch (cmp.Arrow)
            {
                case GearArrow.BigUp: case GearArrow.Up: return "<color=#5BD66B>▲ 전투력 +" + pct.ToString("0") + "%</color>  <color=#bcb5a9>공격 " + Signed(cmp.Offence) + " · 생존 " + Signed(cmp.Survival) + "</color>";
                // A find is never shown as a loss on its card (critique 8: "−23%" made the best find read as junk).
                case GearArrow.Trade: return "<color=#FFD24D>⇄ 지금 장비와 다른 방향</color>  <color=#bcb5a9>가방에서 비교해 보세요</color>";
                case GearArrow.Locked: return "<color=#bcb5a9>" + (HeroStats.FitsClass(it, h.ClassId) ? "요구 레벨 " + it.ReqLevel : "다른 직업 전용") + " · 가방에 보관했습니다</color>";
                default: return "<color=#bcb5a9>지금 장비가 더 낫습니다 · 가방에 보관했습니다</color>";
            }
        }

        static string Signed(float ratio) { float v = (ratio - 1f) * 100f; return (v >= 0f ? "+" : "−") + Mathf.Abs(v).ToString("0") + "%"; }

        /// <summary>True the first time this unique is ever found on this machine (kept per player, not per character).</summary>
        static bool FirstFind(string name)
        {
            try
            {
                string seen = PlayerPrefs.GetString("uniques_seen", "");
                string key = "|" + name + "|";
                if (seen.Contains(key)) return false;
                PlayerPrefs.SetString("uniques_seen", (seen.Length == 0 ? "|" : seen) + name + "|");
                return true;
            }
            catch { return false; }
        }
    }
}
