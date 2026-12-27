using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 流体碰撞体注册表。所有启用的 <see cref="Liquid2DCollider"/> 在此登记；<see cref="Liquid2DSimulation"/> 每帧调用
    /// <see cref="BuildBuffer"/> 把它们扁平化为 Burst 可用的 <see cref="Liquid2DColliderBuffer"/>，并收集动态体的力接收者。
    /// Fluid collider registry. All enabled <see cref="Liquid2DCollider"/> register here; <see cref="Liquid2DSimulation"/>
    /// calls <see cref="BuildBuffer"/> each frame to flatten them into a Burst-usable <see cref="Liquid2DColliderBuffer"/>
    /// and collect dynamic bodies' force receivers.
    /// 流体コライダーレジストリ。有効な <see cref="Liquid2DCollider"/> をここに登録し、<see cref="Liquid2DSimulation"/> が
    /// 毎フレーム <see cref="BuildBuffer"/> で Burst 用バッファに平坦化し、動的体の力レシーバーを収集します。
    /// </summary>
    public static class Liquid2DColliderRegistry
    {
        private static readonly List<Liquid2DCollider> _active = new List<Liquid2DCollider>();

        // 重用的托管暂存，避免每帧 GC。 // Reused managed scratch to avoid per-frame GC. // 毎フレーム GC を避ける再利用バッファ。
        private static readonly List<Liquid2DColliderData> _dataScratch = new List<Liquid2DColliderData>(32);
        private static readonly List<float2> _pointScratch = new List<float2>(128);
        private static Liquid2DColliderData[] _dataArray = Array.Empty<Liquid2DColliderData>();
        private static float2[] _pointArray = Array.Empty<float2>();
        // 力接收者 → bodyIndex 去重：同一刚体（含多个子碰撞体）只占一个 bodyIndex，冲量汇总到同一条。
        // Force receiver → bodyIndex dedup: one rigidbody (with multiple child colliders) takes a single bodyIndex.
        // 力レシーバー → bodyIndex 去重：同一剛体は 1 つの bodyIndex を共有。
        private static readonly Dictionary<ILiquid2DForceReceiver, int> _receiverToBody =
            new Dictionary<ILiquid2DForceReceiver, int>();

        // 已告警过越界（组 id ≥ 32，超出 int 位掩码上限）的标签，按标签去重，避免每帧重复刷屏。
        // Tags already warned as overflowing the 32-group int bitmask (group id ≥ 32); deduped per tag to avoid per-frame spam.
        // int ビットマスク上限（グループ id ≥ 32）超過として警告済みのタグ。タグ単位で去重し毎フレームの重複警告を防ぐ。
        private static readonly HashSet<string> _overflowWarnedTags = new HashSet<string>();
        internal static void ResetWarnings() => _overflowWarnedTags.Clear();

        /// <summary>当前注册的碰撞体数。 // Number of registered colliders. // 登録コライダー数。</summary>
        public static int Count => _active.Count;

        public static void Register(Liquid2DCollider collider)
        {
            if (!collider || _active.Contains(collider)) return;
            // 同一物体（力接收者）的碰撞器排在一起：求解器按“换了物体就结算”保证每个粒子对每个物体最多计一次。
            // Keep colliders of the same body (force receiver) adjacent: the solvers settle a body's contact when the body changes, so each particle counts at most once per body.
            // 同一物体（力レシーバー）のコライダーを隣接させる：ソルバーは物体が変わった時点で集計し、粒子は物体ごとに最大 1 回だけ数えられる。
            var receiver = collider.ForceReceiver;
            int last = receiver == null ? -1 : _active.FindLastIndex(c => c && c.ForceReceiver == receiver);
            _active.Insert(last < 0 ? _active.Count : last + 1, collider);
        }

        public static void Unregister(Liquid2DCollider collider)
        {
            _active.Remove(collider);
        }

        /// <summary>
        /// 把当前所有碰撞体扁平化为 NativeArray 缓冲，并按顺序收集动态体力接收者（bodyIndex 即其在列表中的下标）。
        /// 返回的缓冲由调用方负责释放（建议 Allocator.TempJob）。
        /// Flatten all current colliders into NativeArray buffers and collect dynamic force receivers in order (bodyIndex
        /// is its list index). The caller owns the returned buffers (Allocator.TempJob recommended).
        /// 全コライダーを NativeArray バッファに平坦化し、動的体レシーバーを順に収集します。バッファは呼び出し側が解放。
        /// </summary>
        public static Liquid2DColliderBuffer BuildBuffer(Allocator allocator,
            List<ILiquid2DForceReceiver> dynamicReceivers, Func<string, int> groupResolver)
        {
            _dataScratch.Clear();
            _pointScratch.Clear();
            dynamicReceivers.Clear();
            _receiverToBody.Clear();

            bool synced = false;
            for (int i = 0; i < _active.Count; i++)
            {
                var c = _active[i];
                if (!c || !c.isActiveAndEnabled) continue;

                // 先同步一次：用户直接改过 transform 的刚体（刚生成就摆位置、瞬移、拖动），物理位置要跟上，否则会被拉回旧位置。物理模拟开始时本来也会做。
                // Sync once first: bodies whose transform was set directly (placed right after spawning, teleported, dragged) must have an up-to-date physics pose, or they would be pulled back to the old one. The physics step does this anyway.
                // transform を直接変更した剛体（生成直後の配置・瞬間移動・ドラッグ）が古い位置に戻されないよう、先に 1 回同期する。
                if (!synced && c.NeedsTransformSync) { UnityEngine.Physics2D.SyncTransforms(); synced = true; }

                // FillAll 支持多形状碰撞体（如 Liquid2DCustomCollider）；单形状碰撞体走默认实现调用 Fill()。
                // FillAll supports multi-shape colliders (e.g. Liquid2DCustomCollider); single-shape colliders use
                // the default implementation which calls Fill().
                // FillAll は多形状コライダーをサポート。単形状は Fill() を呼ぶデフォルト実装を使用。
                int startIdx = _dataScratch.Count, startPoint = _pointScratch.Count;
                c.FillAll(_dataScratch, _pointScratch);
                int addedCount = _dataScratch.Count - startIdx;
                if (addedCount == 0) continue;

                // 刚体开了 Interpolate 时，上面读到的是画面位置，换成物理位置。 // With Interpolate on, the pose read above is the drawn one; map it to the physics pose. // Interpolate がオンの剛体は描画姿勢を読んでいるため物理姿勢に変換。
                var pose = c.FillsPhysicsPose ? default : c.PhysicsPose;
                if (pose.Active)
                    for (int p = startPoint; p < _pointScratch.Count; p++) _pointScratch[p] = pose.Apply(_pointScratch[p]);

                // 同一碰撞体的所有子形状共享 dynamic/bodyIndex。bodyIndex 按力接收者去重：同一刚体的多个碰撞体
                // 复用同一条，冲量汇总到一起，避免重复施力。
                // All sub-shapes share dynamic/bodyIndex. bodyIndex is deduped by force receiver: multiple colliders of the
                // same rigidbody reuse one entry so impulse sums together (no double application).
                // サブ形状は dynamic/bodyIndex を共有。bodyIndex はレシーバーで去重。
                byte dynFlag = 0;
                int bodyIdx = -1;
                var receiver = c.IsDynamic ? c.ForceReceiver : null;
                if (receiver != null)
                {
                    dynFlag = 1;
                    if (!_receiverToBody.TryGetValue(receiver, out bodyIdx))
                    {
                        bodyIdx = dynamicReceivers.Count;
                        dynamicReceivers.Add(receiver);
                        _receiverToBody[receiver] = bodyIdx;
                    }
                }

                int groupMask = ResolveGroups(c.NameTags, groupResolver, out bool matchAll);

                byte colMode = (byte)c.ColliderMode;
                float subCoupling = c.SubmergeCoupling;
                float subSplash = c.SubmergeSplashStrength;
                float subSplashThr = c.SubmergeSplashThreshold;
                float subSplashRange = c.SubmergeSplashRange;
                float subDensityThr = c.SubmergeFluidDensityThreshold;
                // 上一帧「内部覆盖率」(0~1)，由力接收者（桥接器）回填，用于门控四周施力；静态碰撞器（无接收者）恒 1（不门控）。
                // Last-frame interior-coverage fraction (0~1) fed back by the force receiver (bridge), to gate the surrounding-fluid force; static colliders (no receiver) stay 1 (no gating).
                // 前フレーム内部被覆率（0~1）。力レシーバー（ブリッジ）が回填、四周施力のゲート用。静的は 1。
                float subCoverage = receiver != null ? receiver.SubmergeCoverage01 : 1f;
                // 推进碰撞器速度跟踪（每帧一次）；淹没模式据此按运动排开流体。 // Advance collider velocity tracking (once per frame); Submerge mode displaces fluid by this motion. // コライダー速度追跡を進める。
                float2 colVel = c.ComputeVelocity();
                for (int j = startIdx; j < _dataScratch.Count; j++)
                {
                    var d = _dataScratch[j];
                    d.Center = pose.Apply(d.Center);
                    d.Rotation += pose.Angle;
                    d.Dynamic = dynFlag;
                    d.BodyIndex = bodyIdx;
                    d.GroupMask = groupMask;
                    d.MatchAll = (byte)(matchAll ? 1 : 0);
                    d.ColliderMode = colMode;
                    d.SubmergeCoupling = subCoupling;
                    d.SubmergeSplashStrength = subSplash;
                    d.SubmergeSplashThreshold = subSplashThr;
                    d.SubmergeSplashRange = subSplashRange;
                    d.SubmergeFluidDensityThreshold = subDensityThr;
                    d.SubmergeCoverage = subCoverage;
                    d.Velocity = colVel;
                    // 长的边链每一小段有一个包围盒，跟在顶点后面，内容由 ColliderBoundsJob 填。 // Long edge chains have a bounding box per block of segments, stored after the vertices; ColliderBoundsJob fills them. // 長いエッジチェーンは区間ごとの境界ボックスを頂点の後ろに持つ（中身は ColliderBoundsJob が書く）。
                    int blocks = d.Shape == Liquid2DColliderShape.EdgeChain ? (d.PointCount - 2) / Liquid2DColliderMath.EdgeBlock + 1 : 0;
                    d.EdgeBlockStart = blocks > 1 ? _pointScratch.Count : 0;
                    if (blocks > 1) for (int b = 0; b < blocks * 2; b++) _pointScratch.Add(default);
                    _dataScratch[j] = d;
                }
            }

            var buffer = new Liquid2DColliderBuffer();
            int n = _dataScratch.Count;
            buffer.Colliders = Copy(_dataScratch, ref _dataArray, n, allocator);
            buffer.Points = Copy(_pointScratch, ref _pointArray, math.max(1, _pointScratch.Count), allocator); // 至少 1 长度避免零长 NativeArray 边角。 // at least length 1. // 最低長さ 1。

            var bounds = new ColliderBoundsJob { Colliders = buffer.Colliders, Points = buffer.Points };
            if (allocator == Allocator.Temp) bounds.Execute(); else bounds.Run(); // Temp 的数组不能交给 Job。 // Temp arrays can't be handed to a job. // Temp の配列は Job に渡せない。
            return buffer;
        }

        /// <summary>
        /// nameTag 列表 → 组位掩码，碰撞器和传感器共用。空列表（或全为空标签）作用于全部（<paramref name="matchAll"/>）；否则把每个非空标签解析出的 groupId
        /// 以 OR 并入位掩码，命中列表中任一组即作用（OR 语义）。位掩码用 int，故全局最多 32 个不同组（组 id 由 GetGroup 密集自 0 递增）。
        /// nameTag list → group bitmask, shared by colliders and sensors. An empty list (or all-blank tags) affects all (<paramref name="matchAll"/>); otherwise each non-empty
        /// tag's groupId is OR-ed into the mask, matching ANY group in the list (OR). The int mask caps total groups at 32.
        /// nameTag リスト → グループのビットマスク（コライダーとセンサーで共用）。空リスト（または全空）は全作用（<paramref name="matchAll"/>）、それ以外は各非空タグの groupId を OR。int なので最大 32 グループ。
        /// </summary>
        internal static int ResolveGroups(IReadOnlyList<string> tags, Func<string, int> groupResolver, out bool matchAll)
        {
            int groupMask = 0;
            matchAll = true;
            if (groupResolver == null || tags == null) return groupMask;
            for (int t = 0; t < tags.Count; t++)
            {
                string tag = tags[t];
                if (string.IsNullOrEmpty(tag)) continue;
                matchAll = false;
                int gid = groupResolver(tag);
                if ((uint)gid < 32u)
                {
                    groupMask |= 1 << gid;
                }
                else if (_overflowWarnedTags.Add(tag))
                {
                    // 组 id 超过 int 位掩码上限（32），该标签无法参与过滤 → 按标签去重告警一次。
                    // Group id exceeds the int bitmask limit (32); this tag can't participate in filtering → warn once per tag.
                    // グループ id が int ビットマスク上限（32）を超過。該当タグは絞り込みに参加不可 → タグ単位で一度だけ警告。
                    UnityEngine.Debug.LogWarning(
                        $"[Liquid2D] 碰撞器或传感器的 nameTag \"{tag}\" 解析出的组 id {gid} 超过位掩码上限 32，这个标签匹配不到任何流体；" +
                        $"请将全局不同 nameTag 数量控制在 32 以内。 / nameTag \"{tag}\" of a collider or sensor resolved to group id {gid}, " +
                        $"exceeding the 32-group bitmask limit; this tag matches no liquid. Keep the total number of distinct nameTags <= 32.");
                }
            }
            return groupMask;
        }

        // 整块拷贝：地形有几千个顶点时，逐个写 NativeArray 会占掉大半时间。 // Bulk copy: with the thousands of vertices of a terrain, writing a NativeArray element by element would take most of the time. // 一括コピー（地形の数千頂点を 1 個ずつ書くと時間の大半を占める）。
        private static NativeArray<T> Copy<T>(List<T> source, ref T[] scratch, int length, Allocator allocator) where T : struct
        {
            if (scratch.Length < source.Count) scratch = new T[source.Count * 3 / 2];
            source.CopyTo(scratch);
            var result = new NativeArray<T>(length, allocator, NativeArrayOptions.UninitializedMemory);
            NativeArray<T>.Copy(scratch, result, source.Count);
            return result;
        }

        // 算每个形状的包围盒，和长的边链每一小段的包围盒。要在顶点都换到物理位置之后。 // Bounding box of every shape, and of every block of segments of long edge chains. Runs once all vertices are at their physics poses. // 各形状と、長いエッジチェーンの各区間の境界ボックスを計算（頂点が物理姿勢になった後）。
        [BurstCompile]
        private struct ColliderBoundsJob : IJob
        {
            public NativeArray<Liquid2DColliderData> Colliders;
            public NativeArray<float2> Points;

            public void Execute()
            {
                for (int i = 0; i < Colliders.Length; i++)
                {
                    var c = Colliders[i];
                    if (c.Shape == Liquid2DColliderShape.BoundsBox)
                    {
                        // 它要把盒外的粒子推回来，不能按包围盒排除。 // It pushes particles back from outside, so nothing may be rejected. // 外側の粒子を押し戻すため除外しない。
                        c.BoundsLower = float.MinValue; c.BoundsUpper = float.MaxValue;
                    }
                    else
                    {
                        Liquid2DColliderMath.ComputeBounds(c, Points, out c.BoundsLower, out c.BoundsUpper);
                        Liquid2DColliderMath.Pad(ref c.BoundsLower, ref c.BoundsUpper);
                    }
                    Colliders[i] = c;

                    if (c.EdgeBlockStart == 0) continue;
                    int last = c.PointStart + c.PointCount - 1;
                    for (int start = c.PointStart, box = c.EdgeBlockStart; start < last; start += Liquid2DColliderMath.EdgeBlock, box += 2)
                    {
                        float2 lower = float.MaxValue, upper = float.MinValue;
                        for (int k = start; k <= math.min(start + Liquid2DColliderMath.EdgeBlock, last); k++) { lower = math.min(lower, Points[k]); upper = math.max(upper, Points[k]); }
                        Liquid2DColliderMath.Pad(ref lower, ref upper);
                        Points[box] = lower; Points[box + 1] = upper;
                    }
                }
            }
        }
    }
}
