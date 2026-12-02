using Lanternkeeper.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace Lanternkeeper.View
{
    /// <summary>
    /// F1 테스트 패널 (arpg-ui-ux-patterns.md #15): live numbers (DPS, act, floor, enemies, rates, FPS) and shortcuts to
    /// check content fast — jump to any act, levels, legendaries, skill mastery. Changes go into the save like play does.
    /// </summary>
    public sealed class DebugPanel
    {
        readonly RectTransform _root;
        readonly Text _text, _state;
        readonly SimWorld _world;
        float _fps, _refresh;
        public bool Visible { get; private set; }
        /// <summary>Set by GameBootstrap's late preview: saving is off for the rest of this run.</summary>
        public bool Previewing;

        /// <summary>Test builds only: its shortcuts grant levels and legendaries into the save. Off before release.</summary>
        public static bool Enabled => Application.isEditor || Debug.isDebugBuild;

        public DebugPanel(UiKit ui, SimWorld world)
        {
            _world = world;
            _root = ui.Window("Debug Panel", 850f, 356f, "테스트 패널", Toggle, out _);
            _state = UiKit.Label(_root, "", 20f, 48f, 806f, 26f, 16, color: UiKit.Gold);
            UiKit.Fill(_root, "divider", 430f, 90f, 1f, 238f, UiKit.Line);
            _text = UiKit.Label(_root, "", 20f, 90f, 392f, 246f, 17);
            _text.lineSpacing = 1.45f;
            var keys = UiKit.Label(_root,
                "<color=#ffd38a>[1]~[6]</color>  막 I~VI 처음으로\n" +
                "<color=#ffd38a>[0]</color>  이 막의 보스 층으로\n" +
                "<color=#ffd38a>[7]</color>  레벨 +5\n" +
                "<color=#ffd38a>[8]</color>  전설 장비 3개\n" +
                "<color=#ffd38a>[9]</color>  고리 스킬 숙련 +5\n" +
                "<color=#ffd38a>[P]</color>  후반 미리보기 (저장 안 함, 다시 켜면 원래대로)",
                452f, 90f, 378f, 246f, 17);
            keys.lineSpacing = 1.35f;
            Show(false);
        }

        public void Toggle() => Show(!Visible);

        public void Show(bool v)
        {
            Visible = v;
            _root.gameObject.SetActive(v);
            if (v) _root.SetAsLastSibling();
            _refresh = 0f;
        }

        /// <summary>Digit actions: 1–6 act start, 7 levels +5, 8 three legendaries, 9 ring mastery +5, 0 this act's boss.</summary>
        public void Act(int digit)
        {
            var h = _world.Hero;
            switch (digit)
            {
                case 1: case 2: case 3: case 4: case 5: case 6:
                    _world.GoToFloor(SimWorld.ActLength * (digit - 1));
                    break;
                case 7:
                    for (int i = 0; i < 5 && h.Level < SimWorld.LevelCap; i++) _world.GrantXpForTest(Mathf.Max(1, h.XpToNext - h.Xp));
                    break;
                case 8:
                    for (int i = 0; i < 3; i++) _world.DropItem(h.Pos, Rarity.Legendary);
                    break;
                case 9:
                    foreach (var s in h.Ring.Slots)
                    {
                        if (s == null) continue;
                        h.SkillUses.TryGetValue(s.BaseId, out int u);
                        h.SkillUses[s.BaseId] = SkillBook.UsesFor(Mathf.Min(SkillBook.MaxSkillLevel, SkillBook.SkillLevel(u) + 5));
                    }
                    break;
                case 0:
                    _world.GoToFloor(SimWorld.ActLength * _world.ActLoop + SimWorld.ActBossFloorInAct);
                    break;
            }
            _refresh = 0f;
        }

        public void Render(float dt)
        {
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(1e-4f, dt), 0.05f);
            if (!Visible || (_refresh -= dt) > 0f) return;
            _refresh = 0.5f;
            var h = _world.Hero;
            int alive = 0;
            foreach (var e in _world.Enemies) if (e.Alive) alive++;
            var sb = new System.Text.StringBuilder();
            _state.text = Previewing ? "후반 미리보기 중 · 저장하지 않음" : "F1 닫기 · 바꾼 것은 세이브에 남습니다";
            sb.Append("막 ").Append(_world.ActNow.Numeral).Append(' ').Append(_world.ActNow.Name).Append("   층 ").Append(_world.FloorIndex)
              .Append("   지역 Lv").Append(_world.AreaLevel).Append('\n');
            sb.Append("살아 있는 적 ").Append(alive).Append("   분당 처치 ").Append(_world.KillsPerMinute.ToString("0"))
              .Append("   분당 경험치 ").Append(_world.XpPerMinute.ToString("0")).Append('\n');
            sb.Append("초당 피해(추정) ").Append(HeroStats.Dps(h).ToString("0")).Append("   생명 ").Append(h.Stats.Hp.ToString("0")).Append('/').Append(h.Stats.MaxHp.ToString("0"))
              .Append("   FPS ").Append(_fps.ToString("0")).Append('\n');
            sb.Append("범위 +").Append((h.Derived.AreaPct * 100f).ToString("0")).Append("%   사거리 +").Append((h.Derived.RangePct * 100f).ToString("0"))
              .Append("%   분신 +").Append(h.Derived.Projectiles).Append("   심지 ").Append(h.WickLevel).Append("\n\n");
            _text.text = sb.ToString();
        }
    }
}
