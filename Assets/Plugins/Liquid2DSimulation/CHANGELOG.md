# Changelog

## [Unreleased]
### Added
- `Liquid2DSimulation.GpuAsyncReadback`, and the matching switch on `Liquid2DPhysicsConfig` (off by default). In GPU mode, with dead zones or dynamic rigidbodies in the scene, the main thread waits for the GPU on every physics step. With this on it no longer waits unless the GPU falls 3 frames behind, and the results arrive up to 3 frames late instead: particles vanish a few frames after entering a dead zone, and rigidbodies feel the fluid forces of a few frames ago. On a Galaxy A05s with 2,000 particles, one dead zone and one body, the main thread went from 43 ms to 4 ms per frame, and the frame rate from 23 to 29 fps. WebGPU always works this way.
### Changed
- GPU mode solves 2 to 5 times faster. The liquid moves as before; the only difference is that color mixing between large particles, whose radii add up to more than `Smoothing Radius`, now finds contacts it used to miss. On a Galaxy A05s, a physics step with 2,000 particles takes the GPU 3 ms instead of 16 ms, and a whole frame including rendering 34 ms instead of 70 ms. On a desktop RTX 3080, a step takes 0.45 ms instead of 1.1 ms with 40,000 particles, and 2.5 ms instead of 5.6 ms with 400,000. The solver now keeps the particles sorted by grid cell while it looks for neighbors, looks at fewer particles that are out of range, needs fewer compute dispatches, and skips the color-mixing pass when no liquid mixes colors.
- GPU mode no longer needs more than 128 threads per group, the minimum that Vulkan and OpenGL ES 3.1 guarantee, so phones such as those with Mali-G52 run the same parallel solver as everything else.
- `Liquid2DFeature` no longer draws for Overlay cameras of a camera stack, preview cameras (Inspector previews) or cameras of type `Reflection` (reflection probes). The liquid used to be drawn a second time over the UI, at the Overlay camera's own position and size. If your Feature is only on the renderer used by an Overlay camera, move it to the Base camera's renderer; the liquid is then drawn from the Base camera's view.
- `Liquid2DFeature` adds no render pass while there are no particles to draw, so scenes without liquid pay nothing for it.
- In the editor, exiting Play mode now also clears the last liquid frame in scenes without a `Liquid2DPhysicsConfig`. It stays only when the scene has that component with `Clear Render On Exit Play Mode` turned off.
- In the editor, entering Play mode resets the plugin's static settings (`Liquid2DSimulation.Mode`, `Params`, `MaxParticlesPerTag` and so on, and the delegates injected into `Loader`) to their defaults, whether or not Domain Reload is on. Set them from `BeforeSceneLoad` or later (`Awake`, `Start`), not from `SubsystemRegistration`.
- Buoyancy and drag on rigidbodies (`Liquid2DRigidbodyBridge`): a liquid particle now counts at most once per body, however many of the body's `Liquid2DCollider`s it touches, and CPU and GPU mode count the same way. Bodies with a single collider float as before. For bodies built from several touching or overlapping colliders, or from a concave `Liquid2DMeshCollider` / `Liquid2DCustomCollider` (split into pieces internally), the forces change: in GPU mode they used to be counted once per collider, so such bodies float lower and are dragged less than before; in CPU mode some of the buoyancy was missing, so Submerge bodies float higher. If you had tuned mass, `Drag Coefficient` or `Full Submersion Contacts` around this, tune them again.
- `Liquid2DRigidbodyBridge` can be disabled: the component has an enable checkbox, and while it is off, or while the Rigidbody2D is not Dynamic, the liquid leaves the body's velocity alone (see Fixed).
- Viscosity is now limited so that a particle's velocity never goes past the average of its neighbors (see Fixed). With the default solver settings (3 substeps, 0.02 s physics step) the limit is not reached at normal density by any material `Viscosity` (0 to 1), and Water, Slime, Magma and Honey flow as before: the spread of a collapsing column and the distance run down a slope stay within the variation between two runs of the old version. Liquids can become a little less viscous than before with 1 substep and a `Viscosity` close to 1, with a very high global `Viscosity Strength` (above about 1.7), or with a much smaller `Smoothing Radius` and higher `Target Density`.
- Less main-thread work per physics step: GPU mode binds its buffers only when they were recreated instead of every step, recreates them less often while the particle count rises, and uploads only the changed range of the static particle data when spawning; CPU mode sums rigidbody contacts in a Burst job; stepping no longer allocates garbage, except when buffers have to grow.
- `Liquid2DSpawner`: `First Start Delay` now works (see Fixed), so the first water appears at a different time in existing scenes. In the samples, spawners with the default settings start after 0.5 s instead of 1 s, the one in DevScene after 0.5 s instead of 3 s, and the one in **4 ObstructorOccluder** at once. A spawner that you start from a script for the first time also uses `First Start Delay`.
- `Liquid2DSpawner`: `StopSpawn()` no longer switches off the start delay and the duration. `StartSpawn(false, false)` continues whatever is left of both.
- `Liquid2DSpawner` skips spawning and its delay and duration timers in physics steps that the simulation skips (`Liquid2DSimulation.MaxStepsPerFrame`), so under overload it runs in the same slow motion as the liquid.
- Force fields: one with `Strength` 0 is no longer ignored (see Fixed). Since `Velocity Damping` and `Gravity Attenuation` are not 0 by default, such a field now slows particles and lifts some of their weight. To switch a field off, disable the component.
- `Liquid2DRegionSpawner`: with `Refill Enabled` on and `Spawn On Start` off, the regions now fill up at the refill rate.
- `Liquid2DSpawner.ParticleParentTs` is marked obsolete; the plugin does not use it.
- Volumes: an entry whose obstructor or occluder rendering layer mask is Nothing now uses the Feature's mask. It used to clear the mask, so obstructors and occluders stopped working while the entry was active. To switch them off from a Volume, pick a layer that no object uses. The Setup Wizard no longer warns about such entries.
- Volumes: the Liquid2D entries of several Volumes are now merged by `NameTag` instead of the highest-priority Volume replacing the whole list. A local Volume that only sets up magma no longer drops the water settings of the global Volume. For the same tag the higher priority wins (no blending); entries that are off, and the entries of components whose `Is Active` is off, are skipped, so an entry that is off no longer hides an active entry of a lower-priority Volume. A higher-priority component with `Is Active` off still turns every override off. With the camera's Volume Update Mode set to Via Scripting, entries switched on, added or removed by script count from the next `UpdateVolumeStack` call.
- `Blur → Core Keep Intensity` 0 now really turns core keep off (see Fixed), so liquid set up that way looks slightly sharper. With `Iterations` 1, where core keep never applies, intensity 0 no longer adds an extra blur.
- Unity 2022.3: the liquid pass borrows its render textures from Unity's temporary pool while it draws instead of keeping its own (see Fixed).
- Rendering the liquid costs the GPU much less, most of all on phones and at high resolutions. With blur on, particles are drawn straight at the blur resolution (`Blur → Scale Factor`) instead of at full resolution and shrunk afterwards. The background is copied only when distortion or a pixelated background needs it, and in the camera's own color format. The obstructor and occluder textures are 8-bit, and each exists only while its mask is set. On a Galaxy A05s (Adreno 610, 2400×1080) with 2,000 particles, the GPU time per frame drops from about 54 ms to 28 ms in CPU mode, or to 18 ms with distortion off, and from about 97 ms to 68 ms in GPU mode; the scene without liquid takes 12 ms. The look stays the same: outlines move by a pixel at most, apart from a few spots. On Unity 2022.3, where the old downscale sampled off-center, the liquid also shifts by about half a pixel and colors change slightly where particles of different colors overlap; it now looks the same as on Unity 6.
- With `Blur → Iterations` 0, particles are still drawn at full resolution, as before. That now takes the GPU longer than leaving blur on (47 ms instead of 28 ms on the same phone), so turning blur off no longer makes rendering faster.
- The composite pass of `Liquid2DEffect` compiles 72 shader variants instead of 1152, so the first build after importing is faster and the player a little smaller. The keywords `_OCCLUDER_ENABLE`, `_OPACITY_MULTIPLY`, `_OPACITY_REPLACE` and `_EDGE_ENABLE` are gone; the plugin sets the material up itself, so this only matters if you used that shader on your own.
- Setup Wizard: `Fix All` no longer changes cameras. Each camera that can't show liquid has its own `Fix` button, so 2D, minimap and UI cameras that use another renderer on purpose are left alone. Re-enabling a `Liquid2DFeature` is also a per-item fix.
- Choosing the renderer for liquid (Setup Wizard, and `Liquid2DEditorUtility.FindLiquidRendererIndex`): when the default renderer is a Universal Renderer without a `Liquid2DFeature`, a renderer in the list that already has one is used (the samples' own renderers don't count). A 2D Renderer default is still the one used.
- The Welcome window opens after the first import and then only after the plugin version changes, instead of at every editor start. Its toggle is now `Show after updates`.
### Fixed
- GPU mode: sorting the particles read past the end of a GPU buffer. Desktop GPUs ignore that, but on phones whose drivers don't check buffer bounds it could end in a lost graphics device, a frozen picture.
- WebGPU: when frames came more often than physics steps, some dead-zone and body-force results were lost, so particles stayed in dead zones longer than they should. Adding or removing one rigidbody also cut the fluid forces on all the others for a few frames, or sent them to the wrong body.
- Obstructors and occluders whose shader has no `UniversalForward` pass were ignored and the liquid was drawn over them: `URP/Unlit`, `Baked Lit`, `Sprites/Default`, `Sprite-Unlit-Default` on Unity 6.3, shaders without a `LightMode` tag, and, under the 2D Renderer, shaders with only a `Universal2D` pass. If an object of this kind is on one of the two liquid rendering layers but must not hide the liquid, take it off the layer. The same goes for a `SpriteMask` on Unity 2022.3 with the 2D Renderer, which now fades the liquid inside its shape. Under the 2D Renderer, custom sprite shaders that also have a `Universal2D` pass and blend alpha like color (`Blend SrcAlpha OneMinusSrcAlpha`) or multiply now hide the liquid by their real alpha instead of less.
- Unity 2022.3: a custom render pass after the liquid that sets the camera color and depth as its target through the older `RenderTargetIdentifier` overload of `ConfigureTarget` lost the depth buffer while there was liquid, so things that should have been hidden were drawn in front.
- Unity 2022.3: every `Liquid2DFeature` kept its own full set of render textures (up to 14, about 79 MB at 1080p), and kept them after the liquid was gone. They are now shared and freed a few frames after the last liquid; the occluder texture is created only when the occluder mask is set, and the Scene view needs none.
- Changing the `NameTag` of a `Liquid2DFeature` at runtime had no effect while a Volume entry for the old tag was active.
- `Blur → Core Keep Intensity` 0 still ran the three core-keep draws, which only blurred the liquid a little more.
- `Liquid2DFeature` left a set of materials and a mesh behind each time URP recreated it.
- The whole camera went black with an error every frame, as soon as there was liquid, whenever URP rendered straight to the screen or to the target texture: the 2D Renderer with HDR and post-processing off, and the Universal Renderer with Intermediate Texture set to Auto with post-processing off and either HDR off or the camera outputting to a RenderTexture. The liquid pass now requests the intermediate color texture it needs. On Unity 2022.3 this costs one extra color copy with the Universal Renderer set to Auto; with Always (the URP default there) nothing changes.
- Semi-transparent liquid lowered the alpha of the camera's output, so a RenderTexture with an alpha channel shown in the UI was see-through where the liquid was. Over an opaque background the alpha now stays 1.
- With Domain Reload disabled in the Enter Play Mode settings (the default of the Unity 6.3 2D template), there was no liquid and no error from the second Play on; without a `Liquid2DPhysicsConfig` in the scene, the particles of earlier runs piled up instead.
- The package failed to compile (`CS0234`) when Active Input Handling was set to New or Both and the Input System package was not installed. `Liquid2DMouseInteractor` then uses the legacy input if it is enabled, and otherwise gets no input. The sample `HandlerUI` compiles without the package too.
- GPU mode did not check for, and could show frozen or no liquid on, devices that support compute shaders but not everything the GPU solver needs, such as Mali-G52 class phones (at most 384 threads per group) and OpenGL ES devices without storage buffers in the vertex shader. The first kind now works (see Changed), the second falls back to CPU mode with a warning. `Liquid2DSimulation.ActiveMode` tells which mode is in use.
- `Liquid2DEdgeCollider` ignored runtime changes to `EdgeCollider2D.points` and `edgeRadius` in builds (they only worked in the editor). It now reads them every physics step everywhere.
- `Liquid2DEdgeCollider` and `Liquid2DCustomCollider` ignored the `offset` of the Unity collider, so the liquid hit a shape that was not where Unity's own outline was. If you moved objects to compensate for this, undo that.
- Tilted box and capsule colliders, `Liquid2DBounds` and dead zones on an object flipped with `rotation.y = 180` were tilted the wrong way for the liquid, although the gizmo was drawn correctly. Flipping with a negative scale was not affected.
- CPU mode: when a particle touched two rigidbodies at once, only one of them received buoyancy and drag.
- GPU mode: buoyancy of Submerge bodies was too weak with small particles and zero below a radius of about 0.031, so everything sank.
- `Liquid2DRigidbodyBridge` slowed down Kinematic bodies moved by velocity, and turning it off with `enabled = false` had no effect.
- CPU mode: particles whose position or velocity became NaN or infinite stayed around forever, hidden but counted, and dead zones could not remove them. They are now reset like in GPU mode.
- GPU mode (the default): `Liquid2DSimulation.SetColor` had no effect on a particle that had already been through a physics step. It now changes the color from the next physics step on (CPU mode shows it at once, as before). `SetPosition`, `SetVelocity`, `AddVelocity` and `SetColor` on `Liquid2DSimulation.Store` still do not reach the GPU; the READMEs list what works in GPU mode.
- Switching `Liquid2DSimulation.Mode` from GPU to CPU at runtime moved the particles spawned since the last physics step to the origin and made them transparent; they then tinted their neighbors through color mixing. The same happened to particles spawned after setting the mode and before the next step.
- High viscosity with few substeps blew the liquid up instead of thickening it (viscosity 1 with 1 substep: particles shot out of the container at the speed limit). Note that with 1 substep at a 0.02 s physics step thin liquids are still unstable, because of pressure, not viscosity; use at least 2 substeps.
- With more than 32 different `nameTag`s in use, a collider restricted to certain tags also blocked the particles of the 33rd and later tags (the 33rd was treated as the 1st, and so on). Those tags are now ignored by tag-restricted colliders, as documented.
- Pro: **Delete Showcase** permanently deleted the whole `Showcase` folder, including files you had put there yourself; with the output folder set to `Assets`, it could be used on an `Assets/Showcase` folder of your own. It now moves only the files the showcase generated (scene, descriptor copies, record) to the system trash, lists and keeps every other file, and is enabled only when a generated showcase exists. Descriptor copies generated by 1.6.0 or earlier were not recorded, so they are kept too; delete them by hand if you no longer need them.
- `Liquid2DSpawner` used `Start Delay` for the first start as well, never `First Start Delay`.
- `Liquid2DSpawner` kept spawning at full rate while the simulation skipped steps (below about 17 fps), piling particles on the nozzle that then burst apart.
- `Liquid2DSpawner` with a `Duration` sprayed forever after `StopSpawn()` and `StartSpawn(false, false)`, and after the duration had run out. `StartSpawn()` after `Max Spawn Count` was reached spawned one particle too many.
- `Liquid2DSpawner.SpawnOne` called before the spawner's `Start` (right after `Instantiate`, or from another script's `Awake`) gave the particle no ejection speed.
- `Liquid2DSpawner`: a very high flow rate (about 1e9 per second or more) froze the game.
- `Liquid2DSpawner`: drawing its gizmo with no Scene view open (Gizmos on in the Game view) logged an error every frame.
- `Liquid2DRegionSpawner`: `Spawn()` while its particles were still alive added a full set on top of them; it now adds only the difference. With Refill on and `Spawn On Start` off nothing ever appeared. With `Max Particles Per Tag` below the region's particle count, Refill kept replacing the oldest particle and the surface flickered.
- Particle configs and spawn regions created by script had their `Weight` reset to 1 and their `Size` to 4 × 4 by the next `OnValidate`.
- `Liquid2DMouseInteractor` with a perspective camera applied the force near the middle of the screen instead of under the pointer.
- Force fields with `Strength` 0 did nothing, even with swirl, damping or weightlessness set.
- A `Liquid2DDeadZone` set to Polygon with fewer than 3 points in `Bounds Mode` destroyed all the liquid.
- Importing the samples could change your own scenes: opening any scene with `/Samples/` in its path (another package's samples included), or opening one of this plugin's samples additively, switched the cameras of every loaded scene to the sample renderer. Only the cameras inside this plugin's sample scenes are changed now, and the scene is marked as modified so the change can be saved. A sample scene that was already open when the editor started is now set up too.
- The Welcome window could fail to open at editor startup on Unity 6.
- Setup Wizard: in a project whose default renderer is a Universal Renderer while a 2D Renderer in the list already had the Feature, it reported the setup as missing and offered to add a second Feature. It now also reports a `Liquid2DFeature` that is unticked.
- Editing several objects at once: the `+` button of the `Liquid2DSpawner` waypoint list gave every selected spawner the first one's position (it is now disabled in multi-edit); selecting several particle descriptors could overwrite their `Speed Max`; `Liquid2DRigidbodyBridge` could not be multi-edited.
- A second `Liquid2DPhysicsConfig` that applies on `Awake` now logs a warning (the settings are global, so the last one wins).
- A disabled `Liquid2DDebugGizmos` still forced the synchronous GPU readback in the editor.
- `Liquid2DDebugParticleDisplay` modified the material asset assigned to it, and showed nothing when GPU mode had fallen back to CPU.
- `Random.RandomComplex` / `Random.Complex` with a count skipped `GetProbability` when there were no more candidates than the count, so items with a probability of 0 were returned. The probability now applies in that case too, and the result can be `null` or shorter than before.

### Removed
- `SphGpuSolver.DebugUseSerialPrefixSum` and `SphGpuSolver.DebugVerifyPrefixSum`: debug constants that had an effect only when edited in the source.

## [1.6.0] - 2026-12-09
### Added
- **Universal Renderer support.** The plugin now officially supports the URP Universal Renderer (the default renderer of the URP 3D template) as well as the 2D Renderer. Add `Liquid2DFeature` to the Universal Renderer Data, or let the Setup Wizard do it. Nothing changes for projects that use the 2D Renderer.
- **Scene lighting** (`Lighting → Enable` on `Liquid2DFeature`, can be overridden by Volumes, off by default). The liquid's own color (including gradient colors and foam) and the edge color are lit; the distorted background, obstructors and occluders are not lit a second time. Under the 2D Renderer the liquid is lit by `Light2D`, using the lighting of the topmost sorting layer (Unity 6 only; on Unity 2022.3 the 2D Renderer releases its light textures before the liquid is drawn, so the switch has no effect there). Under the Universal Renderer (both Unity versions) the liquid is treated as a plane at z = 0 facing the camera and gets diffuse light from the main and additional lights (Forward and Forward+) plus ambient light; no shadows. With lighting off the look is unchanged, and `Liquid2DEffect` only gains one keyword (`_LIGHT_ENABLE`).
- New sample **7 Lighting**: in a dark scene, water zigzags down a channel of sloped boards past four colored lamps and takes on each lamp's color as it passes, above a pool of self-lit magma. Each lamp has a 2D light for the 2D Renderer and a 3D light for the Universal Renderer.
- `Liquid2DEditorUtility.IsRenderer2D` (public) tells whether a renderer data is a 2D Renderer.
### Changed
- Setup Wizard: recognizes both the 2D Renderer and the Universal Renderer. When both are in the renderer list, the default renderer is used if it is one of them, otherwise the first one in the list. `Liquid2DEditorUtility.FindLiquidRendererIndex` now returns Universal Renderers too. The Welcome window and wizard texts mention both renderers.
- Setup Wizard: the `LiquidObstructor` / `LiquidOccluder` rendering layers are created in the first free slots. In a 2D-template project that is still layers 1 / 2; in the URP 3D template, where layers 1–7 are taken by Light Layers, they land on 8 / 9.
- Setup Wizard: the warning about quality levels that use another render pipeline asset (the URP 3D template has PC and Mobile) now lists only the levels whose asset is not set up yet, and goes away once the wizard has been run on each of them.
- Samples: a second sample renderer, `Liquid2DUniversalRenderer`, was added. When a sample scene opens, its cameras use `Liquid2DRenderer2D` or `Liquid2DUniversalRenderer` depending on the type of the project's default renderer, and the samples' obstructor / occluder masks (saved as layers 1 / 2) are rewritten by layer name to wherever this project has `LiquidObstructor` / `LiquidOccluder`. If the layers do not exist yet only a warning is logged; run the Setup Wizard once first.
- The `Rigidbody` and `Liquid2DRigidbody` prefabs under `Resources/Prefabs` now use the package's own `Textures/Square.png` instead of the default square sprite of `com.unity.2d.sprite`, so the samples no longer depend on that package (it is not installed in the URP 3D template).
- Pro: the Liquid Preset Library and the showcase scene add their Features to the liquid renderer whether it is a 2D Renderer or a Universal Renderer. **Pro now requires Free 1.6.0 or newer**, because it relies on the new behavior of `FindLiquidRendererIndex`.
- Documentation: the READMEs describe Universal Renderer support, its differences from the 2D Renderer, and the lighting switch; the performance section adds Android device results (Firebase Test Lab: Galaxy S24, A54, A05s).
- Both editions are now on the Asset Store: the READMEs link to the Free and Pro store pages, and the "Get Pro" button in the About and Welcome windows opens the Pro store page (it was disabled as "coming soon").
### Fixed
- Where the liquid overlaps an obstructor or occluder, the effect no longer paints it with its color from the obstructor / occluder texture. Those textures are drawn without 2D lighting, so in a lit scene a strip of unlit, brighter color showed along the top of the floors the water ran over. The liquid now gives way by the obstructor / occluder alpha and the object already drawn in the scene shows through. Scenes without lighting look the same as before.
- Unity 2022.3: the package no longer fails to compile (`NativeList<> could not be found`) in projects without the `com.unity.collections` package, such as the URP 3D template. The plugin no longer uses that package; on 2022.3 it was only present when pulled in by the 2D packages.
- Unity 2022.3: Feature and Volume masks saved by Unity 6 (as in the shared sample assets) were read as Nothing, because the 2022.3 `RenderingLayerMask` shim stored them under a different field name. The shim now also reads the Unity 6 field (`m_Bits`).
- The sample renderer asset `Liquid2DRenderer2D` no longer logs an import warning about its main object name not matching the file name.
### Removed
- The five unused `baseMap_uVcheck*` textures under `Resources/Textures/Backgrounds`. Being under `Resources`, they were included in every build. If your own scenes used them, replace them with another texture.

## [1.5.0] - 2026-12-08
### Added
- New sample **4 ObstructorOccluder**: water runs through an underground cave, inside metal pipes and down a grassy slope. The soil and pipes are on the obstructor rendering layer (the liquid flows behind them, hidden), and the rocks, grass and hanging vines are on the occluder layer (they cover the liquid without blocking it). A dead zone outside the view recycles the water that overflows the basin, so the scene can run indefinitely.
- New sample **5 Buoyancy**: crates float in a water tank through two-way rigidbody coupling (`Liquid2DRigidbodyBridge`).
- New sample **6 ForceField**: a whirlpool force field stirs the water in a tank.
- `Liquid2DSpawner.LiquidParticles` exposes the spawner's particle config list for editing in place, and `Liquid2DEditorUtility.L` (picks Chinese / English / Japanese text by the editor language setting below) is now public, so editor tools such as the Pro preset library can use them.
- Runtime statistics on `Liquid2DSimulation`, for debugging tools such as the Pro debugger window: `ActiveMode` (the solver actually in use, `Cpu` after a GPU fallback), `LastStepMilliseconds` / `SolvedStepCount` / `SolveMillisecondsTotal` (main-thread time per physics step; under GPU mode this excludes GPU execution), `SkippedStepCount` (steps skipped by `MaxStepsPerFrame`), `DynamicBodyCount`, `GetAliveCountsByTag` (alive particles per nameTag) and `GetAliveCountsByDescriptor` (alive particles per descriptor; scans every slot, meant for low-frequency calls), the last two filling a caller-supplied list.
- **Editor language setting**: the Welcome window has a Language popup (Follow System / 中文 / English / 日本語) for the package's editor UI, stored per machine and shared by all projects and by Pro. Changing it reloads scripts so that Inspector tooltips switch too. Scripts can use `Liquid2DEditorUtility.EditorLanguage`; `LocalizationTooltipAttribute.LanguageOverride` and `LocalizationTooltipAttribute.Localize` are now public. Field names and `[Header]` titles stay in English.
- Welcome window: a **4. Support** section with a GitHub Issues button and the support email (bug reports and feature requests go to Issues; purchases, licenses and other private matters by email). The READMEs list the same two channels.
### Fixed
- Particles that ended up exactly on top of each other (typically pressed into the inner corner where two box colliders meet) all got the same fixed pressure direction, so the stack never separated and could shoot off upwards at the speed limit once it slipped past an obstacle. Coincident particles now get a per-pair direction that is opposite for the two particles, so they separate (CPU and GPU solvers).
- The GPU solver's compute shader no longer logs a `pow(f, e) will not work for negative f` warning (foam persistence curve) when it is imported; behavior is unchanged.
- CPU mode: a Gradient descriptor with a non-constant Gradient Opacity curve (e.g. the water in the WaterAndMagma sample) rendered almost fully transparent when another `Liquid2DFeature` drew after it. Every Feature switched the opacity-field keyword directly on the descriptor's material, which is usually the shared `Liquid2DParticle` material, and the draws only read it when the frame executed, so the last Feature's setting applied to all of them. The keyword is now recorded into the command buffer, so each Feature's draws use its own setting. GPU mode was not affected.
- CPU mode, Editor: playing a scene with a Gradient descriptor whose Gradient Opacity curve is not constant 1 wrote the `_OPACITY_FIELD` keyword into the descriptor's material asset (usually the shared `Liquid2DParticle.mat`), so saving anything afterwards left an unexpected change in that asset. Each `Liquid2DFeature` now draws with its own runtime copy of the descriptor material, synced from the asset every frame (edits to the asset during Play still show), and destroys the copies when the Feature is disposed. Player builds were not affected.
- WebGL 2: no liquid was drawn and the console reported `Custom/URP/2D/Liquid2DParticle shader is not supported on this GPU`. The particle shaders blend their two render targets differently (the second one, used by the Gradient Opacity field, is additive), which WebGL and some OpenGL ES 3.0/3.1 devices cannot do, so the whole shader was rejected. `Liquid2DParticle` and `Liquid2DParticleGpu` now have a fallback SubShader that uses one blend mode for both targets and is picked automatically on those platforms. There the Gradient Opacity field weights overlapping particles towards the one drawn last instead of averaging them by coverage; other platforms are unchanged.
- Setup Wizard: checks that passed (✓) were drawn with Unity's info icon, so a fully configured project looked like a list of warnings. Passed checks now have no icon; info, warnings and errors keep theirs.
- Player builds: every scene with a `Liquid2DEdgeCollider` logged `Can't remove EdgeCollider2D because Liquid2DEdgeCollider (Script) depends on it` when it loaded. The component tried to destroy its required `EdgeCollider2D` in `Awake`, which Unity refuses, so the `EdgeCollider2D` was never removed anyway. The attempt is gone; behavior is unchanged and the `EdgeCollider2D` keeps taking part in Unity physics (make it a trigger or disable it to block only the liquid).
### Changed
- Editor text that was English-only or bilingual is now in Chinese / English / Japanese: the About window, window titles, the Liquid2D Rigidbody Bridge Inspector messages, the descriptor Inspector's Locate RendererData button, Available tag popup and gradient Copy / Paste menu, and the region spawner's Scene-view status labels.
- Samples: the sample scenes now use the same backgrounds as the Asset Store screenshots, a dark blue grid (`Textures/Backgrounds/bg_store_dark.png`) and, in WaterMix, a neutral light grid (`bg_store_light.png`) that keeps mixed colors easy to read. They live outside `Resources`, so they only end up in a build when a scene that uses them is included.
- Samples: every sample now matches its Asset Store screenshot, and none of them shows the debug particle display any more. WaterAndMagma drops the numbered checkerboard textures on the two rigidbodies and tints the static walls blue-grey; WaterMix frames the mug 1.5 units lower; PixelMilk zooms in on the bottle (orthographic size 22.5 → 10) and no longer uses the Pixel Perfect Camera, so it no longer needs a 16:9 Game view.
- Documentation: new trilingual Pro guide (`README_Pro.md` / `README_Pro_EN.md` / `README_Pro_JA.md` in the repository root) covering the Liquid Preset Library, the Debugger window and the Pro showcase scene; the Free and Pro sections of the READMEs link to it instead of marking the Pro tools as in development.
### Removed
- `AutoRotator` (a generic constant-speed rotation script) is removed from the runtime assembly; nothing in the package used it. If your project used it, replace it with your own one-line script calling `transform.Rotate(0f, 0f, speed * Time.deltaTime)` in `Update`.

## [1.4.0] - 2026-12-06
### Added
- **Setup Wizard** (`Tools/Liquid 2D Simulation/Setup Wizard`). Checks the project's liquid rendering setup and fixes it in one click, listing every change for confirmation first: the URP 2D Renderer, a `Liquid2DFeature` on it, the `LiquidObstructor` / `LiquidOccluder` rendering layers (created at layers 1 / 2 when free, matching the samples; Tags and Layers on Unity 6, URP Global Settings on 2022.3), Feature masks left at Nothing, Base cameras in the open scenes that use a renderer without the Feature, and Liquid2D Volume entries in the open scenes whose masks are Nothing (an active entry overrides the Feature's masks too) or whose NameTag matches no Feature. It never installs packages or switches the render pipeline.
- **Welcome window** (`Tools/Liquid 2D Simulation/Welcome`): opens at editor startup while "Show at startup" is on (default on), with the setup wizard, the imported sample scenes, documentation links and the Pro introduction. Open it from the menu at any time.
- `LICENSE.md` (MIT) and `Third Party Notices.md` (SebLague/Fluid-Sim, MIT) now ship in the package root.
- **Experimental WebGPU support** (Unity 6, Web platform with the WebGPU graphics API): the GPU solver now runs in the browser. WebGPU has no synchronous GPU readback, so there dynamic-rigidbody forces and dead-zone kills take effect 1–3 frames late, and runtime CPU/GPU switching, `gpuReadbackToStore` and the debug gizmos see stale particle data (a warning is logged once). The default WebGL 2 backend is unchanged (no compute, falls back to CPU).
- **Touch input for `Liquid2DMouseInteractor`**: one finger pulls, two or more fingers push, centered on the first finger (new Input System `Touchscreen` and legacy `Input.touchCount`). While fingers are down touch takes priority over the mouse; desktop mouse behavior is unchanged.
- `Liquid2DFeature.RenderFeatureSettings` exposes the Feature's settings, and `Liquid2DEditorUtility` gains the wizard's building blocks (`GetRendererDataArray`, `FindLiquidRendererIndex`, `AddLiquid2DFeature`, `GetRenderingLayerNames`, `EnsureLiquidRenderingLayers`).
### Fixed
- The DevScene sample's Global Volume referenced a Volume Profile outside the package (the dev project's copy), so it lost its profile once imported; it now uses the sample's own `1 WaterAndMagma/Global Volume Profile`.
- The WaterMix and PixelMilk samples' Global Volume pointed at a Volume Profile GUID that no longer existed, which showed up as a missing reference after import; the reference is now cleared (the scenes already rendered without it, so their look is unchanged).
- The DevScene sample shipped an EventSystem with `InputSystemUIInputModule`, which became a missing script in projects without the Input System package (e.g. the Unity 2022.3 URP 2D template). The object is removed; `HandlerUI` already creates an EventSystem at runtime with the module that matches the active input handling.
- Unity 2022.3 package: six assets under `Resources` (the `Materials`, `Prefabs` and `Textures` folders, `baseMap_uVcheck.png`, `baseMap_uVcheckGrid.tga`, `circle.png`) had different GUIDs from the Unity 6 package, so sample references to them were broken (e.g. the `Bg2` sprite in WaterAndMagma). Both packages now use the same GUIDs.
- Player builds no longer show five `CS0414` "assigned but never used" warnings from editor-only fields (`SphGpuSolver`, `Liquid2DDebugGizmos`, `Liquid2DPhysicsConfig`).
- Opening a sample scene no longer logs a `Folder not found` warning when one of the sample search folders (`Assets/Samples/Liquid 2D Simulation` for Git URL installs, `Assets/Plugins/Liquid2DSimulation/Samples` for store packages) does not exist.
### Changed
- Documentation: the READMEs now describe the Free and Pro editions (what each contains, supported Unity versions, Asset Store availability), and that when importing Pro into a project that already has Free from a Git URL you must untick the bundled `Plugins/Liquid2DSimulation` folder in the import window to avoid two assemblies named `Liquid2DSimulation`. The Quick Start now recommends the Setup Wizard for adding the Feature and fixing rendering layers, and the requirements state that WebGL is not officially supported (it falls back to single-threaded CPU mode).
- **At most 3 physics steps are solved per rendered frame** (behavior change). When the frame rate drops, Unity runs several `FixedUpdate`s per frame to catch up; once a solve took longer than the fixed timestep this snowballed and the frame rate collapsed (CPU mode at 40k particles fell to about 2 fps). Steps beyond the cap are now skipped, so an overloaded fluid slows down instead of freezing; particles don't move and apply no fluid forces to rigidbodies in a skipped step. With a 0.02 fixed timestep it never kicks in above roughly 17 fps. Change it with `Liquid2DSimulation.MaxStepsPerFrame` or the new `Max Steps Per Frame` field on `Liquid2DPhysicsConfig` (0 = unlimited, the old behavior).
- CPU mode: the density, pressure and viscosity jobs now walk particles in hash-grid order and read neighbour positions from a contiguous array built with the grid, instead of jumping through memory by slot. The results are the same; the solve is faster because neighbour data stays in cache.
- The per-step active-index rebuild and lifetime expiry now run in one Burst job instead of two managed loops over every particle slot on the main thread, and in GPU mode the active indices are uploaded straight from the native array instead of being copied one by one.
- **Loading a scene in Single mode now clears all particles** (behavior change). The simulation singleton persists across scenes, so the previous scene's particles used to stay in the new one. Additive loads keep them. Turn it off with `Liquid2DSimulation.ClearOnSceneLoad = false` or the new `Clear On Scene Load` field on `Liquid2DPhysicsConfig`. Clearing runs after the new scene's `Awake` / `OnEnable` and before `Start`, so particles spawned in the new scene's `Awake` / `OnEnable` are cleared too; spawn them in `Start`. (A singleton created during the load, e.g. in the first scene, has nothing to clear and skips it.)
- GPU mode: growing the particle buffers now copies the old buffers into the new ones on the GPU instead of reading them back to the CPU and re-uploading, which removes a synchronous GPU→CPU stall on every grow. The CPU particle store is therefore no longer refreshed on grow frames in GPU mode; turn on `gpuReadbackToStore` if you need CPU-side positions.
- The package `README.md` is now the full offline text-only documentation (trilingual): installation, setup wizard, rendering layers, descriptor, scene interaction, spawner, performance and troubleshooting. The illustrated docs stay on GitHub (offline copy: `Source code (zip)` of any release), and `documentationUrl` in `package.json` now points to the main README.
- The sample UI `HandlerUI` moved out of the runtime assembly into the DevScene sample (`Samples~/0 DevScene/HandlerUI.cs`) and is now in the `Fs.Liquid2D.Samples` namespace. Its GUID is unchanged, so the sample scene keeps its reference; projects that referenced the class by its old global name must add `using Fs.Liquid2D.Samples;`.

