![](Documents/header.gif)

<p align="center">
  <img alt="GitHub Release" src="https://img.shields.io/github/v/release/blurfeng/unity-water-liquid-2d-simulation?color=blue">
  <img alt="Unity" src="https://img.shields.io/badge/Unity-6000.3-black?logo=unity">
  <img alt="Unity" src="https://img.shields.io/badge/Unity-2022.3-black?logo=unity">
  <img alt="GitHub Downloads (all assets, all releases)" src="https://img.shields.io/github/downloads/blurfeng/unity-water-liquid-2d-simulation/total?color=green">
  <img alt="GitHub Repo License" src="https://img.shields.io/badge/license-MIT-blueviolet">
  <img alt="GitHub Repo Issues" src="https://img.shields.io/github/issues/blurfeng/unity-water-liquid-2d-simulation?color=yellow">
</p>

<p align="center">
  🌍
  中文 |
  <a href="./README_EN.md">English</a> |
  <a href="./README_JA.md">日本語</a>
</p>

<p align="center">
  📥
  <a href="#使用-upm">安装</a> |
  <a href="#下载安装包">下载</a>
</p>

# Liquid 2D Simulation - 2D流体模拟
Liquid 2D Simulation 是一款面向 `Unity` 的 2D 流体模拟系统，开箱即用，能够快速实现逼真的流体效果。  
它搭载**自研的流体粒子物理系统**（SPH 双密度求解），**不依赖 Unity 的物理系统**；通过 GPU 模式可以**轻松达到数万规模的粒子**，并保持高效运行。  
借助丰富的配置参数，你可以自由地创建水、岩浆、石油、泡沫、沙等各种不同质感的流体表现。  
同时支持 `Unity 6` 与 `Unity 2022.3` 两个引擎版本（更旧的版本未经测试）。

