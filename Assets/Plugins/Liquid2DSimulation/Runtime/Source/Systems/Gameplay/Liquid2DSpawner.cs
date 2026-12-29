using System;
using UnityEngine;
using System.Collections.Generic;
using Fs.Liquid2D.Utility;
using Fs.Liquid2D.Localization;
using Unity.Mathematics;

namespace Fs.Liquid2D
{
    // 路径移动模式。 // Path movement mode. // パス移動モード。
    public enum Liquid2DMoveMode
    {
        Once,      // 单次，到终点停止。 // Stop at the final waypoint. // 終点で停止。
        Loop,      // 循环，到终点跳回起点。 // Jump back to start on completion. // 終点から起点へジャンプ。
        PingPong   // 来回，到两端时反向。 // Reverse direction at both ends. // 両端で方向反転。
    }

    // 路径点数据。 // Waypoint data. // ウェイポイントデータ。
    [Serializable]
    public class Liquid2DWaypoint
    {
        [LocalizationTooltip(
            "路径点位置（父对象局部坐标，即 localPosition 目标值）。",
            "Waypoint position (parent-local coordinates, the target localPosition value).",
            "ウェイポイント位置（親ローカル座標、localPosition の目標値）。")]
        public Vector2 Position;

        [Min(0), LocalizationTooltip(
            "到达此路径点后的停留时间（秒，0 表示不停留）。",
            "Dwell time after reaching this waypoint in seconds (0 = no dwell).",
            "このウェイポイント到達後の待機時間（秒、0 = 待機なし）。")]
        public float WaitTime;
    }

    /// <summary>
    /// 粒子生成器。持续喷射流体粒子到模拟器中，支持各种参数控制和随机化。
    /// Particle spawner. Continuously spawns fluid particles into the simulation, with various parameter controls and randomization.
    /// 粒子スポーナー。さまざまなパラメーター制御とランダム化を備えたシミュレーションへの流体粒子の継続的なスポーン。
    /// </summary>
    [AddComponentMenu("Liquid 2D/Gameplay/Liquid 2D Spawner")]
    public class Liquid2DSpawner : MonoBehaviour
    {
        [SerializeField, LocalizationTooltip(
             "总开关：关闭后暂停所有粒子喷射，但不改变 IsSpawning 状态，重新开启后立即恢复。",
             "Master toggle: disables all particle spawning when off, without changing IsSpawning state; resumes immediately when re-enabled.",
             "マスタースイッチ：オフにすると IsSpawning 状態を変えずに噴射を一時停止し、オンに戻すと即座に再開します。")]
        private bool spawningEnabled = true;
        
        [Header("Common")]
        [SerializeField, LocalizationTooltip(
            "是否在启动时自动开始喷射", 
            "Whether to automatically start spraying on startup", 
            "起動時に自動的にスプレーを開始するかどうか")]
        private bool startOnAwake = true;
        
        [SerializeField, LocalizationTooltip(
             "初次启动时的延迟时间", 
             "Delay time for the first start", 
             "最初の起動時の遅延時間")]
        private float firstStartDelay = 1f;
        
        [SerializeField, LocalizationTooltip(
             "启动延迟时间（首次启动之后，每次重新 StartSpawn 时应用；首次启动用 First Start Delay）", 
             "Start delay, applied on each StartSpawn after the first start (the first start uses First Start Delay)", 
             "開始遅延時間（2 回目以降の StartSpawn で適用。初回は First Start Delay を使用）")]
        private float startDelay = 0.5f;
        
        [SerializeField, LocalizationTooltip(
             "持续时间（0表示无限持续）", 
             "Duration time (0 means infinite duration)", 
             "持続時間（0は無限持続を意味する）")]
        private float duration;

        [SerializeField, Min(0), LocalizationTooltip(
             "生成数量上限（0 表示无限制）。达到上限后自动停止喷射。",
             "Maximum spawn count (0 means unlimited). Spawning stops automatically when the limit is reached.",
             "生成数量の上限（0 は無制限）。上限に達すると自動的に噴射を停止します。")]
        private int maxSpawnCount;

#if UNITY_EDITOR
        [SerializeField, LocalizationTooltip(
             "已生成粒子总数（只读，运行时显示）", 
             "Total spawned particle count (read-only, displayed at runtime)", 
             "生成済みパーティクル総数（読み取り専用、実行時に表示）")]
        private int spawnedCount;
#endif
        
        [Header("Liquid Particle Settings")]
        [SerializeField, LocalizationTooltip(
             "要喷射的粒子配置列表，每次按权重随机选一项（描述符、权重、寿命）。",
             "Particle configs to spawn from; one is picked by weight per particle (descriptor, weight, lifetime).",
             "噴射するパーティクル設定のリスト。粒子ごとに重みで 1 つ選びます（記述子、重み、寿命）。")]
        private List<Liquid2DParticleConfig> liquidParticles = new List<Liquid2DParticleConfig>();

        [SerializeField, Range(0.01f, 100f), LocalizationTooltip("喷嘴宽度。", "Nozzle width.", "ノズル幅。")]
        private float nozzleWidth = 1f;

        [SerializeField, LocalizationTooltip(
            "流量。每秒喷射的粒子数量。", 
            "Flow rate. Number of particles sprayed per second.", 
            "流量。毎秒噴射されるパーティクル数。")]
        private float flowRate = 200f;

        [SerializeField, LocalizationTooltip("流量调整系数", "Flow rate adjustment factor", "流量調整係数")]
        private float flowRateFactor = 1f;

        [SerializeField, LocalizationTooltip(
             "尺寸随机范围（最小值，最大值），乘在描述符的 Radius 上。两个值相同时就是固定倍数；(0, 0) 当作没设置，按 1 倍。",
             "Size random range (minimum, maximum), a factor on the descriptor's Radius. Two equal values give a fixed factor; (0, 0) counts as not set, i.e. 1.",
             "サイズランダム範囲（最小値、最大値）。記述子の Radius に掛ける倍率です。2 つが同じ値なら固定倍率、(0, 0) は未設定とみなし 1 倍になります。")]
        private Vector2 sizeRandomRange = new Vector2(1f, 1f);

