<p align="center">
  🌍
  <a href="./README_Pro.md">中文</a> |
  <a href="./README_Pro_EN.md">English</a> |
  <a href="./README_Pro_JA.md">日本語</a>
</p>

# Liquid 2D Simulation Pro 使用指南

Pro 是 [Liquid 2D Simulation](./README.md) 的付费编辑器工具与工作流层，**内含完整的 Free**。全部运行时功能都在 Free 里，只用 Free 就能在游戏里完整使用流体效果；Pro 用来提高制作效率，也是对本项目的支持。Free 与 Pro 的对比见主文档的 [Free 与 Pro](./README.md#-free-与-pro)。

本文只讲 Pro 的工具。插件本身的用法（Renderer Feature、粒子描述符、碰撞器、生成器等）以 [主文档](./README.md) 为准。

## 📜 目录

- [📦 安装](#-安装)
- [🎬 展示场景](#-展示场景)
- [🧪 液体预设库](#-液体预设库)
  - [生成资产与应用到场景](#生成资产与应用到场景)
  - [首发预设](#首发预设)
  - [缩略图](#缩略图)
  - [制作自己的预设](#制作自己的预设)
- [🩺 Debugger 窗口](#-debugger-窗口)
  - [统计页](#统计页)
  - [调参页](#调参页)
  - [回写页：把 Play 中的修改留下来](#回写页把-play-中的修改留下来)
- [🧱 批量加碰撞器](#-批量加碰撞器)
- [🎨 画液体](#-画液体)
- [👀 预览液体](#-预览液体)
- [❓ 常见问题](#-常见问题)
- [📄 支持与许可](#-支持与许可)

## 📦 安装

- 从 [Asset Store](https://assetstore.unity.com/packages/slug/441550) 导入 Pro 包即可，不需要另装 Free。Free 在 `Assets/Plugins/Liquid2DSimulation/`，Pro 在 `Assets/Plugins/Liquid2DSimulationPro/`。
- 支持 Unity 6（URP 17）与 Unity 2022.3（URP 14）；渲染管线要求与 Free 相同（URP 2D Renderer 或 Universal Renderer）。
- 首次使用先按 Free 的欢迎窗口运行**配置向导**，把 Renderer Feature 与渲染层配好。

> [!IMPORTANT]
> **已用 Git URL（UPM）安装了 Free 的项目再导入 Pro 时**，请在导入窗口中**取消勾选** `Plugins/Liquid2DSimulation` 目录，只导入 Pro 自己的目录；否则项目里会出现两个同名程序集 `Liquid2DSimulation`，无法编译。
>
> Pro 依赖 Free 的公开接口。如果项目里的 Free 版本低于 Pro 的要求，Console 会报错提示，重新导入 Pro 包里附带的 Free 或更新 Free 即可。

Pro 的窗口都在菜单 `Tools/Liquid 2D Simulation/` 下：

| 菜单 | 用途 |
| --- | --- |
| `Preset Library` | 液体预设库：一键生成一种液体需要的描述符与 Feature，或直接应用到当前场景 |
| `Debugger` | 调试窗口：Play 中的实时统计、实时调参，以及把 Play 中的修改写回场景和资产 |
| `Collider Batch` | 批量加碰撞器：让场景里已有的 Unity 碰撞器、Tilemap 和图片一次都能挡住流体 |
| `Preview Liquid` | 预览液体：不进 Play，在 Scene 和 Game 视图里直接看液体流动 |

[画液体](#-画液体)不在菜单里：选中带 `Liquid 2D Initial Particles` 的物体时，它出现在 Scene 视图的工具栏里。

## 🎬 展示场景

![](Documents/pro_showcase_1.gif)

Pro 不附带现成的场景文件，而是在预设库里一键生成展示场景：打开 `Tools/Liquid 2D Simulation/Preset Library`，点窗口下方的「生成展示场景」。确认后它会：

- 把全部预设的描述符复制到「生成目录/Showcase/<预设名>/」（默认 `Assets/Liquid2D Presets/Showcase/`），已有的副本直接沿用。
- 为还没有对应 Feature 的 NameTag，在**每个质量等级**的 URP 资产所用的流体渲染器（2D Renderer 或 Universal Renderer）上新建 Liquid2DFeature（缺渲染层时一并创建），确认框里逐个列出。
- 新建并打开场景 `Liquid2D Preset Showcase.unity`：每种液体一个容器（每个最多喷 700 个粒子），水里放一个漂浮物，最后一格是粒子列表为空的 `PresetSpawner`，另有 `Liquid2DPhysicsConfig`、鼠标交互和销毁区域。再点一次会覆盖这个场景。

场景是在你的工程里用代码搭的，生成后直接进 Play 就能看到全部液体，Unity 6 与 2022.3 的结果相同。按下面的顺序体验 Pro 的工作流：

1. 进入 Play，各种液体落进各自的容器，漂浮物浮在水面上。
2. 打开 `Tools/Liquid 2D Simulation/Debugger`，在**统计**页看各 nameTag 的粒子数、求解耗时和诊断。
3. 切到**调参**页，拖动粘度、内聚力等滑条，所有液体实时变化；Feature 分区里可以单独调每种液体的外观。
4. 切到**回写**页，勾选要保留的修改，然后退出 Play：勾选的修改写进场景里的 `Liquid2DPhysicsConfig` 和对应的 Feature，没勾的回到 Play 前。按一次 Ctrl+Z 就能整体撤销。
5. 退出 Play 后选中 `PresetSpawner`，在预设库里挑一个预设点「应用到当前场景」，再进 Play。

**删除展示场景**：点「删除展示场景」（只有生成过展示场景时可用），只把它自己生成的文件（场景、描述符副本、记录文件）移到系统回收站；目录里其余文件原样保留并列出。只剩空目录时才一并删除。如果生成时新建过 Liquid2DFeature，会让你选「删除并移除 Feature」或「只删除场景与资产」；别的场景里也用了这些 NameTag 的液体时，选后者。移除 Feature 不可撤销。由 1.6.0 及更早版本生成的描述符副本没有记录，会保留，不需要时手动删。

> [!NOTE]
> 全部预设同时运行，每种液体一个 Feature 的渲染 Pass，低端设备上可能较卡。展示场景用来体验和对比效果，不作为性能基准。

## 🧪 液体预设库

![](Documents/pro_preset_library.png)

菜单 `Tools/Liquid 2D Simulation/Preset Library`。窗口从上到下是生成目录、预设的缩略图网格（没有缩略图时显示描述符颜色的色带）、选中预设的详情与操作按钮，最下面是配置向导入口。单击预设查看详情，双击在 Project 窗口定位。名称与简介按编辑器语言设置显示中文、英文或日文（在欢迎窗口里选，默认跟随系统）。

### 生成资产与应用到场景

两个操作都会先弹框列出将要做的全部修改，确认后才执行；Play 模式中不可用。

- **生成资产**：把预设的描述符复制到「生成目录/预设名」下（目录已存在时加序号），副本的 NameTag 设为预设的 NameTag。每个质量等级的 URP 资产所用的流体渲染器（2D Renderer 或 Universal Renderer）上，没有同 NameTag 的 Liquid2DFeature 的各新建一个，外观取自预设，阻挡 / 遮挡层指向 `LiquidObstructor` / `LiquidOccluder`（缺层时一并创建），名为 `Liquid2DFeature <NameTag>`；已有就沿用，不改它的设置。
- **应用到当前场景**：在「生成资产」的基础上，把粒子列表放进场景。选中了场景里的 `Liquid2DSpawner` 就替换它的粒子列表（可 Ctrl+Z 撤销），否则在 Scene 视图中心新建一个 Spawner（喷射力按展示场景的做法限制，泡沫不会高速喷出；选中的 Spawner 保留自己的喷射力）。「生成目录/预设名」下已有副本时直接复用，不重复复制。
- **生成目录**：默认 `Assets/Liquid2D Presets/`，可以在窗口里改（只接受 Assets 下的文件夹），按工程记在本机。

生成出来的描述符与 Feature 只引用 Free 的资源，不依赖 Pro 的目录，可以随项目发布，也可以像普通描述符一样继续修改。相机没用流体所在的 Renderer 这类问题，交给窗口里的「配置向导」按钮检查。

### 首发预设

| 预设 | NameTag | 说明 |
| --- | --- | --- |
| 水 | `Water` | 清澈的蓝色水体，快速流动处泛起白色水花，浪尖半透明。 |
| 海水 | `Seawater` | 深蓝绿色的海水，受到冲击时在表面卷起白色泡沫，静止后慢慢消退。 |
| 岩浆 | `Magma` | 三种亮度的 HDR 红橙色粒子混合，粘稠、沉重，缓慢流淌。 |
| 牛奶 | `Milk` | 不透明的乳白色液体，表面略亮。 |
| 油 | `Oil` | 半透明的金黄色油，比水稍稠，流体密度 0.9（刚体浮力按此计算）。 |
| 史莱姆 | `Slime` | 黏糊糊的荧光绿液体，内聚力强，容易抱成团。 |
| 蜂蜜 | `Honey` | 琥珀色的蜂蜜，非常粘稠，流动缓慢，在表面留下浅色高光。 |
| 血液 | `Blood` | 不透明的暗红色液体，比水略稠。 |
| 像素风水 | `PixelWater` | 像素化的蓝色水，表面一圈浅色，适合像素风游戏。 |
| 泡沫 | `Foam` | 轻盈的白色泡沫，重力很小，缓慢飘落、容易抱团；混进液体时会浮到液面上。 |
| 啤酒 | `Beer` | 琥珀色的啤酒加奶白色泡沫（按 3:1 喷射），泡沫会浮到液面上形成一层。 |

预设按默认求解参数调校。`Liquid2DPhysicsConfig` 的求解参数是全局的，会影响场景里所有液体；同一场景里的不同液体靠各自描述符的物理材质区分手感。

### 缩略图

Play 模式中，在 Game 视图里摆好要拍的画面，选中预设点「截取缩略图」：截取 Game 视图中心的正方形，缩成 256×256，存为预设旁的 `<预设名>_Thumbnail.png` 并指定给预设。

### 制作自己的预设

1. 在场景里把一种液体调到满意：描述符（材质、颜色、混色）和 Feature 外观（模糊、边缘、像素化等）。
2. `Create → Liquid2D → Liquid Preset (Pro)` 新建预设资产，填写三语名称与简介、NameTag（留空则用资产名），在粒子列表里放描述符模板、权重和寿命。
3. 在预设的 Inspector 里点「从 Feature 读取外观」，把当前 URP 资产里同 NameTag 的 Feature 外观存进预设（可撤销）。NameTag 和两个渲染层掩码在生成时决定，预设里不保存。
4. 截一张缩略图。预设资产放在 Assets 下任意位置，预设库都会列出来。

注意：描述符模板只引用 Free 的资源（贴图、材质），生成结果才不会依赖 Pro 的目录；同一预设里的模板文件名不要重复。

## 🩺 Debugger 窗口

菜单 `Tools/Liquid 2D Simulation/Debugger`。窗口有「统计 / 调参 / 回写」三个页签，顶部状态栏和底部诊断栏在三个页签间保持不变。窗口只在 Play 模式中工作，打开它不会提前创建仿真。

### 统计页

![](Documents/pro_debugger_stats.png)

- **状态栏**：求解模式、粒子总数、求解耗时（近 0.5 秒平均）、物理步 / 秒。左侧色条按绿 / 黄 / 红分级。
- **求解器**：实际在用的模式（GPU 不可用时回退 CPU）、GPU 回读是否开启、上一步 / 平均 / 10 秒最高耗时、物理步与每秒跳步，近 10 秒的耗时柱状图（红线是固定步长）和粒子数柱状图。
- **粒子**：存活 / 已分配、每个 nameTag 的上限，以及 nameTag 表：占上限的比例条、是否有匹配的 Feature；展开可以看各描述符的粒子数与占比，点名字在 Project 窗口定位。
- **场景对象**：碰撞体、动态刚体、力场、销毁区域、传感器的数量。
- **诊断栏**：钉在窗口底部，分求解模式、性能、Feature 三行，没问题显示绿色「正常」；有 GPU 回退、跳步过载、缺 Feature 的 nameTag 时在同一行警告（完整说明见 tooltip），缺 Feature 时可以直接打开配置向导。
- **工具栏**：暂停刷新（冻结数字，不影响游戏）、复制统计（英文纯文本，报问题时贴上）、选中场景里的 `Liquid2DPhysicsConfig`。

分级规则：耗时达到固定步长一半变黄、达到固定步长变红；nameTag 占上限 80% 变黄、98% 变红（到上限会回收最旧的粒子）；出现跳步即红。

### 调参页

![](Documents/pro_debugger_tuning.png)

Play 中用滑条实时调节，改动立即生效：

- **求解器**：场景里 `Liquid2DPhysicsConfig` 的求解参数、每帧最多步数、固定步长，以及运行开关（CPU / GPU 模式、GPU 回读等）。超出滑条范围的值会撑大滑条，不会被截断。平滑半径和目标密度对 GPU 模式太大时会给警告。场景里有多个 Physics Config 时可以选调哪一个（运行时以最后执行 Awake 的为准）；场景里没有时照样能调，退出 Play 时按需新建一个（见回写页）。
- **Feature**：当前 URP 资产里所有 Liquid2DFeature 的外观设置，并标出生效状态：生效中、被某个 Volume 覆盖、已停用。
- **Volume**：场景里 Volume 用到的 Liquid2D 条目，标出生效中、未生效、条目未启用。生效判断与渲染时一致，以最近渲染的相机的 Volume 栈为准。脚本访问过 `volume.profile`、在运行时复制了 Profile 的 Volume 不能调（改资产不会影响画面），会在警告里点名。
- **描述符**：正在用的粒子描述符的 Inspector，改粘度、颜色等实时生效。描述符是资产，改动本来就会保留，不进回写清单。

有改动的分区和条目，左侧会画一条蓝色竖条。

### 回写页：把 Play 中的修改留下来

![](Documents/pro_debugger_writeback.png)

Unity 默认在退出 Play 时丢掉场景物体上的修改，Debugger 可以有选择地留下来：

- 回写页逐项列出本次 Play 的改动（Play 前 → 现在），页签上显示件数。默认全部勾选，每项可以单独「还原」，另有「全部保留」「全部不保留」「全部还原」。
- 从 Play 中第一次打开调参页或回写页开始记录；之后在 Inspector 里对 Physics Config、Feature、Volume 的修改也会记进来。只开统计页时不记录，行为与 Unity 默认相同。
- **退出 Play 时**：勾选的项写进场景里的 `Liquid2DPhysicsConfig`（场景标为已修改，记得保存）；场景里原本没有时，在调参的那个场景新建一个「Liquid2D Physics Config」，内容是当时在用的设置加上勾选的项，一项都不勾时不新建。Play 中重新加载或切换过场景时，改动仍留在清单里，退出 Play 后只要那个场景在编辑器里开着就写回（含 Prefab 实例）；写不回的会列出数值并在 Console 警告。Feature 与 Volume 是资产，勾选的保留，没勾的回到 Play 前。
- 全部写回合成一步撤销：按一次 Ctrl+Z，Physics Config、Feature、Volume 全部回到 Play 前。结果显示在回写页，Console 也会打一行总结。

注意事项：

- 调任何一项求解参数时，`Liquid2DPhysicsConfig` 会把它的全部设置一起推给仿真；脚本在运行时改过的模式、GPU 回读等会被改回组件里的值（在 Inspector 里改组件也是如此）。
- Play 中增删 Volume 条目后，清单按原来的顺序对应，可能对不上。
- Play 中重新编译脚本会丢掉本次的记录。

## 🧱 批量加碰撞器

菜单 `Tools/Liquid 2D Simulation/Collider Batch`。场景里已经摆好了 Unity 的碰撞器时，不用一个一个去加 `Liquid2DUnityCollider`：窗口列出能挡住流体、又还没有 Liquid2D 碰撞器的物体，勾选后一次加上。形状直接用 Unity 的，之后改了形状也会自动跟上（见主文档的[直接使用 Unity 的碰撞器](./README.md#直接使用-unity-的碰撞器)）。

- **范围**：打开的全部场景，或只看选中的物体和它们的子物体。未激活的物体也会列出。
- **筛选**：按名字、Layer、是否 Static。**只有看得见、又勾选了的物体才会被改**，按钮上写着数量。单击物体的名字在 Hierarchy 中定位。
- **列出哪些**：

| 物体 | 默认勾选 | 说明 |
| --- | --- | --- |
| 有非触发器的 `Collider2D` | ✓ | 合并进 `CompositeCollider2D` 的，只列 Composite 所在的物体 |
| 有 `Tilemap`，但没有碰撞器 | — | 勾上会一并加上 `TilemapCollider2D`、`CompositeCollider2D`（Polygons）和 Static 的 `Rigidbody2D`，**角色等物体从此也会被它挡住**。属于父物体的刚体时（如移动平台）只加 `TilemapCollider2D`；自己带刚体的不改刚体类型 |
| 只有图片（`SpriteRenderer`） | — | 多半是背景。勾上后按图片的物理形状挡住流体 |
| 碰撞器已禁用、刚体没有勾选 `Simulated`、还没有形状，图片没有物理形状，或瓦片都没有碰撞 | — | 备注写“现在挡不住”。之后有了形状，加上的组件会自动生效 |
| 属于动态刚体，而这个刚体上已经有手工配的 Liquid2D 碰撞器；或者是动态刚体下的图片，而刚体已经有 `Collider2D` | — | 备注写“形状可能重复”：同一个形状再加一份，浮力会算两遍 |
| 不属于动态刚体，但子物体上已经有手工配的 Liquid2D 碰撞器 | — | 备注写“形状可能重复”：同一个形状再加一份就重叠了；不是同一个形状就可以勾上 |
| 没有碰撞器的 `Tilemap`，但物体上有 3D 的 `Collider` 或 `Rigidbody` | 不能勾 | 备注写“加不上”：Unity 不允许 2D 和 3D 的物理组件放在同一个物体上，先移走 3D 的 |

- **不列出**：只有触发器的、Canvas 下的 UI、已经有任意 Liquid2D 碰撞器的物体。
- **动态刚体**：勾选「给动态刚体加上 Liquid2DRigidbodyBridge」（默认勾选）后，流体能推动它们，也能让它们浮起来；不加时它们只挡流体。加在刚体所在的物体上，每个刚体只加一个，已经有的不再加。
- **添加**之前会弹框写明数量，按一次 Ctrl+Z 全部还原，包括代加的 Tilemap 碰撞器和刚体。
- **Prefab 实例**：只加在实例上，不改 Prefab 资产，列表里标明。想让所有实例都有，在实例的 Inspector 里 Apply，或直接加在 Prefab 上。
- **已添加**页：列出带 `Liquid2DUnityCollider` 的物体，勾选后批量移除；可以连同不再需要的 `Liquid2DRigidbodyBridge` 一起移除。Unity 自己的碰撞器（包括代加的 Tilemap 碰撞器）保留。

Play 模式和 Prefab Mode 中不能添加或移除。

## 🎨 画液体

想让容器一开场就装着液体，不用等它流满：选中带 `Liquid 2D Initial Particles` 组件的物体，直接在 Scene 视图里画。画出来的是 Free 的粒子资产（`Liquid2DParticleAsset`），进 Play 时由这个组件生成（见主文档的[一进场景就有的流体](./README.md#一进场景就有的流体)），没装 Pro 的机器上也照样能用。

1. 新建一个空物体，加上 `Liquid 2D/Gameplay/Liquid 2D Initial Particles`，选中它。
2. 点 Scene 视图工具栏里的画笔图标「画液体」，视图里出现一个面板。
3. 在面板上选液体（粒子描述符），用**左键**拖动来画；按住 **Shift** 拖动是擦；拖动中按 **Esc** 放弃这一笔。切到「矩形」可以一次填满（或擦掉）一块，矩形顺着物体的方向。想用 Pro 自带的预设，先在预设库里点「[生成资产](#生成资产与应用到场景)」，再选生成出来的那份；直接选自带的，没有对应的 Feature，进 Play 后看不见（面板会提醒）。

- **第一笔会新建资产**，面板上事先写明存到哪里：场景（或 Prefab）旁边，不会覆盖已有的文件。场景还没保存过时存在 `Assets` 下。
- **排布是自动的**：粒子按静止间距排，一开场不会炸开，重画同一处不会叠在一起，相邻两笔能接上。间距按场景里 `Liquid2DPhysicsConfig` 的 `Target Density` 算，没有这个组件时用默认值。
- **换一种液体画在上面**，画到的地方换成新的液体。擦则不分种类。
- **跳过碰撞器**：会挡住这种液体的 Liquid2D 碰撞器里面、离它不到一个粒子半径的地方，还有 `Liquid2DBounds` 外面，都不画。以 Play 里真的挡得住为准：Unity 的碰撞器要加了 `Liquid2DUnityCollider` 才算（可以用[批量加碰撞器](#-批量加碰撞器)一次加好）；`Submerge` 模式的和 `Name Tags` 对不上的不挡，所以照样画。
- **已有的粒子原样保留**：从 Play 里存成的资产带着速度、颜色、大小，画和擦都不会改到没碰到的粒子。新画的粒子速度为 0，颜色、大小、寿命按描述符。
- **一笔一次撤销**。画的内容在保存工程（或场景）时存盘。
- **几处共用一份资产时**（别的物体、Prefab 和它的实例、工程 `Assets` 里没打开的场景和 Prefab），面板会先提示，选「另存一份，只改这个物体的」或「一起改」才能动笔。
- 某个 nameTag 画的数量超过 `Liquid2DPhysicsConfig` 的 `Max Particles Per Tag` 时，面板会提醒：进 Play 后多出来的不会生成。一份资产最多画 20 万个粒子，超过时整笔都不画。

> [!NOTE]
> - 物体的缩放会拉开粒子间距，最好保持 1，或者定好缩放再画；画完又改缩放的，擦掉重画。
> - 碰撞器移动以后，之前画的粒子不会跟着变，被碰撞器盖住的要自己擦掉。
> - 只看当前这个物体的粒子：两个物体画在同一处会叠在一起，一开场会炸开。

Play 模式中不能画。

## 👀 预览液体

不进 Play，在编辑模式里就让液体流起来。摆容器、调流量、改液体的手感时可以边改边看，不用反复进出 Play。

1. 打开菜单 `Tools/Liquid 2D Simulation/Preview Liquid`，Scene 视图里出现「预览液体」面板。它也在 Scene 视图的 Overlays 菜单里，可以停靠、收起。
2. 点「预览」，打开的场景里启用着的喷射器、区域喷射器和初始粒子开始出水。「暂停」让液体停住，「重来」从头开始，「停止」清掉液体。
3. 拖动碰撞器、力场、喷射器，或者在 Inspector 里改喷射器、粒子描述符和 `Liquid2DPhysicsConfig`，液体马上跟着变。

- **和 Play 用的是同一套模拟**：计算模式、求解参数、固定步长都取自场景里的 `Liquid2DPhysicsConfig`，没有这个组件时用默认值。Scene 视图里看到的是一个个粒子，和 Play 中一样；融合、描边等完整效果看 Game 视图。
- **不改动场景**：沿路径移动的喷射器，水从路径上出来，物体留在原地。停止后全部还原，场景不会因为预览变成“已修改”。
- **自动停止**：进 Play、保存、打开或关闭场景、重新编译脚本、进 Prefab Mode、关掉面板时，以及用[画液体](#-画液体)动笔时。
- **电脑跟不上时变成慢动作**，不会越来越卡。

> [!NOTE]
> 预览里和 Play 不一样的地方：
> - 刚体不会动，也不会被液体推走或浮起来。
> - 传感器、鼠标交互、Timeline 和你自己的脚本都不运行，所以靠脚本打开的喷射器在预览里不出水。
> - 换掉 `Liquid2DMeshCollider` 的 Mesh、改了区域喷射器的区域或初始粒子以后，点「重来」才看得到。

Play 模式和 Prefab Mode 中不能预览。

## ❓ 常见问题

- **预设应用后流体不显示**：运行配置向导，检查相机是否用了带 Liquid2DFeature 的 Renderer，以及阻挡 / 遮挡渲染层是否存在。
- **想把预设用在已有的 Spawner 上**：先在场景里选中那个 `Liquid2DSpawner` 再点「应用到当前场景」。`Liquid2DRegionSpawner` 不支持替换，会新建一个 Spawner。
- **Debugger 显示缺 Feature**：对应 nameTag 的粒子没有匹配的启用中的 Liquid2DFeature，用诊断栏的按钮打开配置向导，或对该预设点一次「生成资产」。
- **GPU 模式下耗时看起来很低**：求解耗时只统计主线程，GPU 模式不含 GPU 执行时间。

## 📄 支持与许可

- 问题与建议：[GitHub Issues](https://github.com/blurfeng/unity-water-liquid-2d-simulation/issues)。报告 Debugger 相关的问题时，附上「复制统计」的内容。
- 购买、授权等不便公开的事：发邮件到 [ablegamesstudio@gmail.com](mailto:ablegamesstudio@gmail.com)。
- Pro 自己的目录（`Assets/Plugins/Liquid2DSimulationPro/`）适用 Asset Store EULA；Pro 包内含的 Free（`Assets/Plugins/Liquid2DSimulation/`）仍为 MIT 许可。
