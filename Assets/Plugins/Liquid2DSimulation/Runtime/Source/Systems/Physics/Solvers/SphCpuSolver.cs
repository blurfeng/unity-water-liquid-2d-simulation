using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Fs.Liquid2D
{
    /// <summary>
    /// SPH 双密度流体求解器的 CPU 实现（Unity Job System + Burst + 空间哈希）。
    /// 每子步执行 外力+预测 → 建哈希 → 密度(双) → 压力力 → 粘性 → 积分+碰撞；帧末在最终位置网格上做一次邻居混色，
    /// 并把动态碰撞体的接触采样（入射流体速度之和+接触位置/数/密度）规约回 colliderVelSum/colliderContact（双向耦合 seam）。
    /// CPU implementation of the SPH dual-density fluid solver (Unity Job System + Burst + spatial hash).
    /// Per substep: external forces+predict → build hash → dual density → pressure force → viscosity →
    /// integrate+collide. Once per frame it mixes neighbor colors (on a grid rebuilt from final positions) and reduces
    /// dynamic-collider contact samples (sum of incoming fluid velocities + contact pos/count/density) into
    /// colliderVelSum/colliderContact (two-way coupling seam).
    /// SPH デュアル密度流体ソルバーの CPU 実装（Unity Job System + Burst + 空間ハッシュ）。
    /// </summary>
    public sealed class SphCpuSolver : ILiquid2DSolver
    {
        public Liquid2DSimulationMode Mode => Liquid2DSimulationMode.Cpu;

        // CPU 求解器无常驻渲染缓冲（渲染层每帧从 store 取数），故为空操作。 // No resident render buffer on CPU (render reads the store each frame); no-op. // CPU は常駐描画バッファ無し、空操作。
        public void ResetRenderCount() { }

        // 按 slot 索引的持久临时缓存（容量随 store 增长）。 // Persistent per-slot scratch (grows with store capacity). // slot 索引の永続スクラッチ。
        private NativeArray<float2> _densities;
        private NativeArray<float2> _velNext;
        private int _capacity;

        // 一个粒子一步里最多记几个动态体的接触。 // Max dynamic bodies recorded per particle per step. // 1 粒子が 1 ステップで記録する動的体の上限。
        private const int _maxContactsPerParticle = 4;

        // 混色时最多找多远的接触（H 的倍数），和 GPU 一致（Liquid2DSph.compute 的 MIX_REACH）。封顶是为了一个特大的粒子不会让每个粒子都去查一大片。
        // How far contacts are searched for color mixing (multiple of H), same as the GPU (MIX_REACH in Liquid2DSph.compute). Capped so that one huge particle doesn't make every particle scan a large area.
        // 混色で接触を探す最大距離（H の倍数）。GPU（Liquid2DSph.compute の MIX_REACH）と同じ。巨大な粒子 1 個で全粒子の走査範囲が広がらないよう上限を設ける。
        private const float _maxMixReach = 1.5f;

        private void EnsureCapacity(int cap)
        {
            if (_capacity >= cap && _densities.IsCreated) return;
            Dispose();
            _capacity = math.max(16, cap);
            _densities = new NativeArray<float2>(_capacity, Allocator.Persistent);
            _velNext = new NativeArray<float2>(_capacity, Allocator.Persistent);
        }

        public void Step(in Liquid2DSolveContext ctx, in SolverParams p, float dt)
        {
            int count = ctx.ActiveCount;
            if (count <= 0 || dt <= 0f) return;

            var store = ctx.Store;
            EnsureCapacity(store.Capacity);
            store.SavePreviousPositions(ctx.RenderInterpolation);

            int substeps = math.max(1, p.Substeps);
            float subDt = dt / substeps;
            float cell = math.max(1e-4f, p.H), invCell = 1f / cell;
            float mixInvCell = SphGpuSolver.AnyMixing(ctx) ? 1f / MixCellSize(ctx, count, cell) : invCell;
            int tableSize = NextPrime(math.max(16, count * 2));

            bool hasColliders = ctx.Colliders.IsCreated && ctx.Colliders.Count > 0;

            // 哈希网格缓冲尺寸在整个 Step 内恒定（tableSize/count 不变），循环外分配一次复用——每子步由 BuildHashGridJob
            // 全量重写所有元素（计数排序从头构建），无陈旧数据泄漏，并省去每子步的分配/释放。
            // Hash-grid buffer sizes are constant across the Step; allocate once and reuse — BuildHashGridJob fully overwrites
            // every element each substep (counting sort from scratch), so no stale data leaks, avoiding per-substep alloc/free.
            // ハッシュグリッドバッファは Step 全体でサイズ一定。ループ外で一度確保し再利用（毎子步 BuildHashGridJob が全量上書き）。
            var cellStart = new NativeArray<int>(tableSize + 1, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var sortedSlots = new NativeArray<int>(count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var sortedPositions = new NativeArray<float2>(count, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);

            // try/finally 确保即使 Job 调度或 h.Complete() 抛异常（编辑器安全系统/NaN）也释放 TempJob 缓冲，避免泄漏。
            // try/finally so all TempJob buffers are freed even if a job schedule or Complete throws (editor safety system / NaN).
            // try/finally で Job 例外時も TempJob バッファを解放。
            try
            {
            for (int step = 0; step < substeps; step++)
            {
                bool lastStep = step == substeps - 1;

                JobHandle h = default;

                h = new ExternalForcesJob
                {
                    ActiveIndices = ctx.ActiveIndices, TypeId = store.typeId, GroupId = store.groupId, Materials = ctx.Materials,
                    Velocities = store.velocities, Positions = store.positions, Predicted = store.predicted,
                    ForceFields = ctx.ForceFields.Fields, ForceFieldCount = ctx.ForceFields.Count,
                    Gravity = p.Gravity, DT = subDt, PredictionFactor = p.PredictionFactor,
                }.Schedule(count, 64, h);

                h = new BuildHashGridJob
                {
                    Predicted = store.predicted, ActiveIndices = ctx.ActiveIndices, ActiveCount = count,
                    TableSize = tableSize, InvCellSize = invCell, CellStart = cellStart, SortedSlots = sortedSlots,
                    SortedPositions = sortedPositions,
                }.Schedule(h);

                h = new DensityJob
                {
                    CellStart = cellStart, SortedSlots = sortedSlots, SortedPositions = sortedPositions, TableSize = tableSize, InvCellSize = invCell, H = p.H, Densities = _densities,
                }.Schedule(count, 64, h);

                h = new PressureForceJob
                {
                    Densities = _densities,
                    TypeId = store.typeId, Materials = ctx.Materials, CellStart = cellStart, SortedSlots = sortedSlots,
                    SortedPositions = sortedPositions,
                    TableSize = tableSize, InvCellSize = invCell, H = p.H, TargetDensity = p.TargetDensity,
                    PressureMultiplier = p.PressureMultiplier, NearPressureMultiplier = p.NearPressureMultiplier,
                    Velocities = store.velocities, DT = subDt,
                }.Schedule(count, 64, h);

                h = new SphViscosityJob
                {
                    Velocities = store.velocities,
                    TypeId = store.typeId, Materials = ctx.Materials, CellStart = cellStart, SortedSlots = sortedSlots,
                    SortedPositions = sortedPositions,
                    TableSize = tableSize, InvCellSize = invCell, H = p.H, ViscosityStrength = p.ViscosityStrength,
                    DT = subDt, VelNext = _velNext,
                }.Schedule(count, 64, h);

                h = new CopyVelocityJob
                {
                    ActiveIndices = ctx.ActiveIndices, VelNext = _velNext, Velocities = store.velocities,
                }.Schedule(count, 64, h);

                // 积分 + 碰撞（仅末子步、且存在动态体时才累积接触采样）。无动态体时碰撞照常发生，只是不分配 count 大小的
                // 接触缓冲、不跑串行规约（静态碰撞器无需双向耦合）。 // Accumulate contact samples only on the last substep AND when a dynamic body exists; collision still happens, we just skip the count-sized contact arrays and serial reduce. // 動的体がある時のみ接触採取。
                bool accumulate = lastStep && hasColliders && ctx.DynamicBodyCount > 0 && ctx.ColliderVelSum.IsCreated && ctx.ColliderContact.IsCreated && ctx.ColliderBuoyancy.IsCreated;
                int perParticle = accumulate ? math.min(ctx.DynamicBodyCount, _maxContactsPerParticle) : 0;
                var contacts = new NativeArray<Liquid2DBodyContact>(math.max(1, count * perParticle), Allocator.TempJob, NativeArrayOptions.UninitializedMemory);

                // try/finally 释放本子步接触采样缓冲（同样防 h.Complete() 抛异常泄漏）。 // Free this substep's contact arrays even on a Complete throw. // 接触バッファを解放。
                try
                {
                h = new SphIntegrateCollideJob
                {
                    ActiveIndices = ctx.ActiveIndices, Positions = store.positions, Velocities = store.velocities,
                    Radii = store.radii, TypeId = store.typeId, GroupId = store.groupId,
                    Materials = ctx.Materials,
                    Colliders = ctx.Colliders.Colliders, Points = ctx.Colliders.Points, DT = subDt,
                    Densities = _densities, TargetDensity = p.TargetDensity,
                    CollisionDamping = p.CollisionDamping, MaxSpeed = p.MaxSpeed,
                    HasColliders = (byte)(hasColliders ? 1 : 0),
                    Accumulate = (byte)(accumulate ? 1 : 0), ContactsPerParticle = perParticle, OutContacts = contacts,
                }.Schedule(count, 64, h);

                if (accumulate)
                    h = new ReduceContactsJob
                    {
                        Contacts = contacts, Count = count, ContactsPerParticle = perParticle,
                        VelSum = ctx.ColliderVelSum, Contact = ctx.ColliderContact, Buoyancy = ctx.ColliderBuoyancy,
                    }.Schedule(h);

                // 末子步：在最终位置上重建网格并做一次邻居混色。接触距离比 H 大时格子也放大，仍然只查 3×3 格。
                // Last substep: rebuild the grid on final positions and mix colors. When contacts reach beyond H the cells grow with them, so 3×3 cells are still enough.
                // 末サブステップで混色。接触距離が H を超える場合はセルも大きくし、走査は 3×3 のまま。
                if (lastStep)
                {
                    h = new BuildHashGridJob
                    {
                        Predicted = store.positions, ActiveIndices = ctx.ActiveIndices, ActiveCount = count,
                        TableSize = tableSize, InvCellSize = mixInvCell, CellStart = cellStart, SortedSlots = sortedSlots,
                        SortedPositions = sortedPositions,
                    }.Schedule(h);

                    h = new MixColorJob
                    {
                        ActiveIndices = ctx.ActiveIndices, Positions = store.positions, Velocities = store.velocities,
                        Colors = store.colors, TypeId = store.typeId, GroupId = store.groupId, Radii = store.radii,
                        MixData = ctx.MixData, CellStart = cellStart, SortedSlots = sortedSlots, TableSize = tableSize,
                        InvCellSize = mixInvCell, Time = ctx.Time, MixMode = ctx.MixMode,
                        LastMixTime = store.lastMixTime, ColorsNext = store.colorsNext,
                    }.Schedule(count, 64, h);

                    // 销毁区域标记（在最终位置上）：求解后由 Liquid2DSimulation 回收命中粒子。
                    // Dead-zone marking (on final positions); Liquid2DSimulation recycles hit particles after solving.
                    // 破棄領域マーキング（最終位置）。求解後に Liquid2DSimulation が命中粒子を回収。
                    if (ctx.DeadZoneCount > 0 && ctx.KillFlags.IsCreated)
                    {
                        h = new DeadZoneKillJob
                        {
                            ActiveIndices = ctx.ActiveIndices, Positions = store.positions, GroupId = store.groupId,
                            DeadZones = ctx.DeadZones.Zones, Points = ctx.DeadZones.Points,
                            DeadZoneCount = ctx.DeadZoneCount, KillFlags = ctx.KillFlags,
                        }.Schedule(count, 64, h);
                    }

                    // 传感器同样看最终位置。 // Sensors look at the final positions too. // センサーも最終位置を見る。
                    if (ctx.Sensors.Count > 0)
                        h = new SensorJob
                        {
                            ActiveIndices = ctx.ActiveIndices, ActiveCount = count, Positions = store.positions, Radii = store.radii,
                            TypeId = store.typeId, GroupId = store.groupId, Materials = ctx.Materials, TargetDensity = p.TargetDensity, H = p.H,
                            Sensors = ctx.Sensors.Sensors, Points = ctx.Sensors.Points, Results = ctx.Sensors.Results,
                        }.Schedule(ctx.Sensors.Count, 1, h);

                    // 把末子步密度与速度按类型 EMA 平滑写回 store（供渐变 Foam / Speed 渲染），并算 Impact 冲击泡沫累加器写回 store.renderFoam。读 _densities（末子步 DensityJob 写、之后未被覆盖）与最终 velocities，写 store.densities/renderSpeeds/renderFoam，与其它 job 不冲突。
                    // EMA-smooth (per-type) the last-substep density and final velocity into the store (for gradient render). Reads _densities (from the last DensityJob) and final velocities; writes store.densities/renderSpeeds — disjoint from other jobs.
                    // 末サブステップの密度と速度を型ごと EMA で store へ書戻し。
                    h = new WriteRenderScalarsJob
                    {
                        ActiveIndices = ctx.ActiveIndices, Densities = _densities, Velocities = store.velocities,
                        TypeId = store.typeId, SmoothK = ctx.RenderGradientK, DynamicFoamParams = ctx.RenderDynamicFoamParams,
                        PersistenceLut = ctx.RenderPersistenceLut,
                        OutDensities = store.densities, OutSpeeds = store.renderSpeeds, OutFoam = store.renderFoam,
                    }.Schedule(count, 64, h);
                }

                h.Complete();

                if (lastStep) store.SwapColorBuffers();
                }
                finally
                {
                    contacts.Dispose();
                }
            } // for
            } // try
            finally
            {
                // 循环外一次性释放复用的哈希网格缓冲。 // Free the reused hash-grid buffers once after the loop. // 再利用バッファをループ後に解放。
                if (cellStart.IsCreated) cellStart.Dispose();
                if (sortedSlots.IsCreated) sortedSlots.Dispose();
                if (sortedPositions.IsCreated) sortedPositions.Dispose();
            }
        }

        // 混色网格的格子边长：不小于 H，也不小于会混色的粒子之间最大的接触距离（到 _maxMixReach 为止）。
        // Cell size of the color-mixing grid: at least H, and at least the largest contact distance between mixing particles (up to _maxMixReach).
        // 混色グリッドのセル幅。H 以上かつ混色する粒子間の最大接触距離以上（_maxMixReach まで）。
        private static float MixCellSize(in Liquid2DSolveContext ctx, int count, float h)
        {
            var contact = new NativeArray<float>(1, Allocator.TempJob);
            try
            {
                new MaxMixContactJob
                {
                    ActiveIndices = ctx.ActiveIndices, ActiveCount = count, TypeId = ctx.Store.typeId, Radii = ctx.Store.radii,
                    MixData = ctx.MixData, Contact = contact,
                }.Run();
                return math.clamp(contact[0], h, h * _maxMixReach);
            }
            finally
            {
                contact.Dispose();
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
            for (int i = 3; (long)i * i <= n; i += 2)
                if (n % i == 0) return false;
            return true;
        }

        public void Dispose()
        {
            if (_densities.IsCreated) _densities.Dispose();
            if (_velNext.IsCreated) _velNext.Dispose();
            _capacity = 0;
        }
    }
}