        [SerializeField, LocalizationTooltip("喷射力大小", "Ejection force magnitude", "噴射力の大きさ")]
        private float ejectForce = 60f;
        
        [SerializeField, LocalizationTooltip("喷射力调整系数", "Ejection force adjustment factor", "噴射力調整係数")]
        private float ejectForceFactor = 1f;
        
        [SerializeField, LocalizationTooltip(
             "喷射力随机范围（最小值，最大值），乘在喷射力上。两个值相同时就是固定倍数；(0, 0) 当作没设置，按 1 倍。",
             "Ejection force random range (minimum, maximum), a factor on the ejection force. Two equal values give a fixed factor; (0, 0) counts as not set, i.e. 1.",
             "噴射力ランダム範囲（最小値、最大値）。噴射力に掛ける倍率です。2 つが同じ値なら固定倍率、(0, 0) は未設定とみなし 1 倍になります。")]
        private Vector2 ejectForceRandomRange = new Vector2(0.9f, 1.2f);
        
        [Header("Swing")]
        [SerializeField, LocalizationTooltip(
             "摆动角度范围（最大偏移，单位度）", 
             "Swing angle range (maximum offset, in degrees)", 
             "スイング角度範囲（最大オフセット、度単位）")]
        private float swingAngleRange;

        [SerializeField, LocalizationTooltip(
             "摆动速度（周期/秒）",
             "Swing speed (cycles per second)",
             "スイング速度（サイクル/秒）")]
        private float swingSpeed = 0.2f;

        [SerializeField, LocalizationTooltip(
             "是否启用路径移动。启用后 Spawner 将沿路径点序列移动（与喷射独立）。",
             "Enable path movement. When enabled, the Spawner moves along the waypoint sequence (independent of spawning).",
             "パス移動を有効にします。有効にすると、Spawner はウェイポイント列に沿って移動します（噴射とは独立）。")]
        private bool moveEnabled;

        public bool MoveEnabled => moveEnabled;

        [SerializeField, LocalizationTooltip(
             "是否在启动时自动开始移动。",
             "Whether to automatically start moving on startup.",
             "起動時に自動的に移動を開始するかどうか。")]
        private bool moveOnAwake;

        [SerializeField, LocalizationTooltip(
             "路径移动模式：Once（单次到终点）、Loop（循环）、PingPong（来回往复）。",
             "Path movement mode: Once (stop at end), Loop (jump back to start), PingPong (reverse at ends).",
             "パス移動モード：Once（終点で停止）、Loop（起点へ戻る）、PingPong（往復）。")]
        private Liquid2DMoveMode moveMode = Liquid2DMoveMode.Loop;

        [SerializeField, Min(0.001f), LocalizationTooltip(
             "移动速度（世界单位/秒）。",
             "Movement speed (world units per second).",
             "移動速度（ワールド単位/秒）。")]
        private float moveSpeed = 3f;

        [SerializeField, LocalizationTooltip(
             "路径点列表（父对象局部坐标）。Spawner 按顺序依次移动到各路径点。",
             "Waypoint list (parent-local coordinates). The Spawner moves through them in order.",
             "ウェイポイントリスト（親ローカル座標）。Spawner は順番に各ウェイポイントへ移動します。")]
        private List<Liquid2DWaypoint> waypoints = new List<Liquid2DWaypoint>();

        // 路径点只读访问（供 Editor 用，运行时请勿修改列表结构）。
        // Read-only waypoint access for Editor use; do not modify list structure at runtime.
        // エディタ用の読み取り専用ウェイポイントアクセス。実行時はリスト構造を変更しないでください。
        public System.Collections.Generic.IReadOnlyList<Liquid2DWaypoint> Waypoints => waypoints;

        /// <summary>
        /// 喷射用的粒子配置列表（每次喷射按权重随机选一项），可直接增删改。编辑器工具修改前后请调用 Undo.RecordObject / EditorUtility.SetDirty。
        /// The particle configs to spawn from (one is picked by weight per spawn); edit the list in place. Editor tools should call Undo.RecordObject / EditorUtility.SetDirty around changes.
        /// 噴射に使うパーティクル設定のリスト（噴射ごとに重みで 1 つ選択）。直接編集できます。エディタツールは変更時に Undo.RecordObject / EditorUtility.SetDirty を呼んでください。
        /// </summary>
        public List<Liquid2DParticleConfig> LiquidParticles => liquidParticles;

        public Transform TransformGet
        {
            get
            {
                if (!_transform) _transform = transform;
                return _transform;
            }
        }
        private Transform _transform;

        // 喷口的位置。编辑模式预览时，沿路径移动只记成相对物体的偏移，不动场景里的物体；这时拖动物体，喷口照样跟着走。
        // Where the nozzle is. In an edit-mode preview, path movement is only kept as an offset from the object, which stays where it is in the scene; dragging the object still moves the nozzle along.
        // ノズルの位置。編集モードのプレビューでは、パス移動はオブジェクトからのオフセットとしてのみ記録し、シーン内のオブジェクトは動かさない。その間にオブジェクトをドラッグすると、ノズルも一緒に動く。
        private Vector3 Position
        {
#if UNITY_EDITOR
            get => Application.isPlaying ? TransformGet.position : TransformGet.position + _previewOffset;
            set { if (Application.isPlaying) TransformGet.position = value; else _previewOffset = value - TransformGet.position; }
#else
            get => TransformGet.position;
            set => TransformGet.position = value;
#endif
        }
        
        /// <summary>
        /// 流体粒子父节点。
        /// Parent transform for fluid particles.
        /// 流体パーティクルの親トランスフォーム。
        /// </summary>
        [Obsolete("Particles have no GameObjects, the plugin does not use this transform. It will be removed in a future version.")]
        public Transform ParticleParentTs
        {
            get
            {
                if (!_particleParentTs)
                {
                    _particleParentTs = new GameObject($"{name}_LiquidParticles").transform;
                    _particleParentTs.position = TransformGet.position;
                }
                return _particleParentTs;
            }
        }
        private Transform _particleParentTs;
        
        private float _flowRateUse; // 实际流量。 // Actual flow rate. // 実際の流量。
        private float _flowRateInterval; // 流量间隔时间。 // Flow rate interval time. // 流量間隔時間。
        