## [1.3.0] - 2026-08-02
### Added
- **Color Mode (Simple / Gradient).** Each particle descriptor can now choose how its base color is produced. `Simple` keeps the previous flat color; `Gradient` samples an HDR gradient per particle from a physical scalar (speed / density / impact) every frame, driving dynamic looks like flow, foam, and translucent wave crests. See the README "Color Mode" section for the full parameter set.
### Fixed
- Fixed a color-space mismatch: particle colors uploaded via `SetVectorArray` / `ComputeBuffer` were not sRGB→linear converted in linear-color-space projects (unlike `SetColor`), so they rendered darker than material colors like the edge color. Particle colors are now converted at the GPU-upload boundary to match.

## [1.2.0] - 2026-07-03
### Added
- **Unity 2022.3 support (single-source).** One `Runtime` / `Editor` codebase now targets both Unity 6 (URP 17 / Render Graph) and Unity 2022.3 (URP 14) through `#if UNITY_6000_0_OR_NEWER` version macros. On 2022.3 the render pass runs on the classic imperative URP pipeline (no Render Graph) with an identical result. The `2022.3` branch is installed via the `#2022.3` git-URL suffix; the code is shared across both engines, only the Samples differ per version.
- **`RenderingLayerMask` support on Unity 2022.3.** Unity 2022.3 has no built-in `RenderingLayerMask` struct, so a compatible shim plus a custom PropertyDrawer was added: it reads the configured rendering-layer names from URP Global Settings and shows the same checkbox mask popup as Unity 6. On 2022.3 the layer names are edited under `Project Settings → Graphics → URP Global Settings → Rendering Layers (3D)`; usage is otherwise identical to Unity 6.
### Changed
- Colliders now accept **multiple** `nameTag`s: the single-tag field became a `List<string>`, and a collider blocks any particle group matching **any** tag in its list (empty list = all particles). Matching uses a per-collider group bitmask (`Liquid2DColliderData.GroupId` → `GroupMask`) rebuilt once per frame, so the per-particle solver cost is unchanged; the CPU (Burst) and GPU (compute) paths are both updated. The distinct-group count is capped at 32 (int mask); a collider tag resolving beyond that is ignored and logs a one-time warning.
- **Data-breaking:** the collider's legacy single `nameTag` field was removed with no migration path — colliders that had a tag set in existing scenes/prefabs load as an empty list (i.e. affect all particles) and must be re-tagged.
- Lowered the declared minimum dependencies to the Unity 2022.3 baseline: `unity` `2022.3` and `com.unity.render-pipelines.universal` `14.0.12` (previously `6000.2` / URP `17.2.0`). Assembly definition references were switched from GUIDs to explicit names.
- The sample UI (`HandlerUI`) now creates its `EventSystem` with the input module matching the active input backend (new Input System or legacy), so it no longer relies on the legacy Input Manager being enabled.

