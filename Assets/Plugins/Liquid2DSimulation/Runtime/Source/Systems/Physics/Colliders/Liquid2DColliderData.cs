using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 碰撞体形状类型。
    /// Collider shape type.
    /// コライダー形状タイプ。
    /// </summary>
    public enum Liquid2DColliderShape : byte
    {
        /// <summary>圆。 // Circle. // 円。</summary>
        Circle = 0,
        /// <summary>有向矩形盒（可旋转 OBB）。 // Oriented box (rotatable OBB). // 有向ボックス（回転可能 OBB）。</summary>
        Box = 1,
        /// <summary>胶囊（沿局部 X 轴的线段 + 半径）。 // Capsule (segment along local X + radius). // カプセル（ローカルX軸の線分 + 半径）。</summary>
        Capsule = 2,
        /// <summary>凸多边形（实心，把粒子推到外侧）。 // Convex polygon (solid, pushes particles outward). // 凸多角形（中実、粒子を外へ押す）。</summary>
        Polygon = 3,
        /// <summary>边线段链（开放折线，薄壁双面阻挡）。 // Edge chain (open polyline, two-sided thin barrier). // エッジチェーン（開いた折れ線、両面の薄壁）。</summary>
        EdgeChain = 4,
        /// <summary>内边界盒（粒子不能逃出，推粒子到内侧）。 // Bounds box (particles cannot escape; pushes particles inward). // 境界ボックス（粒子が脱出不可、内側へ押し戻す）。</summary>
        BoundsBox = 5,
        /// <summary>实心区域，可以凹、带洞、分成几块（粒子推到外侧）。只由 <see cref="Liquid2DUnityCollider"/> 生成，顶点的排列见 <see cref="Liquid2DColliderMath"/>.AddSolid。 // Solid region that may be concave, have holes or consist of several parts (pushes particles outward). Made only by <see cref="Liquid2DUnityCollider"/>; for the layout of its vertices see <see cref="Liquid2DColliderMath"/>.AddSolid. // 中実領域。凹・穴あり・複数部分も可（粒子を外へ押す）。<see cref="Liquid2DUnityCollider"/> だけが生成し、頂点の並びは <see cref="Liquid2DColliderMath"/>.AddSolid を参照。</summary>
        Solid = 6,
    }

    /// <summary>
    /// 碰撞体的 blittable 描述，供 Burst Job 读取。多边形/边链的顶点存于共享 points 数组（世界坐标）。
    /// Blittable collider description for Burst jobs. Polygon/edge-chain vertices live in a shared points array (world space).
    /// Burst Job 用の blittable コライダー記述。多角形/エッジチェーンの頂点は共有 points 配列（ワールド座標）に格納。
    /// </summary>
    public struct Liquid2DColliderData
    {
        /// <summary>形状类型。 // Shape type. // 形状タイプ。</summary>
        public Liquid2DColliderShape Shape;

        /// <summary>世界中心。 // World center. // ワールド中心。</summary>
        public float2 Center;

        /// <summary>盒：半尺寸(x,y)；胶囊：x=半长。 // Box: half-size(x,y); Capsule: x=half-length. // ボックス：半サイズ；カプセル：x=半長。</summary>
        public float2 Size;

        /// <summary>旋转（弧度）。 // Rotation (radians). // 回転（ラジアン）。</summary>
        public float Rotation;

        /// <summary>圆/胶囊半径；多边形/边链的外扩半径（0 = 不外扩）。 // Circle/capsule radius; expansion radius of a polygon/edge chain (0 = none). // 円/カプセル半径。多角形/エッジでは拡張半径（0 = なし）。</summary>
        public float Radius;

        /// <summary>多边形/边链顶点在共享数组的起始索引。 // Start index of polygon/edge vertices in the shared array. // 多角形/エッジ頂点の共有配列内開始インデックス。</summary>
        public int PointStart;

        /// <summary>多边形/边链顶点数。 // Polygon/edge vertex count. // 多角形/エッジ頂点数。</summary>
        public int PointCount;

        /// <summary>是否动态（接收流体反作用冲量，参与双向耦合）。 // Whether dynamic (receives fluid reaction impulse). // 動的か（流体の反作用力積を受ける）。</summary>
        public byte Dynamic;

        /// <summary>动态体在冲量累积数组中的索引（dynamic==0 时为 -1）。 // Index into the impulse-accumulation array (-1 when not dynamic). // 力積累積配列内のインデックス。</summary>
        public int BodyIndex;

        /// <summary>作用的目标粒子组位掩码：第 g 位为 1 表示作用于组 g（由 nameTag 列表逐个解析组 id 后 OR 得到）。int 掩码上限 32 组。 // Target particle-group bitmask: bit g set = acts on group g (OR-ed from the nameTag list). Caps at 32 groups. // 対象グループのビットマスク：ビット g が 1 でグループ g に作用。最大 32 グループ。</summary>
        public int GroupMask;

        /// <summary>1=作用于全部粒子（空 nameTag 列表）；0=仅作用于 GroupMask 命中位的粒子组。 // 1 = affects all particles (empty nameTag list); 0 = only groups whose bit is set in GroupMask. // 1=全粒子、0=GroupMask 該当ビットのグループのみ。</summary>
        public byte MatchAll;

        /// <summary>
        /// 碰撞交互模式（0=Push 推离，1=Submerge 淹没）。
        /// Collision interaction mode (0=Push, 1=Submerge).
        /// 衝突相互作用モード（0=Push 押し出し、1=Submerge 水没）。
        /// </summary>
        public byte ColliderMode;

        /// <summary>
        /// 淹没模式：位移耦合强度 k∈[0,1]。把覆盖粒子推向碰撞器速度的反方向（让水绕过物体回流、完成位置交换），随碰撞器速度从 0 渐入（静止不扰动流体），纯耗散保持稳定。
        /// Submerge: displacement-coupling strength k∈[0,1]. Pushes covered particles toward the OPPOSITE of the collider's velocity (fluid flows around the body — position exchange), ramped in by collider speed (a still collider doesn't disturb fluid); purely dissipative, stable.
        /// 水没：変位結合強度 k∈[0,1]。覆う粒子をコライダー速度の逆方向へ押し（物体を回り込み回流・位置交換）、速度で 0 から漸入（静止時は不擾乱）。純散逸で安定。
        /// </summary>
        public float SubmergeCoupling;

        /// <summary>
        /// 淹没模式：飞溅强度。碰撞器速度超过 <see cref="SubmergeSplashThreshold"/> 后，沿其速度反方向非线性注入额外速度产生喷溅（向下砸水→水往上溅）。仅高速瞬态生效。
        /// Submerge: splash strength. Above <see cref="SubmergeSplashThreshold"/>, injects extra velocity nonlinearly OPPOSITE to the collider's velocity to create a spray (slam down → spray up). Only the transient high-speed regime.
        /// 水没：水しぶき強度。<see cref="SubmergeSplashThreshold"/> 超過時、速度の逆方向へ非線形に追加速度を注入し飛沫を生成（下方衝突で上へ）。高速瞬間のみ。
        /// </summary>
        public float SubmergeSplashStrength;

        /// <summary>
        /// 淹没模式：飞溅起始速度阈值（世界单位/秒）。同时作为速度耦合渐入的参考速度（速度达此值时耦合到满）。
        /// Submerge: splash onset speed threshold (world units/s). Also the reference speed for ramping in the velocity coupling (coupling reaches full at this speed).
        /// 水没：飛沫開始の速度閾値（ワールド単位/秒）。速度結合の漸入参照速度でもある（この速度で結合が満に）。
        /// </summary>
        public float SubmergeSplashThreshold;

        /// <summary>
        /// 淹没模式：飞溅强度从 0 增至满的速度区间（世界单位/秒），自阈值起算。
        /// Submerge: speed range (world units/s) over which splash ramps from 0 to full, measured from the threshold.
        /// 水没：飛沫が 0 から満まで増える速度区間（ワールド単位/秒、閾値から）。
        /// </summary>
        public float SubmergeSplashRange;

        /// <summary>
        /// 淹没模式：施力流体密度阈值（相对静止密度的比例）。仅对 SPH 密度高于此值的粒子施加壳层位移/飞溅力，避免在空中弹飞孤立低密度水滴。0=不过滤。
        /// Submerge: fluid-density threshold (fraction of rest density). Only particles whose SPH density exceeds this get the shell displacement/splash force, so isolated low-density droplets aren't flung in the air. 0 = no filtering.
        /// 水没：施力する流体密度閾値（静止密度比）。SPH 密度がこれを超える粒子のみ殻層力を受ける。0=無効。
        /// </summary>
        public float SubmergeFluidDensityThreshold;

        /// <summary>
        /// 淹没模式：该动态体上一帧的「内部覆盖率」(0~1，由桥接器回填，每帧由 <see cref="Liquid2DColliderRegistry"/> 写入)。表示碰撞器被流体包裹的程度（≈1 为几乎全部覆盖）。
        /// 求解器据此门控「给四周流体施加位移/飞溅力」——只有碰撞器几乎被流体覆盖（真正在水里）时才施力，避免在空中把四周飞散的零散流体错误弹飞。静态碰撞器（无力接收者）恒为 1。
        /// Submerge: this dynamic body's last-frame interior-coverage fraction (0~1, fed back by the bridge, written each frame by <see cref="Liquid2DColliderRegistry"/>). How enveloped the collider is by fluid (≈1 = almost fully covered).
        /// The solver gates the "displacement/splash force on surrounding fluid" by it — force is applied only when the collider is almost fully covered (truly in water), avoiding flinging scattered fluid in the air. Static colliders (no force receiver) stay 1.
        /// 水没：当該動的体の前フレーム内部被覆率（0~1、ブリッジが回填、毎フレーム <see cref="Liquid2DColliderRegistry"/> が書込み）。≈1 でほぼ全被覆。求解器が四周施力をゲート。静的コライダーは 1。
        /// </summary>
        public float SubmergeCoverage;

        /// <summary>
        /// 碰撞器线速度（世界空间），由 <see cref="Liquid2DCollider.ComputeVelocity"/> 每帧计算。淹没模式据此判断碰撞器是否在排开流体。
        /// Collider linear velocity (world space), computed each frame by <see cref="Liquid2DCollider.ComputeVelocity"/>. Submerge mode uses it to decide whether the collider is displacing fluid.
        /// コライダー線速度（ワールド空間）。<see cref="Liquid2DCollider.ComputeVelocity"/> が毎フレーム計算。水没モードで流体排除の判定に使用。
        /// </summary>
        public float2 Velocity;

        /// <summary>
        /// 世界包围盒（已留余量），求解器先比它再细算。由 <see cref="Liquid2DColliderRegistry"/> 每步填写，写在这里的值会被覆盖。
        /// World bounding box (with a small margin) that the solvers test first. Written every step by <see cref="Liquid2DColliderRegistry"/>; values set elsewhere are overwritten.
        /// ワールド境界ボックス（余白込み）。ソルバーが最初に判定する。<see cref="Liquid2DColliderRegistry"/> が毎ステップ書き込む。
        /// </summary>
        public float2 BoundsLower;
        /// <inheritdoc cref="BoundsLower"/>
        public float2 BoundsUpper;

        /// <summary>
        /// 边链超过 16 段时，每 16 段有一个小包围盒。这里是它们在共享顶点数组里的起始下标（下界、上界各占一个 float2），0 = 没有。由 <see cref="Liquid2DColliderRegistry"/> 填写。
        /// An edge chain of more than 16 segments has a small bounding box per 16 of them. This is where they start in the shared points array (lower and upper corner), 0 = none. Written by <see cref="Liquid2DColliderRegistry"/>.
        /// 16 本を超えるエッジチェーンは 16 本ごとに小境界ボックスを持つ。共有頂点配列内の開始インデックス（下限と上限）。0 = なし。<see cref="Liquid2DColliderRegistry"/> が書き込む。
        /// </summary>
        public int EdgeBlockStart;

        /// <summary>Unity 物理形状对应的形状类型。 // The shape type matching a Unity physics shape. // Unity の物理形状に対応する形状タイプ。</summary>
        internal static Liquid2DColliderShape ShapeOf(PhysicsShapeType2D type) => type switch
        {
            PhysicsShapeType2D.Circle => Liquid2DColliderShape.Circle,
            PhysicsShapeType2D.Capsule => Liquid2DColliderShape.Capsule,
            PhysicsShapeType2D.Polygon => Liquid2DColliderShape.Polygon,
            _ => Liquid2DColliderShape.EdgeChain,
        };

        /// <summary>
        /// 由世界坐标的顶点写成碰撞体描述。顶点先加在 <paramref name="points"/> 末尾（从 <paramref name="start"/> 起）；圆（1 个顶点）和胶囊（2 个）换算成中心、半长和角度，它们的顶点随后移除。
        /// Describes a shape by its world-space vertices, which must already be at the end of <paramref name="points"/> (from <paramref name="start"/>). Circles (1 vertex) and capsules (2) are turned into center, half-length and angle, and their vertices removed again.
        /// ワールド座標の頂点からコライダー記述を作る。頂点は <paramref name="points"/> の末尾（<paramref name="start"/> 以降）に追加しておく。円（1 頂点）とカプセル（2 頂点）は中心・半長・角度に換算し、頂点は取り除く。
        /// </summary>
        internal static Liquid2DColliderData FromVertices(Liquid2DColliderShape shape, float radius, List<float2> points, int start)
        {
            var data = new Liquid2DColliderData { Shape = shape, Radius = radius };
            if (shape == Liquid2DColliderShape.Circle || shape == Liquid2DColliderShape.Capsule)
            {
                float2 a = points[start], b = points[points.Count - 1], dir = b - a;
                data.Center = (a + b) * 0.5f;
                data.Size = new float2(math.length(dir) * 0.5f, 0f);
                data.Rotation = math.atan2(dir.y, dir.x);
                points.RemoveRange(start, points.Count - start);
                return data;
            }
            data.PointStart = start;
            data.PointCount = points.Count - start;
            return data;
        }
    }

    /// <summary>
    /// 扁平化后的碰撞体集合，按值传入求解 Job。
    /// Flattened collider set, passed by value into solve jobs.
    /// 平坦化されたコライダー集合。解法 Job に値渡しします。
    /// </summary>
    public struct Liquid2DColliderBuffer
    {
        [ReadOnly] public NativeArray<Liquid2DColliderData> Colliders;
        [ReadOnly] public NativeArray<float2> Points; // 多边形/边链共享顶点。 // shared polygon/edge vertices. // 共有頂点。

        public bool IsCreated => Colliders.IsCreated;
        public int Count => Colliders.IsCreated ? Colliders.Length : 0;
    }
}