## 💬 支持
- Bug 与功能建议：[GitHub Issues](https://github.com/blurfeng/unity-water-liquid-2d-simulation/issues)。
- 购买、授权等不便公开的事：发邮件到 [ablegamesstudio@gmail.com](mailto:ablegamesstudio@gmail.com)。

## 🙏 致谢
流体物理求解器的核心算法主要参考了 [SebLague/Fluid-Sim](https://github.com/SebLague/Fluid-Sim)，感谢 SebLague。

## 📜 目录
- [简介](#简介)
  - [项目特性](#项目特性)
- [💻 环境要求](#-环境要求)
- [🌳 分支](#-分支)
- [🆓 Free 与 Pro](#-free-与-pro)
- [🌱 快速开始](#-快速开始)
  - [1.安装插件](#1安装插件)
  - [2.添加 Renderer Feature](#2添加-renderer-feature)
  - [3.创建流体粒子描述符](#3创建流体粒子描述符)
  - [4.创建粒子生成器](#4创建粒子生成器)
- [🌊 Renderer Feature 设置指南](#-renderer-feature-设置指南)
  - [配置 Rendering Layer](#配置-rendering-layer)
  - [用 Volume 在运行时修改](#用-volume-在运行时修改)
  - [Opacity 不透明度](#opacity-不透明度)
  - [Blur 模糊](#blur-模糊)
  - [Distort 扭曲](#distort-扭曲)
  - [Edge 边缘](#edge-边缘)
  - [Pixel 像素化](#pixel-像素化)
  - [Lighting 光照](#lighting-光照)
  - [使用 Universal Renderer](#使用-universal-renderer)
- [💧 流体粒子设置指南](#-流体粒子设置指南)
  - [Sprite 贴图](#sprite-贴图)
  - [粒子尺寸与渲染](#粒子尺寸与渲染)
  - [Material 物理材质](#material-物理材质)
  - [Color Mode 颜色模式（Simple / Gradient）](#color-mode-颜色模式simple--gradient)
  - [Mix Colors 混合颜色](#mix-colors-混合颜色)
- [🧱 场景碰撞与阻挡](#-场景碰撞与阻挡)
  - [Liquid2DCollider 碰撞器](#liquid2dcollider-碰撞器)
  - [直接使用 Unity 的碰撞器](#直接使用-unity-的碰撞器)
  - [碰撞器交互模式（Push 推离 / Submerge 淹没）](#碰撞器交互模式push-推离--submerge-淹没)
- [🤝 两路耦合（流体 ↔ 刚体）](#-两路耦合流体--刚体)
  - [Liquid2DRigidbodyBridge 桥接组件](#liquid2drigidbodybridge-桥接组件)
- [🧲 力场](#-力场)
- [💀 死亡区域与边界](#-死亡区域与边界)
- [📏 流体传感器](#-流体传感器)
- [⛲ 粒子生成器设置指南](#-粒子生成器设置指南)
  - [控制喷射](#控制喷射)
  - [摆动与路径移动](#摆动与路径移动)
  - [用 Timeline 控制喷射](#用-timeline-控制喷射)
- [💾 初始流体与快照](#-初始流体与快照)
  - [一进场景就有的流体](#一进场景就有的流体)
  - [快照：存档与重置关卡](#快照存档与重置关卡)
- [👁 不进 Play 预览流体（编辑器脚本）](#-不进-play-预览流体编辑器脚本)
- [🚀 性能优化指南（物理）](#-性能优化指南物理)
  - [Liquid2DPhysicsConfig 组件](#liquid2dphysicsconfig-组件)
  - [选择 CPU / GPU 求解模式](#选择-cpu--gpu-求解模式)
  - [粒子数量与关键调参](#粒子数量与关键调参)
- [📋 待办事项列表](#-待办事项列表)


## 简介
使用本流体粒子系统，你可以快速实现2D流体的模拟，包括水、岩浆、石油、泡沫、沙等不同质感的流体。  
本系统使用**自研的流体粒子物理求解器**（SPH 双密度），**不再依赖 Unity 的物理系统**。粒子是纯数据，没有每个粒子对应的 GameObject，因此可以高效地模拟大量粒子。  
求解支持 **CPU / GPU 双模式**：CPU 模式基于 Job System + Burst；GPU 模式使用 Compute Shader，数据常驻 GPU，可以**轻松达到数万规模的粒子**并保持高效运行（Win64 Player 实测 16 万粒子仍有约 870 fps，见 [性能基准](#性能基准)）。  
渲染方面，支持 URP 的 **2D Renderer** 与 **Universal Renderer**（URP 3D 模板默认的渲染器）。Unity 6 通过 `Render Graph` 框架，并通过 `GPU Instance` 方式渲染流体粒子；`Unity 2022.3` **不使用 Render Graph**，改用旧的命令式 URP 渲染管线实现，最终效果一致。
渲染方式类似 SDF 的融合效果，表现出流体的自然效果。  
实际过程中，通过粒子纹理的透明度叠加和裁剪实现粒子融合效果。相比于严格的 SDF 方法，这种方式在性能和效果上达到了更好的平衡，并且不会随着粒子数量的增加而降低性能。  
![](Documents/mix_1.gif)

### 项目特性
| 特性                              | 描述                                                                                         |
| --------------------------------- | -------------------------------------------------------------------------------------------- |
| 自研 SPH 物理                     | 纯数据的 SPH 双密度求解器，不依赖 Unity 物理系统，无每粒子 GameObject，万级粒子依然流畅。          |
| CPU / GPU 双模式                  | CPU 基于 Job System + Burst；GPU 使用 Compute Shader 数据常驻，规模更大。平台不支持时自动回退 CPU。 |
| 丰富的流体材质                    | 可配置粘性、表面张力、摩擦、反弹、重力缩放、浮力密度等，内置水/熔岩/泡沫/沙预设。                   |
| 场景交互                          | 自研碰撞器阻挡流体（也能直接用物体上的 Unity 碰撞器、Tilemap 和图片）、两路刚体耦合（冲走 / 浮力漂浮）、力场（吸引 / 排斥 / 旋流）、死亡区域回收、流体传感器（装满比例、液面高度、装满与流空事件）。       |
| 初始流体与快照                    | 一进场景就有任意形状的流体；整片流体可以拍快照、还原、写进存档，用于重置关卡和存读档。                                                          |
| Timeline 控制                     | 在 Timeline 里控制生成器何时喷射，流量和喷射力可以打关键帧（需要 Timeline 包）。                                  |
| 多色彩空间混色                    | 不同颜色流体相遇时混色，支持 Oklab / RYB / LinearRgb 三种混色算法。                                |
| 颜色模式（固定 / 梯度）           | 每类粒子可选固定色或按速度 / 密度 / 冲击采样 HDR 渐变，表现流动感、泡沫、浪尖半透等动态色彩。          |
| URP 2D / Universal / Render Graph | 支持 URP 2D Renderer 与 Universal Renderer，性能大幅提升。Unity 6 使用新的 Render Graph 框架；Unity 2022.3 不使用 Render Graph，改用旧的命令式 URP 管线实现，效果一致。                                    |
| GPU Instance                      | 使用 GPU Instance 方式渲染粒子，可以一次渲染大量粒子，支持更多粒子数量。                          |
| Volume 运行时修改                  | 支持在运行时通过 Volume 修改流体粒子的渲染效果。                                                |
| 受场景光照影响（可选）             | 2D Renderer 下受 Light2D 影响，Universal Renderer 下受 3D 光源影响；默认关闭。                       |

## 💻 环境要求
- `Unity 6000.3` 或更新的版本
- **`Unity 2022.3` 也已完整支持**（见 [🌳 分支](#-分支)）；源码为**单源设计**，同一套代码通过版本宏同时支持两个引擎版本
- URP 渲染管线，**2D Renderer 或 Universal Renderer** 均可（见 [使用 Universal Renderer](#使用-universal-renderer)）；不支持 Built-in 与 HDRP。Unity 6 使用 Render Graph 框架渲染；Unity 2022.3 使用命令式 URP 14 渲染（无 Render Graph），最终效果一致
- 与着色器兼容的平台
- GPU 求解模式需要平台支持 `Compute Shader`，且顶点着色器能读取缓冲；不支持时会自动回退到 CPU 模式（`Liquid2DSimulation.ActiveMode` 是实际在用的模式）
- WebGPU（Unity 6，实验性）：可用 GPU 模式；动态刚体受力与销毁区域晚 1～3 帧生效，不支持 `gpuReadbackToStore`。
- WebGL **不正式支持**：流体能正常显示，但 WebGL 2 没有 Compute Shader，会自动回退到 CPU 模式，且在 Web 上只能单线程运行，性能有限，只适合几千个粒子。网页端推荐用 WebGPU。
- **不支持 XR**（VR / AR）：没有处理单通道立体渲染，双眼画面会不正确。

### 设备
用于项目开发的设备信息。  
![](Documents/device.png)

## 🌳 分支
- **main** - 主分支，面向 `Unity 6`（URP 17 / Render Graph）。源码为**单源设计**，同一套代码通过版本宏同时支持 Unity 6 与 Unity 2022.3。
- **2022.3** - `Unity 2022.3` 版本分支（URP 14）。源码从主分支合并而来，**功能与主分支一致、使用方式相同**，更新会略慢于主分支。如果你需要在更旧的引擎版本上使用此系统，请查看此分支。与主分支的区别仅在于底层实现与配置入口：
  - **渲染方式**：不使用 Render Graph，改用旧的命令式 URP 渲染管线实现，最终效果一致。
  - **Rendering Layer 配置位置不同**：Unity 6 在 `Project Settings → Tags and Layers` 的 `Rendering Layers` 中配置；Unity 2022.3 在 `Project Settings → Graphics → URP Global Settings` 的 `Rendering Layers (3D)` 列表中配置。**配置入口不同，但使用方式完全相同**（详见 [配置 Rendering Layer](#配置-rendering-layer)）。
  - **插件本身与演示场景** 和主分支相同；这个分支是供 Unity 2022.3 使用的工程。

## 🆓 Free 与 Pro
本插件分为 Free 和 Pro 两个版本：

|                                         | Free                                       | Pro                         |
| --------------------------------------- | ------------------------------------------ | --------------------------- |
| 价格与许可                              | 免费，MIT 开源                             | 付费（低价，带赞助性质）    |
| 全部运行时功能（物理、渲染、交互、生成器） | ✓                                          | ✓（内含完整的 Free）        |
| 配置向导、欢迎窗口                      | ✓                                          | ✓                           |
| Pro 编辑器工具（液体预设库、调试 / 调参窗口、批量加碰撞器、在 Scene 视图里画液体、不进 Play 预览液体，见 [Pro 使用指南](./README_Pro.md)） | —                          | ✓                           |
| 获取方式                                | GitHub（UPM / Releases）、[Asset Store](https://assetstore.unity.com/packages/slug/441370) | [Asset Store](https://assetstore.unity.com/packages/slug/441550) |
| 支持的引擎版本                          | Unity 6、Unity 2022.3                      | Unity 6、Unity 2022.3       |

- **Free 包含全部运行时功能**，只用 Free 就能在游戏里完整使用流体效果；Pro 是付费的编辑器工具与工作流层，用来提高制作效率，也是对本项目的支持。Pro 的用法见 [Pro 使用指南](./README_Pro.md)。
- **商店链接**：[Liquid 2D Simulation（Free）](https://assetstore.unity.com/packages/slug/441370)、[Liquid 2D Simulation Pro](https://assetstore.unity.com/packages/slug/441550)。
- Pro 的包**内含完整的 Free**，直接导入即可，不需要另装 Free。

> [!IMPORTANT]
> **已用 Git URL（UPM）安装了 Free 的项目再导入 Pro 时**，请在导入窗口中**取消勾选** `Plugins/Liquid2DSimulation` 目录，只导入 Pro 自己的目录；否则项目里会出现两个同名程序集 `Liquid2DSimulation`，无法编译。Pro 按程序集名称引用 Free，所以继续使用 Git URL 安装的 Free 也能正常编译。

## 🌱 快速开始
按你喜欢的方式安装插件，然后你可以直接查看演示场景学习如何使用此系统。  
或者，按以下步骤一步步操作。
### 1.安装插件
#### 使用 UPM
**Unity 6（main 主分支）：**
```
https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation
```

**Unity 2022.3（2022.3 分支）：**
```
https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation#2022.3
```

通过 UPM 安装插件到你的项目。如果你需要演示场景，使用下面的方式导入。

> [!TIP]
> **该用哪个链接？** 插件是**单源设计**，两个链接装到的插件代码和演示场景相同。Unity 6 和 Unity 2022.3 都可以直接用主分支链接；`#2022.3` 链接只是固定到 2022.3 分支。
1. 打开 `Window -> Package Manager`。  
![](Documents/qs_1_1.png)

2. 点击左上角的 `+` 号，选择 `Install package from git URL...`。  
![](Documents/qs_1_2.png)

3. 粘贴上面的 URL，点击 `Install` 按钮。  
![](Documents/qs_1_3.png)

4. 等待安装完成后，你会在 `Packages` 里看到 `Liquid2DSimulation` 包。你可以导入 Samples 文件夹来查看演示场景。  
![](Documents/qs_1_4.png)

5. 导入 Samples 文件夹后，你可以在 `Assets/Samples/Liquid 2D Simulation/./Samples` 目录下看到演示场景。  
![](Documents/qs_1_5.png)

#### 下载安装包
使用安装包将插件安装到你的项目中。  
在 [Releases](https://github.com/blurfeng/unity-water-liquid-2d-simulation/releases) 页面下载最新的安装包。  
然后将包导入到你的项目中。

> [!TIP]
> 插件包含了 Samples 文件夹，里面有演示场景。你可以直接从这里开始学习如何使用此系统。  
> 或者按下面的步骤一步步操作来将流体粒子系统添加到你的场景中。  
![](Documents/qs_2_1.png)

> [!TIP]
> 首次导入后会自动弹出**欢迎窗口**（之后也可以从 `Tools → Liquid 2D Simulation → Welcome` 打开），可以在里面打开演示场景和配置向导。

> [!IMPORTANT]
> 导入过演示场景后想删除它们时，请**先从 URP 资产的 Renderer List 里移除** `Liquid2DRenderer2D` / `Liquid2DUniversalRenderer`（打开演示场景时会自动加进去），再删除文件，否则列表里会留下缺失项。

### 2.添加 Renderer Feature
演示场景中已经添加好了 Renderer Feature。  
如果你想在自己的场景中使用此系统，推荐使用**配置向导**：打开 `Tools → Liquid 2D Simulation → Setup Wizard`，点「全部修复」，再按向导列出的相机逐个点「修复」（全部修复不改相机，以免动到故意使用别的 Renderer 的相机）。向导会检查 URP 资产与渲染器（2D Renderer 或 Universal Renderer）、添加 `Liquid2DFeature`、创建并分配渲染层（`LiquidObstructor` 阻挡层 / `LiquidOccluder` 遮挡层）、给相机指定 Renderer、检查 Volume，并核对打开场景里的生成器所用的 `NameTag` 在各质量等级的 Renderer 上都有对应的 Feature；改写设置前会先列出要修改的内容并请你确认。  
你也可以手动在当前的 Renderer 2D Data 或 Universal Renderer Data 中添加 Liquid2D Feature。  
![](Documents/rf_1.png)

### 3.创建流体粒子描述符
流体粒子通过 `Liquid2DParticleDescriptor`（`ScriptableObject`）来定义。  
在 `Project` 窗口中右键，选择 `Create -> Liquid2D -> Particle Descriptor` 创建一个描述符资产。  
![](Documents/lp_1.png)

你需要配置描述符的参数来定义流体粒子的外观与行为：
- `Radius`：粒子物理半径（世界单位），影响碰撞、接触混色、浮力和画面大小。不影响粒子的疏密：间距由 `Liquid2DPhysicsConfig` 的 `Target Density` 和材质的 `TargetDensityScale` 决定，邻居范围由 `Smoothing Radius` 决定。
- `RenderScale`：渲染倍率，绘制的可视大小 = `Radius × 2 × RenderScale`，通常远大于物理半径以获得 metaball 融合效果。
- `RenderSettings`：渲染设置，包括 `Sprite` 贴图、`Material` 材质、`Color` 颜色（支持 HDR）、`ColorMode` 颜色模式（固定色 / 梯度色，见 [Color Mode 颜色模式](#color-mode-颜色模式simple--gradient)）、`NameTag` 名称标签。
- `Material`：物理材质，定义粘性、表面张力、摩擦、反弹、重力缩放、浮力密度等（见 [Material 物理材质](#material-物理材质)）。
- `MixSettings`：混色设置（见 [Mix Colors 混合颜色](#mix-colors-混合颜色)）。

在插件的 `./Liquid2DSimulation/Resources/Materials/` 和 `./Liquid2DSimulation/Resources/Textures/` 目录下提供了材质和纹理，你可以直接使用。

### 4.创建粒子生成器
粒子生成器负责在运行时将描述符喷射成流体粒子。  
在场景中创建一个空物体，添加 `Liquid 2D/Gameplay/Liquid 2D Spawner` 组件（即 `Liquid2DSpawner`）。  
你也可以直接使用插件 `./Liquid2DSimulation/Resources/Prefabs/` 目录下的 `Liquid2DSpawner` 预制体（通过 UPM 安装时位于 `Packages/Liquid 2D Simulation/Resources/Prefabs/`），建议从它创建变体再修改参数。  
![](Documents/ls_1.png)

在 `Liquid2DSpawner` 的 `Liquid Particles` 列表中添加一个或多个 `Liquid2DParticleConfig`，每项引用一个**描述符**，并可设置**权重**与**生命周期**。生成时会按权重随机选择一个描述符。  
详见 [粒子生成器设置指南](#-粒子生成器设置指南)。

> [!TIP]
> 到这里为止，流体粒子系统已经可以工作了。  
> 但你通常还需要：用 [Liquid2DCollider 碰撞器](#liquid2dcollider-碰撞器) 阻挡流体流动，并设置渲染的阻挡 / 遮挡层让流体被场景物体正确地遮挡。

## 🌊 Renderer Feature 设置指南
`Liquid2DFeature` Renderer Feature 用于渲染流体粒子，并最终实现流体效果。  
以下主要讲解重要的特性或参数，更详细的参数可以直接查看 Inspector 面板的 Tooltip。

> [!NOTE]
> `Liquid2DFeature` 不为相机堆叠里的 **Overlay 相机**、预览相机（Inspector 预览）和反射探针相机绘制液体。使用相机堆叠时，请把 Feature 放在 **Base 相机**的 Renderer 上。

### 配置 Rendering Layer
在 Liquid Feature 中使用了 Rendering Layer 来区分指定可以阻挡或遮挡流体粒子的物体。

> [!NOTE]
> **不同引擎版本的 Rendering Layer 配置入口不同，但使用方式完全一致：**
> - `Unity 6`：在 `Project Settings → Tags and Layers` 的 `Rendering Layers` 中添加 / 命名渲染层。
> - `Unity 2022.3`：在 `Project Settings → Graphics → URP Global Settings` 的 `Rendering Layers (3D)` 列表中添加 / 命名渲染层。
>
> 下文步骤以 Unity 6 为例；2022.3 用户请把「添加渲染层」替换到上述位置，其余操作完全相同。

#### 添加阻挡层 Rendering Layer
1. 打开 `Edit -> Project Settings -> Tags and Layers`。
2. 在 `Rendering Layers` 中添加一个新的层，比如 `LiquidObstructor`。
![](Documents/rl_4.png)
3. 在你的阻挡物的 Sprite Renderer 组件中，找到 `Additional Settings -> Rendering Layer Mask`，并选择你刚刚创建的 `LiquidObstructor` 层。
4. 在 Liquid2DRenderer2D 的 Liquid2DFeature 上，找到 `Obstructor Rendering Layer Mask`，并选择你刚刚创建的 `LiquidObstructor` 层。

> [!TIP]
> 在 GitHub 的项目中，我配置好了正确的 Rendering Layer Mask。  
> 但你将插件导入你的项目时，项目中并不存在这些 Rendering Layer。  
> 但是在演示场景中，你会发现阻挡物很好地阻挡了流体粒子。这是因为原本已经配置了正确的 Rendering Layer Mask。  
> 因为引擎的缓存和机制，它们依旧能够正常工作。但是在你的项目中，这些 Rendering Layer 实际上并不存在。  
> 在演示场景的 Liquid2DRenderer2D 的 Liquid2DFeature 上，Obstructor Rendering Layer Mask 配置显示为 `Unnamed Layer 1`。  
> **解决方法**：运行配置向导（`Tools → Liquid 2D Simulation → Setup Wizard`），它会在第一个空位创建 `LiquidObstructor` / `LiquidOccluder` 渲染层（2D 模板的工程是第 1 / 2 层，与演示场景一样；URP 3D 模板的第 1～7 层被 Light Layer 占用，会落在第 8 / 9 层，打开演示场景时会按层名自动改写掩码）并分配给 Feature，上面的手动步骤也可以由它一键完成。  

> [!IMPORTANT]
> 这里的 Rendering Layer 只影响**渲染层面的遮挡顺序**（流体画在物体前面还是后面），**并不会真正阻挡流体的流动**。  
> 真正在物理上阻挡流体流动，是靠 [Liquid2DCollider 碰撞器](#liquid2dcollider-碰撞器)。两者通常需要配合使用：用碰撞器挡住流体，用 Rendering Layer 让物体正确地遮挡或被流体覆盖。

#### 阻挡
`阻挡`指的是在渲染上可以挡住流体粒子的物体，比如挡板、管道、容器、地形等。  
你需要在 `Renderer Feature` 的 `ObstructorRenderingLayerMask` 中配置用于阻挡的层级。  
![](Documents/rl_5.png)

然后在场景中所有需要阻挡流体粒子的物体的 `Sprite Renderer` 组件的 `Additional Settings` 中配置 `Rendering Layer Mask`。  
![](Documents/rl_3.png)

否则，你会发现流体粒子会覆盖在这些对象的上面。  
![](Documents/rl_1.png)

因为流体粒子的渲染顺序是 `RenderPassEvent.AfterRenderingTransparents`，在透明物体渲染之后。  
所以如果你没有正确配置阻挡层，流体粒子会渲染在不透明和透明物体的上面。

#### 遮挡
`遮挡`指的是可以覆盖在流体粒子上面，但不会阻挡流体粒子流动的物体，比如玻璃瓶的正面、地形的正面等。  
遮挡的配置流程和阻挡类似。  
你需要在 `Renderer Feature` 的 `OccluderRenderingLayerMask` 中配置用于遮挡的层级。  
然后在场景中所有需要遮挡流体粒子的物体的 `Sprite Renderer` 组件的 `Additional Settings` 中配置 `Rendering Layer Mask`。  
但遮挡的物体不会阻挡流体粒子流动（通过物理设置），覆盖在流体粒子之上。  
![](Documents/occ_1.gif)

### 用 Volume 在运行时修改
在 Volume Profile 里添加 `Liquid2DVolume`，可以在运行时按 `NameTag` 覆盖对应 Feature 的渲染设置（`NameTag` 必须与 Feature 上的一致）。
- 启用的条目会覆盖该 Feature 的整套渲染设置；唯一例外是阻挡 / 遮挡掩码设为 Nothing 时沿用 Feature 的掩码。要在 Volume 里关掉阻挡或遮挡，请选一个没有物体使用的渲染层。
- 多个 Volume 的条目按 `NameTag` 合并：同一标签以优先级高的为准（不做过渡），没启用的条目和 `Is Active` 关闭的组件里的条目会被忽略；但优先级更高的组件关闭 `Is Active` 会关掉全部覆盖。
- ⚠ Unity 6 的**默认 Volume Profile**（Graphics 设置里的和 URP 资产上的）里写的 Liquid2D 条目**不会生效**，请放在场景里的 Volume 上。

### Opacity 不透明度
通过设置 `Opacity Mode` 和 `Opacity Value` 参数，你可以控制流体的整体不透明度。  
Default 模式不会改变粒子本身的透明度。模糊后看起来内部颜色更加不透明，边缘会更加透明。  
Multiply 模式会将不透明度和粒子本身的透明度相乘。  
Replace 模式会将不透明度直接应用到粒子上。这也会覆盖粒子本身的透明度以及模糊后的透明度。  

### Blur 模糊
模糊效果可以让粒子间的融合更自然。  
模糊开启时粒子直接按模糊分辨率绘制（`Blur → Scale Factor`），所以**关掉模糊（`Iterations` 为 0）并不会更快**：粒子会按全分辨率绘制，在手机上反而更慢。  
模糊的迭代次数和偏移量决定模糊的强度。更多的迭代次数和较小的偏移量可以获得更好的模糊效果。  
由于使用模糊的方式而不是 SDF 方式，所以粒子数量不会对性能产生影响。  
![](Documents/blur_1.gif)
#### 关于模糊和背景
因为模糊的原理是对像素进行采样并混合，所以背景的颜色会影响模糊的效果，最终让流体的边缘看起来接近背景颜色。  
![](Documents/blur_2.png)

可以通过算法减弱这种情况但无法完全消除。因此，提供了 `blurBgColor` 和 `blurBgColorIntensity` 参数来调节边缘的颜色。  
建议使用和粒子整体接近的颜色作为边缘颜色，强度设置为0.5-0.8之间，这样能获得更自然的效果。  
你也可以打开 `ignoreBgColor` 参数来忽略背景颜色的影响（实际上无法完全忽略背景颜色），这会增加一些性能开销。  

### Distort 扭曲
通过扭曲效果模拟流体的折射。如果流体是透明的，可以看到背后的画面被扭曲的效果。  
如果流体是不透明的，可以关闭此效果提升性能。**低端手机优先关掉扭曲**：Galaxy A05s 上每帧约省 10 ms。  
![](Documents/distort_1.gif)

### Edge 边缘
通过 `Edge Intensity` 和 `Edge Color` 参数，你可以控制流体边缘的颜色和宽度。  
这能够强调流体的边缘，使其更明显，模拟菲涅尔的边缘效果，或者制作发光的边缘。  
![](Documents/edge_1.gif)

### Pixel 像素化
通过开启像素化效果，你可以让流体粒子呈现像素化的效果。  
这可以使流体适用于像素风格的游戏。  
![](Documents/pixel_1.gif)
#### PixelBg 像素化背景
像素化背景可以让流体覆盖的区域也呈现像素化效果，使风格更统一。

### Lighting 光照
勾选 `Lighting → Enable` 后，液体会受场景光照影响，在暗场景里不再"发光"。默认关闭，关闭时外观与以前相同；也可以通过 Volume 覆盖。
光照只作用在**液体本色（含梯度颜色、泡沫）与边缘色**上；扭曲后的背景、阻挡物和遮挡物不会被再照一次。演示场景 `7 Lighting` 里，水沿倾斜隔断组成的之字形通道来回流下，依次经过四盏不同颜色的灯，被染上各自的颜色；底部是一池自发光的岩浆（岩浆用的是另一个不开光照的 Feature）。
- **2D Renderer**（Unity 6）：受 `Light2D` 影响（含 Freeform、Sprite 光与阴影），使用的是**最上层 sorting layer** 的光照。液体所在的 sorting layer 不是最上层、且两层的灯不同时，液体取的是最上层的光照。
- **2D Renderer**（Unity 2022.3）：**不支持**，开关无效果，液体保持不受光。
- **Universal Renderer**（两个版本都支持）：液体当作 z=0 的平面、法线朝向相机，计算主光源与附加光源（Forward 与 Forward+ 都支持）的漫反射，再加环境光；不接收阴影，没有高光。场景里没有光源时只剩环境光，环境光很暗时液体也会很暗，与 3D 物体一致。

### 使用 Universal Renderer
插件同时支持 URP 的 2D Renderer 与 Universal Renderer（URP 3D 模板的默认渲染器）。用法相同：把 `Liquid2DFeature` 加到 Universal Renderer Data 上，或直接运行配置向导。与 2D Renderer 的区别：
- **渲染层位置**：URP 3D 模板的第 1～7 层被 Light Layer 占用，配置向导会把流体用的两个渲染层建在第一个空位（通常是第 8 / 9 层）。演示场景按层名 `LiquidObstructor` / `LiquidOccluder` 查出实际位号并改写掩码，所以要先运行一次配置向导再打开演示场景。
- **演示场景**：打开演示场景时会按工程默认渲染器的类型，给相机选用 `Liquid2DRenderer2D` 或 `Liquid2DUniversalRenderer`。演示场景不依赖 `com.unity.2d.sprite` 包。
- **颜色**：3D 模板默认开启 HDR 与后处理（Tonemapping、Bloom 等），流体在后处理之前绘制，颜色会受它们影响，与 2D 模板下相比可能偏亮或偏灰。需要一致时请调整后处理或流体颜色。
- **光照**：`Light2D` 只在 2D Renderer 下有效；Universal Renderer 下请用 3D 光源（见 [Lighting 光照](#lighting-光照)）。
- 阻挡物、遮挡物的配置与 2D Renderer 相同，都用 Rendering Layer Mask。


## 💧 流体粒子设置指南
`Liquid2DParticleDescriptor` 描述符定义了一类流体粒子的全部属性，是组成流体的基本单元。  
以下主要讲解重要的特性或参数，更详细的参数可以直接查看 Inspector 面板的 Tooltip。

### Sprite 贴图
为流体粒子配置合适的 Sprite 非常重要，它决定了流体粒子的融合效果，最终决定流体整体的视觉效果。  
贴图的重点在于对透明度的设计。推荐使用类似 SDF 效果的贴图，中心透明度高，边缘透明度低。  
如果你想要更柔和的边缘，可以使用高斯模糊处理贴图。如果你想要更锐利的边缘，可以使用硬边的贴图。  
图片可以是单独一张、`Sprite Mode` 为 `Multiple` 的大图里的一格，也可以放在 Sprite Atlas 里。放进图集时，请关掉图集的 `Allow Rotation` 和 `Tight Packing`（新建的图集默认都开着），否则粒子里可能混进旁边的图，或方向不对，控制台会警告一次。
#### 粒子材质
描述符的 `Material` 必须填，但只在 **CPU 模式**下使用；GPU 模式用插件自己的 Shader，不看这个材质，在它上面改的效果不会出现。  
新建材质并选插件的 `Custom/URP/2D/Liquid2DParticle` 时，不用管 `Enable GPU Instancing`；只有从 AssetBundle 或 Addressables 加载的材质仍要勾选它。自己写的 Shader 要支持 GPU Instancing，材质上也要勾选它。该勾没勾的，打包后画不出液体，编辑器里看不出来；用大图或图集里的图片时，还要照 `Liquid2DParticle.shader` 那样用 `_SpriteUV`、`_SpriteUVClamp` 和 `_SpriteQuad` 取图。
#### 贴图透明度
粒子间透明度的叠加和裁剪是实现粒子融合的关键。  
与模糊效果相配合，可以实现更自然的流体效果。如果贴图本身的融合已经很好，也可以关闭模糊，但这不会提升性能（见 [Blur 模糊](#blur-模糊)）。  
需要注意的是，粒子贴图并不在乎透明范围是否超出了贴图的边界，超出反而能让粒子更早地融合。  
假设你使用一个圆形的贴图，贴图的边界是透明的，那么粒子在接触时会有一段距离才开始融合。  
但假设贴图边界是 0.6 的透明度，那么粒子在接触时就会开始融合。  
![](Documents/sp_1.png)

### 粒子尺寸与渲染
在纯数据模型中，流体粒子**不再使用 Unity 碰撞器**。粒子的尺寸由描述符上的两个参数决定：
- `Radius`：**物理半径**（世界单位）。影响碰撞、接触混色、浮力和画面大小。不影响粒子的疏密：间距由 `Liquid2DPhysicsConfig` 的 `Target Density` 和材质的 `TargetDensityScale` 决定，邻居范围由 `Smoothing Radius` 决定。
- `RenderScale`：**渲染倍率**。绘制的可视直径 = `Radius × 2 × RenderScale`。

通常 `RenderScale` 会设置得远大于物理半径（默认 4），让相邻粒子的贴图大幅重叠，从而获得平滑的 metaball 融合效果。  
如果可视尺寸太小，你会看到粒子间的缝隙；太大则流体会显得过于「黏糊」。配合 Sprite 贴图的透明度设计来调整融合手感。  
![](Documents/co_1.png)

### Material 物理材质
描述符上的 `Material`（`Liquid2DParticleMaterial`）定义了这一类粒子的物理表现。通过差异化参数，可以模拟水、熔岩、泡沫、沙等不同介质。  
重点参数（更多细节见 Inspector 的 Tooltip）：
- `Mass`：质量。影响受力响应与喷射初速（初速 = 冲量 / 质量）。
- `Viscosity`：粘性。越大越粘稠、流动越缓。水低，熔岩高。
- `Cohesion`：内聚力 / 表面张力。越大越易结团、成液滴。泡沫高，沙为 0。
- `Friction`：摩擦。与碰撞体接触时的切向阻尼，沙用较高值堆出休止角。
- `Restitution`：反弹系数。与碰撞体碰撞时的法向反弹强度。
- `GravityScale`：重力缩放。1 = 正常下落，0 = 悬浮，**负值 = 上浮**（适合泡沫）。
- `Density`：流体质量密度，**专用于阿基米德浮力对比**（物体密度小于此值则漂浮）。与堆积密度相互独立。
- `TargetDensityScale` / `NearPressureMultiplierScale`：分别缩放全局的目标密度与近压力，用于微调单类粒子的堆积松紧与短距离斥力。

材质内置了 **Water（水）/ Lava（熔岩）/ Foam（泡沫）/ Sand（沙）** 几种预设：在描述符 Inspector 的「材质预设」（`Material Preset`）下拉里选一个，会覆盖 `Material` 的全部字段（可撤销），再按需微调。水低粘低张力；熔岩高粘高质量高密度；泡沫高张力、低重力；沙高摩擦、零张力。  
![](Documents/pm_1.png)

### Color Mode 颜色模式（Simple / Gradient）
描述符 `RenderSettings` 上的 `Color Mode` 决定每个粒子写入流体纹理的**基础色从哪里来**，有两种模式：
- **Simple（简单，默认）**：使用单一的 `Color`（支持 HDR），并叠加运行时的 [Mix Colors 混合颜色](#mix-colors-混合颜色)。这是原有行为。
- **Gradient（梯度）**：按每个粒子的**物理标量**（速度 / 密度 / 冲击）实时采样一条 HDR 渐变来上色，用于表现流动感、泡沫、浪尖半透等动态色彩。此模式下**不使用** `Color`，也**不参与运行时混色**（颜色每帧按物理量重算）。  

![](Documents/cm_1.png)

> [!NOTE]
> 颜色模式是**逐粒子、逐类描述符**的设置，与 Renderer Feature 的 [Opacity 不透明度](#opacity-不透明度) 是两层：这里决定粒子**自身**的颜色，Feature 再对整片流体做统一的后处理。

#### 梯度来源（Gradient Source）
Gradient 模式下，`Gradient Source` 决定用哪个物理标量 `t`（0→1）去采样渐变的左端到右端。5 种来源覆盖了「流动感」与「泡沫」两大类需求：

| 来源 | 标量 `t` 的含义 | 典型用途 |
| --- | --- | --- |
| **Speed** | 速度大小归一化（`Speed Min~Max`） | 流动越快颜色越偏渐变右端，表现流速 / 冲击感 |
| **Density** | 当前密度亏空（静态，只看当前密度） | 表面**恒有一层**（如奶泡表面的白），内部→左端 |
| **DensityWithImpact** | 密度门 × 冲击（密度上升率） | 只在**表面附近被快速压实处**起泡（海浪拍击的白沫），可持久后消退 |
| **DensityWithSpeed** | 密度门 × 速度（旧 FoamWithSpeed） | 表面附近**运动越快越起泡**，可持久后消退 |
| **Impact** | 纯冲击（无密度门） | **任意位置**（含流体内部）发生快速压实即整体发白 |

其中 `Density`（静态）适合「一直存在的表面色」；`DensityWithImpact` / `DensityWithSpeed` / `Impact` 是**动态泡沫**，「生成→按持久度累加消退」，能表现「卷入空气后逐渐逃逸」的过程。

#### 主要参数
- **`Color Gradient`**：HDR 颜色渐变，按 `t` 从左(0)到右(1)采样。渐变自身的 **alpha** 用作距离场覆盖度（决定流体形状）。编辑器已为其补充了 HDR 渐变原生缺失的**右键复制 / 粘贴**功能。
- **`Gradient Opacity`**：**独立透明度曲线**（默认恒为 1，零开销）。按与颜色相同的 `t` 采样，只影响**最终渲染透明度**、不改变流体形状（与渐变 alpha 解耦）。可用于「海浪浪尖半透、水体下部不透」等按标量动态变化的透明度。  
  ![](Documents/cm_1.gif)
- **`Speed Min` / `Speed Max`**：`Speed` 与 `DensityWithSpeed` 模式的速度归一化上下限（世界单位/秒）。
- **`Foam Start` / `Foam End`**：`Density` 系三种模式的密度区域门。⚠ `Foam Start` 要卡在你的**内部 / 水底密度比略下方**（水底常≈1.0，取 0.95~1.0）才能排除内部；`Foam End` 低于表面密度（常≈0.9，取 0.8~0.9）。可先用 `Density` 模式配一条渐变观察密度分布来定位。
- **`Impact Strength`**：`DensityWithImpact` / `Impact` 的冲击灵敏度，越大越容易起泡（典型 8~60）。
- **`Impact Rise Min`**：冲击死区，扣除一个上升率下限以排除「变化很小」的轻微扰动伪冲击（避免看起来像冲击波的伪发白）。
- **`Foam Persistence`**：泡沫持久度（秒，时间常数）。生成后即使不再产生也按此时长逐渐消退：海浪白沫≈0.4~1.2、奶泡 / 洗涤泡≈3~8、啤酒顶泡≈8~20；0=不持久。仅 3 种动态来源使用。
- **`Foam Persistence Curve`**：按**表面度**重映射持久度的曲线（乘数，默认恒 1）。X=表面度（0 水底 / 1 水面），Y=乘在 `Foam Persistence` 上的倍率。用于「**水面泡沫持久、水底泡沫快速消散**」——左端给小值、右端给大值。
- **`Gradient Smoothing`**：渐变时间平滑（逐流体独立，默认 0.93）。对渲染用的密度与速度按帧做 EMA 平滑，消除 SPH 逐帧抖动引起的颜色闪烁；越大越平滑但响应越慢。不影响物理。

> [!TIP]
> 上述所有 Gradient 参数都**只影响颜色 / 透明度的可视化，不改变物理**。`Gradient Opacity` 与 `Foam Persistence Curve` 在恒为 1（默认）时整条链路零开销，不会拖慢现有资产。

#### 效果示例
- **Speed**：随流速变色，强化流动感。  
  ![](Documents/cm_2.gif)
- **Density**：表面恒有一层泡沫 / 白边（如奶泡）。  
  ![](Documents/cm_3.gif)
- **DensityWithImpact / Impact**：拍击 / 冲击处起泡，静止后按持久度消退（海浪白沫）。  
  ![](Documents/cm_4.gif)
- **DensityWithSpeed**： 运动越快越起泡，静止后按持久度消退（海浪白沫）。  
  ![](Documents/cm_5.gif)

### Mix Colors 混合颜色
> [!NOTE]
> 运行时混色**仅在 `Color Mode = Simple` 时生效**。`Gradient` 模式下颜色每帧按物理量重算，不参与混色。

通过启用描述符 `MixSettings` 中的 `Mix Colors`，你可以让不同颜色的流体粒子间的颜色进行混合。  
两个粒子都需要开启 `Mix Colors`，才会在相遇时混合，并改变自身的颜色。只要还挨着，静止时也会继续混。  
![](Documents/mc_1.gif)

根据配置，你可以控制混合的速度等行为：
- `MixColorsSpeed`：混合速度（0 = 不混合，1 = 瞬间混合）。
- `MixColorsWithMovement`：是否根据粒子运动加速混色（运动越快混色越快）。

![](Documents/mc_2.png)

> 混色由**求解器内部的邻居查询**完成（即复用 SPH 已经构建的空间结构在相邻粒子间混色），**不再依赖 Unity 物理引擎的接触回调**，因此也不需要再开启 `Reuse Collision Callbacks`。  
> 混色使用的色彩算法由 `Liquid2DPhysicsConfig` 的 `ColorMixMode` 全局控制，支持三种：
> - `Oklab`（默认）：感知均匀色彩空间混合，颜色过渡自然。
> - `Ryb`：RYB 颜料色轮混合（蓝 + 黄 = 绿），模拟真实颜料。
> - `LinearRgb`：线性 RGB 算术平均（蓝 + 黄 = 灰）。

## 🧱 场景碰撞与阻挡
新系统使用**自研的碰撞器**让场景物体阻挡流体流动，取代了原来的 Unity `Collider2D`。物体上已经有 `Collider2D` 的，加一个组件就能直接拿来用，见 [直接使用 Unity 的碰撞器](#直接使用-unity-的碰撞器)。

### Liquid2DCollider 碰撞器
在挡板、管道、容器、地形等需要阻挡流体的物体上，添加对应的碰撞器组件即可（菜单 `Liquid 2D/Colliders/...`）：
- `Liquid2DBoxCollider`：矩形盒（支持旋转 OBB），字段 `size`。
- `Liquid2DCircleCollider`：圆形，字段 `radius`。
- `Liquid2DCapsuleCollider`：胶囊，字段 `length`、`radius`。
- `Liquid2DPolygonCollider`：多边形，字段 `points`、`closed`。`closed = true` 为实心凸多边形；`closed = false` 为双面薄壁折线，适合复杂地形。

碰撞器尺寸会受物体的缩放影响，移动 / 旋转物体时碰撞器会跟随。  
此外还提供了 `Liquid2DEdgeCollider` / `Liquid2DCustomCollider` / `Liquid2DMeshCollider` 等，可桥接 Unity 的 `EdgeCollider2D` / `CustomCollider2D` 等已有碰撞器形状。  
![](Documents/collider_1.png)

> [!TIP]
> 每个碰撞器都有一个可选的 `nameTag` 列表：留空时作用于**全部**粒子；填写后**只阻挡命中列表中任一标签的粒子组**（可配置多个标签，命中其一即生效）。  
> 这让你可以做出「某些流体能穿过某些物体」之类的效果。  
> 注：受 `int` 位掩码所限，全局不同 `nameTag` 数量上限为 32（空标签也算一个），超出的标签会被忽略并打印一次警告。

### 直接使用 Unity 的碰撞器
物体上已经有 Unity 的 `Collider2D` 时，不用再配一遍形状：在**同一个物体**上添加 `Liquid2DUnityCollider`（菜单 `Liquid 2D/Colliders/Liquid 2D Unity Collider`），流体就会贴着 Unity 的轮廓流动。
- Box、Circle、Capsule、Polygon、Edge、Composite、Tilemap、Custom 八种都支持。物体上有几个就用几个，`Offset`、缩放和 `Edge Radius` 都算在内。
- 运行时改了形状（改尺寸、`Tilemap.SetTile`、换图片）会自动跟上，不用手动刷新。
- 触发器、禁用的碰撞器、`Rigidbody2D` 没有勾选 `Simulated` 的碰撞器不挡流体；不读子物体。
- 不看 Unity 的 Layer 碰撞矩阵和 Effector（如单向平台）。要让某种流体穿过去，用碰撞器的 `nameTag` 列表。
- 物体上没有 `Collider2D` 时，改用 `SpriteRenderer` 图片的物理形状（Sprite Editor 里的 `Custom Physics Shape`），支持 `Flip`、`Sliced` 和 `Tiled`。图片隐藏时也照样挡，不想挡就关掉本组件。

> [!TIP]
> Tilemap 请配合 `CompositeCollider2D` 使用：
> 1. 加上 `CompositeCollider2D`，把 `Geometry Type` 改成 `Polygons`；一起自动加上的 `Rigidbody2D` 改成 `Static`，否则地形会掉下去。
> 2. 让 `TilemapCollider2D` 并进去：Unity 6 把 `Composite Operation` 设为 `Merge`，2022.3 勾选 `Used By Composite`。
> 3. 把 `Liquid2DUnityCollider` 加在 `CompositeCollider2D` 所在的物体上。
>
> 默认的 `Outlines` 只有一圈没有厚度的边，里面是空的，很快的流体可能穿过去。不加 `CompositeCollider2D` 也能用，但格子多时每改一格都会卡顿，瓦片的形状互相重叠时流体可能陷在里面。

### 碰撞器交互模式（Push 推离 / Submerge 淹没）
每个碰撞器都可以通过 `Collider Mode` 字段在两种交互模式之间切换，决定流体粒子与它相遇时的行为：
- **Push（推离，默认）**：碰撞器持续把流体粒子推出体外，粒子**无法穿透**。适合挡板、管道、流体容器、地形等需要严格阻挡流体的物体，也是原有的默认行为。
- **Submerge（淹没）**：流体粒子可以**穿过**碰撞器内部，碰撞器静止时流体会自然「覆盖」在它之上；碰撞器运动时会按速度排开周围流体、产生水花与波纹，同时**保留双向耦合**（碰撞器仍受流体阻力与浮力）。视觉上表现为流体「淹没 / 覆盖」碰撞器，适合做漂浮、沉入水中的杂物，得到更自然的入水观感。  
![](Documents/collider_mode_1.gif)

Submerge 模式下额外提供了一组专属参数，用来微调它与流体的互动（仅在该模式生效）：
- `Submerge Coupling`：位移耦合强度（0~1，默认 0.25）。碰撞器运动时把它覆盖的流体推向**自身速度的反方向**，让水绕过物体回流，完成「物体与水的位置交换」（上浮时前方水向下 / 外避让、后方水回填）。随碰撞器速度从 0 渐入，**静止时不扰动流体**。纯耗散、保证稳定，建议 0.15~0.4。
- `Submerge Splash Strength`：飞溅强度（默认 1，0 = 无飞溅）。碰撞器速度超过下方阈值后，沿速度反方向**非线性注入**额外速度产生喷溅（例如向下砸入水面时水往上溅）。仅在高速撞击的瞬间生效，不影响漂浮稳定。
- `Submerge Splash Threshold`：飞溅起始速度阈值（世界单位 / 秒，默认 4）。碰撞器速度超过此值才溅水花——应**高于**「力场扰动漂浮物」的速度、**低于**「自由下落砸水面」的速度。同时作为速度耦合渐入的参考速度。
- `Submerge Splash Range`：飞溅渐入速度区间（世界单位 / 秒，默认 6）。飞溅强度从 0 增至满所跨越的速度范围，越小越快达到最强飞溅。
- `Submerge Fluid Density Threshold`：施力流体密度阈值（相对静止密度的比例，默认 0.4，0 = 不过滤）。只对 SPH 密度高于此值的流体粒子施加位移 / 飞溅力——成片水体 / 水面密度高、正常受力；空中孤立的零散水滴密度低、不受力，避免物体在空中把靠近的水滴弹飞。自由水面约 0.5、孤立水滴约 0.1~0.2，取 0.35~0.45 可放过水面飞溅、挡住孤立水滴。

> [!TIP]
> Submerge 模式通常配合 [Liquid2DRigidbodyBridge 桥接组件](#liquid2drigidbodybridge-桥接组件) 一起使用，可以得到物体沉入 / 浮出水面、被水流冲走等更自然的双向交互效果。

## 🤝 两路耦合（流体 ↔ 刚体）
流体不仅能被场景物体阻挡，还能反过来推动场景中的 `Rigidbody2D`，实现冲走、漂浮等双向交互效果。

### Liquid2DRigidbodyBridge 桥接组件
在一个带有 `Rigidbody2D` 的物体上，挂上 `Liquid2DCollider`（任意形状）和 `Liquid2DRigidbodyBridge` 组件，这个碰撞器就会成为**动态碰撞器**，把流体施加的反作用力桥接到刚体上。  
![](Documents/coupling_1.gif)

主要参数：
- **冲走（相对速度阻力）**
  - `dragCoefficient`：阻力系数，越大越容易被流体冲走。流体静止时该力≈0，不会无端推动物体。
  - `applyTorque`：在接触质心处施力以产生力矩（使物体随流体翻滚）。
  - `maxSpeedChange`：单步速度变化上限，防止瞬间被加速过猛。
- **浮力（阿基米德原理）**
  - `useBuoyancy`：启用浮力。
  - `bodyVolume`：物体体积（2D 面积），为 0 时会自动根据子碰撞器形状计算。没有厚度的边（`EdgeCollider2D`、`Geometry Type` 为 `Outlines` 的 `CompositeCollider2D`）没有面积，也就没有浮力，请改用 `Polygons` 或在这里手填。
    - 物体上的多个碰撞器**互相重叠**时，自动计算的体积会偏大（按各块面积相加），请手填。
  - `fullSubmersionContacts`：视为「完全浸没」所需的接触粒子数。
  - `submergedLinearDrag` / `submergedAngularDrag`：浸没时的线性 / 角阻尼。

> [!TIP]
> 浮力只统计物体**下方**接触的流体粒子，避免顶部流体把轻质物体「顶飞」。  
> 物体密度（`Rigidbody2D` 的质量 / 体积）与流体材质的 `Density` 对比决定漂浮还是下沉。

## 🧲 力场
力场可以对范围内的流体粒子施加额外的力，用于制作吸引器、排斥器、漩涡、抽水口等效果。  
添加 `Liquid 2D/Physics/Force Fields/Liquid 2D Radial Force Field` 组件（`Liquid2DRadialForceField`），以物体位置为中心持续作用。  
![](Documents/forcefield_1.gif)

主要参数：
- `radius`：力场作用半径。
- `strength`：力场强度（> 0 吸引，< 0 排斥）。
- `swirlStrength`：切向旋流强度（> 0 顺时针，< 0 逆时针）。
- `velocityDamping`：范围内速度衰减系数。
- `gravityAttenuation`：力场内重力衰减（让粒子更容易被力场主导）。
- `falloff` / `forceMode`：力随距离的衰减指数与模式（`Falloff` / `Constant`）。
- `nameTag`：留空作用全部粒子，填写则只作用匹配的粒子组。

> [!TIP]
> 插件还提供了 `Liquid2DMouseInteractor`，它是力场的一个子类，可以用鼠标（左键吸、右键推）或触屏（单指吸、双指推，有触点时触屏优先）实时吸引 / 排斥流体，方便调试与互动。

## 💀 死亡区域与边界
用 `Liquid 2D/Gameplay/Liquid 2D Dead Zone` 组件（`Liquid2DDeadZone`）在场景中划定一块区域来**回收粒子**，取代旧的 Unity 物理触发器方案，避免流出屏幕的粒子无限堆积。  
主要参数：
- `shape`：区域形状（Box / Circle / Capsule / Polygon），配合 `size` / `radius` / `length` / `points`。
- `boundsMode`：`false` 销毁**进入**区域的粒子；`true` 销毁**离开**区域（区域外）的粒子，可当作活动边界使用。
- `nameTag`：只回收匹配标签的粒子组。

此外还提供了 `Liquid2DBounds` 碰撞器，可用作把流体限制在某个范围内的封闭边界。

## 📏 流体传感器
用 `Liquid 2D/Gameplay/Liquid 2D Sensor` 组件（`Liquid2DSensor`）量出一块区域里**有多少流体**，并在流体进来、流空、装到设定比例时触发事件，做倒水、接水、液位开关这类玩法。  
演示场景 `8 Sensor`：往杯子里倒水，倒满就亮灯、停水、拔掉塞子，流空后灭灯、塞上、重新倒水，全部用事件连出来，没有写脚本。

区域的形状和死亡区域一样设置（`shape` 配合 `size` / `radius` / `length` / `points`），跟着物体移动、旋转、缩放。请把它画成杯子的**里面**，宽和高最好是粒子直径的几倍到三十几倍：太小读不准；太大时零散的水滴会被算大，大水池请分成几个传感器。其余参数：
- `Name Tags`：只数这些标签的流体，可以填几个；留空则数全部。和碰撞器一样，全局最多 32 种标签。
- `Threshold`：设定比例。装满比例达到它时触发 `On Threshold Reached`。
- `Hysteresis`：回差。达到之后，要比设定比例再低这么多才触发 `On Threshold Lost`，水面晃动时事件不会来回触发。要小于 `Threshold`，否则流空才触发。
- `Events`：上面两个事件，加上 `On Liquid Entered`（空的区域里有了流体）和 `On Liquid Emptied`（一个粒子都不剩）。有摩擦的流体（熔岩、沙）可能有一些留在杯底，请改用 `On Threshold Lost`。

也可以在代码里读取和订阅：
```csharp
using Fs.Liquid2D;
using UnityEngine;

var sensor = GetComponent<Liquid2DSensor>();
float ratio = sensor.FillRatio;                       // 装满比例，0～1
int total = sensor.ParticleCount;                     // 区域里的粒子数
int water = sensor.GetParticleCount(waterDescriptor); // 其中某一种流体的粒子数，传入它的描述符
if (sensor.TryGetSurfaceHeight(out float y)) { }      // 液面的世界 Y 坐标，没有液面时返回 false
sensor.OnThresholdReached.AddListener(() => Debug.Log("满了"));
```

- 装满比例是流体盖住的面积占区域面积的比例，不是按粒子数算的；流体静止时误差一般在 5 个百分点以内。
- 液面高度的精度是区域高度的 1/32。溅起的水滴和倒下来的细流不算液面；水里有比区域一半还宽的物体时，液面可能报在物体下面。
- 两种求解模式都能用。CPU 模式当步就有结果；GPU 模式晚几帧（一般 1～3 帧），主线程不等 GPU，也不需要打开 `GpuReadbackToStore`。
- 禁用组件时各项归零，不触发事件；调用 `ClearAll` 或流体全部消失时，归零并触发事件。
- 选中物体时，Scene 视图里画出区域；Play 时还会画出液面，标出装满比例。

## ⛲ 粒子生成器设置指南
`Liquid2DSpawner` 粒子生成器用于生成流体粒子，类似一个水管或喷泉。要一次铺满一块区域，请用 `Liquid2DRegionSpawner`（菜单 `Liquid 2D/Gameplay/Liquid 2D Region Spawner`）；打开它的 `Refill Enabled` 会自动补充。  
以下主要讲解重要的特性或参数，更详细的参数可以直接查看 Inspector 面板的 Tooltip。

### 控制喷射
通过参数你可以控制喷射粒子的流量和力度：
- `flowRate` / `flowRateFactor`：流量（粒子 / 秒）及其调整系数。
- `ejectForce` / `ejectForceFactor` / `ejectForceRandomRange`：喷射力大小、系数与随机范围（倍数）。
- `nozzleWidth`：喷嘴宽度，批量生成时会在宽度内分层均匀分布。
- `sizeRandomRange`：粒子尺寸随机范围，乘在描述符的 `Radius` 上。两个值相同就是固定倍数，如 (2, 2) 固定放大 2 倍；(0, 0) 当作没设置，喷射力的范围也一样。

#### 生成粒子描述符列表
你可以在 `Liquid Particles` 中配置多个 `Liquid2DParticleConfig`，每项包含一个**描述符**、**权重**和可选的**生命周期**覆盖。每次生成粒子时会根据权重随机选择一个描述符。  
![](Documents/ls_2.png)

这允许你使用更多不同的粒子来模拟更复杂的流体，比如岩浆。它们通常是不均匀的红色、橙色和黄色的混合粒子。  
![](Documents/ls_3.gif)

关于岩浆的配置技巧，这里我将 `Cutoff` 设置为 0.14，这样流体会保留更多透明度低的部分。  
然后启用 `Distort` 效果。这样你会看到岩浆流体边缘接近透明的部分背景被折射扭曲，类似热气腾腾的效果。

### 摆动与路径移动
为了模拟移动的水管 / 喷泉，生成器支持喷口摆动和沿路径移动：
- `swingAngleRange` / `swingSpeed`：喷射方向的摆动角度范围与速度。
- `moveEnabled` / `moveMode`（`Once` / `Loop` / `PingPong`）/ `moveSpeed` / `waypoints`：让生成器沿一组路径点移动。

### 用 Timeline 控制喷射
工程里装了 Timeline 包（`com.unity.timeline`）就能用，没装也不影响其他功能。
1. 在 Timeline 窗口点 `+`，选 `Liquid 2D/Liquid 2D Spawner Track`，把生成器拖到轨道上。建议关掉生成器的 `Start On Awake`。
2. 在轨道上右键，加 `Liquid 2D Spawner Clip`。片段期间喷射，片段之外停，不等启动延迟。

- 片段的 `Factors` 里有 `Flow Rate Factor` 和 `Eject Force Factor`，片段期间代替生成器自己的同名系数，可以打关键帧。两个片段重叠时平滑过渡，不会重新开始喷；给片段加淡入淡出时，流量从 0 升起、降到 0。
- Timeline 停止、暂停或播完时（`Wrap Mode` 为 `Hold` 也一样）喷射停下，两个系数回到进入片段前的值。
- 生成器的 `Duration`、`Max Spawn Count` 照常起作用：自己停下后，这个片段内不再喷，进入下一个片段、`Loop` 的下一圈或暂停后继续时再开始。数量上限是累计的，要重新数请调 `ResetSpawnCount()`。
- 起止时刻的误差不超过一个物理步；帧率低于物理步频时，误差会到一帧。
- 几条轨道或几个 Director 绑定同一个生成器时，先进入片段的说了算，直到它的片段结束。
- 只在 Play 里喷，编辑模式下预览、拖时间轴不会喷，也不改场景。
- 要暂停请用 `director.Pause()`。把速度设成 0（`GetRootPlayable(0).SetSpeed(0)`）时 Timeline 仍算在播，会接着喷。上层 Timeline 以 `Hold` 停在末尾、而它播放的子 Timeline 还没播完时也一样；`Update Method` 为 `Manual` 时，不再调 `Evaluate()` 也一样。`Manual` 下要先调一次 `Play()` 才会喷。

不用 Timeline 时，脚本可以调 `StartSpawnImmediately()` 跳过启动延迟马上开始；它没有参数，也能在按钮等组件的事件里直接选。

## 💾 初始流体与快照

### 一进场景就有的流体
用 `Liquid 2D/Gameplay/Liquid 2D Initial Particles` 组件（`Liquid2DInitialParticles`）生成一份预先摆好的粒子资产（`Liquid2DParticleAsset`），任意形状都行。按生成那一刻物体的位置、旋转、翻转摆放。  
做资产最省事的办法：进 Play，让流体流到想要的样子，点组件 Inspector 上的 `把当前的流体存成资产…`；退出 Play 后把资产拖到 `Particles` 上，并关掉原来放出这些流体的喷射器，否则再进 Play 会叠成两份。也可以用脚本调 `Liquid2DParticleAsset.SetParticles` 写入，相邻粒子隔 `descriptor.Material.GetRestSpacing(Liquid2DSimulation.Params.TargetDensity)` 那么远，一开场就不会炸开（在 `Start` 或之后取，`Awake` 时 `Liquid2DPhysicsConfig` 可能还没应用）。

- 组件在 `Start` 里生成。切场景时还原快照，初始流体会被换掉，不会叠成两份。想自己控制时先禁用组件，再调 `Spawn()`；重复调用会先清掉上一次生成的。`Clear()` 只清掉它自己生成的。
- GPU 模式下，游戏暂停（`timeScale = 0`）时调 `Spawn()`，画面要等恢复后才变。暂停中要当场换掉流体，请用快照还原。
- 物体的缩放只拉开粒子间距，不改变粒子大小，一般保持 1。

### 快照：存档与重置关卡
`CaptureSnapshot` 拍下此刻的全部流体，`RestoreSnapshot` 随时还原，可以还原多次。位置、速度、颜色、大小、剩余寿命、泡沫都和拍的时候一样，画面当帧就换，不会闪。

```csharp
using System.IO;
using Fs.Liquid2D;
using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    [SerializeField] private Liquid2DParticleDescriptor[] _liquids; // 游戏里用到的全部描述符
    private Liquid2DParticleSnapshot _snapshot;
    private static string FilePath => Path.Combine(Application.persistentDataPath, "liquid.bytes");

    // 检查点：留在内存里。
    public void Save() => Liquid2DSimulation.Instance.CaptureSnapshot(s => { if (s != null) _snapshot = s; });
    public void Load() { if (_snapshot != null) Liquid2DSimulation.Instance.RestoreSnapshot(_snapshot); }

    // 存档：在回调里写文件，GPU 模式下方法返回时快照还没到。
    public void SaveToFile() => Liquid2DSimulation.Instance.CaptureSnapshot(s => { if (s != null) File.WriteAllBytes(FilePath, s.ToBytes()); });
    public void LoadFromFile() => Liquid2DSimulation.Instance.RestoreSnapshot(Liquid2DParticleSnapshot.FromBytes(File.ReadAllBytes(FilePath), _liquids));
}
```

- GPU 模式下快照晚几帧（一般 1～3 帧）才回调，内容仍是调用那一刻的，主线程不等 GPU。回调参数在读取失败时是 `null`。
- 在 `OnApplicationPause`、`OnApplicationQuit` 里存档时等不到下一帧，请传 `waitForGpu: true`，主线程会等 GPU 并当场回调（WebGPU 不能等）。之前还没回调的快照会先按顺序交完，所以写同一个文件时，最后留下的是最新的。
- 快照**只管流体**。刚体、喷射器、随机数和求解参数请自己存。开着 `Refill Enabled`（自动补充）的 `Liquid2DRegionSpawner` 在还原后会当自己的区域空了，重新补满，所以要还原快照的场景里不要开它。
- **切场景时读档**：在 `SceneManager.sceneLoaded` 里、`yield return SceneManager.LoadSceneAsync(…)` 之后，或者新场景脚本的 `Awake`、`Start` 里还原都行。读回来的流体不会被切场景的清空清掉，新场景的初始流体（`Liquid2DInitialParticles`、`Liquid2DRegionSpawner` 的 `Spawn On Start`）也不会再叠一份。`SceneManager.LoadScene` 下一帧才切场景，不要紧跟着它就还原，那样会被清掉。
- 还原出来的是新粒子，以前的句柄全部失效。
- 字节里只记描述符资产的名字：各种流体不要重名，存过档以后也不要改名。读档时缺了某种描述符，那种流体会跳过并打警告；数据损坏，或者是更新版本的插件存的，会抛出 `System.IO.InvalidDataException`。每个粒子占 60 字节，1 万个约 600 KB，需要的话自己再压缩。

## 👁 不进 Play 预览流体（编辑器脚本）
`Liquid2DEditorPreview` 在编辑模式里用打开的场景跑仿真，Scene 和 Game 视图里都看得到；Pro 的「预览液体」面板用的就是它。它只在编辑器里有，脚本请放在 `Editor` 文件夹里。场景不会被改动，停止后全部还原。

```csharp
using Fs.Liquid2D;
using UnityEditor;

public static class LiquidPreviewMenu
{
    private static double _last;

    [MenuItem("Tools/Toggle Liquid Preview")]
    private static void Toggle()
    {
        EditorApplication.update -= Tick;
        if (Liquid2DEditorPreview.IsRunning) { Liquid2DEditorPreview.Stop(); return; }
        if (!Liquid2DEditorPreview.Start()) return; // Play 模式和 Prefab Mode 中不能预览
        _last = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!Liquid2DEditorPreview.IsRunning) { EditorApplication.update -= Tick; return; } // 保存、切换场景、进 Play 时它会自己停
        double now = EditorApplication.timeSinceStartup;
        Liquid2DEditorPreview.Advance((float)(now - _last));
        _last = now;
    }
}
```


## 🚀 性能优化指南（物理）
以下措施可帮助你在不同规模下获得最佳性能。

### Liquid2DPhysicsConfig 组件
`Liquid2DPhysicsConfig` 组件（菜单 `Liquid 2D/Systems/Liquid 2D Physics Config`）集中管理求解器的全局参数、求解模式、粒子上限、物理步长等，并在 `Awake` 时自动应用。将它挂载到场景中任意常驻对象上即可。  
更详细的参数说明见各字段的 Inspector Tooltip。

> [!IMPORTANT]
> 这些设置写进静态字段，是**全局**的：会沿用到之后加载的、没有 `Liquid2DPhysicsConfig` 的场景。一个场景只放一个自动应用的组件，多于一个时最后执行的生效并打印警告。

### 选择 CPU / GPU 求解模式
组件的 `Mode` 字段决定求解平台。**除非有明确理由，建议使用 GPU 模式；面向低端手机、粒子只有两三千个时，先试 CPU 模式**（见 [性能基准](#性能基准)）。
- **GPU 模式（默认，推荐）**：Compute Shader 驱动，粒子数据常驻 GPU，性能远优于 CPU 模式，可轻松达到数万规模粒子。平台不支持 Compute Shader 时会自动回退到 CPU 模式。
- **CPU 模式**：Job System + Burst 驱动，适合确实无法使用 Compute Shader 的平台，或需要可靠读取 CPU 端粒子数据的调试场景。

> [!WARNING]
> GPU 模式下，粒子数据常驻 GPU，**CPU 端的数据默认是陈旧的**。`Liquid2DSimulation.Instance` 上的接口：  
> - 照常可用：`Spawn`、`Despawn`、`ClearAll`、`IsAlive`、`CaptureSnapshot`、`RestoreSnapshot`、存活粒子数统计；改已有的粒子：`SetPosition`、`SetVelocity`、`AddVelocity`、`SetColor`（下一个物理步起生效）、`SetLifetime`（从现在起再活几秒；0 是永不到期，要马上去掉请用 `Despawn`）。  
> - 读到的是旧值：`GetPosition`、`GetVelocity`、`Store.GetColor`。编辑器里开着 `Liquid2DDebugGizmos` 时会自动回读，读到的是新值，但帧率会下降；打包后不会回读，别拿编辑器里的结果当准。  
> - 写了不起作用：`Store` 上的 `SetPosition`、`SetVelocity`、`AddVelocity`、`SetColor`。请用 `Liquid2DSimulation.Instance` 上的同名方法，两种模式都有效。要推动一片区域里的粒子，用[力场](#-力场)组件更省事。  
> - 想知道一块区域里有多少流体、水面多高，不用读粒子：用[流体传感器](#-流体传感器)组件，GPU 模式也能用。  
>
> 如确需在 GPU 模式下读取这些数据，可开启 `GpuReadbackToStore`，但这会带来**同步的 GPU→CPU 停顿**，开销较大，**生产环境请保持关闭**。  
> 渲染（Renderer Feature）直接读取 GPU 缓冲，不受此影响。

### 性能基准
Win64 Player 实测：i7-10700K + RTX 3080，Direct3D 12，1920×1080 窗口，关闭垂直同步、不限帧，Unity 6000.3。场景使用 DevScene 的渲染设置，N 个粒子静止铺满容器；固定步长 0.02 s，3 个子步。每档预热 3 秒、计时 5 秒，表中是 3 轮的中位数。桌面与 WebGPU 的数据测于 1.6.0 之前，之后没有重测。

| 粒子数 | GPU 模式 | CPU 模式 |
| ---: | ---: | ---: |
| 2,000 | 1141 fps | 917 fps |
| 5,000 | 1130 fps | 652 fps |
| 10,000 | 1130 fps | 337 fps |
| 20,000 | 1089 fps | 129 fps |
| 40,000 | 1060 fps | 15 fps（慢动作） |
| 80,000 | 983 fps | — |
| 160,000 | 870 fps | — |

- GPU 模式到 16 万粒子时，主线程每帧仍只占约 0.45 ms。
- CPU 模式的开销主要在 SPH 求解，随粒子数上升很快。到 4 万粒子时帧率已低于约 17 fps，`MaxStepsPerFrame` 开始跳过物理步，流体变成慢动作。帧率低于 15 fps 后不再测更高的档位，记为"—"。
- 这是高端台式机上静止粒子的数据，只能参考数量级。实际帧率取决于场景内容和目标设备，请在目标设备上实测。
- WebGPU（实验性，同一台机器上的 Chrome，960×600 画布，浏览器锁 60 fps，仅供参考）：GPU 模式 2,000～160,000 粒子都保持 60 fps，主线程每帧约 2.3 ms。CPU 模式 2,000 粒子约 47 fps，5,000 粒子约 7 fps：Web 上的 Job 只能在单线程上跑。没有 WebGPU 的 WebGL 会回退到 CPU 模式，只适合几千粒子的规模。
- Android 真机（Firebase Test Lab，Game Loop，Unity 6000.3，Vulkan，全屏约 2340×1080，与上表同一基准场景，仅供参考）：

  | 机型（GPU） | GPU 模式 | CPU 模式 |
  | --- | --- | --- |
  | Galaxy S24（Adreno 750） | 2,000～160,000 粒子都保持 30 fps（该机帧率上限） | 10,000 粒子 30 fps，20,000 约 20 fps，40,000 约 8 fps |
  | Pixel 9（Mali-G715） | 2,000～80,000 粒子都保持 30 fps（该机帧率上限），160,000 约 27 fps | 5,000 粒子 30 fps，10,000 约 25 fps，20,000 约 8.5 fps |
  | Galaxy A54 5G（Mali-G68） | 2,000～20,000 约 59 fps（该机帧率上限 60），40,000 约 37 fps，80,000 约 14 fps | 5,000 约 53 fps，10,000 约 15 fps，20,000 约 7.5 fps |
  | Galaxy A32（Mali-G52） | 2,000 约 29 fps，5,000 约 26 fps，10,000 约 22 fps，20,000 约 14 fps | 2,000 约 31 fps，5,000 约 10.5 fps |
  | Galaxy A05s（Adreno 610） | 2,000 约 22～29 fps，5,000 约 16～22 fps | 2,000 约 16～35 fps，5,000 约 9～33 fps |

  Pixel 9 是 1.8.0 的数据，其余是 1.7.0 的；S24、A54、A32、A05s 用 1.8.0 和 1.8.1 重测过，没有明显差别。A05s 时快时慢，写的是多个版本多次测试的范围。

- **低端手机、两三千个粒子以内先试 CPU 模式**：这类手机的 GPU 光是画面就很吃力，CPU 模式把求解交给 CPU 的几个核，粒子不多时往往更快。粒子再多时要看机型：5,000 粒子时 A32 是 GPU 模式快得多。有的手机时快时慢，CPU 模式尤其明显（如上表的 A05s），请在目标机上把两种模式都多试几次。
- GPU 模式下，场景里有销毁区域或动态刚体时，主线程每个物理步都要等 GPU 算完。打开 `GpuAsyncReadback`（也可在代码里设 `Liquid2DSimulation.GpuAsyncReadback`）就不用等（GPU 落后满 3 帧时才等一下），A05s 上 2,000 粒子的主线程耗时从约 43 ms 降到约 22 ms，帧率从约 23 提到 29 fps；代价是结果最多晚 3 帧：粒子进入销毁区域后晚几帧才消失，刚体受到的流体力也是几帧之前的。浮力会按刚体这期间的移动修正，所以浮体照样停得住，只是少弹几下，从深水里浮上来也慢一些；用 `Push` 碰撞器的很轻的物体会多晃一点，介意的话改用 `Submerge`。默认关闭。

### 粒子数量与关键调参
- **`MaxParticlesPerTag`（每 nameTag 存活上限）**：GPU 模式下粒子数量几乎没有上限（仅受显存约束）；只有在目标机型上测试时感到性能不足，才需要考虑通过此参数限制存活数量（0 表示不限制）。超出上限时自动回收该组下最旧的粒子。建议配合 [死亡区域](#-死亡区域与边界) 回收逃逸粒子来保持场景干净。
- **`ClearOnSceneLoad`（切场景清空粒子，默认开启）**：模拟单例跨场景常驻，以 Single 模式加载场景时会自动清空上一个场景的粒子；Additive 加载不清空。需要把粒子带进下一个场景时关掉它（也可在代码里设 `Liquid2DSimulation.ClearOnSceneLoad`）。清空发生在新场景对象的 `Awake` / `OnEnable` 之后、`Start` 之前，所以在新场景 `Awake` / `OnEnable` 里生成的粒子也会被清掉，请在 `Start` 里生成；这时用 `RestoreSnapshot` 读回来的不清。
- **`MaxStepsPerFrame`（每帧最多求解步数，默认 3）**：帧率太低时 Unity 会在一帧里补跑多个 `FixedUpdate`，求解一旦慢于固定步长就会越补越卡。超出上限的物理步不求解，过载时流体变成慢动作而不是卡死；跳过的步里粒子不动，也不给刚体施加流体力。固定步长 0.02 时，渲染帧率不低于约 17 fps 就不会触发。用 `Time.timeScale` 快进时每帧要走的物理步更多，请调到不小于 `timeScale ÷ 帧率 ÷ 固定步长`（向上取整），例如 60 fps 下 4 倍速要 4，不然流体会比别的东西慢。设为 0 不限（也可在代码里设 `Liquid2DSimulation.MaxStepsPerFrame`）。
- **`RenderInterpolation`**：渲染插值（默认关闭）。粒子只在物理步里移动（默认每秒 50 次），屏幕刷新率更高、或为了省电调大了 Fixed Timestep 时，流动会一顿一顿；打开后画面在最近两个物理步的位置之间取值，每帧都在动。代价是画面比物理晚一个物理步（默认 20 毫秒）。只影响画面，碰撞、受力和 `GetPosition` 不变。漂在水上、与液体接触的刚体，请把 `Rigidbody2D` 的 `Interpolate` 也打开，否则物体和水面会差一步。也可在代码里设 `Liquid2DSimulation.RenderInterpolation`。
- **`Substeps`（子步进数）**：每个固定物理步细分的子步数，越大越稳定（高速 / 高压力下不易穿透或爆炸），但开销也越大。默认物理步长（0.02 秒）下**至少用 2**：1 子步时稀的液体会喷飞。
- **`MaxSpeed`（最大速度）**：限制粒子速度上限，防止压力爆炸导致速度失控（0 = 不限制，建议为喷射力的 3–5 倍）。
- **`SmoothingRadius (H)`、`TargetDensity`、`PressureMultiplier`、`NearPressureMultiplier`、`ViscosityStrength` 等全局 SPH 参数**：决定流体的整体可压缩性、弹性与粘稠度，影响稳定性与开销，细节见 Tooltip。`SmoothingRadius` 和 `TargetDensity` 越大，每个粒子的邻居越多、越慢：A05s 的 GPU 模式下，2,000 个粒子在半径 0.35（默认）、0.7、1 时约 30、20、12 fps。GPU 模式一个粒子最多算 1024 个邻居，两者大到可能不够用时（例如密度 55、半径超过约 1.2），Physics Config 的 Inspector 会警告。
- **`overrideFixedTimestep` / `fixedTimestep`**：可统一覆盖物理频率（`Time.fixedDeltaTime`）。降低物理频率能减少每秒求解次数，但会降低物理平滑度与高速稳定性。切到 Physics Config 没勾覆盖的场景时，恢复成原来的值；期间被你的脚本改过的，保持脚本设的值。


## 📋 待办事项列表
- **物理系统**
  - 流体粒子间更丰富的相互作用：进一步模拟粘性、张力、温度等，表现石油、蜂蜜、烟雾等更多介质。
  - 更多力场与交互类型（方向力场、风、爆炸冲击等）。
- **渲染 / 工具**
  - GPU 模式下与 CPU 模式在混色等细节上的进一步对齐。
  - 更完善的编辑器调试与可视化工具。
