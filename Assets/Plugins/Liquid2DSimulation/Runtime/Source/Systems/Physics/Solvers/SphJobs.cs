using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using static Unity.Mathematics.math;
using float2 = Unity.Mathematics.float2;
using float3 = Unity.Mathematics.float3;
using float4 = Unity.Mathematics.float4;
using int2 = Unity.Mathematics.int2;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 逐 typeId 的混色参数（blittable，供 MixColorJob 读取）。
    /// Per-typeId mixing parameters (blittable, read by MixColorJob).
    /// typeId ごとの混色パラメータ（blittable、MixColorJob が読む）。
    /// </summary>
    public struct Liquid2DMixData
    {
        public byte Enabled;
        public float Speed;
        public byte WithMovement;
        public float MaxSpeed;
        public float Interval;

        public static Liquid2DMixData Disabled => new Liquid2DMixData { Enabled = 0, Speed = 0f, WithMovement = 0, MaxSpeed = 100f, Interval = 0.1f };
    }

    /// <summary>
    /// 2D SPH 双密度光滑核：
    /// 密度用 SpikyPow2、近密度用 SpikyPow3、粘性用 Poly6；压力梯度用对应导数核。
    /// 2D SPH dual-density smoothing kernels: density uses SpikyPow2, near-density uses
    /// SpikyPow3, viscosity uses Poly6; pressure gradient uses the matching derivative kernels.
    /// 2D SPH デュアル密度平滑核。密度 SpikyPow2、近密度 SpikyPow3、粘性 Poly6。
    /// </summary>
    internal static class KernelMath
    {
        public const float PI = 3.14159265358979f;

        public static float Poly6Coef(float h) => 4f / (PI * pow(h, 8f));
        public static float SpikyPow2Coef(float h) => 6f / (PI * pow(h, 4f));
        public static float SpikyPow3Coef(float h) => 10f / (PI * pow(h, 5f));
        public static float DerivSpikyPow2Coef(float h) => 12f / (PI * pow(h, 4f));
        public static float DerivSpikyPow3Coef(float h) => 30f / (PI * pow(h, 5f));

        /// <summary>
        /// 两个粒子完全重合时的压力方向（从 i 指向 j）：按粒子对取一个伪随机方向，i、j 两边互为反向，重合的粒子因此会分开。
        /// 固定方向会让重合的一团粒子朝同一方向加速、永远分不开（例如被压在容器内角的粒子以速度上限飞走）。
        /// Pressure direction (from i towards j) when two particles coincide: a pseudo-random direction per pair, opposite for
        /// i and j, so coincident particles separate. A fixed direction pushed a stacked cluster all the same way, so it never
        /// split (e.g. particles pressed into a container's inner corner flew off at the speed limit).
        /// 2 粒子が完全に重なった場合の圧力方向（i から j へ）：ペアごとの擬似乱数方向で、i と j で逆向きになるため重なった粒子は離れます。
        /// 固定方向だと重なった粒子の塊が同じ向きに加速し続けて離れません（容器の内角に押し込まれた粒子が速度上限で飛び去るなど）。
        /// </summary>
        public static float2 CoincidentDir(int i, int j)
        {
            float angle = hash(new int2(min(i, j), max(i, j))) * (2f * PI / 4294967296f);
            float2 d = new float2(cos(angle), sin(angle));
            return i < j ? d : -d;
        }

        /// <summary>Poly6 核值（粘性）。 // Poly6 value (viscosity). // Poly6 値（粘性）。</summary>
        public static float Poly6(float dst, float h, float coef)
        {
            if (dst >= h) return 0f;
            float v = h * h - dst * dst;
            return v * v * v * coef;
        }

        /// <summary>SpikyPow2 核值（密度）。 // SpikyPow2 value (density). // SpikyPow2 値（密度）。</summary>
        public static float SpikyPow2(float dst, float h, float coef)
        {
            if (dst >= h) return 0f;
            float v = h - dst;
            return v * v * coef;
        }

        /// <summary>SpikyPow3 核值（近密度）。 // SpikyPow3 value (near density). // SpikyPow3 値（近密度）。</summary>
        public static float SpikyPow3(float dst, float h, float coef)
        {
            if (dst >= h) return 0f;
            float v = h - dst;
            return v * v * v * coef;
        }

        /// <summary>SpikyPow2 导数（密度压力梯度幅值）。 // SpikyPow2 derivative. // SpikyPow2 導関数。</summary>
        public static float DerivSpikyPow2(float dst, float h, float coef)
        {
            if (dst > h) return 0f;
            float v = h - dst;
            return -v * coef;
        }

        /// <summary>SpikyPow3 导数（近密度压力梯度幅值）。 // SpikyPow3 derivative. // SpikyPow3 導関数。</summary>
        public static float DerivSpikyPow3(float dst, float h, float coef)
        {
            if (dst > h) return 0f;
            float v = h - dst;
            return -v * v * coef;
        }
    }

    /// <summary>
    /// 外力 + 预测：v += gravity·gravityScale·dt；叠加力场（吸引/排斥）后 predicted = pos + v·predictionFactor。
    /// External forces + prediction: v += gravity·gravityScale·dt; add force fields (attract/repel), then
    /// predicted = pos + v·predictionFactor. 
    /// 外力 + 予測。力場（引力/斥力）を加算（GPU ExternalForces kernel と同一式）。
    /// </summary>
    [BurstCompile]
    public struct ExternalForcesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> ActiveIndices;
        [ReadOnly] public NativeArray<int> TypeId;
        [ReadOnly] public NativeArray<int> GroupId;
        [ReadOnly] public NativeArray<Liquid2DMaterialData> Materials;
        [NativeDisableParallelForRestriction] public NativeArray<float2> Velocities;
        [ReadOnly] public NativeArray<float2> Positions;
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<float2> Predicted;
        [ReadOnly] public NativeArray<Liquid2DForceFieldData> ForceFields;
        public int ForceFieldCount;
        public float2 Gravity;
        public float DT;
        public float PredictionFactor;

        public void Execute(int k)
        {
            int i = ActiveIndices[k];
            float gs = Materials[TypeId[i]].GravityScale;
            int gi = GroupId[i];
            float2 pos = Positions[i];
            float2 v = Velocities[i];

            // 重力按力场重力衰减加权 + 累积径向/切向力场加速度 + 累积速度制动系数（结构对齐参考 ExternalForces）。
            // Gravity weighted by field gravity-attenuation + accumulated radial/swirl field accel + accumulated velocity
            // damping coefficient (structure matches the reference ExternalForces). Must stay in sync with the GPU kernel.
            // 重力を力場の重力減衰で重み付け + 径方向/接線方向の力場加速度を累積 + 速度制動係数を累積（参考と同構造）。
            float gWeight = 1f;
            float2 fieldAccel = float2.zero;
            float damp = 0f;

            for (int f = 0; f < ForceFieldCount; f++)
            {
                var ff = ForceFields[f];
                // 组过滤：matchAll（空 nameTag）作用全部，否则仅作用 groupId 匹配的粒子。 // Group filter. // グループ絞り込み。
                if (ff.MatchAll == 0 && ff.GroupId != gi) continue;
                float2 offset = ff.Center - pos;
                float sqrDst = lengthsq(offset);
                float r = ff.Radius;
                if (sqrDst >= r * r) continue;

                float dst = sqrt(sqrDst);
                float centreT = 1f - dst / r;                  // 线性，1=中心 0=边缘。 // linear, 1=center 0=edge. // 線形。
                float profile = ff.Mode == Liquid2DForceFieldMode.Constant
                    ? 1f
                    : (Mathf.Approximately(ff.Falloff, 1f) ? centreT : pow(centreT, ff.Falloff));

                float2 dir = dst > 1e-6f ? offset / dst : float2.zero;
                float2 perp = new float2(-dir.y, dir.x);       // dir 逆时针转 90°；dir 指向中心，所以正值是顺时针旋转。 // dir rotated CCW; dir points to the center, so positive swirls clockwise. // dir を CCW に 90° 回転。dir は中心向きなので正値は時計回り。

                fieldAccel += dir * (profile * ff.Strength);
                fieldAccel += perp * (profile * ff.SwirlStrength);
                gWeight = min(gWeight, 1f - centreT * ff.GravityAttenuation);
                damp += centreT * ff.VelocityDamping;
            }

            v += (Gravity * gs * gWeight + fieldAccel) * DT;
            if (damp > 0f) v -= v * saturate(damp * DT);

            float2 predicted = pos + v * PredictionFactor;
            // 坏掉的粒子（NaN/无穷）这一子步当作静止在原点，免得它的密度和邻居也变成 NaN；积分 job 随后修好它。与 GPU 的 ExternalForces 一致。
            // Treat broken particles (NaN/Inf) as resting at the origin for this substep so their density and their neighbors don't turn NaN; the integrate job then repairs them. Same as ExternalForces on the GPU.
            // 壊れた粒子（NaN/無限大）はこのサブステップでは原点に静止とみなし、密度や近傍へ NaN を広げない。修復は積分 job が行う。GPU の ExternalForces と同じ。
            if (!all(isfinite(predicted))) { predicted = float2.zero; v = float2.zero; }
            Velocities[i] = v;
            Predicted[i] = predicted;
        }
    }

    /// <summary>
    /// 密度与近密度（在 predicted 上，遍历 3×3 cell，含自身）。
    /// Density and near-density (on predicted positions, scanning 3×3 cells, including self).
    /// 密度と近密度（predicted 上、3×3 cell、自身含む）。
    /// </summary>
    [BurstCompile]
    public struct DensityJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> CellStart;
        [ReadOnly] public NativeArray<int> SortedSlots;
        [ReadOnly] public NativeArray<float2> SortedPositions;
        public int TableSize;
        public float InvCellSize;
        public float H;
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<float2> Densities;

        // 外层按 SortedSlots 顺序遍历（相邻工作项在同一格子、邻居数据留在缓存里），每个粒子只写自己的 slot，结果与遍历顺序无关。
        // The outer loop walks SortedSlots order (neighbouring work items share a cell, so neighbour data stays in cache); each
        // particle writes only its own slot, so the result does not depend on the order. // SortedSlots 順に走査（キャッシュ効率）。
        public void Execute(int k)
        {
            int i = SortedSlots[k];
            float2 pi = SortedPositions[k];
            float h2 = H * H;
            float c2 = KernelMath.SpikyPow2Coef(H);
            float c3 = KernelMath.SpikyPow3Coef(H);

            float density = 0f;
            float nearDensity = 0f;

            int2 ci = Liquid2DHashGrid.CellCoord(pi, InvCellSize);
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int2 qc = ci + new int2(dx, dy);
                int b = Liquid2DHashGrid.Hash(qc, TableSize);
                int start = CellStart[b];
                int end = CellStart[b + 1];
                for (int s = start; s < end; s++)
                {
                    float2 pj = SortedPositions[s];
                    if (!Liquid2DHashGrid.CellCoord(pj, InvCellSize).Equals(qc)) continue;
                    float r2 = lengthsq(pi - pj);
                    if (r2 >= h2) continue;
                    float r = sqrt(r2);
                    density += KernelMath.SpikyPow2(r, H, c2);
                    nearDensity += KernelMath.SpikyPow3(r, H, c3);
                }
            }

            Densities[i] = new float2(density, nearDensity);
        }
    }

    /// <summary>
    /// 把求解器每步临时的密度与速度按时间平滑（EMA，按类型 k）写回 store（按 slot），供渲染层做渐变 Foam / Speed 判断；并据平滑密度的变化速率算 Impact 冲击泡沫累加器写回 store.renderFoam。
    /// 仅在末子步调度一次。OutDensities/OutSpeeds 是跨帧持久的 EMA 累加器：Out = lerp(上帧值, 本帧原始值, SmoothK[typeId])。
    /// SmoothK=1 无平滑；越小越平滑，消除 SPH 逐帧抖动引起的颜色闪烁。渲染读 store.densities（密度比）、store.renderSpeeds（速度）、store.renderFoam（冲击泡沫 F）。
    /// EMA-smooth (per-type k) the solver's per-step density and speed back into the store (by slot) for gradient Foam / Speed; and
    /// compute the Impact impact-foam accumulator from the smoothed-density change rate into store.renderFoam. Scheduled once on the last substep. OutDensities/OutSpeeds are cross-frame
    /// EMA accumulators: Out = lerp(prev, raw, SmoothK[typeId]). SmoothK=1 = no smoothing; smaller = smoother.
    /// 密度と速度を EMA（型ごと k）で平滑して store へ書き戻し。OutDensities/OutSpeeds は跨帧 EMA 累加器。
    /// </summary>
    [BurstCompile]
    public struct WriteRenderScalarsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> ActiveIndices;
        [ReadOnly] public NativeArray<float2> Densities;
        [ReadOnly] public NativeArray<float2> Velocities;
        [ReadOnly] public NativeArray<int> TypeId;
        [ReadOnly] public NativeArray<float> SmoothK; // 按类型 EMA 系数（=1−GradientSmoothing）。 // per-type EMA factor. // 型ごと係数。
        [ReadOnly] public NativeArray<Liquid2DDynamicFoamParams> DynamicFoamParams; // 按类型的动态泡沫累加器参数。 // per-type dynamic-foam accumulator params. // 動的泡累加器パラメータ。
        [ReadOnly] public NativeArray<float> PersistenceLut; // 按类型展开的持久度曲线 LUT（密度比[0,1]→倍率）。 // per-type persistence-curve LUT (density ratio → multiplier). // 型ごとの持続度カーブ LUT。
        // 读写：每个活动粒子的 slot i 唯一，线程间不冲突（禁用 ParallelFor 限制仅因按 i 而非 k 索引）。 // Read/write; each active particle's slot i is unique. // 読み書き。
        [NativeDisableParallelForRestriction] public NativeArray<float> OutDensities;
        [NativeDisableParallelForRestriction] public NativeArray<float> OutSpeeds;
        [NativeDisableParallelForRestriction] public NativeArray<float> OutFoam; // Impact 冲击泡沫累加器 F（跨帧持久：冲击快升、按持久度慢降）。 // impact-foam accumulator F (persistent). // 衝撃泡累加器 F。

        public void Execute(int k)
        {
            int i = ActiveIndices[k];
            int type = TypeId[i];
            float rawD = Densities[i].x;
            float rawS = length(Velocities[i]);
            float pd = OutDensities[i]; // 上一帧的平滑密度（或哨兵<0）。 // previous smoothed density (or sentinel <0). // 前フレーム平滑密度。

            float smD, smS; // 本帧平滑后的密度/速度（渲染 Foam/Speed 读取，也是冲击速率的基准量）。 // this-frame smoothed density/speed. // 平滑後密度/速度。
            bool firstFrame = pd < 0f;
            if (firstFrame)
            {
                // 哨兵（<0）：spawn 后首帧直接快照到本帧真实值（无收敛瞬变）。 // Sentinel: snap to actual on the first frame after spawn. // 哨兵で快照。
                smD = rawD;
                smS = rawS;
            }
            else
            {
                float kk = SmoothK[type];
                smD = pd + (rawD - pd) * kk;                  // = lerp(prev, raw density, kk)。
                smS = OutSpeeds[i] + (rawS - OutSpeeds[i]) * kk; // = lerp(prev, raw speed, kk)。
            }
            OutDensities[i] = smD;
            OutSpeeds[i] = smS;

            // 动态泡沫累加器：生成量 = 密度区域门 × 动态因子（DensityWithImpact→冲击；DensityWithSpeed→速度门控）。
            // 区域门 = 密度亏空(FoamStart/End，FoamStart 卡在内部密度以下排除内部)；动态因子 = Mode==1 ? 速度门控 : 冲击(密度上升率)。
            // F = max(F·Decay, 生成量)。内部/水底(区域门0)、平静/未压实(动态因子0)不产泡；仅动态泡沫来源读取 F。
            // Dynamic-foam accumulator: generation = densityGate × dynamicFactor (impact for DensityWithImpact, speedGate for DensityWithSpeed). // 動的泡累加器。
            var dp = DynamicFoamParams[type];
            float ratio = smD * dp.InvRestDensity;
            float densityGate = saturate((dp.FoamStart - ratio) * dp.FoamRangeInv);
            // 区域门：DensityWithImpact(0)/DensityWithSpeed(1) 用密度亏空门筛选表面；纯 Impact(2) 不筛选，门恒 1（任意位置的快速压实都产泡）。
            // Region gate: DensityWithImpact(0)/DensityWithSpeed(1) use the density-deficit gate; pure Impact(2) skips it (gate=1, any location foams on rapid compression).
            // 領域ゲート：0/1 は密度ゲートで表面を絞る、純 Impact(2) は絞らず門=1。
            float gate = dp.Mode == 2 ? 1f : densityGate;
            float dynamicFactor;
            if (dp.Mode == 1) // DensityWithSpeed：速度门控。 // speed gate. // 速度ゲート。
                dynamicFactor = saturate((smS - dp.SpeedMin) * dp.SpeedRangeInv);
            else // DensityWithImpact(0) / Impact(2)：冲击=密度上升率（减去死区 ImpactRiseMin 后再乘灵敏度）。 // impact = density rise rate minus the ImpactRiseMin deadzone. // 衝撃。
            {
                float rise = firstFrame ? 0f : (smD - pd);
                // 死区：归一化上升率低于 ImpactRiseMin 的部分不产泡，排除轻微扰动的伪冲击波。RiseMin=0 时与旧式等价。
                // Deadzone: rise below ImpactRiseMin produces no foam, excluding weak disturbances' false shockwave. Equivalent to the old formula when RiseMin=0.
                // デッドゾーン：ImpactRiseMin 未満は泡なし。RiseMin=0 で旧式と等価。
                dynamicFactor = saturate((rise * dp.InvRestDensity - dp.ImpactRiseMin) * dp.ImpactStrength);
            }
            float generation = gate * dynamicFactor;
            // 持久度曲线：按每粒子表面度（densityGate，用 Foam Start/End 归一化：0=水底/内部、1=水面）从 LUT 取倍率 mul，
            // 重映射有效持久度 = 基础持久度×mul ⇒ decay = pow(baseDecay, 1/mul)。mul>1 更持久、<1 更快消散、→0 瞬灭。
            // 用表面度而非原始密度比作 X，是为把水面~水底那段窄密度差铺满整条 [0,1]，便于 authoring（水底=曲线左端、水面=右端）。
            // 未启用(PersistenceCurveActive=0)或不持久(baseDecay=0)时跳过，逐位等价旧行为、零开销。
            // Persistence curve: sample multiplier mul from the LUT by surfaceness (densityGate, normalized via Foam Start/End: 0=bottom, 1=surface);
            // effective persistence = base×mul ⇒ decay = pow(baseDecay, 1/mul). Surfaceness (not raw ratio) spreads the narrow surface→bottom band
            // across the full [0,1] curve for easy authoring. Skipped when off or non-persistent. // 表面度で倍率をサンプル。
            float decay = dp.Decay;
            if (dp.PersistenceCurveActive != 0 && decay > 0f)
            {
                int sz = Liquid2DParticleRenderSettings.PersistenceCurveLutSize;
                int xi = clamp((int)(densityGate * (sz - 1) + 0.5f), 0, sz - 1);
                float mul = PersistenceLut[type * sz + xi];
                decay = mul > 1e-4f ? pow(decay, 1f / mul) : 0f;
            }
            OutFoam[i] = firstFrame ? 0f : max(OutFoam[i] * decay, generation);
        }
    }

    /// <summary>
    /// 压力力：pressure = (density - targetDensity·targetDensityScale)·pressureMultiplier；
    /// nearPressure = nearDensity·nearPressureMultiplier·(0.5+cohesion)（cohesion 越高越易结团/表面张力）。
    /// 邻居梯度累加后 v += (pressureForce/density)·dt。
    /// Pressure force. Higher cohesion strengthens near-pressure (clumping / surface tension).
    /// 圧力力。cohesion が高いほど近圧力が強まり結団/表面張力に。
    /// </summary>
    [BurstCompile]
    public struct PressureForceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float2> Densities;
        [ReadOnly] public NativeArray<int> TypeId;
        [ReadOnly] public NativeArray<Liquid2DMaterialData> Materials;
        [ReadOnly] public NativeArray<int> CellStart;
        [ReadOnly] public NativeArray<int> SortedSlots;
        [ReadOnly] public NativeArray<float2> SortedPositions;
        public int TableSize;
        public float InvCellSize;
        public float H;
        public float TargetDensity;
        public float PressureMultiplier;
        public float NearPressureMultiplier;
        [NativeDisableParallelForRestriction] public NativeArray<float2> Velocities;
        public float DT;

        // 由密度求该粒子的压力（含材质静止密度缩放）。 // Pressure from density (with material rest-density scale). // 密度から圧力。
        private float Pressure(float density, int slot)
        {
            float rho0 = TargetDensity * Materials[TypeId[slot]].TargetDensityScale;
            return (density - rho0) * PressureMultiplier;
        }

        private float NearPressure(float nearDensity, int slot)
        {
            var mat = Materials[TypeId[slot]];
            return nearDensity * NearPressureMultiplier * mat.NearPressureMultiplierScale * (0.5f + mat.Cohesion);
        }

        // 外层按 SortedSlots 顺序遍历（相邻工作项在同一格子、邻居数据留在缓存里），每个粒子只写自己的 slot，结果与遍历顺序无关。
        // The outer loop walks SortedSlots order (neighbouring work items share a cell, so neighbour data stays in cache); each
        // particle writes only its own slot, so the result does not depend on the order. // SortedSlots 順に走査（キャッシュ効率）。
        public void Execute(int k)
        {
            int i = SortedSlots[k];
            float2 pi = SortedPositions[k];
            float densityI = Densities[i].x;
            float nearI = Densities[i].y;
            if (densityI <= 1e-8f) return;

            float pressureI = Pressure(densityI, i);
            float nearPressureI = NearPressure(nearI, i);

            float h2 = H * H;
            float cd2 = KernelMath.DerivSpikyPow2Coef(H);
            float cd3 = KernelMath.DerivSpikyPow3Coef(H);

            float2 pressureForce = float2.zero;

            int2 ci = Liquid2DHashGrid.CellCoord(pi, InvCellSize);
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int2 qc = ci + new int2(dx, dy);
                int b = Liquid2DHashGrid.Hash(qc, TableSize);
                int start = CellStart[b];
                int end = CellStart[b + 1];
                for (int s = start; s < end; s++)
                {
                    int j = SortedSlots[s];
                    if (j == i) continue;
                    float2 pj = SortedPositions[s];
                    if (!Liquid2DHashGrid.CellCoord(pj, InvCellSize).Equals(qc)) continue;
                    float2 offset = pj - pi;
                    float r2 = lengthsq(offset);
                    if (r2 >= h2) continue;
                    float r = sqrt(r2);
                    float2 dir = r > 1e-6f ? offset / r : KernelMath.CoincidentDir(i, j);

                    float densityJ = Densities[j].x;
                    float nearJ = Densities[j].y;
                    if (densityJ <= 1e-8f || nearJ <= 1e-8f) continue;

                    float pressureJ = Pressure(densityJ, j);
                    float nearPressureJ = NearPressure(nearJ, j);

                    float sharedP = (pressureI + pressureJ) * 0.5f;
                    float sharedNear = (nearPressureI + nearPressureJ) * 0.5f;

                    pressureForce += dir * KernelMath.DerivSpikyPow2(r, H, cd2) * sharedP / densityJ;
                    pressureForce += dir * KernelMath.DerivSpikyPow3(r, H, cd3) * sharedNear / nearJ;
                }
            }

            Velocities[i] += (pressureForce / densityI) * DT;
        }
    }

    /// <summary>
    /// 粘性（在 predicted 上邻居搜索）：v_next = v + k·Σ(vj-vi)·Poly6，k = (viscosityStrength + material.viscosity)·dt，
    /// 上限 1/(Poly6(0) + ΣPoly6)：到了上限，v_next 正好是自己与邻居速度的加权平均，再大就会越过平均值来回放大（少子步 + 高粘度时发散）。
    /// 写入独立的 velNext 以避免并行读写竞争（随后 CopyVelocityJob 拷回）。与 compute 的 Viscosity 同一公式。
    /// Viscosity (neighbor search on predicted): v_next = v + k·Σ(vj-vi)·Poly6 with k = (viscosityStrength + material.viscosity)·dt,
    /// capped at 1/(Poly6(0) + ΣPoly6). At the cap v_next is exactly the weighted average of the particle's and its neighbors'
    /// velocities; beyond it the result overshoots the average and grows every step (few substeps + high viscosity blew up).
    /// Writes to a separate velNext buffer to avoid parallel read/write races. Same formula as the compute Viscosity kernel.
    /// 粘性。k の上限では v_next が自身と近傍の速度の加重平均になり、それを超えると発散する（少サブステップ + 高粘性）。compute と同じ式。
    /// 並行読み書き競合を避けるため velNext に書き、後で CopyVelocityJob で戻す。
    /// </summary>
    [BurstCompile]
    public struct SphViscosityJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float2> Velocities;
        [ReadOnly] public NativeArray<int> TypeId;
        [ReadOnly] public NativeArray<Liquid2DMaterialData> Materials;
        [ReadOnly] public NativeArray<int> CellStart;
        [ReadOnly] public NativeArray<int> SortedSlots;
        [ReadOnly] public NativeArray<float2> SortedPositions;
        public int TableSize;
        public float InvCellSize;
        public float H;
        public float ViscosityStrength;
        public float DT;
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<float2> VelNext;

        // 外层按 SortedSlots 顺序遍历（相邻工作项在同一格子、邻居数据留在缓存里），每个粒子只写自己的 slot，结果与遍历顺序无关。
        // The outer loop walks SortedSlots order (neighbouring work items share a cell, so neighbour data stays in cache); each
        // particle writes only its own slot, so the result does not depend on the order. // SortedSlots 順に走査（キャッシュ効率）。
        public void Execute(int k)
        {
            int i = SortedSlots[k];
            float2 pi = SortedPositions[k];
            float2 vi = Velocities[i];
            float h2 = H * H;
            float c6 = KernelMath.Poly6Coef(H);
            float strength = ViscosityStrength + Materials[TypeId[i]].Viscosity;

            float2 force = float2.zero;
            float weight = KernelMath.Poly6(0f, H, c6);
            int2 ci = Liquid2DHashGrid.CellCoord(pi, InvCellSize);
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int2 qc = ci + new int2(dx, dy);
                int b = Liquid2DHashGrid.Hash(qc, TableSize);
                int start = CellStart[b];
                int end = CellStart[b + 1];
                for (int s = start; s < end; s++)
                {
                    int j = SortedSlots[s];
                    if (j == i) continue;
                    float2 pj = SortedPositions[s];
                    if (!Liquid2DHashGrid.CellCoord(pj, InvCellSize).Equals(qc)) continue;
                    float r2 = lengthsq(pi - pj);
                    if (r2 >= h2) continue;
                    float w = KernelMath.Poly6(sqrt(r2), H, c6);
                    force += (Velocities[j] - vi) * w;
                    weight += w;
                }
            }

            VelNext[i] = vi + force * min(strength * DT, 1f / weight);
        }
    }

    /// <summary>把 velNext 拷回 velocities（活动粒子）。 // Copy velNext back to velocities (active). // velNext を velocities に戻す。</summary>
    [BurstCompile]
    public struct CopyVelocityJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> ActiveIndices;
        [ReadOnly] public NativeArray<float2> VelNext;
        [NativeDisableParallelForRestriction] public NativeArray<float2> Velocities;

        public void Execute(int k)
        {
            int i = ActiveIndices[k];
            Velocities[i] = VelNext[i];
        }
    }

    /// <summary>
    /// 一个粒子对一个动态体的接触贡献，规约时直接累加。各字段的分量与 <see cref="Liquid2DSolveContext"/> 的 ColliderVelSum / ColliderContact / ColliderBuoyancy 相同。
    /// One particle's contact contribution to one dynamic body, summed as is in the reduce. Components match ColliderVelSum / ColliderContact / ColliderBuoyancy in <see cref="Liquid2DSolveContext"/>.
    /// 1 粒子が 1 動的体に与える接触寄与。規約時にそのまま加算する。成分は <see cref="Liquid2DSolveContext"/> の各累積配列と同じ。
    /// </summary>
    public struct Liquid2DBodyContact
    {
        public int Body;        // 动态体序号，-1 表示空位。 // dynamic body index, -1 = empty. // 動的体番号、-1 は空き。
        public float2 VelSum;
        public float4 Contact;  // xy=接触位置，z=接触数，w=流体密度。 // xy=contact pos, z=count, w=fluid density. // 接触位置、数、密度。
        public float4 Buoyancy; // x=接触数，y=流体密度，z=排开体积，w=壳层覆盖。 // x=count, y=fluid density, z=displaced volume, w=shell coverage. // 数、密度、排除体積、殻層被覆。
    }

    /// <summary>
    /// 把逐粒子的接触采样累加到各动态体（双向耦合 seam）。
    /// Sums the per-particle contact samples into the dynamic bodies (two-way coupling seam).
    /// 粒子ごとの接触サンプルを動的体へ集計（双方向連成 seam）。
    /// </summary>
    [BurstCompile]
    internal struct ReduceContactsJob : IJob
    {
        [ReadOnly] public NativeArray<Liquid2DBodyContact> Contacts;
        public int Count;
        public int ContactsPerParticle;
        public NativeArray<float2> VelSum;
        public NativeArray<float4> Contact;
        public NativeArray<float4> Buoyancy;

        public void Execute()
        {
            for (int k = 0; k < Count; k++)
            for (int c = 0; c < ContactsPerParticle; c++)
            {
                var s = Contacts[k * ContactsPerParticle + c];
                if (s.Body < 0) break; // 接触从前往后填，遇到空位就没有了。 // Slots are filled front to back. // 前から詰めるため空きで終了。
                if (s.Body >= VelSum.Length) continue;
                VelSum[s.Body] += s.VelSum;
                Contact[s.Body] += s.Contact;
                Buoyancy[s.Body] += s.Buoyancy;
            }
        }
    }

    /// <summary>
    /// 积分 + 碰撞：pos += v·dt；遍历碰撞体 <see cref="Liquid2DColliderMath.Project"/> 推出、沿法线反射速度
    /// （回弹 = restitution × collisionDamping）、切向摩擦（friction）；命中动态体时记录入射流体速度+接触位置（相对速度阻力/浮力用，双向耦合）。
    /// Integrate + collide: pos += v·dt; project out of colliders, reflect normal velocity (bounce = restitution ×
    /// collisionDamping), apply tangential friction; on dynamic-body hit, record incoming fluid velocity + contact position
    /// (for relative-velocity drag/buoyancy, two-way coupling).
    /// 積分 + 衝突。コライダーから押し出し、法線速度を反射、接線摩擦；動的体命中時は入射流速+接触位置を記録（相対速度抗力/浮力用）。
    /// </summary>
    [BurstCompile]
    public struct SphIntegrateCollideJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> ActiveIndices;
        [NativeDisableParallelForRestriction] public NativeArray<float2> Positions;
        [NativeDisableParallelForRestriction] public NativeArray<float2> Velocities;
        [ReadOnly] public NativeArray<float> Radii;
        [ReadOnly] public NativeArray<int> TypeId;
        [ReadOnly] public NativeArray<int> GroupId;
        [ReadOnly] public NativeArray<Liquid2DMaterialData> Materials;
        [ReadOnly] public NativeArray<Liquid2DColliderData> Colliders;
        [ReadOnly] public NativeArray<float2> Points;
        [ReadOnly] public NativeArray<float2> Densities;   // (density, nearDensity)，供 Submerge 壳层力的密度门控。 // for Submerge shell-force density gate. // 密度ゲート用。
        public float TargetDensity;                        // 静止密度基准（× 材质 TargetDensityScale = 该粒子静止密度）。 // rest-density base. // 静止密度基準。
        public float DT;
        public float CollisionDamping;
        /// <summary>最大速度限制（0 = 不限制）。 // Max speed clamp (0 = unlimited). // 最大速度制限（0 = 無制限）。</summary>
        public float MaxSpeed;
        public byte HasColliders;
        public byte Accumulate;                            // 1 时记录接触采样。 // record contact samples when 1. // 1 のとき接触サンプル記録。
        /// <summary>每个粒子的接触位数。 // Contact slots per particle. // 粒子ごとの接触枠数。</summary>
        public int ContactsPerParticle;
        // 长度 activeCount × ContactsPerParticle，粒子 k 占 [k × ContactsPerParticle, …)。 // length activeCount × ContactsPerParticle. // 長さ activeCount × ContactsPerParticle。
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<Liquid2DBodyContact> OutContacts;

        public void Execute(int k)
        {
            int i = ActiveIndices[k];
            float2 v = Velocities[i];

            // 非有限值保护（与 compute 一致）：异常速度清零，异常位置回原点，否则粒子永远占着名额、销毁区域也清不掉。
            // Non-finite guard (same as the compute shader): zero a bad velocity, move a bad position to the origin; otherwise the particle holds its slot forever and dead zones can't remove it.
            // 非有限値の保護（compute と同じ）：異常な速度は 0、異常な位置は原点へ。放置すると枠を占有し続け、破棄領域でも消えない。
            if (!all(isfinite(v))) v = float2.zero;

            // 速度限幅：防止压力爆炸导致粒子速度失控乱飞。
            // Speed clamp: prevents runaway particle velocities from pressure explosions.
            // 速度制限：圧力爆発によるパーティクル速度暴走を防ぐ。
            if (MaxSpeed > 0f)
            {
                float spd2 = dot(v, v);
                if (spd2 > MaxSpeed * MaxSpeed)
                    v = v * (MaxSpeed / sqrt(spd2));
            }

            float2 oldP = Positions[i];
            if (!all(isfinite(oldP))) { oldP = float2.zero; v = float2.zero; }
            float2 p = oldP + v * DT;

            // 入射来流速度（碰撞反射前），作为该粒子处局部流速的估计，用于相对速度阻力。 // Incoming flow velocity (pre-collision), local fluid-velocity estimate for relative-velocity drag. // 入射流速。
            float2 vIncoming = v;

            // 正在结算的动态体（同一物体的碰撞器在列表里相邻）。 // The dynamic body being settled (a body's colliders are adjacent in the list). // 集計中の動的体。
            var hit = new BodyHit { Body = -1 };
            int outNext = k * ContactsPerParticle;
            int outEnd = outNext + ContactsPerParticle;

            if (HasColliders == 1)
            {
                int gi = GroupId[i];
                float pr = Radii[i];
                var mat = Materials[TypeId[i]];
                float e = saturate(mat.Restitution) * CollisionDamping;
                // 该粒子 SPH 密度相对静止密度的比例（Submerge 壳层力的密度门控用）：孤立水滴≈0.1~0.2、自由水面≈0.5、内部≈1。 // Particle SPH density / rest (gate for Submerge shell force). // 静止密度比。
                float rho0 = TargetDensity * mat.TargetDensityScale;
                float densityRatio = rho0 > 1e-6f ? Densities[i].x / rho0 : 1f;

                for (int ci = 0; ci < Colliders.Length; ci++)
                {
                    var col = Colliders[ci];
                    // 组过滤：matchAll（空 nameTag 列表）作用全部，否则仅作用 GroupMask 命中位的粒子组（第 gi 位）。掩码只有 32 位，更后面的组不命中。 // Group filter (bitmask; groups past the 32nd never match). // グループ絞り込み（ビットマスク、33 番目以降は不一致）。
                    if (col.MatchAll == 0 && (gi >= 32 || (col.GroupMask & (1 << gi)) == 0)) continue;

                    // Submerge 用膨胀探测半径 pr+band（band=1.5×粒子半径）多探出一圈，用于区分「表面外壳层」与「内部覆盖」；Push 用真实半径。
                    // Submerge inflates the query radius to pr+band (band = 1.5×particle radius) to also catch a ring outside the surface, used to tell the outer shell from interior coverage; Push uses the true radius.
                    // Submerge は探知半径を pr+band（band=1.5×粒子半径）に膨張し、外側の殻層と内部被覆を区別。Push は実半径。
                    float band = pr * 1.5f;
                    float queryR = col.ColliderMode == 0 ? pr : pr + band;
                    // 先比包围盒，碰不到的不用细算。 // Bounding box first: skip whatever is out of reach. // 先に境界ボックスで判定し、届かないものは飛ばす。
                    if (any(p < col.BoundsLower - queryR) || any(p > col.BoundsUpper + queryR)) continue;
                    if (!Liquid2DColliderMath.Project(col, Points, p, queryR, out float2 corr, out float2 n)) continue;

                    // 密度门控因子：仅 Submerge。只对属于真正水体的粒子（高 SPH 密度）施力 + 计入刚体力——孤立低密度水滴 → df≈0 →
                    // 既不被弹飞、也不计入 drag/浮力/阻尼（不会粘在物体上拖慢下落）。Push 恒为 1。阈值 0 则不过滤。
                    // Density-gate factor: Submerge only. Force + body-force accumulation act only on real-fluid particles (high SPH density) — isolated low-density droplets → df≈0 →
                    // neither flung nor counted toward drag/buoyancy/damping (won't stick and slow the body). Push = 1. Threshold 0 disables.
                    // 密度ゲート係数：Submerge のみ。真の水体粒子のみ施力＋剛体力に計上（孤立滴→df≈0）。Push=1。
                    float df = 1f;
                    // 覆盖率门控（仅 Submerge）：col.SubmergeCoverage = 上一帧本体「内部覆盖率」(0~1，桥接器回填)。只有碰撞器几乎被流体覆盖时才对四周流体施位移/飞溅力；
                    // 空中飞散的零散流体覆盖率低 → ≈0 → 不施力（不弹飞）。仅门控流体侧四周施力，刚体侧由桥接器自己的覆盖死区把关。静态碰撞器覆盖率=1（不门控）。
                    // Coverage gate (Submerge only): col.SubmergeCoverage = last frame's interior-coverage fraction (0~1, fed back by the bridge). Apply the surrounding force only when the collider is nearly fully covered;
                    // scattered airborne fluid → low coverage → ≈0 → no force (no fling). Gates the fluid-side force only; body-side handled by the bridge's coverage deadzone. Static colliders: coverage 1 (no gating).
                    // 被覆率ゲート（Submerge のみ）：ほぼ全被覆時のみ四周施力。流体側のみゲート、剛体側はブリッジのデッドゾーンで処理。静的は 1。
                    float coverGate = 1f;
                    if (col.ColliderMode != 0)
                    {
                        float dthr = col.SubmergeFluidDensityThreshold;
                        df = dthr > 1e-4f ? smoothstep(dthr * 0.5f, dthr, densityRatio) : 1f;
                        coverGate = smoothstep(0.3f, 0.85f, col.SubmergeCoverage); // 覆盖率达高膝点→满力、空中(≈0)→不施力、部分覆盖渐入。膝点对打包率尺度稳健，与 compute 同步。 // high knee → full, air → none; robust knees, in sync with compute. // 膝点は compute と同期。
                    }

                    // submergeShell：仅 Submerge 有意义。穿透量 length(corr) 大=深入表面内(内部覆盖)，小=仅在表面外壳层带。 // Submerge only: large penetration = interior coverage, small = outer shell band. // Submerge のみ：貫通大=内部、小=殻層。
                    bool submergeShell = false;

                    if (col.ColliderMode == 0) // Push（默认）：将粒子推出碰撞体外，速度反射 + 摩擦。 // Push (default): eject particle, reflect velocity, apply friction. // 押し出し（デフォルト）：位置修正・速度反射・摩擦。
                    {
                        p += corr;

                        // 速度反射：去掉指向表面内的法向分量，并按回弹系数反弹。 // Reflect velocity: remove inward normal component, bounce by e. // 速度反射。
                        float vn = dot(v, n);
                        if (vn < 0f) v -= (1f + e) * vn * n;

                        // 摩擦：阻尼切向分量。 // Friction: damp tangential component. // 摩擦：接線減衰。
                        if (mat.Friction > 0f)
                        {
                            float2 vt = v - dot(v, n) * n;
                            v -= vt * mat.Friction;
                        }
                    }
                    else // Submerge：粒子可穿过，不修正位置。仅对「表面外壳层」粒子施加 −Velocity 位移力（绕流/水花），内部覆盖粒子不直接加力、由 SPH 自然带动——流场接近 Push（绕过物体回流）且空中重叠粒子不会拖住物体。 // Submerge: pass through, no position correction. Only the outer-shell particles get the −Velocity displacement force (flow-around/splash); interior particles aren't forced directly and are carried by SPH — flow field resembles Push (circulation around the body) and overlapping particles in air don't drag the body. // 水没：位置修正なし。外殻層粒子のみに −Velocity 力、内部は SPH で自然に運ばれる。
                    {
                        // 区分壳层/内部：穿透量 ≤ band 即在表面外壳层带（pr ≤ 表面距 < pr+band）；> band 为内部覆盖（表面距 < pr）。
                        // Shell vs interior: penetration ≤ band ⇒ outer shell band; > band ⇒ interior coverage.
                        // 殻層/内部の判別：貫通 ≤ band は外殻層、> band は内部被覆。
                        submergeShell = length(corr) <= band;
                        if (submergeShell)
                        {
                            float ff = df * coverGate; // 合并力因子（密度门控 × 覆盖率门控，覆盖率门控已在碰撞体级算好）。 // combined force factor (coverage gate computed at collider level). // 合成係数。

                            float colSpeed = length(col.Velocity);

                            // ① 位移耦合（耗散）：把壳层粒子推向碰撞器速度的反方向 −Velocity，让水绕过物体回流（位置交换）。随碰撞器速度从 0 渐入（静止不扰动），有界不过冲 → 稳定。乘 ff。
                            // ① Displacement coupling (dissipative): push shell particles toward −Velocity so fluid flows around the body. Ramped in by collider speed, bounded. ×ff.
                            // ① 変位結合（散逸）：殻層粒子を −Velocity へ。×ff。
                            float gate = col.SubmergeSplashThreshold > 1e-4f ? saturate(colSpeed / col.SubmergeSplashThreshold) : (colSpeed > 0f ? 1f : 0f);
                            v += (-col.Velocity - v) * (saturate(col.SubmergeCoupling) * gate * ff);

                            // ② 高速飞溅（瞬态）：碰撞器速度超过阈值后，沿 −Velocity 非线性注入产生喷溅（向下砸水→水往上溅）。乘 ff。
                            // ② High-speed splash (transient): above the threshold, inject extra velocity nonlinearly along −Velocity (slam down → spray up). ×ff.
                            // ② 高速飛沫（瞬態）：閾値超過時、−Velocity 方向へ非線形に注入。×ff。
                            if (col.SubmergeSplashStrength > 0f && colSpeed > col.SubmergeSplashThreshold)
                            {
                                float t = saturate((colSpeed - col.SubmergeSplashThreshold) / max(col.SubmergeSplashRange, 1e-4f));
                                v += -col.Velocity * (col.SubmergeSplashStrength * t * t * ff);
                            }
                        }
                    }

                    if (Accumulate == 1 && col.Dynamic == 1 && col.BodyIndex >= 0)
                    {
                        // 换了物体：结算上一个。同一物体的多个碰撞器合并成一次接触，拆成几块、叠放几份都不会多算。
                        // The body changed: settle the previous one. Hits on several colliders of one body merge into a single contact, so splitting or stacking colliders never counts twice.
                        // 物体が変わったら前の分を集計。同一物体の複数コライダーへの命中は 1 回の接触にまとめる。
                        if (hit.Body != col.BodyIndex)
                        {
                            WriteContact(hit, vIncoming, pr, mat.Density, ref outNext, outEnd);
                            hit = new BodyHit { Body = col.BodyIndex };
                        }
                        hit.Position = p;
                        if (col.ColliderMode == 0) { hit.Push = true; hit.PushY += corr.y; }
                        else
                        {
                            if (submergeShell) hit.Shell = true; else hit.Interior = true;
                            hit.DensityFactor = max(hit.DensityFactor, df);
                        }
                    }
                }
            }

            if (!all(isfinite(p))) { p = oldP; v = float2.zero; }
            Positions[i] = p;
            Velocities[i] = v;

            if (Accumulate == 1)
            {
                WriteContact(hit, vIncoming, Radii[i], Materials[TypeId[i]].Density, ref outNext, outEnd);
                for (; outNext < outEnd; outNext++) OutContacts[outNext] = new Liquid2DBodyContact { Body = -1 };
            }
        }

        // 一个粒子对一个动态体的命中汇总（该物体全部碰撞器合并）。 // One particle's merged hits on one dynamic body (all its colliders). // 1 粒子の 1 動的体への命中集計。
        private struct BodyHit
        {
            public int Body;
            public bool Push, Shell, Interior;
            public float PushY;         // Push 各次推出量的 y 之和：<0 = 粒子在物体下方。 // summed y of the Push corrections: <0 = particle below the body. // 押し出し量 y の和。
            public float DensityFactor; // Submerge 的密度门控因子。 // density-gate factor of the Submerge hits. // Submerge の密度ゲート係数。
            public float2 Position;
        }

        // 归类（与 compute 的 AddBodyContact 一致）：
        //   阻力、质心：Push，或 Submerge 只碰到表面外壳层；浮力：Push 只算物体下方的，Submerge 算内部覆盖（全方向）；壳层覆盖：Submerge 壳层。
        //   粒子在一块碰撞器内部、又在相邻一块的壳层里时，它在整个物体的内部，不算壳层。
        // Roles (same as AddBodyContact in the compute shader): drag/centroid = Push, or Submerge outer shell only; buoyancy = Push below the body,
        // Submerge interior (all directions); shell coverage = Submerge shell. A particle inside one piece and in the shell of the next is inside the body, not shell.
        // 役割（compute の AddBodyContact と同じ）：抗力/質心＝Push または Submerge 殻層、浮力＝Push は下方のみ・Submerge は内部、殻層被覆＝Submerge 殻層。内部が殻層より優先。
        private void WriteContact(in BodyHit hit, float2 vIncoming, float radius, float density, ref int next, int end)
        {
            // shortcut: 一个粒子同时碰到的动态体超过 ContactsPerParticle 个时，多出的不计；真需要时调大 SphCpuSolver 的 _maxContactsPerParticle。
            // shortcut: bodies beyond ContactsPerParticle touched by one particle at once are not counted; raise _maxContactsPerParticle in SphCpuSolver if that ever matters.
            if (hit.Body < 0 || next >= end) return;
            bool shell = hit.Shell && !hit.Interior;
            bool pushBelow = hit.Push && hit.PushY < 0f;
            float area = 4f * radius * radius; // 每粒子排开面积 (2r)²，Submerge 再乘密度门控。 // per-particle displaced area, density-gated for Submerge. // 粒子ごとの排除面積（Submerge は密度ゲートを乗算）。
            var c = new Liquid2DBodyContact { Body = hit.Body };
            if (hit.Push || shell)
            {
                c.VelSum = vIncoming;
                c.Contact = new float4(hit.Position, 1f, density);
            }
            if (pushBelow || hit.Interior) c.Buoyancy = new float4(1f, density, pushBelow ? area : area * hit.DensityFactor, 0f);
            if (shell) c.Buoyancy.w = area * hit.DensityFactor;
            OutContacts[next++] = c;
        }
    }

    /// <summary>
    /// 销毁区域标记：对每个活动粒子（最终位置）遍历销毁区域，命中组过滤且点落在实心形状内时置 killFlags[k]=1。
    /// 复用 <see cref="Liquid2DColliderMath.Project"/>（particleRadius=0 即"点在形状内"判定）。实际回收 slot 在
    /// <see cref="Liquid2DSimulation"/> 的 Step 后进行。
    /// Dead-zone marking: for each active particle (final position) scan dead zones; when the group filter passes and the
    /// point lies inside the solid shape, set killFlags[k]=1. Reuses <see cref="Liquid2DColliderMath.Project"/>
    /// (particleRadius=0 = point-inside test). Slots are actually recycled after Step in <see cref="Liquid2DSimulation"/>.
    /// 破棄領域マーキング。各活動粒子（最終位置）について破棄領域を走査し、グループ絞り込みを通過かつ点が実心形状内なら
    /// killFlags[k]=1 を設定。
    /// </summary>
    [BurstCompile]
    public struct DeadZoneKillJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> ActiveIndices;
        [ReadOnly] public NativeArray<float2> Positions;
        [ReadOnly] public NativeArray<int> GroupId;
        [ReadOnly] public NativeArray<Liquid2DDeadZoneData> DeadZones;
        [ReadOnly] public NativeArray<float2> Points;
        public int DeadZoneCount;
        [WriteOnly] public NativeArray<byte> KillFlags;

        public void Execute(int k)
        {
            int i = ActiveIndices[k];
            float2 p = Positions[i];
            int gi = GroupId[i];

            byte kill = 0;
            for (int z = 0; z < DeadZoneCount; z++)
            {
                var dz = DeadZones[z];
                // 组过滤：matchAll（空 nameTag）销毁全部，否则仅销毁 groupId 匹配的粒子。
                // Group filter: matchAll (empty nameTag) kills all; otherwise only matching groupId.
                // グループ絞り込み：matchAll は全破棄、それ以外は groupId 一致のみ。
                if (dz.MatchAll == 0 && dz.GroupId != gi) continue;
                // particleRadius=0 → "点是否在实心形状内"。Bounds 模式（invert）反转为"在形状外"。
                // particleRadius=0 → point-inside-solid test. Bounds mode (invert) flips it to "outside the shape".
                // particleRadius=0 → 点が実心形状内か。Bounds モード（invert）は"形状外"に反転。
                bool inside = Liquid2DColliderMath.Project(dz.Shape, Points, p, 0f, out _, out _);
                if (dz.Invert != 0) inside = !inside;
                if (inside)
                {
                    kill = 1;
                    break;
                }
            }

            KillFlags[k] = kill;
        }
    }

    /// <summary>
    /// 传感器：数出每个区域里各种粒子有多少，标出区域里哪些格有液体。结果的排列见 <see cref="Liquid2DSensorBuffer.Results"/>。与 compute 的 ClearSensors、CountSensors 一致。
    /// Sensors: counts the particles of each kind inside every area and marks the cells that hold liquid. For the layout of the results see <see cref="Liquid2DSensorBuffer.Results"/>. Same as ClearSensors and CountSensors in the compute shader.
    /// センサー：各領域内の粒子を種類ごとに数え、流体のあるセルに印を付ける。結果の並びは <see cref="Liquid2DSensorBuffer.Results"/>。compute の ClearSensors・CountSensors と同じ。
    /// </summary>
    [BurstCompile]
    internal struct SensorJob : IJobParallelFor // 一个传感器一项。 // One item per sensor. // センサー 1 個につき 1 件。
    {
        [ReadOnly] public NativeArray<int> ActiveIndices;
        public int ActiveCount;
        [ReadOnly] public NativeArray<float2> Positions;
        [ReadOnly] public NativeArray<float> Radii;
        [ReadOnly] public NativeArray<int> TypeId;
        [ReadOnly] public NativeArray<int> GroupId;
        [ReadOnly] public NativeArray<Liquid2DMaterialData> Materials;
        public float TargetDensity, H;
        [ReadOnly] public NativeArray<Liquid2DSensorData> Sensors;
        [ReadOnly] public NativeArray<float2> Points;
        [NativeDisableParallelForRestriction] public NativeArray<uint> Results; // 传入时全为 0。 // All zero on input. // 入力時はすべて 0。

        public void Execute(int n)
        {
            const int cells = Liquid2DSensorRegistry.Cells;
            var s = Sensors[n];
            int area = Results.Length / Sensors.Length * n, liquid = area + cells, counts = liquid + cells;
            for (int y = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
                if (Inside(s, s.Lower + new float2(x + 0.5f, y + 0.5f) * s.CellSize)) Results[area + y] |= 1u << x;

            for (int k = 0; k < ActiveCount; k++)
            {
                int i = ActiveIndices[k], gi = GroupId[i], type = TypeId[i];
                if (s.MatchAll == 0 && (gi >= 32 || (s.GroupMask & (1 << gi)) == 0)) continue;
                float2 p = Positions[i];
                // 一个粒子盖住离它多远的格：自己的半径，或粒子间距的 0.75 倍（半径很小时，粒子之间的缝也算液体）。这样静止的液体正好连成一片，又不比画面大多少。间距按静止密度算，但不超过 H：隔得更远的粒子不再互相推。
                // How far a particle covers cells: its radius, or 0.75 of the particle spacing (with tiny radii the gaps between particles are liquid too). Resting liquid then forms one piece without growing much beyond what is drawn. The spacing follows from the rest density, but never exceeds H: beyond it particles stop pushing each other.
                // 粒子が覆う距離：自身の半径、または粒子間隔の 0.75 倍（半径が小さくても粒子間の隙間を流体とみなす）。静止した流体がちょうど 1 つにつながる。間隔は静止密度から求めるが H を超えない（それより離れた粒子は押し合わない）。
                float reach = max(Radii[i], 0.75f * min(H, 1f / sqrt(max(1e-4f, TargetDensity * Materials[type].TargetDensityScale))));
                float2 c = (p - s.Lower) / s.CellSize, r = reach / s.CellSize; // 以格为单位。 // In cells. // セル単位。
                if (!all(c + r >= 0f) || !all(c - r <= cells)) continue;
                if (Inside(s, p)) Results[counts + type]++;
                int own = (int)floor(c.y);
                int first = max(min((int)ceil(c.y - r.y - 0.5f), own), 0), last = min(max((int)floor(c.y + r.y - 0.5f), own), cells - 1);
                for (int y = first; y <= last; y++) Results[liquid + y] |= CoveredCells(c, r, y);
            }
        }

        // particleRadius = 0：点是否在实心形状内，同销毁区域。 // particleRadius = 0: point-inside-solid test, as for dead zones. // particleRadius = 0：点が実心形状内か（破棄領域と同じ）。
        private bool Inside(in Liquid2DSensorData s, float2 p) => Liquid2DColliderMath.Project(s.Shape, Points, p, 0f, out _, out _);

        // 第 y 行里被粒子盖住的格：中心离粒子不到 r 的，加上粒子自己所在的那一格（格子比粒子大时，可能没有一个中心够近）。
        // Cells of row y covered by a particle: those whose center is within r, plus the cell the particle is in (when cells are larger than particles, no center may be close enough).
        // y 行目で粒子が覆うセル：中心が r 以内のものと、粒子自身がいるセル（セルが粒子より大きいと中心が届かないことがある）。
        private static uint CoveredCells(float2 c, float2 r, int y)
        {
            float dy = (y + 0.5f - c.y) / r.y, w = r.x * sqrt(max(0f, 1f - dy * dy));
            int first = (int)ceil(c.x - w - 0.5f), last = (int)floor(c.x + w - 0.5f);
            if (y == (int)floor(c.y)) { first = min(first, (int)floor(c.x)); last = max(last, (int)floor(c.x)); }
            first = max(first, 0);
            last = min(last, Liquid2DSensorRegistry.Cells - 1);
            return first > last ? 0u : (uint.MaxValue << first) & (uint.MaxValue >> (Liquid2DSensorRegistry.Cells - 1 - last));
        }
    }

    /// <summary>
    /// 混色时接触距离的上界：会混色的两个不同粒子（至少一个会变色）的半径之和的最大值，不看位置和 NameTag。不混色的液体不计入。
    /// Upper bound of the contact distance when mixing colors: the largest sum of the radii of two different mixing particles, at least one of which changes color, whatever their positions and NameTags. Liquids that don't mix are left out.
    /// 混色時の接触距離の上界：混色する異なる 2 粒子（少なくとも一方は色が変わる）の半径の和の最大値。位置と NameTag は見ない。混色しない液体は除く。
    /// </summary>
    [BurstCompile]
    internal struct MaxMixContactJob : IJob
    {
        [ReadOnly] public NativeArray<int> ActiveIndices;
        public int ActiveCount;
        [ReadOnly] public NativeArray<int> TypeId;
        [ReadOnly] public NativeArray<float> Radii;
        [ReadOnly] public NativeArray<Liquid2DMixData> MixData;
        [WriteOnly] public NativeArray<float> Contact; // 长度 1。 // length 1. // 長さ 1。

        public void Execute()
        {
            float first = 0f, second = 0f, changing = 0f; // 最大、第二大的半径；会变色的粒子里最大的。 // Largest and second largest radius; largest among those that change color. // 最大と 2 番目の半径、色が変わる粒子の最大半径。
            for (int k = 0; k < ActiveCount; k++)
            {
                int i = ActiveIndices[k];
                var m = MixData[TypeId[i]];
                if (m.Enabled == 0) continue;
                float r = Radii[i];
                if (r > first) { second = first; first = r; }
                else second = max(second, r);
                if (m.Speed > 0f) changing = max(changing, r);
            }
            // 最大的那个会变色时，和它配对的最大是第二大的，不能和自己配对。 // If the largest one changes color, its largest partner is the second largest, not itself. // 最大の粒子の色が変わる場合、相手は 2 番目の粒子（自分自身ではない）。
            Contact[0] = changing <= 0f ? 0f : changing >= first ? first + second : changing + first;
        }
    }

    /// <summary>
    /// 邻居混色（Jacobi 双缓冲：读 colors，写 colorsNext）。按 groupId 兼容、接触距离、时间间隔节流。
    /// 在最终位置上重建的网格上执行（grid 由 positions 构建）。
    /// Neighbor color mixing (Jacobi double-buffer). Gated by groupId compatibility, contact distance, per-particle time
    /// interval. Runs on a grid rebuilt from final positions.
    /// 近傍混色（Jacobi ダブルバッファ）。groupId 互換・接触距離・時間間隔でゲート。最終位置のグリッド上で実行。
    /// </summary>
    [BurstCompile]
    public struct MixColorJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> ActiveIndices;
        [ReadOnly] public NativeArray<float2> Positions;
        [ReadOnly] public NativeArray<float2> Velocities;
        [ReadOnly] public NativeArray<float4> Colors;
        [ReadOnly] public NativeArray<int> TypeId;
        [ReadOnly] public NativeArray<int> GroupId;
        [ReadOnly] public NativeArray<float> Radii;
        [ReadOnly] public NativeArray<Liquid2DMixData> MixData;
        [ReadOnly] public NativeArray<int> CellStart;
        [ReadOnly] public NativeArray<int> SortedSlots;
        public int TableSize;
        public float InvCellSize;
        public float Time;
        public int MixMode;
        [NativeDisableParallelForRestriction] public NativeArray<float> LastMixTime;
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<float4> ColorsNext;

        // ---- Oklab 转换（Björn Ottosson 标准实现）。输入/输出均为线性 sRGB [0,1]。 ----
        // Oklab conversion (Björn Ottosson standard). Input/output: linear sRGB [0,1].
        // Oklab 変換（標準実装）。入出力は線形 sRGB [0,1]。
        private static float3 SrgbLinearToOklab(float3 c)
        {
            float l = 0.4122214708f * c.x + 0.5363325363f * c.y + 0.0514459929f * c.z;
            float m = 0.2119034982f * c.x + 0.6806995451f * c.y + 0.1073969566f * c.z;
            float s = 0.0883024619f * c.x + 0.2817188376f * c.y + 0.6299787005f * c.z;
            float lc = sign(l) * pow(max(abs(l), 1e-10f), 1f / 3f);
            float mc = sign(m) * pow(max(abs(m), 1e-10f), 1f / 3f);
            float sc = sign(s) * pow(max(abs(s), 1e-10f), 1f / 3f);
            return new float3(
                0.2104542553f * lc + 0.7936177850f * mc - 0.0040720468f * sc,
                1.9779984951f * lc - 2.4285922050f * mc + 0.4505937099f * sc,
                0.0259040371f * lc + 0.7827717662f * mc - 0.8086757660f * sc);
        }

        private static float3 OklabToSrgbLinear(float3 lab)
        {
            float lc = lab.x + 0.3963377774f * lab.y + 0.2158037573f * lab.z;
            float mc = lab.x - 0.1055613458f * lab.y - 0.0638541728f * lab.z;
            float sc = lab.x - 0.0894841775f * lab.y - 1.2914855480f * lab.z;
            float l = lc * lc * lc;
            float m = mc * mc * mc;
            float s = sc * sc * sc;
            return new float3(
                +4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s,
                -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s,
                -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s);
        }

        // ---- Gossett-Chen RYB 颜料三线性立方体（2004）。输入/输出：sRGB [0,1]。 ----
        // Gossett-Chen RYB pigment trilinear cube (2004). Input/output: sRGB [0,1].
        // Gossett-Chen RYB 顔料三線形立方体（2004）。入出力は sRGB [0,1]。
        private static float3 RybToRgb(float3 ryb)
        {
            // 8 个 RYB 角点对应的 RGB 校准值（艺术家直觉优先）。 // 8 RYB corners → calibrated RGB. // 8 角点の校正 RGB 値。
            float3 c000 = new float3(1f,     1f,     1f    ); // 白 white    白
            float3 c100 = new float3(1f,     0f,     0f    ); // 红 red      赤
            float3 c010 = new float3(1f,     1f,     0f    ); // 黄 yellow   黄
            float3 c001 = new float3(0.163f, 0.373f, 0.6f  ); // 蓝 blue     青 (Prussian)
            float3 c110 = new float3(1f,     0.5f,   0f    ); // 橙 orange   橙
            float3 c101 = new float3(0.5f,   0f,     0.5f  ); // 紫 purple   紫
            float3 c011 = new float3(0f,     0.66f,  0.2f  ); // 绿 green    緑
            float3 c111 = new float3(0.2f,   0.094f, 0f    ); // 黑 black    黒
            float r = ryb.x, y = ryb.y, b = ryb.z;
            float3 c00 = lerp(c000, c100, r);
            float3 c01 = lerp(c001, c101, r);
            float3 c10 = lerp(c010, c110, r);
            float3 c11 = lerp(c011, c111, r);
            float3 c0  = lerp(c00, c10, y);
            float3 c1  = lerp(c01, c11, y);
            return lerp(c0, c1, b);
        }

        // RGB → RYB 逆映射（Newton-Raphson + 解析雅可比，5 次迭代达机器精度）。
        // 精确逆是关键：不精确会让 RybToRgb(RgbToRyb(c))≠c，残差经"亮→RYB坐标减小→更亮"的正反馈累积，
        // 把混合色逐渐冲到纯白。Newton 把色域内残差降到 ~0，反馈增益归零，杜绝白色爬升。
        // RGB → RYB inverse (Newton-Raphson + analytic Jacobian, 5 iters → machine precision).
        // An accurate inverse is essential: inexactness makes RybToRgb(RgbToRyb(c))≠c, and the residual feeds a
        // "brighter → smaller RYB → brighter" positive feedback that drifts mixed colors toward pure white.
        // RGB → RYB 逆写像（Newton 法 + 解析ヤコビアン、5 回で機械精度）。白へのドリフトを根絶。
        private static float3 RgbToRyb(float3 rgb)
        {
            // 8 个 RYB 角点对应 RGB（与 RybToRgb 一致）。 // 8 RYB corners → RGB (matches RybToRgb). // 8 角点。
            float3 c000 = new float3(1f, 1f, 1f);
            float3 c100 = new float3(1f, 0f, 0f);
            float3 c010 = new float3(1f, 1f, 0f);
            float3 c001 = new float3(0.163f, 0.373f, 0.6f);
            float3 c110 = new float3(1f, 0.5f, 0f);
            float3 c101 = new float3(0.5f, 0f, 0.5f);
            float3 c011 = new float3(0f, 0.66f, 0.2f);
            float3 c111 = new float3(0.2f, 0.094f, 0f);

            float3 ryb = new float3(0.5f, 0.5f, 0.5f);
            for (int it = 0; it < 5; it++)
            {
                float r = ryb.x, y = ryb.y, b = ryb.z;
                float3 e00 = lerp(c000, c100, r), e01 = lerp(c001, c101, r);
                float3 e10 = lerp(c010, c110, r), e11 = lerp(c011, c111, r);
                float3 e0 = lerp(e00, e10, y), e1 = lerp(e01, e11, y);
                float3 f = lerp(e0, e1, b);                                  // = RybToRgb(ryb)
                // 雅可比三列（∂f/∂r, ∂f/∂y, ∂f/∂b）。 // Jacobian columns. // ヤコビ列。
                float3 dr = lerp(lerp(c100 - c000, c110 - c010, y), lerp(c101 - c001, c111 - c011, y), b);
                float3 dy = lerp(e10 - e00, e11 - e01, b);
                float3 db = e1 - e0;
                // Cramer 法则解 J·step = (f - rgb)。 // Solve J·step = (f - rgb) via Cramer. // Cramer で解く。
                float3 res = f - rgb;
                float3 vw = cross(dy, db);
                float det = dot(dr, vw);
                float3 step = abs(det) > 1e-6f
                    ? new float3(dot(res, vw), dot(dr, cross(res, db)), dot(dr, cross(dy, res))) / det
                    : res * 0.7f;                                           // 退化时回退梯度步。 // gradient fallback.
                ryb = clamp(ryb - step, 0f, 1f);
            }
            return ryb;
        }

        public void Execute(int k)
        {
            int i = ActiveIndices[k];
            float4 ci = Colors[i];
            var mi = MixData[TypeId[i]];

            if (mi.Enabled == 0 || mi.Speed <= 0f) { ColorsNext[i] = ci; return; }
            if (Time - LastMixTime[i] < mi.Interval) { ColorsNext[i] = ci; return; }

            int gi = GroupId[i];
            float2 pi = Positions[i];
            float ri = Radii[i];

            // Oklab 模式在 Lab 空间逐粒子累积；其余模式在 RGB 空间累积。
            // Oklab mode accumulates per-particle in Lab space; other modes accumulate in RGB.
            float4 accumRgb = float4.zero;
            float3 accumLab = float3.zero;
            float accumAlpha = 0f;
            float wsum = 0f;

            int2 cc = Liquid2DHashGrid.CellCoord(pi, InvCellSize);
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int2 qc = cc + new int2(dx, dy);
                int b = Liquid2DHashGrid.Hash(qc, TableSize);
                int start = CellStart[b];
                int end = CellStart[b + 1];
                for (int s = start; s < end; s++)
                {
                    int j = SortedSlots[s];
                    if (j == i) continue;
                    if (!Liquid2DHashGrid.CellCoord(Positions[j], InvCellSize).Equals(qc)) continue;
                    // group 兼容：相等或任一为 0（空 nameTag 通配）。 // group compatible: equal or either is 0 (empty nameTag wildcard). // group 互換。
                    int gj = GroupId[j];
                    if (gi != gj && gi != 0 && gj != 0) continue;
                    if (MixData[TypeId[j]].Enabled == 0) continue;
                    float contact = ri + Radii[j];
                    if (lengthsq(pi - Positions[j]) >= contact * contact) continue;

                    float4 cj = Colors[j];
                    if (MixMode == 1) // Oklab：在 Lab 空间累积。 // Oklab: accumulate in Lab space. // Lab 空間で累積。
                    {
                        accumLab += SrgbLinearToOklab(cj.xyz);
                        accumAlpha += cj.w;
                    }
                    else if (MixMode == 2) // Ryb：先转 RYB 空间再累积，避免 RGB 平均破坏色相。 // Ryb: convert to RYB first to preserve hue. // RYB 空間に変換してから累積。
                    {
                        accumRgb += new float4(RgbToRyb(cj.xyz), cj.w);
                    }
                    else // LinearRgb
                    {
                        accumRgb += cj;
                    }
                    wsum += 1f;
                }
            }

            if (wsum <= 0f) { ColorsNext[i] = ci; return; }

            float speed = mi.Speed;
            if (speed < 1f && mi.WithMovement == 1)
            {
                float vf = saturate(lengthsq(Velocities[i]) / max(1e-4f, mi.MaxSpeed * mi.MaxSpeed));
                speed = saturate(speed + vf * (1f - speed));
            }

            float4 avg;
            switch (MixMode)
            {
                case 1: // Oklab
                {
                    float3 labSelf = SrgbLinearToOklab(ci.xyz);
                    float3 labAvg = (accumLab + labSelf) / (wsum + 1f);
                    float3 rgbAvg = clamp(OklabToSrgbLinear(labAvg), 0f, 1f);
                    avg = new float4(rgbAvg, (accumAlpha + ci.w) / (wsum + 1f));
                    break;
                }
                case 2: // Ryb (Gossett-Chen 三线性立方体 + 锚定增量，消除往返误差导致的同色漂移/闪烁。)
                {
                    // accumRgb.xyz = 邻居 RYB 之和。锚定到自身：同色时增量恒为 0，结果精确等于 ci。
                    // accumRgb.xyz = sum of neighbour RYBs. Anchor to self: identical colors give a zero delta → exact ci.
                    // accumRgb.xyz = 近傍 RYB の和。自身にアンカー：同色は増分 0 → ci に厳密一致。
                    float3 selfRyb = RgbToRyb(ci.xyz);
                    float3 mixedRyb = (accumRgb.xyz + selfRyb) / (wsum + 1f);
                    float3 deltaRgb = RybToRgb(mixedRyb) - RybToRgb(selfRyb);
                    avg = new float4(clamp(ci.xyz + deltaRgb, 0f, 1f), (accumRgb.w + ci.w) / (wsum + 1f));
                    break;
                }
                default: // 0: LinearRgb
                    avg = (accumRgb + ci) / (wsum + 1f);
                    break;
            }

            ColorsNext[i] = lerp(ci, avg, speed);
            LastMixTime[i] = Time;
        }
    }

    /// <summary>渲染插值：在上一步与这一步的位置之间取值。 // Render interpolation: blend between the previous and the current step's positions. // 描画補間：前ステップと現ステップの位置の間を補間。</summary>
    [BurstCompile]
    internal struct InterpolatePositionsJob : IJob
    {
        [ReadOnly] public NativeArray<float2> Previous, Current;
        public int Count;
        public float T;
        [WriteOnly] public NativeArray<float2> Result;

        public void Execute()
        {
            for (int i = 0; i < Count; i++) Result[i] = lerp(Previous[i], Current[i], T);
        }
    }
}
