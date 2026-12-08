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
        // 运行时缓存（从 EdgeCollider2D 复制）。 // Runtime cache (copied from EdgeCollider2D). // 実行時キャッシュ（EdgeCollider2D からコピー）。
        private Vector2[] _cachedPoints;
        private float _cachedEdgeRadius;

        public override Liquid2DColliderShape Shape => Liquid2DColliderShape.EdgeChain;

        private void Awake()
        {
            // EdgeCollider2D is kept: [RequireComponent] makes Destroy fail in builds (it only logged an error).
            CachePointsFromEdge();
        }

        protected override void OnEnable()
        {
#if UNITY_EDITOR
            // 编辑器模式每次启用时重新读取，支持在 Play 模式下实时修改 EdgeCollider2D 顶点。
            // Re-cache in editor on each enable so EdgeCollider2D edits during Play are reflected immediately.
            // エディターでは毎回有効化時に再読み込みし、Play 中の EC2D 編集をリアルタイムに反映します。
            CachePointsFromEdge();
#endif
            base.OnEnable();
        }

        private void CachePointsFromEdge()
        {
            var ec = GetComponent<EdgeCollider2D>();
            if (!ec) return;
            _cachedPoints = ec.points;
            _cachedEdgeRadius = ec.edgeRadius;
        }

        public override void Fill(ref Liquid2DColliderData data, List<float2> pointsAccum)
        {
            data.Shape = Liquid2DColliderShape.EdgeChain;
            data.Center = WorldCenter;
            data.PointStart = pointsAccum.Count;

            // 声明提到 #if 之前，两分支只做赋值；否则 #else（打包）分支会读取仅在编辑器分支声明的变量，导致 CS0103 编译错误。
            // Declare before the #if so both branches only assign; otherwise the #else (player build) branch reads identifiers
            // declared only in the editor branch — a hard CS0103 compile error.
            // 宣言を #if の前に出す。さもないと #else（ビルド）分岐がエディター分岐のみで宣言された変数を読み CS0103 になる。
            Vector2[] pts;
            float edgeRadius;
#if UNITY_EDITOR
            // 编辑器中直接读，以响应顶点拖拽和 edgeRadius 修改。 // Read directly in editor to reflect vertex/radius edits live.
            var ec = GetComponent<EdgeCollider2D>();
            pts = ec ? ec.points : _cachedPoints;
            edgeRadius = ec ? ec.edgeRadius : _cachedEdgeRadius;
#else
            pts = _cachedPoints;
            edgeRadius = _cachedEdgeRadius;
#endif
            data.Radius = edgeRadius;

            int n = pts?.Length ?? 0;
            if (pts != null)
            {
                for (int i = 0; i < n; i++)
                {
                    Vector3 w = CachedTransform.TransformPoint(pts[i]);
                    pointsAccum.Add(new float2(w.x, w.y));
                }
            }

            data.PointCount = n;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            var ec = GetComponent<EdgeCollider2D>();
            Vector2[] pts = ec ? ec.points : _cachedPoints;
            if (pts == null || pts.Length < 2) return;
            Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.6f);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 a = transform.TransformPoint(pts[i]);
                Vector3 b = transform.TransformPoint(pts[i + 1]);
                Gizmos.DrawLine(a, b);
            }
        }
#endif
    }
}
