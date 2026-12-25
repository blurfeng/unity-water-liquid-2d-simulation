using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 基于 <see cref="EdgeCollider2D"/> 的流体边线碰撞体。在 Unity 编辑器中通过 EdgeCollider2D 组件的场景视图工具
    /// 可视化编辑边线路径。EdgeCollider2D 本身照常参与 Unity 物理；只想挡流体时，把它设为 Trigger 或禁用即可（边线仍然生效）。
    /// Fluid edge collider backed by <see cref="EdgeCollider2D"/>. The edge path is visually edited via EdgeCollider2D's
    /// scene-view gizmo in the Unity Editor. The EdgeCollider2D itself still takes part in Unity physics; to block only the
    /// liquid, make it a trigger or disable it (the liquid edge keeps working).
    /// <see cref="EdgeCollider2D"/> を使った流体エッジコライダー。エッジパスはエディター内で EC2D のシーンビューツールで編集。
    /// EdgeCollider2D 自体は通常どおり Unity 物理に参加します。流体だけを止めたい場合は Trigger にするか無効化してください（エッジは引き続き有効）。
    /// </summary>
    [AddComponentMenu("Liquid 2D/Colliders/Liquid 2D Edge Collider")]
    [RequireComponent(typeof(EdgeCollider2D))]
    public class Liquid2DEdgeCollider : Liquid2DCollider
    {
        // 读顶点用的复用列表（只在主线程用）。 // Reused list for reading the points (main thread only). // 頂点読み取り用の再利用リスト。
        private static readonly List<Vector2> _points = new List<Vector2>();

        // EdgeCollider2D is kept in builds: [RequireComponent] makes Destroy fail there (it only logged an error).
        private EdgeCollider2D _edge;

        public override Liquid2DColliderShape Shape => Liquid2DColliderShape.EdgeChain;

        public override void Fill(ref Liquid2DColliderData data, List<float2> pointsAccum)
        {
            data.Shape = Liquid2DColliderShape.EdgeChain;
            data.Center = WorldCenter;
            data.PointStart = pointsAccum.Count;

            // 每步直接读，运行时改 points / edgeRadius / offset 立即生效（编辑器与打包后一致）；GetPoints(List) 不产生 GC。
            // Read every step, so runtime edits to points / edgeRadius / offset apply at once (same in the editor and in
            // builds); GetPoints(List) does not allocate.
            // 毎ステップ直接読むため、実行時の points / edgeRadius / offset の変更が即座に反映されます（GC なし）。
            if (!_edge && !TryGetComponent(out _edge)) return;
            data.Radius = _edge.edgeRadius;

            Vector2 offset = _edge.offset;
            int n = _edge.GetPoints(_points);
            for (int i = 0; i < n; i++)
            {
                Vector3 w = CachedTransform.TransformPoint(_points[i] + offset);
                pointsAccum.Add(new float2(w.x, w.y));
            }

            data.PointCount = n;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            var ec = GetComponent<EdgeCollider2D>();
            if (!ec) return;
            Vector2[] pts = ec.points;
            Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.6f);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = transform.TransformPoint(pts[i] + ec.offset);
                Vector3 b = transform.TransformPoint(pts[i + 1] + ec.offset);
                Gizmos.DrawLine(a, b);
            }
        }
#endif
    }
}
