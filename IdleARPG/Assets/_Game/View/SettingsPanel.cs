using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>Display, sound and hunt preferences. Indices match GameBootstrap.ChangeSetting and its number keys.</summary>
    public sealed class SettingsPanel
    {
        const float Width = 792f, Height = 532f, ColumnWidth = 352f, RowHeight = 45f;
        readonly RectTransform _win;
        readonly Text[] _values = new Text[13];
        readonly Image[] _knobs = new Image[13];
        readonly Image[] _tracks = new Image[13];
        public bool Visible { get; private set; }
        public Action<int> OnPick;
        public Action OnCharacters;

        public SettingsPanel(UiKit ui)
        {
            _win = UiKit.Centered(ui.Root, "Settings Panel", Width, Height);
            var panel = _win.gameObject.AddComponent<Image>();
            panel.color = new Color(0.065f, 0.061f, 0.057f);
            var frame = ui.Sprite(_win, "ui/ui2_window_iron", -5f, -5f, Width + 10f, Height + 10f, sliced: true);
            frame.fillCenter = false;
            UiKit.Label(_win, "설정", 28f, 15f, 330f, 44f, 31, TextAnchor.MiddleLeft, UiKit.Ink, title: true);
            ui.Button(_win, "×", Width - 62f, 18f, 36f, 36f, Toggle).GetComponentInChildren<Text>().fontSize = 23;
            UiKit.Fill(_win, "header rule", 28f, 68f, Width - 56f, 1f, UiKit.Line);
            UiKit.Fill(_win, "column rule", Width * 0.5f, 88f, 1f, 355f, UiKit.Line);

            const float left = 28f, right = 412f;
            Section("화면 및 효과", left, 82f);
            Row(ui, 7, "전체 화면", left, 114f, true);
            Row(ui, 0, "화면 흔들림", left, 159f, true);
            Row(ui, 1, "피격 섬광", left, 204f, true);
            Row(ui, 10, "피 표현", left, 249f, true);
            Row(ui, 2, "스킬 효과 강도", left, 294f, false);
            Row(ui, 4, "분신 이펙트", left, 339f, false);
            Row(ui, 3, "피해 숫자", left, 384f, false);

            Section("언어와 서체", right, 82f);
            Row(ui, 12, "언어", right, 114f, false);
            Row(ui, 11, "글꼴", right, 159f, false);
            Section("소리", right, 213f);
            Row(ui, 6, "게임 소리", right, 240f, true);
            Row(ui, 5, "배경음", right, 285f, true);
            Section("사냥 설정", right, 339f);
            Row(ui, 8, "자동 점화", right, 366f, true);
            Row(ui, 9, "화면 위 알림", right, 411f, true);
            UiKit.Fill(_win, "footer rule", 28f, 469f, Width - 56f, 1f, UiKit.Line);
            ui.Button(_win, "캐릭터 선택", 28f, 481f, 164f, 36f, () => OnCharacters?.Invoke())
                .GetComponentInChildren<Text>().fontSize = 18;
            Show(false);
        }

        void Section(string title, float x, float y)
        {
            UiKit.Label(_win, title, x, y, ColumnWidth, 28f, 19, TextAnchor.MiddleLeft, UiKit.Gold, title: true);
        }

        void Row(UiKit ui, int index, string label, float x, float y, bool toggle)
        {
            var body = UiKit.Fill(_win, label, x, y, ColumnWidth, RowHeight - 2f, Color.white);
            body.raycastTarget = true;
            var button = body.gameObject.AddComponent<Button>();
            button.targetGraphic = body;
            var colors = button.colors;
            colors.normalColor = new Color(0.095f, 0.09f, 0.08f);
            colors.highlightedColor = colors.selectedColor = new Color(0.21f, 0.18f, 0.13f);
            colors.pressedColor = new Color(0.28f, 0.22f, 0.14f);
            button.colors = colors;
            button.onClick.AddListener(() => { UiKit.Clicked?.Invoke(); OnPick?.Invoke(index); });

            UiKit.Label(body.transform, label, 13f, 0f, 180f, RowHeight - 2f, 19, TextAnchor.MiddleLeft, UiKit.Ink);
            if (toggle)
            {
                _tracks[index] = UiKit.Fill(body.transform, "track", ColumnWidth - 64f, 12f, 46f, 20f, Color.white);
                _knobs[index] = UiKit.Fill(_tracks[index].transform, "knob", 3f, 3f, 16f, 14f, Color.white);
                return;
            }
            _values[index] = UiKit.Label(body.transform, "", 184f, 0f, ColumnWidth - 217f, RowHeight - 2f,
                18, TextAnchor.MiddleRight, UiKit.Gold);
            UiKit.Label(body.transform, "›", ColumnWidth - 28f, 0f, 20f, RowHeight - 2f, 21, TextAnchor.MiddleCenter, UiKit.Ink);
        }

        void Switch(int i, bool on)
        {
            _tracks[i].color = on ? new Color(0.56f, 0.40f, 0.21f) : new Color(0.24f, 0.23f, 0.21f);
            _knobs[i].color = on ? new Color(1f, 0.88f, 0.62f) : new Color(0.64f, 0.61f, 0.57f);
            _knobs[i].rectTransform.anchoredPosition = new Vector2(on ? 27f : 3f, -3f);
        }

        public void Refresh(bool music, bool muted, string numbers, bool fullscreen, bool autoIgnite)
        {
            Switch(0, GameSettings.Shake);
            Switch(1, GameSettings.HitFlash);
            Switch(5, music);
            Switch(6, !muted);
            Switch(7, fullscreen);
            Switch(8, autoIgnite);
            Switch(9, GameSettings.Notices);
            Switch(10, GameSettings.Blood);
            _values[2].text = GameSettings.FxName;
            _values[3].text = numbers;
            _values[4].text = GameSettings.EchoName;
            _values[11].text = UiFont.SetNames[UiFont.Set];
            _values[12].text = GameLanguage.Chinese ? "简体中文" : "한국어";
        }

        public void Toggle() => Show(!Visible);

        public void Show(bool v)
        {
            Visible = v;
            _win.gameObject.SetActive(v);
            if (v) _win.SetAsLastSibling();
        }
    }
}
