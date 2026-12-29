![](https://raw.githubusercontent.com/blurfeng/unity-water-liquid-2d-simulation/main/Documents/header.gif)

<p align="center">
  <img alt="GitHub Release" src="https://img.shields.io/github/v/release/blurfeng/unity-water-liquid-2d-simulation?color=blue">
  <img alt="GitHub Repo License" src="https://img.shields.io/badge/license-MIT-blueviolet">
  <img alt="GitHub Repo Issues" src="https://img.shields.io/github/issues/blurfeng/unity-water-liquid-2d-simulation?color=yellow">
</p>

<p align="center">
  🌍
  <a href="#中文">中文</a> |
  <a href="#english">English</a> |
  <a href="#日本語">日本語</a>
</p>

# Liquid 2D Simulation

> Unity URP 2D 流体模拟 · 2D fluid simulation for Unity URP · Unity URP 向け 2D 流体シミュレーション

本文件是随包附带的**离线文字版文档**。**带截图与动图的完整图文版在 GitHub**；离线图文版：在 [Releases](https://github.com/blurfeng/unity-water-liquid-2d-simulation/releases) 下载任一版本的 `Source code (zip)`，解压后打开 `README.md`（图片在 `Documents/` 目录）。
This file is the **offline text-only documentation** shipped with the package. **The full illustrated docs (screenshots and GIFs) are on GitHub**; for an offline illustrated copy, download `Source code (zip)` of any version from [Releases](https://github.com/blurfeng/unity-water-liquid-2d-simulation/releases), unzip it and open `README_EN.md` (images are in `Documents/`).
このファイルはパッケージに同梱される**オフライン用テキスト版ドキュメント**です。**スクリーンショットと GIF 付きの完全版は GitHub** にあります。オフラインで図入り版を読むには、[Releases](https://github.com/blurfeng/unity-water-liquid-2d-simulation/releases) から任意のバージョンの `Source code (zip)` をダウンロードし、展開して `README_JA.md` を開いてください（画像は `Documents/` にあります）。

📖 [中文](https://github.com/blurfeng/unity-water-liquid-2d-simulation/blob/main/README.md) ·
[English](https://github.com/blurfeng/unity-water-liquid-2d-simulation/blob/main/README_EN.md) ·
[日本語](https://github.com/blurfeng/unity-water-liquid-2d-simulation/blob/main/README_JA.md)

---

## 中文

Liquid 2D Simulation 是一款面向 `Unity` 的 2D 流体模拟系统，开箱即用，能够快速实现逼真的流体效果。
它搭载**自研的流体粒子物理系统**（SPH 双密度求解），**不依赖 Unity 的物理系统**；通过 GPU 模式可以**轻松达到数万规模的粒子**，并保持高效运行。
借助丰富的配置参数，你可以自由地创建水、岩浆、石油、泡沫、沙等各种不同质感的流体表现。

### 特性
| 特性                | 描述                                                                                         |
| ------------------- | -------------------------------------------------------------------------------------------- |
| 自研 SPH 物理       | 纯数据的 SPH 双密度求解器，不依赖 Unity 物理系统，无每粒子 GameObject，万级粒子依然流畅。          |
| CPU / GPU 双模式    | CPU 基于 Job System + Burst；GPU 使用 Compute Shader 数据常驻，规模更大。平台不支持时自动回退 CPU。 |
| 丰富的流体材质      | 可配置粘性、表面张力、摩擦、反弹、重力缩放、浮力密度等，内置水/熔岩/泡沫/沙预设。                   |
| 场景交互            | 自研碰撞器阻挡流体（也能直接用物体上的 Unity 碰撞器、Tilemap 和图片）、两路刚体耦合（冲走 / 浮力漂浮）、力场（吸引 / 排斥 / 旋流）、死亡区域回收、流体传感器。 |
| 初始流体与快照      | 一进场景就有任意形状的流体；整片流体可以拍快照、还原、写进存档。                                  |
| Timeline 控制       | 在 Timeline 里控制生成器何时喷射，流量和喷射力可以打关键帧（需要 Timeline 包）。                  |
| 多色彩空间混色      | 不同颜色流体相遇时混色，支持 Oklab / RYB / LinearRgb 三种混色算法。                                |
| URP 2D / Universal / Render Graph | 支持 URP 2D Renderer 与 Universal Renderer。Unity 6 使用新的 Render Graph 框架；Unity 2022.3 改用旧的命令式 URP 管线，效果一致。 |
| GPU Instance        | 使用 GPU Instance 方式渲染粒子，可一次渲染大量粒子。                                            |
| Volume 运行时修改   | 支持在运行时通过 Volume 修改流体粒子的渲染效果。                                                |
| 受场景光照（可选）  | 2D Renderer 下受 Light2D 影响，Universal Renderer 下受 3D 光源影响；默认关闭。                    |

### 环境要求
- `Unity 6000.3` 或更新版本；**`Unity 2022.3` 也已完整支持**（同一套代码通过版本宏支持两个引擎版本）。
- URP 渲染管线，**2D Renderer 或 Universal Renderer** 均可，不支持 Built-in 与 HDRP（Unity 6 走 Render Graph，Unity 2022.3 走命令式 URP 14，效果一致）。
- GPU 求解模式需要平台支持 `Compute Shader` 与顶点着色器读取缓冲；不支持时自动回退 CPU。
- WebGPU（Unity 6，实验性）：可用 GPU 模式；动态刚体受力与销毁区域晚 1～3 帧生效，不支持 `gpuReadbackToStore`。
- WebGL **不正式支持**：流体能正常显示，但 WebGL 2 没有 Compute Shader，会自动回退到 CPU 模式，且在 Web 上只能单线程运行，性能有限，只适合几千个粒子。网页端推荐用 WebGPU。
- **不支持 XR**（VR / AR）：没有处理单通道立体渲染，双眼画面会不正确。

### 安装
- **Asset Store / `.unitypackage`**：导入后插件位于 `Assets/Plugins/Liquid2DSimulation/`，演示场景在其下的 `Samples/` 目录。
- **UPM（Git URL）**：`Window → Package Manager → + → Install package from git URL...`，粘贴：
  - Unity 6：`https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation`
  - Unity 2022.3：主分支链接即可（单源设计）；要固定到 2022.3 分支时在末尾加 `#2022.3`，插件内容相同。
  - 演示场景在 Package Manager 中选中本包，从 **Samples** 导入。
- 删除导入过的演示场景前，先从 URP 资产的 Renderer List 移除 `Liquid2DRenderer2D` / `Liquid2DUniversalRenderer`，否则会留下缺失项。

### Free 与 Pro
- **Free**（本包）：全部运行时功能，免费，MIT 开源；GitHub 与 [Asset Store](https://assetstore.unity.com/packages/slug/441370) 提供。
- **Pro**：付费的编辑器工具与工作流层（液体预设库、调试 / 调参窗口、批量加碰撞器、在 Scene 视图里画液体、不进 Play 预览液体，用法见 [Pro 使用指南](https://github.com/blurfeng/unity-water-liquid-2d-simulation/blob/main/README_Pro.md)），包内含完整的 Free；在 [Asset Store](https://assetstore.unity.com/packages/slug/441550) 提供。
- 两个版本都支持 Unity 6 与 Unity 2022.3。
- **已用 Git URL（UPM）安装了 Free 的项目再导入 Pro 时**，请在导入窗口中**取消勾选** `Plugins/Liquid2DSimulation` 目录，只导入 Pro 自己的目录；否则项目里会出现两个同名程序集 `Liquid2DSimulation`，无法编译。Pro 按程序集名称引用 Free，所以继续使用 Git URL 安装的 Free 也能正常编译。

### 快速上手
1. 首次导入后会弹出**欢迎窗口**（之后可从 `Tools → Liquid 2D Simulation → Welcome` 打开），可以直接打开演示场景。
2. 在自己的场景中使用：打开 `Tools → Liquid 2D Simulation → Setup Wizard`（**配置向导**），点"全部修复"，再对向导列出的相机逐个点"修复"（全部修复不改相机）。向导会检查 URP 资产与渲染器（2D Renderer 或 Universal Renderer）、添加 `Liquid2DFeature`、创建并分配渲染层（`LiquidObstructor` 阻挡层 / `LiquidOccluder` 遮挡层）、给相机指定 Renderer、检查 Volume；改写设置前会先列出要修改的内容并请你确认。
3. 在 `Project` 窗口右键 `Create → Liquid2D → Particle Descriptor` 创建**流体粒子描述符**，配置半径、渲染、物理材质与混色（见下文）。`Resources/Materials/`、`Resources/Textures/` 下有可直接使用的材质与贴图。
4. 场景中新建空物体添加 `Liquid 2D/Gameplay/Liquid 2D Spawner`（`Liquid2DSpawner`），或使用 `Resources/Prefabs/` 下的预制体（建议创建变体再改），在 `Liquid Particles` 列表引用描述符，进入 Play 即可喷射流体。
5. 用 `Liquid2DCollider` 碰撞器挡住流体，并为场景物体设置渲染层，让流体被正确遮挡（见下一节）。

> 所有参数在 Inspector 中都有三语 Tooltip，下文只讲重点。

### Renderer Feature 与渲染层
`Liquid2DFeature` 添加在 URP 的 **2D Renderer Data** 或 **Universal Renderer Data** 上，负责把粒子渲染成连贯的流体。流体在 `AfterRenderingTransparents` 绘制，因此需要用 **Rendering Layer Mask**（不是 Sorting Layer）告诉它哪些物体在流体前面：

`Liquid2DFeature` 不为 Overlay 相机、预览相机和反射探针相机绘制液体；使用相机堆叠时放在 Base 相机的 Renderer 上。
- **阻挡（Obstructor）**：挡板、管道、容器、地形等。Feature 的 `Obstructor Rendering Layer Mask` 选阻挡层，再在这些物体 `Sprite Renderer → Additional Settings → Rendering Layer Mask` 中勾选同一层。未设置时流体会画在它们上面。
- **遮挡（Occluder）**：玻璃瓶正面、地形正面等，盖在流体上但不影响流动。用 `Occluder Rendering Layer Mask` 配置，方法同上。
- 渲染层入口：Unity 6 在 `Project Settings → Tags and Layers → Rendering Layers`；Unity 2022.3 在 `Project Settings → Graphics → URP Global Settings → Rendering Layers (3D)`。配置向导会自动处理。
- ⚠ 渲染层**只影响画面上的前后关系，不会阻挡流动**；物理阻挡靠 `Liquid2DCollider`，两者通常配合使用。

主要渲染参数：
- `Cutoff`：透明度裁剪阈值，决定流体边界；调低会保留更多半透明部分。
- `Opacity Mode` / `Opacity Value`：`Default` 不改透明度；`Multiply` 与粒子透明度相乘；`Replace` 直接替换。
- `Blur`：模糊让粒子融合更自然，迭代越多、偏移越小越柔和；开销与粒子数无关。模糊会混入背景色，可用 `blurBgColor` / `blurBgColorIntensity`（建议 0.5~0.8）调边缘颜色，或开 `ignoreBgColor`（有额外开销）。关掉模糊（`Iterations` 0）并不会更快：粒子改按全分辨率绘制。
- `Distort`：扭曲模拟折射，透明流体可见背后画面被扭曲；不透明流体建议关闭；低端手机优先关掉它（Galaxy A05s 每帧约省 10 ms）。
- `Edge`：`Edge Intensity` / `Edge Color` 强调边缘，可做菲涅尔或发光边。
- `Pixel` / `PixelBg`：像素化流体（及其覆盖区域的背景），适合像素风游戏。
- `Lighting`：让液体受场景光照影响（默认关），只作用于液体本色与边缘色，背景、阻挡物、遮挡物不受二次光照。2D Renderer 下受 `Light2D` 影响，取最上层 sorting layer 的光照（仅 Unity 6；2022.3 的 2D Renderer 不支持）；Universal Renderer 下把液体当作 z=0、朝向相机的平面，算主光源与附加光源的漫反射加环境光，不接阴影。见演示场景 `7 Lighting`。

**Universal Renderer**（URP 3D 模板）：用法与 2D Renderer 相同。3D 模板的第 1～7 渲染层被 Light Layer 占用，配置向导会把流体层建在第一个空位（通常是 8 / 9），演示场景按层名自动改写掩码，所以先运行一次配置向导再打开演示场景；演示场景按默认渲染器类型选用 `Liquid2DRenderer2D` 或 `Liquid2DUniversalRenderer`。3D 模板默认开 HDR 与后处理，流体颜色可能偏亮或偏灰；`Light2D` 在 Universal Renderer 下无效，请用 3D 光源。

**nameTag 与 Volume**：描述符、Feature、Volume 通过 `nameTag` 关联。粒子的 `nameTag` 为空时会被所有 Feature 渲染；填写后只由同名 Feature 渲染。`Liquid2DVolume` 可在运行时按 `nameTag` 覆盖对应 Feature 的渲染设置；多个 Volume 的条目按 `nameTag` 合并，同标签的以优先级高的为准，不做过渡。阻挡 / 遮挡掩码为 Nothing 时沿用 Feature。Unity 6 默认 Volume Profile 里写的 Liquid2D 条目不生效，请放在场景里的 Volume 上。

### 流体粒子描述符（Liquid2DParticleDescriptor）
描述符是一类粒子的全部定义：
- `Radius`：物理半径（世界单位），影响碰撞、接触混色、浮力和画面大小。不影响粒子的疏密：间距由 `Liquid2DPhysicsConfig` 的 `Target Density` 和材质的 `TargetDensityScale` 决定，邻居范围由 `Smoothing Radius` 决定。
- `RenderScale`：渲染倍率，可视直径 = `Radius × 2 × RenderScale`（默认 4）。太小会看到缝隙，太大会显得黏糊。
- `RenderSettings`：`Sprite`、`Material`、`Color`（HDR）、`Color Mode`、`NameTag`。
- **Sprite 贴图**：决定融合效果。推荐中心不透明、边缘渐透明的类 SDF 贴图；贴图边缘保留一定透明度（如 0.6）能让粒子更早融合。可以用 `Multiple` 大图里的一格或 Sprite Atlas 里的图片；图集请关掉 `Allow Rotation` 和 `Tight Packing`，否则可能混进旁边的图，或方向不对。
- **渲染材质 `RenderSettings.Material`**：必须填，但只在 CPU 模式下使用，GPU 模式用插件自己的 Shader。自己写的 Shader 要支持 GPU Instancing，并在材质上勾选；它默认画整张贴图，要用大图或图集里的图片，写法见 GitHub README 的「粒子材质」。
- **物理材质 `Material`**：`Mass` 质量；`Viscosity` 粘性；`Cohesion` 内聚力 / 表面张力；`Friction` 摩擦（沙用高值堆出休止角）；`Restitution` 反弹；`GravityScale` 重力缩放（负值上浮，适合泡沫）；`Density` 用于浮力对比的流体密度；`TargetDensityScale` / `NearPressureMultiplierScale` 微调堆积松紧。内置 Water / Lava / Foam / Sand 预设，在描述符 Inspector 的「材质预设」（`Material Preset`）下拉里选。
- **颜色模式 `Color Mode`**：
  - `Simple`（默认）：单一 `Color`，可参与运行时混色。
  - `Gradient`：按物理标量采样 HDR 渐变 `Color Gradient`，不参与混色。`Gradient Source`：`Speed`（速度）、`Density`（恒有的表面色，如奶泡）、`DensityWithImpact`（表面被拍击处起泡，如浪花白沫）、`DensityWithSpeed`（表面附近越快越起泡）、`Impact`（任何位置被快速压实即发白）。相关参数：`Gradient Opacity` 独立透明度曲线、`Speed Min/Max`、`Foam Start/End` 密度门（`Foam Start` 取 0.95~1.0，`Foam End` 取 0.8~0.9）、`Impact Strength`（典型 8~60）、`Impact Rise Min`、`Foam Persistence` 泡沫持久秒数（浪花 0.4~1.2、奶泡 3~8）、`Foam Persistence Curve`、`Gradient Smoothing`（默认 0.93，消除颜色闪烁）。这些参数只影响颜色，不影响物理。
- **混色 `MixSettings`**（仅 `Simple` 模式）：相遇的两个粒子都开启 `Mix Colors` 才会混色。`MixColorsSpeed` 混合速度；`MixColorsWithMovement` 运动越快混得越快。混色算法由 `Liquid2DPhysicsConfig` 的 `ColorMixMode` 全局设定：`Oklab`（默认，过渡自然）/ `Ryb`（颜料式，蓝 + 黄 = 绿）/ `LinearRgb`。

### 场景交互
- **碰撞器**（`Liquid 2D/Colliders/...`）：`Box`、`Circle`、`Capsule`、`Polygon`（`closed = false` 为双面薄壁折线，适合复杂地形），以及桥接 Unity 已有形状的 `Edge` / `Custom` / `Mesh` 碰撞器。随物体移动、旋转、缩放。`nameTag` 留空作用于全部粒子，填写后只阻挡匹配的粒子组（全局最多 32 个不同标签）。
- **直接使用 Unity 的碰撞器**：物体上已经有 `Collider2D` 时，在同一个物体上加 `Liquid2DUnityCollider` 就行，不用再配一遍形状。Box、Circle、Capsule、Polygon、Edge、Composite、Tilemap、Custom 都支持，运行时改尺寸、改 Tilemap 会自动跟上；触发器和禁用的不挡流体，不读子物体。没有 `Collider2D` 时用 `SpriteRenderer` 图片的物理形状。Tilemap 请加上 `CompositeCollider2D`：`Geometry Type` 选 `Polygons`，自动加上的 `Rigidbody2D` 改成 `Static`，`TilemapCollider2D` 并进去（Unity 6：`Composite Operation` 选 `Merge`；2022.3：勾选 `Used By Composite`），组件加在它所在的物体上。
- **交互模式 `Collider Mode`**：`Push`（默认）把流体推出体外，不可穿透；`Submerge` 让流体穿过并覆盖碰撞器，运动时排开流体、产生水花，同时保留双向耦合，适合漂浮 / 沉入的杂物。专属参数：`Submerge Coupling`（建议 0.15~0.4）、`Submerge Splash Strength` / `Threshold` / `Range`、`Submerge Fluid Density Threshold`（取 0.35~0.45 可忽略空中零散水滴）。
- **两路耦合**：在带 `Rigidbody2D` 的物体上挂碰撞器和 `Liquid2DRigidbodyBridge`，流体就会推动刚体。冲走：`dragCoefficient`、`applyTorque`、`maxSpeedChange`；浮力：`useBuoyancy`、`bodyVolume`（0 = 自动计算；多个碰撞器互相重叠时会偏大，`EdgeCollider2D` 这类没有厚度的边又没有面积，都要手填）、`fullSubmersionContacts`、`submergedLinearDrag` / `submergedAngularDrag`。物体密度（质量 / 体积）与流体材质的 `Density` 对比决定浮沉。
- **力场** `Liquid2DRadialForceField`：`radius`、`strength`（> 0 吸引，< 0 排斥）、`swirlStrength` 旋流（> 0 顺时针）、`velocityDamping`、`gravityAttenuation`、`falloff` / `forceMode`、`nameTag`。`Liquid2DMouseInteractor` 可用鼠标（左键吸、右键推）或触屏（单指吸、双指推，有触点时触屏优先）吸引 / 排斥流体，便于调试。
- **死亡区域** `Liquid2DDeadZone`：回收进入区域的粒子；`boundsMode = true` 时回收离开区域的粒子，可作活动边界。`Liquid2DBounds` 可把流体限制在封闭范围内。
- **流体传感器** `Liquid2DSensor`：量出一块区域（形状同死亡区域，画成杯子的里面，宽高最好是粒子直径的几倍到三十几倍）里有多少流体：`FillRatio` 装满比例（0～1，按盖住的面积算）、`ParticleCount` / `GetParticleCount(描述符)` 粒子数、`TryGetSurfaceHeight` 液面的世界高度。`Name Tags` 只数指定的流体（可以填几个，留空 = 全部）；事件 `On Liquid Entered` / `On Liquid Emptied` / `On Threshold Reached` / `On Threshold Lost` 可以在 Inspector 里连，`Threshold` 是设定比例，`Hysteresis` 防止水面晃动时来回触发。两种求解模式都能用，GPU 模式晚几帧，主线程不等 GPU。演示场景 `8 Sensor`。

### 粒子生成器（Liquid2DSpawner）
- 流量与力度：`flowRate` / `flowRateFactor`、`ejectForce` / `ejectForceFactor` / `ejectForceRandomRange`、`nozzleWidth`、`sizeRandomRange`。两个随机范围都是倍数：两个值相同就是固定倍数，如 (2, 2) 固定放大 2 倍；(0, 0) 当作没设置。
- `Liquid Particles`：多个描述符按权重随机生成，可覆盖生命周期。例如用红、橙、黄混合粒子做岩浆（`Cutoff` 设 0.14 并开启 `Distort`，可得到热气扭曲感）。
- 摆动与移动：`swingAngleRange` / `swingSpeed`；`moveEnabled`、`moveMode`（`Once` / `Loop` / `PingPong`）、`moveSpeed`、`waypoints`。
- 需要在一块区域内批量生成时可用 `Liquid2DRegionSpawner`。
- **Timeline**（需要 `com.unity.timeline` 包）：加 `Liquid 2D/Liquid 2D Spawner Track`，绑定生成器，片段期间喷射、片段之外停；片段 `Factors` 里的流量和喷射力系数可以打关键帧，重叠时平滑过渡。停止、暂停或播完时停止喷射，系数还原。建议关掉生成器的 `Start On Awake`；暂停请用 `director.Pause()`，把速度设成 0 时会接着喷。
- `StartSpawnImmediately()`：跳过启动延迟马上开始喷射。

### 初始流体与快照
- **一进场景就有的流体** `Liquid2DInitialParticles`：在 `Start` 里生成一份预先摆好的 `Liquid2DParticleAsset`，任意形状，按生成那一刻物体的位置、旋转、翻转摆放。做资产：进 Play，等流体流到想要的样子，点组件 Inspector 上的 `把当前的流体存成资产…`，退出 Play 后拖到 `Particles` 上，并关掉原来的喷射器，否则会叠成两份。脚本可用 `Spawn()`、`Clear()`、`Liquid2DParticleAsset.SetParticles`，相邻粒子隔 `descriptor.Material.GetRestSpacing(Liquid2DSimulation.Params.TargetDensity)`（在 `Start` 或之后取）。
- **快照**：`Liquid2DSimulation.Instance.CaptureSnapshot(回调)` 拍下此刻的全部流体，`RestoreSnapshot(快照)` 还原，画面不闪。GPU 模式一般 1～3 帧后回调，主线程不等；在 `OnApplicationPause`、`OnApplicationQuit` 里存档请传 `waitForGpu: true`。读取失败时回调参数是 `null`。
- **存档**：`snapshot.ToBytes()` 与 `Liquid2DParticleSnapshot.FromBytes(字节, 全部描述符)`。描述符按资产名字对应，不要重名、改名；数据损坏或来自更新版本时抛出 `System.IO.InvalidDataException`。
- 快照只管流体，不管刚体、喷射器、随机数和求解参数。还原后以前的句柄全部失效；开着 `Refill Enabled`（自动补充）的 `Liquid2DRegionSpawner` 会重新补满，这种场景里请不要开它。
- 切场景时读档：在 `SceneManager.sceneLoaded` 里、`LoadSceneAsync` 完成之后，或者新场景脚本的 `Awake`、`Start` 里还原都行，不会被清掉，也不会和新场景的初始流体叠成两份。不要紧跟着 `LoadScene` 就还原（它下一帧才切场景）。

### 性能
在场景中常驻对象上挂 `Liquid 2D/Systems/Liquid 2D Physics Config`（`Liquid2DPhysicsConfig`），它在 `Awake` 时应用全局求解参数：
这些设置是**全局**的，会沿用到没有该组件的场景；一个场景只放一个自动应用的。
- `Mode`：**建议使用 GPU（默认）**，粒子数据常驻 GPU，可达数万粒子；CPU 模式用于不支持 Compute Shader 的平台（会自动回退）或需要读取 CPU 端数据的调试。**低端手机、两三千个粒子以内先试 CPU 模式**，往往更快；粒子再多时要看机型（Galaxy A32：2,000 粒子时 CPU 模式约 31 fps，GPU 模式约 29 fps；5,000 粒子时约 10.5 fps 和 26 fps）。有的手机时快时慢，两种模式都多试几次。
- `GpuAsyncReadback`（默认关闭）：GPU 模式下，场景里有销毁区域或动态刚体时，主线程每个物理步都要等 GPU 算完；打开后不用等，代价是粒子进入销毁区域后、刚体受力都最多晚 3 帧。浮力会按刚体这期间的移动修正，浮体照样停得住。
- 参考数据（测于 1.6.0 之前，之后没有重测；Win64 Player，i7-10700K + RTX 3080，1920×1080，静止粒子，3 轮中位数）：GPU 模式 2 万粒子约 1089 fps、16 万约 870 fps；CPU 模式 1 万约 337 fps、2 万约 129 fps，4 万约 15 fps（已触发 `MaxStepsPerFrame`，流体变慢动作）。实际帧率请以目标设备实测为准。WebGPU（实验性，Chrome）下 GPU 模式 16 万粒子仍保持 60 fps（浏览器上限）；Web 上 CPU 模式只能单线程，5,000 粒子约 7 fps。
- ⚠ GPU 模式下 CPU 端数据是陈旧的：`GetPosition` / `GetVelocity` / `Store.GetColor` 读到旧值（编辑器里开着 `Liquid2DDebugGizmos` 时会自动回读，打包后不会），`Store` 上的 `SetPosition` / `SetVelocity` / `AddVelocity` / `SetColor` 写了不起作用。`Liquid2DSimulation` 上的 `Spawn` / `Despawn` / `ClearAll` / `IsAlive` / `CaptureSnapshot` / `RestoreSnapshot` 和改已有粒子的 `SetPosition` / `SetVelocity` / `AddVelocity` / `SetColor` / `SetLifetime` 照常可用。开启 `GpuReadbackToStore` 可强制回读，但会造成同步停顿，**生产环境请关闭**。渲染直接读 GPU 缓冲，不受影响。想知道一块区域里有多少流体，用 `Liquid2DSensor`，不用回读。
- `MaxParticlesPerTag`：每个 `nameTag` 的存活上限（0 = 不限），超出时回收最旧的粒子；配合死亡区域回收逃逸粒子。
- `ClearOnSceneLoad`（默认开启）：以 Single 模式加载场景时清空上一个场景的粒子，Additive 加载不清空。在新场景 `Awake` / `OnEnable` 里生成的粒子也会被清掉，请在 `Start` 里生成。
- `MaxStepsPerFrame`（默认 3）：每个渲染帧最多求解几个物理步，超出的跳过，过载时流体变慢动作而不是卡死；0 不限。用 `Time.timeScale` 快进时要调到不小于 `timeScale ÷ 帧率 ÷ 固定步长`（向上取整），不然流体比别的东西慢。
- `RenderInterpolation`：渲染插值（默认关闭）。粒子只在物理步里移动（默认每秒 50 次），屏幕刷新率更高、或为了省电调大了 Fixed Timestep 时，流动会一顿一顿；打开后画面在最近两个物理步的位置之间取值，每帧都在动。代价是画面比物理晚一个物理步（默认 20 毫秒）。只影响画面，碰撞、受力和 `GetPosition` 不变。漂在水上、与液体接触的刚体，请把 `Rigidbody2D` 的 `Interpolate` 也打开，否则物体和水面会差一步。
- `Substeps`（越大越稳越慢；默认步长下至少用 2）、`MaxSpeed`（建议为喷射力的 3~5 倍）、`SmoothingRadius`、`TargetDensity`、`PressureMultiplier`、`NearPressureMultiplier`、`ViscosityStrength` 等全局 SPH 参数；`overrideFixedTimestep` / `fixedTimestep` 统一覆盖物理频率，切到 Physics Config 没勾覆盖的场景时恢复。
- `SmoothingRadius` 和 `TargetDensity` 越大越慢。GPU 模式一个粒子最多算 1024 个邻居，两者大到可能不够用时，Inspector 会警告。
- 调试：`Liquid2DDebugGizmos` 在 Scene 视图里画出粒子，不需要 Feature，液体看不见时先用它确认粒子在不在。`Liquid2DDebugParticleDisplay` 在 Game 视图和打包后也能用，但由 Feature 绘制，相机的 Renderer 上要有匹配的 `Liquid2DFeature`，否则什么都不画；不支持 compute 的平台（如 WebGL 2）上也不画。

### 常见问题
- **流体不显示**：打开配置向导检查 Renderer、Feature 和相机。注意物理只在 Play 模式运行，编辑模式下看不到粒子（用 Pro 的 `Preview Liquid` 时除外）。
- **流体画在物体上面 / 演示场景的阻挡层显示 `Unnamed Layer`**：渲染层不会随插件导入新工程，运行配置向导创建并分配即可。
- **流体穿过了物体**：渲染层不阻挡流动，要给物体加流体碰撞器；已经有 `Collider2D` 的，加 `Liquid2DUnityCollider` 就行。
- **Volume 条目的阻挡 / 遮挡掩码**：设为 Nothing 时沿用 Feature 的掩码；要用别的渲染层，就在条目里选上。

### 支持、致谢与许可
- Bug 与功能建议：[GitHub Issues](https://github.com/blurfeng/unity-water-liquid-2d-simulation/issues)。
- 购买、授权等不便公开的事：发邮件到 [ablegamesstudio@gmail.com](mailto:ablegamesstudio@gmail.com)。
- 流体求解器核心算法主要参考 [SebLague/Fluid-Sim](https://github.com/SebLague/Fluid-Sim)，感谢 SebLague。
- 基于 MIT 许可证发行，详见包内 `LICENSE.md`；第三方许可见 `Third Party Notices.md`。

---

## English

Liquid 2D Simulation is a 2D fluid simulation system for `Unity`. It works out of the box and lets you quickly achieve realistic fluid effects.
It is powered by a **custom-built fluid particle physics system** (SPH dual-density solver) and **does not rely on Unity's physics system**; with GPU mode it can **easily reach tens of thousands of particles** while staying highly efficient.
With its rich set of configuration parameters, you can freely create water, lava, oil, foam, sand, and many other fluids with different textures and looks.

### Features
| Feature               | Description                                                                                                   |
| --------------------- | ------------------------------------------------------------------------------------------------------------- |
| Custom SPH physics    | A pure-data SPH dual-density solver, independent of Unity physics, with no per-particle GameObject; smooth even at tens of thousands of particles. |
| CPU / GPU dual mode   | CPU is based on the Job System + Burst; GPU uses Compute Shaders with resident data for larger scale. Automatically falls back to CPU when unsupported. |
| Rich fluid materials  | Configurable viscosity, surface tension, friction, restitution, gravity scale, buoyancy density, and more, with built-in Water / Lava / Foam / Sand presets. |
| Scene interaction     | Custom colliders block fluid (or use an object's own Unity colliders, Tilemap or sprite), two-way rigidbody coupling (wash-away / buoyant float), force fields (attract / repel / swirl), dead zones for recycling, and fluid sensors. |
| Initial fluid and snapshots | Fluid of any shape that is there from the start; capture all the fluid, restore it and write it into save files. |
| Timeline control      | Control when spawners spray from Timeline, with keyframes for flow and force (needs the Timeline package). |
| Multi color-space mixing | Fluids of different colors mix when they meet, with three algorithms: Oklab / RYB / LinearRgb.          |
| URP 2D / Universal / Render Graph | Works with the URP 2D Renderer and the Universal Renderer. Unity 6 uses the new Render Graph framework; Unity 2022.3 uses the classic imperative URP pipeline, with the same result. |
| GPU Instancing        | Particles are rendered with GPU Instancing, drawing large numbers of particles in one pass.                    |
| Runtime tweaking via Volume | Modify the fluid particles' rendering effects at runtime through Volumes.                                |
| Scene lighting (optional) | Lit by Light2D under the 2D Renderer and by 3D lights under the Universal Renderer; off by default.        |

### Requirements
- `Unity 6000.3` or newer; **`Unity 2022.3` is also fully supported** (one codebase supports both engine versions via version macros).
- URP with the **2D Renderer or the Universal Renderer**; Built-in and HDRP are not supported (Unity 6 uses Render Graph; Unity 2022.3 uses the imperative URP 14 pipeline — same result).
- GPU solve mode requires platform support for `Compute Shaders` and buffer reads in vertex shaders; it automatically falls back to CPU otherwise.
- WebGPU (Unity 6, experimental): GPU mode works; dynamic-rigidbody forces and dead zones take effect 1–3 frames late, and `gpuReadbackToStore` is not supported.
- WebGL is **not officially supported**: the liquid renders correctly, but WebGL 2 has no compute shaders, so it falls back to CPU mode, which runs single-threaded on the web; performance is limited and it only suits a few thousand particles. For the web, WebGPU is recommended.
- **XR (VR / AR) is not supported**: single-pass stereo rendering is not handled.

### Installation
- **Asset Store / `.unitypackage`**: after import the plugin lives in `Assets/Plugins/Liquid2DSimulation/`, with the demo scenes in its `Samples/` folder.
- **UPM (Git URL)**: `Window → Package Manager → + → Install package from git URL...`, then paste:
  - Unity 6: `https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation`
  - Unity 2022.3: the main branch link works (single-source); append `#2022.3` to pin the 2022.3 branch, whose plugin content is the same.
  - Import the demo scenes from **Samples** after selecting this package in Package Manager.
- Before deleting imported demo scenes, remove `Liquid2DRenderer2D` / `Liquid2DUniversalRenderer` from the URP asset's Renderer List, or a missing entry stays.

### Free and Pro
- **Free** (this package): every runtime feature, free and MIT open source; available on GitHub and the [Asset Store](https://assetstore.unity.com/packages/slug/441370).
- **Pro**: a paid layer of editor tools and workflow (liquid preset library, debug / tuning windows, batch-adding colliders, painting liquid in the Scene view, previewing liquid without Play mode; see the [Pro Guide](https://github.com/blurfeng/unity-water-liquid-2d-simulation/blob/main/README_Pro_EN.md)); the package includes the full Free. Available on the [Asset Store](https://assetstore.unity.com/packages/slug/441550).
- Both editions support Unity 6 and Unity 2022.3.
- **Importing Pro into a project that already has Free installed from a Git URL (UPM)**: in the import window, **untick** the `Plugins/Liquid2DSimulation` folder and import only Pro's own folder. Otherwise the project ends up with two assemblies named `Liquid2DSimulation` and fails to compile. Pro references Free by assembly name, so it compiles against the Git URL install just fine.

### Quick Start
1. A **Welcome window** pops up after the first import (reopen it from `Tools → Liquid 2D Simulation → Welcome`); you can open the demo scenes from there.
2. To use it in your own scene, open `Tools → Liquid 2D Simulation → Setup Wizard` and click "Fix All", then "Fix" on each camera it lists ("Fix All" leaves cameras alone). The wizard checks the URP asset and the renderer (2D Renderer or Universal Renderer), adds `Liquid2DFeature`, creates and assigns the rendering layers (`LiquidObstructor` / `LiquidOccluder`), sets the cameras' renderer and checks Volumes; it lists every change and asks you to confirm before modifying settings.
3. In the `Project` window, `Create → Liquid2D → Particle Descriptor` to make a **fluid particle descriptor**, then configure radius, rendering, physics material and mixing (see below). Ready-to-use materials and textures are under `Resources/Materials/` and `Resources/Textures/`.
4. Add `Liquid 2D/Gameplay/Liquid 2D Spawner` (`Liquid2DSpawner`) to an empty GameObject, or use the prefab under `Resources/Prefabs/` (make a variant before editing), reference the descriptor in its `Liquid Particles` list, and enter Play mode to eject fluid.
5. Block the fluid with `Liquid2DCollider` colliders, and set rendering layers on scene objects so the fluid is occluded correctly (next section).

> Every parameter has a trilingual Inspector tooltip; this document covers the essentials.

### Renderer Feature and rendering layers
`Liquid2DFeature` is added to the URP **2D Renderer Data** or **Universal Renderer Data** and turns the particles into a continuous fluid. The fluid is drawn at `AfterRenderingTransparents`, so **Rendering Layer Masks** (not sorting layers) tell it which objects are in front of it:

`Liquid2DFeature` draws no liquid for Overlay, preview or reflection probe cameras; with a camera stack, put it on the Base camera's renderer.
- **Obstructors**: baffles, pipes, containers, terrain. Pick the obstructor layer in the Feature's `Obstructor Rendering Layer Mask`, then tick the same layer in each object's `Sprite Renderer → Additional Settings → Rendering Layer Mask`. Without it, the fluid draws over them.
- **Occluders**: the front of a glass bottle, terrain foreground — they cover the fluid without affecting the flow. Configure `Occluder Rendering Layer Mask` the same way.
- Where the layers live: Unity 6 in `Project Settings → Tags and Layers → Rendering Layers`; Unity 2022.3 in `Project Settings → Graphics → URP Global Settings → Rendering Layers (3D)`. The Setup Wizard handles this for you.
- ⚠ Rendering layers **only control what is drawn in front; they do not block the flow**. Physical blocking comes from `Liquid2DCollider`; you usually need both.

Main rendering settings:
- `Cutoff`: alpha cutoff that defines the fluid boundary; lower values keep more semi-transparent parts.
- `Opacity Mode` / `Opacity Value`: `Default` leaves alpha unchanged; `Multiply` multiplies the particles' alpha; `Replace` overrides it.
- `Blur`: smoother particle fusion; more iterations and a smaller offset give a softer result, and the cost does not depend on particle count. Blur picks up the background color, so tune the edge with `blurBgColor` / `blurBgColorIntensity` (0.5–0.8 recommended), or enable `ignoreBgColor` (extra cost). Turning blur off (`Iterations` 0) does not make it faster: particles are then drawn at full resolution.
- `Distort`: refraction; the background behind transparent fluid is distorted. Turn it off for opaque fluids, and first of all on entry-level phones (about 10 ms per frame on a Galaxy A05s).
- `Edge`: `Edge Intensity` / `Edge Color` emphasize the edge for a Fresnel-like or glowing rim.
- `Pixel` / `PixelBg`: pixelate the fluid (and the background it covers) for pixel-art games.
- `Lighting`: lets scene lighting affect the liquid (off by default). It applies only to the liquid's own color and the edge color; the background, obstructors and occluders are not lit twice. Under the 2D Renderer the liquid is lit by `Light2D`, using the topmost sorting layer's lighting (Unity 6 only; not supported by the 2D Renderer on 2022.3). Under the Universal Renderer it is treated as a plane at z = 0 facing the camera, with diffuse light from the main and additional lights plus ambient, and no shadows. See the demo scene `7 Lighting`.

**Universal Renderer** (URP 3D template): used the same way as the 2D Renderer. In the 3D template rendering layers 1–7 are taken by Light Layers, so the Setup Wizard creates the liquid layers in the first free slots (usually 8 / 9) and the demo scenes rewrite their masks by layer name; run the Setup Wizard once before opening the demo scenes. Each demo scene picks `Liquid2DRenderer2D` or `Liquid2DUniversalRenderer` by the type of the default renderer. The 3D template enables HDR and post-processing, which can make the fluid look brighter or greyer; `Light2D` has no effect under the Universal Renderer, so use 3D lights.

**nameTag and Volumes**: descriptors, Features and Volumes are linked by `nameTag`. Particles with an empty `nameTag` are drawn by every Feature; a set tag restricts them to the Feature with the same tag. `Liquid2DVolume` overrides the matching Feature's rendering settings at runtime; the entries of several Volumes are merged by `nameTag`, the higher priority wins for the same tag, and there is no blending. A Nothing obstructor / occluder mask keeps the Feature's. Liquid2D entries in Unity 6's default Volume Profiles have no effect; use a Volume in the scene.

### Fluid particle descriptor (Liquid2DParticleDescriptor)
A descriptor defines one type of particle:
- `Radius`: physical radius (world units); affects collisions, color mixing on contact, buoyancy and the drawn size. It doesn't change how densely particles pack: spacing follows `Target Density` on `Liquid2DPhysicsConfig` and the material's `TargetDensityScale`, and the neighbor range is `Smoothing Radius`.
- `RenderScale`: visual diameter = `Radius × 2 × RenderScale` (default 4). Too small shows gaps; too large looks gooey.
- `RenderSettings`: `Sprite`, `Material`, `Color` (HDR), `Color Mode`, `NameTag`.
- **Sprite**: drives the fusion look. Use an SDF-like sprite that is opaque at the center and fades out; keeping some alpha at the sprite border (e.g. 0.6) makes particles fuse earlier. Cells of a `Multiple` sheet and sprites in a Sprite Atlas work too; turn off the atlas's `Allow Rotation` and `Tight Packing`, or parts of neighboring sprites may show, or the sprite may be turned.
- **Render material `RenderSettings.Material`**: required, but only CPU mode uses it; GPU mode draws with the plugin's own shader. A shader of your own has to support GPU Instancing, with the option ticked on the material; it draws the whole texture unless written for sheets and atlases, see "Particle Material" in the GitHub README.
- **Physics `Material`**: `Mass`; `Viscosity`; `Cohesion` (surface tension); `Friction` (high for sand to build a slope); `Restitution`; `GravityScale` (negative floats up, good for foam); `Density` for buoyancy comparison; `TargetDensityScale` / `NearPressureMultiplierScale` to fine-tune packing. Pick a built-in Water / Lava / Foam / Sand preset in the `Material Preset` dropdown of the descriptor Inspector.
- **`Color Mode`**:
  - `Simple` (default): a single `Color`; takes part in runtime mixing.
  - `Gradient`: samples an HDR `Color Gradient` by a physical scalar; no mixing. `Gradient Source`: `Speed`; `Density` (a constant surface color, e.g. milk foam); `DensityWithImpact` (foam where the surface is hit, e.g. wave whitecaps); `DensityWithSpeed` (more foam the faster the surface moves); `Impact` (whitens anywhere the fluid is rapidly compressed). Related settings: `Gradient Opacity` (independent opacity curve), `Speed Min/Max`, `Foam Start/End` density gate (`Foam Start` 0.95–1.0, `Foam End` 0.8–0.9), `Impact Strength` (typically 8–60), `Impact Rise Min`, `Foam Persistence` in seconds (whitecaps 0.4–1.2, milk foam 3–8), `Foam Persistence Curve`, `Gradient Smoothing` (default 0.93, removes color flicker). These only affect color, never physics.
- **`MixSettings`** (`Simple` mode only): both particles need `Mix Colors` on to mix. `MixColorsSpeed`; `MixColorsWithMovement` mixes faster when moving. The algorithm is set globally by `ColorMixMode` on `Liquid2DPhysicsConfig`: `Oklab` (default, natural), `Ryb` (paint-like, blue + yellow = green), `LinearRgb`.

### Scene interaction
- **Colliders** (`Liquid 2D/Colliders/...`): `Box`, `Circle`, `Capsule`, `Polygon` (`closed = false` is a double-sided thin polyline, good for complex terrain), plus `Edge` / `Custom` / `Mesh` colliders that bridge existing Unity shapes. They follow the object's movement, rotation and scale. An empty `nameTag` affects all particles; a set tag blocks only the matching groups (up to 32 distinct tags globally).
- **Using Unity's colliders directly**: if an object already has a `Collider2D`, just add `Liquid2DUnityCollider` to the same object; there is no need to set up the shape again. Box, Circle, Capsule, Polygon, Edge, Composite, Tilemap and Custom colliders all work, and runtime changes to sizes or tiles are picked up automatically. Triggers and disabled colliders do not block the fluid, and child objects are not read. Without a `Collider2D`, the physics shape of the `SpriteRenderer`'s sprite is used. For a Tilemap, add a `CompositeCollider2D`: set its `Geometry Type` to `Polygons` and the `Rigidbody2D` added along with it to `Static`, merge the `TilemapCollider2D` into it (Unity 6: `Composite Operation` = `Merge`; 2022.3: tick `Used By Composite`), and put the component on that object.
- **`Collider Mode`**: `Push` (default) pushes fluid out, no penetration; `Submerge` lets fluid pass through and cover the collider, displacing fluid and splashing when it moves while keeping two-way coupling — good for floating or sinking debris. Its settings: `Submerge Coupling` (0.15–0.4 recommended), `Submerge Splash Strength` / `Threshold` / `Range`, `Submerge Fluid Density Threshold` (0.35–0.45 ignores stray airborne droplets).
- **Two-way coupling**: put a collider and `Liquid2DRigidbodyBridge` on an object with a `Rigidbody2D` and the fluid pushes it. Wash-away: `dragCoefficient`, `applyTorque`, `maxSpeedChange`; buoyancy: `useBuoyancy`, `bodyVolume` (0 = auto; enter it by hand when colliders overlap, which makes it too large, or for edges without thickness such as `EdgeCollider2D`, which have no area), `fullSubmersionContacts`, `submergedLinearDrag` / `submergedAngularDrag`. The body's density (mass / volume) versus the fluid material's `Density` decides whether it floats.
- **Force field** `Liquid2DRadialForceField`: `radius`, `strength` (> 0 attracts, < 0 repels), `swirlStrength` (> 0 clockwise), `velocityDamping`, `gravityAttenuation`, `falloff` / `forceMode`, `nameTag`. `Liquid2DMouseInteractor` attracts / repels fluid with the mouse (LMB pulls, RMB pushes) or touch (one finger pulls, two fingers push; touch wins while fingers are down), handy for debugging.
- **Dead zone** `Liquid2DDeadZone`: recycles particles that enter it; with `boundsMode = true` it recycles particles that leave it, acting as a play-area boundary. `Liquid2DBounds` keeps the fluid inside a closed area.
- **Fluid sensor** `Liquid2DSensor`: measures how much fluid is in an area (shaped like a dead zone; make it cover the inside of the cup, with a width and height of a few to thirty-odd particle diameters): `FillRatio` (0 to 1, by covered area), `ParticleCount` / `GetParticleCount(descriptor)`, and `TryGetSurfaceHeight` for the world height of the surface. `Name Tags` limits it to certain fluids (several allowed, empty = all). The events `On Liquid Entered` / `On Liquid Emptied` / `On Threshold Reached` / `On Threshold Lost` can be wired in the Inspector; `Threshold` is the set ratio, and `Hysteresis` keeps the events from toggling while the surface sways. Works in both solve modes: a few frames late in GPU mode, without making the main thread wait for the GPU. Demo scene: `8 Sensor`.

### Spawner (Liquid2DSpawner)
- Flow and force: `flowRate` / `flowRateFactor`, `ejectForce` / `ejectForceFactor` / `ejectForceRandomRange`, `nozzleWidth`, `sizeRandomRange`. Both random ranges are factors: two equal values give a fixed factor, e.g. (2, 2) always doubles it; (0, 0) counts as not set.
- `Liquid Particles`: several descriptors are picked at random by weight, with optional lifetime overrides — e.g. mix red, orange and yellow particles for lava (`Cutoff` 0.14 plus `Distort` gives a heat-haze look).
- Swing and movement: `swingAngleRange` / `swingSpeed`; `moveEnabled`, `moveMode` (`Once` / `Loop` / `PingPong`), `moveSpeed`, `waypoints`.
- Use `Liquid2DRegionSpawner` to fill an area in bulk.
- **Timeline** (needs the `com.unity.timeline` package): add a `Liquid 2D/Liquid 2D Spawner Track` and bind the spawner; it sprays during the clips and stops outside them. The flow and force factors under `Factors` on the clip can be keyframed and blend between overlapping clips. When the Timeline stops, pauses or ends, spraying stops and the factors are restored. Turning off the spawner's `Start On Awake` is recommended; pause with `director.Pause()`, since a speed of 0 keeps it spraying.
- `StartSpawnImmediately()`: start spraying right away, skipping the start delay.

### Initial fluid and snapshots
- **Fluid that is there from the start** `Liquid2DInitialParticles`: in `Start`, spawns a `Liquid2DParticleAsset` laid out in advance, in any shape, placed by the object's position, rotation and mirroring at that moment. To make an asset, enter Play mode, let the fluid settle the way you want it, click `Save Current Liquid as Asset…` in the component's Inspector, drag it onto `Particles` after leaving Play mode, and turn off the spawners it came from so it isn't there twice. From scripts, use `Spawn()`, `Clear()` and `Liquid2DParticleAsset.SetParticles`, with neighbors `descriptor.Material.GetRestSpacing(Liquid2DSimulation.Params.TargetDensity)` apart (read it in `Start` or later).
- **Snapshots**: `Liquid2DSimulation.Instance.CaptureSnapshot(callback)` captures all the fluid as it is now and `RestoreSnapshot(snapshot)` brings it back without flickering. In GPU mode the callback usually comes 1 to 3 frames later without the main thread waiting; pass `waitForGpu: true` when saving in `OnApplicationPause` or `OnApplicationQuit`. The callback gets `null` if the data couldn't be read.
- **Save games**: `snapshot.ToBytes()` and `Liquid2DParticleSnapshot.FromBytes(bytes, allDescriptors)`. Descriptors are matched by asset name, so don't reuse or change names; damaged data or data from a newer version throws `System.IO.InvalidDataException`.
- A snapshot holds the fluid only, not rigidbodies, spawners, random numbers or solver parameters. After a restore all earlier handles are stale, and a `Liquid2DRegionSpawner` with `Refill Enabled` on fills up again, so leave it off in such scenes.
- To load a save on a scene change, restore in `SceneManager.sceneLoaded`, once `LoadSceneAsync` has finished, or in the `Awake` or `Start` of the new scene's scripts: the fluid is neither cleared nor doubled with the new scene's initial fluid. Don't restore right after calling `LoadScene`, which only switches scenes in the next frame.

### Performance
Put `Liquid 2D/Systems/Liquid 2D Physics Config` (`Liquid2DPhysicsConfig`) on a persistent scene object; it applies the global solver settings on `Awake`:
These settings are **global** and carry over to scenes without the component; keep one auto-applying one per scene.
- `Mode`: **GPU (default) is recommended** — particle data stays on the GPU and scales to tens of thousands of particles. Use CPU on platforms without Compute Shaders (automatic fallback) or when debugging CPU-side data. **On entry-level phones with up to two or three thousand particles, try CPU mode first**; it is often faster. Beyond that it depends on the phone (Galaxy A32: about 31 fps in CPU mode and 29 fps in GPU mode at 2,000 particles, 10.5 fps and 26 fps at 5,000). The speed of some phones changes from run to run, so try both modes more than once.
- `GpuAsyncReadback` (off by default): in GPU mode, with dead zones or dynamic rigidbodies in the scene, the main thread waits for the GPU on every physics step. When on, it doesn't wait; in return, particles vanish up to 3 frames after entering a dead zone and rigidbody forces are up to 3 frames old. Buoyancy is corrected for how far the body has moved since, so floating bodies still come to rest.
- Reference numbers (measured before 1.6.0, not repeated since; Win64 Player, i7-10700K + RTX 3080, 1920×1080, resting particles, median of 3 runs): GPU mode about 1089 fps at 20k particles and 870 fps at 160k; CPU mode about 337 fps at 10k, 129 fps at 20k, and 15 fps at 40k (`MaxStepsPerFrame` kicks in and the fluid moves in slow motion). Measure on your target device. On WebGPU (experimental, Chrome) GPU mode holds the browser's 60 fps cap at 160k particles; CPU mode is single-threaded on the web and drops to about 7 fps at 5,000 particles.
- ⚠ In GPU mode the CPU-side data is stale: `GetPosition` / `GetVelocity` / `Store.GetColor` return old values (the editor reads the data back while `Liquid2DDebugGizmos` is shown; builds never do), and `SetPosition` / `SetVelocity` / `AddVelocity` / `SetColor` on `Store` have no effect. On `Liquid2DSimulation`, `Spawn` / `Despawn` / `ClearAll` / `IsAlive` / `CaptureSnapshot` / `RestoreSnapshot` and, to change existing particles, `SetPosition` / `SetVelocity` / `AddVelocity` / `SetColor` / `SetLifetime` work as usual. `GpuReadbackToStore` forces a readback but stalls synchronously — **keep it off in production**. Rendering reads GPU buffers directly and is unaffected. To know how much fluid is in an area, use `Liquid2DSensor`; it needs no readback.
- `MaxParticlesPerTag`: live-particle cap per `nameTag` (0 = unlimited); the oldest particles are recycled. Pair it with dead zones for escaped particles.
- `ClearOnSceneLoad` (on by default): loading a scene in Single mode clears the previous scene's particles; Additive loads keep them. Particles spawned in the new scene's `Awake` / `OnEnable` are cleared too, so spawn them in `Start`.
- `MaxStepsPerFrame` (default 3): max physics steps solved per rendered frame; extra steps are skipped so an overloaded fluid slows down instead of freezing. 0 = unlimited. When fast-forwarding with `Time.timeScale`, set it to at least `timeScale / frame rate / fixed timestep`, rounded up, or the fluid falls behind everything else.
- `RenderInterpolation`: render interpolation (off by default). Particles move only in physics steps (50 per second by default), so the flow stutters on screens that refresh faster, or when Fixed Timestep was raised to save power. When on, the picture moves between the positions of the last two physics steps, so it advances every frame, but is one physics step behind (20 ms by default). Only the picture is affected; collisions, forces and `GetPosition` stay the same. Also set `Interpolate` on the `Rigidbody2D` of bodies that float in or touch the liquid, or they and the surface are one step apart.
- `Substeps` (more = stabler and slower; at least 2 at the default timestep), `MaxSpeed` (3–5× the eject force recommended), and global SPH settings such as `SmoothingRadius`, `TargetDensity`, `PressureMultiplier`, `NearPressureMultiplier`, `ViscosityStrength`; `overrideFixedTimestep` / `fixedTimestep` override the physics rate, which goes back on switching to a scene whose Physics Config doesn't override it.
- The larger `SmoothingRadius` and `TargetDensity` are, the slower it gets. GPU mode counts at most 1024 neighbors per particle; the Inspector warns when the two are so large that this may not be enough.
- Debugging: `Liquid2DDebugGizmos` draws the particles in the Scene view and needs no Feature, so use it first when liquid is invisible, to see whether the particles exist. `Liquid2DDebugParticleDisplay` also works in the Game view and in builds, but the Feature draws it: without a matching `Liquid2DFeature` on the camera's renderer it shows nothing. It also shows nothing on platforms without compute shaders, such as WebGL 2.

### Troubleshooting
- **No fluid visible**: run the Setup Wizard to check the Renderer, Feature and cameras. Physics only runs in Play mode, so no particles appear in Edit mode, except with `Preview Liquid` of Pro.
- **Fluid draws over objects / the demo's obstructor layer shows `Unnamed Layer`**: rendering layers are not carried into a new project with the plugin; run the Setup Wizard to create and assign them.
- **Fluid passes through objects**: rendering layers do not block flow; add a liquid collider, or just `Liquid2DUnityCollider` if the object already has a `Collider2D`.
- **Obstructor / occluder masks of a Volume entry**: when set to Nothing, the Feature's masks are used; pick layers in the entry to use different ones.

### Support, acknowledgements & license
- Bug reports and feature requests: [GitHub Issues](https://github.com/blurfeng/unity-water-liquid-2d-simulation/issues).
- Purchases, licenses and other private matters: email [ablegamesstudio@gmail.com](mailto:ablegamesstudio@gmail.com).
- The fluid solver's core algorithm mainly references [SebLague/Fluid-Sim](https://github.com/SebLague/Fluid-Sim). Thanks to SebLague.
- Released under the MIT License — see `LICENSE.md` in this package; third-party licenses are in `Third Party Notices.md`.

---

## 日本語

Liquid 2D Simulation は `Unity` 向けの 2D 流体シミュレーションシステムです。すぐに使え、リアルな流体表現を素早く実現できます。
**自社開発の流体パーティクル物理システム**（SPH デュアル密度ソルバー）を搭載し、**Unity の物理システムに依存しません**。GPU モードでは**数万規模のパーティクル**を簡単に扱いながら、高い効率を維持できます。
豊富な設定パラメータにより、水・マグマ・石油・泡・砂など、さまざまな質感の流体表現を自由に作成できます。

### 特徴
| 特徴                  | 説明                                                                                          |
| --------------------- | --------------------------------------------------------------------------------------------- |
| 自社開発の SPH 物理   | 純粋データの SPH デュアル密度ソルバー。Unity 物理に依存せず、パーティクルごとの GameObject も不要で、数万規模でも滑らか。 |
| CPU / GPU 両モード    | CPU は Job System + Burst ベース。GPU は Compute Shader でデータを常駐させ、より大規模に対応。非対応時は自動で CPU にフォールバック。 |
| 豊富な流体マテリアル  | 粘性・表面張力・摩擦・反発・重力スケール・浮力密度などを設定可能。水 / マグマ / 泡 / 砂のプリセットを内蔵。 |
| シーンインタラクション | 自社製コライダーによる流体ブロック（オブジェクトに付いている Unity のコライダー・Tilemap・スプライトもそのまま使えます）、双方向の剛体カップリング（押し流し / 浮力）、フォースフィールド（吸引 / 反発 / 渦）、デッドゾーンによる回収、流体センサー。 |
| 初期流体とスナップショット | シーン開始時から任意の形の流体を配置。流体全体を取得・復元し、セーブデータに書き込めます。 |
| Timeline 制御         | スポナーがいつ噴射するかを Timeline で制御し、流量と噴射力にキーフレームを打てます（Timeline パッケージが必要）。 |
| 複数色空間での混色    | 異なる色の流体が出会うと混色。Oklab / RYB / LinearRgb の 3 種類に対応。                          |
| URP 2D / Universal / Render Graph | URP 2D Renderer と Universal Renderer に対応。Unity 6 は新しい Render Graph、Unity 2022.3 は従来の命令型 URP パイプラインで実装しますが、表現は同じです。 |
| GPU Instance          | GPU Instance 方式でパーティクルを描画し、一度に大量のパーティクルを描画。                        |
| Volume による実行時変更 | 実行時に Volume を通じて流体パーティクルの描画効果を変更可能。                                  |
| シーンのライティング（任意） | 2D Renderer では Light2D、Universal Renderer では 3D ライトの影響を受けます。既定はオフ。 |

### 動作環境
- `Unity 6000.3` 以降；**`Unity 2022.3` も完全対応**（同一コードがバージョンマクロで両エンジンに対応）。
- URP の **2D Renderer または Universal Renderer**。Built-in と HDRP には非対応（Unity 6 は Render Graph、Unity 2022.3 は命令型 URP 14。表現は同じ）。
- GPU ソルブモードはプラットフォームの `Compute Shader` と頂点シェーダーからのバッファ読み取りのサポートが必要。非対応時は自動的に CPU へフォールバック。
- WebGPU（Unity 6、実験的）：GPU モードが動作します。動的リジッドボディへの力とデッドゾーンは 1～3 フレーム遅れて反映され、`gpuReadbackToStore` は非対応です。
- WebGL は**正式サポート外**です：流体は正しく表示されますが、WebGL 2 には Compute Shader がないため CPU モードへフォールバックし、Web ではシングルスレッドで動作するので性能が限られ、数千パーティクル程度にしか向きません。Web では WebGPU を推奨します。
- **XR（VR / AR）には対応していません**：シングルパスステレオ描画を処理していません。

### インストール
- **Asset Store / `.unitypackage`**：インポート後、プラグインは `Assets/Plugins/Liquid2DSimulation/` に、デモシーンはその下の `Samples/` にあります。
- **UPM（Git URL）**：`Window → Package Manager → + → Install package from git URL...` に以下を貼り付けます。
  - Unity 6：`https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation`
  - Unity 2022.3：main ブランチのリンクをそのまま使えます（単一ソース）。2022.3 ブランチに固定する場合は末尾に `#2022.3` を付けます。プラグインの内容は同じです。
  - デモシーンは Package Manager で本パッケージを選び、**Samples** からインポートします。
- インポートしたデモシーンを削除する前に、URP アセットの Renderer List から `Liquid2DRenderer2D` / `Liquid2DUniversalRenderer` を取り除いてください。残すと欠落した項目になります。

### Free と Pro
- **Free**（本パッケージ）：すべてのランタイム機能、無料、MIT オープンソース。GitHub と [Asset Store](https://assetstore.unity.com/packages/slug/441370) で入手できます。
- **Pro**：有料のエディタツール・ワークフロー層（液体プリセットライブラリ、デバッグ / 調整ウィンドウ、コライダーの一括追加、Scene ビューでの液体の描画、Play なしの液体プレビュー。使い方は [Pro ガイド](https://github.com/blurfeng/unity-water-liquid-2d-simulation/blob/main/README_Pro_JA.md)）。パッケージに Free 一式を同梱。[Asset Store](https://assetstore.unity.com/packages/slug/441550) で入手できます。
- 両エディションとも Unity 6 と Unity 2022.3 に対応します。
- **Git URL（UPM）で Free をインストール済みのプロジェクトに Pro をインポートする場合**は、インポートウィンドウで `Plugins/Liquid2DSimulation` フォルダの**チェックを外し**、Pro 自身のフォルダだけをインポートしてください。外さないと同名のアセンブリ `Liquid2DSimulation` が 2 つでき、コンパイルできません。Pro はアセンブリ名で Free を参照するため、Git URL でインストールした Free のままで問題なくコンパイルできます。

### クイックスタート
1. 初回インポート後に**ウェルカムウィンドウ**が開きます（`Tools → Liquid 2D Simulation → Welcome` からいつでも開けます）。ここからデモシーンを開けます。
2. 自分のシーンで使うには `Tools → Liquid 2D Simulation → Setup Wizard`（**セットアップウィザード**）を開き、「すべて修正」を押し、表示されるカメラごとに「修正」を押します（「すべて修正」はカメラを変更しません）。URP アセットとレンダラー（2D Renderer または Universal Renderer）の確認、`Liquid2DFeature` の追加、レンダリングレイヤー（`LiquidObstructor` / `LiquidOccluder`）の作成と割り当て、カメラの Renderer 設定、Volume の確認を行います。設定を書き換える前に変更内容を一覧表示し、確認を求めます。
3. `Project` ウィンドウで `Create → Liquid2D → Particle Descriptor` から**流体パーティクルディスクリプタ**を作成し、半径・描画・物理マテリアル・混色を設定します（後述）。`Resources/Materials/`・`Resources/Textures/` にすぐ使えるマテリアルとテクスチャがあります。
4. 空の GameObject に `Liquid 2D/Gameplay/Liquid 2D Spawner`（`Liquid2DSpawner`）を追加するか、`Resources/Prefabs/` のプレハブを使い（編集前にバリアントの作成を推奨）、`Liquid Particles` リストでディスクリプタを参照して Play モードに入ると流体が噴射されます。
5. `Liquid2DCollider` で流体をせき止め、シーンのオブジェクトにレンダリングレイヤーを設定して正しく遮蔽されるようにします（次節）。

> すべてのパラメータに 3 言語の Inspector ツールチップがあります。本書では要点のみ説明します。

### Renderer Feature とレンダリングレイヤー
`Liquid2DFeature` は URP の **2D Renderer Data** または **Universal Renderer Data** に追加し、パーティクルを連続した流体として描画します。流体は `AfterRenderingTransparents` で描画されるため、流体の手前にあるオブジェクトは **Rendering Layer Mask**（Sorting Layer ではありません）で指定します。

`Liquid2DFeature` は Overlay カメラ、プレビューカメラ、反射プローブのカメラには描画しません。カメラスタックでは Base カメラの Renderer に置いてください。
- **遮断（Obstructor）**：仕切り板、パイプ、容器、地形など。Feature の `Obstructor Rendering Layer Mask` で遮断レイヤーを選び、各オブジェクトの `Sprite Renderer → Additional Settings → Rendering Layer Mask` で同じレイヤーにチェックします。未設定だと流体がその上に描画されます。
- **遮蔽（Occluder）**：ガラス瓶の前面、地形の前景など。流れには影響せず流体の上を覆います。`Occluder Rendering Layer Mask` で同様に設定します。
- レイヤーの設定場所：Unity 6 は `Project Settings → Tags and Layers → Rendering Layers`、Unity 2022.3 は `Project Settings → Graphics → URP Global Settings → Rendering Layers (3D)`。セットアップウィザードが自動で処理します。
- ⚠ レンダリングレイヤーは**描画の前後関係だけを決め、流れはせき止めません**。物理的なブロックは `Liquid2DCollider` が担当するので、通常は両方を設定します。

主な描画設定：
- `Cutoff`：流体の境界を決めるアルファしきい値。下げると半透明部分が多く残ります。
- `Opacity Mode` / `Opacity Value`：`Default` は透明度を変えず、`Multiply` はパーティクルの透明度に乗算、`Replace` は置き換えます。
- `Blur`：パーティクルの融合を滑らかにします。反復回数が多くオフセットが小さいほど柔らかく、コストはパーティクル数に依存しません。背景色が混ざるため、`blurBgColor` / `blurBgColorIntensity`（0.5〜0.8 推奨）で縁の色を調整するか、`ignoreBgColor`（追加コストあり）を有効にします。ぼかしをオフ（`Iterations` 0）にしても速くはなりません（全解像度で描画するため）。
- `Distort`：屈折表現。透明な流体の背後が歪みます。不透明な流体では無効を推奨。エントリークラスのスマートフォンではまずオフにしてください（Galaxy A05s で 1 フレーム約 10 ms）。
- `Edge`：`Edge Intensity` / `Edge Color` で縁を強調し、フレネル風や発光する縁を作れます。
- `Pixel` / `PixelBg`：流体（と覆われた背景）をピクセル化し、ピクセルアートのゲームに合わせます。
- `Lighting`：液体がシーンのライティングの影響を受けるようにします（既定はオフ）。かかるのは液体本来の色とエッジ色だけで、背景・障害物・遮蔽物には二重にかかりません。2D Renderer では `Light2D` の影響を受け、最上位の Sorting Layer のライティングを使います（Unity 6 のみ。2022.3 の 2D Renderer は非対応）。Universal Renderer では液体を z = 0 のカメラ向きの平面として扱い、メイン・追加ライトの拡散光に環境光を加えます（影なし）。デモシーン `7 Lighting` を参照。

**Universal Renderer**（URP 3D テンプレート）：使い方は 2D Renderer と同じです。3D テンプレートでは第 1～7 レンダリングレイヤーが Light Layer で使われているため、セットアップウィザードは流体用レイヤーを最初の空きスロット（通常は 8 / 9）に作成し、デモシーンはレイヤー名でマスクを書き換えます。デモシーンを開く前にセットアップウィザードを一度実行してください。デモシーンは既定のレンダラーの種類に応じて `Liquid2DRenderer2D` または `Liquid2DUniversalRenderer` を使います。3D テンプレートは HDR とポストプロセスが既定で有効なため、流体が明るく、または灰色がかって見えることがあります。`Light2D` は Universal Renderer では効かないので 3D ライトを使ってください。

**nameTag と Volume**：ディスクリプタ・Feature・Volume は `nameTag` で結び付きます。`nameTag` が空のパーティクルはすべての Feature で描画され、設定すると同じタグの Feature だけで描画されます。`Liquid2DVolume` は実行時に、対応する Feature の描画設定を上書きします。複数の Volume の項目は `nameTag` ごとにマージされ、同じタグは優先度の高い方が使われます（補間はしません）。遮断 / 遮蔽マスクが Nothing なら Feature のものを使います。Unity 6 の既定の Volume Profile に書いた Liquid2D の項目は反映されないので、シーン内の Volume に設定してください。

### 流体パーティクルディスクリプタ（Liquid2DParticleDescriptor）
ディスクリプタは 1 種類のパーティクルを定義します。
- `Radius`：物理半径（ワールド単位）。衝突、接触時の混色、浮力、表示サイズに影響します。粒子の詰まり具合は変わりません。間隔は `Liquid2DPhysicsConfig` の `Target Density` とマテリアルの `TargetDensityScale`、近傍範囲は `Smoothing Radius` で決まります。
- `RenderScale`：表示直径 = `Radius × 2 × RenderScale`（既定 4）。小さすぎると隙間が見え、大きすぎると粘ついて見えます。
- `RenderSettings`：`Sprite`、`Material`、`Color`（HDR）、`Color Mode`、`NameTag`。
- **スプライト**：融合の見た目を左右します。中心が不透明で外側へ薄くなる SDF 風のスプライトを推奨。スプライトの縁に一定のアルファ（例 0.6）を残すと早く融合します。`Multiple` シートの 1 コマや Sprite Atlas 内のスプライトも使えます。アトラスの `Allow Rotation` と `Tight Packing` はオフにしてください。オンだと隣の画像が混ざったり、向きが変わったりすることがあります。
- **描画マテリアル `RenderSettings.Material`**：必須ですが、使われるのは CPU モードだけで、GPU モードはプラグイン自身のシェーダーで描画します。自作シェーダーは GPU Instancing に対応し、マテリアルでもオンにする必要があります。既定ではテクスチャ全体を描画します。シートやアトラスへの対応方法は GitHub の README「パーティクルのマテリアル」を参照してください。
- **物理 `Material`**：`Mass` 質量、`Viscosity` 粘性、`Cohesion` 凝集力（表面張力）、`Friction` 摩擦（砂は高くして安息角を作る）、`Restitution` 反発、`GravityScale` 重力スケール（負で浮上。泡向け）、`Density` 浮力比較用の密度、`TargetDensityScale` / `NearPressureMultiplierScale` で詰まり具合を微調整。内蔵の Water / Lava / Foam / Sand プリセットは、ディスクリプタの Inspector の「マテリアルプリセット」（`Material Preset`）ドロップダウンで選びます。
- **`Color Mode`**：
  - `Simple`（既定）：単色の `Color`。実行時の混色に参加します。
  - `Gradient`：物理量で HDR の `Color Gradient` をサンプリングします。混色には参加しません。`Gradient Source`：`Speed`（速度）、`Density`（常にある表面色。ミルクの泡など）、`DensityWithImpact`（表面が叩かれた所に泡。波の白波など）、`DensityWithSpeed`（表面付近が速いほど泡立つ）、`Impact`（どこでも急に圧縮されると白くなる）。関連設定：`Gradient Opacity`（独立した透明度カーブ）、`Speed Min/Max`、`Foam Start/End` 密度ゲート（`Foam Start` 0.95〜1.0、`Foam End` 0.8〜0.9）、`Impact Strength`（目安 8〜60）、`Impact Rise Min`、`Foam Persistence` 泡の持続秒数（白波 0.4〜1.2、ミルクの泡 3〜8）、`Foam Persistence Curve`、`Gradient Smoothing`（既定 0.93。色のちらつきを抑制）。これらは色だけに影響し、物理には影響しません。
- **`MixSettings`**（`Simple` モードのみ）：出会う両方のパーティクルで `Mix Colors` が有効なときに混色します。`MixColorsSpeed` 混色速度、`MixColorsWithMovement` 動くほど速く混色。アルゴリズムは `Liquid2DPhysicsConfig` の `ColorMixMode` で全体設定：`Oklab`（既定。自然な遷移）/ `Ryb`（絵の具風。青 + 黄 = 緑）/ `LinearRgb`。

### シーンインタラクション
- **コライダー**（`Liquid 2D/Colliders/...`）：`Box`、`Circle`、`Capsule`、`Polygon`（`closed = false` は両面の薄いポリライン。複雑な地形向け）に加え、Unity の既存形状を橋渡しする `Edge` / `Custom` / `Mesh` コライダー。オブジェクトの移動・回転・スケールに追従します。`nameTag` が空なら全パーティクルに作用し、設定すると一致するグループだけをブロックします（全体で最大 32 種類のタグ）。
- **Unity のコライダーをそのまま使う**：オブジェクトに `Collider2D` がすでにある場合、同じオブジェクトに `Liquid2DUnityCollider` を追加するだけで、形状の設定は不要です。Box、Circle、Capsule、Polygon、Edge、Composite、Tilemap、Custom に対応し、実行時のサイズやタイルの変更にも自動で追従します。トリガーと無効なコライダーは流体を止めず、子オブジェクトは対象外です。`Collider2D` がなければ `SpriteRenderer` のスプライトの物理形状を使います。Tilemap には `CompositeCollider2D` を追加してください。`Geometry Type` を `Polygons`、同時に追加される `Rigidbody2D` を `Static` にし、`TilemapCollider2D` を統合（Unity 6：`Composite Operation` を `Merge`、2022.3：`Used By Composite` をオン）して、そのオブジェクトにコンポーネントを付けます。
- **`Collider Mode`**：`Push`（既定）は流体を外へ押し出し貫通させません。`Submerge` は流体が通り抜けてコライダーを覆い、動くと流体を押しのけて水しぶきを上げつつ双方向カップリングを保ちます。浮いたり沈んだりする物体向け。専用設定：`Submerge Coupling`（0.15〜0.4 推奨）、`Submerge Splash Strength` / `Threshold` / `Range`、`Submerge Fluid Density Threshold`（0.35〜0.45 で空中の孤立した水滴を無視）。
- **双方向カップリング**：`Rigidbody2D` を持つオブジェクトにコライダーと `Liquid2DRigidbodyBridge` を付けると、流体が剛体を押します。押し流し：`dragCoefficient`、`applyTorque`、`maxSpeedChange`。浮力：`useBuoyancy`、`bodyVolume`（0 = 自動計算。コライダーが重なると大きくなりすぎ、`EdgeCollider2D` など厚みのない縁には面積がないため、いずれも手動入力）、`fullSubmersionContacts`、`submergedLinearDrag` / `submergedAngularDrag`。物体の密度（質量 / 体積）と流体マテリアルの `Density` の比較で浮き沈みが決まります。
- **フォースフィールド** `Liquid2DRadialForceField`：`radius`、`strength`（> 0 吸引、< 0 反発）、`swirlStrength` 渦（> 0 で時計回り）、`velocityDamping`、`gravityAttenuation`、`falloff` / `forceMode`、`nameTag`。`Liquid2DMouseInteractor` はマウス（左ボタンで吸引、右ボタンで反発）またはタッチ（1 本指で吸引、2 本指で反発。指が触れている間はタッチ優先）で流体を吸引 / 反発でき、デバッグに便利です。
- **デッドゾーン** `Liquid2DDeadZone`：領域に入ったパーティクルを回収します。`boundsMode = true` では領域から出たパーティクルを回収し、活動範囲の境界として使えます。`Liquid2DBounds` は流体を閉じた範囲内に閉じ込めます。
- **流体センサー** `Liquid2DSensor`：領域（形状はデッドゾーンと同じ。コップの内側を覆い、幅と高さはパーティクルの直径の数倍～三十数倍が目安）の中に流体がどれだけあるかを測ります。`FillRatio` は充填率（0～1、覆われた面積の割合）、`ParticleCount` / `GetParticleCount(ディスクリプタ)` はパーティクル数、`TryGetSurfaceHeight` は液面のワールド高さ。`Name Tags` で特定の流体だけを数えられます（複数可、空 = すべて）。イベント `On Liquid Entered` / `On Liquid Emptied` / `On Threshold Reached` / `On Threshold Lost` は Inspector でつなげます。`Threshold` は設定する割合、`Hysteresis` は液面の揺れでイベントが繰り返されるのを防ぎます。どちらのソルブモードでも使え、GPU モードでは数フレーム遅れますがメインスレッドは GPU を待ちません。デモシーンは `8 Sensor`。

### スポナー（Liquid2DSpawner）
- 流量と勢い：`flowRate` / `flowRateFactor`、`ejectForce` / `ejectForceFactor` / `ejectForceRandomRange`、`nozzleWidth`、`sizeRandomRange`。2 つのランダム範囲は倍率です：2 つが同じ値なら固定倍率（例：(2, 2) で常に 2 倍）、(0, 0) は未設定扱い。
- `Liquid Particles`：複数のディスクリプタを重みでランダムに選び、寿命も上書きできます。例えば赤・橙・黄のパーティクルを混ぜてマグマを作れます（`Cutoff` を 0.14 にして `Distort` を有効にすると陽炎のような表現に）。
- スイングと移動：`swingAngleRange` / `swingSpeed`、`moveEnabled`、`moveMode`（`Once` / `Loop` / `PingPong`）、`moveSpeed`、`waypoints`。
- 範囲内にまとめて生成するには `Liquid2DRegionSpawner` を使います。
- **Timeline**（`com.unity.timeline` パッケージが必要）：`Liquid 2D/Liquid 2D Spawner Track` を追加してスポナーをバインドすると、クリップの間だけ噴射します。クリップの `Factors` にある流量と噴射力の係数はキーフレームを打て、重なったクリップの間では滑らかに変わります。停止、一時停止、終了すると噴射が止まり、係数も元に戻ります。スポナーの `Start On Awake` はオフがおすすめです。一時停止には `director.Pause()` を使ってください（速度を 0 にすると噴射が続きます）。
- `StartSpawnImmediately()`：開始遅延を飛ばしてすぐに噴射を始めます。

### 初期流体とスナップショット
- **シーン開始時からある流体** `Liquid2DInitialParticles`：あらかじめ配置した任意の形の `Liquid2DParticleAsset` を `Start` で生成し、その時点のオブジェクトの位置・回転・反転に従って配置します。アセットの作り方：Play に入り、流体が望みの状態になったらコンポーネントの Inspector で `現在の流体をアセットとして保存…` をクリックし、Play 終了後に `Particles` へドラッグし、元のスポナーは無効にします（そのままだと二重になります）。スクリプトからは `Spawn()`、`Clear()`、`Liquid2DParticleAsset.SetParticles` が使えます（隣り合うパーティクルは `descriptor.Material.GetRestSpacing(Liquid2DSimulation.Params.TargetDensity)` だけ離す。`Start` 以降で取得）。
- **スナップショット**：`Liquid2DSimulation.Instance.CaptureSnapshot(コールバック)` でこの瞬間の全流体を取得し、`RestoreSnapshot(スナップショット)` でちらつきなく復元します。GPU モードでは通常 1～3 フレーム後にコールバックされ、メインスレッドは待ちません。`OnApplicationPause` や `OnApplicationQuit` でのセーブでは `waitForGpu: true` を渡してください。読み取りに失敗すると `null` が渡されます。
- **セーブデータ**：`snapshot.ToBytes()` と `Liquid2DParticleSnapshot.FromBytes(バイト列, 全ディスクリプタ)`。ディスクリプタはアセット名で対応付けるため、名前の重複や改名は避けてください。破損したデータや、より新しい版のデータでは `System.IO.InvalidDataException` が発生します。
- スナップショットに含まれるのは流体だけで、剛体・スポナー・乱数・ソルバーのパラメータは含まれません。復元後、以前のハンドルはすべて無効です。`Refill Enabled`（自動補充）がオンの `Liquid2DRegionSpawner` は補充し直すため、そのようなシーンではオフにしておいてください。
- シーンの切り替え時にロードする場合は、`SceneManager.sceneLoaded` の中、`LoadSceneAsync` の完了後、新シーンのスクリプトの `Awake`・`Start` のどこで復元してもよく、流体が消えたり新シーンの初期流体と二重になったりしません。`LoadScene` の直後には復元しないでください（シーンが切り替わるのは次のフレームです）。

### パフォーマンス
シーンの常駐オブジェクトに `Liquid 2D/Systems/Liquid 2D Physics Config`（`Liquid2DPhysicsConfig`）を付けると、`Awake` で全体のソルバー設定を適用します。
これらの設定は**グローバル**で、このコンポーネントのないシーンにも引き継がれます。自動適用するものはシーンに 1 つにしてください。
- `Mode`：**GPU（既定）を推奨**。パーティクルデータを GPU に常駐させ、数万規模まで扱えます。CPU は Compute Shader 非対応のプラットフォーム（自動フォールバック）や CPU 側データのデバッグ用です。**エントリークラスのスマートフォンで 2,000～3,000 パーティクルまでなら、まず CPU モードを試してください**。そのほうが速いことがよくあります。それ以上は機種によります（Galaxy A32：2,000 パーティクルでは CPU モード約 31 fps、GPU モード約 29 fps、5,000 では約 10.5 fps と約 26 fps）。計測のたびに速度が変わる端末もあるので、両方のモードを何度か試してください。
- `GpuAsyncReadback`（既定オフ）：GPU モードでは、シーンにデッドゾーンや動的リジッドボディがあると、メインスレッドが物理ステップごとに GPU の完了を待ちます。オンにすると待たなくなりますが、パーティクルがデッドゾーンに入ってから消えるまでと、リジッドボディが受ける力が、最大 3 フレーム遅れます。浮力はその間のリジッドボディの移動量で補正されるため、浮体はきちんと静止します。
- 参考値（1.6.0 より前の計測で、その後は再計測していません。Win64 Player、i7-10700K + RTX 3080、1920×1080、静止パーティクル、3 回の中央値）：GPU モードは 2 万で約 1089 fps、16 万で約 870 fps。CPU モードは 1 万で約 337 fps、2 万で約 129 fps、4 万で約 15 fps（`MaxStepsPerFrame` が働き、流体はスローモーションになります）。実際のフレームレートはターゲット機種で計測してください。WebGPU（実験的、Chrome）では GPU モードが 16 万パーティクルでもブラウザ上限の 60 fps を保ちます。Web の CPU モードはシングルスレッドのため、5,000 パーティクルで約 7 fps です。
- ⚠ GPU モードでは CPU 側データが古く、`GetPosition` / `GetVelocity` / `Store.GetColor` は古い値になり（エディターで `Liquid2DDebugGizmos` の表示中だけは自動で読み戻します）、`Store` の `SetPosition` / `SetVelocity` / `AddVelocity` / `SetColor` は効果がありません。`Liquid2DSimulation` の `Spawn` / `Despawn` / `ClearAll` / `IsAlive` / `CaptureSnapshot` / `RestoreSnapshot` と、既存の粒子を変更する `SetPosition` / `SetVelocity` / `AddVelocity` / `SetColor` / `SetLifetime` は通常どおり使えます。`GpuReadbackToStore` で強制リードバックできますが同期待ちが発生するため、**本番では無効にしてください**。描画は GPU バッファを直接読むので影響を受けません。領域内の流体の量を知るには `Liquid2DSensor` を使ってください（リードバックは不要）。
- `MaxParticlesPerTag`：`nameTag` ごとの生存上限（0 = 無制限）。超えると最も古いパーティクルを回収します。逃げたパーティクルはデッドゾーンで回収しましょう。
- `ClearOnSceneLoad`（既定オン）：Single モードでシーンをロードすると前のシーンのパーティクルをクリアし、Additive ロードでは保持します。新シーンの `Awake` / `OnEnable` で生成したパーティクルも消えるため、`Start` で生成してください。
- `MaxStepsPerFrame`（既定 3）：1 描画フレームあたりに解く物理ステップの上限。超過分はスキップし、過負荷時は止まらずスローモーションになります。0 で無制限。`Time.timeScale` で早送りする場合は `timeScale ÷ フレームレート ÷ 固定ステップ`（切り上げ）以上にしてください。足りないと流体だけ遅れます。
- `RenderInterpolation`：描画補間（既定オフ）。パーティクルは物理ステップ（既定で毎秒 50 回）でしか動かないため、リフレッシュレートの高い画面や、省電力のために Fixed Timestep を大きくした場合は流れがカクつきます。オンにすると直近 2 ステップの位置の間を補間して毎フレーム動きますが、描画が 1 物理ステップ（既定 20 ミリ秒）遅れます。影響するのは描画だけで、衝突・力・`GetPosition` は変わりません。液体に浮く・触れるリジッドボディは `Rigidbody2D` の `Interpolate` もオンにしてください。オフのままだと物体と水面が 1 ステップずれます。
- `Substeps`（多いほど安定し重い。既定のステップでは 2 以上）、`MaxSpeed`（噴射力の 3〜5 倍を推奨）、`SmoothingRadius`、`TargetDensity`、`PressureMultiplier`、`NearPressureMultiplier`、`ViscosityStrength` などの全体 SPH 設定。`overrideFixedTimestep` / `fixedTimestep` で物理レートを上書きでき、上書きしない Physics Config のシーンに切り替えると元に戻ります。
- `SmoothingRadius` と `TargetDensity` が大きいほど遅くなります。GPU モードで 1 パーティクルが数える近傍は最大 1024 個で、大きすぎて足りなくなる可能性がある場合は Inspector に警告が表示されます。
- デバッグ：`Liquid2DDebugGizmos` は Scene ビューにパーティクルを描画し、Feature は不要です。液体が見えないときは、まずこれでパーティクルの有無を確認してください。`Liquid2DDebugParticleDisplay` は Game ビューやビルドでも使えますが、Feature が描画するため、カメラの Renderer に一致する `Liquid2DFeature` がないと何も表示されません。compute 非対応のプラットフォーム（WebGL 2 など）でも表示されません。

### トラブルシューティング
- **流体が表示されない**：セットアップウィザードで Renderer・Feature・カメラを確認します。物理は Play モードでのみ動くため、Edit モードではパーティクルは表示されません（Pro の `Preview Liquid` を使う場合を除く）。
- **流体がオブジェクトの上に描かれる / デモの遮断レイヤーが `Unnamed Layer` と表示される**：レンダリングレイヤーはプラグインと一緒に新しいプロジェクトへ持ち込まれません。セットアップウィザードで作成・割り当てしてください。
- **流体がオブジェクトをすり抜ける**：レンダリングレイヤーは流れをせき止めません。流体用のコライダーを追加してください。すでに `Collider2D` があるオブジェクトには `Liquid2DUnityCollider` を付けるだけです。
- **Volume エントリーの遮断 / 遮蔽マスク**：Nothing の場合は Feature のマスクが使われます。別のレイヤーを使う場合だけエントリーで選択してください。

### サポート・謝辞・ライセンス
- 不具合報告・機能要望：[GitHub Issues](https://github.com/blurfeng/unity-water-liquid-2d-simulation/issues)。
- 購入・ライセンスなど公開しにくい件：[ablegamesstudio@gmail.com](mailto:ablegamesstudio@gmail.com) へメールでどうぞ。
- 流体ソルバーのコアアルゴリズムは主に [SebLague/Fluid-Sim](https://github.com/SebLague/Fluid-Sim) を参考にしました。SebLague に感謝します。
- MIT ライセンスで公開しています。パッケージ内の `LICENSE.md` を参照してください。サードパーティのライセンスは `Third Party Notices.md` にあります。