        // 实际喷射力，用时现算：在 Start 之前调 SpawnOne 也有初速度。 // Actual ejection force, computed on use so SpawnOne works before Start. // 実際の噴射力（使用時に計算。Start 前の SpawnOne でも有効）。
        private float EjectForceUse => Mathf.Max(0f, ejectForce) * ejectForceFactor;

        private bool _isDelayedStarted; // 是否已延迟启动。 // Whether delayed start has occurred. // 遅延スタートが発生したかどうか。
        private bool _isFirstStart = true; // 是否首次启动。 // Whether it is the first start. // 初回開始かどうか。
        private float _delayTimer; // 延迟计时器。 // Delay timer. // 遅延タイマー。
        private float _flowTimer; // 流量累积计时器。 // Flow rate accumulation timer. // 流量蓄積タイマー。
        private float _durationTimer; // 持续时间计时器。 // Duration timer. // 持続時間タイマー。
        private float _swingTime; // 摆动时间计时器。 // Swing time timer. // スイング時間タイマー。
        private long _skippedSteps; // 上一步看到的 SkippedStepCount。 // SkippedStepCount seen last step. // 前ステップで見た SkippedStepCount。
        private int _spawnedCount; // 已生成粒子总数。 // Total spawned particle count. // 生成済みパーティクル総数。

        private int   _waypointCurrentIndex;  // 当前目标路径点索引。 // Current target waypoint index. // 現在の目標ウェイポイントインデックス。
        private int   _moveDirection = 1;     // PingPong 方向（+1 或 -1）。 // PingPong direction. // PingPong 方向。
        private float _waitTimer;             // 当前路径点等待计时。 // Current waypoint dwell timer. // 現在のウェイポイント待機タイマー。
        private bool  _isMoving;              // 是否正在移动。 // Whether currently moving. // 現在移動中かどうか。
        private bool  _isMoveComplete;        // Once 模式完成标志。 // Once-mode completion flag. // Once モード完了フラグ。

        /// <summary>流量调整系数，用 <see cref="SetFlowRateFactor"/> 修改。 // Flow rate adjustment factor, changed with <see cref="SetFlowRateFactor"/>. // 流量調整係数。変更は <see cref="SetFlowRateFactor"/> で。</summary>
        public float FlowRateFactor => flowRateFactor;
        /// <summary>喷射力调整系数，用 <see cref="SetEjectForceFactor"/> 修改。 // Ejection force adjustment factor, changed with <see cref="SetEjectForceFactor"/>. // 噴射力調整係数。変更は <see cref="SetEjectForceFactor"/> で。</summary>
        public float EjectForceFactor => ejectForceFactor;
        public bool IsSpawning { get; private set; }       // 是否正在喷射中。 // Whether it is currently spawning. // 現在噴射中かどうか。
        public bool IsMoving => _isMoving;                 // 是否正在移动。 // Whether currently moving. // 現在移動中かどうか。
        public int  CurrentWaypointIndex => _waypointCurrentIndex; // 当前目标路径点索引。 // Current target waypoint index. // 現在の目標ウェイポイントインデックス。
        public bool IsMoveComplete => _isMoveComplete;     // Once 模式是否已完成。 // Whether Once-mode movement is complete. // Once モードが完了したかどうか。
        private static bool _isInitForJit; // 是否已为JIT预热。 // Whether JIT has been warmed up. // JITがウォームアップされているかどうか。

        #region 公开方法 Public Methods

        /// <summary>
        /// 开始路径移动。
        /// Start path movement.
        /// パス移動を開始。
        /// </summary>
        public void StartMove()
        {
            if (!moveEnabled) return;
            _isMoving = true;
            _isMoveComplete = false;
            _waypointCurrentIndex = 0;
            _moveDirection = 1;
            _waitTimer = 0f;
        }

        /// <summary>
        /// 停止路径移动。
        /// Stop path movement.
        /// パス移動を停止。
        /// </summary>
        public void StopMove()
        {
            _isMoving = false;
        }

        /// <summary>
        /// 开始喷射流体粒子。
        /// Start spawning fluid particles.
        /// 流体粒子の噴射を開始。
        /// </summary>
        /// <param name="resetDelayStart">重置启动延迟计时器。假设设置了有效的启动延迟，那么在开始喷射前会有一段延迟时间。// reset start delay timer. Assuming a valid start delay is set, there will be a delay before spawning starts. // 開始遅延タイマーをリセット。 有効な開始遅延が設定されていると仮定すると、噴射が開始される前に遅延があります。</param>
        /// <param name="resetDuration">重置持续时间计时器。假设设置了有效的持续时间，那么在运行一段时间后会停止喷射。// reset duration timer. Assuming a valid duration is set, spawning will stop after running for a period of time. // 持続時間タイマーをリセット。 有効な持続時間が設定されていると仮定すると、一定期間実行した後に噴射が停止します。</param>
        /// <param name="resetSpawnCount">重置已生成粒子计数器。// Reset the spawned particle counter. // 生成済みパーティクルカウンターをリセット。</param>
        public void StartSpawn(bool resetDelayStart = true, bool resetDuration = true, bool resetSpawnCount = false)
        {
            if (IsSpawning) return;
            IsSpawning = true;
            
            // 重置计时器。 // Reset timers. // タイマーをリセット。
            if (resetDelayStart) ResetDelayStart(); 

            // 重置持续时间计时器。 // Reset duration timer. // 持続時間タイマーをリセット。
            if (resetDuration) ResetDuration();

            // 重置生成计数器。 // Reset spawn counter. // 生成カウンターをリセット。
            if (resetSpawnCount) ResetSpawnCount();
        }
        
        /// <summary>
        /// 马上开始喷射，跳过启动延迟，从下一个物理步起按流量出粒子。正在等启动延迟时也立刻开始；已经在喷时什么都不做。
        /// Start spawning right away, skipping the start delay: the flow begins with the next physics step. Also cuts short a start delay that is still running; does nothing when already spawning.
        /// 開始遅延を飛ばしてすぐに噴射を開始します。次の物理ステップから流量どおりに粒子が出ます。開始遅延の待機中でもすぐに始まり、すでに噴射中なら何もしません。
        /// </summary>
        public void StartSpawnImmediately()
        {
            if (IsSpawning && _isDelayedStarted) return;
            StartSpawn();
            _isDelayedStarted = true;
            _isFirstStart = false;
            _delayTimer = 0f;
        }

