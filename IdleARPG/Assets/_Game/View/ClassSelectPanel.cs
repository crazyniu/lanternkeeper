using System;
using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>Four independent character saves, with the selected hunter's equipment and skills beside the roster.</summary>
    public sealed class ClassSelectPanel
    {
        const float Width = 948f, Height = 522f, RosterWidth = 268f, DetailX = 290f, DetailWidth = Width - DetailX;
        readonly UiKit _ui;
        readonly RectTransform _root;
        readonly Text[] _status = new Text[4];
        readonly Image[] _selection = new Image[4], _skillIcons = new Image[3];
        readonly Text[] _skills = new Text[3];
        readonly Text _name, _role, _gear, _style, _enterLabel;
        readonly Image _portrait, _light;
        readonly GameObject _back;
        readonly bool[] _saved = new bool[4];
        int _selected;
        public bool Visible { get; private set; }
        public bool Closable { get; private set; }
        public Action<string> OnPick;

        static readonly (string id, string portrait, string role, string equipment, string style, string[] skills, Color light)[] Classes =
        {
            ("ashknight", "portrait/ember_knight_B_lantern", "근접 · 대검 전사", "대검 · 판금",
                "휠윈드로 적진을 휩쓸고, 열기 흡수로 생명력을 되찾습니다. 처음 사냥하는 등불지기에게 어울립니다.",
                new[] { "ember_whirl", "ember_slash", "ash_leap" }, new Color(0.84f, 0.40f, 0.19f)),
            ("oathknight", "portrait/oath_knight_E_unveiled", "근접 · 성기사", "철퇴 · 판금",
                "방패 강타로 서리 낙인을 남긴 뒤 심판으로 과부하를 터뜨립니다. 방패를 앞세워 적 무리 속을 버팁니다.",
                new[] { "blessed_hammer", "zeal", "heaven_spears" }, new Color(0.89f, 0.71f, 0.38f)),
            ("windhunter", "portrait/wind_hunter_A_hooded_ranger", "원거리 · 궁수", "활 · 가죽",
                "갈래 화살과 속사로 멀리서 적을 몰아칩니다. 적이 다가오면 구르기 사격으로 거리를 다시 벌립니다.",
                new[] { "gale_volley", "chain_arrow", "arrow_rain" }, new Color(0.39f, 0.66f, 0.50f)),
            ("starseer", "portrait/star_seer_A_astrologer", "원거리 · 마법사", "지팡이 · 로브",
                "화염구로 태우고, 얼음 화살로 얼리고, 연쇄 번개로 감전시킵니다. 한 원소에 집중해 그 힘을 키워 보세요.",
                new[] { "fireball", "ice_bolt", "chain_lightning" }, new Color(0.53f, 0.53f, 0.89f)),
        };

        public static string ResourceOf(string id)
        {
            switch (id)
            {
                case "oathknight": return "맹세";
                case "windhunter": return "집중";
                case "starseer": return "시간";
                default: return "열기";
            }
        }

        public ClassSelectPanel(UiKit ui)
        {
            _ui = ui;
            _root = UiKit.Rect(ui.Root, "Class Select", 0f, 0f, 0f, 0f);
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;
            var veil = _root.gameObject.AddComponent<Image>();
            veil.color = new Color(0.024f, 0.024f, 0.025f, 0.98f);
            var page = UiKit.Centered(_root, "Roster", Width, Height);
            UiKit.Label(page, "캐릭터 선택", 0f, 4f, 380f, 45f, 32, TextAnchor.MiddleLeft, UiKit.Ink, title: true);
            UiKit.Label(page, "직업마다 진행 상황이 따로 저장됩니다.", 0f, 51f, 470f, 27f, 17, color: UiKit.Ink);
            ui.Button(page, "한국어 / 中文", Width - 136f, 11f, 136f, 36f, GameLanguage.Toggle).GetComponentInChildren<Text>().fontSize = 17;

            const float listTop = 93f, rowH = 81f, gap = 9f;
            for (int i = 0; i < Classes.Length; i++)
            {
                int index = i;
                var c = Classes[i];
                var row = UiKit.Fill(page, c.id, 0f, listTop + i * (rowH + gap), RosterWidth, rowH, Color.white);
                row.raycastTarget = true;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = row;
                var colors = button.colors;
                colors.normalColor = new Color(0.10f, 0.095f, 0.088f);
                colors.highlightedColor = colors.selectedColor = new Color(0.19f, 0.17f, 0.135f);
                colors.pressedColor = new Color(0.26f, 0.22f, 0.17f);
                button.colors = colors;
                button.onClick.AddListener(() => { UiKit.Clicked?.Invoke(); Select(index); });
                _selection[i] = UiKit.Fill(row.transform, "selected", 0f, 0f, 4f, rowH, UiKit.Gold);
                ui.Sprite(row.transform, c.portrait, 12f, 9f, 64f, 64f);
                UiKit.Label(row.transform, SkillBook.ClassName(c.id), 87f, 9f, 170f, 32f, 22, TextAnchor.MiddleLeft, UiKit.Ink, title: true);
                _status[i] = UiKit.Label(row.transform, "", 87f, 43f, 175f, 32f, 15, TextAnchor.MiddleLeft, UiKit.Ink);
            }

            var detail = UiKit.Fill(page, "Class details", DetailX, listTop, DetailWidth, 351f, new Color(0.075f, 0.073f, 0.070f));
            var frame = ui.Sprite(detail.transform, "ui/ui2_window_iron", -3f, -3f, DetailWidth + 6f, 357f, sliced: true);
            frame.fillCenter = false;
            _light = UiKit.Fill(detail.transform, "portrait light", 7f, 0f, 196f, 192f, Color.white);
            _light.sprite = UiKit.Glow(ui, 64);
            _portrait = ui.Sprite(detail.transform, Classes[0].portrait, 21f, 16f, 160f, 160f);
            _role = UiKit.Label(detail.transform, "", 206f, 22f, 423f, 24f, 17, TextAnchor.MiddleLeft, UiKit.Gold);
            _name = UiKit.Label(detail.transform, "", 204f, 51f, 425f, 52f, 34, TextAnchor.MiddleLeft, UiKit.Ink, title: true);
            _gear = UiKit.Label(detail.transform, "", 206f, 110f, 424f, 55f, 19, TextAnchor.UpperLeft, UiKit.Ink);
            UiKit.Fill(detail.transform, "rule", 23f, 183f, DetailWidth - 46f, 1f, UiKit.Line);
            UiKit.Label(detail.transform, "대표 스킬", 24f, 193f, 220f, 25f, 17, TextAnchor.MiddleLeft, UiKit.Gold);
            for (int i = 0; i < _skills.Length; i++)
            {
                float x = 24f + i * 206f;
                var cell = ui.Sprite(detail.transform, "ui/ui2_cell", x, 222f, 42f, 42f, sliced: true);
                _skillIcons[i] = ui.Sprite(cell.transform, "ui/dot", 5f, 5f, 32f, 32f);
                _skills[i] = UiKit.Label(detail.transform, "", x + 51f, 219f, 146f, 48f, 18, TextAnchor.MiddleLeft, UiKit.Ink);
            }
            _style = UiKit.Label(detail.transform, "", 24f, 278f, DetailWidth - 48f, 63f, 17, TextAnchor.UpperLeft, UiKit.Ink);
            _back = ui.Button(page, "돌아가기", 0f, 466f, 136f, 41f, () => Show(false)).gameObject;
            _back.GetComponentInChildren<Text>().fontSize = 18;
            var enter = ui.Button(page, "", Width - 185f, 466f, 185f, 41f, () => OnPick?.Invoke(Classes[_selected].id));
            _enterLabel = enter.GetComponentInChildren<Text>();
            _enterLabel.fontSize = 20;
            Show(false);
        }

        void Select(int index)
        {
            _selected = index;
            for (int i = 0; i < _selection.Length; i++) _selection[i].enabled = i == index;
            var c = Classes[index];
            _name.text = SkillBook.ClassName(c.id);
            _role.text = c.role;
            _gear.text = c.equipment + "\n전투 자원  " + ResourceOf(c.id);
            _style.text = c.style;
            _portrait.sprite = _ui.Catalog.Get(c.portrait);
            _light.color = new Color(c.light.r, c.light.g, c.light.b, 0.55f);
            for (int i = 0; i < _skills.Length; i++)
            {
                var skill = SkillBook.Get(c.skills[i]);
                _skills[i].text = skill.Name;
                _skillIcons[i].sprite = _ui.Catalog.Get("icon/skill_" + skill.Id);
            }
            _enterLabel.text = _saved[index] ? "사냥 계속하기" : "사냥 시작하기";
        }

        public void Open(string current, Func<string, string> status, bool closable)
        {
            Closable = closable;
            _back.SetActive(closable);
            int selected = 0;
            for (int i = 0; i < Classes.Length; i++)
            {
                string id = Classes[i].id;
                string summary = status?.Invoke(id);
                _saved[i] = summary != null;
                bool active = closable && current == id;
                if (active) selected = i;
                _status[i].text = (active ? "▶ " : "") + (summary ?? "새 캐릭터");
                _status[i].color = active ? UiKit.Gold : UiKit.Ink;
            }
            Select(selected);
            Show(true);
        }

        public void Show(bool v)
        {
            Visible = v;
            _root.gameObject.SetActive(v);
            if (v) _root.SetAsLastSibling();
        }

        public static string PortraitOf(string classId)
        {
            foreach (var c in Classes) if (c.id == classId) return c.portrait;
            return null;
        }

        public static string ClassAt(int index) => Classes[Mathf.Clamp(index, 0, Classes.Length - 1)].id;
    }
}