## [1.1.0] - 2026-07-02
### Added
- `Liquid2DSimulation.ClearAll()` to instantly remove every fluid particle at runtime.
### Changed
- Parallelized the GPU counting-sort prefix sum: replaced the serial single-thread `PrefixSum` with a work-efficient, bank-conflict-free multi-block Blelloch scan (span reduced to O(log n)). Measured ~100 → ~150 FPS at 20k particles (GPU frame time ~10ms → ~6.7ms)on Unity Editor. A serial fallback and an editor-only A/B verification kernel are kept for correctness.
- Amortized-O(1) slot freeing: `FreeSlot` no longer does an O(n) list removal; it now uses version-aware tombstones plus a head pointer with periodic in-place compaction, so per-group churn no longer scales with group size.
- Features whose `nameTag` matches no live particles now early-out of the full-screen render chain (skipping grab / blur / composite).
- Throttled spawns to a maximum of 256 particles per `FixedUpdate` (overflow dropped) to prevent a single-frame avalanche after a stall or under a very high flow rate.
- Weighted-random selection now uses proper zero-weight semantics (sums weights first; a non-positive total returns default).
- Reduced per-frame allocations: reuse the CPU hash-grid and contact buffers across substeps, build the draw matrix directly (skipping `Matrix4x4.TRS`), allocate kill flags only when destroy zones exist, and gate contact sampling on the dynamic-body count.
- Removed dead code: the unreferenced public `StringParameter` / `UIntParameter` Volume types, unused `Equals` / `GetHashCode` overrides, and the write-only `_EdgeStart` shader property.
- The debug particle-draw tool now also works in player builds.
- Clear the last frame of fluid rendering when play mode stops.
### Fixed
- Concave mesh colliders no longer leak particles: closed solid-mesh outlines are convex-decomposed via ear-clip triangulation (each triangle sent to the solver as its own polygon), so concave shapes contain fluid correctly.
- Collider velocity tracking is now gap-aware — it detects skipped fixed steps (e.g. after a hitch) and treats them as a restart instead of producing a huge phantom velocity.
- Fix a `Mesh` leak: the in-shader quad mesh created per Feature is now destroyed on `Dispose`.
- Wrap `SphCpuSolver.Step` in try/finally so `TempJob` buffers are always released even if a job throws (editor safety system / NaN).
- Move the GPU `MixColor` budget after the contact check to match CPU behavior; add a `count > 0` guard to the GPU grow full-reupload; add `Liquid2DRigidbodyBridge.InvalidateBodyCache()`.
- Hardening: the Spawner no longer starts an ejection burst in edit mode via `OnValidate`; `Loader`'s default load null-checks and logs; force dispatch uses Unity-Object null semantics to safely handle destroyed MonoBehaviours; synchronous GPU→CPU debug readbacks are now editor-only.
- Fix a compute-shader warning by using unsigned division in the `AddBlockOffsets` kernel (`Liquid2DSph.compute`).

