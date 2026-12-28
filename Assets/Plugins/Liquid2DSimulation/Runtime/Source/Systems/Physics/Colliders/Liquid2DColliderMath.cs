using System.Collections.Generic;
using Unity.Collections;
using static Unity.Mathematics.math;
using float2 = Unity.Mathematics.float2;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 碰撞体投影数学：把粒子（预测位置）推出碰撞体表面。所有方法 Burst 友好（无托管、无分配）。
    /// Collider projection math: push a particle (predicted position) out of a collider surface. All methods are
    /// Burst-friendly (no managed state, no allocation).
    /// コライダー投影の数学：粒子（予測位置）をコライダー表面の外へ押し出します。すべて Burst 対応（マネージド/割り当てなし）。
    /// </summary>
    public static class Liquid2DColliderMath
    {
        /// <summary>
        /// 计算碰撞体形状的世界面积（2D，用作浮力体积）。数据为世界量（Size 为半尺寸、Radius 为半径，多边形顶点为世界坐标）。
        /// 边链（开放折线）无面积返回 0。仅托管侧调用（非 Burst Job），故用 List 承载多边形顶点。
        /// World-space area of a collider shape (2D, used as buoyancy volume). Data is world-space (Size = half-size, Radius =
        /// radius, polygon vertices in world coords). Edge chains (open polylines) have no area → 0. Managed-side only.
        /// コライダー形状の世界面積（2D、浮力体積用）。エッジチェーンは 0。
        /// </summary>
        public static float ComputeArea(in Liquid2DColliderData c, List<float2> points)
        {
            switch (c.Shape)
            {
                case Liquid2DColliderShape.Circle: return PI * c.Radius * c.Radius;
                case Liquid2DColliderShape.Box:
                case Liquid2DColliderShape.BoundsBox: return 4f * c.Size.x * c.Size.y;
                case Liquid2DColliderShape.Capsule: return 4f * c.Size.x * c.Radius + PI * c.Radius * c.Radius;
                case Liquid2DColliderShape.Polygon: return PolygonArea(points, c.PointStart, c.PointCount, c.Radius);
                case Liquid2DColliderShape.Solid: return points[c.PointStart + 4].x; // 分带时算好的，见 AddSolid。 // Worked out in advance; see AddSolid. // 帯分割時に計算済み（AddSolid を参照）。
                default: return 0f; // EdgeChain：无面积。 // no area. // 面積なし。
            }
        }

        // 多边形的面积，加上外扩的一圈。 // Area of the polygon plus the ring added by its radius. // 多角形の面積 + 拡張半径の帯。
        private static float PolygonArea(List<float2> pts, int start, int count, float radius)
        {
            if (pts == null || count < 3) return 0f;
            float a = 0f, perimeter = 0f;
            for (int i = 0; i < count; i++)
            {
                float2 p0 = pts[start + i];
                float2 p1 = pts[start + ((i + 1) % count)];
                a += p0.x * p1.y - p1.x * p0.y;
                perimeter += distance(p0, p1);
            }
            return 0.5f * abs(a) + radius * (perimeter + PI * radius); // 鞋带公式（绝对值，朝向无关）。 // shoelace (absolute, orientation-independent). // 靴ひも公式。
        }

        /// <summary>形状的世界包围盒。 // World bounding box of a shape. // 形状のワールド境界ボックス。</summary>
        internal static void ComputeBounds(in Liquid2DColliderData c, in NativeArray<float2> points, out float2 lower, out float2 upper)
        {
            if (c.Shape == Liquid2DColliderShape.Solid) { lower = points[c.PointStart + 2]; upper = points[c.PointStart + 3]; return; } // 分带时算好的，见 AddSolid。 // Worked out in advance; see AddSolid. // 帯分割時に計算済み（AddSolid を参照）。
            if (c.Shape == Liquid2DColliderShape.Polygon || c.Shape == Liquid2DColliderShape.EdgeChain)
            {
                lower = float.MaxValue; upper = float.MinValue;
                for (int i = c.PointStart; i < c.PointStart + c.PointCount; i++) { lower = min(lower, points[i]); upper = max(upper, points[i]); }
                lower -= c.Radius; upper += c.Radius; // 外扩半径。 // The shape's own expansion radius. // 拡張半径。
                return;
            }
            float2 half = c.Radius;
            if (c.Shape != Liquid2DColliderShape.Circle)
            {
                float cs = abs(cos(c.Rotation)), sn = abs(sin(c.Rotation));
                float2 size = abs(c.Size); // 尺寸填成负数时投影仍会碰到粒子，不能让上下界颠倒。 // A negative size still touches particles in the projection, so the corners must not swap. // 負のサイズでも投影は粒子に当たるため、上下限を逆転させない。
                half = c.Shape == Liquid2DColliderShape.Capsule
                    ? new float2(cs, sn) * size.x + c.Radius
                    : new float2(cs * size.x + sn * size.y, sn * size.x + cs * size.y);
            }
            lower = c.Center - half; upper = c.Center + half;
        }

        /// <summary>长的边链每多少段带一个小包围盒。须与 compute 的 EDGE_BLOCK 一致。 // Segments per small bounding box of a long edge chain. Must match EDGE_BLOCK in the compute shader. // 長いエッジチェーンの小境界ボックス 1 個あたりの線分数。compute の EDGE_BLOCK と一致させる。</summary>
        internal const int EdgeBlock = 16;

        /// <summary>
        /// 包围盒放大一点，抵消浮点误差（约 80 个最小间隔），保证按它排除掉的都是本来就碰不到的。
        /// Grows a bounding box a little to cover floating-point error (about 80 ulps), so that whatever it rejects could not have been touched anyway.
        /// 浮動小数点誤差（約 80 ulp）を吸収するため境界ボックスを少し広げる。除外されるのは元々触れないものだけになる。
        /// </summary>
        internal static void Pad(ref float2 lower, ref float2 upper)
        {
            float margin = 1e-5f * (cmax(abs(lower)) + cmax(abs(upper)));
            lower -= margin; upper += margin;
        }

        /// <summary>
        /// 计算把位置 p（半径 particleRadius）推出碰撞体所需的修正向量与表面外法线。
        /// Compute the correction vector and outward surface normal needed to push position p (radius particleRadius) out of the collider.
        /// 位置 p（半径 particleRadius）をコライダーの外へ押し出す補正ベクトルと外向き法線を計算します。
        /// </summary>
        /// <returns>是否发生穿透（true 时 correction/normal 有效）。 // whether penetrating. // 貫通したか。</returns>
        public static bool Project(in Liquid2DColliderData c, in NativeArray<float2> points,
            float2 p, float particleRadius, out float2 correction, out float2 normal)
        {
            switch (c.Shape)
            {
                case Liquid2DColliderShape.Circle: return ProjectCircle(c, p, particleRadius, out correction, out normal);
                case Liquid2DColliderShape.Box: return ProjectBox(c, p, particleRadius, out correction, out normal);
                case Liquid2DColliderShape.Capsule: return ProjectCapsule(c, p, particleRadius, out correction, out normal);
                case Liquid2DColliderShape.Polygon: return ProjectPolygon(c, points, p, particleRadius, out correction, out normal);
                case Liquid2DColliderShape.EdgeChain: return ProjectEdgeChain(c, points, p, particleRadius, out correction, out normal);
                case Liquid2DColliderShape.Solid: return ProjectSolid(c, points, p, particleRadius, out correction, out normal);
                case Liquid2DColliderShape.BoundsBox: return ProjectBoundsBox(c, p, particleRadius, out correction, out normal);
                default: correction = float2.zero; normal = float2.zero; return false;
            }
        }

        private static bool ProjectCircle(in Liquid2DColliderData c, float2 p, float pr, out float2 correction, out float2 normal)
        {
            float2 d = p - c.Center;
            float distSq = lengthsq(d);
            float minD = c.Radius + pr;
            if (distSq >= minD * minD) { correction = float2.zero; normal = float2.zero; return false; }
            float dist = sqrt(distSq);
            normal = dist > 1e-6f ? d / dist : new float2(0f, 1f);
            correction = normal * (minD - dist);
            return true;
        }

        private static bool ProjectBox(in Liquid2DColliderData c, float2 p, float pr, out float2 correction, out float2 normal)
        {
            float cs = cos(c.Rotation), sn = sin(c.Rotation);
            float2 d = p - c.Center;
            float2 local = new float2(d.x * cs + d.y * sn, -d.x * sn + d.y * cs); // R^T * d
            float2 half = c.Size;
            float2 cl = clamp(local, -half, half);
            float2 diff = local - cl;
            float distSq = lengthsq(diff);

            float2 nLocal, corrLocal;
            if (distSq > 1e-12f)
            {
                if (distSq >= pr * pr) { correction = float2.zero; normal = float2.zero; return false; }
                float dist = sqrt(distSq);
                nLocal = diff / dist;
                corrLocal = nLocal * (pr - dist);
            }
            else
            {
                // 圆心在盒内部，沿最小穿透轴推出。 // Center inside the box; push out along the min-penetration axis. // 中心がボックス内部、最小貫通軸で押し出す。
                float dx = half.x - abs(local.x);
                float dy = half.y - abs(local.y);
                if (dx < dy)
                {
                    float sx = local.x >= 0f ? 1f : -1f;
                    nLocal = new float2(sx, 0f);
                    corrLocal = nLocal * (dx + pr);
                }
                else
                {
                    float sy = local.y >= 0f ? 1f : -1f;
                    nLocal = new float2(0f, sy);
                    corrLocal = nLocal * (dy + pr);
                }
            }

            correction = new float2(corrLocal.x * cs - corrLocal.y * sn, corrLocal.x * sn + corrLocal.y * cs);
            normal = new float2(nLocal.x * cs - nLocal.y * sn, nLocal.x * sn + nLocal.y * cs);
            return true;
        }

        private static bool ProjectCapsule(in Liquid2DColliderData c, float2 p, float pr, out float2 correction, out float2 normal)
        {
            float cs = cos(c.Rotation), sn = sin(c.Rotation);
            float2 d = p - c.Center;
            float2 local = new float2(d.x * cs + d.y * sn, -d.x * sn + d.y * cs);
            float t = clamp(local.x, -c.Size.x, c.Size.x);
            float2 seg = new float2(t, 0f);
            float2 dl = local - seg;
            float distSq = lengthsq(dl);
            float minD = c.Radius + pr;
            if (distSq >= minD * minD) { correction = float2.zero; normal = float2.zero; return false; }
            float dist = sqrt(distSq);
            float2 nLocal = dist > 1e-6f ? dl / dist : new float2(0f, 1f);
            float2 corrLocal = nLocal * (minD - dist);
            correction = new float2(corrLocal.x * cs - corrLocal.y * sn, corrLocal.x * sn + corrLocal.y * cs);
            normal = new float2(nLocal.x * cs - nLocal.y * sn, nLocal.x * sn + nLocal.y * cs);
            return true;
        }

        private static bool ProjectPolygon(in Liquid2DColliderData c, in NativeArray<float2> points,
            float2 p, float pr, out float2 correction, out float2 normal)
        {
            int n = c.PointCount;
            if (n < 3) { correction = float2.zero; normal = float2.zero; return false; }
            int s = c.PointStart;
            pr += c.Radius; // 多边形的外扩半径（Collider2D 的 edgeRadius），一般是 0。 // The polygon's expansion radius (edgeRadius of a Collider2D), usually 0. // 多角形の拡張半径（通常 0）。

            float minDistSq = float.MaxValue;
            float2 bestClosest = p;
            for (int i = 0; i < n; i++)
            {
                float2 a = points[s + i];
                float2 b = points[s + ((i + 1) % n)];
                float2 cp = ClosestPointOnSegment(a, b, p);
                float dsq = lengthsq(p - cp);
                if (dsq < minDistSq) { minDistSq = dsq; bestClosest = cp; }
            }

            bool inside = PointInPolygon(points, s, n, p);
            float dist = sqrt(minDistSq);
            if (!inside)
            {
                if (minDistSq >= pr * pr) { correction = float2.zero; normal = float2.zero; return false; }
                normal = dist > 1e-6f ? (p - bestClosest) / dist : new float2(0f, 1f);
                correction = normal * (pr - dist);
            }
            else
            {
                normal = dist > 1e-6f ? (bestClosest - p) / dist : new float2(0f, 1f);
                correction = normal * (dist + pr);
            }
            return true;
        }

        private static bool ProjectBoundsBox(in Liquid2DColliderData c, float2 p, float pr, out float2 correction, out float2 normal)
        {
            float cs = cos(c.Rotation), sn = sin(c.Rotation);
            float2 d = p - c.Center;
            float2 local = new float2(d.x * cs + d.y * sn, -d.x * sn + d.y * cs);
            float2 effHalf = max(c.Size - pr, 0f);
            if (abs(local.x) <= effHalf.x && abs(local.y) <= effHalf.y)
            {
                correction = float2.zero; normal = float2.zero; return false;
            }
            float2 target = clamp(local, -effHalf, effHalf);
            float2 corrLocal = target - local;
            float dist = sqrt(lengthsq(corrLocal));
            float2 nLocal = dist > 1e-6f ? corrLocal / dist : new float2(0f, 1f);
            correction = new float2(corrLocal.x * cs - corrLocal.y * sn, corrLocal.x * sn + corrLocal.y * cs);
            normal = new float2(nLocal.x * cs - nLocal.y * sn, nLocal.x * sn + nLocal.y * cs);
            return true;
        }

        private static bool ProjectEdgeChain(in Liquid2DColliderData c, in NativeArray<float2> points,
            float2 p, float pr, out float2 correction, out float2 normal)
        {
            // c.radius 为边线自身的扩展半径（EdgeCollider2D.edgeRadius），0 表示无扩展。
            // c.radius is the edge's own expansion radius (EdgeCollider2D.edgeRadius); 0 means no expansion.
            // c.radius はエッジ自身の拡張半径（EdgeCollider2D.edgeRadius）、0 は拡張なし。
            float minD = c.Radius + pr;
            float minDistSq = minD * minD;
            float2 bestClosest = p;
            bool found = false;
            int last = c.PointStart + c.PointCount - 1;
            for (int start = c.PointStart, box = c.EdgeBlockStart; start < last; start += EdgeBlock, box += 2)
            {
                // 这一段的包围盒不比现在找到的近，整段跳过。 // Skip the block when its bounding box is no closer than what was found so far. // 境界ボックスが現在の最短より近くなければ区間ごと飛ばす。
                if (c.EdgeBlockStart > 0 && lengthsq(max(max(points[box] - p, p - points[box + 1]), 0f)) >= minDistSq) continue;
                for (int i = start; i < min(start + EdgeBlock, last); i++)
                {
                    float2 cp = ClosestPointOnSegment(points[i], points[i + 1], p);
                    float dsq = lengthsq(p - cp);
                    if (dsq < minDistSq) { minDistSq = dsq; bestClosest = cp; found = true; }
                }
            }
            if (!found) { correction = float2.zero; normal = float2.zero; return false; }

            float dist = sqrt(minDistSq);
            normal = dist > 1e-6f ? (p - bestClosest) / dist : new float2(0f, 1f); // 两面：粒子所在侧。 // two-sided: the side the particle is on. // 両面：粒子のいる側。
            correction = normal * (minD - dist);
            return true;
        }

        private const int _solidHeader = 5; // 须与 compute 的 SOLID_HEADER 一致。 // Must match SOLID_HEADER in the compute shader. // compute の SOLID_HEADER と一致させる。

        /// <summary>
        /// 把一圈一圈首尾相接的边（每两个顶点一条）围成的实心区域加到 <paramref name="points"/> 末尾。
        /// 地形有几千条边，所以沿长的一边切成一条条带，每带列出经过它的边（经过几带就各放一份），粒子只看自己碰得到的那几带。
        /// 排列：(带数, 1 = 沿 Y 切，顶点的 x、y 对调)，(第一带的起点, 每单位长度几带)，包围盒下界，上界，(面积, 0)，每带一个 (第一个顶点, 末尾)（相对 PointStart），然后是各带的边。
        /// Appends the solid region enclosed by loops of edges (two vertices each) to <paramref name="points"/>.
        /// A terrain has thousands of edges, so it is cut into bands along its longer side; every band lists the edges that pass through it (repeated in each), and a particle looks only at the bands within its reach.
        /// Layout: (number of bands, 1 = cut along Y with x and y of the vertices swapped), (start of the first band, bands per unit length), lower and upper corner of the bounding box, (area, 0), one (first vertex, end) per band relative to PointStart, then the edges band by band.
        /// 辺（2 頂点ずつ）の輪で囲まれた中実領域を <paramref name="points"/> の末尾に追加する。
        /// 地形は数千本の辺を持つため、長い方の軸に沿って帯に分け、各帯に通過する辺を列挙する（複数の帯を通る辺はそれぞれに入れる）。粒子は届く範囲の帯だけを見る。
        /// 並び：（帯の数、1 = Y 方向に分割し頂点の x・y を入れ替え）、（最初の帯の始点、単位長さあたりの帯数）、境界ボックスの下限、上限、（面積、0）、帯ごとの（最初の頂点、末尾）、続いて各帯の辺。
        /// </summary>
        internal static Liquid2DColliderData AddSolid(List<float2> edges, List<float2> points)
        {
            float2 lower = float.MaxValue, upper = float.MinValue;
            float area = 0f, length = 0f;
            for (int i = 0; i < edges.Count; i += 2)
            {
                float2 a = edges[i], b = edges[i + 1];
                lower = min(lower, min(a, b)); upper = max(upper, max(a, b));
                length += distance(a, b);
                a -= edges[0]; b -= edges[0]; // 离原点远时，用大坐标相乘会丢精度。 // Far from the origin, multiplying large coordinates loses precision. // 原点から遠いと大きな座標の積で精度が落ちるため。
                area += a.x * b.y - b.x * a.y;
            }
            bool swap = upper.y - lower.y > upper.x - lower.x;
            float left = swap ? lower.y : lower.x, width = max(swap ? upper.y - lower.y : upper.x - lower.x, 1e-6f);
            // 一带不窄于平均边长的一半（再窄，长边会在太多带里重复），平均每带也不少于 8 条边（再少，分带省不下什么）。 // No band is narrower than half the average edge (long edges would repeat in too many bands) or has fewer than 8 edges on average (nothing would be saved). // 帯は平均的な辺の長さの半分より狭くせず（長い辺の重複が増えるため）、1 帯あたり平均 8 辺以上とする（それ以下では効果がない）。
            int count = edges.Count / 2, bands = clamp((int)(2f * width * count / max(length, 1e-6f)), 1, max(1, count / 8));
            float scale = bands / width;

            int start = points.Count, table = start + _solidHeader;
            points.Add(new float2(bands, swap ? 1f : 0f));
            points.Add(new float2(left, scale));
            points.Add(lower);
            points.Add(upper);
            points.Add(new float2(0.5f * abs(area), 0f));
            for (int band = 0; band < bands; band++) points.Add(float2.zero);

            // 第一遍数每带有几条边，第二遍放进去。 // The first pass counts the edges of every band, the second writes them. // 1 回目で各帯の辺を数え、2 回目で書き込む。
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < edges.Count; i += 2)
                {
                    float2 a = swap ? edges[i].yx : edges[i], b = swap ? edges[i + 1].yx : edges[i + 1];
                    // 两头各多算百分之一带：求解器算带号时的舍入可能差一点，刚好在交界上的边两带都要有。 // One percent of a band extra at both ends: rounding in the solvers may differ slightly, so an edge right on a border must be in both bands. // 両端に 1% の余裕（ソルバー側の丸め差に備え、境界上の辺は両方の帯に入れる）。
                    int first = (int)clamp((min(a.x, b.x) - left) * scale - 0.01f, 0f, bands - 1), last = (int)clamp((max(a.x, b.x) - left) * scale + 0.01f, 0f, bands - 1);
                    for (int band = table + first; band <= table + last; band++)
                    {
                        float2 range = points[band];
                        if (pass > 0) { points[start + (int)range.y] = a; points[start + (int)range.y + 1] = b; }
                        points[band] = range + new float2(0f, 2f);
                    }
                }
                if (pass > 0) break;
                int end = _solidHeader + bands;
                for (int band = table; band < table + bands; band++)
                {
                    int size = (int)points[band].y;
                    points[band] = end; // 第二遍边放边往后移，放完正好是末尾。 // Moves on as the second pass writes, ending up at the end of the band. // 2 回目の書き込みに合わせて進み、最後に末尾を指す。
                    end += size;
                }
                for (int i = points.Count; i < start + end; i++) points.Add(float2.zero);
            }
            return new Liquid2DColliderData { Shape = Liquid2DColliderShape.Solid, PointStart = start, PointCount = points.Count - start };
        }

        // 凹的地形要整块算，只取一个最近点：拆成几块分别推的话，粒子会被一块推进另一块，快的水就从接缝漏进去。 // A concave region is handled as a whole with a single closest point: split into pieces that push separately, one piece would push a particle into the next, and fast liquid would leak in along the seams. // 凹領域は全体で最近点を 1 つだけ求める。分割して別々に押すと隣の部分へ押し込まれ、速い流体が継ぎ目から漏れる。
        private static bool ProjectSolid(in Liquid2DColliderData c, in NativeArray<float2> points,
            float2 p, float pr, out float2 correction, out float2 normal)
        {
            correction = float2.zero; normal = float2.zero;
            float2 head = points[c.PointStart], bands = points[c.PointStart + 1];
            bool swap = head.y != 0f;
            if (swap) p = p.yx;

            int table = c.PointStart + _solidHeader;
            float lastBand = head.x - 1f, reach = pr, minDistSq = float.MaxValue;
            float2 own = points[table + (int)clamp((p.x - bands.x) * bands.y, 0f, lastBand)], best = p;
            int winding = 0; // 绕数，不为 0 就在里面。 // Winding number; inside when not 0. // 巻き数（0 以外なら内側）。
            for (int search = 0; search < 2; search++)
            {
                int first = (int)points[table + (int)clamp((p.x - reach - bands.x) * bands.y, 0f, lastBand)].x;
                int end = (int)points[table + (int)clamp((p.x + reach - bands.x) * bands.y, 0f, lastBand)].y;
                for (int i = first; i < end; i += 2)
                {
                    float2 a = points[c.PointStart + i];
                    float2 b = points[c.PointStart + i + 1];
                    // 往 +y 的射线穿过的边都在粒子自己的带里，只在那里数，免得同一条边数两次。 // Every edge crossed by the ray towards +y is in the particle's own band; count only there, so that no edge counts twice. // +y 方向の半直線が横切る辺はすべて粒子自身の帯にあるため、そこでだけ数える（二重に数えない）。
                    if (search == 0 && i >= own.x && i < own.y && (a.x > p.x) != (b.x > p.x) && p.y < (b.y - a.y) * (p.x - a.x) / (b.x - a.x) + a.y)
                        winding += a.x > p.x ? 1 : -1;
                    float2 cp = ClosestPointOnSegment(a, b, p);
                    float dsq = lengthsq(p - cp);
                    if (dsq < minDistSq) { minDistSq = dsq; best = cp; }
                }
                // 陷得比 reach 深时，再远一点的带里可能有更近的边：按现在找到的距离再看一遍。 // Deeper inside than reach, a band farther away may hold a closer edge: look again as far as the distance found. // reach より深い場合、離れた帯により近い辺があるかもしれないため、見つかった距離まで広げて探し直す。
                if (winding == 0 || minDistSq <= reach * reach) break;
                reach = sqrt(minDistSq);
            }

            bool inside = winding != 0;
            float dist = sqrt(minDistSq);
            if (!inside && dist >= pr) return false;
            normal = dist > 1e-6f ? (inside ? best - p : p - best) / dist : swap ? new float2(1f, 0f) : new float2(0f, 1f); // 正好在边上时往上推，和其他形状一样。 // Exactly on an edge: push up, like the other shapes. // ちょうど辺の上なら他の形状と同じく上へ押す。
            if (swap) normal = normal.yx;
            correction = normal * (inside ? dist + pr : pr - dist);
            return true;
        }

        private static float2 ClosestPointOnSegment(float2 a, float2 b, float2 p)
        {
            float2 ab = b - a;
            float denom = lengthsq(ab);
            if (denom < 1e-12f) return a;
            float t = clamp(dot(p - a, ab) / denom, 0f, 1f);
            return a + t * ab;
        }

        private static bool PointInPolygon(in NativeArray<float2> points, int start, int count, float2 p)
        {
            // 射线交叉数法（适用任意简单多边形）。 // Crossing-number test (works for any simple polygon). // 交差数法（任意の単純多角形に対応）。
            bool inside = false;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float2 vi = points[start + i];
                float2 vj = points[start + j];
                if (((vi.y > p.y) != (vj.y > p.y)) &&
                    (p.x < (vj.x - vi.x) * (p.y - vi.y) / (vj.y - vi.y) + vi.x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }
    }
}
