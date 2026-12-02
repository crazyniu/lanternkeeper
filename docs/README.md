# 守灯人中文手册

从仓库根目录打开 [项目介绍](../README.md) 可以看到游戏实况和运行步骤。初次游玩先看下方的「第一次下地牢」。需要调整数值、文字或存档时，可直接跳到「开发与维护」。

## 第一次下地牢

1. 用 Unity Hub 添加仓库里的 `IdleARPG` 文件夹。仓库记录的编辑器版本为 `6000.6.9f1`，中文版也曾在 `6000.6.11f1` 的编辑器中运行。打开 `Assets/_Game/Scenes/Diorama.unity`，点击 Play。Game 视图选 1920×1080 横屏；需要放大时选 Play Maximized。
2. 在职业卡片上点击，或按 1 至 4 选择。每个职业独立存档，第一次启动默认显示简体中文。角色选择页可以立即切换语言，进入游戏后也可以按 Esc，在设置的「语言」一行切换。
3. 英雄会自行寻路、交战、拾取和下楼。先看屏幕上方的「下一步」，再按 I 比较装备、按 R 安排技能。技能的施放顺序会影响下一次攻击能否引发共鸣。
4. 第一次击败第一幕首领后，按 Y 进入营地。达到当前人生的 60 级后，可在营地转生。

### 四种职业

| 职业 | 武器与资源 | 开局思路 |
|---|---|---|
| 余烬骑士 | 巨剑、热量 | 用旋风斩清理围住自己的敌人。余烬斩接冰霜烙印可触发碎裂，吸热术消耗热量回血。 |
| 誓约骑士 | 铁锤与盾、誓约 | 用祝福之锤清群，盾击施加冰霜，再用雷电审判触发过载。装备兼顾雷电伤害与生存。 |
| 逐风猎手 | 弓、专注 | 分叉箭打敌群，速射打单体。翻滚射击拉开距离，射程和额外投射物有助于扩大覆盖。 |
| 占星师 | 法杖、时间 | 火球施加灼烧，冰箭可累积冻结，连锁闪电可弹射。先围绕一种元素配装，再考虑跨元素组合。 |

### 章节与成长

每幕 13 层。前三个区域各占四层，第 13 层是章节首领。六幕依次为沙墓洞窟、盘根密林、血肉巢穴、冰窟、熔融锻炉、无星深渊。倒下会退回区域起点；在同一区域短时间内再次倒下，还可能后退一个区域。装备保留。[楼层规则](../IdleARPG/Assets/_Game/Sim/SimWorld.cs) · [章节与敌人](../IdleARPG/Assets/_Game/Sim/Units.cs)

| 达成条件 | 解锁或变化 |
|---|---|
| 综合等级 2 / 4 / 8 | 分别开启第 2 / 3 / 4 个技能槽 |
| 综合等级 12 | 开启辅助符印，作用于所在槽和下一槽 |
| 综合等级 20 / 40 | 分别增加第二、第三个强化卡槽 |
| 综合等级 30 | 在技能树中选择终极技 |
| 单个技能熟练度达到 10 | 可在技能树进化该技能；每 10 级熟练度增加一个分身 |
| 当前等级达到 60 | 允许转生，超出等级上限后积累的经验可转成余火等级 |
| 综合等级达到 100 | 后续经验用于提升账号共享的灯芯等级 |

综合等级是当前等级与余火等级之和。转生会将当前等级重置为 1，保留装备，并重新抽取本次人生的强化卡。装备需求按综合等级判断，转生后暂时达不到要求的装备要等等级恢复才会生效。余火等级最高 40。已经打通的章节在转生后可以快速推进。[解锁表](../IdleARPG/Assets/_Game/Sim/SimWorld.Goals.cs) · [转生规则](../IdleARPG/Assets/_Game/Sim/SimWorld.Rebirth.cs)

## 战斗与配装

**技能环。** 英雄从第一槽开始，依次使用已就绪的技能，全部冷却时使用普攻。比如把余烬斩放在冰霜烙印前，前者留下余烬印记，后者触发碎裂。在 R 窗口可以调整技能与符印、查看共鸣表，或使用「顺序推演」比较当前四个技能的排列。推演以每种顺序模拟 40 秒所得的伤害为依据。[技能数据](../IdleARPG/Assets/_Game/Sim/SkillData.cs) · [顺序推演](../IdleARPG/Assets/_Game/Sim/RingTrial.cs)

