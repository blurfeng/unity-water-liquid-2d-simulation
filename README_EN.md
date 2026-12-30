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
  <a href="./README.md">中文</a> |
  English |
  <a href="./README_JA.md">日本語</a>
</p>

<p align="center">
  📥
  <a href="#using-upm">Install</a> |
  <a href="#download-package">Download</a>
</p>

# Liquid 2D Simulation
Liquid 2D Simulation is a 2D fluid simulation system for `Unity`. It works out of the box and lets you quickly achieve realistic fluid effects.  
It is powered by a **custom-built fluid particle physics system** (SPH dual-density solver) and **does not rely on Unity's physics system**; with GPU mode it can **easily reach tens of thousands of particles** while staying highly efficient.  
With its rich set of configuration parameters, you can freely create water, lava, oil, foam, sand, and many other fluids with different textures and looks.  
It supports both `Unity 6` and `Unity 2022.3` (older versions are untested).

## 💬 Support
- Bug reports and feature requests: [GitHub Issues](https://github.com/blurfeng/unity-water-liquid-2d-simulation/issues).
- Purchases, licenses and other private matters: email [ablegamesstudio@gmail.com](mailto:ablegamesstudio@gmail.com).

## 🙏 Acknowledgements
The core algorithm of the fluid physics solver mainly references [SebLague/Fluid-Sim](https://github.com/SebLague/Fluid-Sim). Thanks to SebLague.

## 📜 Table of Contents
- [Introduction](#introduction)
  - [Features](#features)
- [💻 Requirements](#-requirements)
- [🌳 Branches](#-branches)
- [🆓 Free and Pro](#-free-and-pro)
- [🌱 Quick Start](#-quick-start)
  - [1. Install the Plugin](#1-install-the-plugin)
  - [2. Add the Renderer Feature](#2-add-the-renderer-feature)
  - [3. Create a Fluid Particle Descriptor](#3-create-a-fluid-particle-descriptor)
  - [4. Create a Particle Spawner](#4-create-a-particle-spawner)
- [🌊 Renderer Feature Setup Guide](#-renderer-feature-setup-guide)
  - [Configure Rendering Layers](#configure-rendering-layers)
  - [Changing settings at runtime with Volumes](#changing-settings-at-runtime-with-volumes)
  - [Opacity](#opacity)
  - [Blur](#blur)
  - [Distort](#distort)
  - [Edge](#edge)
  - [Pixel](#pixel)
  - [Lighting](#lighting)
  - [Using the Universal Renderer](#using-the-universal-renderer)
- [💧 Fluid Particle Setup Guide](#-fluid-particle-setup-guide)
  - [Sprite](#sprite)
  - [Particle Size and Rendering](#particle-size-and-rendering)
  - [Material (Physics)](#material-physics)
  - [Color Mode (Simple / Gradient)](#color-mode-simple--gradient)
  - [Mix Colors](#mix-colors)
- [🧱 Scene Collision and Blocking](#-scene-collision-and-blocking)
  - [Liquid2DCollider](#liquid2dcollider)
  - [Using Unity's Colliders Directly](#using-unitys-colliders-directly)
  - [Collider Interaction Mode (Push / Submerge)](#collider-interaction-mode-push--submerge)
- [🤝 Two-Way Coupling (Fluid ↔ Rigidbody)](#-two-way-coupling-fluid--rigidbody)
  - [Liquid2DRigidbodyBridge Component](#liquid2drigidbodybridge-component)
- [🧲 Force Fields](#-force-fields)
- [💀 Dead Zones and Boundaries](#-dead-zones-and-boundaries)
- [📏 Fluid Sensors](#-fluid-sensors)
- [⛲ Particle Spawner Setup Guide](#-particle-spawner-setup-guide)
  - [Controlling Ejection](#controlling-ejection)
  - [Swing and Path Movement](#swing-and-path-movement)
  - [Controlling the Spawner from Timeline](#controlling-the-spawner-from-timeline)
- [💾 Initial Fluid and Snapshots](#-initial-fluid-and-snapshots)
  - [Fluid That Is There from the Start](#fluid-that-is-there-from-the-start)
  - [Snapshots: Save Games and Level Resets](#snapshots-save-games-and-level-resets)
- [👁 Previewing Fluid without Play Mode (Editor Scripts)](#-previewing-fluid-without-play-mode-editor-scripts)
- [🚀 Performance Optimization Guide (Physics)](#-performance-optimization-guide-physics)
  - [Liquid2DPhysicsConfig Component](#liquid2dphysicsconfig-component)
  - [Choosing CPU / GPU Solve Mode](#choosing-cpu--gpu-solve-mode)
  - [Particle Count and Key Tuning](#particle-count-and-key-tuning)
- [📋 To-Do List](#-to-do-list)


## Introduction
With this fluid particle system you can quickly simulate 2D fluids, including water, lava, oil, foam, sand, and other media with different textures.  
The system uses a **custom-built fluid particle solver** (SPH dual-density) and **no longer relies on Unity's physics system**. Particles are pure data with no per-particle GameObject, so it can efficiently simulate large numbers of particles.  
Solving supports **both CPU and GPU modes**: CPU mode is based on the Job System + Burst; GPU mode uses Compute Shaders with data resident on the GPU, and can **easily reach tens of thousands of particles** while staying efficient (measured at about 870 fps with 160,000 particles in a Win64 Player; see [Benchmarks](#benchmarks)).  
For rendering, both the URP **2D Renderer** and the **Universal Renderer** (the default renderer of the URP 3D template) are supported. Unity 6 uses the `Render Graph` framework and renders the fluid particles via `GPU Instancing`; `Unity 2022.3` **does not use Render Graph** and instead renders with the classic imperative URP pipeline, producing the same result.  
The rendering approach produces a fusion effect similar to SDF, expressing the natural look of fluids.  
In practice, the particle fusion effect is achieved by stacking and clipping the alpha of the particle textures. Compared to a strict SDF method, this achieves a better balance between performance and visual quality, and performance does not degrade as the particle count grows.  
![](Documents/mix_1.gif)

### Features
| Feature                           | Description                                                                                                   |
| --------------------------------- | ------------------------------------------------------------------------------------------------------------- |
| Custom SPH physics                | A pure-data SPH dual-density solver, independent of Unity physics, with no per-particle GameObject; smooth even at tens of thousands of particles. |
| CPU / GPU dual mode               | CPU is based on the Job System + Burst; GPU uses Compute Shaders with resident data for larger scale. Automatically falls back to CPU when the platform doesn't support it. |
| Rich fluid materials              | Configurable viscosity, surface tension, friction, restitution, gravity scale, buoyancy density, and more, with built-in Water / Lava / Foam / Sand presets. |
| Scene interaction                 | Custom colliders block fluid (or use an object's own Unity colliders, Tilemap or sprite), two-way rigidbody coupling (wash-away / buoyant float), force fields (attract / repel / swirl), dead zones for recycling, and fluid sensors (fill ratio, surface height, full and empty events). |
| Initial fluid and snapshots       | Fluid of any shape that is there from the start; capture all the fluid, restore it and write it into save files, for level resets and save games. |
| Timeline control                  | Control when spawners spray from Timeline, with keyframes for flow and force (needs the Timeline package).    |
| Multi color-space mixing          | Fluids of different colors mix when they meet, with three mixing algorithms: Oklab / RYB / LinearRgb.         |
| Color mode (fixed / gradient)     | Each particle category can use a fixed color or sample an HDR gradient by speed / density / impact, expressing dynamic colors such as flow, foam, and translucent wave crests. |
| URP 2D / Universal / Render Graph | Works with the URP 2D Renderer and the Universal Renderer, greatly improving performance. Unity 6 uses the new Render Graph framework; Unity 2022.3 does not use Render Graph and instead uses the classic imperative URP pipeline, with the same result.           |
| GPU Instancing                    | Particles are rendered with GPU Instancing, rendering large numbers of particles in one pass and supporting higher particle counts. |
| Runtime tweaking via Volume       | Supports modifying the fluid particles' rendering effects at runtime through Volumes.                         |
| Scene lighting (optional)         | Lit by Light2D under the 2D Renderer and by 3D lights under the Universal Renderer; off by default.           |

## 💻 Requirements
- `Unity 6000.3` or newer
- **`Unity 2022.3` is also fully supported** (see [🌳 Branches](#-branches)); the source is **single-source**, with one codebase supporting both engine versions via version macros
- URP with the **2D Renderer or the Universal Renderer** (see [Using the Universal Renderer](#using-the-universal-renderer)); Built-in and HDRP are not supported. Unity 6 uses the Render Graph framework; Unity 2022.3 uses the classic imperative URP 14 rendering (no Render Graph), with the same result
- A platform compatible with the shaders
- GPU solve mode requires platform support for `Compute Shaders` and buffer reads in vertex shaders; it automatically falls back to CPU mode when unsupported (`Liquid2DSimulation.ActiveMode` tells which mode is in use)
- WebGPU (Unity 6, experimental): GPU mode works; dynamic-rigidbody forces and dead zones take effect 1–3 frames late, and `gpuReadbackToStore` is not supported.
- WebGL is **not officially supported**: the liquid renders correctly, but WebGL 2 has no compute shaders, so it falls back to CPU mode, which runs single-threaded on the web; performance is limited and it only suits a few thousand particles. For the web, WebGPU is recommended.
- **XR (VR / AR) is not supported**: single-pass stereo rendering is not handled, so the two eyes would not be drawn correctly.

### Devices
Device information used for project development.  
![](Documents/device.png)

## 🌳 Branches
- **main** - The main branch, targeting `Unity 6` (URP 17 / Render Graph). The source is **single-source**: one codebase supports both Unity 6 and Unity 2022.3 via version macros.
- **2022.3** - The `Unity 2022.3` branch (URP 14). The source is merged down from the main branch, is **functionally identical and used in the same way**, and updates slightly more slowly than the main branch. If you need to use this system on an older engine version, check out this branch. The only differences from the main branch are the underlying implementation and configuration entry points:
  - **Rendering**: does not use Render Graph; it is implemented with the classic imperative URP pipeline, producing the same result.
  - **Rendering Layer configuration location differs**: Unity 6 configures them under `Project Settings → Tags and Layers` → `Rendering Layers`; Unity 2022.3 configures them under `Project Settings → Graphics → URP Global Settings` → the `Rendering Layers (3D)` list. **The entry point differs, but usage is exactly the same** (see [Configure Rendering Layers](#configure-rendering-layers)).
  - **The plugin and its samples** are the same as on the main branch; this branch is the project for Unity 2022.3.

## 🆓 Free and Pro
The plugin comes in two editions, Free and Pro:

|                                              | Free                                          | Pro                              |
| -------------------------------------------- | --------------------------------------------- | -------------------------------- |
| Price & license                              | Free, MIT open source                         | Paid (low price, partly a way to support the project) |
| All runtime features (physics, rendering, interaction, spawners) | ✓                         | ✓ (includes the full Free)       |
| Setup Wizard, Welcome window                 | ✓                                             | ✓                                |
| Pro editor tools (liquid preset library, debug / tuning windows, batch-adding colliders, painting liquid in the Scene view, previewing liquid without Play mode; see the [Pro Guide](./README_Pro_EN.md)) | — | ✓                          |
| Where to get it                              | GitHub (UPM / Releases), [Asset Store](https://assetstore.unity.com/packages/slug/441370) | [Asset Store](https://assetstore.unity.com/packages/slug/441550) |
| Supported Unity versions                     | Unity 6, Unity 2022.3                         | Unity 6, Unity 2022.3            |

- **Free contains every runtime feature**: your game can use the full fluid effect with Free alone. Pro is a paid layer of editor tools and workflow that speeds up production and supports the project. See the [Pro Guide](./README_Pro_EN.md) for how to use Pro.
- **Store links**: [Liquid 2D Simulation (Free)](https://assetstore.unity.com/packages/slug/441370), [Liquid 2D Simulation Pro](https://assetstore.unity.com/packages/slug/441550).
- The Pro package **includes the full Free**, so just import it; you don't need to install Free separately.

> [!IMPORTANT]
> **Importing Pro into a project that already has Free installed from a Git URL (UPM)**: in the import window, **untick** the `Plugins/Liquid2DSimulation` folder and import only Pro's own folder. Otherwise the project ends up with two assemblies named `Liquid2DSimulation` and fails to compile. Pro references Free by assembly name, so it compiles against the Git URL install just fine.

## 🌱 Quick Start
Install the plugin in whatever way you prefer, then you can look at the demo scenes to learn how to use the system.  
Or follow the steps below one by one.
### 1. Install the Plugin
#### Using UPM
**Unity 6 (main branch):**
```
https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation
```

**Unity 2022.3 (2022.3 branch):**
```
https://github.com/blurfeng/unity-water-liquid-2d-simulation.git?path=Assets/Plugins/Liquid2DSimulation#2022.3
```

Install the plugin into your project via UPM. If you need the demo scenes, import them as shown below.

> [!TIP]
> **Which link should I use?** The plugin is **single-source**, and both links install the same plugin code and samples. Unity 6 and Unity 2022.3 can both use the main branch link; the `#2022.3` link only pins the 2022.3 branch.
1. Open `Window -> Package Manager`.  
![](Documents/qs_1_1.png)

2. Click the `+` in the top-left corner and select `Install package from git URL...`.  
![](Documents/qs_1_2.png)

3. Paste the URL above and click the `Install` button.  
![](Documents/qs_1_3.png)

4. After the installation finishes, you'll see the `Liquid2DSimulation` package under `Packages`. You can import the Samples folder to view the demo scenes.  
![](Documents/qs_1_4.png)

5. After importing the Samples folder, you'll find the demo scenes under `Assets/Samples/Liquid 2D Simulation/./Samples`.  
![](Documents/qs_1_5.png)

#### Download Package
Install the plugin into your project using a package.  
Download the latest package from the [Releases](https://github.com/blurfeng/unity-water-liquid-2d-simulation/releases) page.  
Then import the package into your project.

> [!TIP]
> The plugin includes a Samples folder with demo scenes. You can start learning how to use the system directly from there.  
> Or follow the steps below one by one to add the fluid particle system to your scene.  
![](Documents/qs_2_1.png)

> [!TIP]
> After the first import a **Welcome window** opens (later you can open it from `Tools → Liquid 2D Simulation → Welcome`), where you can open the demo scenes and the Setup Wizard.

> [!IMPORTANT]
> Before deleting imported demo scenes, **remove** `Liquid2DRenderer2D` / `Liquid2DUniversalRenderer` **from the URP asset's Renderer List** (opening a demo scene adds it), then delete the files; otherwise a missing entry stays in the list.

### 2. Add the Renderer Feature
The Renderer Feature is already added in the demo scenes.  
To use this system in your own scene, the recommended way is the **Setup Wizard**: open `Tools → Liquid 2D Simulation → Setup Wizard` and click "Fix All", then "Fix" on each camera the wizard lists ("Fix All" leaves cameras alone, since some use another renderer on purpose). The wizard checks the URP asset and the renderer (2D Renderer or Universal Renderer), adds `Liquid2DFeature`, creates and assigns the rendering layers (`LiquidObstructor` / `LiquidOccluder`), sets the cameras' renderer, checks Volumes, and checks that every quality level's renderer has a Feature for the `NameTag`s used by the spawners in the open scenes; it lists every change and asks you to confirm before modifying settings.  
You can also add the Liquid2D Feature to your current Renderer 2D Data or Universal Renderer Data by hand.  
![](Documents/rf_1.png)

### 3. Create a Fluid Particle Descriptor
Fluid particles are defined by a `Liquid2DParticleDescriptor` (a `ScriptableObject`).  
Right-click in the `Project` window and choose `Create -> Liquid2D -> Particle Descriptor` to create a descriptor asset.  
![](Documents/lp_1.png)

You configure the descriptor's parameters to define the appearance and behavior of the fluid particles:
- `Radius`: The particle's physical radius (world units). It affects collisions, color mixing on contact, buoyancy and the drawn size. It doesn't change how densely particles pack: spacing follows `Target Density` on `Liquid2DPhysicsConfig` and the material's `TargetDensityScale`, and the neighbor range is `Smoothing Radius`.
- `RenderScale`: The render multiplier. The visual size drawn = `Radius × 2 × RenderScale`, usually much larger than the physical radius to achieve a metaball fusion effect.
- `RenderSettings`: Rendering settings, including the `Sprite`, `Material`, `Color` (HDR supported), `ColorMode` (fixed color / gradient color, see [Color Mode (Simple / Gradient)](#color-mode-simple--gradient)), and `NameTag`.
- `Material`: The physics material, defining viscosity, surface tension, friction, restitution, gravity scale, buoyancy density, and more (see [Material (Physics)](#material-physics)).
- `MixSettings`: Color-mixing settings (see [Mix Colors](#mix-colors)).

Materials and textures are provided under the plugin's `./Liquid2DSimulation/Resources/Materials/` and `./Liquid2DSimulation/Resources/Textures/` directories, which you can use directly.

### 4. Create a Particle Spawner
The particle spawner is responsible for ejecting descriptors into fluid particles at runtime.  
Create an empty object in the scene and add the `Liquid 2D/Gameplay/Liquid 2D Spawner` component (i.e. `Liquid2DSpawner`).  
You can also use the `Liquid2DSpawner` prefab under the plugin's `./Liquid2DSimulation/Resources/Prefabs/` directory (located at `Packages/Liquid 2D Simulation/Resources/Prefabs/` when installed via UPM); it's recommended to create a variant from it and then tweak the parameters.  
![](Documents/ls_1.png)

In the `Liquid Particles` list of `Liquid2DSpawner`, add one or more `Liquid2DParticleConfig` entries. Each references a **descriptor** and can specify a **weight** and **lifetime**. When spawning, a descriptor is chosen at random by weight.  
For details, see [Particle Spawner Setup Guide](#-particle-spawner-setup-guide).

> [!TIP]
> At this point, the fluid particle system is already working.  
> But you usually also want to: use [Liquid2DCollider](#liquid2dcollider) to block fluid flow, and set up the rendering blocking / occluding layers so the fluid is correctly occluded by scene objects.

## 🌊 Renderer Feature Setup Guide
The `Liquid2DFeature` Renderer Feature is used to render the fluid particles and ultimately produce the fluid effect.  
The following mainly explains the important features or parameters; for more detailed parameters, check the Tooltips in the Inspector panel.

> [!NOTE]
> `Liquid2DFeature` draws no liquid for **Overlay cameras** of a camera stack, preview cameras (Inspector previews) or reflection probe cameras. With a camera stack, put the Feature on the **Base camera's** renderer.

### Configure Rendering Layers
The Liquid Feature uses Rendering Layers to distinguish which objects can block or occlude the fluid particles.

> [!NOTE]
> **The entry point for configuring Rendering Layers differs by engine version, but usage is exactly the same:**
> - `Unity 6`: add / name rendering layers under `Project Settings → Tags and Layers` → `Rendering Layers`.
> - `Unity 2022.3`: add / name rendering layers under `Project Settings → Graphics → URP Global Settings` → the `Rendering Layers (3D)` list.
>
> The steps below use Unity 6 as the example; on 2022.3, just replace the "add a rendering layer" step with the location above — everything else is identical.

#### Add a Blocking Rendering Layer
1. Open `Edit -> Project Settings -> Tags and Layers`.
2. In `Rendering Layers`, add a new layer, e.g. `LiquidObstructor`.
![](Documents/rl_4.png)
3. On the Sprite Renderer of your blocker object, find `Additional Settings -> Rendering Layer Mask` and select the `LiquidObstructor` layer you just created.
4. On the Liquid2DFeature of the Liquid2DRenderer2D, find `Obstructor Rendering Layer Mask` and select the `LiquidObstructor` layer you just created.

> [!TIP]
> In the GitHub project, I have the correct Rendering Layer Masks configured.  
> But when you import the plugin into your project, those Rendering Layers don't exist.  
> Still, in the demo scenes you'll find that blockers block the fluid particles nicely. This is because the correct Rendering Layer Masks were already configured.  
> Due to the engine's caching and mechanics, they still work. But in your project, those Rendering Layers don't actually exist.  
> On the Liquid2DFeature of the demo scene's Liquid2DRenderer2D, the Obstructor Rendering Layer Mask shows as `Unnamed Layer 1`.  
> **Fix**: run the Setup Wizard (`Tools → Liquid 2D Simulation → Setup Wizard`). It creates the `LiquidObstructor` / `LiquidOccluder` rendering layers in the first free slots (layers 1 / 2 in a 2D-template project, as in the demo scenes; in the URP 3D template layers 1–7 are taken by Light Layers, so they land on 8 / 9 and the demo scenes rewrite their masks by layer name when opened) and assigns them to the Feature, doing the manual steps above in one click.  

> [!IMPORTANT]
> The Rendering Layers here only affect the **rendering-level occlusion order** (whether the fluid is drawn in front of or behind objects); they **do not actually block the fluid's flow**.  
> Physically blocking the fluid's flow is done by [Liquid2DCollider](#liquid2dcollider). The two usually need to be used together: use colliders to block the fluid, and use Rendering Layers to make objects correctly occlude or be covered by the fluid.

#### Blocking
`Blocking` refers to objects that can block the fluid particles at the rendering level, such as baffles, pipes, containers, terrain, etc.  
You need to configure the layer used for blocking in the `Renderer Feature`'s `ObstructorRenderingLayerMask`.  
![](Documents/rl_5.png)

Then, in the `Additional Settings` of the `Sprite Renderer` component of every object in the scene that should block fluid particles, configure the `Rendering Layer Mask`.  
![](Documents/rl_3.png)

Otherwise, you'll find that fluid particles draw over the top of those objects.  
![](Documents/rl_1.png)

Because the fluid particles are rendered at `RenderPassEvent.AfterRenderingTransparents`, after transparent objects are rendered.  
So if you don't configure the blocking layer correctly, fluid particles will render over both opaque and transparent objects.

#### Occlusion
`Occlusion` refers to objects that can cover the fluid particles but do not block their flow, such as the front of a glass bottle or the front of terrain.  
The configuration process for occlusion is similar to blocking.  
You need to configure the layer used for occlusion in the `Renderer Feature`'s `OccluderRenderingLayerMask`.  
Then, in the `Additional Settings` of the `Sprite Renderer` component of every object in the scene that should occlude fluid particles, configure the `Rendering Layer Mask`.  
But occluding objects do not block the fluid particles' flow (via the physics settings); they cover over the top of the fluid particles.  
![](Documents/occ_1.gif)

### Changing settings at runtime with Volumes
Add `Liquid2DVolume` to a Volume Profile to override, per `NameTag`, the rendering settings of the matching Feature at runtime (the `NameTag` must equal the one on the Feature).
- An enabled entry replaces the Feature's whole set of rendering settings; the one exception is that an obstructor / occluder mask set to Nothing keeps the Feature's mask. To switch obstructors or occluders off from a Volume, pick a rendering layer that no object uses.
- Entries of several Volumes are merged by `NameTag`: for the same tag the higher priority wins (no blending), and entries that are off or belong to a component with `Is Active` off are skipped; a higher-priority component with `Is Active` off still turns every override off.
- ⚠ Liquid2D entries in Unity 6's **default Volume Profiles** (in the Graphics settings and on the URP asset) **have no effect**; put them on a Volume in the scene.

### Opacity
Through the `Opacity Mode` and `Opacity Value` parameters, you can control the overall opacity of the fluid.  
Default mode does not change the particles' own transparency. After blurring, the interior color looks more opaque while the edges look more transparent.  
Multiply mode multiplies the opacity by the particle's own transparency.  
Replace mode applies the opacity directly to the particles. This also overrides the particle's own transparency as well as the transparency produced by the blur.  

### Blur
The blur effect makes the fusion between particles more natural.  
With blur on, particles are drawn straight at the blur resolution (`Blur → Scale Factor`), so **turning blur off (`Iterations` 0) does not make rendering faster**: particles are then drawn at full resolution, which is slower on phones.  
The blur's iteration count and offset determine its strength. More iterations and a smaller offset produce a better blur.  
Because it uses blurring rather than SDF, the particle count does not affect performance.  
![](Documents/blur_1.gif)
#### About Blur and Background
Because blurring works by sampling and mixing pixels, the background color affects the blur result, ultimately making the fluid edges look close to the background color.  
![](Documents/blur_2.png)

The algorithm can reduce this but cannot fully eliminate it. Therefore, the `blurBgColor` and `blurBgColorIntensity` parameters are provided to adjust the edge color.  
It's recommended to use a color close to the overall fluid color as the edge color, with intensity set between 0.5 and 0.8 for a more natural result.  
You can also enable the `ignoreBgColor` parameter to ignore the background color's influence (in practice it cannot be fully ignored), which adds some performance overhead.  

### Distort
The distort effect simulates the refraction of the fluid. If the fluid is transparent, you can see the scene behind it being distorted.  
If the fluid is opaque, you can turn off this effect to improve performance. **On entry-level phones, turn distortion off first**: it saves about 10 ms per frame on a Galaxy A05s.  
![](Documents/distort_1.gif)

### Edge
Through the `Edge Intensity` and `Edge Color` parameters, you can control the color and width of the fluid's edge.  
This can emphasize the fluid's edge to make it more noticeable, simulate a Fresnel edge effect, or create a glowing edge.  
![](Documents/edge_1.gif)

### Pixel
By enabling the pixelation effect, you can make the fluid particles appear pixelated.  
This makes the fluid suitable for pixel-art-style games.  
![](Documents/pixel_1.gif)
#### PixelBg
PixelBg makes the area covered by the fluid pixelated as well, giving a more unified style.

### Lighting
Tick `Lighting → Enable` to let scene lighting affect the liquid, so it no longer "glows" in dark scenes. It is off by default, and when off the look is unchanged; Volumes can override it too.
Lighting applies only to the **liquid's own color (including gradient colors and foam) and the edge color**; the distorted background, obstructors and occluders are not lit a second time. In the demo scene `7 Lighting`, water zigzags down a channel of sloped boards past four colored lamps and takes on each lamp's color, above a pool of self-lit magma (the magma uses a second Feature with lighting off).
- **2D Renderer** (Unity 6): lit by `Light2D` (including Freeform, Sprite lights and shadows), using the lighting of the **topmost sorting layer**. If the liquid's sorting layer is not the topmost one and the two layers have different lights, the liquid takes the topmost layer's lighting.
- **2D Renderer** (Unity 2022.3): **not supported**; the switch has no effect and the liquid stays unlit.
- **Universal Renderer** (both versions): the liquid is treated as a plane at z = 0 facing the camera and gets diffuse light from the main and additional lights (Forward and Forward+), plus ambient light; no shadows, no specular. With no lights in the scene only ambient light remains, so with a very dark ambient the liquid is dark too, just like 3D objects.

### Using the Universal Renderer
The plugin supports both the URP 2D Renderer and the Universal Renderer (the default renderer of the URP 3D template). Usage is the same: add `Liquid2DFeature` to the Universal Renderer Data, or just run the Setup Wizard. Differences from the 2D Renderer:
- **Rendering layer slots**: in the URP 3D template layers 1–7 are taken by Light Layers, so the Setup Wizard creates the two liquid rendering layers in the first free slots (usually 8 / 9). The demo scenes look up the actual slots by the layer names `LiquidObstructor` / `LiquidOccluder` and rewrite their masks, so run the Setup Wizard once before opening them.
- **Demo scenes**: when a demo scene opens, its camera gets `Liquid2DRenderer2D` or `Liquid2DUniversalRenderer` depending on the type of the project's default renderer. The demo scenes do not need the `com.unity.2d.sprite` package.
- **Color**: the 3D template enables HDR and post-processing (Tonemapping, Bloom and so on) by default. The fluid is drawn before post-processing, so its colors are affected and can look brighter or greyer than in the 2D template. Adjust the post-processing or the fluid colors if you need them to match.
- **Lighting**: `Light2D` only works under the 2D Renderer; under the Universal Renderer use 3D lights (see [Lighting](#lighting)).
- Obstructors and occluders are set up the same way as under the 2D Renderer, with Rendering Layer Masks.


## 💧 Fluid Particle Setup Guide
The `Liquid2DParticleDescriptor` descriptor defines all the properties of a category of fluid particle and is the basic building block of the fluid.  
The following mainly explains the important features or parameters; for more detailed parameters, check the Tooltips in the Inspector panel.

### Sprite
Configuring a suitable Sprite for the fluid particles is very important; it determines the fusion effect of the fluid particles, which ultimately determines the overall visual look of the fluid.  
The key to the texture lies in the design of its transparency. It's recommended to use an SDF-like texture with high transparency in the center and low transparency at the edges.  
If you want softer edges, you can apply a Gaussian blur to the texture. If you want sharper edges, use a hard-edged texture.  
The sprite can be a texture of its own, one cell of a sheet whose `Sprite Mode` is `Multiple`, or packed into a Sprite Atlas. In an atlas, turn off `Allow Rotation` and `Tight Packing` (both are on in a new atlas); otherwise parts of neighboring sprites may show up in the particles, or the sprite may be turned, and the Console warns about it once.
#### Particle Material
The descriptor's `Material` is required, but only **CPU mode** uses it. GPU mode draws with the plugin's own shader and ignores this material, so changes made on it don't show up there.  
In a new material with the plugin's shader `Custom/URP/2D/Liquid2DParticle`, `Enable GPU Instancing` doesn't matter, except for materials loaded from an AssetBundle or Addressables: tick it on those. A shader of your own has to support GPU Instancing, and the material needs it ticked. Where it is needed but off, the liquid is missing in builds, while the editor looks fine. To use sprites from a sheet or an atlas with it, sample them with `_SpriteUV`, `_SpriteUVClamp` and `_SpriteQuad` the way `Liquid2DParticle.shader` does.
#### Texture Transparency
The stacking and clipping of transparency between particles is the key to achieving particle fusion.  
Combined with the blur effect, it can produce a more natural fluid look. If the texture already fuses well on its own, you can turn the blur off, but that does not improve performance (see [Blur](#blur)).  
Note that the particle texture doesn't care whether the transparent region extends beyond the texture boundary; extending beyond it actually lets particles fuse sooner.  
Suppose you use a circular texture whose boundary is transparent; then particles will travel some distance after touching before they start to fuse.  
But suppose the texture boundary has a transparency of 0.6; then particles will start to fuse as soon as they touch.  
![](Documents/sp_1.png)

### Particle Size and Rendering
In the pure-data model, fluid particles **no longer use Unity colliders**. The size of a particle is determined by two parameters on the descriptor:
- `Radius`: The **physical radius** (world units). It affects collisions, color mixing on contact, buoyancy and the drawn size. It doesn't change how densely particles pack: spacing follows `Target Density` on `Liquid2DPhysicsConfig` and the material's `TargetDensityScale`, and the neighbor range is `Smoothing Radius`.
- `RenderScale`: The **render multiplier**. The visual diameter drawn = `Radius × 2 × RenderScale`.

`RenderScale` is usually set much larger than the physical radius (default 4), so that adjacent particles' textures overlap substantially, producing a smooth metaball fusion effect.  
If the visual size is too small, you'll see gaps between particles; too large, and the fluid will look overly "gloopy." Adjust it together with the Sprite's transparency design to tune the fusion feel.  
![](Documents/co_1.png)

### Material (Physics)
The `Material` (`Liquid2DParticleMaterial`) on the descriptor defines the physical behavior of this category of particle. By differentiating the parameters, you can simulate water, lava, foam, sand, and other different media.  
Key parameters (for more details, see the Inspector Tooltips):
- `Mass`: Mass. Affects the response to forces and the initial ejection speed (initial speed = impulse / mass).
- `Viscosity`: Viscosity. The larger it is, the thicker and slower-flowing the fluid. Low for water, high for lava.
- `Cohesion`: Cohesion / surface tension. The larger it is, the more easily particles clump together and form droplets. High for foam, 0 for sand.
- `Friction`: Friction. Tangential damping when in contact with a collider; sand uses a higher value to pile up at an angle of repose.
- `Restitution`: Restitution. The strength of the normal bounce when colliding with a collider.
- `GravityScale`: Gravity scale. 1 = normal fall, 0 = suspended, **negative = floats upward** (good for foam).
- `Density`: The fluid's mass density, **used specifically for Archimedean buoyancy comparison** (an object floats if its density is less than this value). Independent of the packing density.
- `TargetDensityScale` / `NearPressureMultiplierScale`: Scale the global target density and near-pressure respectively, used to fine-tune a single category of particle's packing tightness and short-range repulsion.

The material has several built-in presets — **Water / Lava / Foam / Sand**: pick one in the `Material Preset` dropdown of the descriptor Inspector, which overwrites every field of `Material` (undoable), then tweak. Water has low viscosity and low tension; lava has high viscosity, high mass, and high density; foam has high tension and low gravity; sand has high friction and zero tension.  
![](Documents/pm_1.png)

### Color Mode (Simple / Gradient)
The `Color Mode` on the descriptor's `RenderSettings` decides **where the base color each particle writes into the fluid texture comes from**, with two modes:
- **Simple (default)**: Uses a single `Color` (HDR supported), with runtime [Mix Colors](#mix-colors) applied on top. This is the original behavior.
- **Gradient**: Colors each particle by sampling an HDR gradient in real time based on the particle's **physical scalar** (speed / density / impact), used to express dynamic colors such as flow, foam, and translucent wave crests. In this mode `Color` is **not used** and it **does not participate in runtime color mixing** (the color is recomputed each frame from the physical quantity).  

![](Documents/cm_1.png)

> [!NOTE]
> The color mode is a **per-particle, per-descriptor-category** setting, and forms a separate layer from the Renderer Feature's [Opacity](#opacity): this decides the particle's **own** color, while the Feature then applies uniform post-processing over the whole body of fluid.

#### Gradient Source
In Gradient mode, `Gradient Source` decides which physical scalar `t` (0→1) is used to sample the gradient from its left end to its right end. The 5 sources cover the two major needs of "flow feel" and "foam":

| Source | Meaning of scalar `t` | Typical use |
| --- | --- | --- |
| **Speed** | Normalized speed magnitude (`Speed Min~Max`) | The faster the flow, the more the color leans toward the right end of the gradient, expressing flow speed / impact feel |
| **Density** | Current density deficit (static, only looks at the current density) | The surface **always has a layer** (e.g. the white on the surface of milk foam), interior → left end |
| **DensityWithImpact** | Density gate × impact (density rise rate) | Foams only where the surface neighborhood is **rapidly compacted** (the white foam of a breaking wave), can persist then fade |
| **DensityWithSpeed** | Density gate × speed (formerly FoamWithSpeed) | Near the surface, the **faster the motion the more it foams**, can persist then fade |
| **Impact** | Pure impact (no density gate) | Rapid compaction **anywhere** (including inside the fluid) turns the whole thing white |

Among these, `Density` (static) suits an "always-present surface color"; `DensityWithImpact` / `DensityWithSpeed` / `Impact` are **dynamic foam** — "generate → accumulate then fade by persistence" — able to express the process of "air being entrained then gradually escaping."

#### Main Parameters
- **`Color Gradient`**: The HDR color gradient, sampled by `t` from left (0) to right (1). The gradient's own **alpha** is used as the distance-field coverage (which determines the fluid's shape). The editor adds the **right-click copy / paste** that native HDR gradients lack.
- **`Gradient Opacity`**: An **independent opacity curve** (a constant 1 by default, zero cost). Sampled by the same `t` as the color, it only affects the **final rendered opacity** and does not change the fluid's shape (decoupled from the gradient alpha). Useful for opacity that varies dynamically by scalar, such as "translucent wave crests, opaque lower body of water."  
  ![](Documents/cm_1.gif)
- **`Speed Min` / `Speed Max`**: The speed normalization bounds for the `Speed` and `DensityWithSpeed` modes (world units/s).
- **`Foam Start` / `Foam End`**: The density-region gate for the three `Density`-family modes. ⚠ `Foam Start` should sit just **below your interior / water-bottom density ratio** (the water bottom is usually ≈1.0, use 0.95~1.0) to exclude the interior; `Foam End` is below the surface density (usually ≈0.9, use 0.8~0.9). You can first use `Density` mode with a gradient to observe the density distribution and locate these.
- **`Impact Strength`**: The impact sensitivity for `DensityWithImpact` / `Impact`; the larger it is, the more easily it foams (typically 8~60).
- **`Impact Rise Min`**: Impact dead zone; subtracts a lower bound on the rise rate to exclude "barely changing" slight-disturbance pseudo-impacts (avoiding pseudo-whitening that looks like a shockwave).
- **`Foam Persistence`**: Foam persistence (seconds, a time constant). After being generated, it gradually fades over this duration even if it is no longer produced: sea foam ≈0.4~1.2, milk / dishwashing foam ≈3~8, beer head ≈8~20; 0 = not persistent. Used only by the 3 dynamic sources.
- **`Foam Persistence Curve`**: A curve that remaps persistence by **surfaceness** (a multiplier, a constant 1 by default). X = surfaceness (0 = water bottom / 1 = water surface), Y = the multiplier applied to `Foam Persistence`. Used for "**persistent foam at the surface, fast-dissipating foam at the bottom**" — give a small value at the left end and a large value at the right end.
- **`Gradient Smoothing`**: Gradient temporal smoothing (independent per fluid, 0.93 by default). Applies a per-frame EMA smoothing to the density and speed used for rendering, eliminating color flicker caused by the SPH's frame-to-frame jitter; the larger it is, the smoother but the slower the response. Does not affect physics.

> [!TIP]
> All the Gradient parameters above **only affect the visualization of color / opacity and do not change the physics**. When `Gradient Opacity` and `Foam Persistence Curve` are a constant 1 (the default), the entire chain has zero cost and won't slow down existing assets.

#### Examples
- **Speed**: Changes color with flow speed, reinforcing the flow feel.  
  ![](Documents/cm_2.gif)
- **Density**: The surface always has a layer of foam / white edge (e.g. milk foam).  
  ![](Documents/cm_3.gif)
- **DensityWithImpact / Impact**: Foams where struck / impacted, fading by persistence once at rest (sea foam).  
  ![](Documents/cm_4.gif)
- **DensityWithSpeed**: The faster the motion the more it foams, fading by persistence once at rest (sea foam).  
  ![](Documents/cm_5.gif)

### Mix Colors
> [!NOTE]
> Runtime color mixing **only takes effect when `Color Mode = Simple`**. In `Gradient` mode the color is recomputed each frame from physical quantities and does not participate in mixing.

By enabling `Mix Colors` in the descriptor's `MixSettings`, you can let fluid particles of different colors mix their colors.  
Both particles must have `Mix Colors` enabled to mix when they meet and change their own colors. They go on mixing as long as they touch, also at rest.  
![](Documents/mc_1.gif)

Depending on the configuration, you can control the mixing speed and other behaviors:
- `MixColorsSpeed`: Mixing speed (0 = no mixing, 1 = instant mixing).
- `MixColorsWithMovement`: Whether to accelerate mixing based on particle movement (the faster the movement, the faster the mixing).

![](Documents/mc_2.png)

> Color mixing is done by the **solver's internal neighbor query** (i.e. reusing the spatial structure already built by the SPH to mix colors between adjacent particles), and **no longer relies on Unity's physics engine contact callbacks**, so there's no longer any need to enable `Reuse Collision Callbacks`.  
> The color algorithm used for mixing is controlled globally by `Liquid2DPhysicsConfig`'s `ColorMixMode`, with three options:
> - `Oklab` (default): Mixing in a perceptually uniform color space, with natural color transitions.
> - `Ryb`: RYB pigment color-wheel mixing (blue + yellow = green), simulating real pigments.
> - `LinearRgb`: Linear RGB arithmetic mean (blue + yellow = gray).

## 🧱 Scene Collision and Blocking
The new system uses **custom colliders** to let scene objects block the fluid's flow, replacing the original Unity `Collider2D`. Objects that already have a `Collider2D` need just one extra component; see [Using Unity's Colliders Directly](#using-unitys-colliders-directly).

### Liquid2DCollider
On objects that need to block fluid, such as baffles, pipes, containers, and terrain, simply add the corresponding collider component (menu `Liquid 2D/Colliders/...`):
- `Liquid2DBoxCollider`: A rectangular box (supports rotated OBB), with the field `size`.
- `Liquid2DCircleCollider`: A circle, with the field `radius`.
- `Liquid2DCapsuleCollider`: A capsule, with the fields `length` and `radius`.
- `Liquid2DPolygonCollider`: A polygon, with the fields `points` and `closed`. `closed = true` is a solid convex polygon; `closed = false` is a double-sided thin-wall polyline, suitable for complex terrain.

The collider's size is affected by the object's scale, and the collider follows when the object moves / rotates.  
Additionally, `Liquid2DEdgeCollider` / `Liquid2DCustomCollider` / `Liquid2DMeshCollider`, etc. are provided, which can bridge existing Unity collider shapes such as `EdgeCollider2D` / `CustomCollider2D`.  
![](Documents/collider_1.png)

> [!TIP]
> Each collider has an optional list of `nameTag`s: when left empty it applies to **all** particles; when filled in it **only blocks particle groups matching ANY tag in the list** (multiple tags allowed; matching any one applies).  
> This lets you create effects like "certain fluids can pass through certain objects."  
> Note: limited by the `int` bitmask, the number of distinct `nameTag`s globally is capped at 32 (the empty tag counts as one); tags beyond that are ignored and log a one-time warning.

### Using Unity's Colliders Directly
If an object already has a Unity `Collider2D`, there is no need to set up its shape again: add `Liquid2DUnityCollider` (menu `Liquid 2D/Colliders/Liquid 2D Unity Collider`) to **the same object**, and the fluid follows Unity's outline.
- All eight types work: Box, Circle, Capsule, Polygon, Edge, Composite, Tilemap and Custom. Every collider on the object counts, with its `Offset`, scale and `Edge Radius`.
- Shapes changed at runtime (sizes, `Tilemap.SetTile`, another sprite) are picked up automatically; there is nothing to refresh by hand.
- Triggers, disabled colliders and colliders on a `Rigidbody2D` with `Simulated` off do not block the fluid. Child objects are not read.
- Unity's layer collision matrix and Effectors (such as one-way platforms) are ignored. To let a certain fluid pass through, use the collider's `nameTag` list.
- On an object without a `Collider2D`, the physics shape of the `SpriteRenderer`'s sprite is used (`Custom Physics Shape` in the Sprite Editor), including `Flip`, `Sliced` and `Tiled`. It blocks the fluid even while the sprite is hidden; disable this component if it should not.

> [!TIP]
> Use a Tilemap together with a `CompositeCollider2D`:
> 1. Add a `CompositeCollider2D` and set its `Geometry Type` to `Polygons`. Set the `Rigidbody2D` that is added along with it to `Static`, or the terrain falls.
> 2. Merge the `TilemapCollider2D` into it: in Unity 6 set `Composite Operation` to `Merge`, in 2022.3 tick `Used By Composite`.
> 3. Put `Liquid2DUnityCollider` on the object that has the `CompositeCollider2D`.
>
> The default, `Outlines`, is only an edge with no thickness around empty space, so very fast fluid can get through it. A Tilemap without a `CompositeCollider2D` works too, but with many tiles every change to a tile causes a hitch, and fluid can get stuck inside where the shapes of tiles overlap.

### Collider Interaction Mode (Push / Submerge)
Every collider can switch between two interaction modes via the `Collider Mode` field, which decides how fluid particles behave when they meet it:
- **Push (default)**: The collider continuously ejects fluid particles outside its body, and particles **cannot penetrate** it. Suitable for baffles, pipes, fluid containers, terrain, and other objects that must strictly block the fluid; this is also the original default behavior.
- **Submerge**: Fluid particles can **pass through** the collider's interior. When the collider is static, the fluid naturally "covers" it; when the collider moves, it displaces the surrounding fluid by its velocity to produce splashes and ripples, while **preserving two-way coupling** (the collider still receives the fluid's drag and buoyancy). Visually the fluid "submerges / covers" the collider, which suits floating or sinking debris and gives a more natural entering-the-water look.  
![](Documents/collider_mode_1.gif)

In Submerge mode, an extra set of dedicated parameters is provided to fine-tune its interaction with the fluid (effective only in this mode):
- `Submerge Coupling`: Displacement-coupling strength (0~1, default 0.25). While moving, the collider pushes the fluid it covers toward the **opposite of its own velocity**, so the water flows around the body — a "position exchange" between the body and the water (a rising body: front fluid yields downward / outward, rear backfills). Ramped in by collider speed, so a **still collider does not disturb the fluid**. Purely dissipative and stable; 0.15~0.4 recommended.
- `Submerge Splash Strength`: Splash strength (default 1, 0 = no splash). Above the threshold below, it injects extra velocity **nonlinearly** along the opposite of the collider's velocity to create spray (e.g. slamming down into the surface sprays water up). It only takes effect during the transient high-speed impact and does not affect floating stability.
- `Submerge Splash Threshold`: Splash onset speed threshold (world units/s, default 4). The collider only splashes above this speed — set it **above** the speed of a force-field disturbance on a floating body and **below** a free-fall impact onto the surface. It is also the reference speed for the velocity-coupling ramp.
- `Submerge Splash Range`: Splash ramp speed range (world units/s, default 6). The speed range over which splash strength ramps from 0 to full; smaller reaches the strongest splash sooner.
- `Submerge Fluid Density Threshold`: Fluid-density threshold for applying force (fraction of rest density, default 0.4, 0 = no filtering). Only fluid particles whose SPH density exceeds this value receive the displacement / splash force — dense water bodies / surfaces are at high density and get normal force, while isolated airborne droplets are at low density and get none, preventing an object in the air from flinging nearby droplets. A free surface is ≈0.5 and an isolated droplet ≈0.1~0.2; 0.35~0.45 lets surface splashes through while blocking lone droplets.

> [!TIP]
> Submerge mode is usually used together with the [Liquid2DRigidbodyBridge component](#liquid2drigidbodybridge-component), giving more natural two-way interactions such as objects sinking into / floating out of the water surface or being washed away by the flow.

## 🤝 Two-Way Coupling (Fluid ↔ Rigidbody)
Fluid can not only be blocked by scene objects but can in turn push the `Rigidbody2D` in the scene, achieving two-way interactions such as wash-away and floating.

### Liquid2DRigidbodyBridge Component
On an object with a `Rigidbody2D`, attach a `Liquid2DCollider` (any shape) and a `Liquid2DRigidbodyBridge` component, and that collider becomes a **dynamic collider** that bridges the reaction force applied by the fluid to the rigidbody.  
![](Documents/coupling_1.gif)

Main parameters:
- **Wash-away (relative-velocity drag)**
  - `dragCoefficient`: Drag coefficient; the larger it is, the more easily it is washed away by the fluid. When the fluid is at rest, this force ≈ 0, so it won't push the object for no reason.
  - `applyTorque`: Apply force at the contact center of mass to produce torque (so the object tumbles with the fluid).
  - `maxSpeedChange`: The upper limit of the velocity change per step, preventing sudden over-acceleration.
- **Buoyancy (Archimedes' principle)**
  - `useBuoyancy`: Enable buoyancy.
  - `bodyVolume`: The object's volume (2D area); when 0, it is automatically computed from the child collider shapes. Edges without thickness (`EdgeCollider2D`, or a `CompositeCollider2D` with `Geometry Type` set to `Outlines`) have no area and thus no buoyancy: use `Polygons` instead, or enter the volume here.
    - When several colliders of one body **overlap**, the automatic volume is too large (the pieces' areas are added up); enter it by hand.
  - `fullSubmersionContacts`: The number of contact particles required to be considered "fully submerged."
  - `submergedLinearDrag` / `submergedAngularDrag`: The linear / angular damping when submerged.

> [!TIP]
> Buoyancy only counts fluid particles in contact **below** the object, to avoid fluid on top "launching" a light object away.  
> The object's density (`Rigidbody2D`'s mass / volume) compared with the fluid material's `Density` determines whether it floats or sinks.

## 🧲 Force Fields
A force field can apply an additional force to fluid particles within its range, used to create attractors, repellers, vortices, drains, and similar effects.  
Add the `Liquid 2D/Physics/Force Fields/Liquid 2D Radial Force Field` component (`Liquid2DRadialForceField`), which acts continuously centered on the object's position.  
![](Documents/forcefield_1.gif)

Main parameters:
- `radius`: The force field's radius of effect.
- `strength`: The force field's strength (> 0 attracts, < 0 repels).
- `swirlStrength`: Tangential swirl strength (> 0 clockwise, < 0 counterclockwise).
- `velocityDamping`: The velocity damping coefficient within the range.
- `gravityAttenuation`: Gravity attenuation inside the force field (making particles more easily dominated by the field).
- `falloff` / `forceMode`: The falloff exponent and mode of the force over distance (`Falloff` / `Constant`).
- `nameTag`: When empty it acts on all particles; when filled in it only acts on the matching particle group.

> [!TIP]
> The plugin also provides `Liquid2DMouseInteractor`, a subclass of the force field that can attract / repel fluid in real time with the mouse (LMB pulls, RMB pushes) or touch (one finger pulls, two fingers push; touch wins while fingers are down), convenient for debugging and interaction.

## 💀 Dead Zones and Boundaries
Use the `Liquid 2D/Gameplay/Liquid 2D Dead Zone` component (`Liquid2DDeadZone`) to mark out a region in the scene to **recycle particles**, replacing the old Unity physics trigger approach and preventing particles that flow off-screen from piling up indefinitely.  
Main parameters:
- `shape`: The region shape (Box / Circle / Capsule / Polygon), with `size` / `radius` / `length` / `points`.
- `boundsMode`: `false` destroys particles that **enter** the region; `true` destroys particles that **leave** the region (outside it), which can be used as an active boundary.
- `nameTag`: Only recycles the particle group matching the tag.

Additionally, a `Liquid2DBounds` collider is provided, which can be used as a closed boundary to keep fluid within a certain range.

## 📏 Fluid Sensors
The `Liquid 2D/Gameplay/Liquid 2D Sensor` component (`Liquid2DSensor`) measures **how much fluid is in an area** and raises events when fluid enters, when the area is empty again, and when it fills up to a set ratio. Use it for pouring, catching and level-switch gameplay.  
Demo scene `8 Sensor`: water pours into a cup; when it is full, the lamp lights up, the water stops and the plug is pulled; once it has drained, the lamp goes out, the plug is back and the water pours again. All of it is wired with events, without a script.

The shape of the area is set up like that of a dead zone (`shape` with `size` / `radius` / `length` / `points`), and it moves, rotates and scales with its object. Make it cover the **inside** of the cup. Its width and height are best kept between a few and thirty-odd particle diameters: smaller is inaccurate, and in a larger one scattered drops are overestimated, so split big pools into several sensors. The other parameters:
- `Name Tags`: Count only the fluids with these tags (several are allowed); empty counts everything. As with colliders, there can be at most 32 different tags in total.
- `Threshold`: The set ratio. `On Threshold Reached` fires when the fill ratio reaches it.
- `Hysteresis`: Once reached, the fill ratio must drop this far below the set ratio before `On Threshold Lost` fires, so the events don't keep toggling while the surface sways. Keep it below `Threshold`, or the event only fires once the area is empty.
- `Events`: The two above, plus `On Liquid Entered` (an empty area now has fluid) and `On Liquid Emptied` (not a single particle is left). Fluids with friction (lava, sand) may leave some behind at the bottom of the cup; use `On Threshold Lost` for them.

You can also read it and subscribe from code:
```csharp
using Fs.Liquid2D;
using UnityEngine;

var sensor = GetComponent<Liquid2DSensor>();
float ratio = sensor.FillRatio;                       // fill ratio, 0 to 1
int total = sensor.ParticleCount;                     // particles in the area
int water = sensor.GetParticleCount(waterDescriptor); // particles of one fluid; pass its descriptor
if (sensor.TryGetSurfaceHeight(out float y)) { }      // world Y of the surface; false when there is none
sensor.OnThresholdReached.AddListener(() => Debug.Log("Full"));
```

- The fill ratio is the part of the area covered by fluid, not something derived from the particle count; with the fluid at rest it is usually within 5 percentage points.
- The surface height is accurate to 1/32 of the area's height. Splashed drops and a thin falling stream don't count as the surface; with an object in the water that is wider than half the area, the surface may be reported below the object.
- It works in both solve modes. In CPU mode the result is ready in the same step; in GPU mode it is a few frames late (usually 1–3), the main thread doesn't wait for the GPU, and `GpuReadbackToStore` is not needed.
- Disabling the component resets everything to zero without raising events; calling `ClearAll`, or the last particle disappearing, resets it and raises them.
- With the object selected, the Scene view draws the area; in Play mode it also draws the surface and shows the fill ratio.

## ⛲ Particle Spawner Setup Guide
The `Liquid2DSpawner` particle spawner is used to generate fluid particles, similar to a water pipe or fountain. To fill an area in one go, use `Liquid2DRegionSpawner` (menu `Liquid 2D/Gameplay/Liquid 2D Region Spawner`); with `Refill Enabled` on, it keeps the area topped up.  
The following mainly explains the important features or parameters; for more detailed parameters, check the Tooltips in the Inspector panel.

### Controlling Ejection
Through the parameters you can control the flow and force of the ejected particles:
- `flowRate` / `flowRateFactor`: The flow rate (particles / second) and its adjustment factor.
- `ejectForce` / `ejectForceFactor` / `ejectForceRandomRange`: The ejection force magnitude, factor, and random range (a factor).
- `nozzleWidth`: The nozzle width; when batch-spawning, particles are distributed evenly in layers across the width.
- `sizeRandomRange`: The random range of particle size, a factor on the descriptor's `Radius`. Two equal values give a fixed factor, e.g. (2, 2) always doubles it; (0, 0) counts as not set. The ejection force range works the same way.

#### Spawn Particle Descriptor List
You can configure multiple `Liquid2DParticleConfig` entries in `Liquid Particles`, each containing a **descriptor**, a **weight**, and an optional **lifetime** override. Each time a particle is spawned, a descriptor is chosen at random according to the weights.  
![](Documents/ls_2.png)

This lets you use more diverse particles to simulate more complex fluids, such as lava. They are usually a non-uniform mix of red, orange, and yellow particles.  
![](Documents/ls_3.gif)

As for tips on configuring lava, here I set `Cutoff` to 0.14 so that the fluid retains more of the low-transparency parts.  
Then enable the `Distort` effect. This way you'll see the near-transparent parts of the lava fluid's edges refract and distort the background, similar to a steaming-hot effect.

### Swing and Path Movement
To simulate a moving water pipe / fountain, the spawner supports nozzle swing and movement along a path:
- `swingAngleRange` / `swingSpeed`: The swing angle range and speed of the ejection direction.
- `moveEnabled` / `moveMode` (`Once` / `Loop` / `PingPong`) / `moveSpeed` / `waypoints`: Make the spawner move along a set of waypoints.

### Controlling the Spawner from Timeline
Available when the project has the Timeline package (`com.unity.timeline`); everything else works without it.
1. In the Timeline window click `+`, choose `Liquid 2D/Liquid 2D Spawner Track`, and drag the spawner onto the track. Turning off the spawner's `Start On Awake` is recommended.
2. Right-click the track and add a `Liquid 2D Spawner Clip`. The spawner sprays during the clip and stops outside it, without waiting for the start delay.

- `Factors` on the clip holds `Flow Rate Factor` and `Eject Force Factor`. During the clip they replace the spawner's own factors of the same name, and they can be keyframed. Overlapping clips blend smoothly without restarting the spray; with ease in and out on a clip, the flow rises from 0 and falls back to 0.
- When the Timeline stops, pauses or ends (also with `Wrap Mode` set to `Hold`), spraying stops and both factors return to their values from before the clip.
- The spawner's `Duration` and `Max Spawn Count` still apply: once it has stopped by itself it stays off for the rest of the clip and starts again with the next clip, the next `Loop`, or when the Timeline resumes from a pause. The count is a running total; call `ResetSpawnCount()` to start it over.
- Starts and stops are off by one physics step at most, or by up to one frame when the frame rate is below the physics rate.
- If several tracks or Directors are bound to one spawner, the one whose clip started first controls it until that clip ends.
- It sprays in Play mode only. Previewing or scrubbing in edit mode neither sprays nor changes the scene.
- To pause, use `director.Pause()`. With the speed set to 0 (`GetRootPlayable(0).SetSpeed(0)`) the Timeline still counts as playing, so the spray goes on. The same happens when a parent Timeline is held at its end by `Hold` while the Timeline nested in it isn't finished, and when `Update Method` is `Manual` and `Evaluate()` is no longer called. In `Manual`, call `Play()` once first, or nothing sprays.

Without Timeline, a script can call `StartSpawnImmediately()` to skip the start delay. It takes no parameters, so it can also be picked directly in the events of buttons and other components.

## 💾 Initial Fluid and Snapshots

### Fluid That Is There from the Start
The `Liquid 2D/Gameplay/Liquid 2D Initial Particles` component (`Liquid2DInitialParticles`) spawns a particle asset (`Liquid2DParticleAsset`) laid out in advance, in any shape. The particles are placed by the object's position, rotation and mirroring at the moment of spawning.  
The easiest way to make an asset: enter Play mode, let the fluid settle the way you want it and click `Save Current Liquid as Asset…` in the component's Inspector; after leaving Play mode, drag the asset onto `Particles` and turn off the spawners the fluid came from, or it will be there twice in Play mode. You can also fill it from a script with `Liquid2DParticleAsset.SetParticles`; place neighbors `descriptor.Material.GetRestSpacing(Liquid2DSimulation.Params.TargetDensity)` apart and the fluid won't burst apart at the start (read it in `Start` or later; in `Awake` the `Liquid2DPhysicsConfig` may not have been applied yet).

- The component spawns in `Start`. If you restore a snapshot on a scene change, the initial fluid is replaced rather than doubled. To control it yourself, disable the component and call `Spawn()`; calling it again first removes what the previous call spawned. `Clear()` removes only what the component spawned.
- In GPU mode, when `Spawn()` is called while the game is paused (`timeScale = 0`), the picture changes only after it resumes. To replace the fluid at once while paused, restore a snapshot.
- Scaling the object only spreads the particles apart and doesn't change their size, so it is usually best left at 1.

### Snapshots: Save Games and Level Resets
`CaptureSnapshot` captures all the fluid as it is now, and `RestoreSnapshot` brings it back at any time, as often as you like. Positions, velocities, colors, sizes, remaining lifetimes and foam are the same as when it was captured, and the picture changes in the same frame without flickering.

```csharp
using System.IO;
using Fs.Liquid2D;
using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    [SerializeField] private Liquid2DParticleDescriptor[] _liquids; // every descriptor used in the game
    private Liquid2DParticleSnapshot _snapshot;
    private static string FilePath => Path.Combine(Application.persistentDataPath, "liquid.bytes");

    // Checkpoint: kept in memory.
    public void Save() => Liquid2DSimulation.Instance.CaptureSnapshot(s => { if (s != null) _snapshot = s; });
    public void Load() { if (_snapshot != null) Liquid2DSimulation.Instance.RestoreSnapshot(_snapshot); }

    // Save file: write it in the callback. In GPU mode the snapshot isn't there yet when this method returns.
    public void SaveToFile() => Liquid2DSimulation.Instance.CaptureSnapshot(s => { if (s != null) File.WriteAllBytes(FilePath, s.ToBytes()); });
    public void LoadFromFile() => Liquid2DSimulation.Instance.RestoreSnapshot(Liquid2DParticleSnapshot.FromBytes(File.ReadAllBytes(FilePath), _liquids));
}
```

- In GPU mode the callback comes a few frames later (usually 1 to 3), but the contents are those of the moment of the call, and the main thread doesn't wait for the GPU. The callback gets `null` if the data couldn't be read.
- When saving in `OnApplicationPause` or `OnApplicationQuit` there may be no next frame: pass `waitForGpu: true`, and the main thread waits for the GPU and calls back right away (WebGPU can't wait). Earlier captures that haven't called back yet are delivered first, in order, so when they all write the same file, the newest one is what remains.
- A snapshot holds **the fluid only**. Save rigidbodies, spawners, random numbers and solver parameters yourself. After a restore, a `Liquid2DRegionSpawner` with `Refill Enabled` on takes its regions for empty and fills them again, so leave it off in scenes that restore snapshots.
- **Loading a save on a scene change**: restore in `SceneManager.sceneLoaded`, after `yield return SceneManager.LoadSceneAsync(…)`, or in the `Awake` or `Start` of the new scene's scripts. The restored fluid isn't cleared by the scene change, and the new scene's initial fluid (`Liquid2DInitialParticles`, `Spawn On Start` of `Liquid2DRegionSpawner`) isn't added on top. `SceneManager.LoadScene` only switches scenes in the next frame, so don't restore right after calling it: that fluid would be cleared.
- The restored particles are new ones; all earlier handles become stale.
- The bytes store descriptors by asset name only: give your fluids different names, and don't rename them once saves exist. If a descriptor is missing when loading, that fluid is skipped with a warning; damaged data, or data saved by a newer version of the plugin, throws `System.IO.InvalidDataException`. A particle takes 60 bytes, so 10,000 take about 600 KB; compress them yourself if needed.

## 👁 Previewing Fluid without Play Mode (Editor Scripts)
`Liquid2DEditorPreview` runs the simulation on the open scenes in edit mode and shows it in the Scene and Game views; Pro's Preview Liquid panel is built on it. It exists in the editor only, so put your script in an `Editor` folder. The scene isn't changed, and stopping puts everything back.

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
        if (!Liquid2DEditorPreview.Start()) return; // no preview in Play mode or Prefab Mode
        _last = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!Liquid2DEditorPreview.IsRunning) { EditorApplication.update -= Tick; return; } // it stops by itself on saving, scene changes and entering Play mode
        double now = EditorApplication.timeSinceStartup;
        Liquid2DEditorPreview.Advance((float)(now - _last));
        _last = now;
    }
}
```


## 🚀 Performance Optimization Guide (Physics)
The following measures help you get the best performance at different scales.

### Liquid2DPhysicsConfig Component
The `Liquid2DPhysicsConfig` component (menu `Liquid 2D/Systems/Liquid 2D Physics Config`) centrally manages the solver's global parameters, solve mode, particle cap, physics step, and more, and applies them automatically on `Awake`. Just attach it to any persistent object in the scene.  
For more detailed parameter explanations, see the Inspector Tooltip of each field.

> [!IMPORTANT]
> These settings are written to static fields and are **global**: they carry over to scenes loaded later that have no `Liquid2DPhysicsConfig`. Keep one auto-applying component per scene; with more than one, the last to run wins and a warning is logged.

### Choosing CPU / GPU Solve Mode
The component's `Mode` field decides the solve platform. **GPU mode is recommended unless you have a clear reason not to; for entry-level phones with only two or three thousand particles, try CPU mode first** (see [Benchmarks](#benchmarks)).
- **GPU mode (default, recommended)**: Driven by Compute Shaders, with particle data resident on the GPU, performing far better than CPU mode and easily reaching tens of thousands of particles. When the platform doesn't support Compute Shaders, it automatically falls back to CPU mode.
- **CPU mode**: Driven by the Job System + Burst, suitable for platforms that truly cannot use Compute Shaders, or debugging scenarios where you need to reliably read CPU-side particle data.

> [!WARNING]
> In GPU mode, particle data is resident on the GPU and the **CPU-side data is stale by default**. For the API on `Liquid2DSimulation.Instance` this means:  
> - Works as usual: `Spawn`, `Despawn`, `ClearAll`, `IsAlive`, `CaptureSnapshot`, `RestoreSnapshot`, alive-count statistics; and to change existing particles, `SetPosition`, `SetVelocity`, `AddVelocity`, `SetColor` (from the next physics step on) and `SetLifetime` (seconds left from now; 0 means it never expires, so use `Despawn` to remove a particle at once).  
> - Returns old values: `GetPosition`, `GetVelocity`, `Store.GetColor`. While `Liquid2DDebugGizmos` is shown in the editor, the data is read back automatically, so the values are up to date but the frame rate drops. Builds don't do this, so don't rely on what you see in the editor.  
> - Has no effect: `SetPosition`, `SetVelocity`, `AddVelocity` and `SetColor` on `Store`. Use the methods of the same names on `Liquid2DSimulation.Instance`, which work in both modes. To push all the particles in an area, a [force field](#-force-fields) component is easier.  
> - To know how much fluid is in an area or how high its surface is, there is no need to read particles: use the [fluid sensor](#-fluid-sensors) component, which also works in GPU mode.  
>
> If you really need to read this data in GPU mode, you can enable `GpuReadbackToStore`, but this incurs a **synchronous GPU→CPU stall** with significant overhead, so **keep it off in production**.  
> Rendering (the Renderer Feature) reads the GPU buffers directly and is unaffected by this.

### Benchmarks
Measured in a Win64 Player: i7-10700K + RTX 3080, Direct3D 12, 1920×1080 window, VSync off with no frame cap, Unity 6000.3. The scene uses DevScene's render settings, with N particles resting in a filled container; fixed step 0.02 s, 3 substeps. Each tier warms up for 3 seconds and is timed for 5 seconds; the table shows the median of 3 runs. The desktop and WebGPU numbers predate 1.6.0 and have not been measured again since.

| Particles | GPU mode | CPU mode |
| ---: | ---: | ---: |
| 2,000 | 1141 fps | 917 fps |
| 5,000 | 1130 fps | 652 fps |
| 10,000 | 1130 fps | 337 fps |
| 20,000 | 1089 fps | 129 fps |
| 40,000 | 1060 fps | 15 fps (slow motion) |
| 80,000 | 983 fps | — |
| 160,000 | 870 fps | — |

- In GPU mode the main thread still takes only about 0.45 ms per frame at 160,000 particles.
- CPU mode's cost is mostly the SPH solve and rises quickly with particle count. At 40,000 particles the frame rate is already below about 17 fps, so `MaxStepsPerFrame` starts skipping physics steps and the fluid moves in slow motion. Higher tiers are not run once the frame rate drops below 15 fps (shown as "—").
- These numbers are for resting particles on a high-end desktop and only indicate the order of magnitude. Real frame rates depend on your scene and target hardware, so measure on the target device.
- WebGPU (experimental, Chrome on the same machine, 960×600 canvas, browser capped at 60 fps, for reference only): GPU mode holds 60 fps from 2,000 to 160,000 particles, with the main thread at about 2.3 ms per frame. CPU mode runs at about 47 fps with 2,000 particles and about 7 fps with 5,000, because jobs run on a single thread on the web. WebGL without WebGPU falls back to CPU mode and is only suitable for a few thousand particles.
- Android devices (Firebase Test Lab, Game Loop, Unity 6000.3, Vulkan, full screen at about 2340×1080, same benchmark scene as above, for reference only):

  | Device (GPU) | GPU mode | CPU mode |
  | --- | --- | --- |
  | Galaxy S24 (Adreno 750) | 30 fps (the device's frame cap) from 2,000 to 160,000 particles | 30 fps at 10,000, about 20 fps at 20,000, about 8 fps at 40,000 |
  | Pixel 9 (Mali-G715) | 30 fps (the device's frame cap) from 2,000 to 80,000 particles, about 27 fps at 160,000 | 30 fps at 5,000, about 25 fps at 10,000, 8.5 fps at 20,000 |
  | Galaxy A54 5G (Mali-G68) | about 59 fps from 2,000 to 20,000 (the device's frame cap is 60), 37 fps at 40,000, 14 fps at 80,000 | about 53 fps at 5,000, 15 fps at 10,000, 7.5 fps at 20,000 |
  | Galaxy A32 (Mali-G52) | about 29 fps at 2,000, 26 fps at 5,000, 22 fps at 10,000, 14 fps at 20,000 | about 31 fps at 2,000, 10.5 fps at 5,000 |
  | Galaxy A05s (Adreno 610) | about 22 to 29 fps at 2,000, 16 to 22 fps at 5,000 | about 16 to 35 fps at 2,000, 9 to 33 fps at 5,000 |

  The Pixel 9 numbers are from 1.8.0, the others from 1.7.0. Measured again with 1.8.0 and 1.8.1, the S24, A54, A32 and A05s showed no noticeable difference. The speed of the A05s changes from run to run, so its row gives the range over several runs of these versions.

- **On entry-level phones with up to two or three thousand particles, try CPU mode first**: drawing alone keeps such a GPU busy, while CPU mode spreads the solve over the CPU cores and is often faster as long as there are not many particles. Beyond that it depends on the phone: at 5,000 particles GPU mode is much faster on the A32. The speed of some phones changes from run to run, most of all in CPU mode (see the A05s above), so try both modes on the target device more than once.
- In GPU mode, with dead zones or dynamic rigidbodies in the scene, the main thread waits for the GPU on every physics step. Turn on `GpuAsyncReadback` (or set `Liquid2DSimulation.GpuAsyncReadback` from code) and it no longer waits unless the GPU falls 3 frames behind: on the A05s with 2,000 particles, main-thread time drops from about 43 ms to 22 ms per frame and the frame rate rises from about 23 to 29 fps. In return, results arrive up to 3 frames late: particles vanish a few frames after entering a dead zone, and rigidbodies feel the fluid forces of a few frames ago. Buoyancy is corrected for how far the body has moved since, so floating bodies still come to rest, only with fewer bounces, and they rise from deep water a little more slowly. Very light bodies with `Push` colliders bob a little more; use `Submerge` if that bothers you. Off by default.

### Particle Count and Key Tuning
- **`MaxParticlesPerTag` (the alive cap per nameTag)**: In GPU mode there is virtually no limit on particle count (constrained only by VRAM); only when you find performance insufficient while testing on the target hardware do you need to consider limiting the alive count via this parameter (0 means no limit). When the cap is exceeded, the oldest particles in that group are automatically recycled. It's recommended to combine this with [dead zones](#-dead-zones-and-boundaries) to recycle escaping particles and keep the scene clean.
- **`ClearOnSceneLoad` (clear particles on scene change, on by default)**: The simulation singleton persists across scenes; loading a scene in Single mode automatically clears the previous scene's particles, while Additive loads keep them. Turn it off if particles should carry over to the next scene (or set `Liquid2DSimulation.ClearOnSceneLoad` from code). Clearing runs after the new scene's `Awake` / `OnEnable` and before `Start`, so particles spawned in the new scene's `Awake` / `OnEnable` are cleared too; spawn them in `Start`. Fluid brought back with `RestoreSnapshot` at that point stays.
- **`MaxStepsPerFrame` (max solved steps per frame, default 3)**: At low frame rates Unity runs several `FixedUpdate`s in one frame to catch up, and once a solve is slower than the fixed timestep this snowballs. Steps beyond the cap are not solved, so an overloaded fluid slows down instead of freezing; particles don't move and apply no fluid forces to rigidbodies in a skipped step. With a 0.02 fixed timestep it never kicks in above roughly 17 fps. Fast-forwarding with `Time.timeScale` takes more physics steps per frame: set this to at least `timeScale / frame rate / fixed timestep`, rounded up (4 for 4x speed at 60 fps), or the fluid falls behind everything else. Set 0 for unlimited (or set `Liquid2DSimulation.MaxStepsPerFrame` from code).
- **`RenderInterpolation`**: Render interpolation (off by default). Particles move only in physics steps (50 per second by default), so the flow stutters on screens that refresh faster, or when Fixed Timestep was raised to save power. When on, the picture moves between the positions of the last two physics steps, so it advances every frame, but is one physics step behind (20 ms by default). Only the picture is affected; collisions, forces and `GetPosition` stay the same. Also set `Interpolate` on the `Rigidbody2D` of bodies that float in or touch the liquid, or they and the surface are one step apart. Also available from code as `Liquid2DSimulation.RenderInterpolation`.
- **`Substeps`**: The number of substeps each fixed physics step is subdivided into; the larger it is, the more stable (less likely to penetrate or explode under high speed / high pressure), but the more costly as well. **Use at least 2** at the default 0.02 s timestep: with 1, thin liquids blow up.
- **`MaxSpeed`**: Limits the upper bound of particle speed, preventing pressure explosions from causing runaway velocities (0 = no limit, recommended to be 3–5× the ejection force).
- **Global SPH parameters such as `SmoothingRadius (H)`, `TargetDensity`, `PressureMultiplier`, `NearPressureMultiplier`, `ViscosityStrength`**: These determine the fluid's overall compressibility, elasticity, and thickness, affecting stability and cost; see the Tooltips for details. The larger `SmoothingRadius` and `TargetDensity` are, the more neighbors each particle has and the slower it gets: in GPU mode on the A05s, 2,000 particles run at about 30, 20 and 12 fps with a radius of 0.35 (default), 0.7 and 1. GPU mode counts at most 1024 neighbors per particle; when the two are so large that this may not be enough (for example a density of 55 with a radius above about 1.2), the Physics Config Inspector shows a warning.
- **`overrideFixedTimestep` / `fixedTimestep`**: Can uniformly override the physics frequency (`Time.fixedDeltaTime`). Lowering the physics frequency reduces the number of solves per second, but lowers the physics smoothness and high-speed stability. The original value comes back on switching to a scene whose Physics Config doesn't override it, unless your own script has changed the timestep in the meantime.


## 📋 To-Do List
- **Physics system**
  - Richer interactions between fluid particles: further simulating viscosity, tension, temperature, etc., to express more media such as oil, honey, and smoke.
  - More force field and interaction types (directional force fields, wind, explosion shockwaves, etc.).
- **Rendering / Tools**
  - Further alignment of details such as color mixing between GPU mode and CPU mode.
  - More complete editor debugging and visualization tools.
