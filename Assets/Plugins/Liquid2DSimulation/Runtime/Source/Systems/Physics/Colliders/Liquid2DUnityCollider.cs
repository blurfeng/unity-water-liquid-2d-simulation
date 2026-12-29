using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 让流体直接被物体上的 Unity 碰撞器挡住，不用再配一遍形状。同一物体上的全部 <see cref="Collider2D"/>（Box、Circle、Capsule、Polygon、Edge、Composite、Tilemap、Custom）
    /// 都按 Unity 自己的轮廓生效，包括 Offset、缩放和 Edge Radius；运行时改了形状（改尺寸、改 Tilemap、换图片）会自动跟上，不用手动刷新。
    /// 触发器、禁用的碰撞器和不参与模拟的刚体上的碰撞器不挡流体。物体上没有 Collider2D 时，改用 <see cref="SpriteRenderer"/> 图片的物理形状（图片隐藏时也照样挡）。不读子物体。
    /// Tilemap 请加上 CompositeCollider2D，Geometry Type 选 Polygons：默认的 Outlines 只有一圈薄边，很快的流体可能穿过去；不加的话，格子多时每改一格都会卡顿。
    /// Blocks the liquid with the Unity colliders already on the object, so their shapes need not be set up twice. Every <see cref="Collider2D"/> on the same object (Box, Circle, Capsule, Polygon,
    /// Edge, Composite, Tilemap, Custom) counts with Unity's own outline, including Offset, scale and Edge Radius; runtime changes (size, tiles, sprite) are picked up automatically.
    /// Triggers, disabled colliders and colliders on bodies that are not simulated don't block the liquid. On an object without any Collider2D, the physics shape of the <see cref="SpriteRenderer"/>'s sprite is used, whether or not the sprite is visible. Children are not read.
    /// For a Tilemap, add a CompositeCollider2D and set its Geometry Type to Polygons: the default, Outlines, is only a thin edge that very fast liquid can get through, and without one every change to a tile causes a hitch when there are many.
    /// オブジェクトに付いている Unity のコライダーでそのまま流体をせき止めます。同じオブジェクトの全 <see cref="Collider2D"/>（Box、Circle、Capsule、Polygon、Edge、Composite、Tilemap、Custom）が
    /// Offset・スケール・Edge Radius を含めて Unity と同じ輪郭で働き、実行時の変更（サイズ、タイル、スプライト）にも自動で追従します。
    /// トリガー、無効なコライダー、シミュレーション対象外の剛体のコライダーは流体を止めません。Collider2D がない場合は <see cref="SpriteRenderer"/> のスプライトの物理形状を使います（非表示でも有効）。子オブジェクトは対象外です。
    /// Tilemap には CompositeCollider2D を追加し、Geometry Type を Polygons にしてください。既定の Outlines は薄い縁だけで非常に速い流体がすり抜けることがあり、追加しない場合はタイルが多いと 1 つ変えるたびにカクつきます。
    /// </summary>
    [AddComponentMenu("Liquid 2D/Colliders/Liquid 2D Unity Collider")]
    public class Liquid2DUnityCollider : Liquid2DCollider
    {
        // 只在主线程用的暂存。 // Scratch, main thread only. // 一時バッファ（メインスレッドのみ）。
        private static readonly List<Collider2D> _colliders = new List<Collider2D>();
        private static readonly System.Predicate<Collider2D> _isTrigger = c => c.isTrigger;
        private static readonly PhysicsShapeGroup2D _group = new PhysicsShapeGroup2D();
        private static readonly List<PhysicsShape2D> _groupShapes = new List<PhysicsShape2D>();
        private static readonly List<Vector2> _groupPoints = new List<Vector2>();
        private static readonly Dictionary<Vector2Int, int> _cells = new Dictionary<Vector2Int, int>(); // 小格子 → 里面那个顶点的下标。 // Small cell → index of the vertex in it. // 小セル → その中の頂点番号。
        private static readonly List<Vector2> _vertices = new List<Vector2>();
        private static readonly List<int> _firstEdge = new List<int>(); // 每个顶点出去的第一条边，-1 = 没有。 // First edge leaving each vertex, -1 = none. // 各頂点から出る最初の辺（-1 = なし）。
        private static readonly List<Vector3Int> _links = new List<Vector3Int>(); // 每条边的终点、和同一起点的下一条边、属于第几块。 // End vertex of each edge, the next edge leaving the same vertex, and the piece it belongs to. // 各辺の終点、同じ始点の次の辺、属する断片の番号。
        private static readonly List<Vector3Int> _edges = new List<Vector3Int>(); // 起点、终点、属于第几块。 // Start vertex, end vertex and piece. // 始点・終点・断片の番号。
        private static readonly Dictionary<Vector2Int, int> _pieceOf = new Dictionary<Vector2Int, int>(); // 起点、终点 → 第几块。 // Start and end vertex → piece. // 始点・終点 → 断片の番号。
        private static readonly List<int> _solidOf = new List<int>(); // 每个顶点在哪一圈实心的上，-1 = 没有，-2 = 不止一圈。 // Which solid outline each vertex is on, -1 = none, -2 = several. // 各頂点が乗っている中実の輪郭。-1 = なし、-2 = 複数。
        private static readonly List<bool> _isSolid = new List<bool>(); // 每一圈是不是实心的。UseOutline 之后实心的都是逆时针，洞是顺时针。 // Whether each outline is solid: after UseOutline solid ones run counterclockwise and holes clockwise. // 各輪郭が中実か。UseOutline 後、中実は反時計回り、穴は時計回り。
        private static readonly List<int> _byX = new List<int>(); // 顶点，按 x 从小到大。 // Vertices by ascending x. // 頂点（x の昇順）。
        private static readonly System.Comparison<int> _compareX = (a, b) => _vertices[a].x.CompareTo(_vertices[b].x);
        private static readonly List<Vector2> _path = new List<Vector2>();
        private static readonly List<int> _starts = new List<int>(); // 每圈轮廓在 _vertices 里的起点，最后一个是末尾。 // Where each outline starts in _vertices; the last entry is the end. // 各輪郭の _vertices 内の開始位置（最後は末尾）。
        private static readonly List<PhysicsShape2D> _loops = new List<PhysicsShape2D>(); // 统一了方向的各圈轮廓，和它们的顶点。 // The outlines with their directions made consistent, and their vertices. // 向きを揃えた各輪郭とその頂点。
        private static readonly List<Vector2> _loopPoints = new List<Vector2>();
        private static readonly List<float2> _worldEdges = new List<float2>();

        private struct ShapeRange
        {
            public Liquid2DColliderShape Shape;
            public float Radius;
            public int Start, Count; // 顶点在 _points 里的范围；实心区域是每两个顶点一条边。 // Range of its vertices in _points; for a solid region, every two vertices are an edge. // _points 内の頂点範囲。中実領域では 2 頂点ごとに 1 辺。
        }

        // 读到的形状。顶点在刚体的空间里（没有刚体时就是世界坐标），刚体移动、旋转都不用重读；用图片时是物体的局部坐标。
        // The shapes read so far. Vertices are in the rigidbody's space (world space without one), so a moving body needs no re-read; for a sprite they are in the object's local space.
        // 読み取った形状。頂点は剛体の空間（剛体がなければワールド座標）なので剛体が動いても再読込不要。スプライトの場合はオブジェクトのローカル座標。
        private readonly List<ShapeRange> _shapes = new List<ShapeRange>();
        private readonly List<Vector2> _points = new List<Vector2>();
        private int _hash;
        [System.NonSerialized] private bool _read; // 重新编译脚本后上面的列表是空的，这个值不能留着，否则不会重读。 // After a script reload the lists above are empty; this must not survive it, or they would never be read again. // スクリプト再読込後は上のリストが空になるため、この値を残すと再読込されなくなる。
        private Rigidbody2D _attached;
        private SpriteRenderer _sprite; // 用图片的形状时才有。 // Set only while the sprite's shape is used. // スプライトの形状を使うときのみ。

        // 算好的世界坐标，和算的时候的位置（原点、两根轴）。PointStart 从 0 算起，写出去时再加上前面别的碰撞器的顶点数。 // The world-space result, with the pose it was computed for (origin and both axes). PointStart counts from 0; the points of the colliders before this one are added on output. // 計算済みのワールド座標と、そのときの姿勢（原点と 2 軸）。PointStart は 0 起点で、書き出すときに前のコライダーの頂点数を加える。
        private readonly List<Liquid2DColliderData> _data = new List<Liquid2DColliderData>();
        private readonly List<float2> _worldPoints = new List<float2>();
        private float3x2 _pose;
        private bool _stale;

        // Shape、Fill 只供单形状的碰撞器用，这里由 FillAll 写入。 // Shape and Fill are for single-shape colliders; FillAll does the work here. // Shape と Fill は単一形状用。ここでは FillAll が書き込む。
        public override Liquid2DColliderShape Shape => Liquid2DColliderShape.Solid;
        public override void Fill(ref Liquid2DColliderData data, List<float2> pointsAccum) { }

        internal override bool NeedsTransformSync => true;
        internal override bool FillsPhysicsPose => true;

        public override void FillAll(List<Liquid2DColliderData> dataOut, List<float2> pointsAccum)
        {
            EnsureInitialized();
            ReadShapes();

            // 形状的空间 → 世界坐标。刚体不用 transform：开了 Interpolate 时它是画面位置，翻面时角度也对不上。图片只有 transform，换算成物理位置。 // The shapes' space → world space. For bodies not the transform: with Interpolate on it holds the drawn pose, and its angle differs for flipped bodies. Sprites have only the transform, which is mapped to the physics pose. // 形状の空間 → ワールド座標。剛体では transform を使わない（Interpolate 時は描画姿勢、裏返し時は角度が異なる）。スプライトは transform を物理姿勢に換算する。
            float2 origin = float2.zero;
            float angle = 0f;
            Vector3 right = Vector3.right, up = Vector3.up;
            if (_sprite)
            {
                var fix = PhysicsPose;
                origin = fix.Apply(WorldCenter);
                angle = fix.Angle;
                right = CachedTransform.TransformVector(right);
                up = CachedTransform.TransformVector(up);
            }
            else if (_attached)
            {
                origin = _attached.position;
                angle = math.radians(_attached.rotation);
            }
            math.sincos(angle, out float s, out float c);
            float2 x = new float2(c * right.x - s * right.y, s * right.x + c * right.y), y = new float2(c * up.x - s * up.y, s * up.x + c * up.y);

            // 形状和位置都没变就不重算：地形有几千个顶点。 // Recompute only when the shapes or the pose changed: a terrain has thousands of vertices. // 形状か姿勢が変わったときだけ計算し直す（地形は数千頂点）。
            var pose = new float3x2(new float3(origin, x.x), new float3(x.y, y));
            if (_stale || !pose.Equals(_pose))
            {
                _stale = false;
                _pose = pose;
                _data.Clear();
                _worldPoints.Clear();
                foreach (var shape in _shapes)
                {
                    bool solid = shape.Shape == Liquid2DColliderShape.Solid;
                    var points = solid ? _worldEdges : _worldPoints;
                    if (solid) points.Clear();
                    int start = points.Count;
                    for (int i = shape.Start; i < shape.Start + shape.Count; i++) points.Add(origin + _points[i].x * x + _points[i].y * y);
                    _data.Add(solid ? Liquid2DColliderMath.AddSolid(points, _worldPoints) : Liquid2DColliderData.FromVertices(shape.Shape, shape.Radius, points, start));
                }
            }
            foreach (var shape in _data)
            {
                var data = shape;
                data.PointStart += pointsAccum.Count;
                dataOut.Add(data);
            }
            pointsAccum.AddRange(_worldPoints);
        }

        // 每步看一眼形状变了没有，变了才重读。 // Check every step whether the shapes changed and re-read only then. // 毎ステップ変化を確認し、変わったときだけ再読込。
        private void ReadShapes()
        {
            GetComponents(_colliders);
            _sprite = _colliders.Count == 0 && TryGetComponent(out SpriteRenderer sprite) && sprite.sprite ? sprite : null;
            _attached = _colliders.Count > 0 ? _colliders[0].attachedRigidbody : null; // 同一物体上的碰撞器都属于同一个刚体。 // Colliders on one object all belong to the same body. // 同じオブジェクトのコライダーは同じ剛体に属する。
            if (_attached && !_attached.simulated) _colliders.Clear();
            _colliders.RemoveAll(_isTrigger);
            int hash = _colliders.Count;
            foreach (var c in _colliders) hash = hash * 31 + (int)c.GetShapeHash();
            if (_sprite)
            {
                var image = _sprite.sprite;
                hash = (image.GetHashCode(), _sprite.flipX, _sprite.flipY, (int)_sprite.drawMode, _sprite.size, (int)_sprite.tileMode, _sprite.adaptiveModeThreshold).GetHashCode();
                for (int i = 0; i < image.GetPhysicsShapeCount(); i++)
                {
                    image.GetPhysicsShape(i, _path); // 同一张图片的形状也可能改。 // The shape of the same sprite can change, too. // 同じスプライトの形状も変わりうる。
                    foreach (var point in _path) hash = hash * 31 + point.GetHashCode();
                }
            }
            if (_read && hash == _hash) return;
            _hash = hash;
            _read = true;
            _stale = true;

            _shapes.Clear();
            _points.Clear();
            foreach (var c in _colliders) AddShapes(c);
            if (_sprite) AddSpriteShapes(_sprite);

            // 形状变了，浮力用的体积要重算。 // The buoyancy volume follows the new shapes. // 形状が変わったため浮力用の体積を再計算させる。
            if (ForceReceiver is Liquid2DRigidbodyBridge bridge) bridge.InvalidateBodyCache();
        }

        private void AddShapes(Collider2D source)
        {
            // 并进 CompositeCollider2D 的、禁用的碰撞器自己没有形状，这时调 GetShapes 会报错。 // Colliders merged into a CompositeCollider2D and disabled ones have no shapes of their own; calling GetShapes on them logs an error. // CompositeCollider2D に統合されたものや無効なものは形状を持たず、GetShapes を呼ぶとエラーになる。
            if (source.shapeCount == 0) return;

            int start = _points.Count;
            if (source is CompositeCollider2D composite && composite.geometryType == CompositeCollider2D.GeometryType.Polygons)
            {
                // 它切成的多边形互相对不齐，但它自己存着合并好的外轮廓，和形状在同一个空间里。 // Its polygons don't line up with each other, but it keeps the merged outline, in the same space as the shapes. // 分割された多角形同士は辺が揃わないが、統合済みの輪郭を同じ空間で持っている。
                for (int path = 0; path < composite.pathCount; path++)
                {
                    composite.GetPath(path, _path);
                    for (int i = 0; i < _path.Count; i++) { _points.Add(_path[i]); _points.Add(_path[(i + 1) % _path.Count]); }
                }
                _shapes.Add(new ShapeRange { Shape = Liquid2DColliderShape.Solid, Start = start, Count = _points.Count - start });
                return;
            }

            source.GetShapes(_group);
            _groupShapes.Clear(); // GetShapeData 是往后追加。 // GetShapeData appends. // GetShapeData は末尾に追加する。
            _groupPoints.Clear();
            _group.GetShapeData(_groupShapes, _groupPoints);
            // 只有 PolygonCollider2D 和 Tilemap 会有几块多边形。CustomCollider2D 的形状是用户自己给的，可能互相重叠，照原样。 // Only a PolygonCollider2D or a Tilemap has several polygons. The shapes of a CustomCollider2D are the user's own and may overlap, so they stay as they are. // 多角形が複数になるのは PolygonCollider2D と Tilemap だけ。CustomCollider2D の形状はユーザーが与えたもので重なりうるため、そのまま使う。
            if (_groupShapes.Count > 1 && _groupShapes[0].shapeType == PhysicsShapeType2D.Polygon && !(source is CustomCollider2D))
            {
                AddMergedPieces(source is PolygonCollider2D polygon && UseOutline(polygon));
                return;
            }
            foreach (var s in _groupShapes)
            {
                _shapes.Add(new ShapeRange { Shape = Liquid2DColliderData.ShapeOf(s.shapeType), Radius = s.radius, Start = _points.Count, Count = s.vertexCount });
                for (int i = 0; i < s.vertexCount; i++) _points.Add(_groupPoints[s.vertexStartIndex + i]);
            }
        }

        // 把 _groupShapes、_groupPoints 里 Unity 切出来的几块换成多边形自己的轮廓。几块互相对不齐（离直线不到 0.01 的顶点会被去掉），拼回去会留下内部的缝，突然被盖住的粒子会困在里面。
        // 轮廓和切出来的形状对不上时（Sliced、Tiled 的图片，互相交叉的轮廓）不换。
        // Replaces the pieces Unity cut the polygon into, held in _groupShapes and _groupPoints, with its own outline. The pieces don't quite line up (vertices less than 0.01 off a straight line are dropped); merging them would leave seams inside that trap particles the shape suddenly covers.
        // Keeps the pieces when the outline doesn't match them (Sliced or Tiled sprites, outlines that cross each other).
        // _groupShapes・_groupPoints にある Unity の分割断片を、多角形自身の輪郭に置き換える。断片は完全には揃わず（直線から 0.01 未満の頂点は除かれる）、統合すると内部に継ぎ目が残り、突然覆われた粒子が閉じ込められる。
        // 輪郭が断片と一致しない場合（Sliced・Tiled のスプライト、交差する輪郭）は断片のまま。
        private bool UseOutline(PolygonCollider2D polygon)
        {
            var fix = _attached ? new PoseFix(_attached) : default; // transform 不一定是刚体的位置：开了插值，或刚设过 rb.position、rb.rotation。 // The transform isn't always where the body is: with interpolation on, or right after rb.position or rb.rotation was set. // transform は剛体の位置とは限らない（補間中や、rb.position・rb.rotation を設定した直後）。
            // 圈数太多时逐圈判断是不是洞太慢；翻面又开着插值的刚体换算不准（见 PoseFix）。 // With too many loops, telling holes apart takes too long; for flipped bodies that are interpolated the conversion is inexact (see PoseFix). // 輪の数が多すぎると穴の判定が遅い。裏返して補間中の剛体は変換が不正確（PoseFix を参照）。
            if (polygon.pathCount > 200 || PhysicsPose.Active && _attached && _attached.transform.forward.z < 0f) return false;

            // 轮廓在碰撞器自己的空间里，换到形状所在的空间：先到世界坐标，再到刚体。 // The outline is in the collider's own space; take it to the space of the shapes: world first, then the rigidbody. // 輪郭はコライダー自身の空間にあるため、ワールド、剛体の順に形状の空間へ変換する。
            var matrix = polygon.transform.localToWorldMatrix;
            float2 origin = _attached ? (float2)_attached.position : float2.zero;
            math.sincos(_attached ? -math.radians(_attached.rotation) : 0f, out float s, out float c);
            _vertices.Clear();
            _starts.Clear();
            for (int path = 0; path < polygon.pathCount; path++)
            {
                _starts.Add(_vertices.Count);
                polygon.GetPath(path, _path);
                foreach (var point in _path)
                {
                    Vector3 w = matrix.MultiplyPoint3x4(point + polygon.offset);
                    float2 p = fix.Apply(new float2(w.x, w.y)) - origin;
                    _vertices.Add(new Vector2(c * p.x - s * p.y, s * p.x + c * p.y));
                }
            }
            _starts.Add(_vertices.Count);

            _loops.Clear();
            _loopPoints.Clear();
            float area = 0f, length = 0f, smallest = float.MaxValue;
            for (int path = 0; path + 1 < _starts.Count; path++)
            {
                int first = _starts[path], count = _starts[path + 1] - first;
                float enclosed = Area(_vertices, first, count), around = 0f;
                for (int i = 0; i < count; i++) around += Vector2.Distance(_vertices[first + i], _vertices[first + (i + 1) % count]);
                if (Mathf.Abs(enclosed) <= 0.0025f * around) continue; // 点太少或压成一条线的（平均不到 0.005 宽），Unity 也不当它是形状。 // Too few points, or squashed into a line (less than 0.005 wide on average): not a shape for Unity either. // 点が足りない、または線に潰れたもの（平均幅 0.005 未満）は Unity でも形状にならない。
                // 被奇数圈别的轮廓围住的是洞。用户画的方向不一定，统一成外圈和洞相反。 // Enclosed by an odd number of other outlines, it is a hole. Users draw them in either direction; make holes run opposite to outer loops. // 奇数個の他の輪郭に囲まれていれば穴。描く向きは不定なので、外周と穴を逆向きに揃える。
                bool hole = false;
                for (int other = 0; other + 1 < _starts.Count; other++) if (other != path) hole ^= Encloses(other, _vertices[first]);
                bool reverse = enclosed > 0f == hole;
                area += hole ? -Mathf.Abs(enclosed) : Mathf.Abs(enclosed);
                length += around;
                smallest = Mathf.Min(smallest, Mathf.Abs(enclosed));
                _loops.Add(new PhysicsShape2D { shapeType = PhysicsShapeType2D.Polygon, vertexStartIndex = _loopPoints.Count, vertexCount = count });
                for (int i = 0; i < count; i++) _loopPoints.Add(_vertices[first + (reverse ? count - 1 - i : i)]);
            }

            // 面积和范围都要和切出来的形状一样，只容许去掉顶点造成的差别；有一圈的里外判错时，至少差出它面积的两倍。 // Area and extent must match the pieces, give or take the dropped vertices; a loop mistaken for a hole or the reverse makes a difference of at least twice its area. // 面積と範囲が断片と一致すること（除かれた頂点の分は許容）。穴の判定を誤ると、少なくともその輪の面積の 2 倍の差が出る。
            float expected = 0f;
            foreach (var piece in _groupShapes) expected += Mathf.Abs(Area(_groupPoints, piece.vertexStartIndex, piece.vertexCount));
            if (Mathf.Abs(area - expected) > Mathf.Min(0.01f * length, smallest) || !SameExtent(_vertices, _groupPoints, 0.02f)) return false;

            _groupShapes.Clear();
            _groupShapes.AddRange(_loops);
            _groupPoints.Clear();
            _groupPoints.AddRange(_loopPoints);
            return true;
        }

        // 一圈顶点围住的面积，逆时针为正。 // Area enclosed by a loop of vertices, positive when counterclockwise. // 頂点の輪が囲む面積（反時計回りが正）。
        private static float Area(List<Vector2> points, int first, int count)
        {
            float area = 0f;
            for (int i = 1; i + 1 < count; i++)
            {
                Vector2 a = points[first + i] - points[first], b = points[first + i + 1] - points[first];
                area += 0.5f * (a.x * b.y - a.y * b.x);
            }
            return area;
        }

        // 第 path 圈轮廓有没有围住 p（交叉数法）。 // Whether outline number path encloses p (crossing number). // path 番目の輪郭が p を囲むか（交差数法）。
        private static bool Encloses(int path, Vector2 p)
        {
            bool inside = false;
            for (int first = _starts[path], end = _starts[path + 1], i = first; i < end; i++)
            {
                Vector2 a = _vertices[i], b = _vertices[i + 1 < end ? i + 1 : first];
                if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        private static bool SameExtent(List<Vector2> a, List<Vector2> b, float tolerance)
        {
            Vector2 lowerA = Vector2.positiveInfinity, upperA = Vector2.negativeInfinity, lowerB = lowerA, upperB = upperA;
            foreach (var p in a) { lowerA = Vector2.Min(lowerA, p); upperA = Vector2.Max(upperA, p); }
            foreach (var p in b) { lowerB = Vector2.Min(lowerB, p); upperB = Vector2.Max(upperB, p); }
            return math.cmax(math.abs(new float4(lowerA - lowerB, upperA - upperB))) < tolerance;
        }

        // 几圈轮廓也可能有公共边（程序生成的地形常每格一圈），Tilemap 一格一块，凹的瓦片再切成几块。合成一整块实心：两块共用的边方向相反、成对出现，去掉以后剩下的就是外轮廓。
        // 不合并的话，快的水会顺着接缝钻进去：粒子在接缝两边被来回推，出不来。
        // Outlines can share edges, too (generated terrain often has one per cell); a Tilemap has one piece per tile, and concave tiles are cut into several. Merge them into one solid: an edge shared by two pieces appears twice in opposite directions; drop those and the outline is left.
        // Left separate, fast liquid leaks in along the seams: a particle there is pushed back and forth between the two pieces and never gets out.
        // 輪郭同士も辺を共有しうる（生成地形はセルごとに 1 つの輪郭が多い）。Tilemap はタイルごとに 1 断片で、凹タイルはさらに分割される。共有辺（逆向きの対）を取り除いて 1 つの中実領域に戻す。分かれたままだと速い流体が継ぎ目から入り込む。
        private void AddMergedPieces(bool exact)
        {
            _cells.Clear();
            _vertices.Clear();
            _firstEdge.Clear();
            _links.Clear();
            _solidOf.Clear();
            _isSolid.Clear();
            for (int piece = 0; piece < _groupShapes.Count; piece++)
            {
                var s = _groupShapes[piece];
                if (exact) _isSolid.Add(Area(_groupPoints, s.vertexStartIndex, s.vertexCount) > 0f);
                int last = Weld(_groupPoints[s.vertexStartIndex + s.vertexCount - 1]), from = last; // 这个点只认一次：再认一次可能认到后来加进来的邻点，这一圈就不闭合了。 // Weld this point only once: a second time it could match a neighbor added since, and the loop wouldn't close. // この点は 1 回だけ登録する：2 回目は後から加わった隣の点に一致し、輪が閉じなくなりうる。
                for (int i = 0; i < s.vertexCount; i++)
                {
                    int to = i + 1 < s.vertexCount ? Weld(_groupPoints[s.vertexStartIndex + i]) : last;
                    AddEdge(from, to, piece);
                    from = to;
                    if (!exact) continue;
                    while (_solidOf.Count < _vertices.Count) _solidOf.Add(-1);
                    if (_isSolid[piece]) _solidOf[to] = _solidOf[to] == -1 || _solidOf[to] == piece ? piece : -2;
                }
            }
            SplitEdges(exact);

            int start = _points.Count;
            for (int v = 0; v < _vertices.Count; v++)
                for (int e = _firstEdge[v]; e >= 0; e = _links[e].y) { _points.Add(_vertices[v]); _points.Add(_vertices[_links[e].x]); }
            _shapes.Add(new ShapeRange { Shape = Liquid2DColliderShape.Solid, Start = start, Count = _points.Count - start });
        }

        // 记一条边；反方向的同一条已经有了，就两条都去掉。 // Adds an edge, or removes the same edge in the opposite direction if there is one. // 辺を追加する。逆向きの同じ辺があれば両方を取り除く。
        private static void AddEdge(int from, int to, int piece)
        {
            if (from == to) return;
            for (int e = _firstEdge[to], previous = -1; e >= 0; previous = e, e = _links[e].y)
            {
                if (_links[e].x != from) continue;
                if (previous < 0) _firstEdge[to] = _links[e].y;
                else _links[previous] = new Vector3Int(_links[previous].x, _links[e].y, _links[previous].z);
                return;
            }
            _links.Add(new Vector3Int(to, _firstEdge[from], piece));
            _firstEdge[from] = _links.Count - 1;
        }

        // 一块的长边挨着另外几块的短边时（Unity 会去掉离直线不到 0.01 的顶点；整格的瓦片挨着半格高的），两边对不上。把剩下的边在它经过的顶点处断开，再配一次。
        // Where a long edge of one piece runs along shorter edges of others (Unity drops vertices less than 0.01 off a straight line; a full tile next to a half-height one), the two sides don't match. Split the remaining edges at the vertices they pass through and match again.
        // 1 つの断片の長い辺が他の断片の短い辺と接する場合（Unity は直線から 0.01 未満の頂点を除く、全高タイルと半分の高さのタイルが隣り合う等）は対にならない。残った辺を通過する頂点で分割し、もう一度対応付ける。
        // exact：各块是多边形自己的轮廓，没有丢过顶点，不到 0.01 厚的壁都还在，不能当成重合的边去掉。壁只会在同一圈里，或在洞和外圈之间，所以离开 0.001 以上的顶点只在这两种情况才算在边上：
        // 边和顶点属于两圈实心的；或者顶点和起点之间正好有别的一圈的边可以抵消（填在洞里的一块）。
        // exact: the pieces are the polygon's own outlines, which have lost no vertices, so walls thinner than 0.01 are still there and must not be removed as overlapping edges. A wall is always within one outline or between a hole and the outline around it, so a vertex more than 0.001 off only counts as on the edge when
        // the two belong to different solid outlines, or when an edge of another outline between the vertex and the start is removed in return (a piece that fills a hole).
        // exact：断片は多角形自身の輪郭で頂点は除かれておらず、厚さ 0.01 未満の壁も残っているため、重なった辺として消してはならない。壁は 1 つの輪郭の中か、穴とその外側の輪郭の間にしかない。そのため 0.001 を超えて離れた頂点は、
        // 辺と頂点が別々の中実の輪郭に属する場合か、頂点と始点の間に対になる別の輪郭の辺がある場合（穴を埋める断片）だけ、辺の上にあるとみなす。
        private static void SplitEdges(bool exact)
        {
            const float tolerance = 0.001f;
            _edges.Clear();
            _pieceOf.Clear();
            _byX.Clear();
            for (int v = 0; v < _vertices.Count; v++)
            {
                if (_firstEdge[v] >= 0) _byX.Add(v);
                for (int e = _firstEdge[v]; e >= 0; e = _links[e].y) _edges.Add(new Vector3Int(v, _links[e].x, _links[e].z));
                _firstEdge[v] = -1;
            }
            _links.Clear();
            if (exact) foreach (var edge in _edges) _pieceOf[new Vector2Int(edge.x, edge.y)] = edge.z;
            _byX.Sort(_compareX);
            foreach (var edge in _edges)
            {
                bool solid = exact && _isSolid[edge.z];
                Vector2 a = _vertices[edge.x], b = _vertices[edge.y], direction = (b - a).normalized;
                float length = Vector2.Distance(a, b), offLine = Mathf.Min(0.0101f, 0.1f * length); // 格子很小时收紧，免得配错。 // Tighter for tiny tiles, so that nothing is matched by mistake. // 極小タイルでは誤対応を防ぐため狭める。
                float left = Mathf.Min(a.x, b.x) - offLine, right = Mathf.Max(a.x, b.x) + offLine;
                int first = 0;
                for (int end = _byX.Count; first < end;)
                {
                    int middle = (first + end) / 2;
                    if (_vertices[_byX[middle]].x < left) first = middle + 1; else end = middle;
                }
                for (int from = edge.x; from != edge.y;)
                {
                    int next = edge.y;
                    float passed = Vector2.Dot(_vertices[from] - a, direction) + tolerance, nearest = length - tolerance;
                    for (int i = first; i < _byX.Count && _vertices[_byX[i]].x <= right; i++)
                    {
                        Vector2 v = _vertices[_byX[i]] - a;
                        float along = Vector2.Dot(v, direction);
                        if (along <= passed || along >= nearest) continue;
                        float off = Mathf.Abs(v.x * direction.y - v.y * direction.x);
                        if (off >= offLine) continue;
                        if (exact && off >= tolerance && !(solid && _solidOf[_byX[i]] != -1 && _solidOf[_byX[i]] != edge.z)
                            && !(_pieceOf.TryGetValue(new Vector2Int(_byX[i], from), out int other) && other != edge.z)) continue;
                        nearest = along; next = _byX[i];
                    }
                    AddEdge(from, next, edge.z);
                    from = next;
                }
            }
        }

        // 两块共用的顶点可能差几个浮点单位（旋转过的 Tilemap），离得不到千分之一的并成同一个，边才配得上，轮廓也不会有缝。
        // Vertices shared by two pieces can differ by a few ulps (rotated Tilemaps); those less than about 0.001 apart become one, so that edges match and the outline has no gaps.
        // 2 つの断片が共有する頂点は数 ulp ずれることがある（回転した Tilemap）。約 0.001 未満のものは同一とみなし、辺の対応と輪郭の連続を保つ。
        private static int Weld(Vector2 vertex)
        {
            Vector2 v = vertex * 1000f;
            int x = Mathf.FloorToInt(v.x - 0.5f), y = Mathf.FloorToInt(v.y - 0.5f);
            for (int i = 0; i < 4; i++)
                if (_cells.TryGetValue(new Vector2Int(x + (i & 1), y + (i >> 1)), out int found)) return found;
            _cells.Add(new Vector2Int(Mathf.FloorToInt(v.x), Mathf.FloorToInt(v.y)), _vertices.Count);
            _vertices.Add(vertex);
            _firstEdge.Add(-1);
            return _vertices.Count - 1;
        }

        // 图片的物理形状可能是凹的、带洞的，绘制方式是 Sliced、Tiled 时还会拉伸、平铺。交给临时的 PolygonCollider2D 处理，读完就停用、删掉，它碰不到任何东西。
        // A sprite's physics shape can be concave or have holes, and Sliced or Tiled drawing stretches or repeats it. A temporary PolygonCollider2D works all of that out and is destroyed right after; nothing can touch it.
        // スプライトの物理形状は凹や穴ありの場合があり、Sliced・Tiled では引き伸ばしや繰り返しになる。一時的な PolygonCollider2D に処理させ、読み取り後すぐ破棄する。
        private void AddSpriteShapes(SpriteRenderer source)
        {
            if (source.sprite.GetPhysicsShapeCount() == 0) return; // 没有物理形状时，PolygonCollider2D 会自己编一个。 // Without a physics shape, a PolygonCollider2D makes one up. // 物理形状がない場合、PolygonCollider2D は独自の形状を作ってしまう。
            var go = new GameObject("Liquid2D Sprite Shape") { hideFlags = HideFlags.HideAndDontSave };
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.enabled = false;
            renderer.sprite = source.sprite;
            renderer.drawMode = source.drawMode;
            renderer.size = source.size;
            renderer.tileMode = source.tileMode;
            renderer.adaptiveModeThreshold = source.adaptiveModeThreshold;
            var polygon = go.AddComponent<PolygonCollider2D>();
            polygon.isTrigger = true;
            polygon.autoTiling = source.drawMode != SpriteDrawMode.Simple;
            AddShapes(polygon);
            // 可能在碰撞回调里被调用（浮力的体积），那时不允许立即销毁：先停用，帧末再删。 // This may run inside a collision callback (buoyancy volume), where destroying immediately is not allowed: deactivate now, destroy at the end of the frame. // 衝突コールバック内（浮力の体積）で呼ばれることがあり、そこでは即時破棄できない。先に無効化し、フレーム末に破棄する。
            go.SetActive(false);
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);

            var flip = new Vector2(source.flipX ? -1f : 1f, source.flipY ? -1f : 1f);
            for (int i = 0; i < _points.Count; i++) _points[i] *= flip;
        }

#if UNITY_EDITOR
        // 有 Collider2D 时 Unity 自己会画轮廓，这里只画图片的物理形状。 // Unity draws the outline of Collider2Ds itself, so only a sprite's physics shape is drawn here. // Collider2D の輪郭は Unity が描くため、ここではスプライトの物理形状のみ描画。
        private void OnDrawGizmosSelected()
        {
            if (TryGetComponent(out Collider2D _)) return;
            EnsureInitialized();
            ReadShapes();
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            foreach (var s in _shapes)
                for (int i = 0; i < s.Count; i += s.Shape == Liquid2DColliderShape.Solid ? 2 : 1)
                    Gizmos.DrawLine(_points[s.Start + i], _points[s.Start + (i + 1) % s.Count]);
        }
#endif
    }
}
