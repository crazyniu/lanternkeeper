using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// Automap in a box in the top-right corner, centred on the hero, on the same isometric diamond as the world: only what the lantern has
    /// lit is shown (a fog-of-war reveal around the hero), room edges bright like D2's automap lines, the boss room red,
    /// event and treasure rooms gold, the hero a lantern dot. Z toggles it (saved).
    /// </summary>
    public sealed class MinimapView
    {
        const int RevealRadius = 9;
        internal const float DockWidth = 232f, DockHeight = 116f, Margin = 16f;
        const float CellScale = 6.5f;

        readonly SimWorld _world;
        readonly RectTransform _root, _projection;
        readonly RawImage _map;
        readonly Image _hero;
        Texture2D _tex;
        Color32[] _px;
        bool[] _seen;
        Floor _builtFor;
        bool _dirty;
        public bool Visible { get; private set; }
        public bool Large { get; private set; }
        public bool Docked => _root.gameObject.activeSelf && !Large;

        public void ToggleLarge() { Large = !Large; Place(); }

        public bool Hit(Vector2 screen) => _root.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(_root, screen);

        static readonly Color32 None = new Color32(0, 0, 0, 0);
        static readonly Color32 FloorC = new Color32(125, 109, 82, 170);
        static readonly Color32 Edge = new Color32(232, 209, 153, 245);
        static readonly Color32 BossEdge = new Color32(230, 90, 70, 245);
        static readonly Color32 GoldEdge = new Color32(240, 200, 110, 245);

        public MinimapView(UiKit ui, SimWorld world)
        {
            _world = world;
            _root = UiKit.Rect(ui.Root, "Minimap", 0f, 0f, DockWidth, DockHeight);
            var frame = _root.gameObject.AddComponent<Image>();
            frame.sprite = ui.Catalog.Get(ui.Catalog.Has("ui/ui2_window_iron") ? "ui/ui2_window_iron" : UiFrame.Tooltip);
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = false;

            var viewport = UiKit.Fill(_root, "Viewport", 0f, 0f, 0f, 0f, new Color(0.035f, 0.04f, 0.035f, 0.94f));
            var clip = viewport.rectTransform;
            clip.anchorMin = Vector2.zero;
            clip.anchorMax = Vector2.one;
            clip.offsetMin = new Vector2(7f, 7f);
            clip.offsetMax = new Vector2(-7f, -7f);
            clip.gameObject.AddComponent<RectMask2D>();

            // A 45-degree turn and a half-height vertical scale project the floor texture onto the same diamond as the world.
            _projection = UiKit.Centered(clip, "Projection", 0f, 0f);
            var mapOrigin = UiKit.Centered(_projection, "Floor origin", 0f, 0f);
            mapOrigin.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var imageRect = UiKit.Centered(mapOrigin, "Discovered tiles", 0f, 0f);
            imageRect.pivot = Vector2.zero;
            _map = imageRect.gameObject.AddComponent<RawImage>();
            _map.raycastTarget = false;

            var marker = UiKit.Centered(clip, "Hero", 9f, 9f);
            marker.localRotation = Quaternion.Euler(0f, 0f, 45f);
            UiKit.Fill(marker, "outline", 0f, 0f, 9f, 9f, new Color(0.1f, 0.07f, 0.035f));
            _hero = UiKit.Fill(marker, "light", 2f, 2f, 5f, 5f, UiKit.Gold);
            Place();
            try { Visible = PlayerPrefs.GetInt("minimap", 1) == 1; } catch { Visible = true; }
            _root.gameObject.SetActive(Visible);
        }

        bool _hidden;

        public void Toggle()
        {
            Visible = !Visible;
            PlayerPrefs.SetInt("minimap", Visible ? 1 : 0);
            if (!Visible && Large) { Large = false; Place(); } // hidden: back to the corner next time
            _root.gameObject.SetActive(Visible && !_hidden);
        }

        /// <summary>Hidden behind full-screen choices without touching the saved toggle.</summary>
        public void Hide(bool hidden)
        {
            if (_hidden == hidden) return;
            _hidden = hidden;
            if (hidden && Large) { Large = false; Place(); }
            _root.gameObject.SetActive(Visible && !hidden);
        }

        void Place()
        {
            if (Large)
            {
                _root.anchorMin = new Vector2(0.23f, 0.28f);
                _root.anchorMax = new Vector2(0.77f, 0.72f);
                _root.offsetMin = _root.offsetMax = Vector2.zero;
            }
            else
            {
                _root.anchorMin = _root.anchorMax = _root.pivot = Vector2.one;
                _root.sizeDelta = new Vector2(DockWidth, DockHeight);
                _root.anchoredPosition = new Vector2(-Margin, -Margin);
            }
            float scale = CellScale * (Large ? 2f : 1f);
            _projection.localScale = new Vector3(0.70710678f * scale, -0.35355339f * scale, 1f);
        }

        void Build()
        {
            var f = _world.Floor;
            _builtFor = f;
            if (_tex == null || _tex.width != f.Width || _tex.height != f.Height)
            {
                if (_tex != null) Object.Destroy(_tex);
                _tex = new Texture2D(f.Width, f.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                _px = new Color32[f.Width * f.Height];
                _seen = new bool[f.Width * f.Height];
                _map.texture = _tex;
                _map.rectTransform.sizeDelta = new Vector2(f.Width, f.Height);
            }
            System.Array.Clear(_seen, 0, _seen.Length);
            for (int i = 0; i < _px.Length; i++) _px[i] = None;
            _dirty = true;
        }

        Color32 CellColor(Floor f, int x, int y)
        {
            bool edge = !f.IsWalkable(x + 1, y) || !f.IsWalkable(x - 1, y) || !f.IsWalkable(x, y + 1) || !f.IsWalkable(x, y - 1);
            if (!edge) return FloorC;
            var room = f.RoomAt(new Vec2(x + 0.5f, y + 0.5f));
            if (room == null) return Edge;
            return room.Kind == RoomKind.Boss ? BossEdge : room.Kind == RoomKind.Event || room.Kind == RoomKind.Treasure ? GoldEdge : Edge;
        }

        /// <summary>Once per Sim tick: light the cells around the hero.</summary>
        public void OnTick()
        {
            var f = _world.Floor;
            if (f == null) return;
            if (f != _builtFor) Build();
            int hx = (int)_world.Hero.Pos.X, hy = (int)_world.Hero.Pos.Y;
            for (int y = hy - RevealRadius; y <= hy + RevealRadius; y++)
            for (int x = hx - RevealRadius; x <= hx + RevealRadius; x++)
            {
                if (x < 0 || y < 0 || x >= f.Width || y >= f.Height) continue;
                int i = y * f.Width + x;
                if (_seen[i] || (x - hx) * (x - hx) + (y - hy) * (y - hy) > RevealRadius * RevealRadius || !f.IsWalkable(x, y)) continue;
                _seen[i] = true;
                _px[i] = CellColor(f, x, y);
                _dirty = true;
            }
        }

        public void Render(Vec2 heroPos)
        {
            if (!Visible || _tex == null) return;
            if (_dirty) { _tex.SetPixels32(_px); _tex.Apply(false); _dirty = false; }
            _map.rectTransform.anchoredPosition = new Vector2(-heroPos.X, -heroPos.Y);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
            _hero.color = new Color(1f, 0.8f * pulse + 0.15f, 0.45f, 1f);
        }
    }
}
