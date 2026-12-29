using System.Collections.Generic;
using Fs.Liquid2D.Localization;
using Unity.Mathematics;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 一块实心形状的区域，跟着物体移动、旋转、缩放。<see cref="Liquid2DDeadZone"/> 与 <see cref="Liquid2DSensor"/> 的共同部分：形状的设置、换算成世界坐标、画轮廓。
    /// An area with a solid shape that moves, rotates and scales with its object. The common part of <see cref="Liquid2DDeadZone"/> and <see cref="Liquid2DSensor"/>: shape settings, conversion to world space and drawing the outline.
    /// 中実形状の領域。オブジェクトの移動・回転・スケールに追従する。<see cref="Liquid2DDeadZone"/> と <see cref="Liquid2DSensor"/> の共通部分：形状の設定、ワールド座標への変換、輪郭の描画。
    /// </summary>
    public abstract class Liquid2DZone : MonoBehaviour
    {
        /// <summary>
        /// 区域支持的形状（实心形状子集）。 // Solid shapes supported by a zone. // 領域がサポートする形状。
        /// </summary>
        public enum ZoneShape
        {
            /// <summary>有向矩形盒。 // Oriented box. // 有向ボックス。</summary>
            Box = 0,
            /// <summary>圆。 // Circle. // 円。</summary>
            Circle = 1,
            /// <summary>胶囊。 // Capsule. // カプセル。</summary>
            Capsule = 2,
            /// <summary>凸多边形。 // Convex polygon. // 凸多角形。</summary>
            Polygon = 3,
        }

        [SerializeField, LocalizationTooltip(
             "区域的形状。",
             "Shape of the area.",
             "領域の形状。")]
        private ZoneShape shape = ZoneShape.Box;

        [SerializeField, LocalizationTooltip(
             "盒尺寸（全尺寸，受物体缩放影响）。仅 Box 形状使用。",
             "Box size (full size, scaled by transform). Used by Box shape only.",
             "ボックスサイズ（全サイズ、スケール影響）。Box 形状のみ使用。")]
        private Vector2 size = new Vector2(2f, 2f);

        [SerializeField, Min(0f), LocalizationTooltip(
             "半径（受物体缩放影响）。Circle / Capsule 形状使用。",
             "Radius (scaled by transform). Used by Circle / Capsule shapes.",
             "半径（スケール影響）。Circle / Capsule 形状で使用。")]
        private float radius = 1f;

        [SerializeField, Min(0f), LocalizationTooltip(
             "胶囊线段全长（沿局部 X 轴）。仅 Capsule 形状使用。",
             "Capsule segment full length (along local X). Used by Capsule shape only.",
             "カプセル線分の全長（ローカル X 軸）。Capsule 形状のみ使用。")]
        private float length = 2f;

        [SerializeField, LocalizationTooltip(
             "局部顶点（按顺序，凸多边形）。仅 Polygon 形状使用。",
             "Local vertices (in order, convex polygon). Used by Polygon shape only.",
             "ローカル頂点（順序通り、凸多角形）。Polygon 形状のみ使用。")]
        private Vector2[] points;

        private Transform _cachedTransform;

        private float2 WorldCenter => new float2(_cachedTransform.position.x, _cachedTransform.position.y);
        private float ZRotationRadians => Liquid2DCollider.PlanarAngle(_cachedTransform);

        protected virtual void OnEnable()
        {
            _cachedTransform = transform;
        }

        /// <summary>
        /// 把当前世界状态写入 blittable 形状描述；多边形把世界顶点追加到 pointsAccum 并设置 pointStart/pointCount。
        /// 刚体开了 Interpolate 或 Extrapolate 时，写的是物理位置，不是画面上的位置。
        /// 写法对齐对应的 <see cref="Liquid2DCollider"/> 子类（Box/Circle/Capsule/Polygon）。
        /// Write the current world state into the blittable shape description; polygon appends world vertices to
        /// pointsAccum and sets pointStart/pointCount. Mirrors the matching <see cref="Liquid2DCollider"/> subclasses.
        /// On a rigidbody with Interpolate or Extrapolate on, this is the physics pose, not the drawn one.
        /// 現在のワールド状態を blittable 形状記述に書き込みます。Interpolate / Extrapolate がオンの剛体では、描画姿勢ではなく物理姿勢を書き込みます。
        /// </summary>
        public void Fill(ref Liquid2DColliderData data, List<float2> pointsAccum)
        {
            if (!_cachedTransform) _cachedTransform = transform; // 编辑模式预览时没有 OnEnable。 // No OnEnable in an edit-mode preview. // 編集モードのプレビューでは OnEnable がない。
            var pose = Liquid2DCollider.PoseFix.Of(this);
            // Circle/Capsule 仅按 lossyScale.x 缩放（假设 XY 均匀缩放）：非均匀缩放（sx≠sy）下 Y 被忽略，区域形状与可视不符——请保持均匀缩放。Box 正确使用 x 与 y。
            // Circle/Capsule scale by lossyScale.x only (assume uniform XY scale): under non-uniform scale (sx≠sy) Y is ignored and the shape won't match the visual — keep scale uniform. Box correctly uses both x and y. // Circle/Capsule は lossyScale.x のみ（均一前提）。
            Vector3 ls = _cachedTransform.lossyScale;
            float scale = Mathf.Abs(ls.x);

            switch (shape)
            {
                case ZoneShape.Circle:
                    data.Shape = Liquid2DColliderShape.Circle;
                    data.Center = WorldCenter;
                    data.Radius = radius * scale;
                    break;

                case ZoneShape.Capsule:
                    data.Shape = Liquid2DColliderShape.Capsule;
                    data.Center = WorldCenter;
                    data.Rotation = ZRotationRadians;
                    data.Size = new float2(0.5f * length * scale, 0f);
                    data.Radius = radius * scale;
                    break;

                case ZoneShape.Polygon:
                    data.Shape = Liquid2DColliderShape.Polygon;
                    data.Center = WorldCenter;
                    data.PointStart = pointsAccum.Count;
                    int n = points?.Length ?? 0;
                    if (points != null)
                    {
                        for (int i = 0; i < n; i++)
                        {
                            Vector3 w = _cachedTransform.TransformPoint(points[i]);
                            pointsAccum.Add(pose.Apply(new float2(w.x, w.y)));
                        }
                    }
                    data.PointCount = n;
                    break;

                default: // Box
                    data.Shape = Liquid2DColliderShape.Box;
                    data.Center = WorldCenter;
                    data.Rotation = ZRotationRadians;
                    data.Size = new float2(0.5f * size.x * Mathf.Abs(ls.x), 0.5f * size.y * Mathf.Abs(ls.y));
                    break;
            }
            data.Center = pose.Apply(data.Center);
            data.Rotation += pose.Angle;
        }

#if UNITY_EDITOR
        /// <summary>用当前的 Gizmos 颜色画出轮廓。 // Draws the outline in the current Gizmos color. // 現在の Gizmos の色で輪郭を描く。</summary>
        protected void DrawOutline()
        {
            switch (shape)
            {
                case ZoneShape.Circle:
                {
                    float scale = Mathf.Abs(transform.lossyScale.x);
                    Gizmos.DrawWireSphere(transform.position, radius * scale);
                    break;
                }
                case ZoneShape.Capsule:
                {
                    Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one * Mathf.Abs(transform.lossyScale.x));
                    float hl = 0.5f * length;
                    Gizmos.DrawWireSphere(new Vector3(-hl, 0f, 0f), radius);
                    Gizmos.DrawWireSphere(new Vector3(hl, 0f, 0f), radius);
                    Gizmos.DrawLine(new Vector3(-hl, radius, 0f), new Vector3(hl, radius, 0f));
                    Gizmos.DrawLine(new Vector3(-hl, -radius, 0f), new Vector3(hl, -radius, 0f));
                    Gizmos.matrix = Matrix4x4.identity;
                    break;
                }
                case ZoneShape.Polygon:
                {
                    if (points == null || points.Length < 2) break;
                    int n = points.Length;
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 a = transform.TransformPoint(points[i]);
                        Vector3 b = transform.TransformPoint(points[(i + 1) % n]);
                        Gizmos.DrawLine(a, b);
                    }
                    break;
                }
                default: // Box
                {
                    Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale);
                    Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, size.y, 0f));
                    Gizmos.matrix = Matrix4x4.identity;
                    break;
                }
            }
        }
#endif
    }
}
