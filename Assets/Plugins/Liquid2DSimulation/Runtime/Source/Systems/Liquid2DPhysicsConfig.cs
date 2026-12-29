using Unity.Mathematics;
using UnityEngine;
using Fs.Liquid2D.Localization;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 2D 流体物理配置组件（可选）。配置 SPH 双密度求解器的全局参数（<see cref="Liquid2DSimulation.Params"/>）、
    /// 计算模式、按 nameTag 的存活上限与物理固定时间步长。将其挂载到场景中任意常驻对象上即可。
    /// 2D fluid physics config component (optional). Configures the SPH dual-density solver's global parameters
    /// (<see cref="Liquid2DSimulation.Params"/>), compute mode, per-nameTag alive cap, and the physics fixed timestep.
    /// Attach it to any persistent object in the scene.
    /// 2D 流体物理設定コンポーネント（オプション）。SPH デュアル密度ソルバーのグローバルパラメータ、計算モード、
    /// nameTag ごとの生存上限、物理固定タイムステップを設定します。シーン内の常駐オブジェクトにアタッチします。
    /// <para>设置是全局静态的：之后加载的场景里没有本组件时沿用上一次应用的值；同时有多个时后应用的生效。
    /// The settings are global: a scene loaded later without this component keeps the last applied values, and with several of them the last one applied wins.
    /// 設定はグローバルです：本コンポーネントがないシーンを後でロードすると最後に適用した値が残り、複数ある場合は最後に適用したものが有効です。</para>
    /// </summary>
    [AddComponentMenu("Liquid 2D/Systems/Liquid 2D Physics Config")]
    public class Liquid2DPhysicsConfig : MonoBehaviour
    {
        #region Description 使用说明 // 使用説明

        // ─────────────────────────────────────────────────────────────────────────────
        // 【GPU 模式下从 CPU 读取粒子数据】gpuReadbackToStore 使用流程
        //
        // 默认（gpuReadbackToStore = false）：GPU 模式下粒子数据常驻 GPU，CPU 侧 store 仅在扩容帧同步，
        //   其余帧是陈旧数据 —— 任何走 store 的 CPU 读取（GetPosition/GetVelocity/Gizmos）都不可靠。
        //   注意：Liquid2DDebugParticleDisplay 与正式 Feature 渲染直读 GPU 缓冲，不经过 store，不受此开关影响、无需开启。
        //
        // 开启（gpuReadbackToStore = true）：每个 FixedUpdate 的 GPU Step 之后，SphGpuSolver.ReadbackToStore 会把
        //   position / velocity / color / lastMix 从 GPU 缓冲全量回读进 CPU store，当帧即为最新。
        //   ⚠ 这是同步 GPU→CPU 阻塞点，粒子越多越慢，除非有业务需求要使用 CPU 数据，否则正式使用务必关闭。
        //
        // 【Reading Particle Data from CPU in GPU Mode】gpuReadbackToStore Workflow
        //
        // Default (gpuReadbackToStore = false): In GPU mode, particle data permanently resides on the GPU.
        // The CPU-side store is only synchronized during expansion frames;
        // in all other frames, the data is stale —— any CPU reads via the store (GetPosition/GetVelocity/Gizmos) are unreliable.
        // Note: Liquid2DDebugParticleDisplay and the official Feature rendering read directly from the GPU buffer
        // without going through the store, so they are unaffected by this switch and do not require it to be enabled.
        //
        // Enabled (gpuReadbackToStore = true): After the GPU Step of each FixedUpdate,
        // SphGpuSolver.ReadbackToStore will read back all position / velocity / color / lastMix data
        // from the GPU buffer into the CPU store, making it up-to-date within the same frame.
        // ⚠ This is a synchronous GPU→CPU bottleneck (blocking point). The more particles there are, the slower it becomes.
        // Unless there is a specific gameplay/business requirement to use CPU data, it MUST be turned off for production/official use.
        //
        // 【GPUモードにおけるCPUからのパーティクルデータ読み込み】gpuReadbackToStore の使用フロー
        //
        // デフォルト（gpuReadbackToStore = false）：GPUモードでは、パーティクルデータは常にGPU上に常駐します。
        //   CPU側の store は拡充フレーム（メモリ拡張時）のみ同期され、
        //   その他のフレームでは古いデータ（Stale Data）となります —— store を経由するすべてのCPU読み込み（GetPosition/GetVelocity/Gizmos）は信頼できません。
        //   注意：Liquid2DDebugParticleDisplay および正式な Feature レンダリングは、store を経由せずGPUバッファから直接読み込むため、
        //   このスイッチの影響を受けず、有効にする必要はありません。
        //
        // 有効化（gpuReadbackToStore = true）：各 FixedUpdate の GPU Step の後、
        //   SphGpuSolver.ReadbackToStore が position / velocity / color / lastMix を
        //   GPUバッファから CPU store へ全量リードバック（回読）し、そのフレーム内で最新データとなります。
        //   ⚠ これはGPU→CPUの同期ブロッキングポイント（ボトルネック）であり、パーティクル数が多ければ多いほど処理が遅くなります。
        //   CPU側のデータを必要とする業務・仕様上の要求がない限り、正式リリース/本番環境では必ず無効（false）にしてください。
        // -----------------------------------------------------------------------------
        // 【Use Cases】
        // we can read particle data from CPU store in GPU mode only when gpuReadbackToStore = true. Two common use cases:
        //   1) single particle query (GetPosition/GetVelocity/IsAlive):
        //        var h = Liquid2DSimulation.Instance.Spawn(descriptor, pos, vel, ...);
        //        float2 p = Liquid2DSimulation.Instance.GetPosition(h);
        //        float2 v = Liquid2DSimulation.Instance.GetVelocity(h);
        //        bool alive = Liquid2DSimulation.Instance.IsAlive(h);
        //   2) batch particle query (debug gizmos, or any other CPU-side processing):
        //        if (Liquid2DSimulation.TryGetRenderData(out var store, out var active, out int count, out var descriptors))
        //        {
        //             for (int i = 0; i < count; i++)
        //             {
        //                  int slot = active[i];                 // 紧凑活动索引 → slot
        //                  float2 pos = store.positions[slot];   // 同理 velocities / colors / radii / typeId
        //             }
        //        }
        // ─────────────────────────────────────────────────────────────────────────────
        // 【双向耦合与回读】动态体（挂 Liquid2DRigidbodyBridge 的碰撞体）的「冲走」与「浮力」走独立的 per-body
        //   小数组回读（仅在存在动态体时触发），与 gpuReadbackToStore 无关 —— 因此 GPU 模式下无需开启
        //   gpuReadbackToStore 即可正常冲走/漂浮。gpuReadbackToStore 只服务于直接读 CPU store 的逐粒子功能。
        // 【Two-way coupling & readback】The "wash away" and "buoyancy" of dynamic bodies (colliders carrying
        //   Liquid2DRigidbodyBridge) use an independent per-body small-array readback (only when dynamic bodies exist),
        //   unrelated to gpuReadbackToStore — so wash/float work in GPU mode WITHOUT enabling gpuReadbackToStore.
        //   gpuReadbackToStore only serves per-particle features that read the CPU store directly.
        // 【双方向カップリングと回読】動的体（Liquid2DRigidbodyBridge 付きコライダー）の「押し流し」「浮力」は
        //   独立した per-body 小配列回読（動的体がある時のみ）を使い、gpuReadbackToStore とは無関係。
        //   よって GPU モードでも gpuReadbackToStore を有効にせず押し流し/浮遊が動作します。
        // ─────────────────────────────────────────────────────────────────────────────

        #endregion

        [SerializeField, LocalizationTooltip(
             "在 Awake 时自动应用以下设置。",
             "Automatically apply the settings below on Awake.",
             "Awake 時に以下の設定を自動適用します。")]
        private bool applyOnAwake = true;

        [Header("Solver")]
        [SerializeField, LocalizationTooltip(
             "计算平台模式。CPU 为 Job System + Burst；GPU 为 Compute Shader（数据常驻 GPU，适合高粒子数）。",
             "Compute platform mode. CPU = Job System + Burst; GPU = Compute Shader (GPU-resident data, for high particle counts).",
             "計算プラットフォームモード。CPU は Job System + Burst、GPU は Compute Shader（GPU 常駐、高粒子数向け）。")]
        private Liquid2DSimulationMode mode = Liquid2DSimulationMode.Gpu;

        [SerializeField, LocalizationTooltip(
             "全局颜色混合算法。LinearRgb：线性 RGB 平均（旧行为，蓝+黄=灰）。Oklab：感知均匀色彩空间混合，颜色过渡自然（默认）。Ryb：RYB 颜料色轮，蓝+黄=绿。",
             "Global color-mixing algorithm. LinearRgb: linear-RGB average (legacy; blue+yellow=grey). Oklab: perceptually-uniform mixing, natural transitions (default). Ryb: RYB pigment wheel, blue+yellow=green.",
             "グローバル色混合アルゴリズム。LinearRgb：線形 RGB 平均（旧動作、青+黄=灰）。Oklab：知覚均一混合（デフォルト）。Ryb：RYB 顔料色相環、青+黄=緑。")]
        private Liquid2DColorMixMode colorMixMode = Liquid2DColorMixMode.Oklab;

        // 渐变时间平滑量已移至每描述符（Liquid2DParticleRenderSettings.GradientSmoothing），可为不同流体独立配置，此处不再全局设置。
        // Gradient temporal smoothing moved to per-descriptor (Liquid2DParticleRenderSettings.GradientSmoothing) for per-fluid control; no longer a global setting here.
        // グラデーション時間平滑は記述子ごと（Liquid2DParticleRenderSettings.GradientSmoothing）に移動。

        [SerializeField, LocalizationTooltip(
             "⚠ 性能警告：GPU 模式下每帧把粒子数据从 GPU 全量回读到 CPU。仅在需要让依赖 CPU 数据的功能" +
             "（Liquid2DDebugGizmos 调试可视化、GetPosition/GetVelocity 查询）在 GPU 模式下工作时才开启。" +
             "这是同步 GPU→CPU 阻塞点，会严重降低性能（粒子越多越明显），正式使用务必关闭。Liquid2DDebugParticleDisplay 与正式 Feature 渲染不受影响、无需此开关。",
             "⚠ Performance warning: in GPU mode, reads ALL particle data back from GPU to CPU every frame. Enable ONLY when you need " +
             "CPU-data-dependent features (Liquid2DDebugGizmos visualization, GetPosition/GetVelocity queries) to work under GPU mode. " +
             "This is a synchronous GPU→CPU stall that severely degrades performance (worse with more particles); keep it OFF for production. " +
             "Liquid2DDebugParticleDisplay and the official Feature rendering are unaffected and do not need this.",
             "⚠ 性能警告：GPU モードで毎フレーム全粒子データを GPU から CPU へ回読します。CPU データ依存機能" +
             "（Liquid2DDebugGizmos、GetPosition/GetVelocity）を GPU モードで使う場合のみオンにしてください。" +
             "同期 GPU→CPU ストールで性能が大幅に低下します（粒子が多いほど顕著）。本番では必ずオフに。Liquid2DDebugParticleDisplay と正式 Feature 描画は影響を受けません。")]
        private bool gpuReadbackToStore;

        [SerializeField, LocalizationTooltip(
             "GPU 模式下，销毁区域与刚体受力的结果改为异步回读。关闭时（默认），场景里有销毁区域或动态刚体的话，主线程每个物理步都要等 GPU 算完。" +
             "打开后不用等（只有 GPU 落后满 3 帧时才等一下），但结果晚 1～3 帧：粒子进入销毁区域后多留 1～3 帧才消失，刚体受到的流体力也是 1～3 帧之前的（浮力会按刚体这期间的移动修正，浮体照样停得住）。WebGPU 只能异步，与本开关无关。",
             "Under GPU mode, read dead-zone results and body forces back asynchronously. When off (default), the main thread waits for the GPU on every physics step " +
             "if the scene has dead zones or dynamic bodies. When on it doesn't wait (only when the GPU is a full 3 frames behind), but results arrive 1–3 frames late: particles stay 1–3 frames longer after entering " +
             "a dead zone, and bodies feel fluid forces from 1–3 frames ago (buoyancy is corrected for how far the body has moved since, so floating bodies still come to rest). WebGPU is always asynchronous regardless of this switch.",
             "GPU モードで破棄領域と剛体への力の結果を非同期で回読します。オフ（既定）では、破棄領域や動的剛体があると毎物理ステップでメインスレッドが GPU を待ちます。" +
             "オンにすると待ちませんが（GPU が 3 フレーム分遅れた場合のみ待つ）、結果は 1～3 フレーム遅れます（粒子が破棄領域に入ってから消えるまで、剛体が受ける流体力。浮力はその間の剛体の移動量で補正され、浮体はきちんと静止します）。WebGPU は本設定に関係なく常に非同期です。")]
        private bool _gpuAsyncReadback;

        [SerializeField, LocalizationTooltip(
             "渲染插值。粒子只在物理步里移动（默认每秒 50 次），屏幕刷新率更高时流动会一顿一顿；打开后画面在最近两个物理步的位置之间取值，每帧都在动。" +
             "代价是画面比物理晚一个物理步（默认 20 毫秒）。只影响画面，不影响物理。与液体接触的刚体请把 Rigidbody2D 的 Interpolate 也打开，否则物体和水面会差一步。",
             "Render interpolation. Particles move only in physics steps (50 per second by default), so the flow stutters on screens that refresh faster. When on, the picture moves between the positions " +
             "of the last two physics steps, so it advances every frame, but is one physics step behind (20 ms by default). Only the picture is affected, not the physics. " +
             "Also turn on Interpolate on the Rigidbody2D of bodies touching the liquid, or they and the surface are one step apart.",
             "描画補間。粒子は物理ステップ（既定で毎秒 50 回）でしか動かないため、リフレッシュレートの高い画面では流れがカクつきます。オンにすると直近 2 ステップの位置の間を補間して毎フレーム動きますが、" +
             "描画が 1 物理ステップ（既定 20 ミリ秒）遅れます。影響するのは描画だけで、物理は変わりません。液体に触れる剛体は Rigidbody2D の Interpolate もオンにしてください（オフのままだと物体と水面が 1 ステップずれます）。")]
        private bool _renderInterpolation;

        [SerializeField, LocalizationTooltip("重力加速度。", "Gravity acceleration.", "重力加速度。")]
        private Vector2 gravity = new Vector2(0f, -9.8f);

        [SerializeField, Min(0.01f), LocalizationTooltip(
             "光滑核半径 h（约 2–4 × 粒子半径）。决定邻居范围与网格 cell 大小。",
             "Smoothing radius h (~2–4 × particle radius). Sets neighbor range and grid cell size.",
             "平滑核半径 h（粒子半径の約 2–4 倍）。近傍範囲とグリッド cell サイズを決定。")]
        private float smoothingRadius = 0.35f;

        [SerializeField, Min(0.01f), LocalizationTooltip(
             "目标静止密度 ρ0。压力按 (密度-ρ0)·压力系数 计算；越大流体越“紧实”。此处是全局配置，你可在每个材质 Liquid2DParticleMaterial 中单独设置 TargetDensityScale 来为每种材质指定不同的目标静止密度。",
             "Target rest density ρ0. Pressure = (density - ρ0)·pressureMultiplier; higher packs tighter. This is a global config; you can set TargetDensityScale in each Liquid2DParticleMaterial to specify different target rest densities for each material.",
             "目標静止密度 ρ0。圧力 = (密度-ρ0)·圧力係数。大きいほど密度が高く“ぎっしり”。これはグローバル設定で、各 Liquid2DParticleMaterial の TargetDensityScale で材質ごとに異なる目標静止密度を指定できます。")]
        private float targetDensity = 55f;
        
        // pressureMultiplier = 500, targetDensity * Liquid2DParticleMaterial.Material.TargetDensityScale = 55 左右是一个表现良好的水流体参数组合，过大过小都会导致不稳定。

        [SerializeField, Min(0f), LocalizationTooltip(
             "压力系数 k。密度偏差转换为压力的强度，越大越不可压缩、越“弹”。值过小会导致越底层粒子约被挤压到一起，导致整体体积的缩小。",
             "Pressure multiplier k. Converts density deviation to pressure; higher is more incompressible/springy. Too low and lower-layer particles get squeezed together, shrinking the overall volume.",
             "圧力係数 k。密度偏差を圧力に変換する強度。大きいほど非圧縮的で弾性的。小さすぎると下層の粒子が押しつぶされ、全体の体積が縮小します。")]
        private float pressureMultiplier = 500f;

        [SerializeField, Min(0f), LocalizationTooltip(
             "近密度压力系数。增强近距离刚性，防止粒子相互重叠/穿插。",
             "Near-pressure multiplier. Adds short-range stiffness to prevent particle overlap.",
             "近密度圧力係数。近距離の剛性を加え、粒子の重なりを防止。")]
        private float nearPressureMultiplier = 5f;

        [SerializeField, Min(0f), LocalizationTooltip(
             "全局粘性强度（材质 viscosity 叠加于此）。越大越粘稠、流动越缓。",
             "Global viscosity strength (material viscosity adds to this). Higher is thicker and slower.",
             "グローバル粘性強度（マテリアル粘性が加算）。大きいほど粘く遅い。")]
        private float viscosityStrength = 0.03f;

        [SerializeField, Range(0f, 1f), LocalizationTooltip(
             "碰撞反弹能量保留系数（0–1）。0 完全吸能、1 完全弹回。",
             "Collision bounce retention (0–1). 0 = fully absorb, 1 = fully bounce.",
             "衝突反発の保持係数（0–1）。0 は吸収、1 は完全反発。")]
        private float collisionDamping = 0.95f;

        [SerializeField, Min(1), LocalizationTooltip(
             "子步进数（每个固定步细分，提升快速运动与高压力稳定性）。默认物理步长（0.02 秒）下至少用 2，1 子步时稀的液体会喷飞。",
             "Substeps (subdivide each fixed step; improves fast-motion and high-pressure stability). Use at least 2 at the default 0.02 s timestep: with 1, thin liquids blow up.",
             "サブステップ数（固定ステップを細分し高速運動/高圧の安定性向上）。既定の物理ステップ（0.02 秒）では 2 以上にしてください。1 だとさらさらした液体が飛び散ります。")]
        private int substeps = 3;

        [SerializeField, Min(0f), LocalizationTooltip(
             "最大粒子速度（世界单位/秒，0 表示不限制）。防止压力参数过大导致粒子速度失控乱飞，建议设为喷射力的 3–5 倍。",
             "Maximum particle speed (world units/s; 0 = unlimited). Prevents runaway velocities from high pressure settings; recommend 3–5× the ejection velocity.",
             "最大パーティクル速度（ワールド単位/秒、0 は無制限）。圧力過大による速度暴走を防ぎます。噴射速度の 3～5 倍を推奨。")]
        private float maxSpeed = 40f;

        [Header("Limits")]
        [SerializeField, Min(0), LocalizationTooltip(
             "每个 nameTag 的最大存活粒子数（0 表示不限制）。超出回收最旧。",
             "Max alive particles per nameTag (0 = no limit). Oldest recycled when exceeded.",
             "nameTag ごとの最大生存粒子数（0 は無制限）。超過時は最古を回収。")]
        private int maxParticlesPerTag;

        [SerializeField, LocalizationTooltip(
             "以 Single 模式加载场景时清空上一个场景的粒子（Additive 加载不清空）。本组件在 Awake 里应用，所以对加载本场景这一次就生效。" +
             "注意：在新场景 Awake/OnEnable 里生成的粒子也会被清掉，请改到 Start 里生成。",
             "Clear the previous scene's particles when a scene is loaded in Single mode (Additive loads keep them). This component applies on Awake, " +
             "so it already takes effect for the load of this scene. Note: particles spawned in the new scene's Awake/OnEnable are cleared too; spawn them in Start.",
             "Single モードでシーンをロードした時に前のシーンの粒子をクリアします（Additive ロードでは保持）。本コンポーネントは Awake で適用されるため、" +
             "このシーンのロード時点から有効です。注意：新シーンの Awake/OnEnable で生成した粒子も消えます。Start で生成してください。")]
        private bool _clearOnSceneLoad = true;

        [SerializeField, LocalizationTooltip(
             "是否覆盖物理固定时间步长（fixedDeltaTime）。运行中关掉，或加载了没勾它的 Physics Config 时，恢复成覆盖之前的值。",
             "Whether to override the physics fixed timestep (fixedDeltaTime). The value from before the override comes back when this is turned off while running, or when a Physics Config that has it off is loaded.",
             "物理の固定タイムステップ（fixedDeltaTime）を上書きするか。実行中にオフにするか、これがオフの Physics Config がロードされると、上書き前の値へ戻ります。")]
        private bool overrideFixedTimestep;

        [SerializeField, Min(0.001f), LocalizationTooltip(
             "物理固定时间步长（秒）。引擎默认 0.02（50Hz）。",
             "Physics fixed timestep (seconds). Engine default is 0.02 (50Hz).",
             "物理の固定タイムステップ（秒）。エンジン既定は 0.02（50Hz）。")]
        private float fixedTimestep = 0.02f;

        [SerializeField, Min(0), LocalizationTooltip(
             "每个渲染帧最多求解几个物理步（0 表示不限）。帧率太低时 Unity 会在一帧里补跑多个 FixedUpdate，求解耗时一旦超过固定步长就会越补越卡；" +
             "超出上限的物理步不求解，流体在过载时变成慢动作而不是卡死。默认 3：固定步长 0.02 时，渲染帧率不低于约 17 fps 就不会触发。" +
             "用 Time.timeScale 快进时每帧的物理步更多，要调到不小于 timeScale ÷ 帧率 ÷ 固定步长（向上取整），否则流体比别的东西慢。",
             "Max physics steps solved per rendered frame (0 = unlimited). At low frame rates Unity runs several FixedUpdates in one frame to catch up; " +
             "once a solve takes longer than the fixed timestep this snowballs. Steps beyond the cap are not solved, so an overloaded fluid slows down " +
             "instead of freezing. Default 3: with a 0.02 fixed timestep it never kicks in above roughly 17 fps. " +
             "Fast-forwarding with Time.timeScale takes more steps per frame: set this to at least timeScale / frame rate / fixed timestep, rounded up, or the fluid falls behind everything else.",
             "1 描画フレームあたりに解く物理ステップの上限（0 は無制限）。フレームレートが低いと Unity は 1 フレームで複数の FixedUpdate を追いかけ実行し、" +
             "解算時間が固定ステップを超えると雪だるま式に重くなります。上限を超えたステップは解かず、過負荷時の流体は止まらずスローモーションになります。" +
             "既定 3：固定ステップ 0.02 なら約 17 fps 以上では発動しません。" +
             "Time.timeScale で早送りすると 1 フレームのステップ数が増えるため、timeScale ÷ フレームレート ÷ 固定ステップ（切り上げ）以上にしてください。足りないと流体だけ遅れます。")]
        private int _maxStepsPerFrame = 3;

        [Header("Editor")]
        // 只在 #if UNITY_EDITOR 代码里读取：Player 编译时屏蔽 CS0414（字段不能包进 #if，否则序列化布局不一致）。
#pragma warning disable 0414
        [SerializeField, LocalizationTooltip(
             "仅编辑器：退出 Play 模式时清空渲染内容，避免停止后画面停留在最后一帧流体上。" +
             "（模拟单例是 HideAndDontSave 对象，退出 Play 不会被引擎自动销毁，会带着上一帧粒子残留进编辑模式被反复合成；" +
             "本开关在退出时主动销毁单例并刷新 Game 视图。）场景里没有本组件时也会清空；只有关掉本开关才保留最后一帧。不影响运行时与打包。",
             "Editor only: clear the rendered content when exiting Play mode, so the view does not stay on the last fluid frame after stop. " +
             "(The simulation singleton is a HideAndDontSave object the engine does NOT auto-destroy on Play exit; it would linger into edit mode " +
             "carrying last-frame particles and keep getting composited. This switch destroys the singleton on exit and refreshes the Game view.) Scenes without this component are cleared too; the last frame stays only when this is turned off. No effect at runtime or in builds.",
             "エディタ専用：Play モード終了時に描画内容をクリアし、停止後に画面が最後の流体フレームに留まらないようにします。" +
             "（シミュレーション単例は HideAndDontSave オブジェクトで、Play 終了時にエンジンが自動破棄せず、前フレームの粒子を保持したまま" +
             "編集モードへ残留し合成され続けます。本スイッチは終了時に単例を破棄し Game ビューを更新します。）本コンポーネントがないシーンでもクリアされ、オフにした場合のみ最後のフレームが残ります。実行時・ビルドには影響しません。")]
        private bool clearRenderOnExitPlayMode = true;
#pragma warning restore 0414

        // 第一个启用且 applyOnAwake 的实例，只用来提示重复。 // The first enabled auto-applying instance, only to report a second one. // 重複警告用の最初のインスタンス。
        private static Liquid2DPhysicsConfig _first;

        // 覆盖固定步长之前的值，和覆盖成的值（0 = 现在没有覆盖）。静态的：换了场景，由别的实例来恢复。
        // The fixed timestep before it was overridden and the value it was overridden with (0 = not overridden now). Static, because after a scene change another instance restores it.
        // 上書き前の固定タイムステップと、上書きした値（0 = 現在は上書きなし）。シーンが変わると別のインスタンスが元に戻すため静的。
        private static float _originalFixedDeltaTime, _overriddenFixedDeltaTime;

        private void Awake()
        {
            if (applyOnAwake) Apply();
        }

        private void OnEnable()
        {
            if (!applyOnAwake) return;
            if (!_first) _first = this;
            else if (_first != this)
                Debug.LogWarning($"[Liquid2D] More than one Liquid2DPhysicsConfig applies on Awake ('{_first.name}' and '{name}'). " +
                                 "The settings are global, so the last one applied wins.", this);
        }

        private void OnDisable()
        {
            if (_first == this) _first = null;
        }

        /// <summary>
        /// 应用当前配置，但不碰物理步长：不覆盖，也不恢复。
        /// Apply the current configuration but leave the physics timestep alone: neither override nor restore it.
        /// 物理ステップ以外の設定を適用します（上書きも復元もしません）。
        /// </summary>
        public void ApplyExceptTimestep()
        {
            Liquid2DSimulation.Mode = mode;
            Liquid2DSimulation.ColorMixMode = colorMixMode;
            Liquid2DSimulation.GpuReadbackToStore = gpuReadbackToStore;
            Liquid2DSimulation.GpuAsyncReadback = _gpuAsyncReadback;
            Liquid2DSimulation.RenderInterpolation = _renderInterpolation;
            Liquid2DSimulation.MaxParticlesPerTag = maxParticlesPerTag;
            Liquid2DSimulation.ClearOnSceneLoad = _clearOnSceneLoad;
            Liquid2DSimulation.MaxStepsPerFrame = _maxStepsPerFrame;
            Liquid2DSimulation.Params = new SolverParams
            {
                Gravity = new float2(gravity.x, gravity.y),
                H = smoothingRadius,
                TargetDensity = targetDensity,
                PressureMultiplier = pressureMultiplier,
                NearPressureMultiplier = nearPressureMultiplier,
                ViscosityStrength = viscosityStrength,
                CollisionDamping = collisionDamping,
                PredictionFactor = 1f / 120f,
                Substeps = substeps,
                MaxSpeed = maxSpeed,
            };
        }

        /// <summary>
        /// 应用当前配置。没勾 Override Fixed Timestep 时，把别的 Physics Config 覆盖过的物理步长恢复成原来的值；期间被脚本改成别的值的，不动它。
        /// Apply the current configuration. With Override Fixed Timestep off, a physics timestep overridden by another Physics Config goes back to its original value, unless a script has changed it since.
        /// 現在の設定を適用します。Override Fixed Timestep がオフの場合、別の Physics Config が上書きした物理ステップは元の値へ戻ります（その後スクリプトが変更した場合はそのまま）。
        /// </summary>
        public void Apply()
        {
            ApplyExceptTimestep();

            if (overrideFixedTimestep && fixedTimestep > 0f)
            {
                if (_originalFixedDeltaTime <= 0f) _originalFixedDeltaTime = Time.fixedDeltaTime;
                Time.fixedDeltaTime = fixedTimestep;
                _overriddenFixedDeltaTime = Time.fixedDeltaTime; // 读回来的：引擎存的值可能差一点。 // Read back: what the engine stores may differ slightly. // 読み戻した値（エンジンの保持値はわずかに異なりうる）。
            }
            else
            {
                // 不是覆盖成的那个值，就是脚本后来改的，留着。脚本读出来再写回去会差一点，所以不用等号。 // Any other value was set by a script since; keep it. Reading the value and writing it back changes it slightly, hence no exact comparison. // 上書きした値と違えば、後からスクリプトが設定した値なので残す。読み出して書き戻すとわずかにずれるため、厳密には比較しない。
                if (_originalFixedDeltaTime > 0f && Mathf.Abs(Time.fixedDeltaTime - _overriddenFixedDeltaTime) < 1e-6f) Time.fixedDeltaTime = _originalFixedDeltaTime;
                _originalFixedDeltaTime = _overriddenFixedDeltaTime = 0f;
            }
        }

#if UNITY_EDITOR
        // 编辑模式预览用：套用设置，返回物理步长（没有覆盖时就是传入的）。不写 Time.fixedDeltaTime：编辑模式里它是工程设置，改了会留下来。
        // For the edit-mode preview: applies the settings and returns the physics timestep (the one passed in unless overridden). Doesn't write Time.fixedDeltaTime, which in edit mode is a project setting and would stay changed.
        // 編集モードのプレビュー用：設定を適用し、物理ステップを返す（上書きがなければ渡された値）。編集モードの Time.fixedDeltaTime はプロジェクト設定で、変更が残るため書き込まない。
        internal float ApplyForPreview(float timestep)
        {
            if (!applyOnAwake) return timestep;
            ApplyExceptTimestep();
            return overrideFixedTimestep && fixedTimestep > 0f ? fixedTimestep : timestep;
        }

        // 关闭 Domain Reload 时静态字段会带进下一次 Play。 // Statics survive into the next Play when Domain Reload is off. // Domain Reload 無効時は静的フィールドが次の Play に残ります。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _originalFixedDeltaTime = _overriddenFixedDeltaTime = 0f;

        private void OnValidate()
        {
            // 只管场景里启用着的：工程里的预制体一被加载也会走到这里，预制体编辑模式里的不算在运行。 // Only one that is enabled in a scene: merely loading a prefab asset gets here as well, and objects in Prefab Mode don't count as playing. // シーンで有効なものだけ：プレハブアセットはロードされるだけでここに来る。Prefab Mode のものは再生中とみなされない。
            if (applyOnAwake && Application.IsPlaying(this) && isActiveAndEnabled)
                Apply();
        }

        // 退出 Play 模式时清空渲染内容。模拟单例是 HideAndDontSave 对象，退出 Play 不会被引擎自动销毁，会带着
        // 上一帧粒子数据残留进编辑模式，导致渲染链路把最后一帧流体反复合成（看似“冻结”）。进入编辑模式时主动销毁
        // 单例（_instance 置空 → Pass 早退不再合成），再强制重绘一次 Game 视图刷新空画面即可清空。
        // 场景里没有本组件时也清空；只有存在本组件且都关掉了 clearRenderOnExitPlayMode 时才保留。
        // Clear the rendered content when exiting Play mode. The simulation singleton is a HideAndDontSave object the engine
        // does NOT auto-destroy on Play exit; it lingers into edit mode carrying last-frame particle data, so the render chain
        // keeps compositing the final fluid frame ("frozen"). On entering edit mode, destroy the singleton (_instance becomes
        // null → the Pass early-outs and stops compositing), then force one Game-view repaint to refresh the now-empty result.
        // Also clears when the scene has no Liquid2DPhysicsConfig; skipped only when there are some and all of them have
        // clearRenderOnExitPlayMode turned off.
        // Play モード終了時に描画内容をクリアします。シミュレーション単例は HideAndDontSave オブジェクトで、Play 終了時に
        // エンジンが自動破棄せず、前フレームの粒子データを保持したまま編集モードへ残留し、描画チェーンが最後の流体
        // フレームを合成し続けます（“フリーズ”）。編集モード移行時に単例を破棄（_instance が null → Pass が早期離脱し
        // 合成停止）し、Game ビューを一度強制再描画して空の結果へ更新すればクリアできます。
        // 本コンポーネントがないシーンでもクリアします。存在し、すべて clearRenderOnExitPlayMode がオフの場合のみ残します。
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterClearRenderOnExitPlayMode()
        {
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state != UnityEditor.PlayModeStateChange.EnteredEditMode) return;

                var configs = FindObjectsByType<Liquid2DPhysicsConfig>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (configs.Length > 0 && !System.Array.Exists(configs, c => c.clearRenderOnExitPlayMode)) return;

                // 先销毁残留的模拟单例清空数据，再重绘刷新画面。 // Destroy the lingering singleton to clear data, then repaint. // 残留単例を破棄してデータをクリアし、再描画。
                Liquid2DSimulation.EditorDestroyInstance();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            };
        }
#endif
    }
}