        /// <summary>
        /// 停止喷射流体粒子。
        /// Stop spawning fluid particles.
        /// 流体粒子の噴射を停止。
        /// </summary>
        public void StopSpawn()
        {
            if (!IsSpawning) return;
            IsSpawning = false;
        }

        /// <summary>
        /// 设置流量。
        /// Set flow rate.
        /// 流量を設定します。
        /// </summary>
        /// <param name="aFlowRate"></param>
        public void SetFlowRate(float aFlowRate)
        {
            if (aFlowRate <= 0f)
            {
                flowRate = 0f;
                _flowRateUse = 0f;
                return;
            }

            flowRate = aFlowRate;
            _flowRateUse = flowRate * flowRateFactor;
            UpdateFlowInterval();
        }
        
        /// <summary>
        /// 设置流量调整系数。
        /// Set flow rate adjustment factor.
        /// 流量調整係数を設定します。
        /// </summary>
        /// <param name="aFlowRateFactor"></param>
        public void SetFlowRateFactor(float aFlowRateFactor)
        {
            if (aFlowRateFactor <= 0f)
            {
                this.flowRateFactor = 0f;
                _flowRateUse = 0f;
                return;
            }            
            
            flowRateFactor = aFlowRateFactor;
            _flowRateUse = flowRate * this.flowRateFactor;
            UpdateFlowInterval();
        }
        
        // 流量变了，已经攒的时间按新旧间隔的比例折算。否则从很小的流量突然变大时，攒的时间一步全兑现，喷口挤出一大团。
        // Rescale the accumulated time to the new interval. Otherwise a jump from a very low flow cashes it all in at once and a clump bursts out of the nozzle.
        // 流量が変わったら、溜まった時間を新しい間隔に合わせて換算します。そうしないと、ごく小さい流量から急に増えたときに一度に噴き出し、噴射口に粒子の塊ができます。
        private void UpdateFlowInterval()
        {
            float interval = 1f / _flowRateUse;
            // 0、NaN 和小到一百万秒也喷不出一个粒子的流量都当作不喷：间隔太大时，下面折算出来的时间会溢出，流量恢复后要么一下喷出一大团，要么不再出粒子。 // Treat 0, NaN and flows below one particle per million seconds as no flow: with an interval that large the rescaling below overflows, and once the flow is back a clump bursts out or spawning never recovers. // 0、NaN、百万秒に 1 粒子未満の流量は噴射なしとして扱います。間隔が大きすぎると下の換算がオーバーフローし、流量が戻ったときに塊で噴き出すか、粒子が出なくなります。
            if (!(interval >= 0f && interval < 1e6f))
            {
                _flowRateUse = 0f;
                return;
            }
            if (_flowRateInterval > 0f) _flowTimer *= interval / _flowRateInterval;
            _flowRateInterval = interval;
        }

        /// <summary>
        /// 设置喷射力。
        /// Set ejection force.
        /// 噴射力を設定します。
        /// </summary>
        /// <param name="aEjectForce"></param>
        public void SetEjectForce(float aEjectForce)
        {
            ejectForce = Mathf.Max(0f, aEjectForce);
        }
        
        /// <summary>
        /// 设置喷射力调整系数。
        /// Set ejection force adjustment factor.
        /// 噴射力調整係数を設定します。
        /// </summary>
        /// <param name="aEjectForceFactor"></param>
        public void SetEjectForceFactor(float aEjectForceFactor)
        {
            ejectForceFactor = Mathf.Max(0f, aEjectForceFactor);
        }

        /// <summary>
        /// 重置启动延迟计时器。
        /// </summary>
        public void ResetDelayStart()
        {
            _isDelayedStarted = false;
            _delayTimer = 0f;
            _flowTimer = 0f;
        }

        /// <summary>
        /// 设置持续时间。
        /// </summary>
        /// <param name="aDuration"></param>
        /// <param name="resetDuration"></param>
        public void SetDuration(float aDuration, bool resetDuration = true)
        {
            duration = aDuration;
            
            if (resetDuration)
                ResetDuration();
        }

        /// <summary>
        /// 重置持续时间计时器。
        /// </summary>
        public void ResetDuration()
        {
            _durationTimer = 0f;
        }

        /// <summary>
        /// 重置已生成粒子计数器。
        /// Reset the spawned particle counter.
        /// 生成済みパーティクルカウンターをリセット。
        /// </summary>
        public void ResetSpawnCount()
        {
            _spawnedCount = 0;
#if UNITY_EDITOR
            spawnedCount = _spawnedCount;
#endif
        }

        /// <summary>
        /// 设置生成数量上限（0 表示无限制）。
        /// Set the maximum spawn count (0 means unlimited).
        /// 生成数量の上限を設定します（0 は無制限）。
        /// </summary>
        /// <param name="aMaxSpawnCount"></param>
        /// <param name="resetCount">同时重置已生成计数器。// Also reset the spawned counter. // 生成済みカウンターも同時にリセット。</param>
        public void SetMaxSpawnCount(int aMaxSpawnCount, bool resetCount = true)
        {
            maxSpawnCount = Mathf.Max(0, aMaxSpawnCount);
            if (resetCount) ResetSpawnCount();
        }
        #endregion
        
        protected virtual void Awake()
        {
            // 预热JIT。一些复杂的类，特别是泛型类，在首次使用时会有较大的性能开销，可能会导致卡顿。
            // Warm up JIT. Some complex classes, especially generic classes, have a large performance overhead when used for the first time, which may cause stuttering.
            // JITをウォームアップします。特にジェネリッククラスなどの複雑なクラスは、初めて使用する際に大きなパフォーマンスオーバーヘッドが発生し、スタッタリングの原因となる可能性があります。
            if (!_isInitForJit)
            {
                _isInitForJit = true;
                // 仅在有配置时预热 JIT，否则空列表会触发 WeightInternal 的「对象列表为空」告警刷屏。 // Warm up only when non-empty, else the empty-list warning spams at startup. // 空リスト警告を回避。
                if (liquidParticles.Count > 0) liquidParticles.RandomWeight();
            }
        }