| 已有印记 → 下一元素 | 共鸣 | 战斗效果 |
|---|---|---|
| 余烬 → 冰霜 | 碎裂 | 增强本次打击，并向附近溅射碎片 |
| 冰霜 → 雷电 | 过载 | 眩晕目标，闪电弹射附近敌人 |
| 雷电 → 腐蚀 | 瘟疫传导 | 向附近敌人传播腐蚀印记和中毒效果 |
| 腐蚀 → 虚空 | 吞噬 | 增强打击、恢复生命，并额外填充共鸣槽 |
| 虚空 → 余烬 | 坍缩 | 增强打击，并将附近敌人拉向目标 |

同元素重复命中可叠层，其他异种组合可触发弱共鸣。带印记的敌人死亡后会爆炸，并把印记传播给附近敌人，从而引发死亡连锁。共鸣槽充满后会触发大共鸣。按空格点燃提灯可在 30 秒内提高 15% 伤害，冷却为 3 分钟。[战斗术语和技能说明](../IdleARPG/Assets/_Game/Sim/GameText.cs) · [提灯](../IdleARPG/Assets/_Game/Sim/SimWorld.Lantern.cs)

**装备。** 普通、魔法、稀有、传奇、独特是五档品质。传奇装备可改变技能行为，独特装备有专属效果；★ 标记表示强效词条。背包角标 ▲ 表示升级，⇄ 表示攻击和生存之间有取舍。可以手动比较或锁定物品。自动分解按品质过滤，保留已锁定、传奇及以上、有 ★ 或至少两个插槽的装备。符文提供附加属性，在同一件装备上按指定次序镶嵌还可激活符文之语。[物品与词条](../IdleARPG/Assets/_Game/Sim/ItemData.cs) · [符文配方](../IdleARPG/Assets/_Game/Sim/Runes.cs)

**营地。** 精铸每级提高该件装备全部词条 8%，最高 12 级。重洗每次消耗 4 点稳定度，第一次选定的词条就是之后可重洗的词条。重锻消耗 6 点稳定度，可增加一条附加属性。祭坛消耗 20 枚灰烬碎片，把三枚同种符文转成一枚下一阶符文。制图师逐步解锁远征指令、锁定楼层和图鉴优先。灯油仓库最多升四级，每级延长两小时离线收益上限。[营地费用与条件](../IdleARPG/Assets/_Game/Sim/SimWorld.Camp.cs)

## 桌面操作速查

| 操作 | 按键或鼠标 |
|---|---|
| 背包、穿戴、锁定、分解 | I 或 Tab 打开背包；右键穿戴，Shift+点击锁定，Ctrl+点击分解 |
| 自动分解与撤销 | F 切换过滤等级；Z 优先撤销可撤销的分解，否则切换地图 |
| 编排技能 | R 打开技能环；1 至 4 选槽，Q/E 选技能，A/D 选符印；P 循环推荐预设 |
| 角色、技能树、营地 | C 查看属性，T 打开技能树，Y 打开营地，K 切换角色 |
| 图鉴、剧情与通知 | J 打开图鉴，U 阅读故事，G 查看通知记录 |
| 战斗策略 | S 切换姿态，空格点燃提灯；制图师解锁后，O 切换远征指令，L 切换楼层策略 |
| 画面和声音 | F11 切换全屏，V 切换伤害数字，M 切换静音，N 切换背景音乐 |
| 设置与帮助 | Esc 先关闭当前窗口，无窗口时打开设置；H 打开帮助 |

事件房间出现时，可按 1、2、3 选择选项。面板内的快捷键按当前窗口解释，例如在营地 Q/E 选择装备部位，在故事窗口则用来翻页。[输入处理](../IdleARPG/Assets/_Game/View/GameBootstrap.cs)

## 开发与维护

