using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    public sealed class JournalPanel
    {
        const float Width = 780f, Height = 518f;
        readonly RectTransform _win;
        readonly ScrollRect _list;
        readonly Text[] _tabLabels = new Text[2];
        readonly Text _empty;
        readonly List<GameObject> _rows = new List<GameObject>();
        List<(DateTime at, string text)> _history;
        int _tab;
        public bool Visible => _win.gameObject.activeSelf;

        public JournalPanel(UiKit ui)
        {
            _win = ui.Window("Journal Panel", Width, Height, "알림 기록", () => _win.gameObject.SetActive(false), out _);
            string[] names = { "중요", "분해" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                _tabLabels[i] = ui.Button(_win, names[i], 18f + i * 138f, 48f, 132f, 34f,
                    () => { _tab = index; Fill(); }).GetComponentInChildren<Text>();
            }
            _list = UiKit.ReadingColumn(_win, "Entries", 18f, 96f, Width - 36f, Height - 116f);
            _empty = UiKit.Label(_win, "", 20f, 110f, Width - 40f, 80f, 18, TextAnchor.MiddleCenter, UiKit.Dim);
            _win.gameObject.SetActive(false);
        }

        public void Toggle(List<(DateTime at, string text)> history)
        {
            _win.gameObject.SetActive(!Visible);
            if (!Visible) return;
            _history = history;
            _win.SetAsLastSibling();
            Fill();
        }

        void Fill()
        {
            foreach (var row in _rows) { row.SetActive(false); UnityEngine.Object.Destroy(row); }
            _rows.Clear();
            for (int i = 0; i < _tabLabels.Length; i++) _tabLabels[i].color = _tab == i ? UiKit.Gold : UiKit.Ink;
            for (int i = _history.Count - 1; i >= 0; i--)
            {
                var entry = _history[i];
                if (entry.text.Contains("분해 · 잿 파편") != (_tab == 1)) continue;
                var row = UiKit.Rect(_list.content, "entry", 0f, 0f, 0f, 0f);
                _rows.Add(row.gameObject);
                row.gameObject.AddComponent<Image>().color = new Color(0.085f, 0.078f, 0.075f);
                var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(12, 12, 8, 8);
                layout.spacing = 14f;
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = false;
                var time = UiKit.Label(row, entry.at.ToString("HH:mm"), 0f, 0f, 0f, 0f, 16, color: UiKit.Dim);
                var clock = time.gameObject.AddComponent<LayoutElement>();
                clock.minWidth = clock.preferredWidth = 52f;
                var line = UiKit.Label(row, entry.text, 0f, 0f, 0f, 0f, 17);
                line.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }
            _empty.text = _tab == 0 ? "아직 남길 만한 기록이 없습니다." : "분해 기록이 없습니다.";
            _empty.gameObject.SetActive(_rows.Count == 0);
            _list.StopMovement();
            _list.content.anchoredPosition = Vector2.zero;
        }
    }
}
