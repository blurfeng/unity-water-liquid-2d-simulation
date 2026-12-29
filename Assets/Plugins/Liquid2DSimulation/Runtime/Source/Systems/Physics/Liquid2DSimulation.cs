using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 2D 流体模拟中枢（运行时单例）。取代旧 Liquid2DParticleManager：拥有粒子 SoA 存储、SPH 求解器、碰撞体缓冲、
    /// 描述符/材质表，在 FixedUpdate 驱动求解，并对外提供生成/销毁/查询 API。渲染层（Liquid2DPass）从这里取数据绕过 Transform。
    /// 2D fluid simulation hub (runtime singleton). Replaces the old Liquid2DParticleManager: owns the particle SoA store,
    /// SPH solver, collider buffer, descriptor/material tables; drives solving in FixedUpdate and exposes spawn/despawn/query
    /// APIs. The render layer (Liquid2DPass) reads data here, bypassing Transform.
    /// 2D 流体シミュレーションハブ（ランタイムシングルトン）。旧 Liquid2DParticleManager を置き換え。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [AddComponentMenu("Liquid 2D/Systems/Liquid 2D Simulation")]
    public class Liquid2DSimulation : MonoBehaviour
    {
        #region Singleton

        /// <summary>
        /// 仿真的单例。Play 中需要时自动创建，退出时不再创建，可能是 null；编辑模式里是 null，只有 <c>Liquid2DEditorPreview</c> 正在预览时除外。
        /// The simulation singleton. Created on demand in Play mode, but no longer while quitting, when it may be null; null in edit mode, except while <c>Liquid2DEditorPreview</c> is running.
        /// シミュレーションのシングルトン。Play 中は必要に応じて作成されるが、終了時には作成されず null になり得る。編集モードでは null（<c>Liquid2DEditorPreview</c> のプレビュー中を除く）。
        /// </summary>
        public static Liquid2DSimulation Instance
        {
            get
            {
                if (_instance || _isQuitting || !Application.isPlaying) return _instance;
                var go = new GameObject("[Liquid2DSimulation]") { hideFlags = HideFlags.HideAndDontSave };
#if !UNITY_EDITOR
                DontDestroyOnLoad(go); // 打包后它属于创建时的活动场景（编辑器里不属于任何场景），卸载那个场景会连它一起销毁。 // In a build it belongs to the scene that was active when it was created (in the editor to none), and unloading that scene would destroy it. // ビルド後は作成時のアクティブシーンに属し（エディターではどのシーンにも属さない）、そのシーンのアンロードで一緒に破棄されるため。
#endif
                _instance = go.AddComponent<Liquid2DSimulation>();
                return _instance;
            }
        }

        private static Liquid2DSimulation _instance;
        public static bool HasInstance => _instance;
        private static bool _isQuitting;
        private void OnApplicationQuit() => _isQuitting = true;

        #endregion

        /// <summary>每个 nameTag 组的最大存活粒子数（&lt;=0 不限）。超出回收最旧。 // Max alive particles per nameTag group (&lt;=0 = unlimited). // nameTag グループごとの最大生存数。</summary>
        public static int MaxParticlesPerTag { get; set; }

        /// <summary>
        /// 以 <see cref="LoadSceneMode.Single"/> 加载场景时自动清空所有粒子（默认开启）；Additive 加载不清空。
        /// 单例跨场景常驻，关闭后上一个场景的粒子会留在新场景里。清空发生在 sceneLoaded 回调，即新场景对象的
        /// Awake/OnEnable 之后、Start 之前：在新场景 Awake/OnEnable 里生成的粒子也会被清掉，请改到 Start 里生成。
        /// 这时用 <see cref="RestoreSnapshot"/> 读回来的不清。
        /// Automatically clears all particles when a scene is loaded with <see cref="LoadSceneMode.Single"/> (on by default);
        /// Additive loads keep them. The singleton persists across scenes, so with this off the previous scene's particles stay
        /// in the new one. Clearing runs in the sceneLoaded callback, i.e. after the new scene's Awake/OnEnable and before
        /// Start: particles spawned in the new scene's Awake/OnEnable are cleared too, so spawn them in Start instead.
        /// Liquid brought back with <see cref="RestoreSnapshot"/> at that point stays.
        /// <see cref="LoadSceneMode.Single"/> でシーンをロードした時に全粒子を自動クリアします（既定オン）。Additive ロードでは
        /// 保持します。単例はシーンをまたいで常駐するため、オフにすると前のシーンの粒子が新しいシーンに残ります。クリアは
        /// sceneLoaded コールバック（新シーンの Awake/OnEnable の後、Start の前）で行われるため、新シーンの Awake/OnEnable で
        /// 生成した粒子も消えます。Start で生成してください。このとき <see cref="RestoreSnapshot"/> で復元した流体は消えません。
        /// </summary>
        public static bool ClearOnSceneLoad { get; set; } = true;

        /// <summary>
        /// 每个渲染帧最多求解几个物理步（&lt;=0 不限，默认 3）。帧率太低时 Unity 会在一帧里补跑多个 FixedUpdate，求解耗时超过
        /// 固定步长后会越补越卡（帧率断崖式下跌）；超出上限的物理步直接跳过，流体在过载时变成慢动作而不是卡死。
        /// 跳过的步里粒子不动、也不给刚体施加流体力。固定步长 0.02 时，渲染帧率不低于约 17 fps 就不会触发。
        /// Max physics steps solved per rendered frame (&lt;=0 = unlimited, default 3). At low frame rates Unity runs several
        /// FixedUpdates per frame to catch up, and once a solve exceeds the fixed timestep this snowballs (the frame rate
        /// collapses). Steps beyond the cap are skipped, so an overloaded fluid slows down instead of freezing. Particles don't
        /// move and apply no fluid forces to rigidbodies in a skipped step. With a 0.02 fixed timestep it never kicks in above ~17 fps.
        /// 1 描画フレームあたりに解く物理ステップの上限（&lt;=0 は無制限、既定 3）。超過分はスキップし、過負荷時は止まらずスローモーションに
        /// なります。スキップしたステップでは粒子は動かず、剛体に流体力も与えません。固定ステップ 0.02 なら約 17 fps 以上では発動しません。
        /// </summary>
        public static int MaxStepsPerFrame { get; set; } = 3;

        // 本渲染帧已求解的物理步数（按 Time.frameCount 归零）。 // Steps solved in the current rendered frame (reset per Time.frameCount). // 当フレームの解算ステップ数。
        private int _stepFrame = -1, _stepsThisFrame;

        /// <summary>全局求解参数（由 Liquid2DPhysicsConfig 配置）。 // Global solver params (configured by Liquid2DPhysicsConfig). // グローバル解法パラメータ。</summary>
        public static SolverParams Params = SolverParams.Default;

        /// <summary>计算平台模式。 // Compute mode. // 計算モード。</summary>
        public static Liquid2DSimulationMode Mode = Liquid2DSimulationMode.Gpu;

        /// <summary>全局颜色混合算法模式（由 Liquid2DPhysicsConfig 可在场景级覆盖）。 // Global color-mixing algorithm mode (can be overridden per-scene by Liquid2DPhysicsConfig). // グローバル色混合アルゴリズムモード。</summary>
        public static Liquid2DColorMixMode ColorMixMode = Liquid2DColorMixMode.Oklab;

        /// <summary>
        /// GPU 模式下每帧把 GPU 数据全量回读到 CPU store。仅为让依赖 CPU store 的功能（Liquid2DDebugGizmos、
        /// GetPosition/GetVelocity 查询）在 GPU 模式下可用。⚠ 这是同步 GPU→CPU 阻塞点，会严重降低性能，默认关闭。
        /// Full per-frame GPU→CPU readback into the store in GPU mode, only so CPU-store consumers (Liquid2DDebugGizmos,
        /// GetPosition/GetVelocity) work under GPU mode. ⚠ Synchronous stall, severely hurts performance; off by default.
        /// GPU モードで毎フレーム GPU→CPU 全量回読（CPU store 依存機能の互換用）。⚠ 同期ストールで性能大幅低下、既定はオフ。
        /// </summary>
        private static bool _gpuReadbackToStore;

        public static bool GpuReadbackToStore
        {
            get
            {
#if UNITY_EDITOR
                // 编辑器模式时，若开启了调试可视化，则强制回读到 CPU store 以兼容 Gizmos 绘制。
                return _gpuReadbackToStore || (Liquid2DDebugGizmos.HasInstance && Liquid2DDebugGizmos.Instance.isActiveAndEnabled &&
                                               Liquid2DDebugGizmos.Instance.ShowGizmos);
#else
                return _gpuReadbackToStore;
#endif
            }
            set => _gpuReadbackToStore = value;
        }

        /// <summary>
        /// GPU 模式下，销毁区域与刚体受力的结果改为异步回读（默认关闭）。默认是同步回读：场景里有销毁区域或动态刚体时，主线程每个物理步都要等 GPU 算完。
        /// 打开后主线程不等 GPU（只有 GPU 落后满 3 帧时才等一下），代价是结果晚 1～3 帧：粒子进入销毁区域后多留 1～3 帧才消失，刚体受到的流体力也是 1～3 帧之前的（浮力会按刚体这期间的移动修正，浮体照样停得住）。
        /// 可随时切换，从下一个物理步起生效。WebGPU 只能异步，与本设置无关；不支持异步回读的设备仍然同步。CPU 模式不受影响。
        /// Under GPU mode, read dead-zone results and body forces back asynchronously (off by default). The default is a synchronous readback: with
        /// dead zones or dynamic bodies in the scene, the main thread waits for the GPU on every physics step. When on, the main thread doesn't wait
        /// (only when the GPU is a full 3 frames behind), but results arrive 1–3 frames late: particles stay 1–3 frames longer after entering a dead zone, and bodies feel fluid forces from 1–3 frames ago
        /// (buoyancy is corrected for how far the body has moved since, so floating bodies still come to rest).
        /// Can be switched at any time; takes effect on the next physics step. WebGPU is always asynchronous regardless of this setting; devices without
        /// async readback support stay synchronous. CPU mode is unaffected.
        /// GPU モードで破棄領域と剛体への力の結果を非同期で回読します（既定オフ）。既定の同期回読では、破棄領域や動的剛体があると毎物理ステップでメインスレッドが GPU を待ちます。
        /// オンにすると待たなくなりますが（GPU が 3 フレーム分遅れた場合のみ待ちます）、結果は 1～3 フレーム遅れます（粒子が破棄領域に入ってから消えるまで、剛体が受ける流体力。浮力はその間の剛体の移動量で補正）。いつでも切替可能で、次の物理ステップから有効。
        /// WebGPU は本設定に関係なく常に非同期、非同期回読に未対応の端末では同期のままです。CPU モードには影響しません。
        /// </summary>
        public static bool GpuAsyncReadback { get; set; }

        /// <summary>
        /// 渲染插值（默认关闭）。粒子只在物理步里移动（默认每秒 50 次），屏幕刷新率更高时流动会一顿一顿；打开后画面在最近两个物理步的位置之间取值，每帧都在动。
        /// 代价是画面比物理晚一个物理步（默认 20 毫秒），并多占一点显存或内存。只影响画面：<see cref="GetPosition"/>、碰撞和刚体受力不变。
        /// 可随时切换，打开后从下一个物理步起生效。与液体接触的刚体请把 Rigidbody2D 的 Interpolate 也打开，否则物体和水面会差一步。
        /// Render interpolation (off by default). Particles move only in physics steps (50 per second by default), so the flow stutters on screens that refresh faster. When on, the picture
        /// moves between the positions of the last two physics steps, so it advances every frame. In return it is one physics step behind (20 ms by default) and takes a little more memory.
        /// Only the picture is affected: <see cref="GetPosition"/>, collisions and body forces are unchanged. Can be switched at any time; turning it on takes effect from the next physics step.
        /// Also turn on Interpolate on the Rigidbody2D of bodies touching the liquid, or they and the surface are one step apart.
        /// 描画補間（既定オフ）。粒子は物理ステップ（既定で毎秒 50 回）でしか動かないため、リフレッシュレートの高い画面では流れがカクつきます。オンにすると直近 2 ステップの位置の間を補間し、毎フレーム動きます。
        /// 代わりに描画が 1 物理ステップ（既定 20 ミリ秒）遅れ、メモリを少し多く使います。影響するのは描画だけで、<see cref="GetPosition"/>・衝突・剛体への力は変わりません。
        /// いつでも切替可能で、オンにすると次の物理ステップから有効です。液体に触れる剛体は Rigidbody2D の Interpolate もオンにしてください（オフのままだと物体と水面が 1 ステップずれます）。
        /// </summary>
        public static bool RenderInterpolation { get; set; }

        // 上次求解的物理时刻与步长，用来算画面该落在两步之间的哪里。用 double：开了几小时后 float 的精度不够。
        // Fixed time and timestep of the last solved step, to place the picture between two steps. Doubles: floats get too coarse after a few hours.
        // 直前に解いたステップの時刻と刻み幅（描画補間用）。数時間後に float では精度が足りないため double。
        private double _solvedTime, _solvedDt = 1.0;

        private Liquid2DParticleStore _store;
        private ILiquid2DSolver _solver;

        // 描述符表（按 typeId 索引）。 // Descriptor table (indexed by typeId). // 記述子表。
        private readonly List<Liquid2DParticleDescriptor> _descriptors = new List<Liquid2DParticleDescriptor>();
        private NativeArray<Liquid2DMaterialData> _materials;
        private NativeArray<Liquid2DMixData> _mixData;
        // 按类型的渲染平滑 EMA 系数 k（=1−GradientSmoothing，非 Gradient 类型为 1=不平滑）。 // Per-type render-smoothing EMA factor k (=1−GradientSmoothing; 1 for non-Gradient types). // 型ごとの平滑係数。
        private NativeArray<float> _renderGradientK;
        // 按类型的动态泡沫（DensityWithImpact/Speed）累加器参数（含每帧衰减 = exp(−fixedDeltaTime/持久度)）。 // Per-type dynamic-foam accumulator params (incl. per-step decay). // 型ごとの動的泡累加器パラメータ。
        private NativeArray<Liquid2DDynamicFoamParams> _renderDynamicFoamParams;
        // 按类型展开的持久度曲线 LUT（长度 = numTypes × PersistenceCurveLutSize，按密度比重映射持久度倍率）。 // Per-type persistence-curve LUT (length = numTypes × PersistenceCurveLutSize). // 型ごとの持続度カーブ LUT。
        private NativeArray<float> _renderPersistenceLut;

        // nameTag → groupId（0 为空标签通配）。 // nameTag → groupId (0 = empty-tag wildcard). // nameTag → groupId。
        private readonly Dictionary<string, int> _nameTagToGroup = new Dictionary<string, int>();
        // 每个 nameTag 组的 slot 簿记。Handles 为追加顺序的句柄队列（带版本，故被 Free 或 slot 被复用的旧条目可经
        // _store.IsAlive 精确识别为墓碑——仅查 alive 在 slot 复用时会误判）；Head 为最旧待检查下标；AliveCount 为组内存活数。
        // 仅 EnforceCap 消费（LRU 淘汰最旧）：销毁不再 O(n) 从列表移除，而是留墓碑 + 推进 Head + 周期压缩，使销毁摊还 O(1)。
        // Per-nameTag group slot bookkeeping. Handles is an append-ordered handle queue (versioned, so freed or slot-reused
        // stale entries are precisely detected as tombstones via _store.IsAlive — checking alive alone misfires under slot reuse);
        // Head is the oldest unchecked index; AliveCount is the group's alive count. Consumed only by EnforceCap (LRU eviction):
        // freeing no longer removes in O(n); it leaves a tombstone, EnforceCap advances Head and CompactGroup reclaims → amortized O(1).
        // nameTag グループの slot 簿記。Handles は追加順の句柄キュー（バージョン付きで墓碑を精確判定）、Head、AliveCount。
        private sealed class GroupSlots
        {
            public readonly List<Liquid2DParticleHandle> Handles = new List<Liquid2DParticleHandle>();
            public int Head;        // 最旧待检查句柄在 Handles 中的下标。 // index of the oldest unchecked handle. // 最旧待検査下標。
            public int AliveCount;  // 组内存活粒子数（不含墓碑）。 // alive particle count in the group (excludes tombstones). // 生存数。
        }
        private readonly Dictionary<int, GroupSlots> _groupSlots = new Dictionary<int, GroupSlots>();

        private NativeArray<int> _activeIndices;
        // 本步到期的 slot（CollectActiveJob 写，主线程随后逐个 FreeSlot）与 Job 输出的两个计数（[0]=活动数，[1]=到期数）。
        // Slots expired this step (written by CollectActiveJob, freed one by one on the main thread) and the job's two output counts ([0]=active, [1]=expired).
        // 本ステップで期限切れの slot と Job 出力の計数（[0]=活動数、[1]=期限切れ数）。
        private NativeArray<int> _expiredSlots;
        private NativeArray<int> _collectCounts;
        private int _activeCount;
        private bool _activeDirty;

        private readonly List<ILiquid2DForceReceiver> _dynamicReceivers = new List<ILiquid2DForceReceiver>();

        // GPU 模式：自上次 Step 以来新生成的粒子 slot（供 GPU 增量上传到常驻缓冲）。 // GPU mode: slots spawned since last Step. // GPU 増分アップロード用。
        private readonly List<int> _gpuPendingSpawns = new List<int>();
        // GPU 模式：自上次 Step 以来脚本对已有粒子的改动。 // GPU mode: script edits to existing particles since the last Step. // GPU モード：前回 Step 以降のスクリプトによる既存粒子の変更。
        private readonly Liquid2DPendingEdits _gpuPendingEdits = new Liquid2DPendingEdits();
        // GPU 模式异步回读得到的、要回收的 slot（复用的暂存）。 // Slots to recycle from async GPU readbacks (reused scratch). // 非同期回読で回収する slot（再利用）。
        private readonly List<int> _killedSlots = new List<int>();
        private readonly List<Liquid2DSensorTicket> _sensorTickets = new List<Liquid2DSensorTicket>(); // 复用。 // Reused. // 再利用。
        // 传感器只看单例里的流体：场景里另有一个空的仿真时（以前自动创建的），不能每步把它们归零。 // Sensors only watch the singleton's liquid: another, empty simulation (created automatically earlier) must not zero them every step. // センサーはシングルトンの流体だけを見る（以前自動作成された空のシミュレーションが毎ステップ 0 に戻さないように）。
        private bool DrivesSensors => _instance == this;
        // GetGroup 的委托，缓存起来免得每步分配。 // Cached GetGroup delegate, so steps don't allocate. // GetGroup のデリゲート（毎ステップの確保を避ける）。
        private System.Func<string, int> _getGroup;

        public Liquid2DParticleStore Store => _store;
        public IReadOnlyList<Liquid2DParticleDescriptor> Descriptors => _descriptors;

        /// <summary>
        /// 实际在用的求解器模式。<see cref="Mode"/> 是设定值：GPU 不可用而回退 CPU 时这里是 Cpu；运行时切换模式在下一个物理步生效。
        /// The solver mode actually in use. <see cref="Mode"/> is the requested one: this reads Cpu when GPU was unavailable and
        /// fell back; a runtime mode switch takes effect on the next physics step.
        /// 実際に使用中のソルバーモード。<see cref="Mode"/> は設定値で、GPU が使えず CPU にフォールバックした場合はここが Cpu になります。
        /// </summary>
        public Liquid2DSimulationMode ActiveMode => _solver is SphGpuSolver ? Liquid2DSimulationMode.Gpu : Liquid2DSimulationMode.Cpu;

        /// <summary>
        /// 上一个物理步在主线程上的耗时（毫秒），包括碰撞体缓冲构建、求解、回读与刚体受力；没有活动粒子的步为 0。
        /// GPU 模式下只含 CPU 侧的派发与同步回读，不含 GPU 执行时间。
        /// Main-thread time of the last physics step (ms): collider buffer build, solve, readback and rigidbody forces; 0 for a
        /// step with no active particles. Under GPU mode it covers only the CPU-side dispatch and synchronous readback, not GPU execution.
        /// 直前の物理ステップのメインスレッド所要時間（ミリ秒）。GPU モードでは CPU 側のディスパッチと同期回読のみで、GPU 実行時間は含みません。
        /// </summary>
        public float LastStepMilliseconds { get; private set; }

        /// <summary>
        /// 累计求解的物理步数（被 <see cref="MaxStepsPerFrame"/> 跳过的不计）。与 <see cref="SolveMillisecondsTotal"/> 取差值可得一段时间内的平均耗时。
        /// Physics steps solved so far (steps skipped by <see cref="MaxStepsPerFrame"/> are not counted). Diff it together with
        /// <see cref="SolveMillisecondsTotal"/> to get the average step time over a period.
        /// これまでに解いた物理ステップ数（<see cref="MaxStepsPerFrame"/> でスキップした分は含みません）。
        /// </summary>
        public long SolvedStepCount { get; private set; }

        /// <summary>
        /// <see cref="LastStepMilliseconds"/> 的累计值（毫秒）。 // Running total of <see cref="LastStepMilliseconds"/> (ms). // <see cref="LastStepMilliseconds"/> の累計（ミリ秒）。
        /// </summary>
        public double SolveMillisecondsTotal { get; private set; }

        /// <summary>
        /// 累计被 <see cref="MaxStepsPerFrame"/> 跳过的物理步数。持续增长说明过载，流体在变慢动作。
        /// Physics steps skipped by <see cref="MaxStepsPerFrame"/> so far. Steady growth means overload: the fluid is running in slow motion.
        /// <see cref="MaxStepsPerFrame"/> でスキップした物理ステップの累計。増え続ける場合は過負荷でスローモーションになっています。
        /// </summary>
        public long SkippedStepCount { get; private set; }

        /// <summary>
        /// 上一个物理步参与双向耦合的动态刚体数（带 <see cref="ILiquid2DForceReceiver"/> 的碰撞体所属的刚体）。
        /// Dynamic bodies in two-way coupling at the last physics step (bodies of colliders with an <see cref="ILiquid2DForceReceiver"/>).
        /// 直前の物理ステップで双方向連成した動的剛体の数（<see cref="ILiquid2DForceReceiver"/> を持つコライダーの剛体）。
        /// </summary>
        public int DynamicBodyCount => _dynamicReceivers.Count;

        /// <summary>
        /// 按 typeId 统计存活粒子数填进 <paramref name="result"/>（先清空；下标与 <see cref="Descriptors"/> 一一对应）。
        /// 每次调用都扫描全部 slot（Burst），供调试工具低频调用。
        /// Fills <paramref name="result"/> (cleared first) with the alive particle count per typeId (indices match <see cref="Descriptors"/>).
        /// Each call scans every slot (Burst); meant for low-frequency use by debugging tools.
        /// typeId ごとの生存粒子数を <paramref name="result"/> に格納します（先にクリア、添字は <see cref="Descriptors"/> と対応）。毎回全 slot を走査します。
        /// </summary>
        public void GetAliveCountsByDescriptor(List<int> result)
        {
            result.Clear();
            if (_store == null || _descriptors.Count == 0) return;
            var counts = new NativeArray<int>(_descriptors.Count, Allocator.TempJob);
            try
            {
                new CountByTypeJob { Alive = _store.alive, TypeId = _store.typeId, HighWater = _store.HighWater, Counts = counts }.Run();
                for (int i = 0; i < counts.Length; i++) result.Add(counts[i]);
            }
            finally
            {
                counts.Dispose();
            }
        }

        [BurstCompile]
        internal struct CountByTypeJob : IJob
        {
            [ReadOnly] public NativeArray<byte> Alive;
            [ReadOnly] public NativeArray<int> TypeId;
            public int HighWater;
            public NativeArray<int> Counts;

            public void Execute()
            {
                for (int i = 0; i < HighWater; i++)
                {
                    if (Alive[i] == 0) continue;
                    int t = TypeId[i];
                    if ((uint)t < (uint)Counts.Length) Counts[t]++;
                }
            }
        }

        /// <summary>
        /// 把每个已出现过的 nameTag 及其存活粒子数填进 <paramref name="result"/>（先清空；空标签为 ""）。调用方复用列表，不产生 GC。
        /// GPU 模式下被 GPU 侧销毁区域回收的粒子在回读后才扣除（<see cref="GpuAsyncReadback"/> 或 WebGPU 时晚 1～3 帧）。
        /// Fills <paramref name="result"/> (cleared first) with every nameTag seen so far and its alive particle count (the empty tag is "").
        /// Reuse the list to avoid GC. Under GPU mode, particles killed by GPU-side dead zones are subtracted after readback (1–3 frames late with <see cref="GpuAsyncReadback"/> or on WebGPU).
        /// これまでに現れた各 nameTag とその生存粒子数を <paramref name="result"/> に格納します（先にクリア、空タグは ""）。
        /// </summary>
        public void GetAliveCountsByTag(List<KeyValuePair<string, int>> result)
        {
            result.Clear();
            foreach (var kv in _nameTagToGroup)
                result.Add(new KeyValuePair<string, int>(kv.Key, _groupSlots.TryGetValue(kv.Value, out var g) ? g.AliveCount : 0));
        }

        private void Awake()
        {
            _instance = this;
            
            _store = new Liquid2DParticleStore(2048);
            _activeIndices = new NativeArray<int>(_store.Capacity, Allocator.Persistent);
            _expiredSlots = new NativeArray<int>(_store.Capacity, Allocator.Persistent);
            _collectCounts = new NativeArray<int>(2, Allocator.Persistent);
            CreateSolver();
            _getGroup = GetGroup;
            _nameTagToGroup[string.Empty] = 0;
            _createdFrame = Time.frameCount;
            _sceneFrame = Frame;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // 单例创建的帧。同一帧内的 sceneLoaded 说明单例是被这个场景的 Awake 创建的，不存在上一个场景的粒子，跳过清空。
        // Frame the singleton was created. A sceneLoaded in that same frame means this scene's Awake created it, so there are
        // no previous-scene particles to clear. // 単例の作成フレーム。同フレームの sceneLoaded は前シーンの粒子がないためスキップ。
        private int _createdFrame;

        // 场景刚加载完、它的 Start 还没跑，就读了档（在 sceneLoaded、加载场景的协程或新场景的 Awake 里）：流体已经是读回来的。不再清空，新场景的初始流体也不生成，否则读回来的会消失，或者叠成两份。
        // A save loaded right after a scene has loaded and before its Start (in sceneLoaded, the loading coroutine or the new scene's Awake): the liquid already is the restored one. It isn't cleared and the scene's initial liquid isn't spawned; otherwise the restored liquid would vanish or be there twice.
        // シーンのロード直後、その Start より前（sceneLoaded、ロードのコルーチン、新シーンの Awake）に復元した場合、流体はすでに復元されたもの。クリアせず、新シーンの初期流体も生成しない（復元した流体が消えたり二重になったりするのを防ぐ）。
        internal static bool RestoredOnSceneLoad => _instance && _instance._restoredFrame == Frame && _instance._sceneFrame == Frame;
        private int _restoredFrame, _sceneFrame; // 最近一次还原快照的帧；最近一次加载完场景（或创建单例）的帧。 // Frame of the last snapshot restore; frame of the last scene load (or of creating the singleton). // 最後にスナップショットを復元したフレーム、最後にシーンをロードした（または単例を作成した）フレーム。
        private static int Frame => math.max(1, Time.frameCount); // 第一个场景的 Awake 在第 0 帧，Start 在第 1 帧，算同一帧。 // The first scene's Awake runs in frame 0 and its Start in frame 1; they count as the same frame. // 最初のシーンの Awake はフレーム 0、Start はフレーム 1 のため、同じフレームとみなす。

        private void OnSceneLoaded(Scene scene, LoadSceneMode loadMode)
        {
            _sceneFrame = Frame;
            if (loadMode == LoadSceneMode.Single && ClearOnSceneLoad && Time.frameCount != _createdFrame && _restoredFrame != Frame)
                ClearAll();
        }

        // 上次创建求解器所依据的目标模式（用于运行时切换检测）。 // Desired mode the solver was last created for (runtime-switch detection). // ソルバー作成時の目標モード。
        private Liquid2DSimulationMode _createdMode = Liquid2DSimulationMode.Cpu;

        private void CreateSolver()
        {
            // 切换求解器前：若旧求解器是 GPU 常驻求解器，先把 GPU 状态回读到 store。GPU 模式下 CPU store 按设计陈旧
            // （仅扩容/回读帧同步），若不回读就切到 CPU，新 CPU 求解器会从陈旧 store 推进，导致全体粒子瞬移回旧位置、
            // 丢失累计速度/混色。ReadbackToStore 已按 Min(_capacity, store.Capacity) 钳制，安全。首次创建时 _solver 为 null，跳过。
            // Before swapping solvers: if the old one is the resident GPU solver, read its state back into the store. Under GPU
            // mode the CPU store is intentionally stale (synced only on grow/readback frames); switching to CPU without this read
            // would advance the new CPU solver from a stale snapshot, teleporting every particle and wiping velocity/mixed color.
            // ReadbackToStore is clamped to Min(_capacity, store.Capacity). On first creation _solver is null, so this is skipped.
            // ソルバー切替前に、旧が GPU 常駐なら状態を store へ回読（切替時の粒子瞬間移動と状態喪失を防ぐ）。
            if (_solver is SphGpuSolver oldGpu && _store != null)
            {
                // 还没上传的新粒子和脚本改动只在 store 里，回读时跳过。 // Spawns and script edits not uploaded yet exist only in the store; the readback skips them. // 未アップロードの生成とスクリプトの変更は store にしかないため回読で上書きしない。
                oldGpu.ReadbackToStore(_store, _gpuPendingSpawns, _gpuPendingEdits);
                _gpuPendingEdits.AddVelocityDeltasTo(_store);
                _gpuPendingEdits.Clear();
                oldGpu.ReadbackRenderScalars(_store, _gpuPendingSpawns);
                _activeDirty = true;
            }

            _solver?.Dispose();
            _createdMode = Mode;

            if (Mode == Liquid2DSimulationMode.Gpu)
            {
                var cs = Resources.Load<ComputeShader>("Liquid2DSph");
                if (cs != null && SystemInfo.supportsComputeShaders)
                {
                    var gpu = new SphGpuSolver(cs);
                    if (gpu.IsSupported) { _solver = gpu; return; }
                }
                // 计算着色器缺失或硬件能力不足，回退 CPU。 // Compute shader missing or not supported by this device; fall back to CPU. // CS 不在/未対応のため CPU へ。
                Debug.LogWarning("[Liquid2DSimulation] GPU mode unavailable (compute shader missing or not supported by this device); falling back to CPU.");
            }
            _solver = new SphCpuSolver();
        }

        #region Descriptor / group 描述符与分组 // 記述子とグループ

        /// <summary>
        /// 注册描述符并返回其 typeId（已注册则直接返回）。
        /// Register a descriptor and return its typeId (returns existing if already registered).
        /// 記述子を登録し typeId を返す。
        /// </summary>
        public int RegisterDescriptor(Liquid2DParticleDescriptor d)
        {
            if (!d) return -1;
            if (d.RuntimeTypeId >= 0 && d.RuntimeTypeId < _descriptors.Count && _descriptors[d.RuntimeTypeId] == d)
                return d.RuntimeTypeId;

            int id = _descriptors.Count;
            d.RuntimeTypeId = id;
            _descriptors.Add(d);
            return id;
        }

        // ⚠ 副作用：这是「查找或注册」——首次见到的 nameTag 会被分配新 groupId 并写入 _nameTagToGroup（非纯查询）。
        // 由 Spawn 及每帧的注册表 BuildBuffer（碰撞器/力场/销毁区域）调用，故 _nameTagToGroup 会随出现过的不同 nameTag 单调增长（通常很少，不回收）。
        // ⚠ Side effect: this is "get-or-register" — a first-seen nameTag is assigned a new groupId and written into _nameTagToGroup (not a pure lookup).
        // Called from Spawn and the per-frame registry BuildBuffer (colliders/force-fields/dead-zones), so _nameTagToGroup grows monotonically with distinct tags seen (usually few; not reclaimed).
        // ⚠ 副作用：初見の nameTag を登録（純粋な照会ではない）。出現したタグ分だけ単調増加。
        private int GetGroup(string nameTag)
        {
            string key = string.IsNullOrEmpty(nameTag) ? string.Empty : nameTag;
            if (_nameTagToGroup.TryGetValue(key, out int g)) return g;
            g = _nameTagToGroup.Count; // 0 已被空标签占用。 // 0 is taken by the empty tag. // 0 は空タグ。
            _nameTagToGroup[key] = g;
            return g;
        }

        private void EnsureMaterials()
        {
            int n = math.max(1, _descriptors.Count);
            // 仅当描述符数量变化（或首次）才重新分配；其余情况按值原地回填，
            // 这样运行时修改描述符材质（如 GravityScale / Density）能逐帧生效（CPU 与 GPU 上传同时受益）。
            // Reallocate only when the descriptor count changes (or first time); otherwise refill values in place,
            // so runtime edits to a descriptor's material (e.g. GravityScale / Density) take effect each frame (CPU and GPU upload alike).
            // 記述子数が変化（または初回）した時のみ再確保。それ以外は値を上書きし、実行時のマテリアル変更を毎フレーム反映。
            if (!_materials.IsCreated || _materials.Length != n)
            {
                if (_materials.IsCreated) _materials.Dispose();
                if (_mixData.IsCreated) _mixData.Dispose();
                if (_renderGradientK.IsCreated) _renderGradientK.Dispose();
                if (_renderDynamicFoamParams.IsCreated) _renderDynamicFoamParams.Dispose();
                if (_renderPersistenceLut.IsCreated) _renderPersistenceLut.Dispose();
                _materials = new NativeArray<Liquid2DMaterialData>(n, Allocator.Persistent);
                _mixData = new NativeArray<Liquid2DMixData>(n, Allocator.Persistent);
                _renderGradientK = new NativeArray<float>(n, Allocator.Persistent);
                _renderDynamicFoamParams = new NativeArray<Liquid2DDynamicFoamParams>(n, Allocator.Persistent);
                _renderPersistenceLut = new NativeArray<float>(n * Liquid2DParticleRenderSettings.PersistenceCurveLutSize, Allocator.Persistent);
            }
            // 泡沫累加器每帧衰减 = exp(−fixedDeltaTime/持久度秒)：EnsureMaterials 每 FixedUpdate 调用一次，故用固定步长。
            // Foam-accumulator per-step decay = exp(−fixedDeltaTime/persistenceSec): EnsureMaterials runs once per FixedUpdate, so use the fixed timestep. // 減衰係数は固定ステップで算出。
            float fixedDt = math.max(1e-4f, Liquid2DClock.FixedDeltaTime);
            float targetDensity = Params.TargetDensity;
            for (int i = 0; i < _descriptors.Count; i++)
            {
                var d = _descriptors[i];
                _materials[i] = d != null && d.Material != null ? d.Material.ToData() : Liquid2DMaterialData.Default;
                _mixData[i] = BuildMix(d != null ? d.MixSettings : null);
                // 渲染平滑 EMA 系数：仅 Gradient 模式平滑（k=1−smoothing）；其余类型 k=1（不平滑，渲染也不用）。逐帧回填以支持运行时改动。
                // Render-smoothing EMA factor: smooth only Gradient-mode types (k=1−smoothing); others k=1 (no smoothing, unused by render). Refilled each frame for runtime edits.
                // 平滑係数：Gradient のみ平滑、他は k=1。実行時変更のため毎回回填。
                var rs = d != null ? d.RenderSettings : null;
                _renderGradientK[i] = rs != null && rs.ColorMode == EParticleColorMode.Gradient
                    ? 1f - math.clamp(rs.GradientSmoothing, 0f, 1f)
                    : 1f;
                _renderDynamicFoamParams[i] = BuildDynamicFoamParams(rs, d != null ? d.Material : null, targetDensity, fixedDt);

                // 持久度曲线 LUT 按类型展开（求解器按密度比重映射持久度）：仅 Gradient 且曲线非恒 1 的类型烘焙并拷入；其余填 1（不改变持久度，且 PersistenceCurveActive=0 时根本不会被读）。
                // Expand the persistence-curve LUT per type: only Gradient types with a non-flat curve are copied in; others fill 1 (no change, and not read when PersistenceCurveActive=0). // 型ごとに展開。
                int lutSize = Liquid2DParticleRenderSettings.PersistenceCurveLutSize;
                int baseIdx = i * lutSize;
                float[] pLut = rs != null && rs.ColorMode == EParticleColorMode.Gradient && rs.PersistenceCurveActive
                    ? rs.GetPersistenceCurveLutCpu() : null;
                if (pLut != null)
                    NativeArray<float>.Copy(pLut, 0, _renderPersistenceLut, baseIdx, lutSize);
                else
                    for (int j = 0; j < lutSize; j++) _renderPersistenceLut[baseIdx + j] = 1f;
            }
        }

        /// <summary>
        /// 构建某类型的动态泡沫（DensityWithImpact / DensityWithSpeed）累加器参数（预算好常量）。仅这两个来源给出非零 Decay 与
        /// 对应动态因子（冲击 or 速度）；其余类型动态因子恒 0（F 恒 0 且不被渲染读取）。restDensity 与求解器/Pass 的 rho0 口径一致。
        /// Build a type's dynamic-foam (DensityWithImpact / DensityWithSpeed) accumulator params. Only those two sources get a
        /// nonzero Decay and dynamic factor; others produce 0. restDensity matches the solver/Pass rho0. // パラメータ構築。
        /// </summary>
        private static Liquid2DDynamicFoamParams BuildDynamicFoamParams(Liquid2DParticleRenderSettings rs,
            Liquid2DParticleMaterial mat, float targetDensity, float fixedDt)
        {
            // 静止密度 = 全局目标密度 × 材质密度倍率（与 Pass/compute 的 rho0 完全一致）。 // rest density = global target × material scale. // 静止密度。
            float restDensity = RestDensityOf(mat, targetDensity);
            bool isGradient = rs != null && rs.ColorMode == EParticleColorMode.Gradient;
            bool isImpact = isGradient && rs.GradientSource == EGradientColorSource.DensityWithImpact;
            bool isSpeed = isGradient && rs.GradientSource == EGradientColorSource.DensityWithSpeed;
            bool isPureImpact = isGradient && rs.GradientSource == EGradientColorSource.Impact;
            bool usesImpact = isImpact || isPureImpact; // 都用冲击公式 + ImpactStrength/ImpactRiseMin（区别仅在是否做密度门）。 // both use the impact formula. // 両方衝撃式。
            bool isDynamic = isImpact || isSpeed || isPureImpact;
            float persistence = rs != null ? rs.GradientFoamPersistence : 0f;
            float foamStart = rs != null ? rs.GradientFoamStart : 1f;
            float foamEnd = rs != null ? rs.GradientFoamEnd : 0.85f;
            float speedMin = rs != null ? rs.GradientSpeedMin : 0.2f;
            float speedMax = rs != null ? rs.GradientSpeedMax : 10f;
            return new Liquid2DDynamicFoamParams
            {
                InvRestDensity = 1f / restDensity,
                // DensityWithImpact / Impact 用冲击；非冲击来源 ImpactStrength=0 使冲击因子恒 0。 // impact factor for DensityWithImpact / Impact. // 衝撃因子。
                ImpactStrength = usesImpact ? math.max(0f, rs.GradientImpactStrength) : 0f,
                // 冲击死区（归一化上升率下限）：DensityWithImpact / Impact 生效，低于此值不产泡。 // impact deadzone (DensityWithImpact / Impact). // 衝撃デッドゾーン。
                ImpactRiseMin = usesImpact ? math.max(0f, rs.GradientImpactRiseMin) : 0f,
                Decay = isDynamic && persistence > 1e-4f ? math.exp(-fixedDt / persistence) : 0f,
                FoamStart = foamStart,
                FoamRangeInv = 1f / math.max(1e-4f, foamStart - foamEnd),
                SpeedMin = speedMin,
                SpeedRangeInv = 1f / math.max(1e-4f, speedMax - speedMin),
                Mode = isSpeed ? 1 : (isPureImpact ? 2 : 0), // 0=冲击+密度门(DensityWithImpact / 其余)，1=速度+密度门(DensityWithSpeed)，2=纯冲击无门(Impact)。 // 0=impact+gate, 1=speed+gate, 2=pure impact. // 動的因子選択。
                // 持久度曲线：仅动态来源且曲线非恒 1 时启用（求解器按密度比重映射 decay）；否则 0（跳过、零开销）。 // persistence-curve remap enabled only for dynamic sources with a non-flat curve. // 持続度カーブ有効フラグ。
                PersistenceCurveActive = isDynamic && rs.PersistenceCurveActive ? 1 : 0,
            };
        }

        private static float RestDensityOf(Liquid2DParticleMaterial mat, float targetDensity) =>
            math.max(1e-4f, targetDensity * (mat != null ? math.max(0.01f, mat.TargetDensityScale) : 1f));

        private static Liquid2DMixData BuildMix(Liquid2DParticleMixSettings m)
        {
            if (m == null) return Liquid2DMixData.Disabled;
            return new Liquid2DMixData
            {
                Enabled = (byte)(m.MixColors ? 1 : 0),
                Speed = m.MixColorsSpeed,
                WithMovement = (byte)(m.MixColorsWithMovement ? 1 : 0),
                MaxSpeed = m.MixColorsWithMovementMaxSpeed,
                Interval = m.MixColorsWithContactParticlesInternal,
            };
        }

        #endregion

        #region Spawn / Despawn 生成与销毁 // 生成と破棄

        /// <summary>
        /// 生成一个流体粒子。lifetimeOverride &gt; 0 覆盖描述符默认寿命；&lt;= 0 用描述符默认（0 表示无限）。
        /// Spawn a fluid particle. lifetimeOverride &gt; 0 overrides the descriptor default; &lt;= 0 uses the descriptor default (0 = infinite).
        /// 流体粒子を生成。
        /// </summary>
        public Liquid2DParticleHandle Spawn(Liquid2DParticleDescriptor d, float2 position, float2 velocity,
            float sizeScale = 1f, float lifetimeOverride = -1f)
        {
            if (!d) return Liquid2DParticleHandle.Invalid;

            int typeId = RegisterDescriptor(d);
            int group = GetGroup(TagOf(d));
            float radius = math.max(0.001f, d.Radius * sizeScale);
            float mass = MassOf(d);
            Color c = d.RenderSettings != null ? d.RenderSettings.Color : Color.white;
            float now = Liquid2DClock.Time;

            float life = lifetimeOverride > 0f ? lifetimeOverride : d.DefaultLifetime;
            float lifeEnd = life > 0f ? now + life : -1f;

            // 混色间隔从物理时间算起：Time.time 可能比接下来的物理步还晚（例如在 Start 里生成，它先于同一帧的物理步执行），间隔为 0 时那一步就会漏掉混色。 // The color-mixing interval counts from the physics time: Time.time may be later than that of the coming physics step (when spawning in Start, for example, which runs before the physics steps of the same frame), and with an interval of 0 that step would skip mixing. // 混色の間隔は物理時刻から数える。Time.time は次の物理ステップより進んでいることがあり（同じフレームの物理ステップより先に実行される Start で生成した場合など）、間隔が 0 だとそのステップの混色が抜ける。
            var handle = _store.Allocate(position, velocity, new float4(c.r, c.g, c.b, c.a),
                radius, mass, typeId, group, lifeEnd, Liquid2DClock.FixedTime);

            // 渲染平滑标量置哨兵（负数）：WriteRenderScalarsJob 检测到 <0 即快照到本帧真实密度/速度（无收敛瞬变、无扩容/生成闪色）。
            // 不用固定初值——任何固定值都可能落在某配置的泡沫带内。CPU 模式渲染读 store；GPU 模式由 ScatterSpawn 置同哨兵。
            // Sentinel (negative): WriteRenderScalarsJob snaps to the actual value on the first frame (no transient / grow flash),
            // avoiding a fixed init that could sit inside a foam band. GPU mode sets the same sentinel in ScatterSpawn. // 哨兵。
            // 很小：渐变按绝对值取色，单独的新粒子应当显示成稀的（泡沫色）。 // Tiny: gradients use the absolute value, and a single new particle should look sparse (foam). // ごく小さい値：グラデーションは絶対値を使うため、単独の新しい粒子は疎（泡の色）に見える。
            _store.densities[handle.Index] = -1e-6f;
            _store.renderSpeeds[handle.Index] = -1f;
            // 泡沫累加器从 0 起（新粒子无累积泡沫）；首帧（密度哨兵 <0）会由 WriteRenderScalarsJob/CopyColor 直接置为本帧生成量。
            // Foam accumulator starts at 0 (a new particle has no accumulated foam); the first frame (density sentinel <0) sets it to this frame's generation. // 泡累加器は 0 起点。
            _store.renderFoam[handle.Index] = 0f;

            var g = GetGroupSlots(group);
            g.Handles.Add(handle); // 存句柄（带版本）而非裸 slot，以便正确识别墓碑。 // store the versioned handle, not the bare slot. // 句柄を保存。
            g.AliveCount++;
            _activeDirty = true;

            EnforceCap(g, handle.Index);
            CompactGroup(g); // 墓碑过多时回收，避免列表随历史生成数无界增长（仅 Spawn 路径，摊还 O(1)）。 // reclaim tombstones to bound growth. // 墓碑回収。

            // GPU 常驻模式：记录新 slot，待下次 Step 增量上传。看实际求解器而不是 Mode：刚把 Mode 设成 Cpu、还没走到下一步时，仍是 GPU 求解器。
            // GPU resident mode: record new slot for incremental upload. Checks the actual solver, not Mode: right after Mode is set to Cpu the GPU solver is still in place until the next step.
            // GPU 常駐：新 slot を記録。Mode ではなく実際のソルバーで判定（切替は次のステップで行われるため）。
            if (_solver is SphGpuSolver) _gpuPendingSpawns.Add(handle.Index);
            _gpuPendingEdits.Forget(handle.Index);
            return handle;
        }

        /// <summary>
        /// 成片生成的流体用：密度在第一个物理步才算得出来，这之前先按静止密度上色，否则 Density 渐变会把整片画成泡沫色。仍是负数，所以第一步照旧当新粒子处理。<paramref name="density"/> 是排布的密度（每平方单位几个粒子），比静止密度稀的按它上色。
        /// For liquid spawned as a whole body: its density is only known after the first physics step; until then it is colored as if at rest density, or a Density gradient would draw all of it as foam. Still negative, so the first step treats it as a new particle as before. <paramref name="density"/> is the density of the layout (particles per square unit); one sparser than at rest is colored accordingly.
        /// まとまって生成する流体用：密度は最初の物理ステップまで分からないため、それまでは静止密度として着色する（そうしないと Density グラデーションで全体が泡の色になる）。負の値のままなので、最初のステップでは従来どおり新しい粒子として扱われる。<paramref name="density"/> は配置の密度（1 平方単位あたりの粒子数）で、静止密度より疎ならその値で着色する。
        /// </summary>
        internal void AssumeRestDensity(Liquid2DParticleHandle h, float density = float.MaxValue)
        {
            if (IsAlive(h)) _store.densities[h.Index] = -math.clamp(density, 1e-6f, RestDensityOf(_descriptors[_store.typeId[h.Index]].Material, Params.TargetDensity));
        }

        private static string TagOf(Liquid2DParticleDescriptor d) => d.RenderSettings != null ? d.RenderSettings.NameTag : null;
        private static float MassOf(Liquid2DParticleDescriptor d) => d.Material != null ? d.Material.Mass : 1f;

        private GroupSlots GetGroupSlots(int group)
        {
            if (!_groupSlots.TryGetValue(group, out var g)) _groupSlots[group] = g = new GroupSlots();
            return g;
        }

        /// <summary>销毁一个粒子。 // Despawn a particle. // 粒子を破棄。</summary>
        public void Despawn(Liquid2DParticleHandle handle)
        {
            if (_store.IsAlive(handle)) FreeSlot(handle.Index);
        }

        /// <summary>
        /// 运行时一键清空所有存活粒子（保留已分配容量与已注册描述符/分组）。清空后所有旧句柄立即失效，渲染当帧即为空。
        /// 可在主线程任意时机调用（解算 Job 在 FixedUpdate 内已完成）。GPU 模式下会同步把求解器渲染计数归零，避免残影。
        /// Clears all alive particles at runtime (keeps allocated capacity and registered descriptors/groups). All existing
        /// handles become stale immediately and rendering shows empty from this frame on. Safe to call any time on the main
        /// thread (solve jobs complete inside FixedUpdate). In GPU mode it also zeroes the solver's render count to avoid ghosting.
        /// 実行時に全生存粒子を一括クリアします（確保済み容量と登録済み記述子/グループは保持）。既存ハンドルは即時失効し、
        /// 当該フレームから描画は空になります。メインスレッドの任意時点で安全（解算 Job は FixedUpdate 内で完了）。
        /// GPU モードでは残像防止のためソルバーの描画計数も 0 にします。
        /// </summary>
        public void ClearAll()
        {
            ClearParticles();
            if (DrivesSensors) Liquid2DSensorRegistry.Drain(); // 放最后：会触发用户的事件。 // Last: it raises user events. // 最後に呼ぶ（ユーザーのイベントが発生する）。
        }

        private int _clears; // 流体整个清掉或换掉过几次。 // Times all liquid was cleared or replaced. // 流体が丸ごとクリアまたは入れ替えられた回数。

        private void ClearParticles()
        {
            _clears++;
            _store.Clear();
            foreach (var g in _groupSlots.Values)
            {
                g.Handles.Clear();
                g.Head = 0;
                g.AliveCount = 0;
            }
            _gpuPendingSpawns.Clear();
            _gpuPendingEdits.Clear();
            _activeCount = 0;
            _activeDirty = true;
            // GPU 求解器：渲染计数归零，立即停止残影渲染（CPU 求解器为空操作，与排空早退路径一致）。
            // GPU solver: zero the render count to stop ghost-rendering immediately (no-op on CPU, mirrors the drained early-out path).
            // GPU ソルバー：描画計数を 0 にし残像描画を即停止（CPU は空操作、排空早期離脱と同じ）。
            _solver?.ResetRenderCount();
        }

        // 该描述符所在的 nameTag 组是否已到 MaxParticlesPerTag（再生成会淘汰最旧的）。 // Whether the descriptor's nameTag group is at MaxParticlesPerTag (spawning more evicts the oldest). // 記述子のグループが上限に達しているか。
        internal bool IsTagFull(Liquid2DParticleDescriptor d)
        {
            if (MaxParticlesPerTag <= 0 || !d) return false;
            return _nameTagToGroup.TryGetValue(TagOf(d) ?? string.Empty, out int group)
                   && _groupSlots.TryGetValue(group, out var g) && g.AliveCount >= MaxParticlesPerTag;
        }

        // 超出每组上限时按 LRU 淘汰最旧的存活粒子。推进 Head 跳过墓碑（已 Free 或 slot 被复用 → 句柄失效），找到最旧存活者淘汰。
        // Evict the oldest alive particle (LRU) when the per-group cap is exceeded. Advance Head past tombstones (freed or slot-reused → stale handle) to the oldest alive one.
        // グループ上限超過時、最旧の生存粒子を LRU で淘汰。Head を進めて墓碑をスキップ。
        private void EnforceCap(GroupSlots g, int justAddedSlot)
        {
            if (MaxParticlesPerTag <= 0) return;
            while (g.AliveCount > MaxParticlesPerTag)
            {
                // 推进 Head 跳过墓碑（句柄不再指向存活粒子）。 // Advance Head past tombstones (handle no longer points to an alive particle). // 墓碑をスキップ。
                while (g.Head < g.Handles.Count && !_store.IsAlive(g.Handles[g.Head])) g.Head++;
                if (g.Head >= g.Handles.Count) break; // 无可淘汰的存活者（AliveCount>cap 时理论上不会发生）。 // no alive to evict (shouldn't happen while AliveCount>cap). // 淘汰対象なし。
                var oldest = g.Handles[g.Head];
                if (oldest.Index == justAddedSlot) break; // 不回收刚生成的。 // never recycle the just-spawned one. // 生成直後は回収しない。
                g.Head++;
                FreeSlot(oldest.Index); // 递减 AliveCount，并 bump version → 该句柄自然成墓碑。 // decrements AliveCount; version bump tombstones the handle. // AliveCount 減 + 墓碑化。
            }
        }

        // 墓碑回收：墓碑（已死句柄）占比过高时，原地保留存活句柄并保序、重置 Head，避免列表随历史生成数无界增长。
        // O(list) 但仅在墓碑多时触发，摊还 O(1)。仅 Spawn 后调用——无生成则列表不增长，墓碑留到下次生成时清理（有界）。
        // Reclaim tombstones: when dead handles dominate, compact alive ones in place (order-preserving) and reset Head, bounding growth.
        // O(list) but triggered only when tombstones are many → amortized O(1). Called after Spawn only; without spawning the list doesn't grow.
        // 墓碑回収：墓碑が多い時のみ生存句柄を保序圧縮し Head をリセット（無界成長を防ぐ）。
        private void CompactGroup(GroupSlots g)
        {
            int count = g.Handles.Count;
            int dead = count - g.AliveCount;
            if (dead <= 64 || dead < count / 2) return; // 墓碑既不多也不过半，不值得压缩。 // not enough tombstones to bother. // 圧縮不要。
            var h = g.Handles;
            int w = 0;
            for (int r = 0; r < h.Count; r++)
                if (_store.IsAlive(h[r])) h[w++] = h[r];
            if (w < h.Count) h.RemoveRange(w, h.Count - w);
            g.Head = 0;
        }

        private void FreeSlot(int slot)
        {
            if (slot < 0) return;
            int group = _store.groupId[slot];
            // 先按 slot 回收（FreeIndex 校验存活并返回是否真的回收了），仅在真回收时递减组存活数——不再 O(n) 从组列表移除（留墓碑，由 CompactGroup 周期回收）。
            // Free by slot first (FreeIndex validates alive and returns whether it actually freed); decrement the group's alive
            // count only on a real free — no O(n) list removal (leaves a tombstone, reclaimed later by CompactGroup).
            // slot で回収（FreeIndex が存活検証）。真に回収した時のみ組生存数を減算（O(n) 除去なし、墓碑化）。
            if (!_store.FreeIndex(slot)) return;
            if (_groupSlots.TryGetValue(group, out var g)) g.AliveCount--;
            _activeDirty = true;
        }

        #endregion

        #region Snapshot 快照 // スナップショット

        // 还在等 GPU 的快照。归仿真管而不归求解器：切换 CPU／GPU、清空、切场景都不影响它们。 // Snapshots still waiting for the GPU. Owned here rather than by the solver, so mode switches, clearing and scene loads don't affect them. // GPU 待ちのスナップショット。ソルバーではなくここで持つため、モード切替・クリア・シーンロードの影響を受けない。
        private readonly Queue<Liquid2DSnapshotCapture> _captures = new Queue<Liquid2DSnapshotCapture>();

        /// <summary>
        /// 拍下此刻的全部流体，交给 <paramref name="onCaptured"/>。CPU 模式在返回之前就回调；GPU 模式一般 1～3 帧后回调，主线程不等 GPU，内容仍是调用这一刻的：这期间流体怎么变、清空、切换 CPU／GPU、切场景都不影响。
        /// 每次调用都一定回调一次，按调用的先后。不管哪种模式，这一次当场就能回调、而前面还有没回调的快照时，主线程会先等 GPU 把它们交完。读不回 GPU 上的数据时（很少见，例如显卡设备丢失，或在 WebGPU 上仿真先被销毁了），参数是 null。GPU 模式下没有流体、或流体刚生成还没上传时，也会在返回之前回调（WebGPU 上前面还有没回调的快照时，这里和 CPU 模式都不会，要跟着排队），所以“等待中”之类的标志要在调用之前设好。
        /// Captures all liquid as it is now and hands it to <paramref name="onCaptured"/>. In CPU mode the callback runs before this returns; in GPU mode usually 1–3 frames later, without the main thread waiting for the GPU. The contents are still those of the moment of the call, whatever happens to the liquid in between, including clearing, switching between CPU and GPU and loading a scene.
        /// Every call gets exactly one callback, in the order of the calls. In either mode, if this one is ready at once while earlier snapshots are still waiting, the main thread waits for the GPU to finish those first. The argument is null when the data can't be read back from the GPU (rare, e.g. a lost graphics device, or the simulation destroyed first on WebGPU). GPU mode, too, calls back before returning when there is no liquid or none of it has been uploaded yet (on WebGPU neither this nor CPU mode does so while an earlier snapshot is still waiting; the new one queues behind it), so set any "waiting" flag before the call.
        /// この瞬間の全流体を取得し <paramref name="onCaptured"/> に渡す。CPU モードでは戻る前に、GPU モードでは通常 1～3 フレーム後にコールバックされ、メインスレッドは GPU を待たない。その間に流体の変化・クリア・CPU／GPU の切替・シーンロードがあっても、内容は呼び出した瞬間のもの。
        /// 呼び出しごとに必ず 1 回、呼び出し順にコールバックされる。どちらのモードでも、すぐ渡せる場合に先のスナップショットが残っていれば、メインスレッドは GPU を待ってそれらを先に渡す。GPU からデータを読み戻せない場合（グラフィックスデバイスの喪失、WebGPU でシミュレーションが先に破棄された場合など、まれ）は null が渡される。流体がない、または未アップロードの場合は GPU モードでも戻る前にコールバックされる（WebGPU で先のスナップショットが未完了の間は、CPU モードも含めてその後ろに並ぶ）ため、「待機中」などのフラグは呼び出す前に設定すること。
        /// </summary>
        /// <param name="onCaptured">收快照的方法。 // Receives the snapshot. // スナップショットを受け取るメソッド。</param>
        /// <param name="waitForGpu">GPU 模式也当场回调，主线程等 GPU 算完。给等不到下一帧的地方用，例如 <c>OnApplicationPause</c>、<c>OnApplicationQuit</c> 里存档。WebGPU 不能等，仍然晚几帧。 // Also call back right away in GPU mode, with the main thread waiting for the GPU. For places where there may be no next frame, such as saving in <c>OnApplicationPause</c> or <c>OnApplicationQuit</c>. WebGPU can't wait and still calls back a few frames later. // GPU モードでもその場でコールバックする（メインスレッドが GPU を待つ）。<c>OnApplicationPause</c> や <c>OnApplicationQuit</c> でのセーブなど、次のフレームが来ないかもしれない場面用。WebGPU は待てないため数フレーム遅れる。</param>
        public void CaptureSnapshot(System.Action<Liquid2DParticleSnapshot> onCaptured, bool waitForGpu = false)
        {
            if (onCaptured == null) throw new System.ArgumentNullException(nameof(onCaptured));

            var ageOfSlot = new int[_store.HighWater];
            int age = 0;
            foreach (var g in _groupSlots.Values)
                for (int i = g.Head; i < g.Handles.Count; i++)
                    if (_store.IsAlive(g.Handles[i])) ageOfSlot[g.Handles[i].Index] = age++;

            var capture = new Liquid2DSnapshotCapture(onCaptured, _store, _descriptors, ageOfSlot, Liquid2DClock.Time);
            if (_solver is SphGpuSolver gpu && _store.Count > 0)
            {
                capture.KeepPending(_gpuPendingSpawns, _gpuPendingEdits);
                if (gpu.HasState) gpu.ReadState(capture, _store.HighWater, waitForGpu);
                else capture.KeepAll();
            }
            _captures.Enqueue(capture);
            if (capture.IsWaiting) return;
            // 按请求的先后交，更早的还在等 GPU 就等它们：写同一个存档文件时，不能让旧的盖掉新的。WebGPU 不能等，这一次就跟着排队。 // Delivered in the order requested, waiting for earlier ones the GPU still owes: an older snapshot must not overwrite this one in the same save file. WebGPU can't wait, so there this one stays queued behind them. // 要求順に渡し、GPU 待ちの先の分があれば待つ：同じセーブファイルで古いものが新しいものを上書きしないように。WebGPU は待てないため、この分もキューに残る。
            while (_captures.Contains(capture) && _captures.Peek().TryComplete(true)) _captures.Dequeue().Deliver();
        }

        /// <summary>
        /// 把流体换成快照里的样子：现有的粒子全部清掉，再放回快照里的，位置、速度、颜色、大小、剩余寿命和泡沫都和拍的时候一样。画面当帧就换，暂停时也是，中间没有空白。同一个快照可以还原多次。
        /// 放回的是新粒子，以前的句柄全部失效，开着自动补充的 <see cref="Liquid2DRegionSpawner"/> 会当自己的区域空了，重新补满；快照不包括刚体、喷射器和求解参数，要一起还原的请自己处理。只要还有流体，<see cref="Liquid2DSensor"/> 不会因为还原本身触发“流空”，而是由下一次测量决定。
        /// 切场景时读档，在 <see cref="SceneManager.sceneLoaded"/> 里、<c>LoadSceneAsync</c> 完成之后，或者新场景脚本的 Awake、Start 里调用都行：读回来的不会被 <see cref="ClearOnSceneLoad"/> 清掉，新场景的初始流体（<see cref="Liquid2DInitialParticles"/>、<see cref="Liquid2DRegionSpawner"/> 的 Spawn On Start）也不会再叠一份。<c>LoadScene</c> 下一帧才切场景，紧跟着它调用的会被清掉。
        /// 某个 nameTag 到了 <see cref="MaxParticlesPerTag"/> 时，它剩下的粒子不再放回，并打一条警告。
        /// Replaces the liquid with that of the snapshot: all current particles are cleared and those of the snapshot put back, with the positions, velocities, colors, sizes, remaining lifetimes and foam they had. The picture changes in the same frame, also while paused, with no blank frame in between. One snapshot can be restored many times.
        /// The restored particles are new ones, so all earlier handles become stale, and a <see cref="Liquid2DRegionSpawner"/> with auto-refill on takes its regions for empty and refills them. Rigidbodies, spawners and solver parameters are not part of a snapshot; restore them yourself if needed. As long as there is liquid, restoring does not in itself make a <see cref="Liquid2DSensor"/> raise its "emptied" event; the next measurement decides.
        /// To load a save on a scene change, call this in <see cref="SceneManager.sceneLoaded"/>, once <c>LoadSceneAsync</c> has finished, or in the Awake or Start of the new scene's scripts: the restored liquid isn't cleared by <see cref="ClearOnSceneLoad"/>, and the new scene's initial liquid (<see cref="Liquid2DInitialParticles"/>, Spawn On Start of <see cref="Liquid2DRegionSpawner"/>) isn't added on top. <c>LoadScene</c> only switches scenes in the next frame, so liquid restored right after calling it is cleared.
        /// Once a nameTag reaches <see cref="MaxParticlesPerTag"/>, its remaining particles are left out with a warning.
        /// 流体をスナップショットの状態に置き換える：現在の粒子をすべてクリアし、位置・速度・色・大きさ・残り寿命・泡を取得時のまま戻す。描画は同じフレームで切り替わり（一時停止中も）、空白のフレームはない。同じスナップショットを何度でも復元できる。
        /// 復元されるのは新しい粒子で、以前のハンドルはすべて無効になり、自動補充がオンの <see cref="Liquid2DRegionSpawner"/> は領域が空になったとみなして補充し直す。剛体・スポナー・ソルバーのパラメータは含まれないため、必要なら自分で復元すること。流体が残る限り、復元自体で <see cref="Liquid2DSensor"/> の「空になった」イベントは発生せず、次の測定で決まる。
        /// シーンの切り替え時にロードする場合は、<see cref="SceneManager.sceneLoaded"/> の中、<c>LoadSceneAsync</c> の完了後、新シーンのスクリプトの Awake・Start のどこで呼んでもよい：復元した流体は <see cref="ClearOnSceneLoad"/> でクリアされず、新シーンの初期流体（<see cref="Liquid2DInitialParticles"/>、<see cref="Liquid2DRegionSpawner"/> の Spawn On Start）も重ならない。<c>LoadScene</c> がシーンを切り替えるのは次のフレームなので、直後に呼ぶとクリアされる。
        /// nameTag が <see cref="MaxParticlesPerTag"/> に達すると、残りの粒子は警告を出して戻さない。
        /// </summary>
        public void RestoreSnapshot(Liquid2DParticleSnapshot snapshot)
        {
            if (snapshot == null) throw new System.ArgumentNullException(nameof(snapshot));
            ClearParticles();
            _restoredFrame = Frame;

            var table = snapshot.Table;
            var typeIds = new int[table.Length];
            var groupIds = new int[table.Length];
            var groups = new GroupSlots[table.Length]; // 描述符已经不在的为 null。 // null when the descriptor no longer exists. // 記述子がもう無い場合は null。
            for (int t = 0; t < table.Length; t++)
            {
                if (!table[t]) continue;
                typeIds[t] = RegisterDescriptor(table[t]);
                groupIds[t] = GetGroup(TagOf(table[t]));
                groups[t] = GetGroupSlots(groupIds[t]);
            }

            float now = Liquid2DClock.Time;
            int full = 0, missing = 0;
            var handles = new Liquid2DParticleHandle[snapshot.Count];
            for (int i = 0; i < handles.Length; i++)
            {
                int t = snapshot.Types[i];
                var g = groups[t];
                handles[i] = Liquid2DParticleHandle.Invalid;
                if (g == null) { missing++; continue; }
                if (MaxParticlesPerTag > 0 && g.AliveCount >= MaxParticlesPerTag) { full++; continue; }
                float life = snapshot.Lifetimes[i];
                var h = handles[i] = _store.Allocate(snapshot.Positions[i], snapshot.Velocities[i], snapshot.Colors[i], snapshot.Radii[i], MassOf(table[t]),
                    typeIds[t], groupIds[t], life > 0f ? now + life : -1f, Liquid2DClock.FixedTime);
                _store.densities[h.Index] = snapshot.RenderScalars[i].x;
                if (snapshot.RenderScalars[i].x == -1e-6f || snapshot.RenderScalars[i].x == -1f) AssumeRestDensity(h); // 拍的时候还没走过物理步，也没有估过密度（1.8.0 存的是 -1）。 // Captured before its first physics step and without an assumed density (1.8.0 saved -1). // 最初の物理ステップより前で、密度も仮定されていないもの（1.8.0 では -1）。
                _store.renderSpeeds[h.Index] = snapshot.RenderScalars[i].y;
                _store.renderFoam[h.Index] = snapshot.RenderScalars[i].z;
                g.AliveCount++;
            }
            // 按生成的先后登记，以后超出上限时仍从最旧的开始淘汰。 // Listed in spawn order, so the oldest are still evicted first when the cap is exceeded later. // 生成順に登録し、上限超過時は引き続き古いものから淘汰する。
            System.Array.Sort((int[])snapshot.Ages.Clone(), handles);
            foreach (var h in handles) if (h.IsValid) _groupSlots[_store.groupId[h.Index]].Handles.Add(h);

            if (full > 0) Debug.LogWarning($"[Liquid2DSimulation] RestoreSnapshot left out {full} of {handles.Length} particles: MaxParticlesPerTag ({MaxParticlesPerTag}) was reached.");
            if (missing > 0) Debug.LogWarning($"[Liquid2DSimulation] RestoreSnapshot left out {missing} of {handles.Length} particles: their descriptor no longer exists.");

            if (_store.Count > 0 && _solver is SphGpuSolver gpu)
            {
                EnsureActiveCapacity();
                gpu.LoadFromStore(_store, _activeIndices, RebuildActiveIndices());
            }
            if (!DrivesSensors) return;
            if (_store.Count > 0) Liquid2DSensorRegistry.Invalidate();
            else Liquid2DSensorRegistry.Drain(); // 放最后：会触发用户的事件。 // Last: it raises user events. // 最後に呼ぶ（ユーザーのイベントが発生する）。
        }

        // 交出已经收齐的快照。放在一帧的最后：回调里什么都可能做，包括再拍、还原、销毁仿真。 // Hands over the snapshots that are complete. Last in the frame: callbacks may do anything, including capturing again, restoring and destroying the simulation. // 揃ったスナップショットを渡す。コールバックでは何が行われるか分からないためフレームの最後に行う。
        private void DeliverSnapshots()
        {
            foreach (var c in _captures) c.TryComplete(false);
            while (_captures.Count > 0 && _captures.Peek().TryComplete(false)) _captures.Dequeue().Deliver();
        }

        #endregion

        #region Query 查询 // 照会

        /// <summary>查询粒子世界位置（句柄失效返回 zero）。GPU 模式下是旧值，除非打开 <see cref="GpuReadbackToStore"/>。 // Query particle world position (zero for a stale handle). In GPU mode it is an old value unless <see cref="GpuReadbackToStore"/> is on. // 粒子の位置を照会（無効なハンドルでは zero）。GPU モードでは <see cref="GpuReadbackToStore"/> がオンでない限り古い値。</summary>
        public float2 GetPosition(Liquid2DParticleHandle h) => _store != null ? _store.GetPosition(h) : float2.zero;
        /// <summary>查询粒子速度，GPU 模式下同 <see cref="GetPosition"/>。 // Query particle velocity; in GPU mode the same as <see cref="GetPosition"/>. // 粒子の速度を照会。GPU モードでは <see cref="GetPosition"/> と同様。</summary>
        public float2 GetVelocity(Liquid2DParticleHandle h) => _store != null ? _store.GetVelocity(h) : float2.zero;
        public bool IsAlive(Liquid2DParticleHandle h) => _store != null && _store.IsAlive(h);

        /// <summary>
        /// 改变一个已有粒子的颜色，CPU 与 GPU 模式都有效。CPU 模式立即显示；GPU 模式从下一个物理步起显示，所以暂停（timeScale = 0）时要等恢复。句柄已失效时不做任何事。
        /// 开着混色的粒子之后仍会与邻居混色；描述符用 Gradient 着色模式时显示的是渐变色，看不到这个颜色。
        /// Changes the color of an existing particle, in both CPU and GPU mode. CPU mode shows it at once; GPU mode from the next
        /// physics step on, so while paused (timeScale = 0) it waits until the game resumes. Does nothing if the handle is stale. Particles with color mixing on keep mixing with their neighbors afterwards; with the descriptor's Gradient
        /// color mode the gradient is shown instead of this color.
        /// 既存の粒子の色を変更します。CPU・GPU どちらのモードでも有効です。CPU モードでは即時、GPU モードでは次の物理ステップから表示されるため、一時停止中（timeScale = 0）は再開後になります。無効なハンドルでは何もしません。
        /// 混色が有効な粒子はその後も近傍と混色します。記述子の着色モードが Gradient の場合はグラデーション色が表示され、この色は見えません。
        /// </summary>
        public void SetColor(Liquid2DParticleHandle h, Color c)
        {
            if (!IsAlive(h)) return;
            _store.SetColor(h, c);
            if (_solver is SphGpuSolver) _gpuPendingEdits.Mark(h.Index, Liquid2DPendingEdits.Color);
        }

        /// <summary>
        /// 把一个已有粒子直接放到 <paramref name="position"/>（世界坐标），CPU 与 GPU 模式都有效。速度、颜色和已有的泡沫不变，画面不会从原处拖过来。CPU 模式立即生效；GPU 模式从下一个物理步起生效。句柄已失效时不做任何事。
        /// 不检查新位置有没有碰撞器或别的粒子；放得太挤会被压力弹开，移进密集的液体里还会像受到冲击一样产生泡沫（渐变来源是 Impact、DensityWithImpact 时）。要推动一片粒子请用力场组件。
        /// Places an existing particle at <paramref name="position"/> (world space), in both CPU and GPU mode. Its velocity, color and existing foam stay as they are, and it isn't drawn sliding over from where it was. Takes effect at once in CPU mode and from the next physics step on in GPU mode. Does nothing if the handle is stale.
        /// Colliders and other particles at the new position are not checked; particles placed too close together are pushed apart by pressure, and one moved into dense liquid foams as if hit (gradient sources Impact and DensityWithImpact). To push a whole area of particles, use a force field component.
        /// 既存の粒子を <paramref name="position"/>（ワールド座標）へ直接移動します。CPU・GPU どちらのモードでも有効です。速度・色・既存の泡は変わらず、元の場所から滑って見えることもありません。CPU モードでは即時、GPU モードでは次の物理ステップから有効です。無効なハンドルでは何もしません。
        /// 移動先のコライダーや他の粒子は確認しません。詰めすぎると圧力で弾かれ、密な液体の中へ移すと衝撃を受けたように泡が出ます（グラデーションのソースが Impact・DensityWithImpact の場合）。範囲内の粒子をまとめて押すには力場コンポーネントを使ってください。
        /// </summary>
        public void SetPosition(Liquid2DParticleHandle h, float2 position)
        {
            if (!IsAlive(h)) return;
            _store.SetPosition(h, position);
            if (_solver is SphGpuSolver) _gpuPendingEdits.Mark(h.Index, Liquid2DPendingEdits.Position);
        }

        /// <summary>
        /// 设置一个已有粒子的速度（世界单位／秒），CPU 与 GPU 模式都有效，从下一个物理步起起作用。速度仍受 <see cref="SolverParams.MaxSpeed"/> 限制。句柄已失效时不做任何事。
        /// Sets the velocity of an existing particle (world units per second), in both CPU and GPU mode, acting from the next physics step on. <see cref="SolverParams.MaxSpeed"/> still applies. Does nothing if the handle is stale.
        /// 既存の粒子の速度（ワールド単位／秒）を設定します。CPU・GPU どちらのモードでも有効で、次の物理ステップから作用します。<see cref="SolverParams.MaxSpeed"/> の制限は受けます。無効なハンドルでは何もしません。
        /// </summary>
        public void SetVelocity(Liquid2DParticleHandle h, float2 velocity)
        {
            if (!IsAlive(h)) return;
            _store.SetVelocity(h, velocity);
            if (_solver is SphGpuSolver) _gpuPendingEdits.Mark(h.Index, Liquid2DPendingEdits.Velocity);
        }

        /// <summary>
        /// 给一个已有粒子现在的速度加上 <paramref name="delta"/>（世界单位／秒），CPU 与 GPU 模式都有效，从下一个物理步起起作用。同一步里可以加多次；在 <see cref="SetVelocity"/> 之后调用时，加在刚设的速度上。句柄已失效时不做任何事。
        /// Adds <paramref name="delta"/> (world units per second) to an existing particle's current velocity, in both CPU and GPU mode, acting from the next physics step on. Several calls in one step add up; after <see cref="SetVelocity"/> it adds to the velocity just set. Does nothing if the handle is stale.
        /// 既存の粒子の現在の速度に <paramref name="delta"/>（ワールド単位／秒）を加えます。CPU・GPU どちらのモードでも有効で、次の物理ステップから作用します。同じステップ内の複数回の呼び出しは合算され、<see cref="SetVelocity"/> の後なら設定した速度に加わります。無効なハンドルでは何もしません。
        /// </summary>
        public void AddVelocity(Liquid2DParticleHandle h, float2 delta)
        {
            if (!IsAlive(h)) return;
            if (_solver is SphGpuSolver) _gpuPendingEdits.AddVelocity(h.Index, delta);
            else _store.AddVelocity(h, delta);
        }

        /// <summary>
        /// 让一个已有粒子从现在起再活 <paramref name="seconds"/> 秒（按游戏时间，暂停时不计）；0 或负数表示不会到期。CPU 与 GPU 模式都有效。到期后在下一个物理步销毁。句柄已失效时不做任何事。
        /// Lets an existing particle live for another <paramref name="seconds"/> seconds from now (game time, stops while paused); 0 or less means it never expires. Works in both CPU and GPU mode. An expired particle is destroyed on the next physics step. Does nothing if the handle is stale.
        /// 既存の粒子の寿命を今から <paramref name="seconds"/> 秒にします（ゲーム時間、一時停止中は進まない）。0 以下なら期限切れになりません。CPU・GPU どちらのモードでも有効です。期限切れの粒子は次の物理ステップで破棄されます。無効なハンドルでは何もしません。
        /// </summary>
        public void SetLifetime(Liquid2DParticleHandle h, float seconds) => _store?.SetLifetimeEnd(h, seconds > 0f ? Liquid2DClock.Time + seconds : -1f);

        #endregion

        #region Tick 求解驱动 // 解法駆動

        internal void Update() // 编辑模式预览也从外面调。 // Also called from outside by the edit-mode preview. // 編集モードのプレビューは外から呼ぶ。
        {
            CollectAsyncReadbacks();
            InterpolateRenderPositions();
            // 放最后：会触发用户的事件。物理步开头不交：那时刚改的 nameTag 还没生效，会把按旧条件数出来的结果当成新的。
            // Last: it raises user events. Not at the start of a physics step: nameTags changed just before haven't taken effect there, so results counted with the old ones would pass for new.
            // 最後に呼ぶ（ユーザーのイベントが発生する）。物理ステップの冒頭では渡さない：直前に変えた nameTag がまだ反映されておらず、古い条件の結果が新しいものとして扱われるため。
            if (_solver is SphGpuSolver gpu) gpu.DeliverSensorResults();
            DeliverSnapshots();
        }

        // 算出这一帧画面用的粒子位置。被跳过的物理步不更新 _solvedTime，比例自然到 1（最新位置）；暂停时比例不变，画面停住。
        // Compute this frame's particle positions for rendering. Skipped steps don't update _solvedTime, so the ratio reaches 1 (latest positions); while paused it stays put and so does the picture.
        // このフレームの描画位置を計算。スキップされたステップでは比率が 1（最新位置）になり、一時停止中は比率も描画も変わらない。
        private void InterpolateRenderPositions()
        {
            float t = RenderInterpolation ? (float)math.saturate((Time.timeAsDouble - _solvedTime) / _solvedDt) : 1f;
            var gpu = _solver as SphGpuSolver;
            gpu?.InterpolatePositions(t);
            _store.InterpolatePositions(gpu == null ? t : 1f); // 刚切到 GPU、第一步还没走成时，画面取自 store，要用最新位置。 // Just after switching to the GPU, before its first step has run, the store is drawn; use the latest positions. // GPU に切り替えた直後、最初のステップが済むまでは store が描画されるため、最新位置を使う。
        }

        // 取回 GPU 已完成的异步回读，回收落入销毁区域的粒子。每帧都要取（结果只保留一帧），物理步开头再取一次，让它们不再进这一步的活动表。
        // Collect finished async readbacks and recycle particles inside dead zones. Runs every frame (results last one frame) and again at the start of a physics step, so those particles stay out of its active list.
        // 完了した非同期回読を受け取り破棄領域内の粒子を回収。毎フレームと物理ステップの冒頭で呼ぶ。
        private void CollectAsyncReadbacks()
        {
            if (!(_solver is SphGpuSolver gpu)) return;
            gpu.CollectReadbacks(_gpuPendingSpawns, _killedSlots);
            foreach (int slot in _killedSlots) FreeSlot(slot);
            _killedSlots.Clear();
        }

        internal void FixedUpdate() // 编辑模式预览也从外面调。 // Also called from outside by the edit-mode preview. // 編集モードのプレビューは外から呼ぶ。
        {
            if (_store == null) return;

            // 补帧上限：同一渲染帧里超出 MaxStepsPerFrame 的物理步不求解。 // Catch-up cap: skip steps beyond MaxStepsPerFrame in one rendered frame. // 追い付き上限。
            if (MaxStepsPerFrame > 0)
            {
                if (Time.frameCount != _stepFrame) { _stepFrame = Time.frameCount; _stepsThisFrame = 0; }
                if (++_stepsThisFrame > MaxStepsPerFrame) { SkippedStepCount++; return; }
            }

            // 运行时切换 CPU/GPU 模式：目标模式变化时重建求解器。 // Runtime CPU/GPU switch: recreate solver when the desired mode changes. // 実行時の CPU/GPU 切替。
            if (_createdMode != Mode || _solver == null) CreateSolver();

            float now = Liquid2DClock.Time;
            long stepStart = System.Diagnostics.Stopwatch.GetTimestamp();

            CollectAsyncReadbacks();
            EnsureMaterials();
            EnsureActiveCapacity();
            // 重建活动下标表并回收寿命到期的粒子（同一遍扫描）。 // Rebuild the active list and recycle expired particles (one pass). // 活動索引の再構築と期限切れ回収（一回の走査）。
            int count = RebuildActiveIndices(now);
            // 活动粒子为 0：提前返回不求解，但需把求解器的渲染计数归零，否则 GPU 求解器的 _lastCount 停留旧值，
            // 排空后仍会残影渲染上一批粒子（CPU 求解器为空操作）。 // Reset render count so a drained GPU fluid doesn't ghost-render. // 排空時の残影防止。
            if (count == 0) { _gpuPendingSpawns.Clear(); _gpuPendingEdits.Clear(); _solver?.ResetRenderCount(); LastStepMilliseconds = 0f; ReleaseBodies(); if (DrivesSensors && _store?.Count == 0) Liquid2DSensorRegistry.Drain(); return; } // 接收者可能又放进了流体。 // A receiver may have put liquid back in. // レシーバーが流体を戻した場合がある。

            // 仅钳制非法的 H，不整体替换 SolverParams——否则一次瞬态的坏 H 会把其它已调好的字段（压力/粘性/重力等）也重置为默认。
            // Clamp only an invalid H; don't replace the whole SolverParams, else a transient bad H would also reset other tuned fields (pressure/viscosity/gravity/…) to defaults. // H のみクランプ（全体置換しない）。
            if (Params.H <= 0f) Params.H = SolverParams.Default.H;

            Liquid2DColliderBuffer colliders = default;
            Liquid2DForceFieldBuffer forceFields = default;
            Liquid2DDeadZoneBuffer deadZones = default;
            Liquid2DSensorBuffer sensors = default;
            NativeArray<float2> velSum = default;
            NativeArray<float4> contact = default, buoyancy = default;
            NativeArray<byte> killFlags = default;

            // try/finally 确保即使抛异常（Step，或用户自己的碰撞器、力场）也释放 TempJob 缓冲，避免泄漏。 // Ensure TempJob buffers are freed even if something throws (Step, or custom colliders and force fields). // 例外時（Step や自作のコライダー・力場）もバッファ解放。
            try
            {
                colliders = Liquid2DColliderRegistry.BuildBuffer(Allocator.TempJob, _dynamicReceivers, _getGroup);
                int bodyCount = math.max(1, _dynamicReceivers.Count);
                velSum = new NativeArray<float2>(bodyCount, Allocator.TempJob, NativeArrayOptions.ClearMemory);
                contact = new NativeArray<float4>(bodyCount, Allocator.TempJob, NativeArrayOptions.ClearMemory);
                buoyancy = new NativeArray<float4>(bodyCount, Allocator.TempJob, NativeArrayOptions.ClearMemory);
                forceFields = Liquid2DForceFieldRegistry.BuildBuffer(Allocator.TempJob, _getGroup);

                // 销毁区域：扁平化为缓冲，并分配按 active 索引的 killFlags（求解器置位，Step 后回收 slot）。
                // Dead zones: flatten to a buffer and allocate active-indexed killFlags (solver sets them, slots recycled after Step).
                // 破棄領域：バッファに平坦化し、active 索引の killFlags を確保（ソルバーが設定、Step 後に slot 回収）。
                deadZones = Liquid2DDeadZoneRegistry.BuildBuffer(Allocator.TempJob, _getGroup);
                int deadZoneCount = deadZones.Count;
                // 仅有销毁区域时才分配 killFlags（count 大小、每帧 ClearMemory）。无销毁区域时求解器与 ApplyKills 都不会访问它
                // （均按 deadZoneCount>0 / IsCreated 守卫），传 default 即可；finally 的 IsCreated 守卫照常释放。
                // Allocate killFlags only when dead zones exist (it's count-sized and ClearMemory'd every frame). With none, neither
                // the solver nor ApplyKills touches it (both guard on deadZoneCount>0 / IsCreated), so default is fine; the finally's
                // IsCreated guard handles disposal. // 破棄領域がある時のみ確保（既定で渡し、IsCreated ガードで解放）。
                if (deadZoneCount > 0) killFlags = new NativeArray<byte>(math.max(1, count), Allocator.TempJob, NativeArrayOptions.ClearMemory);

                // 没有传感器时不建缓冲，求解器也不多做任何事。 // Without sensors no buffers are built and the solver does nothing extra. // センサーがなければバッファを作らず、ソルバーも何もしない。
                sensors = Liquid2DSensorRegistry.Count > 0 && DrivesSensors ? Liquid2DSensorRegistry.BuildBuffer(Allocator.TempJob, _getGroup, _materials.Length, _sensorTickets) : default;

                var ctx = new Liquid2DSolveContext
                {
                    Store = _store,
                    ActiveIndices = _activeIndices,
                    ActiveCount = count,
                    Materials = _materials,
                    MixData = _mixData,
                    Colliders = colliders,
                    ColliderVelSum = velSum,
                    ColliderContact = contact,
                    ColliderBuoyancy = buoyancy,
                    ForceFields = forceFields,
                    DeadZones = deadZones,
                    DeadZoneCount = deadZoneCount,
                    KillFlags = killFlags,
                    Sensors = sensors,
                    SensorTickets = _sensorTickets,
                    Time = now,
                    MixMode = (int)ColorMixMode,
                    RenderGradientK = _renderGradientK, // 按类型的渲染平滑 EMA 系数。 // per-type render-smoothing EMA factors. // 型ごとの平滑係数。
                    RenderDynamicFoamParams = _renderDynamicFoamParams, // 按类型的动态泡沫累加器参数。 // per-type dynamic-foam accumulator params. // 型ごとの動的泡累加器パラメータ。
                    RenderPersistenceLut = _renderPersistenceLut, // 按类型展开的持久度曲线 LUT。 // per-type persistence-curve LUT. // 型ごとの持続度カーブ LUT。
                    DynamicBodyCount = _dynamicReceivers.Count,
                    DynamicReceivers = _dynamicReceivers,
                    GPUPendingSpawns = _gpuPendingSpawns,
                    GPUPendingEdits = _gpuPendingEdits,
                    GPUAsyncReadback = GpuAsyncReadback,
                    RenderInterpolation = RenderInterpolation,
                };

                if (_solver == null) return;
                _solver.Step(ctx, Params, Liquid2DClock.FixedDeltaTime);
                _solvedTime = Time.fixedTimeAsDouble;
                _solvedDt = Time.fixedDeltaTime;

                // 增量上传列表本帧已消费，清空。 // Pending spawn list consumed this frame; clear. // 消費したのでクリア。
                _gpuPendingSpawns.Clear();

                // 可选：GPU 模式每帧回读到 CPU store（仅为兼容 Gizmos / 查询，开启会严重降速）。
                // Optional: per-frame GPU→CPU readback in GPU mode (compat for Gizmos/queries only; severe perf hit when on).
                // 任意：GPU モードで毎フレーム回読（Gizmos/クエリ互換用、性能大幅低下）。
                if (GpuReadbackToStore && _solver is SphGpuSolver gpuSolver)
                {
                    // 回读只重写 store 的值（位置/速度/颜色），不改变 slot 活动成员；活动索引表本帧已构建且仍有效，
                    // 无需再置 _activeDirty（否则渲染期会多做一次 [0,HighWater) 全扫）。Spawn/FreeSlot 仍会自行标脏。
                    // Readback rewrites store values, not slot membership; the active-index list built this FixedUpdate stays
                    // valid, so don't re-dirty (it would force a second full [0,HighWater) scan at render time). Spawn/FreeSlot still dirty as needed.
                    // 回読は値のみで活動メンバーシップは不変。本フレーム構築済みの活動索引表は有効、再 dirty 不要。
                    gpuSolver.ReadbackToStore(_store);
                }

                // 回收落入销毁区域的粒子（killFlags 由 CPU/GPU 求解器置位）。要在派发受力之前：接收者是用户的代码，可能把流体整个换掉。 // Recycle particles inside dead zones (killFlags set by CPU/GPU solver). Before dispatching the forces: receivers are user code and may replace the whole liquid. // 破棄領域内の粒子を回収。レシーバーはユーザーのコードで流体を丸ごと入れ替え得るため、力の派遣より先に行う。
                if (deadZoneCount > 0) ApplyKills(killFlags, count);

                DispatchBodyForces(velSum, contact, buoyancy, Liquid2DClock.FixedDeltaTime);

                // 传感器的结果当步就有时（CPU 模式），在这里交出去；GPU 模式的由 Update 交。放最后：会触发用户的事件。
                // Deliver sensor results that are ready in this step (CPU mode); Update delivers those of GPU mode. Last: it raises user events.
                // このステップで結果が出たセンサー（CPU モード）をここで渡す。GPU モードは Update が渡す。ユーザーのイベントが発生するため最後に行う。
                if (sensors.Count > 0 && _sensorTickets.Count > 0) Liquid2DSensorRegistry.Apply(_sensorTickets, sensors.Results);
            }
            finally
            {
                if (colliders.Colliders.IsCreated) colliders.Colliders.Dispose();
                if (colliders.Points.IsCreated) colliders.Points.Dispose();
                if (velSum.IsCreated) velSum.Dispose();
                if (contact.IsCreated) contact.Dispose();
                if (buoyancy.IsCreated) buoyancy.Dispose();
                if (forceFields.Fields.IsCreated) forceFields.Fields.Dispose();
                if (deadZones.Zones.IsCreated) deadZones.Zones.Dispose();
                if (deadZones.Points.IsCreated) deadZones.Points.Dispose();
                if (killFlags.IsCreated) killFlags.Dispose();
                sensors.Dispose();

                LastStepMilliseconds = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - stepStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                SolveMillisecondsTotal += LastStepMilliseconds;
                SolvedStepCount++;
            }
        }

        private void EnsureActiveCapacity()
        {
            if (_activeIndices.IsCreated && _activeIndices.Length >= _store.Capacity) return;
            if (_activeIndices.IsCreated) _activeIndices.Dispose();
            if (_expiredSlots.IsCreated) _expiredSlots.Dispose();
            _activeIndices = new NativeArray<int>(_store.Capacity, Allocator.Persistent);
            _expiredSlots = new NativeArray<int>(_store.Capacity, Allocator.Persistent);
        }

        /// <summary>
        /// 重建紧凑活动下标表。now ≥ 0 时同时回收寿命到期的粒子（它们不进活动表）；渲染期按需重建时传 -1，不做回收。
        /// 扫描 [0, HighWater) 在 Burst Job 里完成，到期粒子（通常很少）随后在主线程逐个 FreeSlot（要维护分组簿记）。
        /// Rebuilds the compact active-index list. With now ≥ 0 it also recycles lifetime-expired particles (kept out of the
        /// list); the render-time rebuild passes -1 and recycles nothing. The [0, HighWater) scan runs in a Burst job; the
        /// (usually few) expired particles are then freed one by one on the main thread (group bookkeeping is managed).
        /// 活動索引表を再構築。now ≥ 0 なら寿命切れ粒子も回収。走査は Burst Job、期限切れの解放はメインスレッド。
        /// </summary>
        private int RebuildActiveIndices(float now = -1f)
        {
            new CollectActiveJob
            {
                Alive = _store.alive, LifetimeEnd = _store.lifetimeEnd, HighWater = _store.HighWater, Now = now,
                ActiveIndices = _activeIndices, ExpiredSlots = _expiredSlots, Counts = _collectCounts,
            }.Run();
            int expired = _collectCounts[1];
            // 按 slot 升序回收，与旧的逐个扫描回收顺序一致（空闲 slot 的复用顺序不变）。 // Free in ascending slot order, same as the old scan (free-slot reuse order unchanged). // slot 昇順で解放。
            for (int e = 0; e < expired; e++) FreeSlot(_expiredSlots[e]);
            _activeCount = _collectCounts[0];
            _activeDirty = false; // FreeSlot 会置脏，但被回收的粒子本来就不在表里。 // FreeSlot dirties, but the freed ones were never added. // 解放分は表に無い。
            return _activeCount;
        }

        [BurstCompile]
        internal struct CollectActiveJob : IJob
        {
            [ReadOnly] public NativeArray<byte> Alive;
            [ReadOnly] public NativeArray<float> LifetimeEnd;
            public int HighWater;
            public float Now; // <0：不回收。 // <0: no expiry. // <0：回収なし。
            [WriteOnly] public NativeArray<int> ActiveIndices;
            [WriteOnly] public NativeArray<int> ExpiredSlots;
            [WriteOnly] public NativeArray<int> Counts;

            public void Execute()
            {
                int c = 0, e = 0;
                for (int i = 0; i < HighWater; i++)
                {
                    if (Alive[i] == 0) continue;
                    float end = LifetimeEnd[i];
                    if (Now >= 0f && end > 0f && Now >= end) ExpiredSlots[e++] = i;
                    else ActiveIndices[c++] = i;
                }
                Counts[0] = c;
                Counts[1] = e;
            }
        }

        // 把本帧累积的接触采样（流体速度之和 + 接触位置/数/密度 + 浮力专用下方接触）打包成 Liquid2DBodyForce 派发给各动态体的力接收者（双向耦合）。
        // 平均流速 = 速度之和 / 接触数，供接收者做相对速度阻力；接触数=0 时无浮力/阻力，跳过。浮力按「下方接触」单独统计，避免压顶粒子虚假上浮。
        // Pack this frame's contact samples (velocity sum + contact pos/count/density + buoyancy-only below-contacts) into a
        // Liquid2DBodyForce and dispatch to each dynamic body's receiver (two-way coupling). Average fluid velocity = velSum /
        // contactCount, for relative-velocity drag; with no contact there is no buoyancy/drag, so skip. Buoyancy uses the
        // separate "below contacts" so particles resting on top don't create spurious lift.
        // 本フレームの接触サンプルを Liquid2DBodyForce にまとめ各動的体へ派遣。浮力は「下方接触」で別集計し、上に乗る粒子の偽浮力を防ぐ。
        private void DispatchBodyForces(NativeArray<float2> velSum, NativeArray<float4> contact, NativeArray<float4> buoyancy, float dt)
        {
            var gpu = _solver as SphGpuSolver;
            int clears = _clears;
            _bodiesNotified = true;
            for (int b = 0; b < _dynamicReceivers.Count && b < velSum.Length; b++)
            {
                var r = _dynamicReceivers[b];
                // 接收者接口通常由 MonoBehaviour（Liquid2DRigidbodyBridge）实现：C# `== null` 是纯引用相等，检测不到
                // 「已销毁但未 GC」的对象，需用 Unity 重载的 bool 语义把它也当作 null 跳过。 // Use Unity's bool null semantics so a destroyed-but-not-GC'd receiver is skipped (plain `== null` wouldn't catch it). // 破棄済み MonoBehaviour も null 扱い。
                if (IsGone(r)) continue;

                float4 con = b < contact.Length ? contact[b] : float4.zero;
                int contactCount = clears == _clears ? (int)con.z : 0; // 前面的接收者清空或换掉了流体：剩下的力来自已经不在的粒子。 // A receiver before this one cleared or replaced the liquid: the remaining forces come from particles that are gone. // 前のレシーバーが流体をクリアまたは入れ替えた：残りの力はもう存在しない粒子のもの。
                // 无接触 = 物体不在流体中：仍派发一个零力包，让接收者重置内部状态（如覆盖率归 0，避免出水后门控残留）；接收者据 ContactCount≤0 早退、不施任何力。
                // No contact = body not in fluid: still dispatch a zero force so the receiver resets internal state (e.g. coverage → 0, so the gate doesn't linger after leaving water); the receiver early-returns on ContactCount ≤ 0, applying no force.
                // 非接触＝流体外：ゼロ力を派遣しレシーバーの状態（被覆率を 0 等）をリセット。レシーバーは ContactCount≤0 で早退。
                if (contactCount <= 0) { r.ApplyLiquidForces(new Liquid2DBodyForce { BuoyancyScale = 1f, Dt = dt }); continue; }

                float invCount = 1f / contactCount;
                float2 fluidVel = velSum[b] * invCount;
                float2 center = new float2(con.x, con.y) * invCount;
                float fluidDensity = con.w * invCount;

                // 浮力累积：x=浮力接触数，y=浮力接触密度和，z=浮力接触排开体积和（Σπr²）。平均密度=y/x。
                // Push 用 x（下方接触数）估算浸没比例，Submerge 用 z（真实排开体积）估算，二者由接收者按碰撞模式选择。
                // Buoyancy accum: x=count, y=density sum, z=displaced area sum (Σπr²). Avg density=y/x. Push uses x, Submerge uses z; receiver picks by mode.
                // 浮力累積：x=接触数、y=密度和、z=排除面積和。平均密度=y/x。Push は x、Submerge は z を使用。
                float4 buoy = b < buoyancy.Length ? buoyancy[b] : float4.zero;
                int buoyancyCount = (int)buoy.x;
                float buoyancyDensity = buoy.x > 1e-6f ? buoy.y / buoy.x : 0f;

                r.ApplyLiquidForces(new Liquid2DBodyForce
                {
                    FluidVelocity = fluidVel,
                    ContactCenter = center,
                    ContactCount = contactCount,
                    FluidDensity = fluidDensity,
                    BuoyancyContactCount = buoyancyCount,
                    BuoyancyFluidDensity = buoyancyDensity,
                    BuoyancySubmergedVolume = buoy.z,
                    ShellCoverageVolume = buoy.w,
                    BuoyancyScale = gpu != null ? gpu.BuoyancyScale(b) : 1f,
                    Dt = dt,
                });
            }
        }

        private static bool IsGone(ILiquid2DForceReceiver r) => r == null || (r is UnityEngine.Object o && !o);

        private bool _bodiesNotified; // 上一次求解派发过力。 // Forces were dispatched in the last solved step. // 直前の解算で力を派遣した。

        // 流体排空后不再求解，补发一次零力，否则接收者一直停在最后一次的值。 // Nothing is solved once the liquid has drained; send one last zero force, or receivers would keep the last values forever. // 流体が空になると解算しないため、最後にゼロ力を 1 回送る（送らないとレシーバーに最後の値が残る）。
        private void ReleaseBodies()
        {
            if (!_bodiesNotified) return;
            _bodiesNotified = false;
            foreach (var r in _dynamicReceivers)
            {
                if (IsGone(r)) continue;
                // 只有这一次，一个抛异常不能让后面的收不到。 // There is no second time: one that throws must not keep the rest from getting it. // 送るのは 1 回だけなので、1 つが例外を投げても残りに届くようにする。
                try { r.ApplyLiquidForces(new Liquid2DBodyForce { BuoyancyScale = 1f, Dt = Liquid2DClock.FixedDeltaTime }); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
        }

        // 按 killFlags 回收落入销毁区域的粒子。killFlags[k] 对应本步活动索引 _activeIndices[k]。
        // Recycle particles flagged by killFlags. killFlags[k] maps to this step's active index _activeIndices[k].
        // killFlags に従って破棄領域内の粒子を回収。killFlags[k] は本ステップの _activeIndices[k] に対応。
        private void ApplyKills(NativeArray<byte> killFlags, int count)
        {
            if (!killFlags.IsCreated) return;
            for (int k = 0; k < count && k < killFlags.Length; k++)
                if (killFlags[k] != 0) FreeSlot(_activeIndices[k]);
        }

        #endregion

        #region Render data 渲染取数 // 描画用データ

        /// <summary>
        /// 供渲染层取数据。返回当前存活的 store、紧凑活动索引与描述符表（绕过 Transform）。
        /// 渲染时无求解 Job 在飞（FixedUpdate 内已 Complete），可安全读取。
        /// For the render layer. Returns the live store, compact active indices, and descriptor table (bypassing Transform).
        /// At render time no solve jobs are in flight (completed within FixedUpdate), so reads are safe.
        /// 描画層用。生存中の store・コンパクト active 索引・記述子表を返します。
        /// </summary>
        public static bool TryGetRenderData(out Liquid2DParticleStore store, out NativeArray<int> activeIndices,
            out int activeCount, out IReadOnlyList<Liquid2DParticleDescriptor> descriptors)
        {
            store = null; activeIndices = default; activeCount = 0; descriptors = null;
            var inst = _instance;
            if (inst == null || inst._store == null || inst._store.Count == 0) return false;

            if (inst._activeDirty)
            {
                inst.EnsureActiveCapacity();
                inst.RebuildActiveIndices();
            }

            store = inst._store;
            activeIndices = inst._activeIndices;
            activeCount = inst._activeCount;
            descriptors = inst._descriptors;
            return activeCount > 0;
        }

        /// <summary>
        /// GPU 模式：供渲染层直读常驻 GPU 缓冲（DrawProcedural）。仅在 GPU 求解器有效且有粒子时返回 true。
        /// descriptors 用于按 typeId 取贴图/材质/renderScale/nameTag；buffers 为 slot 索引，需配合 activeIndices 间接寻址。
        /// GPU mode: lets the render layer read resident GPU buffers directly (DrawProcedural). Returns true only when the
        /// GPU solver is active and has particles. Buffers are slot-indexed; use activeIndices to indirect.
        /// GPU モード：常駐 GPU バッファを直読するため。
        /// <see cref="RenderInterpolation"/> 打开时 positions 是画面用的位置（在两步之间），而且每帧可能是不同的缓冲，请每帧重新取。
        /// With <see cref="RenderInterpolation"/> on, positions are the ones to draw (between two steps) and may be a different buffer each frame, so fetch it every frame.
        /// <see cref="RenderInterpolation"/> がオンの場合、positions は描画用（2 ステップの間）で、フレームごとに別のバッファになり得るため毎フレーム取得してください。
        /// </summary>
        public static bool TryGetRenderBuffers(out ComputeBuffer positions, out ComputeBuffer colors,
            out ComputeBuffer radii, out ComputeBuffer typeIds, out ComputeBuffer activeIndices,
            out ComputeBuffer velocities, out ComputeBuffer renderScalars, out int count,
            out IReadOnlyList<Liquid2DParticleDescriptor> descriptors)
        {
            positions = colors = radii = typeIds = activeIndices = velocities = renderScalars = null; count = 0; descriptors = null;
            var inst = _instance;
            if (inst == null) return false;
            descriptors = inst._descriptors;
            if (inst._solver is SphGpuSolver gpu)
                return gpu.TryGetRenderBuffers(out positions, out colors, out radii, out typeIds, out activeIndices, out velocities, out renderScalars, out count);
            return false;
        }

        /// <summary>
        /// 纯查询：返回 nameTag 为 featureNameTag 的 Feature 在当前帧会渲染的存活粒子数，与绘制时的 nameTag 门控一致
        /// （空标签粒子被所有 Feature 渲染，故始终计入；带标签粒子仅由同名 Feature 渲染）。不会注册新标签（无 GetGroup 副作用），
        /// 供渲染层做「无可渲染粒子则整条全屏链路跳过」的早退判断。AliveCount 仅由真实回收递减（永不少算），故 ==0 即确无粒子，早退安全；
        /// GPU 模式下 GPU 侧 kill 不递减 CPU 计数（只会多算），同样不会误跳。
        /// Pure lookup: returns how many alive particles a feature with the given nameTag would render this frame, matching the
        /// draw-time nameTag gate (empty-tag particles are drawn by every feature, always counted; a set tag matches only its own
        /// group). Does NOT register the tag (no GetGroup side effect). For the render layer's "skip the whole full-screen chain
        /// when nothing to render" early-out. AliveCount only decrements on real frees (never undercounts), so ==0 means genuinely
        /// empty and skipping is safe; under GPU mode a GPU-side kill won't decrement the CPU count (only overcounts), so no false skip.
        /// 純粋な照会：指定 nameTag の Feature が当該フレームで描画する生存粒子数を、描画時の nameTag ゲートと一致して返します
        /// （空タグ粒子は全 Feature が描画＝常に計上、設定タグは同名 Feature のみ）。タグを登録しません（副作用なし）。
        /// </summary>
        public static int GetRenderableAliveCount(string featureNameTag)
        {
            var inst = _instance;
            if (inst == null) return 0;
            // 空标签组（id 0）被所有 Feature 渲染，始终计入。 // Empty-tag group (id 0) is drawn by every feature, always counted. // 空タグ組（id 0）は常に計上。
            int total = inst.AliveCountForTag(string.Empty);
            // 带标签 Feature 还会渲染同名标签组。 // A tagged feature also renders its own same-named group. // タグ付き Feature は同名組も描画。
            if (!string.IsNullOrEmpty(featureNameTag))
                total += inst.AliveCountForTag(featureNameTag);
            return total;
        }

        /// <summary>
        /// 纯查询某 nameTag 组的存活粒子数：未注册的标签返回 0，绝不经 GetGroup 注册新组（避免 _nameTagToGroup 单调增长）。
        /// Pure lookup of a nameTag group's alive count: an unregistered tag returns 0; never registers via GetGroup.
        /// </summary>
        private int AliveCountForTag(string nameTag)
        {
            string key = string.IsNullOrEmpty(nameTag) ? string.Empty : nameTag;
            if (!_nameTagToGroup.TryGetValue(key, out int g)) return 0;
            if (!_groupSlots.TryGetValue(g, out var slots)) return 0;
            return slots.AliveCount;
        }

        #endregion

        private void OnDestroy()
        {
            foreach (var c in _captures) c.TryComplete(true); // 趁缓冲还在，等它们收齐。 // Wait for them while the buffers still exist. // バッファがあるうちに揃うまで待つ。
            if (_instance == this) _instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _solver?.Dispose();
            _store?.Dispose();
            _store = null;
            if (_activeIndices.IsCreated) _activeIndices.Dispose();
            if (_expiredSlots.IsCreated) _expiredSlots.Dispose();
            if (_collectCounts.IsCreated) _collectCounts.Dispose();
            if (_materials.IsCreated) _materials.Dispose();
            if (_mixData.IsCreated) _mixData.Dispose();
            if (_renderGradientK.IsCreated) _renderGradientK.Dispose();
            if (_renderDynamicFoamParams.IsCreated) _renderDynamicFoamParams.Dispose();
            if (_renderPersistenceLut.IsCreated) _renderPersistenceLut.Dispose();
            while (_captures.Count > 0) _captures.Dequeue().Deliver(); // 放最后：会触发用户的回调。 // Last: it runs user callbacks. // 最後に呼ぶ（ユーザーのコールバックが動く）。
        }

#if UNITY_EDITOR
        // Enter Play Mode 关闭 Domain Reload 时（Unity 6.3 的 2D 模板默认如此），静态字段带着上一次 Play 的值进来：
        // _isQuitting 会挡住单例创建，旧单例带着旧粒子残留。在最早的 SubsystemRegistration 恢复初始值，
        // 之后用户在 BeforeSceneLoad 里设的静态配置不受影响。新增静态状态时这里要一起加。
        // With Domain Reload off (the default of the Unity 6.3 2D template), statics keep the previous Play's values:
        // _isQuitting would block creating the singleton and the old one lingers with its particles. Restore the initial values
        // at SubsystemRegistration, the earliest stage, so static config set by users at BeforeSceneLoad is not overwritten.
        // Any new static state must be added here too.
        // Domain Reload 無効時は静的フィールドが前回 Play の値を保持するため、最も早い SubsystemRegistration で初期値へ戻します。
        // その後 BeforeSceneLoad で設定された静的設定には影響しません。静的状態を追加したらここにも追加してください。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            if (Liquid2DClock.PreviewStep > 0f) Liquid2DEditorPreview.Stop(); // 平时进 Play 之前已经停了；别的插件在同一个事件里抛异常时轮不到它。 // Normally stopped before Play mode already, unless another plugin threw in the same event. // 通常は Play 開始前に停止済み。同じイベントで他のプラグインが例外を投げた場合の保険。
            EditorDestroyInstance();
            _instance = null;
            _isQuitting = false;
            MaxParticlesPerTag = 0;
            ClearOnSceneLoad = true;
            MaxStepsPerFrame = 3;
            Params = SolverParams.Default;
            Mode = Liquid2DSimulationMode.Gpu;
            ColorMixMode = Liquid2DColorMixMode.Oklab;
            _gpuReadbackToStore = false;
            GpuAsyncReadback = false;
            RenderInterpolation = false;
            Liquid2DColliderRegistry.ResetWarnings();
            Liquid2DParticleRenderSettings.ResetWarnings();
        }

        // 编辑器中「Play 模式下重新编译脚本」会触发域重载（domain reload）。本单例是运行时创建的
        // HideAndDontSave 对象，域重载时不会走 OnDestroy，导致 SphGpuSolver 的 ComputeBuffer / NativeArray 泄漏。
        // 在域重载前主动 DestroyImmediate 单例，触发 OnDestroy 完成释放。仅编辑器需要，构建中不存在域重载。
        // Recompiling scripts while in Play mode triggers a domain reload in the editor. This runtime-created
        // HideAndDontSave singleton does not get OnDestroy on a domain reload, leaking SphGpuSolver's ComputeBuffer /
        // NativeArray. Destroy the singleton before the reload so OnDestroy runs and releases everything.
        // Play モード中の再コンパイルはドメインリロードを起こし、HideAndDontSave のランタイム単例は OnDestroy が
        // 呼ばれず ComputeBuffer / NativeArray が漏れます。リロード前に破棄して解放します。
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterDomainReloadCleanup()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += EditorDestroyInstance;
        }

        /// <summary>
        /// 立即销毁运行时单例（触发 OnDestroy 完成 ComputeBuffer / NativeArray 释放）。仅编辑器使用。
        /// 单例是 HideAndDontSave 对象，退出 Play 模式时不会被引擎自动销毁，会带着上一帧粒子数据残留进编辑模式，
        /// 导致渲染链路把最后一帧流体反复合成。退出 Play 时主动调用本方法即可清空数据。
        /// Immediately destroy the runtime singleton (runs OnDestroy to release ComputeBuffer / NativeArray). Editor only.
        /// The singleton is a HideAndDontSave object that the engine does NOT auto-destroy on exiting Play mode; it would
        /// linger into edit mode carrying last-frame particle data, so the render chain keeps compositing the final fluid
        /// frame. Calling this on Play exit clears the data.
        /// ランタイム単例を即時破棄します（OnDestroy を実行し ComputeBuffer / NativeArray を解放）。エディタ専用。
        /// 単例は HideAndDontSave オブジェクトで、Play モード終了時にエンジンが自動破棄しないため、前フレームの粒子
        /// データを保持したまま編集モードへ残留し、描画チェーンが最後の流体フレームを合成し続けます。Play 終了時に
        /// 本メソッドを呼べばデータを消去できます。
        /// </summary>
        internal static void EditorDestroyInstance()
        {
            if (_instance) DestroyImmediate(_instance.gameObject);
        }
#endif
    }
}
