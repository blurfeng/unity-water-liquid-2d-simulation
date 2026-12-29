using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 流体粒子 SoA（Structure of Arrays）存储。所有逐粒子数据以并列 NativeArray 保存，供 Burst Job 直接读写。
    /// slot 稳定：句柄的 Index 永远等于其 slot 下标，回收时仅置 alive=0 并自增 version，便于句柄失效检测；
    /// 求解时由外部（Liquid2DSimulation）每步重建紧凑的 active 索引表跳过空洞 slot。
    /// Fluid particle SoA (Structure of Arrays) store. All per-particle data lives in parallel NativeArrays for direct
    /// Burst Job read/write. Slots are stable: a handle's Index always equals its slot index; freeing only sets alive=0
    /// and bumps the version (for staleness detection). Each step an external compact active-index list (built by
    /// Liquid2DSimulation) skips holes.
    /// 流体パーティクル SoA ストア。すべての粒子データを並列 NativeArray に保持し、Burst Job が直接読み書きします。
    /// スロットは安定：ハンドルの Index は常にスロット添字と一致し、解放時は alive=0 とバージョン加算のみ。
    /// 解法時は外部（Liquid2DSimulation）が毎ステップ、穴を飛ばすコンパクトな active インデックス表を再構築します。
    /// </summary>
    public sealed class Liquid2DParticleStore : IDisposable
    {
        // 逐粒子数据（SoA）。internal 以便同程序集的求解器/Job 直接访问。
        // Per-particle data (SoA). internal so the same-assembly solver/jobs can access directly.
        // 粒子データ（SoA）。同アセンブリのソルバー/Job が直接アクセスできるよう internal。
        internal NativeArray<float2> positions;
        internal NativeArray<float2> velocities;
        internal NativeArray<float2> predicted;
        internal NativeArray<float4> colors;     // 当前颜色（混色读）。 // current color (mix reads). // 現在色（混色読み）。
        internal NativeArray<float4> colorsNext;  // 混色双缓冲（混色写）。 // mix double-buffer (mix writes). // 混色ダブルバッファ（混色書き）。
        internal NativeArray<float> densities;    // 每粒子渲染密度（EMA 时间平滑，求解器每步写入，供渐变 Foam 模式渲染判断空气混入量）。 // per-particle render density (EMA-smoothed, written by the solver each step; for gradient Foam-mode rendering). // 粒子ごとのレンダー密度（EMA 平滑、Foam モード用）。
        internal NativeArray<float> renderSpeeds; // 每粒子渲染速度大小（EMA 时间平滑，供渐变 Speed 模式渲染）。 // per-particle render speed magnitude (EMA-smoothed, for gradient Speed rendering). // 粒子ごとのレンダー速度（EMA 平滑、Speed 用）。
        internal NativeArray<float> renderFoam;   // 每粒子冲击泡沫累加器 F（Impact 用，跨帧持久：冲击时快升、按持久度慢降）。扩容由 NativeArray.Copy 自动保连续。 // per-particle impact-foam accumulator F (Impact; persistent). Grow preserved by NativeArray.Copy. // 衝撃泡累加器 F。
        internal NativeArray<float> radii;
        internal NativeArray<float> invMass;
        internal NativeArray<int> typeId;        // → 描述符/材质表。 // → descriptor/material table. // → 記述子/マテリアル表。
        internal NativeArray<int> groupId;       // nameTag → int。
        internal NativeArray<float> lifetimeEnd;  // 绝对销毁时间（Time.time）；<=0 表示无限。 // absolute destroy time; <=0 = infinite. // 絶対破棄時刻；<=0 は無限。
        internal NativeArray<float> lastMixTime;
        internal NativeArray<int> versions;
        internal NativeArray<byte> alive;        // 1=存活，0=空闲。 // 1=alive, 0=free. // 1=生存, 0=空き。

        // 渲染插值用，第一次打开时才分配：上一步的位置，和这一帧画面用的位置。 // For render interpolation, allocated when first turned on: the previous step's positions and this frame's positions for rendering. // 描画補間用（初めてオンにした時に確保）。
        private NativeArray<float2> _previousPositions, _interpolatedPositions;
        private bool _hasPrevious, _interpolated;

        /// <summary>画面用的位置：渲染插值生效时在两步之间，否则就是 <see cref="positions"/>。 // Positions to draw: between two steps while render interpolation is in effect, otherwise <see cref="positions"/>. // 描画用の位置。</summary>
        internal NativeArray<float2> RenderPositions => _interpolated ? _interpolatedPositions : positions;

        // 托管栈：只在主线程用；不用 NativeList，免得依赖 2022.3 URP 不自带的 com.unity.collections。 // Managed stack: main thread only; not a NativeList, so no dependency on com.unity.collections (not pulled in by URP on 2022.3). // マネージドスタック：メインスレッドのみ。NativeList を使わず com.unity.collections に依存しない。
        private readonly Stack<int> _freeIndices = new Stack<int>(); // 高水位线以下的空闲 slot 栈。 // free-slot stack below the high-water mark. // 高水位線以下の空きスロットスタック。
        private int _capacity;
        private int _highWater;                   // 曾经被触碰过的 slot 数（[0,_highWater) 可能存活或空闲）。 // slots ever touched. // 触れたスロット数。
        private int _aliveCount;

        /// <summary>
        /// 当前存活粒子数。
        /// Current number of alive particles.
        /// 現在の生存粒子数。
        /// </summary>
        public int Count => _aliveCount;

        /// <summary>
        /// 已触碰 slot 的上界，遍历活动粒子时只需扫描 [0, HighWater)。
        /// Upper bound of touched slots; iterating active particles only needs to scan [0, HighWater).
        /// 触れたスロットの上限。アクティブ粒子の走査は [0, HighWater) のみで十分。
        /// </summary>
        public int HighWater => _highWater;

        /// <summary>
        /// 容量（slot 数）。
        /// Capacity (slot count).
        /// 容量（スロット数）。
        /// </summary>
        public int Capacity => _capacity;

        public Liquid2DParticleStore(int initialCapacity = 1024)
        {
            _capacity = math.max(16, initialCapacity);
            Allocate(_capacity);
            _highWater = 0;
            _aliveCount = 0;
        }

        private void Allocate(int cap)
        {
            const Allocator a = Allocator.Persistent;
            positions = new NativeArray<float2>(cap, a);
            velocities = new NativeArray<float2>(cap, a);
            predicted = new NativeArray<float2>(cap, a);
            colors = new NativeArray<float4>(cap, a);
            colorsNext = new NativeArray<float4>(cap, a);
            densities = new NativeArray<float>(cap, a);
            renderSpeeds = new NativeArray<float>(cap, a);
            renderFoam = new NativeArray<float>(cap, a);
            radii = new NativeArray<float>(cap, a);
            invMass = new NativeArray<float>(cap, a);
            typeId = new NativeArray<int>(cap, a);
            groupId = new NativeArray<int>(cap, a);
            lifetimeEnd = new NativeArray<float>(cap, a);
            lastMixTime = new NativeArray<float>(cap, a);
            versions = new NativeArray<int>(cap, a);
            alive = new NativeArray<byte>(cap, a);
        }

        private static void Grow<T>(ref NativeArray<T> arr, int newCap) where T : struct
        {
            var next = new NativeArray<T>(newCap, Allocator.Persistent);
            NativeArray<T>.Copy(arr, next, arr.Length);
            arr.Dispose();
            arr = next;
        }

        private void GrowTo(int newCap)
        {
            Grow(ref positions, newCap);
            Grow(ref velocities, newCap);
            Grow(ref predicted, newCap);
            Grow(ref colors, newCap);
            Grow(ref colorsNext, newCap);
            Grow(ref densities, newCap);
            Grow(ref renderSpeeds, newCap);
            Grow(ref renderFoam, newCap);
            Grow(ref radii, newCap);
            Grow(ref invMass, newCap);
            Grow(ref typeId, newCap);
            Grow(ref groupId, newCap);
            Grow(ref lifetimeEnd, newCap);
            Grow(ref lastMixTime, newCap);
            Grow(ref versions, newCap);
            Grow(ref alive, newCap);
            if (_previousPositions.IsCreated) { Grow(ref _previousPositions, newCap); Grow(ref _interpolatedPositions, newCap); }
            _capacity = newCap;
        }

        /// <summary>
        /// 分配一个粒子 slot 并初始化逐粒子数据，返回稳定句柄。
        /// Allocate a particle slot, initialize its per-particle data, and return a stable handle.
        /// 粒子スロットを割り当て、データを初期化し、安定したハンドルを返します。
        /// </summary>
        public Liquid2DParticleHandle Allocate(
            float2 position, float2 velocity, float4 color, float radius, float mass,
            int typeIndex, int group, float lifetimeAbsoluteEnd, float now)
        {
            int idx;
            if (_freeIndices.Count > 0)
            {
                idx = _freeIndices.Pop();
            }
            else if (_highWater < _capacity)
            {
                idx = _highWater++;
            }
            else
            {
                GrowTo(_capacity * 3 / 2 + 16);
                idx = _highWater++;
            }

            Teleport(idx, position);
            velocities[idx] = velocity;
            colors[idx] = color;
            colorsNext[idx] = color;
            radii[idx] = radius;
            invMass[idx] = mass > 0f ? 1f / mass : 0f;
            typeId[idx] = typeIndex;
            groupId[idx] = group;
            lifetimeEnd[idx] = lifetimeAbsoluteEnd;
            lastMixTime[idx] = now;
            alive[idx] = 1;
            _aliveCount++;

            return new Liquid2DParticleHandle(idx, versions[idx] + 1); // 从 1 起：没赋值的句柄（0, 0）不会指向第一个粒子。 // From 1 on, so an unassigned handle (0, 0) never points to the first particle. // 1 から始める（未代入のハンドル (0, 0) が最初の粒子を指さないように）。
        }

        /// <summary>
        /// 回收一个 slot（按句柄校验版本）。返回是否真的回收了存活 slot。
        /// Free a slot (validated by handle version). Returns whether an alive slot was actually freed.
        /// スロットを解放（ハンドルのバージョンで検証）。実際に生存スロットを解放したかを返します。
        /// </summary>
        public bool Free(Liquid2DParticleHandle handle)
        {
            if (!IsAlive(handle)) return false;
            return FreeIndex(handle.Index);
        }

        /// <summary>
        /// 按 slot 下标直接回收（内部/批量回收用，调用方需保证下标存活）。
        /// Free directly by slot index (internal/bulk use; caller must ensure the slot is alive).
        /// スロット添字で直接解放（内部/一括用。呼び出し側が生存を保証）。
        /// </summary>
        internal bool FreeIndex(int idx)
        {
            if (idx < 0 || idx >= _highWater || alive[idx] == 0) return false;
            alive[idx] = 0;
            unchecked { versions[idx] = versions[idx] + 1; }
            _freeIndices.Push(idx);
            _aliveCount--;
            return true;
        }

        /// <summary>
        /// 句柄是否仍指向存活粒子（版本一致且 alive）。
        /// Whether the handle still points to an alive particle (matching version and alive).
        /// ハンドルが生存粒子を指すかどうか（バージョン一致かつ alive）。
        /// </summary>
        public bool IsAlive(Liquid2DParticleHandle handle)
        {
            int i = handle.Index;
            return i >= 0 && i < _highWater && alive[i] == 1 && versions[i] + 1 == handle.Version;
        }

        /// <summary>清空所有粒子（保留已分配容量）。 // Clear all particles (keep allocated capacity). // 全粒子をクリア（容量は保持）。</summary>
        public void Clear()
        {
            for (int i = 0; i < _highWater; i++)
            {
                if (alive[i] == 1)
                {
                    alive[i] = 0;
                    unchecked { versions[i] = versions[i] + 1; }
                }
            }
            _freeIndices.Clear();
            _highWater = 0;
            _aliveCount = 0;
        }

        #region Query / Mutate by handle 句柄查询/写入 // ハンドルでの照会/書き込み

        // GPU 模式下粒子数据在 GPU 上：下面读到的位置、速度、颜色是旧值，写入也不会传到 GPU（SetLifetimeEnd 除外，寿命由 CPU 管理）。两种模式都有效的写法是 Liquid2DSimulation 上的 SetPosition、SetVelocity、AddVelocity、SetColor、SetLifetime。
        // In GPU mode the particle data lives on the GPU: positions, velocities and colors read here are stale and writes never reach the GPU (except SetLifetimeEnd; lifetimes are managed on the CPU). Use SetPosition, SetVelocity, AddVelocity, SetColor and SetLifetime on Liquid2DSimulation, which work in both modes.
        // GPU モードでは粒子データは GPU 上にあり、ここで読む位置・速度・色は古い値で、書込みも GPU に届かない（寿命は CPU 管理のため SetLifetimeEnd は有効）。両モードで有効なのは Liquid2DSimulation の SetPosition・SetVelocity・AddVelocity・SetColor・SetLifetime。

        public float2 GetPosition(Liquid2DParticleHandle h) => IsAlive(h) ? positions[h.Index] : float2.zero;
        public float2 GetVelocity(Liquid2DParticleHandle h) => IsAlive(h) ? velocities[h.Index] : float2.zero;
        public Color GetColor(Liquid2DParticleHandle h)
        {
            if (!IsAlive(h)) return Color.clear;
            float4 c = colors[h.Index];
            return new Color(c.x, c.y, c.z, c.w);
        }

        public void SetPosition(Liquid2DParticleHandle h, float2 p) { if (IsAlive(h)) Teleport(h.Index, p); }
        public void SetVelocity(Liquid2DParticleHandle h, float2 v) { if (IsAlive(h)) velocities[h.Index] = v; }
        public void AddVelocity(Liquid2DParticleHandle h, float2 dv) { if (IsAlive(h)) velocities[h.Index] += dv; }
        public void SetColor(Liquid2DParticleHandle h, Color c)
        {
            if (!IsAlive(h)) return;
            var v = new float4(c.r, c.g, c.b, c.a);
            colors[h.Index] = v;
            colorsNext[h.Index] = v;
        }
        public void SetLifetimeEnd(Liquid2DParticleHandle h, float absoluteEnd) { if (IsAlive(h)) lifetimeEnd[h.Index] = absoluteEnd; }

        #endregion

        // 直接放到某处：画面用的位置一起改，免得从原来的地方（或上一个用这个 slot 的粒子那里）拖过来一截。
        // Place a particle somewhere: the render positions follow, so it isn't drawn sliding over from where it (or the slot's previous particle) was.
        // 粒子を直接配置。描画用の位置も合わせ、元の場所から滑って見えるのを防ぐ。
        private void Teleport(int idx, float2 p)
        {
            positions[idx] = p;
            predicted[idx] = p;
            if (_previousPositions.IsCreated) { _previousPositions[idx] = p; _interpolatedPositions[idx] = p; }
        }

        /// <summary>
        /// CPU 求解前调用：<paramref name="keep"/> 为 true 时留一份当前位置。求解后、下一次 <see cref="InterpolatePositions"/> 之前，画面用最新位置。
        /// Called before the CPU solve: keeps a copy of the current positions when <paramref name="keep"/> is true. After the solve the latest positions are drawn until the next <see cref="InterpolatePositions"/>.
        /// CPU の求解前に呼ぶ。<paramref name="keep"/> が true なら現在の位置を保存する。
        /// </summary>
        internal void SavePreviousPositions(bool keep)
        {
            _interpolated = false;
            _hasPrevious = keep;
            if (!keep) return;
            if (!_previousPositions.IsCreated)
            {
                _previousPositions = new NativeArray<float2>(_capacity, Allocator.Persistent);
                _interpolatedPositions = new NativeArray<float2>(_capacity, Allocator.Persistent);
            }
            NativeArray<float2>.Copy(positions, _previousPositions, _highWater);
        }

        /// <summary>算出画面用的位置：0=上一步，1=这一步。 // Compute the positions to draw: 0 = previous step, 1 = current step. // 描画用の位置を計算（0=前ステップ、1=現ステップ）。</summary>
        internal void InterpolatePositions(float t)
        {
            _interpolated = t < 1f && _hasPrevious;
            if (!_interpolated) return;
            new InterpolatePositionsJob
            {
                Previous = _previousPositions, Current = positions, Count = _highWater, T = t, Result = _interpolatedPositions,
            }.Run();
        }

        /// <summary>
        /// 混色双缓冲交换（颜色已写入 colorsNext 后调用）。
        /// Swap the color double-buffer (call after colors have been written into colorsNext).
        /// 混色ダブルバッファを交換（色を colorsNext に書き込んだ後に呼ぶ）。
        /// </summary>
        internal void SwapColorBuffers()
        {
            (colors, colorsNext) = (colorsNext, colors);
        }

        public void Dispose()
        {
            if (positions.IsCreated) positions.Dispose();
            if (velocities.IsCreated) velocities.Dispose();
            if (predicted.IsCreated) predicted.Dispose();
            if (colors.IsCreated) colors.Dispose();
            if (colorsNext.IsCreated) colorsNext.Dispose();
            if (densities.IsCreated) densities.Dispose();
            if (renderSpeeds.IsCreated) renderSpeeds.Dispose();
            if (renderFoam.IsCreated) renderFoam.Dispose();
            if (radii.IsCreated) radii.Dispose();
            if (invMass.IsCreated) invMass.Dispose();
            if (typeId.IsCreated) typeId.Dispose();
            if (groupId.IsCreated) groupId.Dispose();
            if (lifetimeEnd.IsCreated) lifetimeEnd.Dispose();
            if (lastMixTime.IsCreated) lastMixTime.Dispose();
            if (versions.IsCreated) versions.Dispose();
            if (alive.IsCreated) alive.Dispose();
            if (_previousPositions.IsCreated) { _previousPositions.Dispose(); _interpolatedPositions.Dispose(); }
        }
    }
}