| 要改的内容 | 入口 | 维护要点 |
|---|---|---|
| 战斗、掉落与成长 | [Sim](../IdleARPG/Assets/_Game/Sim) | 纯 C# 模拟持有游戏状态。SimClock 以 0.1 秒推进一步；规则产生 SimEvent 供界面、声音和特效消费。 |
| 运行场景 | [Diorama.unity](../IdleARPG/Assets/_Game/Scenes/Diorama.unity) · [GameBootstrap](../IdleARPG/Assets/_Game/View/GameBootstrap.cs) | 启动时加载职业存档、创建模拟世界和各个面板，然后驱动模拟、画面更新及自动保存。 |
| 技能与职业 | [SkillData](../IdleARPG/Assets/_Game/Sim/SkillData.cs) · [SkillTree](../IdleARPG/Assets/_Game/Sim/SkillTree.cs) | 改技能参数时同步检查 GameText 中的技能描述、进化说明和中文词表中的数值。 |
| 世界画面与资源 | [WorldView](../IdleARPG/Assets/_Game/View/WorldView.cs) · [WorldPresenter](../IdleARPG/Assets/_Game/View/WorldPresenter.cs) · [编辑器工具](../IdleARPG/Assets/_Game/Editor) | SpriteCatalog 提供精灵及动画，WorldView 消费战斗事件，WorldPresenter 把像素画面呈现到屏幕。 |
| 像素素材处理 | [Aseprite 脚本](../tools/aseprite/vfx_post.lua) · [PVFX 转换脚本](../tools/pvfx/pvfx_to_pack.py) | 前者处理色阶、外轮廓及缩放，后者将冲击波素材转换为项目使用的格式。 |
| 中文与韩文切换 | [GameLanguage](../IdleARPG/Assets/_Game/View/Ui/GameLanguage.cs) · [中文词表](../IdleARPG/Assets/_Game/Resources/zh-Hans.txt) | 每行是韩文原文、一个制表符、中文译文。匹配优先取较长原文，以支持完整描述和动态拼接的装备名称。 |
| 界面与场景文字 | [LocalizedLabel](../IdleARPG/Assets/_Game/View/Ui/LocalizedLabel.cs) · [LocalizedMeshText](../IdleARPG/Assets/_Game/View/Ui/LocalizedMeshText.cs) | 界面文本保留原文，在切换语言时刷新。场景中的掉落名称、伤害数字和战斗提示通过 TextMesh 的本地化入口显示。 |
| 字体与偏好 | [字体资源及许可](../IdleARPG/Assets/_Game/Resources/Fonts) | 中文使用黑体、宋体和像素字体。新增汉字时留意字体子集的字形覆盖。语言偏好保存为 PlayerPrefs 的 `lanternkeeper.language`，值为 `zh-Hans` 或 `ko`。 |

### 存档与离线收益

编辑器存档位于 `Application.persistentDataPath/saves-editor`，独立游戏使用同一路径下的 `saves` 目录。余烬骑士的存档在该目录根部，其他职业使用各自的子目录。`active_class.txt` 记录上次选择的职业，`account_wick.txt` 记录账号共享的灯芯进度。

正常运行约每 60 秒自动保存，部分操作会提前触发保存。主文件为 `save.json`，轮换备份最多三份；加载时先读取主文件，失败则依次尝试备份。备份角色前应一并复制所在的存档目录和账号文件。[存储与恢复](../IdleARPG/Assets/_Game/View/SaveSystem.cs)

离开至少 60 秒后可结算离线收益。系统按近期击杀、经验及掉落速率的 80% 估算，基础上限为 8 小时，仓库升满为 16 小时。例如近期每分钟取得 100 点经验，离开 10 分钟，按该速率估算可得 800 点经验。角色切换时会单独处理离线时间。[离线规则](../IdleARPG/Assets/_Game/Sim/Offline.cs) · [结算实现](../IdleARPG/Assets/_Game/Sim/SimWorld.cs)

## 原始设计文档与研究索引

以下资料保留了原作者的设计目标、调研参考和开发中的取舍。查当前玩法数值时，以对应源码为准。

| 主题 | 仓库内原文 |
|---|---|
| 技能、符文、装备和技能树 | [技能与符文协同设计](specs/2026-11-19-skill-rune-synergy-design.md) · [技能树与装备界面设计](specs/2026-11-21-skill-tree-gear-art.md) |
| 技术规划与新手体验 | [技术开发计划](specs/2026-11-22-tech-dev-plan.md) · [上手引导计划](specs/2026-11-23-onboarding-ux-plan.md) |
| 美术方向 | [六幕视觉方向](research/act-visual-direction.md) · [暗黑风格视觉技法](research/d4-visual-techniques.md) · [像素素材流程](research/pixel-art-pipeline.md) |
| 光照与战斗表现 | [像素光照](research/1122_pixel_lighting.md) · [打击感](research/1122_hit_feel.md) · [像素特效](research/1123_pixel_vfx.md) · [特效清晰度](research/1124_pixel_vfx_quality.md) · [终极技演出](research/1123_ultimate_cutin.md) |
| 掉落与物品界面 | [伤害数字与掉落](research/1122_numbers_loot.md) · [物品辨识](research/1123_item_ux.md) · [传奇掉落反馈](research/1124_legendary_drop_feel.md) · [背包与角色面板](research/1124_rpg_inventory_ui.md) |
| 挂机体验与文字 | [挂机反馈](research/1122_idle_satisfaction.md) · [新手引导](research/1123_onboarding_ux.md) · [韩文字体研究](research/1124_korean_game_fonts.md) |