## [1.0.8] - 2026-06-27
### Added
- Colliders now support Push and Submerge interaction modes. Push shoves fluid particles away (for fluid containers); Submerge lets fluid cover the collider for more natural floating/sinking of objects in water.
### Changed
- Updated the demo sample scenes (DevScene, WaterAndMagma).
### Fixed
- Fix custom shaders (CombineTwo / GrabAsBg / Clone / Liquid2DParticleGpu) being stripped at build time, causing a black screen in player builds.
- Fix shader keyword variants (opacity / edge / pixel / distort / occluder / ignore-bg-color) being stripped at build time, causing editor/build visual mismatch (e.g. transparent water turning opaque). Runtime-toggled keywords now use multi_compile.
- Fix the Volume override for Distort.Magnitude not being merged; refactored Volume merging into a unified CopyFrom entry point (per-field copy into existing nested instances, no per-frame allocation).
- Fix the core-keep blur picking the wrong texture on odd iteration counts.
- Fix pixelation breaking under RenderTexture / split-screen / Render Scale by using the camera render target size.
- Fix the _PIXEL_BG keyword lingering on the shared material after pixelation is turned off.
- Fix GPU residual particles by resetting the render count to zero when emptied.
- Fix a GPU→CPU teleport when switching solvers by reading back GPU state before the switch.
- Fix a latent bug where the ScatterSpawn sentinel could overwrite slot 0.
- Fix a build compile error.