        protected virtual void Start() => Begin();

        private void Begin()
        {
            // 初始化流量。 // Initialize the flow rate. // 流量を初期化します。
            SetFlowRate(flowRate);

            if (startOnAwake)
            {
                StartSpawn();
            }

            // 路径移动自动启动。 // Auto-start path movement. // パス移動の自動開始。
            if (moveEnabled && moveOnAwake)
                StartMove();
        }
        
        protected virtual void FixedUpdate() => Step(Time.fixedDeltaTime);

        internal void Step(float dt)
        {
            // 路径移动独立于喷射总开关，优先处理。
            // Path movement is independent of the spawning master toggle.
            // パス移動は噴射マスタースイッチから独立し、先に処理します。
            if (moveEnabled && _isMoving && !_isMoveComplete
                && waypoints != null && waypoints.Count > 0)
            {
                UpdateMovement(dt);
            }

            // 模拟跳过了这一步（超出 MaxStepsPerFrame）时，喷射和计时也跳过，否则粒子叠在喷口上。模拟的执行顺序靠前，这里读到的是本步的结果。
            // When the simulation skipped this step (over MaxStepsPerFrame), skip spawning and timers too, or particles stack up at the nozzle. The simulation runs earlier, so this is already this step's result.
            // シミュレーションがこのステップをスキップした場合（MaxStepsPerFrame 超過）、噴射とタイマーもスキップします（噴射口に粒子が重なるのを防ぐ）。
            bool stepSkipped = false;
            if (Liquid2DSimulation.HasInstance)
            {
                long skipped = Liquid2DSimulation.Instance.SkippedStepCount;
                stepSkipped = skipped != _skippedSteps;
                _skippedSteps = skipped;
            }

            // 总开关关闭时暂停，不影响内部状态。 // Master toggle off: pause without touching internal state. // マスタースイッチがオフのとき、内部状態を変えずに一時停止。
            if (!spawningEnabled || stepSkipped) return;

            // 未在喷射中。 // Not spawning. // 噴射中ではない。
            if (!IsSpawning) return;

            // 延迟启动。 // Delayed start. // 遅延スタート。
            if (!_isDelayedStarted)
            {
                float currentDelay = _isFirstStart ? firstStartDelay : startDelay;
                if (currentDelay > 0f)
                {
                    _delayTimer += dt;
                    if (_delayTimer >= currentDelay)
                    {
                        _isDelayedStarted = true;
                        _delayTimer = 0f;
                    }
                }
                else
                {
                    _isDelayedStarted = true;
                }
                // 首次延迟走完才算启动过。 // Only a completed first delay counts as the first start. // 初回の遅延が終わって初めて「起動済み」とします。
                if (_isDelayedStarted) _isFirstStart = false;
                return;
            }

            // 持续时间检查。 // Duration check. // 持続時間チェック。
            if (duration > 0f)
            {
                _durationTimer += dt;
                if (_durationTimer >= duration)
                {
                    StopSpawn();
                    return;
                }
            }

            // 摆动。 // Swing. // スイング。
            if (swingAngleRange > 0f && swingSpeed > 0f)
                _swingTime += dt;

            // 喷射粒子。 // Spawn particles. // 粒子を噴射。
            if (_flowRateUse > 0f)
            {
                _flowTimer += dt;
                const int maxSpawnPerStep = 256;
                int spawnCount = 0;
                // 数到超过上限就停：流量极大时间隔小到减了也不变，不限次数会死循环。 // Stop once over the cap: at huge flow rates the interval is too small to change the timer, so an unbounded loop never ends. // 上限を超えたら終了（流量が極端に大きいと減算が効かず無限ループになる）。
                while (_flowTimer >= _flowRateInterval && spawnCount <= maxSpawnPerStep)
                {
                    _flowTimer -= _flowRateInterval;
                    spawnCount++;
                }

                // 单帧生成数钳上限：极高 flowRate 或卡顿后累积的大 _flowTimer 会要求单帧一次性生成过多 → 尖峰/SPH 压力爆炸。
                // 超出部分直接丢弃 _flowTimer（不结转累加器），避免「追帧式」雪崩。 // Cap per-step spawns; drop the excess accumulator to avoid a catch-up avalanche. // 単フレーム生成数を制限。
                if (spawnCount > maxSpawnPerStep)
                {
                    spawnCount = maxSpawnPerStep;
                    _flowTimer = 0f;
                }

                if (spawnCount > 0)
                    SpawnBatch(spawnCount);
            }
        }
        
        private Vector2 GetWaypointWorldPos(int index)
        {
            Vector2 localPos = waypoints[index].Position;
            return TransformGet.parent != null
                ? (Vector2)TransformGet.parent.TransformPoint(new Vector3(localPos.x, localPos.y, 0f))
                : localPos;
        }

        private void UpdateMovement(float dt)
        {
            int count = waypoints.Count;

            // 运行时路径点被移除的防御性重置。
            // Defensive reset if waypoints are removed at runtime.
            // 実行時にウェイポイントが削除された場合の防御的リセット。
            if (_waypointCurrentIndex >= count)
                _waypointCurrentIndex = 0;

            // 单路径点特例：瞬移后完成（Once）或停留（其他模式）。
            // Single-waypoint case: teleport immediately.
            // ウェイポイントが1つの特例：即座にテレポート。
            if (count == 1)
            {
                Vector2 wp = GetWaypointWorldPos(0);
                Position = new Vector3(wp.x, wp.y, Position.z);
                if (moveMode == Liquid2DMoveMode.Once)
                {
                    _isMoveComplete = true;
                    _isMoving = false;
                }
                return;
            }

            // 等待计时。 // Dwell timer. // 待機タイマー。
            if (_waitTimer > 0f)
            {
                _waitTimer -= dt;
                return;
            }

            Vector2 current = Position;
            Vector2 target  = GetWaypointWorldPos(_waypointCurrentIndex);
            Vector2 next    = Vector2.MoveTowards(current, target, moveSpeed * dt);
            Position = new Vector3(next.x, next.y, Position.z);

            // 到达判断。 // Arrival check. // 到着判定。
            if ((next - target).sqrMagnitude < 1e-8f)
            {
                _waitTimer = waypoints[_waypointCurrentIndex].WaitTime;
                AdvanceWaypointIndex(count);
            }
        }

