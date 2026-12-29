using System.Collections.Generic;
using Fs.Liquid2D.Localization;
using Unity.Mathematics;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 自研 2D 流体碰撞体基类。碰撞体数量少、需在场景中编辑，故保留为 MonoBehaviour（与纯数据粒子相反）。
    /// 启用时注册到 <see cref="Liquid2DColliderRegistry"/>，由 <see cref="Liquid2DSimulation"/> 每帧扁平化为 Burst 缓冲供求解器投影。
    /// Base class for the custom 2D fluid colliders. Colliders are few and authored in scenes, so they stay as
    /// MonoBehaviours (unlike pure-data particles). On enable they register into <see cref="Liquid2DColliderRegistry"/>;
    /// <see cref="Liquid2DSimulation"/> flattens them into a Burst buffer each frame for the solver to project against.
    /// 自作 2D 流体コライダーの基底クラス。コライダーは数が少なくシーンで編集するため MonoBehaviour のまま。
    /// </summary>
    public abstract class Liquid2DCollider : MonoBehaviour
    {
        [SerializeField, LocalizationTooltip(
             "作用的粒子组标签（可配置多个）。留空=作用于全部粒子；填写后仅阻挡 nameTag 命中列表中任一标签的粒子（其它粒子穿过）。",
             "Particle group tags to act on (multiple allowed). Empty = affects all particles; set = only blocks particles whose nameTag matches ANY tag in the list (others pass through).",
             "作用する粒子グループのタグ（複数可）。空=全粒子に作用、設定時はリスト内のいずれかに一致する粒子のみ阻止（他は通過）。")]
        private List<string> _nameTags = new List<string>();

        [SerializeField, LocalizationTooltip(
             "碰撞交互模式。Push（推离，默认）：将粒子持续推出碰撞体外，粒子无法穿透。Submerge（淹没）：粒子可穿过碰撞体，流体自然覆盖之；碰撞器运动时排开流体产生水花，双向耦合保持不变。",
             "Collision interaction mode. Push (default): continuously ejects particles from the collider; particles cannot penetrate. Submerge: particles pass through and fluid covers the collider; a moving collider displaces fluid to create splashes; two-way coupling is preserved.",
             "衝突相互作用モード。Push（押し出し、デフォルト）：粒子を常にコライダーの外へ押し出し、貫通不可。Submerge（水没）：粒子は通過でき流体がコライダーを覆う。運動時は流体を排除して水しぶきを生成、双方向結合は保持。")]
        private Liquid2DColliderMode _colliderMode = Liquid2DColliderMode.Push;

        [SerializeField, Range(0f, 1f), LocalizationTooltip(
             "淹没模式：位移耦合强度 k（0~1）。碰撞器运动时，把它覆盖的流体粒子推向自身速度的反方向，让水绕过物体回流、完成「物体与水的位置交换」（上浮时前方水向下/外避让、后方水回填）；随碰撞器速度从 0 渐入——静止时不扰动流体。纯耗散，保证稳定。建议 0.15~0.4。",
             "Submerge: displacement-coupling strength k (0~1). While moving, the collider pushes the fluid it covers toward the OPPOSITE of its own velocity, so fluid flows around the body — a position exchange (rising body: front fluid yields down/outward, rear backfills). Ramped in by collider speed — a still collider does not disturb the fluid. Purely dissipative, stable. 0.15~0.4 recommended.",
             "水没：変位結合強度 k（0~1）。運動時、覆う流体粒子を自身の速度の逆方向へ押し、物体を回り込み回流させ「位置交換」（上昇時は前方が下/外へ退き後方が埋める）。速度で 0 から漸入し静止時は不擾乱。純散逸で安定。0.15~0.4 推奨。")]
        private float _submergeCoupling = 0.25f;

        [SerializeField, Min(0f), LocalizationTooltip(
             "淹没模式：飞溅强度。碰撞器速度超过下方阈值后，沿其速度反方向非线性注入额外速度产生喷溅（如向下砸向水面时水往上溅）。仅高速撞击的瞬间生效，不影响漂浮稳定。0=无飞溅。",
             "Submerge: splash strength. Above the threshold below, injects extra velocity nonlinearly OPPOSITE to the collider's velocity to spray fluid (e.g. slamming down into the surface sprays water up). Only the transient high-speed impact; does not affect floating stability. 0 = no splash.",
             "水没：水しぶき強度。下の閾値を超えると速度の逆方向へ非線形に追加速度を注入し飛沫を生成（下方への衝突で水は上へ）。高速衝突の瞬間のみで浮遊安定に影響なし。0=飛沫なし。")]
        private float _submergeSplashStrength = 1f;

        [SerializeField, Min(0f), LocalizationTooltip(
             "淹没模式：飞溅起始速度阈值（世界单位/秒）。碰撞器速度超过此值才溅水花——应高于「力场扰动漂浮物」的速度、低于「自由下落砸水面」的速度。同时作为速度耦合渐入的参考速度。",
             "Submerge: splash onset speed threshold (world units/s). The collider splashes only above this — set it above the speed of a force-field disturbance on a floating body and below a free-fall impact. Also the reference speed for the velocity coupling ramp.",
             "水没：飛沫開始の速度閾値（ワールド単位/秒）。これを超えると飛沫。浮体への力場擾乱速度より高く、自由落下衝突より低く設定。速度結合の漸入参照速度でもある。")]
        private float _submergeSplashThreshold = 4f;

        [SerializeField, Min(0.01f), LocalizationTooltip(
             "淹没模式：飞溅强度从 0 增至满的速度区间（世界单位/秒，自阈值起算）。越小则越接近阈值就达到最强飞溅。",
             "Submerge: speed range (world units/s, from the threshold) over which splash ramps from 0 to full. Smaller = reaches full splash sooner past the threshold.",
             "水没：飛沫が 0 から満まで増える速度区間（ワールド単位/秒、閾値から）。小さいほど閾値直後に最強へ。")]
        private float _submergeSplashRange = 6f;

        [SerializeField, Range(0f, 1f), LocalizationTooltip(
             "淹没模式：施力流体密度阈值（相对静止密度的比例）。只对 SPH 密度高于此值的流体粒子施加壳层位移/飞溅力——成片水体/水面密度高→正常受力；空中孤立的零散水滴密度低→不施力，避免方块在空中把靠近的水滴弹飞。自由水面约 0.5、孤立水滴约 0.1~0.2，取 0.35~0.45 可放过水面飞溅、挡住孤立水滴。0=不过滤。",
             "Submerge: fluid-density threshold for applying force (fraction of rest density). Only fluid particles whose SPH density exceeds this get the shell displacement/splash force — dense water bodies/surfaces get normal force; isolated airborne droplets (low density) get none, so a block in the air won't fling nearby droplets. Free surface ≈0.5, isolated droplet ≈0.1~0.2; 0.35~0.45 lets surface splash through while blocking lone droplets. 0 = no filtering.",
             "水没：施力する流体密度の閾値（静止密度比）。SPH 密度がこれを超える粒子のみ殻層の変位/飛沫力を受ける——密な水体/水面は通常、空中の孤立水滴（低密度）は受けず弾き飛ばさない。自由表面≈0.5、孤立滴≈0.1~0.2。0.35~0.45 推奨。0=無効。")]
        private float _submergeFluidDensityThreshold = 0.4f;

        protected Transform CachedTransform;

        // 缓存的力接收者（同物体或父级，OnEnable 解析）。 // Cached force receiver (same object or parent; resolved on enable). // 力レシーバーのキャッシュ。
        private ILiquid2DForceReceiver _forceReceiver;

        // 所在的刚体（同物体或父级，OnEnable 解析），可能没有。 // The rigidbody this belongs to (same object or parent; resolved on enable), if any. // 所属する剛体（ない場合もある）。
        private Rigidbody2D _body;

        // 碰撞器线速度跟踪（上一帧世界中心 + 是否已记录），用于淹没模式按运动排开流体。
        // Collider linear-velocity tracking (previous world center + recorded flag), used in Submerge mode to displace fluid by motion.
        // コライダー線速度の追跡（前フレームのワールド中心 + 記録フラグ）。水没モードで運動により流体を排除するために使用。
        private float2 _prevCenter;
        private bool _hasPrevCenter;
        private float _lastSampleTime; // 上次采样的 fixedTime，用于检测中间跳过的固定步。 // fixedTime of the last sample, to detect skipped fixed steps. // 前回サンプルの fixedTime。

        /// <summary>作用的粒子组标签列表（空列表=作用于全部；命中列表中任一标签即作用）。 // Particle group tags to act on (empty list = all; matches ANY tag in the list). // 作用する粒子グループのタグ一覧（空=全部、いずれか一致で作用）。</summary>
        public IReadOnlyList<string> NameTags => _nameTags;

        /// <summary>碰撞交互模式（Push=推离，Submerge=淹没）。 // Collision interaction mode (Push=eject, Submerge=pass-through with impulse). // 衝突相互作用モード。</summary>
        public Liquid2DColliderMode ColliderMode => _colliderMode;

        /// <summary>淹没模式：速度耦合强度 k（0~1）。 // Submerge: velocity-coupling strength k (0~1). // 水没：速度結合強度 k。</summary>
        public float SubmergeCoupling => _submergeCoupling;

        /// <summary>淹没模式：飞溅强度。 // Submerge: splash strength. // 水没：水しぶき強度。</summary>
        public float SubmergeSplashStrength => _submergeSplashStrength;

        /// <summary>淹没模式：飞溅起始速度阈值。 // Submerge: splash onset speed threshold. // 水没：飛沫開始速度閾値。</summary>
        public float SubmergeSplashThreshold => _submergeSplashThreshold;

        /// <summary>淹没模式：飞溅渐入速度区间。 // Submerge: splash ramp speed range. // 水没：飛沫漸入速度区間。</summary>
        public float SubmergeSplashRange => _submergeSplashRange;

        /// <summary>淹没模式：施力流体密度阈值（相对静止密度）。 // Submerge: fluid-density threshold for applying force (fraction of rest density). // 水没：施力密度閾値。</summary>
        public float SubmergeFluidDensityThreshold => _submergeFluidDensityThreshold;

        /// <summary>
        /// 是否动态（参与双向耦合）：当同物体或父级挂有 <see cref="ILiquid2DForceReceiver"/>（如
        /// <see cref="Liquid2DRigidbodyBridge"/>）时为 true。
        /// Whether dynamic (two-way coupling): true when an <see cref="ILiquid2DForceReceiver"/> (e.g.
        /// <see cref="Liquid2DRigidbodyBridge"/>) exists on the same object or a parent.
        /// 動的か（双方向）：同オブジェクトまたは親に <see cref="ILiquid2DForceReceiver"/> がある場合 true。
        /// </summary>
        public bool IsDynamic => _forceReceiver != null;

        /// <summary>形状类型。 // Shape type. // 形状タイプ。</summary>
        public abstract Liquid2DColliderShape Shape { get; }

        /// <summary>
        /// 确保 <see cref="CachedTransform"/> 已初始化（编辑器/未 OnEnable 时安全调用，供 <see cref="Fill"/> / 面积计算使用）。
        /// Ensure <see cref="CachedTransform"/> is initialized (safe in editor / before OnEnable, for <see cref="Fill"/> / area).
        /// <see cref="CachedTransform"/> の初期化を保証（エディタ/ OnEnable 前でも安全）。
        /// </summary>
        public void EnsureInitialized()
        {
            if (!CachedTransform) CachedTransform = transform;
        }

        protected virtual void OnEnable()
        {
            CachedTransform = transform;
            _forceReceiver = FindReceiver();
            _body = GetComponentInParent<Rigidbody2D>();
            InvalidateBodyVolume();
            Liquid2DColliderRegistry.Register(this);
        }

        // 拆下来或换到别的刚体下面时重新找。力的接收者也变了的，要重新登记：注册表按它把同一物体的碰撞器排在一起。 // Look it up again when detached or moved under another body. When the force receiver changes, too, register anew: the registry keeps the colliders of one body together by it. // 取り外しや付け替え時に再取得。力レシーバーも変わる場合は登録し直す（レジストリが同一物体のコライダーを隣接させるため）。
        private void OnTransformParentChanged() => FindBody();

        internal void FindBody() // 刚体桥出现和销毁时也调：它可能是后来才加上的，也可能单独被去掉。 // Also called when a rigidbody bridge appears or is destroyed: it may be added later or removed on its own. // ブリッジの出現時と破棄時にも呼ばれる（後から追加されたり、単独で外されたりするため）。
        {
            _body = GetComponentInParent<Rigidbody2D>();
            if (!isActiveAndEnabled || ReferenceEquals(_forceReceiver, FindReceiver())) return;
            OnDisable();
            OnEnable();
        }

        // 最近的接收者，跳过正在销毁的刚体桥：它的 OnDestroy 里还找得到它。 // The nearest receiver, skipping a bridge that is being destroyed: it can still be found during its OnDestroy. // 最も近いレシーバー。破棄中のブリッジは OnDestroy の間もまだ見つかるため飛ばす。
        private ILiquid2DForceReceiver FindReceiver()
        {
            var nearest = GetComponentInParent<ILiquid2DForceReceiver>();
            if (!(nearest is Liquid2DRigidbodyBridge { IsDestroyed: true })) return nearest;
            foreach (var receiver in GetComponentsInParent<ILiquid2DForceReceiver>())
                if (!(receiver is Liquid2DRigidbodyBridge { IsDestroyed: true })) return receiver;
            return null;
        }

        // 浮力用的体积只算启用着的碰撞器。 // The buoyancy volume counts enabled colliders only. // 浮力用の体積は有効なコライダーだけを数える。
        private void InvalidateBodyVolume()
        {
            if (_forceReceiver is Liquid2DRigidbodyBridge bridge) bridge.InvalidateBodyCache();
        }

        protected virtual void OnDisable()
        {
            Liquid2DColliderRegistry.Unregister(this);
            InvalidateBodyVolume();
            _hasPrevCenter = false; // 重置速度跟踪，避免重新启用时因位置跳变产生虚假速度。 // Reset velocity tracking so re-enabling doesn't yield a spurious velocity from a position jump. // 再有効化時の偽速度を防ぐ。
        }

#if UNITY_EDITOR
        // 编辑模式预览开始和结束时调用（编辑模式里 OnEnable、OnDisable 不执行）。没有力的接收者，带刚体的物体就当成不动的；上次的位置也要忘掉，否则两次预览之间移动过的碰撞器会算出很大的假速度，把流体弹飞。
        // Called when an edit-mode preview starts and ends (OnEnable and OnDisable don't run in edit mode). Without a force receiver, objects with a rigidbody count as fixed; the last position is forgotten, or a collider moved between two previews would get a huge false velocity and fling the liquid away.
        // 編集モードのプレビュー開始時と終了時に呼ぶ（編集モードでは OnEnable・OnDisable が実行されない）。力のレシーバーがなければ剛体付きのオブジェクトは動かないものとして扱われる。前回の位置も忘れさせないと、プレビューの合間に動かしたコライダーに大きな偽の速度がつき、流体が弾け飛ぶ。
        internal void ResetForPreview()
        {
            EnsureInitialized();
            _forceReceiver = null;
            _body = null;
            _hasPrevCenter = false;
        }
#endif

        /// <summary>
        /// 计算并更新本碰撞器的线速度（由世界中心的逐帧位移除以固定步长得到），供淹没模式按运动排开流体。
        /// 每帧（构建求解缓冲时）由 <see cref="Liquid2DColliderRegistry"/> 调用一次以推进内部状态。
        /// Compute and update this collider's linear velocity (per-frame world-center displacement / fixed timestep), for
        /// Submerge mode to displace fluid by motion. Called once per frame by <see cref="Liquid2DColliderRegistry"/> while
        /// building the solver buffer to advance internal state.
        /// このコライダーの線速度を計算・更新（ワールド中心のフレーム間変位 / 固定ステップ）。水没モードで運動により流体を排除するために使用。
        /// </summary>
        public float2 ComputeVelocity()
        {
            EnsureInitialized();
            float2 c = PhysicsPose.Apply(WorldCenter);
            float2 vel = float2.zero;
            float dt = Liquid2DClock.FixedDeltaTime;
            float now = Liquid2DClock.FixedTime;
            // 仅当与上次采样恰好相隔一个固定步时才算速度。本方法每帧由 BuildBuffer 调用一次，但 Liquid2DSimulation 在池空时
            // 会提前返回、不构建缓冲，于是中间会跳过若干步；此时把多步位移当一步会得到虚高速度（喂给淹没模式的位移耦合/无界飞溅
            // 项 → 误把流体弹飞）。故间隔超过 ~1 步则视为重启（vel=0）。 // Only velocity across exactly one fixed step; skipped steps (empty-pool early-return) would make a multi-step displacement look like one → spurious huge velocity. Treat a gap as a restart. // ステップ飛びは再起動扱い（偽高速度を防ぐ）。
            if (_hasPrevCenter && dt > 0f && (now - _lastSampleTime) <= dt * 1.5f)
                vel = (c - _prevCenter) / dt;
            _prevCenter = c;
            _lastSampleTime = now;
            _hasPrevCenter = true;
            return vel;
        }

        /// <summary>
        /// 把当前世界状态写入 blittable 描述；多边形/边链把世界顶点追加到 pointsAccum 并设置 pointStart/pointCount。
        /// 坐标按 transform 算：刚体开了 Interpolate 或 Extrapolate 时，<see cref="Liquid2DColliderRegistry"/> 会统一换算到物理位置。不要自己用 <c>Rigidbody2D.position</c>，否则会校正两次。
        /// Write the current world state into the blittable description; polygon/edge chain append world vertices to
        /// pointsAccum and set pointStart/pointCount.
        /// Compute coordinates from the transform: with Interpolate or Extrapolate on, <see cref="Liquid2DColliderRegistry"/> maps them to the physics pose. Don't use <c>Rigidbody2D.position</c> yourself, or the correction is applied twice.
        /// 現在のワールド状態を blittable 記述に書き込む。多角形/エッジは頂点を pointsAccum に追加。
        /// 座標は transform から求めること。Interpolate / Extrapolate がオンの剛体では <see cref="Liquid2DColliderRegistry"/> が物理姿勢に変換するため、自分で <c>Rigidbody2D.position</c> を使うと二重に補正される。
        /// </summary>
        public abstract void Fill(ref Liquid2DColliderData data, List<float2> pointsAccum);

        /// <summary>
        /// 将本碰撞体的所有子形状写入输出列表。默认实现调用 <see cref="Fill"/> 写入单个条目；包含多形状的碰撞体
        /// （如 <c>Liquid2DCustomCollider</c>）应重写此方法以写入多个 <see cref="Liquid2DColliderData"/> 条目。
        /// Write all sub-shapes of this collider into the output list. The default calls <see cref="Fill"/> once for a
        /// single entry; multi-shape colliders (e.g. <c>Liquid2DCustomCollider</c>) should override to append multiple
        /// <see cref="Liquid2DColliderData"/> entries.
        /// コライダーの全サブ形状を出力リストに書き込みます。デフォルトは <see cref="Fill"/> を 1 回呼ぶ。
        /// 多形状コライダー（例 <c>Liquid2DCustomCollider</c>）はこのメソッドをオーバーライドしてください。
        /// </summary>
        public virtual void FillAll(List<Liquid2DColliderData> dataOut, List<float2> pointsAccum)
        {
            var data = new Liquid2DColliderData();
            Fill(ref data, pointsAccum);
            dataOut.Add(data);
        }

        /// <summary>
        /// 碰撞体的力接收者（同物体或父级上的 <see cref="ILiquid2DForceReceiver"/>，OnEnable 缓存；为 null 时碰撞体为静态）。
        /// 重写时启用期间不要改变返回值：注册时按它把同一物体的碰撞器排在一起。
        /// Force receiver of this collider (an <see cref="ILiquid2DForceReceiver"/> on the same object or a parent, cached on
        /// enable; the collider is static when null). An override must keep returning the same receiver while enabled: colliders
        /// of one body are grouped by it on registration.
        /// コライダーの力レシーバー（同オブジェクトまたは親の実装、OnEnable でキャッシュ。null なら静的）。
        /// オーバーライドする場合、有効な間は同じ値を返すこと（登録時にこの値で同一物体のコライダーをまとめる）。
        /// </summary>
        public virtual ILiquid2DForceReceiver ForceReceiver => _forceReceiver;

        /// <summary>
        /// 碰撞体在 XY 平面内的角度（弧度），取世界空间的局部 X 轴方向。不用 eulerAngles.z：绕 Y 轴翻面（rotation.y = 180）时它的倾斜方向是反的。
        /// In-plane angle (radians), taken from the local X axis in world space. Not eulerAngles.z: its tilt is reversed when the object is flipped around Y (rotation.y = 180).
        /// XY 平面内の角度（ラジアン）。ワールド空間のローカル X 軸から求める。eulerAngles.z は Y 軸反転（rotation.y = 180）時に傾きが逆になるため使わない。
        /// </summary>
        protected float ZRotationRadians => PlanarAngle(CachedTransform);

        internal static float PlanarAngle(Transform t)
        {
            Vector3 x = t.right;
            return Mathf.Atan2(x.y, x.x);
        }

        /// <summary>
        /// 把按 transform 算出的世界坐标换成刚体真正的物理位置。刚体开了 Interpolate 或 Extrapolate 时，物理步里读到的 transform 是上一帧画面的位置，
        /// 直接用的话流体碰到的是错位的物体，速度也忽大忽小，浮体会越弹越高。没开时不做任何改动。
        /// Maps world coordinates computed from the transform to the rigidbody's real physics pose. With Interpolate or Extrapolate on, the transform read in a physics step is the pose
        /// drawn last frame; used as it is, the liquid would touch a displaced body with a jittery velocity, and floating bodies would bounce too high. Changes nothing when off.
        /// transform から求めたワールド座標を、剛体の本来の物理姿勢に変換する。Interpolate / Extrapolate がオンだと、物理ステップで読む transform は前フレームの描画姿勢になるため。オフなら何もしない。
        /// </summary>
        internal readonly struct PoseFix
        {
            public readonly bool Active;
            public readonly float Angle;
            private readonly float2 _from, _to;

            // transform 是画面上的位置，不是物理位置。没参与模拟的刚体没有插值，以 transform 为准。 // The transform holds the drawn pose, not the physics pose. Bodies left out of the simulation aren't interpolated; their transform is right. // transform が描画姿勢か（シミュレーション対象外の剛体は補間されない）。
            public static bool IsNeeded(Rigidbody2D body) => body && body.interpolation != RigidbodyInterpolation2D.None && body.simulated;

            // 给每步只读一次位置的东西用（区域、力场）：现找刚体，先同步。编辑模式预览里刚体不动，以 transform 为准。 // For things that read their pose once per step (areas, force fields): looks up the body and syncs first. In an edit-mode preview bodies don't move and the transform is right. // 1 ステップに 1 回だけ姿勢を読むもの（領域・力場）用：剛体を探し、先に同期する。編集モードのプレビューでは剛体は動かず、transform が正しい。
            public static PoseFix Of(Component part)
            {
                if (!Application.isPlaying) return default;
                var body = part.GetComponentInParent<Rigidbody2D>();
                if (!IsNeeded(body)) return default;
                Physics2D.SyncTransforms(); // 刚改过 transform（瞬移、拖动）的，物理位置要跟上。 // The physics pose must follow a transform that was just set (teleported, dragged). // 直前に変更された transform（瞬間移動・ドラッグ）に物理姿勢を追従させる。
                return new PoseFix(body);
            }

            public PoseFix(Rigidbody2D body)
            {
                Active = true;
                Vector3 p = body.transform.position;
                _from = new float2(p.x, p.y);
                _to = body.position;
                // shortcut: 翻面（绕 X 或 Y 轴转 180°）的物体只校正位置，角度仍取画面上的，最多差一步转过的角度：它们的 body.rotation 和平面内的角度差一个说不准的常数。要支持自转很快的翻面物体时，再记下这个常数。
                // shortcut: objects flipped over (180° around X or Y) only get their position corrected; the angle stays the drawn one, off by at most one step of rotation, because their body.rotation differs from the in-plane angle by an unknown constant. Record that constant if fast-spinning flipped objects ever matter.
                // shortcut: 裏返した物体は位置のみ補正し、角度は描画のまま（誤差は最大 1 ステップ分の回転）。body.rotation と平面内の角度の差が不明なため。
                Angle = body.transform.forward.z < 0f ? 0f : math.radians(Mathf.DeltaAngle(body.transform.eulerAngles.z, body.rotation));
            }

            public float2 Apply(float2 p)
            {
                if (!Active) return p;
                math.sincos(Angle, out float s, out float c);
                float2 d = p - _from;
                return _to + new float2(c * d.x - s * d.y, s * d.x + c * d.y);
            }
        }

        internal bool ReadsDrawnPose => PoseFix.IsNeeded(_body);

        internal PoseFix PhysicsPose => ReadsDrawnPose ? new PoseFix(_body) : default;

        // 填形状前要先 Physics2D.SyncTransforms()：要读物理位置的都要。 // Needs Physics2D.SyncTransforms() before filling: true for whatever reads physics poses. // 形状を書き込む前に Physics2D.SyncTransforms() が必要か（物理姿勢を読むもの）。
        internal virtual bool NeedsTransformSync => ReadsDrawnPose;

        // FillAll 写的已经是物理位置（直接取自 Unity 的物理形状），不用再从画面位置换算。 // FillAll already writes physics poses (taken straight from Unity's physics shapes), so no correction from the drawn pose. // FillAll が既に物理姿勢を書き込む（描画姿勢からの変換は不要）。
        internal virtual bool FillsPhysicsPose => false;

        protected float2 WorldCenter => new float2(CachedTransform.position.x, CachedTransform.position.y);
    }
}
