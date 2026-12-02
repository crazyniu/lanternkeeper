# Lanternkeeper 开发规范

适用于本仓库的所有协作者。开始前先读 [AGENTS.md](AGENTS.md)，工作副本、测试授权和验收以它为准。项目现状和操作入口见 [README](README.md)，设计资料见 [文档索引](docs/README.md)。旧研究和原型不等于已确认需求。当前目标是桌面和手机、iPad，发行目标为 Steam、App Store、Google Play；目标不代表当前已完成构建、触屏验收或上架。

## 工程与分层

- 使用 [ProjectVersion.txt](IdleARPG/ProjectSettings/ProjectVersion.txt) 锁定的 Unity Editor（当前为 **6000.6.9f1**）、C#、URP 2D 和现有 Input System。工程为 `IdleARPG/`，入口为 [Diorama.unity](IdleARPG/Assets/_Game/Scenes/Diorama.unity)。先核对锁定版本，不在普通修复中升级 Unity、包或渲染管线。
- `IdleARPG/Assets/_Game/Sim/`（`Game.Sim`）是纯 C# 权威逻辑。保持 10 Hz 固定步长、种子随机和可重放；不依赖 Unity、帧率、系统时间、文件或平台 SDK。战斗、掉落、奖励等由 Sim 决定，通过 `SimEvent` 驱动表现。离线时长由调用方传入。
- `View/`（`Game.View`）处理输入、界面、相机、动画、音频和保存适配；`GameBootstrap` 接线，面板不要复制玩法规则。平台差异放在边界，保持一个工程、一个主干，按输入方式或能力适配，不按平台复制玩法。
- `Editor/` 放导入和场景工具，不能成为 Player 依赖；`Tests/EditMode/` 放 NUnit 测试。数据、资源、场景落在现有 `Data/`、`Resources/`、`Art/`、`Scenes/` 目录。优先修改正式文件，不建平行原型或“最终版”副本。
- 代码沿用相邻文件风格：4 空格、独行大括号、UTF-8；保持差异小。不顺手全仓格式化、改接口、改难度和重命名。高频 Update、模拟 tick、VFX 优先复用对象和集合；性能结论要有同场景的 Profiler 前后对照。

## 存档、界面与资源

- 保持现有存档读写路径和兼容性。改存档须覆盖旧字段默认值、坏档和备份恢复、版本不兼容、暂停/退出及角色切换；不能默默重置或覆盖无法读取的玩家进度。运行期用隔离测试存档，不碰玩家档。
- 新界面或明显改版先说明交互和给用户确认；普通 bug 修复以现有行为为基准。优先复用 `UiKit`、现有面板和美术。避免冗余小字；同类按钮统一尺寸、状态和对齐。桌面验证鼠标/键盘及窗口缩放；移动端另外验证无键盘时的操作闭环、触控、安全区、常见比例和 iPad。没有真机证据不宣称通过。
- 玩家文案沿用 `GameText`、`GameLanguage`、`LocalizedLabel` / `LocalizedMeshText` 和 `Resources/zh-Hans.txt` 的现有路径。韩文源语句有变动时，同步核简中和长文案；不把中文硬写进本地化控件。新增语言、玩法、经济、重要 UI 方向由用户确认后再做。
- 原创美术，可借鉴已验证的玩法，不能复制对应商用素材。概念图不直接切图进游戏。反复使用的动画帧保持角色大小、锚点和动作衔接一致；新增或移动 Unity 资源要提交相应 `.meta`，移动保留 GUID。不要提交生成缓存、截图杂项、签名文件或凭据；无引用资源先查场景、GUID 和运行时字符串加载后再删。

## 本地验证、Git 与交付

1. 按 `AGENTS.md` 在当前对话专属 worktree 交付。看最新主分支和已有 PR，不覆盖他人文件、不重写历史。按主题拆提交；有对应 Issue 就在 PR 关联。除非用户授权，不推主分支、不合并、不部署、不提交商店。
2. 直接修已确认且范围明确的 bug。用户明确授权测试时，优先写能在旧版失败的关键回归，并在修复后跑同一用例；存档或确定性改动不要为让测试变绿而改预期。改玩法、掉落或数值须列出影响并取得产品确认，不作为顺手修复。
3. 用户授权验证时，基础差异检查可用 `git diff --check`。根目录 `run.sh` 是现有启动入口，需 Unity CLI、`jq` 和系统 `lsof`（使用脚本所需路径）；缺 CLI 时用 Unity Hub/Editor 打开工程，打开 Diorama 并 Play，不要绕过未保存场景检查。已授权测试且装了 Editor 时用 **Test Runner → EditMode** 跑相应测试；无图形测试可用已授权 Editor 的独立检出运行 `"<Unity Editor>" -batchmode -projectPath "<绝对路径>/IdleARPG" -runTests -testPlatform EditMode -testResults "<绝对路径>/editmode.xml" -logFile "<绝对路径>/editmode.log"`。
4. 获准验收运行时改动时，从正式入口按受影响场景验证界面、VFX、音频、角色切换或设备适配；默认交给用户验收。可用 .NET 快速验证纯逻辑，但替身序列化、静态扫描和命令行不能代替 Unity API、播放模式、设备性能或平台构建验收。没有 Unity 时列出未验内容，不用“全部通过”。
5. PR 写清修改原因、已跑命令和结果、未验证项及建议验收步骤。现有项目没有要求为这类 PR 添置大而全的 CI；有正式 Unity Runner 后优先加一条可维护的轻量验证，不凭空提供 Cocos 命令或绕过仓库保护。