        private void AdvanceWaypointIndex(int count)
        {
            switch (moveMode)
            {
                case Liquid2DMoveMode.Once:
                    _waypointCurrentIndex++;
                    if (_waypointCurrentIndex >= count)
                    {
                        _waypointCurrentIndex = count - 1;
                        _isMoveComplete = true;
                        _isMoving = false;
                    }
                    break;

                case Liquid2DMoveMode.Loop:
                    _waypointCurrentIndex = (_waypointCurrentIndex + 1) % count;
                    break;

                case Liquid2DMoveMode.PingPong:
                    _waypointCurrentIndex += _moveDirection;
                    if (_waypointCurrentIndex >= count)
                    {
                        _moveDirection = -1;
                        _waypointCurrentIndex = count - 2;
                    }
                    else if (_waypointCurrentIndex < 0)
                    {
                        _moveDirection = 1;
                        _waypointCurrentIndex = 1;
                    }
                    break;
            }
        }

        /// <summary>
        /// 获取当前喷射角度，包含摆动偏移。
        /// Get current ejection angle, including swing offset.
        /// 現在の噴射角度を取得（スイング偏移を含む）。
        /// </summary>
        /// <returns></returns>
        private float GetCurrentEjectAngle()
        {
            if (swingAngleRange > 0f && swingSpeed > 0f)
            {
                float offset = Mathf.Sin(_swingTime * swingSpeed * Mathf.PI * 2f) * swingAngleRange;
                return offset;
            }
            return 0f;
        }
        
        /// <summary>
        /// 获取当前喷射方向，包含摆动偏移。
        /// Get current ejection direction, including swing offset.
        /// 現在の噴射方向を取得（スイング偏移を含む）。
        /// </summary>
        /// <returns></returns>
        private Vector2 GetCurrentEjectDirection()
        {
            Vector2 forward = -TransformGet.up; // 默认朝下
            Vector2 dir = Quaternion.Euler(0, 0, GetCurrentEjectAngle()) * forward;
            return dir;
        }

        // 随机倍数。(0, 0)、有负数或填反的范围当作没设置。 // Random factor. (0, 0), negative and reversed ranges count as not set. // ランダム倍率。(0, 0)、負の値、逆転した範囲は未設定とみなす。
        private static float RandomScale(Vector2 range)
        {
            if (range.x < 0f || range.y <= 0f || range.x > range.y) return 1f;
            // 固定倍数时不取随机数，免得打乱随机序列。 // A fixed factor draws no random number, leaving the random sequence as it is. // 固定倍率では乱数を引かず、乱数列を変えない。
            return range.x == range.y ? range.x : UnityEngine.Random.Range(range.x, range.y);
        }

        /// <summary>
        /// 生成一个流体粒子（写入模拟器 SoA，无 GameObject）。 // Spawn one fluid particle (into the simulation SoA, no GameObject). // 1つの流体粒子を生成（SoA へ、GameObject なし）。
        /// </summary>
        /// <param name="onSpawned">生成回调，参数为粒子句柄。 // Spawn callback with the particle handle. // 生成コールバック（粒子ハンドル）。</param>
        public void SpawnOne(Action<Liquid2DParticleHandle> onSpawned = null)
        {
            // 随机选择一个流体粒子描述符。 // Randomly select a fluid particle descriptor. // ランダムに流体粒子記述子を選択。
            if (liquidParticles.Count == 0) return;
            Liquid2DParticleConfig config = liquidParticles.RandomWeight();
            if (config == null || !config.Descriptor) return;

            var sim = Liquid2DSimulation.Instance;
            if (!sim) return;

            // 获取当前喷射方向。 // Get current ejection direction. // 現在の噴射方向を取得。
            Vector2 dir = GetCurrentEjectDirection();

            // 随机获取生成位置。 // Randomly get spawn position. // ランダムに生成位置を取得。
            Vector2 normal = new Vector2(-dir.y, dir.x); // 计算法线 // Calculate normal // 法線を計算
            float offset = UnityEngine.Random.Range(-nozzleWidth * 0.5f, nozzleWidth * 0.5f);
            Vector3 spawnPos3 = Position + (Vector3)(normal * offset);
            float2 spawnPos = new float2(spawnPos3.x, spawnPos3.y);

            // 随机尺寸缩放。 // Random size scale. // ランダムサイズスケール。
            float sizeScale = RandomScale(sizeRandomRange);

            // 喷射力 → 初速度（冲量/质量）。 // Ejection force → initial velocity (impulse/mass). // 噴射力 → 初速度（力積/質量）。
            float forceEject = EjectForceUse * RandomScale(ejectForceRandomRange);

            float mass = config.Descriptor.Material != null ? Mathf.Max(0.0001f, config.Descriptor.Material.Mass) : 1f;
            float2 velocity = new float2(dir.x, dir.y) * (forceEject / mass);

            var handle = sim.Spawn(config.Descriptor, spawnPos, velocity, sizeScale, config.Lifetime);
            onSpawned?.Invoke(handle);

            // 数量上限检查。 // Max spawn count check. // 生成数上限チェック。
            _spawnedCount++;
#if UNITY_EDITOR
            if (Application.isPlaying) spawnedCount = _spawnedCount; // 编辑模式预览时不写，否则会存进场景。 // Not in an edit-mode preview, or it would be saved with the scene. // 編集モードのプレビューでは書かない（シーンに保存されてしまうため）。
#endif
            if (maxSpawnCount > 0 && _spawnedCount >= maxSpawnCount)
            {
                StopSpawn();
            }
        }

