using System.Collections.Generic;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    public sealed class MailboxPanel
    {
        const float W = 876f, H = 510f;
        readonly UiKit _ui;
        readonly SimWorld _world;
        readonly RectTransform _win;
        readonly ScrollRect _list, _page;
        readonly Text _count, _title, _body;
        readonly List<LetterDef> _opened = new List<LetterDef>();
        int _sel, _known = -1;

        public bool Visible => _win.gameObject.activeSelf;
        public MailboxPanel(UiKit ui, SimWorld world)
        {
            _ui = ui;
            _world = world;
            _win = ui.Window("Mailbox Panel", W, H, "이야기", Toggle, out _);
            _count = UiKit.Label(_win, "", 20f, 45f, 248f, 30f, 17, color: UiKit.Gold);
            _list = UiKit.ReadingColumn(_win, "Letters", 20f, 82f, 236f, H - 98f);
            UiKit.Fill(_win, "paper", 272f, 48f, W - 290f, H - 68f, new Color(0.115f, 0.10f, 0.09f));
            _page = UiKit.ReadingColumn(_win, "Letter", 290f, 64f, W - 326f, H - 98f, 8);
            _title = UiKit.Label(_page.content, "", 0f, 0f, 0f, 0f, 24, color: UiKit.Gold, title: true);
            _body = UiKit.Label(_page.content, "", 0f, 0f, 0f, 0f, 18);
            _body.lineSpacing = 1.35f;
            _win.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            _win.gameObject.SetActive(!Visible);
            if (Visible) { _win.SetAsLastSibling(); _known = -1; Render(); }
        }

        public void Move(int step)
        {
            if (_opened.Count == 0) return;
            Select((_sel + step + _opened.Count) % _opened.Count);
            _list.verticalNormalizedPosition = _opened.Count > 1 ? 1f - (float)_sel / (_opened.Count - 1) : 1f;
        }

        public void Render()
        {
            if (!Visible || _known == _world.Hero.Letters.Count) return;
            _known = _world.Hero.Letters.Count;
            foreach (Transform row in _list.content) { row.gameObject.SetActive(false); Object.Destroy(row.gameObject); }
            _opened.Clear();
            var letters = new List<LetterDef>(_world.LettersFor());
            foreach (var letter in letters)
            {
                if (!_world.Hero.Letters.Contains(letter.Id)) continue;
                int index = _opened.Count;
                _opened.Add(letter);
                var button = _ui.Button(_list.content, letter.Title, 0f, 0f, 236f, 40f, () => Select(index));
                button.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            }
            foreach (var letter in letters)
                if (!_world.Hero.Letters.Contains(letter.Id))
                    UiKit.Label(_list.content, letter.Hint, 0f, 0f, 0f, 0f, 15, color: UiKit.Dim);
            _count.text = _opened.Count + " / " + letters.Count;
            if (_opened.Count == 0) { _title.text = ""; _body.text = "아직 남은 기록이 없습니다."; return; }
            Select(Mathf.Clamp(_sel, 0, _opened.Count - 1));
        }

        void Select(int index)
        {
            _sel = index;
            var letter = _opened[index];
            _world.MarkRead(letter.Id);
            var buttons = _list.content.GetComponentsInChildren<Button>();
            for (int i = 0; i < buttons.Length; i++)
            {
                var label = buttons[i].GetComponentInChildren<Text>();
                var entry = _opened[i];
                label.text = entry.Title + (_world.Hero.LettersRead.Contains(entry.Id) ? "" : "  •");
                label.color = i == index ? UiKit.Gold : UiKit.Ink;
            }
            _title.text = letter.Title;
            _body.text = letter.Text;
            _page.StopMovement();
            _page.content.anchoredPosition = Vector2.zero;
        }
    }
}
