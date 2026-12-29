using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fs.Liquid2D
{
    /// <summary>
    /// SPH 双密度流体求解器的 GPU 实现（Compute Shader，数据常驻）。算法与 <see cref="SphCpuSolver"/> 完全一致。
    ///
    /// 数据常驻：粒子缓冲按 slot 索引、跨帧驻留在 GPU，物理状态在 GPU 上演化，不再每帧上传/回读。每帧仅上传紧凑的
    /// ActiveIndices；新生成的粒子通过 ScatterSpawn 增量写入；store 扩容时在 GPU 上把旧缓冲拷进新缓冲（不经 CPU）。
    /// 渲染层（Liquid2DPass）通过 <see cref="TryGetRenderBuffers"/> 直读 GPU 缓冲（DrawProcedural），无需回读。
    /// 有动态碰撞体或销毁区域时才回读（小数组）：默认同步，主线程要等 GPU；打开 <see cref="Liquid2DSimulation.GpuAsyncReadback"/> 改为异步，晚 1～3 帧生效。
    /// WebGPU 不支持同步回读：始终异步，全量回读 store 跳过。传感器的结果总是异步取，主线程不等它。
    ///
    /// GPU implementation of the SPH dual-density solver (compute shader, resident data). Identical algorithm to
    /// <see cref="SphCpuSolver"/>. Particle buffers are slot-indexed and reside on the GPU; state evolves on the GPU with
    /// no per-frame upload/readback. Only the compact ActiveIndices is uploaded each frame; new particles are written
    /// incrementally via ScatterSpawn; on store growth the old buffers are copied into the new ones on the GPU (no CPU round trip). The render layer reads GPU buffers directly via <see cref="TryGetRenderBuffers"/> (DrawProcedural).
    /// Small readbacks happen only when dynamic colliders or dead zones exist: synchronous by default (the main thread waits for the GPU), asynchronous and 1–3 frames late with <see cref="Liquid2DSimulation.GpuAsyncReadback"/>.
    /// WebGPU has no synchronous readback: always asynchronous, and full store readback is skipped. Sensor results are always fetched asynchronously, and the main thread never waits for them.
    ///
    /// SPH デュアル密度ソルバーの GPU 実装（Compute Shader、データ常駐）。CPU 実装と完全一致。
    /// </summary>
    public sealed class SphGpuSolver : ILiquid2DSolver
    {
        #region PropertyToID

        private static readonly int _numDeadZones = Shader.PropertyToID("numDeadZones");
        private static readonly int _numSensors = Shader.PropertyToID("numSensors");
        private static readonly int _sensorStride = Shader.PropertyToID("sensorStride");
        private static readonly int _dt = Shader.PropertyToID("dt");
        private static readonly int _time = Shader.PropertyToID("time");
        private static readonly int _colorMixMode = Shader.PropertyToID("colorMixMode");
        private static readonly int _persistenceLutSize = Shader.PropertyToID("persistenceLutSize");
        private static readonly int _initRenderScalarsId = Shader.PropertyToID("initRenderScalars");
        private static readonly int _sortPositions = Shader.PropertyToID("SortPositions");
        private static readonly int _accumulateImpulse = Shader.PropertyToID("accumulateImpulse");
        private static readonly int _numUploads = Shader.PropertyToID("numUploads");
        private static readonly int _uploadSlots = Shader.PropertyToID("UploadSlots");
        private static readonly int _uploadVel = Shader.PropertyToID("UploadVel");
        private static readonly int _positions1 = Shader.PropertyToID("Positions");
        private static readonly int _velocities1 = Shader.PropertyToID("Velocities");
        private static readonly int _next = Shader.PropertyToID("ColorsNext");
        private static readonly int _densities1 = Shader.PropertyToID("Densities");
        private static readonly int _renderScalars1 = Shader.PropertyToID("RenderScalars");
        private static readonly int _editsId = Shader.PropertyToID("Edits");
        private static readonly int _uploadPos = Shader.PropertyToID("UploadPos");
        private static readonly int _uploadColor = Shader.PropertyToID("UploadColor");
        private static readonly int _predicted1 = Shader.PropertyToID("Predicted");
        private static readonly int _colors1 = Shader.PropertyToID("Colors");
        private static readonly int _lastMixTime = Shader.PropertyToID("LastMixTime");
        private static readonly int _numParticles = Shader.PropertyToID("numParticles");
        private static readonly int _tableSize = Shader.PropertyToID("tableSize");
        private static readonly int _numBlocksId = Shader.PropertyToID("numBlocks");
        private static readonly int _cellSize = Shader.PropertyToID("cellSize");
        private static readonly int _rowScale = Shader.PropertyToID("rowScale");
        private static readonly int _maxRadiusId = Shader.PropertyToID("maxRadius");
        private static readonly int _maxNeighborsId = Shader.PropertyToID("maxNeighbors");
        private static readonly int _numColliders = Shader.PropertyToID("numColliders");
        private static readonly int _numBodies = Shader.PropertyToID("numBodies");
        private static readonly int _numForceFields = Shader.PropertyToID("numForceFields");
        private static readonly int _h = Shader.PropertyToID("h");
        private static readonly int _invCellSize = Shader.PropertyToID("invCellSize");
        private static readonly int _targetDensity = Shader.PropertyToID("targetDensity");
        private static readonly int _pressureMultiplier = Shader.PropertyToID("pressureMultiplier");
        private static readonly int _nearPressureMultiplier = Shader.PropertyToID("nearPressureMultiplier");
        private static readonly int _viscosityStrength = Shader.PropertyToID("viscosityStrength");
        private static readonly int _collisionDamping = Shader.PropertyToID("collisionDamping");
        private static readonly int _maxSpeed = Shader.PropertyToID("maxSpeed");
        private static readonly int _predictionFactor = Shader.PropertyToID("predictionFactor");
        private static readonly int _gravity = Shader.PropertyToID("gravity");
        private static readonly int _impulseScale = Shader.PropertyToID("impulseScale");
        private static readonly int _volumeScale = Shader.PropertyToID("volumeScale");
        private static readonly int _numCopy = Shader.PropertyToID("numCopy");
        private static readonly int _interpolation = Shader.PropertyToID("interpolation");
        // CopyGrow1..4 的源/目标缓冲名，按每元素 float 数索引（下标 = floats-1）。 // CopyGrow1..4 src/dst names, indexed by floats-1. // コピー元/先。
        private static readonly int[] _copySrc =
            { Shader.PropertyToID("CopySrc1"), Shader.PropertyToID("CopySrc2"), Shader.PropertyToID("CopySrc3"), Shader.PropertyToID("CopySrc4") };
        private static readonly int[] _copyDst =
            { Shader.PropertyToID("CopyDst1"), Shader.PropertyToID("CopyDst2"), Shader.PropertyToID("CopyDst3"), Shader.PropertyToID("CopyDst4") };

        #endregion
        
        public Liquid2DSimulationMode Mode => Liquid2DSimulationMode.Gpu;

        // 渲染层取数计数归零（排空时由 Liquid2DSimulation 提前返回路径调用，避免残影渲染上一批）。 // Zero the render-facing count (called on the drained early-return path to avoid ghost-rendering). // 描画用カウントを 0 に。
        public void ResetRenderCount() { _lastCount = 0; DropImpulses(); _sensorReqs.Clear(); }

        /// <summary>
        /// GPU 模式下，一个粒子最多算多少个邻居。上限是防止粒子挤成一团时显卡超时用的：平时是静止时邻居数（<see cref="RestNeighbors"/>）的 6 倍，至少 128，最多是这个数。
        /// The most neighbors a particle ever counts in GPU mode. The limit keeps the GPU from timing out when particles pile up in one spot: normally 6 times the neighbors at rest (<see cref="RestNeighbors"/>), at least 128 and at most this.
        /// GPU モードで 1 粒子が数える近傍の最大数。粒子が一点に固まったときに GPU がタイムアウトしないための上限で、通常は静止時の近傍数（<see cref="RestNeighbors"/>）の 6 倍、最小 128、最大がこの値。
        /// </summary>
        public const int MaxNeighbors = 1024; // Galaxy A05s 上 1 万个粒子挤成一团时，1024 一步 0.8 秒，2048 一步 1 秒；2 万个粒子、512 时一步 1.1 秒，系统当成显卡卡死，应用闪退。 // On a Galaxy A05s with 10,000 particles in one pile, a step takes 0.8 s with 1024 and 1 s with 2048; with 20,000 and 512 it took 1.1 s, the system treated the GPU as hung and the app crashed. // Galaxy A05s で 1 万粒子が固まった場合、1 ステップは 1024 で 0.8 秒、2048 で 1 秒。2 万粒子・512 では 1.1 秒かかり、GPU のハングと見なされてアプリが落ちた。
        private const int _minNeighbors = 128;

        /// <summary>
        /// 液体静止时，一个粒子大约有多少个邻居。深水底部和冲击时会被压密，到 3 倍左右；<see cref="MaxNeighbors"/> 连 4 倍都不到时，GPU 模式的液体可能炸开。
        /// Roughly how many neighbors a particle has when the liquid is at rest. At the bottom of deep liquid and on impact it gets compressed to about 3 times that; when <see cref="MaxNeighbors"/> is less than 4 times this number, the liquid may blow up in GPU mode.
        /// 静止した流体で 1 粒子が持つ近傍のおおよその数。深い流体の底や衝突時には圧縮されて 3 倍程度になる。<see cref="MaxNeighbors"/> がこの数の 4 倍に満たない場合、GPU モードの流体は弾け飛ぶことがある。
        /// </summary>
        /// <param name="smoothingRadius">光滑核半径 H。 // Smoothing radius H. // 平滑核半径 H。</param>
        /// <param name="targetDensity">目标密度，已乘材质的 <c>TargetDensityScale</c>。 // Target density, already multiplied by the material's <c>TargetDensityScale</c>. // 目標密度（マテリアルの <c>TargetDensityScale</c> を掛けた値）。</param>
        public static float RestNeighbors(float smoothingRadius, float targetDensity) => math.PI * smoothingRadius * smoothingRadius * targetDensity;

        private const float ImpulseScale = 256f;
        // 体积通道（Σ4r²）的定点倍率，每步按 2048 / H² 取：精度与上限都跟着世界尺度走。H=0.35 时约 16700，半径 0.01 的误差约 7%、0.03 以上不到 1%。
        // Fixed-point scale of the volume channels (Σ4r²), set each step to 2048 / H² so precision and headroom follow the world scale. At H=0.35 it is about 16700: ~7% error at radius 0.01, under 1% from 0.03 up.
        // 体積チャンネル（Σ4r²）の定点倍率。毎ステップ 2048 / H² とし、精度と上限をワールド尺度に追従させる。
        private float _volumeScaleValue;

        private readonly ComputeShader _cs;
        private readonly bool _valid;

        private readonly int _kSpawn, _kApplyEdits, _kExternal, _kClearGrid, _kCount, _kScanInBlock, _kScanBlockSums, _kAddOffsets, _kScatter,
            _kDensity, _kPressure, _kViscosity, _kClearImpulse, _kIntegrate, _kMix, _kCopyColor, _kDeadZone, _kClearSensors, _kCountSensors, _kInterpolate;
        private readonly int[] _allKernels;
        // 扩容拷贝核（不进 _allKernels：只绑自己的 CopySrc/CopyDst）。 // Grow-copy kernels (not in _allKernels; bind only their own CopySrc/CopyDst). // 扩容コピーカーネル。
        private readonly int[] _kCopyGrow;

        // 每个 h 分几个格子（须与 compute 的 CELL_REACH 一致）。 // Grid cells per h (must match CELL_REACH in the compute). // h 当たりのセル数。
        private const int _cellsPerRadius = 2;

        // 并行前缀和每块的桶数（须与 compute 的 SCAN_BLOCK 一致）。 // Buckets per prefix-sum block (must match SCAN_BLOCK in the compute). // 前缀和 1 ブロックのバケット数。
        private const int _scanBlock = 4096;

        // Liquid2DParticleGpu 顶点着色器读的 StructuredBuffer 数。 // StructuredBuffers read by the Liquid2DParticleGpu vertex shader. // 頂点シェーダーが読む StructuredBuffer 数。
        private const int _vertexBufferCount = 6;

        // 测试用：压低设备上限，在能力足够的机器上走一遍 CPU 回退。 // For tests: lower the device limits to exercise the CPU fallback on capable machines. // テスト用：端末上限を下げる。
        internal static int DebugMaxWorkGroupSize = int.MaxValue;
        internal static int DebugMaxVertexBuffers = int.MaxValue;

        // 容量级缓冲（slot 索引，扩容时保状态重建）。 // Capacity-level buffers (slot-indexed). // 容量レベルバッファ。
        private ComputeBuffer _positions, _predicted, _velocities, _densities, _colors, _colorsNext, _lastMix;
        // 渲染用平滑标量 float3 (x=密度, y=速度, z=Impact 冲击泡沫累加器 F)（EMA/累加，渐变渲染直读）。合并为单缓冲以规避 D3D11 每 kernel 8 UAV 上限（ScatterSpawn 触顶）。 // Render-only smoothed scalars float3 (x=density, y=speed, z=Impact accumulator F), merged into one buffer to stay within D3D11's 8-UAV-per-kernel limit. // レンダー用平滑スカラー float3。
        private ComputeBuffer _renderScalars;
        private ComputeBuffer _radii, _invMass, _typeId, _groupId;
        // 渲染插值用（slot 索引，打开时才建）：上一步的位置，和这一帧画面用的位置。每步、每帧整段重写，扩容时不用搬。
        // For render interpolation (slot-indexed, created only when on): the previous step's positions and this frame's positions for rendering. Fully rewritten every step and frame, so nothing to carry over on grow.
        // 描画補間用（slot 索引、オンの時のみ作成）：前ステップの位置とこのフレームの描画位置。毎回全体を書き直すため拡張時の引継ぎは不要。
        private ComputeBuffer _previousPositions, _renderPositions;
        private int _previousCount;  // _previousPositions 里有几个 slot，0 = 没有上一步的位置。 // Slots held in _previousPositions; 0 = no previous positions. // _previousPositions の slot 数（0 = なし）。
        private bool _interpolated;  // 画面用 _renderPositions，否则用 _positions。 // Draw _renderPositions instead of _positions. // 描画に _renderPositions を使うか。
        // count 级。 // count-level.
        private ComputeBuffer _active, _bucketOf, _killFlags;
        // 按桶排好序的粒子数据（count 级），邻居循环只读它们。 // Particle data in bucket order (count-level), the only data neighbor loops read. // バケット順の粒子データ（近傍ループ用）。
        private ComputeBuffer _sortedSlots, _sortedPositions, _sortedDensities, _sortedVelocities;
        // tableSize 级。 // table-level.
        private ComputeBuffer _counts, _cellStart, _blockSums;
        // 辅助。 // aux.
        private ComputeBuffer _materials, _mixDatas, _colliders, _points, _forceFields;
        // 按类型的渲染平滑 EMA 系数（numTypes 级，CPU 上传）。 // Per-type render-smoothing EMA factors (numTypes-level, uploaded by CPU). // 型ごとの平滑係数。
        private ComputeBuffer _renderGradientKBuf;
        // 按类型的动态泡沫累加器参数（numTypes 级，stride 40，CPU 上传；CopyColor 按 TypeId 读）。 // Per-type dynamic-foam accumulator params (numTypes-level, stride 40, uploaded by CPU; CopyColor reads by TypeId). // 型ごとの動的泡累加器パラメータ。
        private ComputeBuffer _renderDynamicFoamParamsBuf;
        // 按类型展开的持久度曲线 LUT（numTypes×PersistenceCurveLutSize 级，float，CPU 上传；CopyColor 按密度比采样）。 // Per-type persistence-curve LUT (numTypes×PersistenceCurveLutSize floats, uploaded by CPU). // 型ごとの持続度カーブ LUT。
        private ComputeBuffer _renderPersistenceLutBuf;
        // 动态体接触累积（合并为单个缓冲，规避 D3D11 每 kernel 8 UAV 上限）：每体 _accumStride 个 int 通道，通道定义见 _accum* 常量与 shader ACCUM_*。
        // Per-body contact accumulation merged into one buffer (works around D3D11's 8-UAV-per-kernel limit): _accumStride int channels per body.
        // 動的体の接触累積を単一バッファに統合（D3D11 の 8 UAV 制限回避）。
        private ComputeBuffer _bodyAccum;

        // 合并累积缓冲的通道布局（与 shader 顶部 ACCUM_* 宏一致）。 // Channel layout of the merged buffer (matches shader ACCUM_* macros). // 統合バッファのチャンネル配置。
        private const int _accumStride = 10;
        private const int _accumVelX = 0, _accumVelY = 1, _accumContact = 2, _accumCentX = 3, _accumCentY = 4, _accumDensity = 5, _accumBuoyN = 6, _accumBuoyDensity = 7, _accumBuoyVolume = 8, _accumShellVolume = 9;

        private ComputeBuffer _deadZones, _deadZonePoints; // 传感器的多边形顶点接在销毁区域的后面。 // Polygon vertices of the sensors follow those of the dead zones. // センサーの多角形頂点は破棄領域の後ろに置く。
        private ComputeBuffer _sensors, _sensorData;        // 有传感器时才建。 // Created only when there are sensors. // センサーがあるときだけ作成。
        // 生成上传（仅动态状态；静态属性由 UploadStaticAttributes 直接 SetData）。 // spawn upload (dynamic only). // 生成アップロード。
        private ComputeBuffer _upSlots, _upPos, _upVel, _upColor;
        // 脚本对已有粒子的改动。 // Script edits to existing particles. // スクリプトによる既存粒子の変更。
        private ComputeBuffer _edits;

        private int _capacity;       // 当前容量级缓冲容量。 // current capacity-buffer size.
        private float _maxRadius;    // 见过的最大粒子半径（只增不减），混色时用来快速排除。 // Largest particle radius seen so far (never shrinks), for quick rejection when mixing colors. // これまでの最大粒子半径。
        private bool _needFullReupload;
        // ComputeShader 上现在绑的是哪个求解器的缓冲；重建过缓冲就置 null，下一步重绑。绑定留在 ComputeShader 上，不用每步都绑（约 600 次 SetBuffer）。
        // 必须是静态的：ComputeShader 资源全局只有一份，场景里有两个仿真实例时会互相顶掉绑定。
        // Whose buffers are bound on the ComputeShader; null after any buffer was recreated, so the next step rebinds. Bindings persist, no need for ~600 SetBuffer calls per step.
        // Static because the ComputeShader asset is shared: two simulation instances would overwrite each other's bindings.
        // ComputeShader に現在バインドされているソルバー。バッファ再作成時は null にし次のステップで再バインド。アセットは共有のため静的。
        private static SphGpuSolver _boundSolver;
        private int _lastCount;
#pragma warning disable 0414 // 只在 #if UNITY_EDITOR 的诊断里读取，Player 编译时屏蔽 CS0414。 // Read only by editor-only diagnostics.
        private bool _grewThisStep;  // 本步是否发生扩容（供诊断埋点）。 // Whether a grow happened this step (for diagnostics). // 本ステップで扩容したか。
#pragma warning restore 0414

        // WebGPU 没有同步回读（ComputeBuffer.GetData），只能异步；其他平台由 GpuAsyncReadback 选择。
        // WebGPU has no synchronous readback (ComputeBuffer.GetData), so it is always asynchronous; elsewhere GpuAsyncReadback decides.
        // WebGPU は同期回読不可のため常に非同期。他は GpuAsyncReadback で選択。
#if UNITY_6000_0_OR_NEWER
        private static readonly bool _noSyncReadback = SystemInfo.graphicsDeviceType == GraphicsDeviceType.WebGPU;
#else
        private static readonly bool _noSyncReadback = false;
#endif
        private bool _asyncReadback;
        private bool _readbackToStoreWarned;
        private int _stepId;          // Step 计数（从 1 起），给异步请求打时间戳。 // Step counter (from 1), timestamps async requests. // ステップ番号。

        // 在途的异步回读（按发出顺序完成）。冲量带上发出时的刚体、它们的中心和体积倍率：结果晚几帧才到，这期间刚体可能增删、移动，H 可能改过。
        // In-flight async readbacks (they complete in issue order). Impulse requests carry the bodies, their centers and the volume scale at issue: bodies may come, go and move, and H may change, before the result lands.
        // 非同期回読キュー（発行順に完了）。結果が届くまでに剛体の増減・移動や H の変更があり得るため、発行時の剛体・中心・倍率を一緒に保持。
        private struct ImpulseReadback
        {
            public AsyncGPUReadbackRequest Request;
            public int Frame, Step;
            public List<(ILiquid2DForceReceiver Receiver, float2 Center)> Bodies;
            public float VolumeScale;
        }
        private readonly Queue<ImpulseReadback> _impulseReqs = new Queue<ImpulseReadback>();
        private readonly Queue<(AsyncGPUReadbackRequest Request, int Frame, int Step)> _killReqs = new Queue<(AsyncGPUReadbackRequest, int, int)>();
        private readonly Queue<(AsyncGPUReadbackRequest Request, List<Liquid2DSensorTicket> Tickets)> _sensorReqs = new Queue<(AsyncGPUReadbackRequest, List<Liquid2DSensorTicket>)>();
        private readonly Stack<List<Liquid2DSensorTicket>> _ticketListPool = new Stack<List<Liquid2DSensorTicket>>();
        private readonly Stack<List<(ILiquid2DForceReceiver Receiver, float2 Center)>> _bodyListPool = new Stack<List<(ILiquid2DForceReceiver, float2)>>(); // 复用，免得每步分配。 // Reused to avoid per-step allocations. // 再利用。
        // _accumA 里现有的结果：每行对应的刚体（同步时为 null，行号就是刚体序号）和体积倍率。
        // The result now in _accumA: the body of each row (null when synchronous, rows are body indices then) and its volume scale.
        // _accumA にある結果の剛体（同期時は null）と体積倍率。
        private List<(ILiquid2DForceReceiver Receiver, float2 Center)> _accumBodies;
        private int _accumStep; // 异步时用：_accumA 是哪一步的结果。 // Async only: the step _accumA was measured in. // 非同期用：_accumA がどのステップの結果か。
        // 异步时用：各动态体这一步的包围盒、碰撞器平均速度，和浮力要乘的倍数。 // Async only: bounds, mean collider velocity and buoyancy factor of each dynamic body this step. // 非同期用：各動的体の境界、コライダーの平均速度、浮力の倍率。
        private struct BodyPose
        {
            public float2 Lower, Upper, SizeSum, VelocitySum;
            public int Colliders;
            public bool Submerge;
            public float BuoyancyScale;
            public float2 Center => (Lower + Upper) * 0.5f;
            public float2 Size => math.min(SizeSum, Upper - Lower); // 几个碰撞器隔得远时，中间的空当不算。 // Leaves out the gaps between colliders that are far apart. // 離れたコライダー間の隙間は含めない。
        }
        private BodyPose[] _bodyPoses;
        private float _accumVolumeScale;
        private int[] _slotSpawnStep = System.Array.Empty<int>(); // 逐 slot：最近一次生成的 _stepId（0=异步打开之前就有）。 // Per slot: _stepId of the latest spawn (0 = there before async was turned on). // slot ごとの生成ステップ。

        // 临时诊断开关：开启后每帧回读颜色，定位首个「凭空变黑」的活动粒子并打印其上下文，然后停打。
        // Temporary diagnostic toggle: when on, reads colors back each frame, logs the first "spontaneously black" active
        // particle with its context, then stops logging. Leave OFF in production (per-frame readback is a sync stall).
        // 一時診断スイッチ：オンで毎フレーム色を回読し、最初の「突然黒くなった」粒子の文脈を出力後に停止。
        // 仅编辑器：同步全量回读不应进 release 构建（与本项目「编辑器专用代码 #if UNITY_EDITOR」约定一致）。 // Editor-only: the synchronous full readback must not ship in release builds. // エディタ専用。
#if UNITY_EDITOR
        public static bool DebugDetectBlackParticle;
        private bool _blackReported;
#endif

        // 托管暂存。 // Managed scratch.
        private float2[] _pos, _vel; private float4[] _col; private float[] _lastMixA;
        private float3[] _rsA; // 渲染平滑标量的上传与回读暂存 float3 (x=密度, y=速度, z=泡沫F)。 // Scratch for uploading and reading back the RenderScalars (float3). // アップロード・回読用。
        private static readonly float3 _newRenderScalars = new float3(-1f, -1f, 0f); // 新粒子的渲染平滑标量（哨兵）。 // Render scalars of a new particle (sentinel). // 新粒子の値（哨兵）。
        private Liquid2DGpuCollider[] _colA; private Liquid2DGpuMixData[] _mixA;
        private Liquid2DGpuForceField[] _ffA;
        private Liquid2DGpuDeadZone[] _dzA; private float2[] _dzPointsA; private int[] _killA;
        private Liquid2DGpuSensor[] _sensorsA; private uint[] _sensorDataA;
        private int[] _accumA;
        private int[] _upSlotsA; private float2[] _upPosA, _upVelA; private float4[] _upColorA;
        private Liquid2DGpuEdit[] _editsA;

        public SphGpuSolver(ComputeShader cs)
        {
            _cs = cs;
            if (_cs == null) { Debug.LogError("[SphGpuSolver] Compute shader 'Liquid2DSph' not found; GPU mode unavailable."); _valid = false; return; }

            // 当前图形 API 没编译出某个 kernel 时 FindKernel 会抛异常，先查有没有。 // FindKernel throws when a kernel wasn't compiled for this graphics API; check first. // 未コンパイルの kernel は例外になるため先に確認。
            int Find(string kernel) => cs.HasKernel(kernel) ? cs.FindKernel(kernel) : -1;
            _kSpawn = Find("ScatterSpawn");
            _kApplyEdits = Find("ApplyEdits");
            _kExternal = Find("ExternalForces");
            _kClearGrid = Find("ClearGrid");
            _kCount = Find("CountBuckets");
            _kScanInBlock = Find("ScanInBlock");
            _kScanBlockSums = Find("ScanBlockSums");
            _kAddOffsets = Find("AddBlockOffsets");
            _kScatter = Find("ScatterSlots");
            _kDensity = Find("Density");
            _kPressure = Find("Pressure");
            _kViscosity = Find("Viscosity");
            _kClearImpulse = Find("ClearImpulse");
            _kIntegrate = Find("IntegrateCollide");
            _kMix = Find("MixColor");
            _kCopyColor = Find("CopyColor");
            _kDeadZone = Find("DeadZoneKill");
            _kClearSensors = Find("ClearSensors");
            _kCountSensors = Find("CountSensors");
            _kInterpolate = Find("InterpolatePositions");
            _kCopyGrow = new[] { Find("CopyGrow1"), Find("CopyGrow2"), Find("CopyGrow3"), Find("CopyGrow4") };

            _allKernels = new[]
            {
                _kSpawn, _kApplyEdits, _kExternal, _kClearGrid, _kCount, _kScanInBlock, _kScanBlockSums, _kAddOffsets, _kScatter,
                _kDensity, _kPressure, _kViscosity, _kClearImpulse, _kIntegrate, _kMix, _kCopyColor, _kDeadZone, _kClearSensors, _kCountSensors, _kInterpolate,
            };
            _valid = Mathf.Min(SystemInfo.maxComputeBufferInputsVertex, DebugMaxVertexBuffers) >= _vertexBufferCount &&
                     System.Array.TrueForAll(_allKernels, IsKernelSupported) && System.Array.TrueForAll(_kCopyGrow, IsKernelSupported);
        }

        /// <summary>
        /// 本设备能否运行 GPU 求解与 GPU 粒子绘制；为 false 时应改用 <see cref="SphCpuSolver"/>。
        /// Whether this device can run the GPU solver and draw GPU particles; use <see cref="SphCpuSolver"/> when false.
        /// この端末で GPU ソルバーと GPU 粒子描画を実行できるか。false の場合は <see cref="SphCpuSolver"/> を使用。
        /// </summary>
        public bool IsSupported => _valid;

        private bool IsKernelSupported(int kernel)
        {
            if (kernel < 0 || !_cs.IsSupported(kernel)) return false;
            _cs.GetKernelThreadGroupSizes(kernel, out uint x, out uint y, out uint z);
            int max = SystemInfo.maxComputeWorkGroupSize;
            if (max <= 0) max = int.MaxValue; // 平台没报上限时只看 IsSupported。 // The platform reports no limit: rely on IsSupported alone. // 上限不明なら IsSupported のみ。
            return x * y * z <= Mathf.Min(max, DebugMaxWorkGroupSize);
        }

        private static int Groups(int n) => Mathf.Max(1, (n + 63) / 64);
        private static void Ensure(ref ComputeBuffer b, int count, int stride)
        {
            if (b != null && b.count >= count) return;
            _boundSolver = null;
            // 变大时多留一半：粒子持续增加时不用每步都重建。 // Grow with 50% headroom so a steadily rising particle count doesn't recreate buffers every step. // 増加し続けても毎ステップ再作成しないよう 1.5 倍で確保。
            if (b != null) count = Mathf.Max(count, b.count * 3 / 2);
            b?.Release();
            b = new ComputeBuffer(Mathf.Max(1, count), stride, ComputeBufferType.Structured);
        }
        private static void EnsureArray<T>(ref T[] a, int n) { if (a == null || a.Length < n) a = new T[Mathf.Max(16, a == null ? n : Mathf.Max(n, a.Length * 3 / 2))]; }

        public void Step(in Liquid2DSolveContext ctx, in SolverParams p, float dt)
        {
            if (!_valid) return;
            int count = ctx.ActiveCount;
            var store = ctx.Store;
            if (store == null) return;

            _grewThisStep = false;
            HandleCapacity(store);
            _stepId++;
            bool async = _noSyncReadback || (ctx.GPUAsyncReadback && SystemInfo.supportsAsyncGPUReadback);
            if (async != _asyncReadback) { _asyncReadback = async; ClearReadbacks(); }
            if (async) MarkSpawnSteps(ctx.GPUPendingSpawns, _stepId);

            // 处理生成（含扩容后的全量重传），即使本帧 active 为 0 也要写入。ScatterSpawn 现把渲染平滑标量置哨兵 (-1)，无需 targetDensity。
            // Handle spawns (and full re-upload after grow). ScatterSpawn now sets the render scalars to a sentinel (-1); no targetDensity needed. // 生成処理。
            DispatchSpawns(ctx, store, count);
            DispatchEdits(ctx.GPUPendingEdits, store);

            if (count <= 0 || dt <= 0f) { _lastCount = 0; return; }

            // 渲染插值：留一份这一步之前的位置。放在生成和脚本改动之后，新粒子、复用的 slot、被 SetPosition 移走的、扩容和刚从 CPU 切过来的都已是正确的位置。
            // Render interpolation: keep the positions from before this step. After the spawns and script edits, so new particles, reused slots, particles moved by SetPosition, grown buffers and a switch from CPU all hold the right positions already.
            // 描画補間：このステップ前の位置を保存。生成とスクリプトの変更の後なので、新粒子・再利用 slot・SetPosition で移動した粒子・バッファ拡張・CPU からの切替でも正しい位置になる。
            _interpolated = false;
            _previousCount = ctx.RenderInterpolation ? store.HighWater : 0;
            if (_previousCount > 0)
            {
                Ensure(ref _previousPositions, _capacity, 8);
                _cs.SetInt(_numCopy, _previousCount);
                GrowCopy(_positions, _previousPositions, 2, _previousCount);
            }

            int numTypes = Mathf.Max(1, ctx.Materials.IsCreated ? ctx.Materials.Length : 1);
            int numColliders = ctx.Colliders.IsCreated ? ctx.Colliders.Count : 0;
            int numPoints = ctx.Colliders.IsCreated ? Mathf.Max(1, ctx.Colliders.Points.Length) : 1;
            int numBodies = Mathf.Max(1, ctx.DynamicBodyCount);
            int numForceFields = ctx.ForceFields.Count;
            int numDeadZones = ctx.DeadZoneCount;
            int numDeadZonePoints = numDeadZones > 0 && ctx.DeadZones.Points.IsCreated ? Mathf.Max(1, ctx.DeadZones.Points.Length) : 1;
            int numSensors = ctx.Sensors.Count;
            int tableSize = NextPrime(math.max(128, count * 2)); // compute 的 RowOffset 要求不小于 89。 // RowOffset in the compute requires at least 89. // compute の RowOffset の要件で 89 以上。

            EnsureCountBuffers(count);
            EnsureTableBuffers(tableSize);
            EnsureAuxBuffers(numTypes, numColliders, numPoints, numBodies, numForceFields);
            EnsureDeadZoneBuffers(Mathf.Max(1, numDeadZones), numDeadZonePoints + (numSensors > 0 ? ctx.Sensors.Points.Length : 0));
            if (numSensors > 0) { Ensure(ref _sensors, numSensors, 68); Ensure(ref _sensorData, ctx.Sensors.Results.Length, 4); }

            UploadActiveIndices(ctx, count);
            UploadAux(ctx, numTypes, numColliders, numPoints, numForceFields);
            UploadDeadZones(ctx, numDeadZones, numDeadZonePoints);
            if (numSensors > 0) UploadSensors(ctx, numSensors, numDeadZonePoints);
            if (_boundSolver != this) { BindAll(); _boundSolver = this; }
            SetConstants(p, count, tableSize, numColliders, numBodies, numForceFields);
            float densityScale = 0f;
            for (int i = 0; i < ctx.Materials.Length; i++) densityScale = math.max(densityScale, ctx.Materials[i].TargetDensityScale);
            _cs.SetInt(_maxNeighborsId, (int)math.clamp(6f * RestNeighbors(p.H, p.TargetDensity * densityScale), _minNeighbors, MaxNeighbors));
            _cs.SetInt(_numDeadZones, numDeadZones);

            int substeps = math.max(1, p.Substeps);
            float subDt = dt / substeps;
            _cs.SetFloat(_dt, subDt);
            _cs.SetFloat(_time, ctx.Time);
            _cs.SetInt(_colorMixMode, ctx.MixMode);
            // 渲染平滑 EMA 系数按类型经 _renderGradientKBuf 上传（见 UploadAux），CopyColor 内按 TypeId 读取。 // Per-type render-smoothing EMA factors are uploaded via _renderGradientKBuf (UploadAux); CopyColor reads by TypeId. // 型ごと係数はバッファで。

            int gP = Groups(count);
            int gT = Groups(tableSize + 1);
            bool hasBodies = ctx.DynamicBodyCount > 0;

            _cs.SetBuffer(_kScatter, _sortPositions, _predicted);
            for (int step = 0; step < substeps; step++)
            {
                bool accumulate = hasBodies && step == substeps - 1;

                _cs.Dispatch(_kClearGrid, gT, 1, 1);
                _cs.Dispatch(_kExternal, gP, 1, 1); // 顺带完成计数排序的计数。 // Also does the counting step of the sort. // 計数ソートの計数も行う。
                SortCounted(gP, tableSize);
                _cs.Dispatch(_kDensity, gP, 1, 1);
                _cs.Dispatch(_kPressure, gP, 1, 1);
                _cs.Dispatch(_kViscosity, gP, 1, 1);

                if (accumulate) _cs.Dispatch(_kClearImpulse, Groups(numBodies), 1, 1);
                _cs.SetInt(_accumulateImpulse, accumulate ? 1 : 0);
                _cs.Dispatch(_kIntegrate, gP, 1, 1);
            }

            // 混色按最终位置再排一次序；没有会混色的类型就整段跳过（此时 ColorsNext 与 Colors 一直相同）。
            // Mixing sorts once more by final positions; skipped entirely when no type mixes (ColorsNext then always equals Colors).
            // 混色は最終位置で再ソートする。混色する型がなければ丸ごと省略（ColorsNext は常に Colors と同じ）。
            if (AnyMixing(ctx))
            {
                _cs.SetBuffer(_kScatter, _sortPositions, _positions);
                _cs.Dispatch(_kClearGrid, gT, 1, 1);
                _cs.Dispatch(_kCount, gP, 1, 1);
                SortCounted(gP, tableSize);
                _cs.Dispatch(_kMix, gP, 1, 1);
            }
            _cs.Dispatch(_kCopyColor, gP, 1, 1);

            // 销毁区域标记（最终位置）：回读 KillFlags 后由 CPU 回收 slot。
            // Dead-zone marking (final positions); KillFlags is read back so the CPU recycles the slots.
            // 破棄領域マーキング（最終位置）。KillFlags を回読し CPU が slot を回収。
            if (numDeadZones > 0) _cs.Dispatch(_kDeadZone, gP, 1, 1);
            if (numSensors > 0) CountSensors(ctx, numSensors, gP);

            // 仅有动态碰撞体时回读接触采样（双向耦合）；否则不产生 CPU 同步点。 // Read contact samples only when dynamic bodies exist. // 動的体がある時のみ回読。
            if (hasBodies) ReadbackImpulse(ctx, p, dt); else DropImpulses();

            // 有销毁区域时回读销毁标记（小数组，count 字节级）。 // Read back kill flags when dead zones exist (small array). // 破棄領域がある時のみ回読。
            if (numDeadZones > 0) ReadbackKillFlags(ctx, count);

#if UNITY_EDITOR
            if (DebugDetectBlackParticle) DebugScanBlack(ctx, count);
#endif

            _lastCount = count;
        }

        // 临时诊断：定位首个「凭空变黑」的活动粒子。回读 GPU 颜色，找到 RGB≈0 且 alpha 可见的活动 slot 即打印其
        // slot/typeId/颜色/本步是否扩容，然后停止（避免刷屏）。⚠ 每帧 GPU→CPU 回读，仅排障时开启。
        // Diagnostic: find the first "spontaneously black" active particle. Reads GPU colors, logs the first active slot whose
        // RGB≈0 with visible alpha (slot/typeId/color/grew-this-step), then stops. ⚠ Per-frame readback; debugging only.
        // 診断：突然黒くなった活動粒子を特定し、文脈を出力後に停止。⚠ 毎フレーム回読、排障時のみ。
#if UNITY_EDITOR
        private void DebugScanBlack(in Liquid2DSolveContext ctx, int count)
        {
            if (_blackReported || _colors == null || count <= 0 || ctx.Store == null) return;
            EnsureArray(ref _col, _capacity);
            _colors.GetData(_col, 0, 0, _capacity);
            for (int k = 0; k < count; k++)
            {
                int slot = ctx.ActiveIndices[k];
                if (slot < 0 || slot >= _capacity) continue;
                float4 c = _col[slot];
                // 可疑 = 不透明的近黑（混色前的污染源）或近透明（清零后未被覆盖的 slot）。正常粒子 alpha≈1 且非黑。
                // Suspicious = opaque near-black (pre-mix contamination) or near-transparent (post-clear uncovered slot).
                // Legit particles are alpha≈1 and non-black.
                bool blackOpaque = c.x < 0.05f && c.y < 0.05f && c.z < 0.05f && c.w > 0.5f;
                bool nearlyTransparent = c.w < 0.5f;
                if (blackOpaque || nearlyTransparent)
                {
                    int tid = slot < ctx.Store.typeId.Length ? ctx.Store.typeId[slot] : -1;
                    Debug.LogError($"[SphGpuSolver] 异常粒子定位 suspicious particle: slot={slot} k={k} typeId={tid} color={c} " +
                                   $"kind={(blackOpaque ? "blackOpaque" : "transparent")} grewThisStep={_grewThisStep} " +
                                   $"activeCount={count} capacity={_capacity}");
                    _blackReported = true;
                    break;
                }
            }
        }
#endif

        internal static bool AnyMixing(in Liquid2DSolveContext ctx)
        {
            if (!ctx.MixData.IsCreated) return false;
            foreach (var m in ctx.MixData) if (m.Enabled != 0 && m.Speed > 0f) return true;
            return false;
        }

        // 计数排序的后半段：前缀和，再把粒子放到各自的位置。只有一块时 ScanInBlock 的结果就是最终的。
        // Second half of the counting sort: prefix sum, then place the particles. With a single block, ScanInBlock's result is already final.
        // 計数ソートの後半：前缀和と粒子の配置。1 ブロックなら ScanInBlock の結果がそのまま最終結果。
        private void SortCounted(int gP, int tableSize)
        {
            int blocks = BlockCount(tableSize);
            _cs.Dispatch(_kScanInBlock, blocks, 1, 1);
            if (blocks > 1)
            {
                _cs.Dispatch(_kScanBlockSums, 1, 1, 1);
                _cs.Dispatch(_kAddOffsets, Groups(tableSize + 1 - _scanBlock), 1, 1);
            }
            _cs.Dispatch(_kScatter, gP, 1, 1);
        }

        private static int BlockCount(int tableSize) => (tableSize + _scanBlock) / _scanBlock; // ceil((tableSize + 1) / _scanBlock)

        // 容量级缓冲：扩容时在 GPU 上把旧缓冲拷进新缓冲（保状态，不经 CPU）；首次建缓冲时标记全量上传。
        // Capacity buffers: on grow, copy old→new on the GPU (state preserved, no CPU round trip); on first creation mark a full upload.
        // 容量バッファ：扩容時は GPU 上で旧→新コピー（状態保持、CPU を経由しない）。初回作成時は全量アップロード。
        private void HandleCapacity(Liquid2DParticleStore store)
        {
            int cap = store.Capacity;
            if (cap == _capacity && _positions != null) return;

            _grewThisStep = true;
            _boundSolver = null;
            int oldCap = _positions != null ? _capacity : 0;

            // 动态状态缓冲：旧的先留着做拷贝源，拷完再释放。静态属性（radius/invMass/typeId/groupId）以 store 为准，重建后整块重传。
            // Dynamic-state buffers: keep the old ones as copy sources and release after copying. Static attributes are
            // store-authoritative and re-uploaded whole after recreation. // 動的状態は旧をコピー元に残し、静的属性は store から再送。
            var oPos = _positions; var oPred = _predicted; var oVel = _velocities; var oDens = _densities;
            var oRs = _renderScalars; var oCol = _colors; var oColNext = _colorsNext; var oLastMix = _lastMix;
            ComputeBuffer New(int stride) => new ComputeBuffer(Mathf.Max(1, cap), stride, ComputeBufferType.Structured);
            void C(ref ComputeBuffer b, int stride) { b?.Release(); b = New(stride); }
            _positions = New(8); _predicted = New(8); _velocities = New(8); _densities = New(4);
            _renderScalars = New(12); // float3 (x=密度, y=速度, z=泡沫F)。 // float3 (x=density, y=speed, z=foam F). // float3。
            _colors = New(16); _colorsNext = New(16); _lastMix = New(4);
            C(ref _radii, 4); C(ref _invMass, 4); C(ref _typeId, 4); C(ref _groupId, 4);
            _capacity = cap;

            // 新建 ComputeBuffer 的显存内容是未定义的。全量上传/增量生成只覆盖「活动」slot；若有活动 slot 因某条边界路径
            // 未被覆盖，就会读到未初始化显存——表现为「凭空出现颜色≈黑的粒子」并经混色扩散。这里把所有逐 slot 缓冲清零，杜绝垃圾值泄漏。
            // Freshly created ComputeBuffers contain undefined VRAM. Uploads only cover "active" slots; if any active slot is
            // missed via some edge path, it reads uninitialized memory — surfacing as a near-black particle appearing from
            // nowhere and spreading through color mixing. Zero every per-slot buffer here to prevent garbage leaking.
            // 新規 ComputeBuffer の VRAM は未定義。全 slot バッファをゼロ初期化し、未カバーの活動 slot がゴミ値（≈黒）を読むのを防ぎます。
            ClearSlotBuffers(cap);

            // 渲染平滑标量。首次创建时取 store 的值：从 CPU 模式切过来时画面才接得上，新粒子在 store 里就是哨兵（x=y=-1：首帧快照密度/速度，z=0：泡沫从 0 起）。
            // 扩容时先整块写哨兵，[0,oldCap) 随后被 GPU 拷贝覆盖为现有粒子的平滑值（保持连续，避免扩容那帧从平滑值跳成瞬时值）；本帧 pending 由增量 ScatterSpawn 再置哨兵。
            // Render scalars. On first creation take the store's values, so the picture carries on when switching from CPU mode; new particles hold the sentinel there (x=y=-1: snap density/speed, z=0: foam starts at 0).
            // On grow fill with the sentinel first; [0,oldCap) is then overwritten by the GPU copy with existing particles' smoothed values (continuous across the grow);
            // this frame's pending get the sentinel again from the incremental ScatterSpawn.
            // 初回作成時は store の値を使い、CPU モードからの切替で描画を連続させる。扩容時は哨兵で埋めた後 GPU コピーで連続保持。
            if (oldCap == 0) { UploadRenderScalars(store, cap); _needFullReupload = true; return; }
            EnsureArray(ref _rsA, cap);
            for (int s = 0; s < cap; s++) _rsA[s] = _newRenderScalars;
            _renderScalars.SetData(_rsA, 0, 0, cap);

            // 本帧 pending（刚生成、尚未上传）的 slot 也会被拷上旧值，但紧接着的增量 ScatterSpawn 会用 store 的真实状态覆盖它们，
            // 所以不必像旧的回读方案那样跳过 pending（那条路径正是「凭空黑/透明粒子」的根因）。
            // Pending slots (just spawned, not uploaded yet) get stale values copied too, but the incremental ScatterSpawn right
            // after overwrites them with the store's real state, so no pending skip is needed (unlike the old readback path).
            // pending slot は直後の増分 ScatterSpawn が store の実状態で上書きするため、スキップ不要。
            _cs.SetInt(_numCopy, oldCap);
            GrowCopy(oPos, _positions, 2, oldCap); GrowCopy(oPred, _predicted, 2, oldCap); GrowCopy(oVel, _velocities, 2, oldCap);
            GrowCopy(oDens, _densities, 1, oldCap); GrowCopy(oRs, _renderScalars, 3, oldCap);
            GrowCopy(oCol, _colors, 4, oldCap); GrowCopy(oColNext, _colorsNext, 4, oldCap); GrowCopy(oLastMix, _lastMix, 1, oldCap);
            oPos.Release(); oPred.Release(); oVel.Release(); oDens.Release();
            oRs.Release(); oCol.Release(); oColNext.Release(); oLastMix.Release();
            UploadStaticAttributes(store, 0, cap);
        }

        // 用 CopyGrow{floats} 把 src 的 [0,numCopy) 拷进 dst（floats=每元素 float 数）。 // Copy src[0,numCopy) into dst via CopyGrow{floats}. // GPU コピー。
        private void GrowCopy(ComputeBuffer src, ComputeBuffer dst, int floats, int n)
        {
            int k = _kCopyGrow[floats - 1];
            _cs.SetBuffer(k, _copySrc[floats - 1], src);
            _cs.SetBuffer(k, _copyDst[floats - 1], dst);
            _cs.Dispatch(k, Groups(n), 1, 1);
        }

        /// <summary>算出画面用的位置：0=上一步，1=这一步。每个渲染帧调用一次。 // Compute the positions to draw: 0 = previous step, 1 = current step. Called once per rendered frame. // 描画用の位置を計算（0=前ステップ、1=現ステップ）。描画フレームごとに 1 回呼ぶ。</summary>
        internal void InterpolatePositions(float t)
        {
            _interpolated = t < 1f && _previousCount > 0 && _lastCount > 0;
            if (!_interpolated) return;
            Ensure(ref _renderPositions, _previousPositions.count, 8);
            _cs.SetBuffer(_kInterpolate, _copySrc[1], _previousPositions);
            _cs.SetBuffer(_kInterpolate, _positions1, _positions);
            _cs.SetBuffer(_kInterpolate, _copyDst[1], _renderPositions);
            _cs.SetInt(_numCopy, _previousCount);
            _cs.SetFloat(_interpolation, t);
            _cs.Dispatch(_kInterpolate, Groups(_previousCount), 1, 1);
        }

        // 清零的复用零数组（仅 ClearSlotBuffers 使用）。 // Reused zero arrays (ClearSlotBuffers only). // ゼロ配列（再利用）。
        private float2[] _zero2; private float4[] _zero4; private float[] _zero1; private int[] _zeroI;

        // 把所有逐 slot 容量级缓冲清零，消除新建 ComputeBuffer 的未初始化显存。仅在扩容时调用（低频）。
        // Zero all per-slot capacity buffers to wipe the uninitialized VRAM of freshly created ComputeBuffers. Called only on grow (rare).
        // 全 slot 容量バッファをゼロ化。扩容時のみ呼び出し（低頻度）。
        private void ClearSlotBuffers(int cap)
        {
            EnsureArray(ref _zero2, cap); EnsureArray(ref _zero4, cap); EnsureArray(ref _zero1, cap); EnsureArray(ref _zeroI, cap);
            System.Array.Clear(_zero2, 0, cap); System.Array.Clear(_zero4, 0, cap);
            System.Array.Clear(_zero1, 0, cap); System.Array.Clear(_zeroI, 0, cap);
            _positions.SetData(_zero2, 0, 0, cap); _predicted.SetData(_zero2, 0, 0, cap); _velocities.SetData(_zero2, 0, 0, cap);
            _densities.SetData(_zero1, 0, 0, cap);
            // _renderScalars 无需在此清零：HandleCapacity 紧接着会写满全部 [0,cap) 槽。
            // No need to clear _renderScalars here: HandleCapacity fills all [0,cap) slots right after. // クリア不要。
            _colors.SetData(_zero4, 0, 0, cap); _colorsNext.SetData(_zero4, 0, 0, cap);
            _lastMix.SetData(_zero1, 0, 0, cap); _radii.SetData(_zero1, 0, 0, cap); _invMass.SetData(_zero1, 0, 0, cap);
            _typeId.SetData(_zeroI, 0, 0, cap); _groupId.SetData(_zeroI, 0, 0, cap);
        }

        // 写入新生成粒子（增量=pending 列表）或扩容/首帧后的全部 active（full）。 // Write spawned particles (incremental) or all active after grow (full). // 新規粒子書込み。
        private void DispatchSpawns(in Liquid2DSolveContext ctx, Liquid2DParticleStore store, int count)
        {
            // 仅在有活动粒子时才执行全量重传；扩容恰逢 count==0 的帧不消费 _needFullReupload，留到下一非空帧再传，
            // 避免标志被空帧清掉后活动 slot 一直没被重传。 // Only do the full re-upload when there are active particles; a grow on a count==0 frame defers it instead of clearing the flag with nothing uploaded. // count==0 の帧では消費しない。
            bool full = _needFullReupload && count > 0;
            int n;
            if (full) n = count;
            else { var pending = ctx.GPUPendingSpawns; n = pending?.Count ?? 0; }
            if (n <= 0) return;
            if (full) _needFullReupload = false; // 已确定要派发全量重传，此时才清标志。 // clear only now that the full re-upload is committed. // 派遣確定後にクリア。

            EnsureArray(ref _upSlotsA, n); EnsureArray(ref _upPosA, n); EnsureArray(ref _upVelA, n); EnsureArray(ref _upColorA, n);
            int lo = _capacity, hi = 0; // 这批 slot 的范围 [lo,hi)。 // Slot range of this batch. // この分の slot 範囲。

            for (int m = 0; m < n; m++)
            {
                int slot = full ? ctx.ActiveIndices[m] : ctx.GPUPendingSpawns[m];
                // 越界用哨兵 -1（ScatterSpawn 顶部 slot<0 直接返回，不写任何缓冲）。绝不能用 0——0 是合法且常被占用的 slot，
                // 会把 0 号真实粒子清成黑/透明。 // Sentinel -1 (ScatterSpawn early-returns on slot<0). Never 0 — slot 0 is a valid, commonly-occupied slot. // 越界は -1（0 は使用禁止）。
                if (slot < 0 || slot >= store.Capacity) { _upSlotsA[m] = -1; _upPosA[m] = default; _upVelA[m] = default; _upColorA[m] = default; continue; }
                lo = Mathf.Min(lo, slot); hi = Mathf.Max(hi, slot + 1);
                _upSlotsA[m] = slot;
                _upPosA[m] = store.positions[slot];
                _upVelA[m] = store.velocities[slot];
                _upColorA[m] = store.colors[slot];
                _maxRadius = Mathf.Max(_maxRadius, store.radii[slot]);
            }

            EnsureUploadBuffers(n);
            _upSlots.SetData(_upSlotsA, 0, 0, n); 
            _upPos.SetData(_upPosA, 0, 0, n);
            _upVel.SetData(_upVelA, 0, 0, n); 
            _upColor.SetData(_upColorA, 0, 0, n);

            // 静态属性（radius/invMass/typeId/groupId）上传这批 slot 所在的一段（slot 索引，与 store 对齐；spawn 后不变，只在有生成时刷新）。
            // Static attributes: upload the range covering this batch (slot-indexed, aligned with store; immutable after spawn).
            // 静的属性はこの分の slot を含む範囲をアップロード。
            UploadStaticAttributes(store, lo, hi);

            BindSpawn();
            _cs.SetInt(_numUploads, n);
            // 增量生成(1)：新粒子的 RenderScalars 置哨兵；扩容全量重传(0)：不覆盖，现有粒子平滑值已由 HandleCapacity 读回保持连续。
            // Incremental (1): sentinel new particles' RenderScalars; grow full re-upload (0): don't overwrite (HandleCapacity preserved continuity). // 門控。
            _cs.SetInt(_initRenderScalarsId, full ? 0 : 1);
            _cs.SetFloat(_time, ctx.Time);
            _cs.Dispatch(_kSpawn, Groups(n), 1, 1);
        }

        private void UploadRenderScalars(Liquid2DParticleStore store, int n)
        {
            EnsureArray(ref _rsA, n);
            for (int s = 0; s < n; s++) _rsA[s] = new float3(store.densities[s], store.renderSpeeds[s], store.renderFoam[s]);
            _renderScalars.SetData(_rsA, 0, 0, n);
        }

        /// <summary>
        /// 还原快照时用：store 里的粒子已经整个换掉，马上整块传上去，连同画面要用的活动表，下一个物理步之前（包括暂停时）画面就是对的。
        /// For restoring a snapshot: the particles in the store were replaced as a whole, so upload everything right away, including the active list rendering needs; the picture is then right before the next physics step, also while paused.
        /// スナップショット復元用：store の粒子が丸ごと入れ替わったため、描画用の活動表も含めて即座に全体をアップロードする。次の物理ステップの前（一時停止中も）から正しく描画される。
        /// </summary>
        internal void LoadFromStore(Liquid2DParticleStore store, Unity.Collections.NativeArray<int> activeIndices, int count)
        {
            HandleCapacity(store);
            int n = store.HighWater;
            _positions.SetData(store.positions, 0, 0, n); _predicted.SetData(store.positions, 0, 0, n); _velocities.SetData(store.velocities, 0, 0, n);
            _colors.SetData(store.colors, 0, 0, n); _colorsNext.SetData(store.colors, 0, 0, n); _lastMix.SetData(store.lastMixTime, 0, 0, n);
            UploadRenderScalars(store, n);
            UploadStaticAttributes(store, 0, n);
            for (int s = 0; s < n; s++) _maxRadius = Mathf.Max(_maxRadius, store.radii[s]);
            Ensure(ref _active, count, 4);
            _active.SetData(activeIndices, 0, 0, count);
            _needFullReupload = false;
            _lastCount = count;
            _previousCount = 0; // 上一步的位置是换掉之前的，这一帧不插值。 // The previous step's positions are from before the swap: no interpolation until the next step. // 前ステップの位置は入れ替え前のものなので補間しない。
            _interpolated = false;
            _killReqs.Clear(); // 路上的销毁标记说的是换掉之前的粒子。 // Kill flags in flight are about the particles from before the swap. // 未着の破棄フラグは入れ替え前の粒子のもの。
        }

        /// <summary>粒子数据已经在 GPU 上。为 false 时 store 里的就是最新的。 // The particle data is on the GPU. When false, the store holds the latest. // 粒子データが GPU 上にある。false なら store が最新。</summary>
        internal bool HasState => _positions != null && !_needFullReupload;

        /// <summary>
        /// 为快照读出粒子现在的状态。默认发异步请求，主线程不等，几帧后由 <see cref="Liquid2DSnapshotCapture.TryComplete"/> 收；<paramref name="wait"/> 或设备不支持异步回读时当场读完。WebGPU 不能等，总是异步。
        /// Reads the particles' current state for a snapshot. By default it issues async requests the main thread doesn't wait for, collected a few frames later by <see cref="Liquid2DSnapshotCapture.TryComplete"/>; with <paramref name="wait"/>, or on devices without async readback, it reads everything right here. WebGPU can't wait and is always asynchronous.
        /// スナップショット用に粒子の現在の状態を読み出す。既定では非同期で要求し、数フレーム後に <see cref="Liquid2DSnapshotCapture.TryComplete"/> が受け取る。<paramref name="wait"/> または非対応の端末ではその場で読む。WebGPU は常に非同期。
        /// </summary>
        internal void ReadState(Liquid2DSnapshotCapture capture, int highWater, bool wait)
        {
            int n = Mathf.Min(highWater, _capacity); // 超出的 slot 都是还没上传的新粒子。 // Slots beyond are all new particles not uploaded yet. // 超えた slot はすべて未アップロードの新粒子。
            if (_noSyncReadback || !wait && SystemInfo.supportsAsyncGPUReadback)
            {
                capture.WaitFor(AsyncGPUReadback.Request(_positions, n * 8, 0), AsyncGPUReadback.Request(_velocities, n * 8, 0),
                    AsyncGPUReadback.Request(_colors, n * 16, 0), AsyncGPUReadback.Request(_renderScalars, n * 12, 0));
                return;
            }
            EnsureArray(ref _pos, n); EnsureArray(ref _vel, n); EnsureArray(ref _col, n); EnsureArray(ref _rsA, n);
            _positions.GetData(_pos, 0, 0, n); _velocities.GetData(_vel, 0, 0, n); _colors.GetData(_col, 0, 0, n); _renderScalars.GetData(_rsA, 0, 0, n);
            capture.SetPositions(_pos); capture.SetVelocities(_vel); capture.SetColors(_col); capture.SetRenderScalars(_rsA);
        }

        // 上传 slot [lo,hi) 的静态属性。 // Upload static attributes of slots [lo,hi). // slot [lo,hi) の静的属性をアップロード。
        private void UploadStaticAttributes(Liquid2DParticleStore store, int lo, int hi)
        {
            int n = hi - lo;
            if (n <= 0) return;
            _radii.SetData(store.radii, lo, lo, n);
            _invMass.SetData(store.invMass, lo, lo, n);
            _typeId.SetData(store.typeId, lo, lo, n);
            _groupId.SetData(store.groupId, lo, lo, n);
        }

        // 把脚本对已有粒子的改动写进常驻缓冲。值现在才从 store 取：一步里改几次都是最后一次的值。
        // Write script edits to existing particles into the resident buffers. Values are read from the store only now, so several changes in one step yield the last one.
        // スクリプトによる既存粒子の変更を常駐バッファへ書込み。値はこの時点で store から読むため最後の値になる。
        private void DispatchEdits(Liquid2DPendingEdits edits, Liquid2DParticleStore store)
        {
            int n = edits?.Slots.Count ?? 0;
            if (n == 0) return;
            EnsureArray(ref _editsA, n);
            for (int m = 0; m < n; m++) _editsA[m] = edits.ToGpu(edits.Slots[m], store);
            Ensure(ref _edits, n, 40);
            _edits.SetData(_editsA, 0, 0, n);
            _cs.SetBuffer(_kApplyEdits, _editsId, _edits);
            _cs.SetBuffer(_kApplyEdits, _positions1, _positions); _cs.SetBuffer(_kApplyEdits, _velocities1, _velocities);
            _cs.SetBuffer(_kApplyEdits, _colors1, _colors); _cs.SetBuffer(_kApplyEdits, _next, _colorsNext);
            _cs.SetInt(_numUploads, n);
            _cs.Dispatch(_kApplyEdits, Groups(n), 1, 1);
            edits.Clear(); // 派发完就清：这一步后面若抛异常，下一步也不会把速度增量再加一遍。 // Cleared right away: if this step throws later on, the next one won't add the velocity increments again. // 直後にクリア。このステップで後から例外が出ても、次のステップで増分を二重に加えない。
        }

        private void BindSpawn()
        {
            _cs.SetBuffer(_kSpawn, _uploadSlots, _upSlots); _cs.SetBuffer(_kSpawn, _uploadPos, _upPos);
            _cs.SetBuffer(_kSpawn, _uploadVel, _upVel); _cs.SetBuffer(_kSpawn, _uploadColor, _upColor);
            _cs.SetBuffer(_kSpawn, _positions1, _positions); _cs.SetBuffer(_kSpawn, _predicted1, _predicted);
            _cs.SetBuffer(_kSpawn, _velocities1, _velocities); _cs.SetBuffer(_kSpawn, _colors1, _colors);
            _cs.SetBuffer(_kSpawn, _next, _colorsNext); _cs.SetBuffer(_kSpawn, _lastMixTime, _lastMix);
            _cs.SetBuffer(_kSpawn, _densities1, _densities);
            _cs.SetBuffer(_kSpawn, _renderScalars1, _renderScalars); // ScatterSpawn 增量生成时置哨兵 float3(-1,-1,0)（密度/速度快照 + 泡沫累加器起点）。 // ScatterSpawn sets sentinel float3(-1,-1,0) on incremental spawn. // 初期化。
        }

        private void EnsureCountBuffers(int count)
        {
            Ensure(ref _active, count, 4); Ensure(ref _bucketOf, count, 8); Ensure(ref _killFlags, count, 4);
            Ensure(ref _sortedSlots, count, 4); Ensure(ref _sortedPositions, count, 8); Ensure(ref _sortedDensities, count, 16); Ensure(ref _sortedVelocities, count, 8);
        }
        private void EnsureDeadZoneBuffers(int numDeadZones, int numDeadZonePoints)
        {
            Ensure(ref _deadZones, numDeadZones, 48); Ensure(ref _deadZonePoints, numDeadZonePoints, 8);
        }
        private void EnsureTableBuffers(int tableSize)
        {
            Ensure(ref _counts, tableSize + 1, 4); Ensure(ref _cellStart, tableSize + 1, 4);
            Ensure(ref _blockSums, BlockCount(tableSize), 4);
        }
        private void EnsureAuxBuffers(int numTypes, int numColliders, int numPoints, int numBodies, int numForceFields)
        {
            Ensure(ref _materials, numTypes, 36); Ensure(ref _mixDatas, numTypes, 20);
            Ensure(ref _renderGradientKBuf, numTypes, 4);
            Ensure(ref _renderDynamicFoamParamsBuf, numTypes, 40); // DynamicFoamParams：8 float + 2 int = 40 bytes（与 Liquid2DDynamicFoamParams / compute struct 对齐）。 // 10×4 = 40 bytes. // 40 バイト。
            Ensure(ref _renderPersistenceLutBuf, numTypes * Liquid2DParticleRenderSettings.PersistenceCurveLutSize, 4); // 持久度曲线 LUT：numTypes×LutSize 个 float。 // per-type persistence-curve LUT floats. // 持続度カーブ LUT。
            Ensure(ref _colliders, Mathf.Max(1, numColliders), 108); Ensure(ref _points, Mathf.Max(1, numPoints), 8);
            Ensure(ref _bodyAccum, numBodies * _accumStride, 4);
            Ensure(ref _forceFields, Mathf.Max(1, numForceFields), 44);
        }
        private void EnsureUploadBuffers(int n)
        {
            Ensure(ref _upSlots, n, 4); Ensure(ref _upPos, n, 8); Ensure(ref _upVel, n, 8); Ensure(ref _upColor, n, 16);
        }

        private void UploadActiveIndices(in Liquid2DSolveContext ctx, int count)
        {
            _active.SetData(ctx.ActiveIndices, 0, 0, count); // 直接从 NativeArray 上传，免逐个拷贝。 // Upload straight from the NativeArray, no element-wise copy. // NativeArray から直接。
        }

        private void UploadAux(in Liquid2DSolveContext ctx, int numTypes, int numColliders, int numPoints, int numForceFields)
        {
            if (ctx.Materials is { IsCreated: true, Length: > 0 })
                _materials.SetData(ctx.Materials, 0, 0, ctx.Materials.Length);

            // 按类型的渲染平滑 EMA 系数（CopyColor 用）。 // Per-type render-smoothing EMA factors (used by CopyColor). // 型ごとの平滑係数。
            if (ctx.RenderGradientK is { IsCreated: true, Length: > 0 } && _renderGradientKBuf != null)
                _renderGradientKBuf.SetData(ctx.RenderGradientK, 0, 0, Mathf.Min(ctx.RenderGradientK.Length, _renderGradientKBuf.count));

            // 按类型的动态泡沫累加器参数（CopyColor 用）。 // Per-type dynamic-foam accumulator params (used by CopyColor). // 型ごとの動的泡累加器パラメータ。
            if (ctx.RenderDynamicFoamParams is { IsCreated: true, Length: > 0 } && _renderDynamicFoamParamsBuf != null)
                _renderDynamicFoamParamsBuf.SetData(ctx.RenderDynamicFoamParams, 0, 0, Mathf.Min(ctx.RenderDynamicFoamParams.Length, _renderDynamicFoamParamsBuf.count));

            // 按类型展开的持久度曲线 LUT（CopyColor 用）。 // Per-type persistence-curve LUT (used by CopyColor). // 型ごとの持続度カーブ LUT。
            if (ctx.RenderPersistenceLut is { IsCreated: true, Length: > 0 } && _renderPersistenceLutBuf != null)
                _renderPersistenceLutBuf.SetData(ctx.RenderPersistenceLut, 0, 0, Mathf.Min(ctx.RenderPersistenceLut.Length, _renderPersistenceLutBuf.count));

            EnsureArray(ref _mixA, numTypes);
            int mixN = ctx.MixData.IsCreated ? ctx.MixData.Length : 0;
            for (int i = 0; i < numTypes; i++) _mixA[i] = Liquid2DGpuMixData.From(i < mixN ? ctx.MixData[i] : Liquid2DMixData.Disabled);
            _mixDatas.SetData(_mixA, 0, 0, numTypes);

            if (numColliders > 0)
            {
                EnsureArray(ref _colA, numColliders);
                for (int i = 0; i < numColliders; i++) _colA[i] = Liquid2DGpuCollider.From(ctx.Colliders.Colliders[i]);
                _colliders.SetData(_colA, 0, 0, numColliders);
                _points.SetData(ctx.Colliders.Points, 0, 0, numPoints); // 直接从 NativeArray 上传，免逐个拷贝。 // Upload straight from the NativeArray, no element-wise copy. // NativeArray から直接。
            }

            if (numForceFields > 0)
            {
                EnsureArray(ref _ffA, numForceFields);
                for (int i = 0; i < numForceFields; i++) _ffA[i] = Liquid2DGpuForceField.From(ctx.ForceFields.Fields[i]);
                _forceFields.SetData(_ffA, 0, 0, numForceFields);
            }
        }

        private void UploadDeadZones(in Liquid2DSolveContext ctx, int numDeadZones, int numDeadZonePoints)
        {
            if (numDeadZones > 0)
            {
                EnsureArray(ref _dzA, numDeadZones);
                for (int i = 0; i < numDeadZones; i++) _dzA[i] = Liquid2DGpuDeadZone.From(ctx.DeadZones.Zones[i]);
                _deadZones.SetData(_dzA, 0, 0, numDeadZones);
            }

            EnsureArray(ref _dzPointsA, numDeadZonePoints);
            int pN = numDeadZones > 0 && ctx.DeadZones.Points.IsCreated ? ctx.DeadZones.Points.Length : 0;
            for (int i = 0; i < numDeadZonePoints; i++) _dzPointsA[i] = i < pN ? ctx.DeadZones.Points[i] : float2.zero;
            _deadZonePoints.SetData(_dzPointsA, 0, 0, numDeadZonePoints);
        }

        private void UploadSensors(in Liquid2DSolveContext ctx, int numSensors, int pointStart)
        {
            EnsureArray(ref _sensorsA, numSensors);
            for (int i = 0; i < numSensors; i++) _sensorsA[i] = Liquid2DGpuSensor.From(ctx.Sensors.Sensors[i], pointStart);
            _sensors.SetData(_sensorsA, 0, 0, numSensors);
            _deadZonePoints.SetData(ctx.Sensors.Points, 0, pointStart, ctx.Sensors.Points.Length);
        }

        private void BindAll()
        {
            Bind("Positions", _positions); Bind("Predicted", _predicted); Bind("Velocities", _velocities);
            Bind("Densities", _densities);
            Bind("RenderScalars", _renderScalars); Bind("RenderGradientK", _renderGradientKBuf);
            Bind("RenderDynamicFoamParams", _renderDynamicFoamParamsBuf); Bind("RenderPersistenceLut", _renderPersistenceLutBuf); Bind("Colors", _colors);
            Bind("ColorsNext", _colorsNext); Bind("LastMixTime", _lastMix); Bind("Radii", _radii);
            Bind("InvMass", _invMass); Bind("TypeId", _typeId); Bind("GroupId", _groupId);
            Bind("ActiveIndices", _active); Bind("Materials", _materials); Bind("MixDatas", _mixDatas);
            Bind("Colliders", _colliders); Bind("ColliderPoints", _points);
            Bind("BodyAccum", _bodyAccum);
            Bind("ForceFields", _forceFields);
            Bind("DeadZones", _deadZones); Bind("DeadZonePoints", _deadZonePoints); Bind("KillFlags", _killFlags);
            Bind("Sensors", _sensors); Bind("SensorData", _sensorData);
            Bind("BucketOf", _bucketOf); Bind("Counts", _counts); Bind("BlockSums", _blockSums);
            Bind("CellStart", _cellStart); Bind("SortedSlots", _sortedSlots); Bind("SortedPositions", _sortedPositions);
            Bind("SortedDensities", _sortedDensities); Bind("SortedVelocities", _sortedVelocities);
        }

        private void Bind(string name, ComputeBuffer buf)
        {
            if (buf == null) return;
            for (int i = 0; i < _allKernels.Length; i++) _cs.SetBuffer(_allKernels[i], name, buf);
        }

        private void SetConstants(in SolverParams p, int count, int tableSize, int numColliders, int numBodies, int numForceFields)
        {
            _cs.SetInt(_numParticles, count);
            _cs.SetInt(_persistenceLutSize, Liquid2DParticleRenderSettings.PersistenceCurveLutSize);
            _cs.SetInt(_tableSize, tableSize);
            _cs.SetInt(_numBlocksId, BlockCount(tableSize));
            _cs.SetFloat(_rowScale, tableSize / 4294967296f);
            _cs.SetFloat(_maxRadiusId, _maxRadius);
            _cs.SetInt(_numColliders, numColliders);
            _cs.SetInt(_numBodies, numBodies);
            _cs.SetInt(_numForceFields, numForceFields);
            _cs.SetFloat(_h, p.H);
            float cellSize = math.max(1e-4f, p.H) / _cellsPerRadius;
            _cs.SetFloat(_cellSize, cellSize);
            _cs.SetFloat(_invCellSize, 1f / cellSize);
            _cs.SetFloat(_targetDensity, p.TargetDensity);
            _cs.SetFloat(_pressureMultiplier, p.PressureMultiplier);
            _cs.SetFloat(_nearPressureMultiplier, p.NearPressureMultiplier);
            _cs.SetFloat(_viscosityStrength, p.ViscosityStrength);
            _cs.SetFloat(_collisionDamping, p.CollisionDamping);
            _cs.SetFloat(_maxSpeed, p.MaxSpeed);
            _cs.SetFloat(_predictionFactor, p.PredictionFactor);
            _cs.SetVector(_gravity, new Vector4(p.Gravity.x, p.Gravity.y, 0f, 0f));
            _cs.SetFloat(_impulseScale, ImpulseScale);
            _volumeScaleValue = 2048f / math.max(1e-8f, p.H * p.H);
            _cs.SetFloat(_volumeScale, _volumeScaleValue);
        }

        // 回读合并的接触累积缓冲（每体 _accumStride 个 int 通道），按通道去定点化后分发到 velSum/contact/buoyancy。异步时用的是最近一份已完成的结果（见 CollectReadbacks）。
        // Reads back the merged accumulation buffer (_accumStride int channels per body), de-fixed-point and split into velSum/contact/buoyancy. In async mode it applies the newest completed result (see CollectReadbacks).
        // 統合累積バッファを回読し、通道ごとに分配。非同期時は最新の完了結果を使う。
        private void ReadbackImpulse(in Liquid2DSolveContext ctx, in SolverParams p, float dt)
        {
            int numBodies = ctx.DynamicBodyCount, n = numBodies * _accumStride;
            float2 up = math.normalizesafe(-p.Gravity);
            if (_asyncReadback)
            {
                CollectBodyPoses(ctx);
                var bodies = _bodyListPool.Count > 0 ? _bodyListPool.Pop() : new List<(ILiquid2DForceReceiver Receiver, float2 Center)>();
                for (int b = 0; b < numBodies; b++) bodies.Add((ctx.DynamicReceivers[b], _bodyPoses[b].Center));
                _impulseReqs.Enqueue(new ImpulseReadback
                {
                    Request = AsyncGPUReadback.Request(_bodyAccum, n * sizeof(int), 0), Frame = Time.frameCount, Step = _stepId, Bodies = bodies, VolumeScale = _volumeScaleValue,
                });
            }
            else
            {
                EnsureArray(ref _accumA, n);
                _bodyAccum.GetData(_accumA, 0, 0, n);
                _accumVolumeScale = _volumeScaleValue;
            }

            var velSumOut = ctx.ColliderVelSum;
            var contactOut = ctx.ColliderContact;
            var buoyOut = ctx.ColliderBuoyancy;
            for (int b = 0; b < numBodies; b++)
            {
                int row = _asyncReadback ? AccumRow(ctx.DynamicReceivers[b], b) : b;
                if (row < 0) continue; // 还没有这个刚体的结果。 // No result for this body yet. // この剛体の結果はまだ無い。
                int ab = row * _accumStride;
                // 入射流体速度之和（相对速度阻力用）。 // Sum of incoming fluid velocities (relative-velocity drag). // 入射流速の和。
                if (velSumOut.IsCreated && b < velSumOut.Length)
                    velSumOut[b] += new float2(_accumA[ab + _accumVelX] / ImpulseScale, _accumA[ab + _accumVelY] / ImpulseScale);
                // 全向接触：xy=接触位置之和，z=接触数，w=接触流体密度之和。 // All-direction contact: xy=sum pos, z=count, w=sum fluid density. // 全方向接触。
                if (contactOut.IsCreated && b < contactOut.Length)
                    contactOut[b] += new float4(_accumA[ab + _accumCentX] / ImpulseScale, _accumA[ab + _accumCentY] / ImpulseScale,
                        _accumA[ab + _accumContact], _accumA[ab + _accumDensity] / ImpulseScale);
                // 浮力 + 壳层覆盖：x=浮力接触数，y=浮力接触流体密度之和，z=浮力排开体积之和（Σ4r²，内部覆盖），w=壳层覆盖体积之和（Σ4r²，drag/阻尼缩放用）。
                // Buoyancy + shell coverage: x=count, y=sum density, z=Σ4r² (interior, buoyancy), w=Σ4r² (shell, drag/damping scale).
                // 浮力 + 殻層被覆：x=接触数、y=密度和、z=内部排除体積、w=殻層被覆体積。
                if (buoyOut.IsCreated && b < buoyOut.Length)
                    buoyOut[b] += new float4(_accumA[ab + _accumBuoyN], _accumA[ab + _accumBuoyDensity] / ImpulseScale,
                        _accumA[ab + _accumBuoyVolume] / _accumVolumeScale, _accumA[ab + _accumShellVolume] / _accumVolumeScale);
                if (_asyncReadback)
                    _bodyPoses[b].BuoyancyScale = CatchUp(_bodyPoses[b], _accumBodies[row].Center, (_stepId - _accumStep) * dt, up, p.TargetDensity, _accumA[ab + _accumContact], _accumA[ab + _accumBuoyN]);
            }
        }

        /// <summary>
        /// 这一步算出的浮力要乘的倍数：异步时把几步之前的结果修正到现在，同步时恒为 1。
        /// Factor for the buoyancy of this step: brings results from a few steps ago up to now in async mode; always 1 when synchronous.
        /// このステップの浮力に掛ける倍率。非同期時は数ステップ前の結果を現在に合わせる。同期時は常に 1。
        /// </summary>
        internal float BuoyancyScale(int body) => _asyncReadback && body < _bodyPoses.Length ? _bodyPoses[body].BuoyancyScale : 1f;

        // 结果是 age 秒之前的。直接用的话，浮力像一根反应迟钝的弹簧，每弹一次都让物体多得一点能量，轻的浮体会越弹越高。
        // 浸没深度 = 粒子数 ÷ 静止密度 ÷ 碰到水的宽度，按物体这期间升降了多少推算到现在。上升时再按现在的速度多减一些，当作阻尼：只推算位移不够稳，入水的头几步还没有结果，粒子又是一排一排地进出（所以越浅坡度越大）。系数 3 是实测定的。
        // 几种情况不推算：下沉超过自身高度（当作瞬移）；下沉时碰到水的宽度不到物体的一半（空中擦到几颗水滴）；Push 物体四周都是水（升降不改变浮力，而它只数得到贴着自己的一圈粒子，看不出有多深）。Submerge 物体不能这样豁免，否则从高处扎进水里又会弹起来。
        // The result is age seconds old. Used as it is, buoyancy acts like a spring that reacts late: every bounce adds a little energy, and light floating bodies bounce higher and higher.
        // Submerged depth = particles / rest density / wetted width, extrapolated to now by how far the body has risen or sunk since. While rising, its current speed takes off some more, as damping: the displacement alone is not stable, as the first steps after entering the water have no result yet and particles come and go a whole row at a time (hence the steeper slope when shallow). The 3 is tuned by measurement.
        // Not extrapolated: a body that sank by more than its own height (a teleport); a sinking body with less than half its width wet (a few droplets brushed in the air); a Push body with water all around it (moving doesn't change its buoyancy, and it only counts the ring of particles touching it, so the depth is unknown). Submerge bodies get no such exemption, or they bounce again after diving in from high up.
        // 結果は age 秒前のもの。そのまま使うと浮力が遅れて効くばねになり、軽い浮体が弾み続ける。その間の上下移動から浸水の深さを現在まで外挿し、上昇中は現在の速度による減衰も加える。
        private static float CatchUp(in BodyPose body, float2 centerThen, float age, float2 up, float restDensity, float contacts, float count)
        {
            float2 size = body.Size;
            float height = math.dot(size, math.abs(up)), full = math.dot(size, math.abs(up.yx)), rise = math.dot(body.Center - centerThen, up);
            if (count <= 0f || rise < -height) return 1f;
            float spacing = 1f / math.sqrt(math.max(1e-4f, restDensity)), width = math.min(full, count * spacing), depth = count * spacing * spacing / width;
            if (!body.Submerge && contacts * spacing > 1.7f * math.csum(size)) return 1f; // 1.7 × (宽 + 高) 是周长的 85%。 // 1.7 × (width + height) is 85% of the perimeter. // 周長の 85%。
            rise += 3f * age * math.max(0f, math.dot(body.VelocitySum, up) / body.Colliders);
            if (rise > 0f) return math.max(0f, 1f - (1f + spacing / depth) * rise / depth);
            return width < 0.5f * full ? 1f : 1f - rise / depth;
        }

        private void CollectBodyPoses(in Liquid2DSolveContext ctx)
        {
            EnsureArray(ref _bodyPoses, ctx.DynamicBodyCount);
            for (int b = 0; b < ctx.DynamicBodyCount; b++) _bodyPoses[b] = new BodyPose { Lower = float.MaxValue, Upper = float.MinValue, BuoyancyScale = 1f };
            for (int i = 0; i < ctx.Colliders.Count; i++)
            {
                var c = ctx.Colliders.Colliders[i];
                if (c.BodyIndex < 0) continue;
                Liquid2DColliderMath.ComputeBounds(c, ctx.Colliders.Points, out float2 lower, out float2 upper);
                ref var body = ref _bodyPoses[c.BodyIndex];
                body.Lower = math.min(body.Lower, lower);
                body.Upper = math.max(body.Upper, upper);
                body.SizeSum += math.max(0f, upper - lower); // 没有顶点的形状，下界大于上界。 // A shape without points has lower > upper. // 頂点のない形状は下限 > 上限。
                body.VelocitySum += c.Velocity;
                body.Colliders++;
                body.Submerge |= c.ColliderMode != 0;
            }
        }

        // 某个刚体在 _accumA 里的行号，没有则 -1。刚体没增删时序号不变，先看原位。 // Row of a body in _accumA, -1 if none. The index is unchanged unless bodies come and go, so check it first. // _accumA での剛体の行番号。
        private int AccumRow(ILiquid2DForceReceiver body, int index)
        {
            if (_accumBodies == null) return -1;
            if (index < _accumBodies.Count && ReferenceEquals(_accumBodies[index].Receiver, body)) return index;
            for (int i = 0; i < _accumBodies.Count; i++) if (ReferenceEquals(_accumBodies[i].Receiver, body)) return i;
            return -1;
        }

        // 回读销毁标记到 ctx.killFlags（按 k 索引，1=该活动粒子待回收）；异步时只发请求，由 CollectReadbacks 取结果。
        // Read kill flags back into ctx.killFlags (indexed by k); in async mode only issue the request, CollectReadbacks picks up the result.
        // 破棄フラグを回読。非同期時は要求のみ発行し、結果は CollectReadbacks で受け取る。
        private void ReadbackKillFlags(in Liquid2DSolveContext ctx, int count)
        {
            if (_asyncReadback) { _killReqs.Enqueue((AsyncGPUReadback.Request(_killFlags, count * sizeof(int), 0), Time.frameCount, _stepId)); return; }
            var flagsOut = ctx.KillFlags;
            if (!flagsOut.IsCreated) return;
            EnsureArray(ref _killA, count);
            _killFlags.GetData(_killA, 0, 0, count);
            for (int k = 0; k < count && k < flagsOut.Length; k++)
                flagsOut[k] = (byte)(_killA[k] != 0 ? 1 : 0);
        }

        // 传感器计数，并请求异步回读。不支持异步回读的设备只好当场等结果，由 Liquid2DSimulation 在这一步末尾交出去。
        // Counts for the sensors and requests an asynchronous readback. Devices without async readback have to wait for the result here; Liquid2DSimulation then delivers it at the end of the step.
        // センサーを集計し非同期回読を要求。非対応の端末ではここで結果を待ち、ステップの最後に Liquid2DSimulation が渡す。
        private void CountSensors(in Liquid2DSolveContext ctx, int numSensors, int gP)
        {
            int length = ctx.Sensors.Results.Length;
            _cs.SetInt(_numSensors, numSensors);
            _cs.SetInt(_sensorStride, length / numSensors);
            _cs.Dispatch(_kClearSensors, Groups(length), 1, 1);
            _cs.Dispatch(_kCountSensors, gP, 1, 1);
            if (_noSyncReadback || SystemInfo.supportsAsyncGPUReadback)
            {
                var tickets = _ticketListPool.Count > 0 ? _ticketListPool.Pop() : new List<Liquid2DSensorTicket>();
                tickets.AddRange(ctx.SensorTickets);
                ctx.SensorTickets.Clear();
                _sensorReqs.Enqueue((AsyncGPUReadback.Request(_sensorData, length * sizeof(uint), 0), tickets));
                return;
            }
            EnsureArray(ref _sensorDataA, length);
            _sensorData.GetData(_sensorDataA, 0, 0, length);
            Unity.Collections.NativeArray<uint>.Copy(_sensorDataA, ctx.Sensors.Results, length);
        }

        /// <summary>把已经到了的传感器结果交出去。每帧都要调用，而且要放在最后：它会触发用户的事件。 // Delivers the sensor results that have arrived. Call every frame, and last: it raises user events. // 届いたセンサー結果を渡す。毎フレーム、最後に呼ぶこと（ユーザーのイベントが発生するため）。</summary>
        internal void DeliverSensorResults()
        {
            // int.MaxValue：不管多晚都不等。 // int.MaxValue: never wait, however late. // int.MaxValue：どれだけ遅れても待たない。
            while (_sensorReqs.Count > 0 && IsReady(_sensorReqs.Peek().Request, int.MaxValue))
            {
                var (request, tickets) = _sensorReqs.Dequeue();
                if (!request.hasError) Liquid2DSensorRegistry.Apply(tickets, request.GetData<uint>());
                tickets.Clear();
                _ticketListPool.Push(tickets);
            }
        }

        /// <summary>
        /// 取回已完成的异步回读：接触累积留给下一次 Step 用，要销毁的 slot 加进 <paramref name="killedSlots"/>。每帧都要调用：结果完成后只保留一帧。
        /// 标记值是 slot+1（见 DeadZoneKill）。只认请求发出时已经存在的粒子：slot 在那之后被回收并重新生成，就是另一个粒子——
        /// 同一个粒子连续几步都会被标记，第一份结果回收它之后，后面几份迟到的结果正好落在复用这个 slot 的新粒子上。
        /// Collects completed async readbacks: contact accumulation is kept for the next Step, slots to destroy are added to
        /// <paramref name="killedSlots"/>. Call every frame: results stay available for one frame only. Values are slot+1 (see
        /// DeadZoneKill). Only particles that existed when the request was issued count: a slot recycled and respawned since holds
        /// a different particle. A particle is flagged several steps in a row, and once the first result frees it, the late ones
        /// would otherwise hit the new particle reusing the slot.
        /// 完了した非同期回読を受け取ります。結果は 1 フレームしか保持されないため毎フレーム呼び出すこと。要求発行後に再生成された slot（別の粒子）は破棄しません。
        /// </summary>
        /// <param name="pendingSpawns">还没上传到 GPU 的新粒子 slot。 // Slots of new particles not uploaded yet. // 未アップロードの新粒子 slot。</param>
        /// <param name="killedSlots">输出：要回收的 slot，可能重复。 // Output: slots to recycle, may repeat. // 出力：回収する slot（重複あり）。</param>
        internal void CollectReadbacks(List<int> pendingSpawns, List<int> killedSlots)
        {
            while (_impulseReqs.Count > 0 && IsReady(_impulseReqs.Peek().Request, _impulseReqs.Peek().Frame))
            {
                var r = _impulseReqs.Dequeue();
                if (r.Request.hasError) { Recycle(r.Bodies); continue; }
                var data = r.Request.GetData<int>();
                EnsureArray(ref _accumA, data.Length);
                Unity.Collections.NativeArray<int>.Copy(data, _accumA, data.Length);
                Recycle(_accumBodies);
                _accumBodies = r.Bodies;
                _accumVolumeScale = r.VolumeScale;
                _accumStep = r.Step;
            }

            if (_killReqs.Count == 0) return;
            MarkSpawnSteps(pendingSpawns, _stepId + 1);
            while (_killReqs.Count > 0 && IsReady(_killReqs.Peek().Request, _killReqs.Peek().Frame))
            {
                var (request, _, step) = _killReqs.Dequeue();
                if (request.hasError) continue;
                foreach (int flag in request.GetData<int>())
                    if (flag > 0 && _slotSpawnStep[flag - 1] <= step) killedSlots.Add(flag - 1);
            }
        }

        // 请求完成了没有。先调 Update()：不调的话，GPU 算完后还要再过一帧才看得到。满 3 帧还没完成（帧率极高，或 GPU 落后太多）才等它，保证结果最多晚 3 帧；WebGPU 不能等。
        // Whether a request is finished. Update() first: without it a finished request shows up one frame later. If it isn't done after 3 frames (extreme frame rates or a badly backed-up GPU), wait for it, so results are never more than 3 frames late; WebGPU cannot wait.
        // 要求が完了したか。先に Update() を呼ばないと GPU 完了後さらに 1 フレーム遅れて見える。3 フレーム経っても未完了なら待ち、遅れを最大 3 フレームに抑える（WebGPU は待てない）。
        internal static bool IsReady(AsyncGPUReadbackRequest request, int issuedFrame)
        {
            if (!request.done && !_noSyncReadback)
            {
                request.Update();
                if (!request.done && Time.frameCount - issuedFrame >= 3) request.WaitForCompletion();
            }
            return request.done;
        }

        // 记下新粒子是哪一步生成的，异步销毁标记据此认出 slot 已被复用。 // Records the spawn step of new particles, so async kill flags can tell a reused slot. // 新粒子の生成ステップを記録（slot 再利用の判定用）。
        private void MarkSpawnSteps(List<int> pendingSpawns, int step)
        {
            if (_slotSpawnStep.Length < _capacity) System.Array.Resize(ref _slotSpawnStep, _capacity);
            if (pendingSpawns == null) return;
            foreach (int slot in pendingSpawns)
                if (slot < _slotSpawnStep.Length) _slotSpawnStep[slot] = step;
        }

        private void Recycle(List<(ILiquid2DForceReceiver Receiver, float2 Center)> bodies)
        {
            if (bodies == null) return;
            bodies.Clear();
            _bodyListPool.Push(bodies);
        }

        private void ClearReadbacks() { DropImpulses(); _killReqs.Clear(); }

        // 没有动态体或粒子排空后，手上的受力结果就作废，否则同一个刚体再出现时会先吃到很久以前的力。 // With no dynamic bodies, or once the fluid has drained, the held forces are void; a body coming back would otherwise first feel forces from long ago. // 動的体が無い、または流体が空になったら保持中の力を破棄（古い力が適用されるのを防ぐ）。
        private void DropImpulses() { _impulseReqs.Clear(); _accumBodies = null; }

        /// <summary>
        /// 供渲染层直读 GPU 缓冲（DrawProcedural）。返回的缓冲在物理 Step 后保持有效。渲染插值生效时，positions 是两步之间的位置。
        /// For the render layer to read GPU buffers directly (DrawProcedural). Buffers stay valid after the physics Step. While render interpolation is in effect, positions lie between two steps.
        /// 描画層が GPU バッファを直読するため。
        /// </summary>
        public bool TryGetRenderBuffers(out ComputeBuffer positions, out ComputeBuffer colors, out ComputeBuffer radii,
            out ComputeBuffer typeIds, out ComputeBuffer activeIndices, out ComputeBuffer velocities,
            out ComputeBuffer renderScalars, out int count)
        {
            positions = _interpolated ? _renderPositions : _positions; colors = _colors; radii = _radii; typeIds = _typeId; activeIndices = _active;
            velocities = _velocities;
            // 渲染读平滑后的标量 float3 (x=密度, y=速度, z=Impact 冲击泡沫累加器 F)，非物理原始 _densities（float2）/ _velocities（float2）。 // render reads the smoothed scalars float3 (x=density, y=speed, z=Impact accumulator F), not the raw physics buffers. // 平滑スカラーを返す。
            renderScalars = _renderScalars;
            count = _lastCount;
            return _valid && _positions != null && _active != null && _lastCount > 0;
        }

        /// <summary>
        /// 每帧把常驻 GPU 缓冲（position/velocity/color/lastMix）全量回读到 CPU store。
        /// 仅供调试/查询（Gizmos、GetPosition/GetVelocity）使用——这是一个同步 GPU→CPU 阻塞点，会严重降低性能。
        /// Full per-frame readback of resident GPU buffers (position/velocity/color/lastMix) into the CPU store.
        /// For debug/query use only (Gizmos, GetPosition/GetVelocity) — a synchronous GPU→CPU stall that severely hurts performance.
        /// 常駐 GPU バッファを毎フレーム CPU store へ全量回読（デバッグ/クエリ用、同期ストールで性能が大幅に低下）。
        /// </summary>
        /// <param name="store">写入目标。 // Destination. // 書込み先。</param>
        public void ReadbackToStore(Liquid2DParticleStore store) => ReadbackToStore(store, null, null);

        /// <summary>同上，但还没上传的数据保留 store 的值。 // Same, but keeps the store's values for data not uploaded yet. // 同上。未アップロードのデータは store の値を残す。</summary>
        /// <param name="store">写入目标。 // Destination. // 書込み先。</param>
        /// <param name="pendingSpawns">还没上传到 GPU 的新粒子 slot：GPU 上是旧数据，保留 store 的值。 // Slots of new particles not uploaded yet: the GPU holds stale data, so the store's values are kept. // 未アップロードの新粒子 slot：store の値を残す。</param>
        /// <param name="edits">还没上传到 GPU 的脚本改动：改过的那几样保留 store 的值，速度的增量由调用方加。 // Script edits not uploaded yet: the store's values are kept for what was changed; the caller adds the velocity increments. // 未アップロードのスクリプトの変更：変更した項目は store の値を残す。速度の増分は呼び出し側が加える。</param>
        internal void ReadbackToStore(Liquid2DParticleStore store, List<int> pendingSpawns, Liquid2DPendingEdits edits)
        {
            if (!_valid || _positions == null || _capacity <= 0 || store == null) return;
            if (_noSyncReadback)
            {
                // WebGPU 没有同步回读：跳过，store 保持旧值（切回 CPU 时粒子退回旧状态，Gizmos/查询拿到旧值）。
                // WebGPU has no sync readback: skip; the store keeps stale values (switching to CPU reverts particles, Gizmos/queries see old data).
                // WebGPU は同期回読不可：スキップ（store は古い値のまま）。
                if (!_readbackToStoreWarned)
                {
                    _readbackToStoreWarned = true;
                    Debug.LogWarning("[SphGpuSolver] WebGPU does not support synchronous GPU readback; skipping GPU→CPU store readback " +
                                     "(runtime CPU/GPU switching, gpuReadbackToStore and debug gizmos see stale particle data).");
                }
                return;
            }
            int cap = Mathf.Min(_capacity, store.Capacity);
            if (cap <= 0) return;
            EnsureArray(ref _pos, cap); EnsureArray(ref _vel, cap); EnsureArray(ref _col, cap); EnsureArray(ref _lastMixA, cap);
            _positions.GetData(_pos, 0, 0, cap);
            _velocities.GetData(_vel, 0, 0, cap);
            _colors.GetData(_col, 0, 0, cap);
            _lastMix.GetData(_lastMixA, 0, 0, cap);
            if (pendingSpawns != null)
                foreach (int slot in pendingSpawns)
                {
                    if (slot >= cap) continue; // 扩容出来的 slot 本来就不会被覆盖。 // Slots beyond the GPU capacity are not overwritten anyway. // GPU 容量外は上書きされない。
                    _pos[slot] = store.positions[slot]; _vel[slot] = store.velocities[slot];
                    _col[slot] = store.colors[slot]; _lastMixA[slot] = store.lastMixTime[slot];
                }
            if (edits != null)
                foreach (int slot in edits.Slots)
                {
                    if (slot >= cap) continue;
                    if (edits.Has(slot, Liquid2DPendingEdits.Position)) _pos[slot] = store.positions[slot];
                    if (edits.Has(slot, Liquid2DPendingEdits.Velocity)) _vel[slot] = store.velocities[slot];
                    if (edits.Has(slot, Liquid2DPendingEdits.Color)) _col[slot] = store.colors[slot];
                }
            for (int slot = 0; slot < cap; slot++)
            {
                store.positions[slot] = _pos[slot];
                store.velocities[slot] = _vel[slot];
                store.colors[slot] = _col[slot];
                store.lastMixTime[slot] = _lastMixA[slot];
            }
        }

        /// <summary>
        /// 从 GPU 切到 CPU 时，把渲染用的平滑密度、速度和泡沫也带回 store，画面才接得上；重置的话，下一步所有粒子都没有泡沫，整片液体会闪一帧。
        /// When switching from GPU to CPU, brings the smoothed render density, speed and foam back into the store too, so the picture carries on; resetting them would leave every particle without foam on the next step, a one-frame flash.
        /// GPU から CPU への切替時に描画用の平滑密度・速度・泡も store へ戻し、描画を連続させる（リセットすると 1 フレーム泡が消えて一瞬色が変わる）。
        /// </summary>
        internal void ReadbackRenderScalars(Liquid2DParticleStore store, List<int> pendingSpawns)
        {
            if (_renderScalars == null) return;
            int cap = Mathf.Min(_capacity, store.Capacity);
            EnsureArray(ref _rsA, cap);
            if (!_noSyncReadback) _renderScalars.GetData(_rsA, 0, 0, cap);
            else for (int s = 0; s < cap; s++) _rsA[s] = _newRenderScalars; // WebGPU 读不回来，只能重新开始。 // Can't be read back on WebGPU: start over. // WebGPU は回読不可のため初期化。
            if (pendingSpawns != null)
                foreach (int slot in pendingSpawns) if (slot < cap) _rsA[slot] = _newRenderScalars; // 还没上传的新粒子，GPU 上是旧值。 // Not uploaded yet: the GPU holds stale values. // 未アップロードのため GPU 上は古い値。
            for (int slot = 0; slot < cap; slot++)
            {
                store.densities[slot] = _rsA[slot].x;
                store.renderSpeeds[slot] = _rsA[slot].y;
                store.renderFoam[slot] = _rsA[slot].z;
            }
        }

        private static int NextPrime(int n)
        {
            if (n <= 2) return 2;
            if ((n & 1) == 0) n++;
            while (!IsPrime(n)) n += 2;
            return n;
        }
        private static bool IsPrime(int n)
        {
            if (n < 2) return false;
            if (n % 2 == 0) return n == 2;
            for (int i = 3; (long)i * i <= n; i += 2) if (n % i == 0) return false;
            return true;
        }

        public void Dispose()
        {
            void R(ComputeBuffer b) => b?.Release();
            R(_positions); R(_predicted); R(_velocities); R(_densities); R(_renderScalars); R(_colors); R(_colorsNext); R(_lastMix);
            R(_radii); R(_invMass); R(_typeId); R(_groupId); R(_previousPositions); R(_renderPositions);
            R(_active); R(_bucketOf); R(_killFlags); R(_counts); R(_cellStart); R(_blockSums);
            R(_sortedSlots); R(_sortedPositions); R(_sortedDensities); R(_sortedVelocities);
            R(_materials); R(_mixDatas); R(_renderGradientKBuf); R(_renderDynamicFoamParamsBuf); R(_renderPersistenceLutBuf); R(_colliders); R(_points); R(_forceFields);
            R(_bodyAccum);
            R(_deadZones); R(_deadZonePoints); R(_sensors); R(_sensorData);
            R(_upSlots); R(_upPos); R(_upVel); R(_upColor); R(_edits);
            if (_boundSolver == this) _boundSolver = null;
            _positions = null; _active = null;
            ClearReadbacks(); _sensorReqs.Clear();
            _capacity = 0; _lastCount = 0; _needFullReupload = false;
        }
    }
}