        /// <summary>
        /// 批量生成流体粒子。横向位置使用分层采样，保证同批粒子在喷嘴宽度上均匀分布，避免粒子叠加引发 SPH 压力爆炸。
        /// Spawn a batch of fluid particles. Lateral positions use stratified sampling to guarantee even spread across
        /// the nozzle width within the batch, preventing particle overlap and SPH pressure explosions.
        /// 流体粒子をバッチ生成。横方向位置に分層サンプリングを使用し、同バッチ粒子がノズル幅で均等分布することを保証、粒子重なりによる SPH 圧力爆発を防止。
        /// </summary>
        private void SpawnBatch(int count)
        {
            var sim = Liquid2DSimulation.Instance;
            if (!sim) return;

            // 到过上限后又 StartSpawn：直接停，不再多喷一个。 // StartSpawn after reaching the cap: stop without spawning one more. // 上限到達後の StartSpawn：1 個も追加せず停止。
            if (maxSpawnCount > 0 && _spawnedCount >= maxSpawnCount)
            {
                StopSpawn();
                return;
            }

            Vector2 dir = GetCurrentEjectDirection();
            Vector2 normal = new Vector2(-dir.y, dir.x);

            for (int i = 0; i < count; i++)
            {
                if (liquidParticles.Count == 0) return;
                Liquid2DParticleConfig config = liquidParticles.RandomWeight();
                if (config == null || !config.Descriptor) continue;

                // 分层横向采样：将喷嘴宽度均分为 count 段，粒子 i 在第 i 段内随机采样，保证批次内横向均匀分布。
                // Stratified lateral sampling: nozzle width is split into count equal segments; particle i samples
                // within segment i, ensuring even lateral coverage within the batch.
                // 分層横方向サンプリング：ノズル幅を count 等分し、粒子 i はセグメント i 内でサンプリング。バッチ内の均等横分布を保証。
                float lateralT = (i + UnityEngine.Random.value) / count;
                float lateralOffset = (lateralT - 0.5f) * nozzleWidth;

                Vector3 spawnPos3 = Position + (Vector3)(normal * lateralOffset);
                float2 spawnPos = new float2(spawnPos3.x, spawnPos3.y);

                // 随机尺寸缩放。 // Random size scale. // ランダムサイズスケール。
                float sizeScale = RandomScale(sizeRandomRange);

                // 喷射力 → 初速度（冲量/质量）。 // Ejection force → initial velocity (impulse/mass). // 噴射力 → 初速度（力積/質量）。
                float forceEject = EjectForceUse * RandomScale(ejectForceRandomRange);

                float mass = config.Descriptor.Material != null ? Mathf.Max(0.0001f, config.Descriptor.Material.Mass) : 1f;
                float2 velocity = new float2(dir.x, dir.y) * (forceEject / mass);

                sim.Spawn(config.Descriptor, spawnPos, velocity, sizeScale, config.Lifetime);

                _spawnedCount++;
#if UNITY_EDITOR
                if (Application.isPlaying) spawnedCount = _spawnedCount;
#endif
                if (maxSpawnCount > 0 && _spawnedCount >= maxSpawnCount)
                {
                    StopSpawn();
                    return;
                }
            }
        }

        #if UNITY_EDITOR
        private Vector3 _previewOffset; // 见 Position。 // See Position. // Position を参照。

        // 编辑模式预览开始时调用，代替 Start。 // Called when an edit-mode preview starts, in place of Start. // 編集モードのプレビュー開始時に、Start の代わりに呼ぶ。
        internal void StartPreview()
        {
            ResetForPreview();
            Begin();
        }

        // 编辑模式预览开始和结束时调用：运行中的状态全部回到初始值，不带进 Play 和下一次预览。新增这类字段时这里也要加。
        // Called when an edit-mode preview starts and ends: all running state goes back to its initial values, so none of it reaches Play mode or the next preview. New fields of that kind must be added here.
        // 編集モードのプレビュー開始時と終了時に呼ぶ：実行中の状態をすべて初期値に戻し、Play モードや次のプレビューに持ち込まない。この種のフィールドを追加したらここにも追加すること。
        internal void ResetForPreview()
        {
            IsSpawning = _isDelayedStarted = _isMoving = _isMoveComplete = false;
            _isFirstStart = true;
            _delayTimer = _flowTimer = _durationTimer = _swingTime = _waitTimer = 0f;
            _skippedSteps = _spawnedCount = _waypointCurrentIndex = 0;
            _moveDirection = 1;
            _previewOffset = Vector3.zero;
        }

        private Color _gizmosBodyColor = Color.yellow;
        
        private void OnValidate()
        {
            // 初始化新添加的数据。序列化数据无法通过构造函数自动初始化，需在编辑器回调中手动检查并初始化。
            Liquid2DParticleConfig.TryInitOnEditorForList(liquidParticles);
            
            if (liquidParticles.Count > 0)
            {
                var d = liquidParticles[0].Descriptor;
                if (d && d.RenderSettings != null)
                {
                    _gizmosBodyColor = d.RenderSettings.Color;
                }
            }
            
            // 流量参数即时生效：Inspector 修改后立即同步运行时计算值。
            // Immediately sync flow rate runtime values when Inspector values change.
            // Inspector 変更時に流量のランタイム計算値を即座に同期。
            SetFlowRate(flowRate);
            SetEjectForce(ejectForce);

            // 注：原先此处有「maxSpawnCount>0 && _spawnedCount<maxSpawnCount → StartSpawn()」块已移除。
            // _spawnedCount 是非序列化运行时字段（编辑模式恒为 0），该条件在编辑模式恒真，会在改 Inspector 时误把
            // IsSpawning 置真并重置计时器，且语义与「同步流量」无关。运行时由 startOnAwake/Start 自动开始，到上限自动 StopSpawn。
            // Removed the former "maxSpawnCount>0 && _spawnedCount<maxSpawnCount → StartSpawn()" block: _spawnedCount is a
            // non-serialized runtime field (0 in edit mode), so the condition was always true in the editor and wrongly set
            // IsSpawning / reset timers on any inspector edit. Runtime start is handled by startOnAwake/Start; the cap auto-StopSpawns.
            // 編集モードで誤って StartSpawn する旧ブロックを削除（_spawnedCount は非直列化で編集中は常に 0）。

            // 移动速度防呆。 // Guard against invalid move speed. // 無効な移動速度を防ぐ。
            if (moveSpeed <= 0f) moveSpeed = 0.001f;
        }

