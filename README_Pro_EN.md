<p align="center">
  🌍
  <a href="./README_Pro.md">中文</a> |
  <a href="./README_Pro_EN.md">English</a> |
  <a href="./README_Pro_JA.md">日本語</a>
</p>

# Liquid 2D Simulation Pro Guide

Pro is the paid editor-tools and workflow layer of [Liquid 2D Simulation](./README_EN.md), and it **includes the full Free edition**. Every runtime feature lives in Free, so Free alone gives you the complete liquid effect in your game. Pro makes authoring faster and supports the project. For the Free / Pro comparison, see [Free and Pro](./README_EN.md#-free-and-pro) in the main docs.

This guide covers the Pro tools only. For the plugin itself (Renderer Feature, particle descriptors, colliders, spawners, …) see the [main docs](./README_EN.md).

## 📜 Contents

- [📦 Installation](#-installation)
- [🎬 Showcase scene](#-showcase-scene)
- [🧪 Liquid Preset Library](#-liquid-preset-library)
  - [Generate assets and apply to the scene](#generate-assets-and-apply-to-the-scene)
  - [Bundled presets](#bundled-presets)
  - [Thumbnails](#thumbnails)
  - [Making your own presets](#making-your-own-presets)
- [🩺 Debugger window](#-debugger-window)
  - [Stats tab](#stats-tab)
  - [Tuning tab](#tuning-tab)
  - [Write-Back tab: keep what you changed in Play mode](#write-back-tab-keep-what-you-changed-in-play-mode)
- [🧱 Collider Batch](#-collider-batch)
- [🎨 Paint Liquid](#-paint-liquid)
- [👀 Preview Liquid](#-preview-liquid)
- [❓ FAQ](#-faq)
- [📄 Support and license](#-support-and-license)

## 📦 Installation

- Import the Pro package from the [Asset Store](https://assetstore.unity.com/packages/slug/441550); there is no need to install Free separately. Free lives in `Assets/Plugins/Liquid2DSimulation/`, Pro in `Assets/Plugins/Liquid2DSimulationPro/`.
- Supports Unity 6 (URP 17) and Unity 2022.3 (URP 14); the render pipeline requirement is the same as Free (URP 2D Renderer or Universal Renderer).
- On first use, run the **Setup Wizard** from Free's welcome window to set up the Renderer Feature and rendering layers.

> [!IMPORTANT]
> **If the project already has Free installed via Git URL (UPM)**, **untick** the `Plugins/Liquid2DSimulation` folder in the import window and import only Pro's own folder. Otherwise the project ends up with two assemblies named `Liquid2DSimulation` and will not compile.
>
> Pro relies on Free's public API. If the Free version in the project is older than Pro requires, an error in the Console tells you so; re-import the Free bundled with Pro, or update Free.

The Pro windows are under the `Tools/Liquid 2D Simulation/` menu:

| Menu | Purpose |
| --- | --- |
| `Preset Library` | Liquid Preset Library: generate the descriptors and Feature a liquid needs in one click, or apply it straight to the open scene |
| `Debugger` | Debug window: live stats and live tuning in Play mode, and writing Play-mode changes back to the scene and assets |
| `Collider Batch` | Makes the Unity colliders, Tilemaps and sprites already in the scene block the liquid, all at once |
| `Preview Liquid` | See the liquid flow in the Scene and Game views without entering Play mode |

[Paint Liquid](#-paint-liquid) is not in the menu: it appears in the Scene view's toolbar while an object with `Liquid 2D Initial Particles` is selected.

## 🎬 Showcase scene

![](Documents/pro_showcase_1.gif)

Pro ships no ready-made scene file; instead the Preset Library builds a showcase scene in one click. Open `Tools/Liquid 2D Simulation/Preset Library` and click **Generate Showcase** near the bottom of the window. After you confirm, it:

- Copies every preset's descriptors into "output folder/Showcase/<preset name>/" (`Assets/Liquid2D Presets/Showcase/` by default), reusing copies that already exist.
- Adds a Liquid2DFeature for each NameTag that has none yet to the liquid renderer (2D Renderer or Universal Renderer) of the URP asset of **every quality level** (creating missing rendering layers too); the confirmation dialog lists them.
- Creates and opens the scene `Liquid2D Preset Showcase.unity`: one container per liquid (each spawns at most 700 particles), a floating box in the water, a last cell holding `PresetSpawner` with an empty particle list, plus a `Liquid2DPhysicsConfig`, mouse interaction and a dead zone. Clicking again overwrites this scene.

The scene is built in code inside your project, so every liquid shows as soon as you enter Play mode, and the result is the same on Unity 6 and 2022.3. Try the Pro workflow in this order:

1. Enter Play mode. Each liquid fills its own container, and the box floats on the water.
2. Open `Tools/Liquid 2D Simulation/Debugger` and check the per-nameTag particle counts, solve time and diagnostics on the **Stats** tab.
3. Switch to the **Tuning** tab and drag sliders such as viscosity or cohesion; every liquid changes immediately. The Feature section tunes each liquid's look on its own.
4. Switch to the **Write-Back** tab, tick the changes to keep, then exit Play mode: ticked changes are written into the scene's `Liquid2DPhysicsConfig` and the matching Features, the rest go back to their Play-start values. A single Ctrl+Z undoes it all.
5. After exiting Play mode, select `PresetSpawner`, pick a preset in the Preset Library, click **Apply to Scene**, and enter Play mode again.

**Deleting the showcase**: click **Delete Showcase** (enabled only when a generated showcase exists). It moves only the files it generated (scene, descriptor copies, record file) to the system trash, lists and keeps every other file, and removes folders only when they are left empty. If generating it added Liquid2DFeatures, you choose between **Delete and Remove Features** and **Delete Scene and Assets Only**; pick the latter if other scenes use liquids with those NameTags. Removing Features cannot be undone. Descriptor copies generated by 1.6.0 or earlier were not recorded, so they are kept; delete them by hand if you no longer need them.

> [!NOTE]
> Every preset runs at once, with one Feature render pass per liquid, so it may be slow on low-end hardware. The showcase is for trying and comparing looks, not a performance benchmark.

## 🧪 Liquid Preset Library

![](Documents/pro_preset_library.png)

Menu `Tools/Liquid 2D Simulation/Preset Library`. From top to bottom, the window shows the output folder, a thumbnail grid of presets (a strip in the descriptor colors when there is no thumbnail), the selected preset's details and actions, and a Setup Wizard button. Click a preset to see its details; double-click to ping it in the Project window. Names and descriptions follow the editor language set in the Welcome window (Chinese, English or Japanese; the system language by default).

### Generate assets and apply to the scene

Both actions first show a dialog listing every change they will make, and run only after you confirm. They are unavailable in Play mode.

- **Generate Assets**: copies the preset's descriptors into "output folder/preset name" (a number is appended if that folder exists) and sets the copies' NameTag to the preset's. Every liquid renderer (2D Renderer or Universal Renderer) used by the URP asset of a quality level that has no Liquid2DFeature with that NameTag gets a new one, with the look taken from the preset, the obstructor / occluder layers set to `LiquidObstructor` / `LiquidOccluder` (created if missing), and named `Liquid2DFeature <NameTag>`. An existing Feature is reused as-is.
- **Apply to Scene**: does the same, then puts the particle list into the scene. If a `Liquid2DSpawner` in the scene is selected, its particle list is replaced (Ctrl+Z works); otherwise a new Spawner is created at the centre of the Scene view (its eject force is limited the way the showcase does it, so foam does not shoot out; a selected Spawner keeps its own force). Copies already in "output folder/preset name" are reused, not copied again.
- **Output Folder**: `Assets/Liquid2D Presets/` by default; change it in the window (only folders under Assets are accepted). Remembered per project on this machine.

The generated descriptors and Features reference only Free's assets, never Pro's folder, so they ship with your project and can be edited like any other descriptor. Problems such as the camera not using the liquid's Renderer are checked by the window's Setup Wizard button.

### Bundled presets

| Preset | NameTag | Description |
| --- | --- | --- |
| Water | `Water` | Clear blue water. Fast-moving spots foam white, and crests are semi-transparent. |
| Seawater | `Seawater` | Deep teal seawater. Impacts whip up white foam near the surface, which fades once it settles. |
| Magma | `Magma` | A mix of three HDR red-orange particles. Thick and heavy, it creeps along slowly. |
| Milk | `Milk` | Opaque milky white liquid with a slightly brighter surface. |
| Oil | `Oil` | Semi-transparent golden oil, a little thicker than water. Fluid density 0.9 (used for rigidbody buoyancy). |
| Slime | `Slime` | Gooey fluorescent green liquid with strong cohesion that clumps together. |
| Honey | `Honey` | Amber honey. Very thick and slow, with a lighter sheen on the surface. |
| Blood | `Blood` | Opaque dark red liquid, slightly thicker than water. |
| Pixel Water | `PixelWater` | Pixelated blue water with a lighter surface band, for pixel-art games. |
| Foam | `Foam` | Light white foam with very low gravity. It drifts down slowly and clumps together, and floats to the top when mixed into a liquid. |
| Beer | `Beer` | Amber beer with creamy foam (spawned 3:1). The foam floats up and forms a head on top. |

The presets are tuned for the default solver parameters. The solver parameters on `Liquid2DPhysicsConfig` are global and affect every liquid in the scene; different liquids in one scene get their feel from their descriptors' physics materials.

### Thumbnails

In Play mode, frame the shot in the Game view, select the preset and click **Capture Thumbnail**. The centre square of the Game view is scaled to 256×256, saved next to the preset as `<preset name>_Thumbnail.png` and assigned to the preset.

### Making your own presets

1. Get a liquid looking right in a scene: its descriptors (material, colors, color mixing) and its Feature look (blur, edge, pixelation, …).
2. Create a preset asset with `Create → Liquid2D → Liquid Preset (Pro)`. Fill in the name and description in three languages and the NameTag (empty = asset name), and put the descriptor templates, weights and lifetimes into the particle list.
3. In the preset's Inspector, click **Read Look from Feature** to store the look of the Feature with the same NameTag in the current URP asset (undoable). The NameTag and the two rendering-layer masks are decided at generation time and are not stored in the preset.
4. Capture a thumbnail. The Preset Library lists preset assets from anywhere under Assets.

Note: descriptor templates should reference only Free's assets (textures, materials) so that the generated results do not depend on Pro's folder; template file names within one preset must be unique.

## 🩺 Debugger window

Menu `Tools/Liquid 2D Simulation/Debugger`. The window has three tabs, **Stats / Tuning / Write-Back**; the status bar at the top and the diagnostics bar at the bottom stay put across tabs. The window only works in Play mode, and opening it never creates the simulation early.

### Stats tab

![](Documents/pro_debugger_stats.png)

- **Status bar**: solver mode, total particles, solve time (average over the last 0.5 s), physics steps per second. The color bar on the left grades each value green / yellow / red.
- **Solver**: the mode actually in use (falls back to CPU when GPU is unavailable), whether GPU readback is on, last / average / 10-second peak solve time, physics steps and skipped steps per second, plus bar charts of solve time (the red line is the fixed timestep) and particle count over the last 10 seconds.
- **Particles**: alive / allocated, the cap per nameTag, and the nameTag table: a bar for how close each tag is to its cap and whether a matching Feature exists. Expand a tag to see the particle count and share of each descriptor; click a name to ping it in the Project window.
- **Scene Objects**: counts of colliders, dynamic bodies, force fields, dead zones and sensors.
- **Diagnostics bar**: pinned to the bottom of the window with three rows (solver mode, performance, Feature) that read a green "OK" when all is well. GPU fallback, overloaded step skipping, or a nameTag with no Feature show as a warning on the same row (full text in the tooltip); a missing Feature lets you open the Setup Wizard directly.
- **Toolbar**: Pause (freezes the numbers, the game keeps running), Copy Stats (plain English text to paste into a bug report), and a button that selects the scene's `Liquid2DPhysicsConfig`.

Grading: solve time turns yellow at half the fixed timestep and red at the full timestep; a nameTag turns yellow at 80 % of its cap and red at 98 % (at the cap the oldest particles are recycled); any skipped step is red.

### Tuning tab

![](Documents/pro_debugger_tuning.png)

In Play mode, sliders take effect immediately:

- **Solver**: the solver parameters, max steps per frame and fixed timestep of the scene's `Liquid2DPhysicsConfig`, plus the runtime switches (CPU / GPU mode, GPU readback, …). A value beyond a slider's range widens the slider instead of being clamped. A warning appears when the smoothing radius and target density are too large for GPU mode. With several Physics Configs in the scene you can pick which one to tune (at runtime the one whose Awake runs last wins); with none, you can still tune, and one is created on exit if needed (see the Write-Back tab).
- **Feature**: the look settings of every Liquid2DFeature in the current URP asset, each marked In use, overridden by a Volume, or Disabled.
- **Volume**: the Liquid2D entries used by Volumes in the scene, each marked In use, Not in use, or Entry off. The status is worked out the same way as at render time, from the Volume stack of the camera that rendered last. Volumes whose profile was copied at runtime (a script accessed `volume.profile`) cannot be tuned, because changing the asset would not change the picture; they are named in a warning.
- **Descriptors**: the Inspectors of the particle descriptors in use; viscosity, colors and so on take effect immediately. Descriptors are assets, so their changes are kept anyway and are not on the write-back list.

Sections and entries with changes get a blue bar on their left edge.

### Write-Back tab: keep what you changed in Play mode

![](Documents/pro_debugger_writeback.png)

Unity throws away changes to scene objects when you exit Play mode. The Debugger lets you keep them selectively:

- The Write-Back tab lists every change made in this Play session (Play start → now), with the count on the tab. All are ticked by default; each has its own **Restore**, and there are **Keep All**, **Keep None** and **Restore All** buttons.
- Recording starts the first time the Tuning or Write-Back tab is opened during Play; after that, changes made in the Inspector to the Physics Config, Features and Volumes are recorded too. With only the Stats tab open nothing is recorded, and Unity's default behavior applies.
- **On exiting Play mode**: ticked items are written into the scene's `Liquid2DPhysicsConfig` (the scene is marked dirty, remember to save). If the scene had none, a "Liquid2D Physics Config" is created in the tuned scene, holding the settings in use plus the ticked items; nothing is created when nothing is ticked. If the game reloaded or changed the scene during Play, the changes stay on the list and are written back after Play mode as long as that scene is open in the editor (prefab instances included); changes that cannot be written are listed with their values and logged as a warning. Features and Volumes are assets: ticked changes stay, the rest go back to their Play-start values.
- The whole write-back is a single undo step: one Ctrl+Z returns the Physics Config, Features and Volumes to their Play-start state. The result is shown on the Write-Back tab and summarized in one Console line.

Notes:

- Tuning any solver parameter makes `Liquid2DPhysicsConfig` push all of its settings to the simulation, so a mode or GPU-readback setting changed by a script at runtime is set back to the component's value (editing the component in the Inspector does the same).
- If Volume entries are added or removed during Play, the list matches them by their original order and may get out of step.
- Recompiling scripts during Play discards the current recording.

## 🧱 Collider Batch

Menu `Tools/Liquid 2D Simulation/Collider Batch`. When a scene already has its Unity colliders, there is no need to add a `Liquid2DUnityCollider` to each object by hand: the window lists the objects that could block the liquid but have no Liquid2D collider yet, and adds one to all the ticked ones at once. Unity's own shapes are used, and later changes to them are followed automatically (see [Using Unity's colliders directly](./README_EN.md#using-unitys-colliders-directly) in the main guide).

- **Scope**: all open scenes, or only the selected objects and their children. Inactive objects are listed, too.
- **Filters**: by name, layer, and whether the object is static. **Only objects that are both shown and ticked are changed**; the button shows how many. Click an object's name to locate it in the Hierarchy.
- **What is listed**:

| Object | Ticked by default | Notes |
| --- | --- | --- |
| Has a `Collider2D` that is not a trigger | ✓ | For colliders merged into a `CompositeCollider2D`, only the object with the composite is listed |
| Has a `Tilemap` but no collider | — | Ticking it also adds a `TilemapCollider2D`, a `CompositeCollider2D` (Polygons) and a static `Rigidbody2D`, so **it will block characters and other objects, too**. One that belongs to a parent's rigidbody (a moving platform, for example) only gets the `TilemapCollider2D`; one with its own rigidbody keeps its body type |
| Has only a sprite (`SpriteRenderer`) | — | Mostly backgrounds. When ticked, the sprite's physics shape blocks the liquid |
| Its colliders are disabled, on a body with `Simulated` off or have no shape yet, its sprite has no physics shape, or none of its tiles has collision | — | Marked "Can't block now". Once there is a shape, the added component works by itself |
| Belongs to a dynamic rigidbody that already has a Liquid2D collider set up by hand, or is a sprite on a dynamic rigidbody that already has a `Collider2D` | — | Marked "Maybe a duplicate": adding the same shape again counts its buoyancy twice |
| Does not belong to a dynamic rigidbody, but its children already have a Liquid2D collider set up by hand | — | Marked "Maybe a duplicate": adding the same shape again overlaps it. If it is a different shape, tick it |
| Has a `Tilemap` without a collider, and a 3D `Collider` or `Rigidbody` | Can't be ticked | Marked "Can't be added": Unity doesn't allow 2D and 3D physics components on the same object. Move the 3D ones first |

- **Not listed**: objects with only triggers, UI under a Canvas, and objects that already have any Liquid2D collider.
- **Dynamic rigidbodies**: with **Add a Liquid2DRigidbodyBridge to dynamic rigidbodies** ticked (the default), the liquid can push them and make them float; without it they only block the liquid. It goes on the object with the rigidbody, one per body, unless the body already has one.
- **Add** first shows how many objects will change. A single Ctrl+Z reverts everything, including the added Tilemap colliders and rigidbodies.
- **Prefab instances**: the component is added to the instance only, never to the prefab asset, and the list says so. To give it to every instance, apply it in the instance's Inspector, or add it to the prefab itself.
- **Added** tab: lists the objects with a `Liquid2DUnityCollider` and removes it from the ticked ones, along with each `Liquid2DRigidbodyBridge` that is no longer needed if you want. Unity's own colliders stay, including the added Tilemap colliders.

Adding and removing are disabled in Play mode and in Prefab Mode.

## 🎨 Paint Liquid

To have a container filled from the start instead of waiting for it to fill up, select an object with the `Liquid 2D Initial Particles` component and paint right in the Scene view. The result is a Free particle asset (`Liquid2DParticleAsset`) that the component spawns when entering Play mode (see [Fluid That Is There from the Start](./README_EN.md#fluid-that-is-there-from-the-start) in the main guide), so it also works on machines without Pro.

1. Create an empty object, add `Liquid 2D/Gameplay/Liquid 2D Initial Particles`, and select it.
2. Click the brush icon, **Paint Liquid**, in the Scene view's toolbar. A panel appears in the view.
3. Pick a liquid (particle descriptor) in the panel and drag with the **left button** to paint. Hold **Shift** while dragging to erase, and press **Esc** while dragging to drop the stroke. Switch to **Rectangle** to fill (or erase) a whole block, aligned with the object. To use a preset that comes with Pro, click [Generate Assets](#generate-assets-and-apply-to-the-scene) in the Preset Library first and pick the generated copy; the original has no matching Feature, so the liquid wouldn't be visible in Play mode (the panel warns you).

- **The first stroke creates the asset.** The panel shows beforehand where: next to the scene (or prefab), never overwriting a file. If the scene has not been saved yet, it goes to `Assets`.
- **Spacing is automatic**: particles are placed at their rest spacing, so the liquid doesn't burst apart at the start, painting a spot twice doesn't pile it up, and strokes join each other. The spacing follows `Target Density` of the `Liquid2DPhysicsConfig` in the scene, or the default without one.
- **Painting with another liquid** replaces what was there. Erasing removes every kind.
- **Colliders are skipped**: nothing is painted inside Liquid2D colliders that block this liquid, closer to them than one particle radius, or outside a `Liquid2DBounds`. What counts is what blocks the liquid in Play mode: Unity colliders only with a `Liquid2DUnityCollider` (add them all at once with [Collider Batch](#-collider-batch)), but not colliders in `Submerge` mode or with other `Name Tags`.
- **Existing particles are kept as they are**: an asset saved from Play mode has velocities, colors and sizes, and neither painting nor erasing changes the particles you don't touch. New particles start at rest, with the color, size and lifetime of the descriptor.
- **One undo step per stroke.** What you painted is written to disk when you save the project (or the scene).
- **When an asset is used in several places** (other objects, a prefab and its instances, or scenes and prefabs under `Assets` that aren't open), the panel says so first, and you choose **Save a Copy for This Object** or **Change All of Them** before you can paint.
- The panel warns when a nameTag has more particles than `Max Particles Per Tag` of the `Liquid2DPhysicsConfig`, since the rest won't be spawned in Play mode. An asset can hold at most 200,000 painted particles; a stroke that would exceed this is dropped as a whole.

> [!NOTE]
> - Scaling the object spreads the particles apart, so leave the scale at 1 or set it before painting. If you change it afterwards, erase and paint again.
> - Particles painted earlier don't react when a collider moves; erase the ones it now covers.
> - Only this object's particles are taken into account: liquid painted in the same place with two objects overlaps and bursts apart at the start.

Painting is disabled in Play mode.

## 👀 Preview Liquid

Let the liquid flow in edit mode, without entering Play mode. Place containers, set flow rates and tune how a liquid feels while watching it, instead of going in and out of Play mode.

1. Open the menu `Tools/Liquid 2D Simulation/Preview Liquid`. The **Preview Liquid** panel appears in the Scene view. It is also in the Scene view's Overlays menu, and can be docked or collapsed.
2. Click **Preview**: the enabled spawners, region spawners and initial particles in the open scenes start producing liquid. **Pause** holds the liquid still, **Restart** begins again, and **Stop** removes the liquid.
3. Drag colliders, force fields and spawners, or change spawners, particle descriptors and the `Liquid2DPhysicsConfig` in the Inspector. The liquid follows right away.

- **It is the same simulation as in Play mode**: the compute mode, solver parameters and fixed timestep come from the `Liquid2DPhysicsConfig` in the scene, or the defaults without one. The Scene view shows the individual particles, as it does in Play mode; the full look, with blending and edges, is in the Game view.
- **The scene is not changed**: for a spawner that moves along a path, the liquid comes out along the path while the object stays where it is. Stopping puts everything back, and previewing never marks the scene as modified.
- **It stops by itself** when you enter Play mode, save, open or close a scene, recompile scripts, enter Prefab Mode, close the panel, or start a stroke with [Paint Liquid](#-paint-liquid).
- **When the computer can't keep up, the liquid runs in slow motion** instead of bogging down the editor.

> [!NOTE]
> What differs from Play mode:
> - Rigidbodies stay put; the liquid neither pushes them nor makes them float.
> - Sensors, the mouse interactor, Timeline and your own scripts don't run, so a spawner that a script switches on stays off in the preview.
> - After changing the Mesh of a `Liquid2DMeshCollider`, the regions of a region spawner or the initial particles, click **Restart** to see the difference.

There is no preview in Play mode and Prefab Mode.

## ❓ FAQ

- **The liquid does not show after applying a preset**: run the Setup Wizard to check that the camera uses a Renderer with a Liquid2DFeature and that the obstructor / occluder rendering layers exist.
- **Using a preset on an existing Spawner**: select that `Liquid2DSpawner` in the scene before clicking **Apply to Scene**. `Liquid2DRegionSpawner` is not replaced; a new Spawner is created instead.
- **The Debugger reports a missing Feature**: particles with that nameTag have no matching enabled Liquid2DFeature. Open the Setup Wizard from the diagnostics bar, or click **Generate Assets** for that preset.
- **Solve time looks very low in GPU mode**: solve time measures the main thread only and does not include GPU execution time.

## 📄 Support and license

- Questions and suggestions: [GitHub Issues](https://github.com/blurfeng/unity-water-liquid-2d-simulation/issues). For Debugger-related reports, include the output of **Copy Stats**.
- Purchases, licenses and other private matters: email [ablegamesstudio@gmail.com](mailto:ablegamesstudio@gmail.com).
- Pro's own folder (`Assets/Plugins/Liquid2DSimulationPro/`) is covered by the Asset Store EULA; the Free edition bundled in the Pro package (`Assets/Plugins/Liquid2DSimulation/`) remains under the MIT license.