## [1.0.7] - 2026-06-22
### Changed
- Major release: replaced Unity's physics with a self-developed SPH (dual-density) fluid particle solver. Particles are now pure data (no per-particle GameObject), supporting tens of thousands of particles with CPU (Job System + Burst) and GPU (Compute Shader) modes.
- Introduced the Liquid2DParticleDescriptor (ScriptableObject) to define particle types, replacing the particle prefab.
- Added two-way coupling between fluid and rigidbodies (Liquid2DRigidbodyBridge): wash-away and buoyancy/float.
- Added force fields to apply directional/area forces to particles.

## [0.9.5] - 2025-11-15
### Changed
- The SpawnOne method for generating liquid particles provides an onSpawned callback to retrieve the spawned particle.
### Fixed
- Fix a bug where liquid particles were destroyed using Unity’s built-in Destroy instead of the custom destruction method provided by the loader (such as a pool).

## [0.9.4] - 2025-11-08
### Changed
- In the liquid Spawner, change the SpawnOne method (which generates a single particle) to public.

## [0.9.3] - 2025-11-03
### Changed
- Prompt when modifying the liquid particle NameTag. Updated the comparison rules for NameTag.
- Updated the liquid spawner : added options to adjust the flow rate factor and jet force factor. The diagram size in the Scene view is now fixed relative to the camera zoom.
- Added a new scene Minisize to demonstrate how to adjust liquid particle-related prefabs and parameters when the camera size is smaller.
- Updated the example images in the README.
- Other updates and adjustments, with improved code comments.

## [0.9.2] - 2025-10-22
### Fixed
- Fix the issue where the liquid2DLayerMask could not be modified when loading the plugin package via UPM. Remove liquid2DLayerMask and unify the identification of the Renderer Feature, liquid particles, and Volume using nameTag.

## [0.9.1] - 2025-10-21
### Fixed
- Fix the issue where the GUIDs in the .meta files of IRandomData and Random are identical to those in the .meta files of the Random utility scripts under Fs.Utility, causing a conflict.

## [0.9.0] - 2025-10-13
### Changed
- Liquid particle color mixing.
- Added occluder rendering feature, allowing you to set layers that occlude the liquid.
- Added demo sample "WaterMix" for color mixing. "Milk" for occluder rendering and pixel effects.

## [0.8.0] - 2025-09-24
- Initial release.