        private void OnDrawGizmos()
        {
            // 屏幕像素目标（可按需调整）。 // Screen pixel targets (can be adjusted as needed). // 画面ピクセルターゲット（必要に応じて調整可能）。
            const float lineLengthPixels = 60f; // 主线长度。 // Main line length. // メインラインの長さ。
            const float arrowHeadPixels = 12f; // 箭头长度。 // Arrowhead length. // 矢印の長さ。
            const float cubeSizePixels = 20f; // 方块尺寸。 // Cube size. // キューブのサイズ。

            // 获取场景视图相机。 // Get scene view camera. // シーンビューカメラを取得します。
            var sceneView = UnityEditor.SceneView.lastActiveSceneView; // 没开过 Scene 视图时为 null。 // Null when no Scene view exists. // Scene ビューがない場合は null。
            Camera cam = sceneView ? sceneView.camera : null;

            // 计算像素到世界单位的换算（以物体与相机的距离处为基准）。
            // Calculate pixel to world unit conversion (based on the distance between the object and the camera).
            // ピクセルからワールドユニットへの変換を計算します（オブジェクトとカメラの距離に基づいて）。
            float worldPerPixel = 0.01f; // 回退值。 // Fallback value. // フォールバック値。
            if (cam)
            {
                if (cam.orthographic)
                {
                    worldPerPixel = (cam.orthographicSize * 2f) / cam.pixelHeight;
                }
                else
                {
                    float distance = Mathf.Abs(Vector3.Dot(cam.transform.forward, TransformGet.position - cam.transform.position));
                    // 若距离过小（相机在物体内部），使用最小值避免 NaN/0。
                    // If the distance is too small (camera inside the object), use a minimum value to avoid NaN/0.
                    // 距離が小さすぎる場合（カメラがオブジェクト内にある場合）、NaN/0を避けるために最小値を使用します。
                    distance = Mathf.Max(distance, 0.0001f);
                    float frustumHeight = 2f * distance * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * 0.5f);
                    worldPerPixel = frustumHeight / cam.pixelHeight;
                }
            }

            // 将像素长度转换为世界单位。 // Convert pixel length to world units. // ピクセル長をワールドユニットに変換します。
            float lineLengthWorld = Mathf.Max(lineLengthPixels * worldPerPixel, 0.001f);
            float arrowHeadWorld = Mathf.Max(arrowHeadPixels * worldPerPixel, 0.001f);

            // 绘制主线与箭头（使用世界单位长度）。
            // Draw main line and arrowhead (using world unit length).
            // メインラインと矢印を描画します（ワールドユニットの長さを使用）。
            Gizmos.color = Color.cyan;
            Vector3 start = Position;
            Vector2 dir2D = GetCurrentEjectDirection();
            Vector3 dir = dir2D.normalized;
            Vector3 end = start + dir * lineLengthWorld;
            Gizmos.DrawLine(start, end);

            Vector3 left = end + Quaternion.Euler(0, 0, 150f) * (dir * arrowHeadWorld);
            Vector3 right = end + Quaternion.Euler(0, 0, -150f) * (dir * arrowHeadWorld);
            Gizmos.DrawLine(end, left);
            Gizmos.DrawLine(end, right);

            // 绘制固定屏幕尺寸的方块（只应用位置和旋转）。
            // Draw fixed screen size cube (only apply position and rotation).
            // 固定画面サイズのキューブを描画します（位置と回転のみを適用します）。
            float cubeSizeWorld = Mathf.Max(cubeSizePixels * worldPerPixel, 0.001f);
            Gizmos.color = _gizmosBodyColor;
            Matrix4x4 oldMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(start, TransformGet.rotation, Vector3.one);
            Gizmos.DrawCube(Vector3.zero, new Vector3(cubeSizeWorld, cubeSizeWorld, Mathf.Max(cubeSizeWorld * 0.1f, 0.01f)));
            Gizmos.matrix = oldMatrix;
            
            // 绘制喷嘴宽度线（真实世界单位，不随相机变化）
            Vector2 normal2D = new Vector2(-dir2D.y, dir2D.x).normalized;
            Vector3 normal = normal2D;
            Vector3 leftPos = start + normal * (nozzleWidth * 0.5f);
            Vector3 rightPos = start - normal * (nozzleWidth * 0.5f);

            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(leftPos, rightPos); // 喷嘴宽度主线
            // 两端的短向外标记，便于视觉判断方向
            float endCapLen = Mathf.Min(0.1f, nozzleWidth * 0.1f);
            Gizmos.DrawLine(leftPos, leftPos + dir * endCapLen);
            Gizmos.DrawLine(rightPos, rightPos + dir * endCapLen);

            // 绘制路径点路径。 // Draw waypoint path. // ウェイポイントパスを描画。
            if (moveEnabled && waypoints != null && waypoints.Count > 0)
            {
                int wCount = waypoints.Count;
                for (int i = 0; i < wCount; i++)
                {
                    Vector3 wPos = GetWaypointWorldPos(i);

                    // 起点绿，终点红，中间点黄；运行时当前目标点青色高亮。
                    // Green for start, red for end, yellow for middle; cyan for current target at runtime.
                    // 起点は緑、終点は赤、中間は黄色；実行時の現在目標は青緑でハイライト。
                    if (Application.isPlaying && i == _waypointCurrentIndex)
                        Gizmos.color = Color.cyan;
                    else if (i == 0)
                        Gizmos.color = Color.green;
                    else if (i == wCount - 1)
                        Gizmos.color = Color.red;
                    else
                        Gizmos.color = Color.yellow;

                    Gizmos.DrawWireSphere(wPos, 0.12f);
                    UnityEditor.Handles.Label(wPos + Vector3.up * 0.18f, i.ToString());

                    if (i < wCount - 1)
                    {
                        Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.7f);
                        Gizmos.DrawLine(wPos, GetWaypointWorldPos(i + 1));
                    }
                }

                // Loop 模式绘制终点→起点的灰色返回线。
                // Loop mode: draw a grey return line from end to start.
                // Loop モード：終点から起点へのグレーの返回線を描画。
                if (moveMode == Liquid2DMoveMode.Loop && wCount >= 2)
                {
                    Gizmos.color = new Color(0.5f, 0.5f, 0.5f, 0.4f);
                    Gizmos.DrawLine(GetWaypointWorldPos(wCount - 1), GetWaypointWorldPos(0));
                }
            }
        }
        #endif
    }
}