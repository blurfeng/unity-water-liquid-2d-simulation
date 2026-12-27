using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;

namespace Fs.Liquid2D
{
    /// <summary>一个传感器的 blittable 描述，供求解器读取。 // Blittable description of a sensor, read by the solvers. // センサーの blittable 記述（ソルバー用）。</summary>
    internal struct Liquid2DSensorData
    {
        public Liquid2DColliderData Shape;
        public float2 Lower, CellSize; // 格子的左下角和一格的大小（世界单位）。 // Lower-left corner of the grid and the size of a cell (world units). // グリッドの左下と 1 セルの大きさ（ワールド単位）。
        public int GroupMask;          // 同 Liquid2DColliderData.GroupMask。 // Same as Liquid2DColliderData.GroupMask. // Liquid2DColliderData.GroupMask と同じ。
        public byte MatchAll;          // 1 = 数全部液体（没填 nameTag）。 // 1 = count all liquids (no nameTags). // 1 = 全流体を数える（nameTag なし）。
    }

    /// <summary>扁平化后的传感器集合和它们的结果。 // Flattened sensor set and its results. // 平坦化されたセンサー集合とその結果。</summary>
    internal struct Liquid2DSensorBuffer
    {
        public NativeArray<Liquid2DSensorData> Sensors;
        public NativeArray<float2> Points; // 多边形的顶点。 // Polygon vertices. // 多角形の頂点。

        /// <summary>
        /// 每个传感器一段，依次是：区域里有哪些格，哪些格有液体（各 <see cref="Liquid2DSensorRegistry.Cells"/> 行，每行一个 uint，第 x 位是第 x 列），每种描述符的粒子数（按 typeId）。
        /// 异步回读的 GPU 求解器不写它，结果晚几帧自己交出去。
        /// One section per sensor: the cells inside the area, the cells with liquid (<see cref="Liquid2DSensorRegistry.Cells"/> rows each, one uint per row, bit x = column x), then the particle count per descriptor (by typeId).
        /// The GPU solver leaves it alone when it reads back asynchronously, and hands the results over a few frames later.
        /// センサーごとに 1 区画：領域内のセル、流体のあるセル（各 <see cref="Liquid2DSensorRegistry.Cells"/> 行、1 行 = 1 uint、ビット x = 列 x）、記述子ごとの粒子数（typeId 順）。非同期回読の GPU ソルバーは書き込まず、数フレーム後に自分で結果を渡す。
        /// </summary>
        public NativeArray<uint> Results;

        public int Count => Sensors.IsCreated ? Sensors.Length : 0;

        public void Dispose()
        {
            if (!Sensors.IsCreated) return;
            Sensors.Dispose(); Points.Dispose(); Results.Dispose();
        }
    }

    /// <summary>
    /// 一份结果是给哪个传感器的。GPU 的结果晚几帧才到，期间传感器可能被禁用、换了 nameTag，液体也可能已经清空：版本对不上就丢掉。
    /// Which sensor a result is for. GPU results land a few frames late; meanwhile the sensor may have been disabled or given other nameTags, or the liquid cleared: a result with an old version is dropped.
    /// 結果の宛先。GPU の結果は数フレーム遅れて届くため、その間にセンサーの無効化、nameTag の変更、流体のクリアがあれば版が合わず破棄する。
    /// </summary>
    internal struct Liquid2DSensorTicket
    {
        public Liquid2DSensor Sensor;
        public int Version;
        public float2 Lower, CellSize; // 统计那一刻的格子。 // The grid at the time of counting. // 集計した時点のグリッド。
    }

    /// <summary>
    /// 流体传感器注册表。启用的 <see cref="Liquid2DSensor"/> 在此登记；<see cref="Liquid2DSimulation"/> 每个物理步把它们交给求解器，再把结果发回去。
    /// Fluid sensor registry. Enabled <see cref="Liquid2DSensor"/>s register here; every physics step <see cref="Liquid2DSimulation"/> hands them to the solver and passes the results back.
    /// 流体センサーのレジストリ。有効な <see cref="Liquid2DSensor"/> を登録し、<see cref="Liquid2DSimulation"/> が物理ステップごとにソルバーへ渡して結果を返す。
    /// </summary>
    public static class Liquid2DSensorRegistry
    {
        /// <summary>区域的世界包围盒分成 Cells × Cells 格，一行正好一个 uint。须与 compute 的 SENSOR_CELLS 一致。 // The area's world bounding box is split into Cells × Cells cells, one uint per row. Must match SENSOR_CELLS in the compute shader. // 領域のワールド境界ボックスを Cells × Cells に分割（1 行 = 1 uint）。compute の SENSOR_CELLS と一致させる。</summary>
        internal const int Cells = 32;

        private static readonly List<Liquid2DSensor> _active = new List<Liquid2DSensor>();

        // 重用的托管暂存，避免每步 GC。 // Reused managed scratch to avoid per-step GC. // 毎ステップの GC を避ける再利用バッファ。
        private static readonly List<Liquid2DSensorData> _dataScratch = new List<Liquid2DSensorData>();
        private static readonly List<float2> _pointScratch = new List<float2>();
        private static uint[] _resultScratch = Array.Empty<uint>();

        private static int _restored; // 还原过几次快照。 // Times a snapshot was restored. // スナップショットが復元された回数。

        /// <summary>当前注册的传感器数。 // Number of registered sensors. // 登録されたセンサー数。</summary>
        public static int Count => _active.Count;

        internal static void Register(Liquid2DSensor sensor) => _active.Add(sensor);
        internal static void Unregister(Liquid2DSensor sensor) => _active.Remove(sensor);

        /// <summary>把当前所有传感器写成求解器用的缓冲，由调用方释放。 // Writes all current sensors into buffers for the solver; the caller disposes them. // 全センサーをソルバー用バッファに書き込む（解放は呼び出し側）。</summary>
        internal static Liquid2DSensorBuffer BuildBuffer(Allocator allocator, Func<string, int> groupResolver, int typeCount, List<Liquid2DSensorTicket> tickets)
        {
            _dataScratch.Clear();
            _pointScratch.Clear();
            tickets.Clear();
            foreach (var s in _active)
            {
                if (!s || !s.isActiveAndEnabled) continue;
                var data = new Liquid2DSensorData();
                s.Fill(ref data.Shape, _pointScratch);
                data.GroupMask = Liquid2DColliderRegistry.ResolveGroups(s.NameTags, groupResolver, out bool matchAll);
                data.MatchAll = (byte)(matchAll ? 1 : 0);
                s.SetFilter(data.GroupMask, matchAll);
                _dataScratch.Add(data);
                tickets.Add(new Liquid2DSensorTicket { Sensor = s, Version = s.Version });
            }

            int n = _dataScratch.Count;
            var buffer = new Liquid2DSensorBuffer
            {
                Sensors = new NativeArray<Liquid2DSensorData>(n, allocator, NativeArrayOptions.UninitializedMemory),
                Points = new NativeArray<float2>(math.max(1, _pointScratch.Count), allocator, NativeArrayOptions.UninitializedMemory),
                Results = new NativeArray<uint>(n * (2 * Cells + typeCount), allocator),
            };
            for (int i = 0; i < _pointScratch.Count; i++) buffer.Points[i] = _pointScratch[i];
            for (int i = 0; i < n; i++)
            {
                var data = _dataScratch[i];
                Liquid2DColliderMath.ComputeBounds(data.Shape, buffer.Points, out data.Lower, out float2 upper);
                data.CellSize = math.max((upper - data.Lower) / Cells, 1e-6f); // 尺寸为 0、没有顶点的形状：不除以 0，结果就是空的。 // Zero size or no vertices: avoids dividing by 0, and the result is simply empty. // サイズ 0 や頂点なしでも 0 除算を避け、結果は空になる。
                buffer.Sensors[i] = data;
                var ticket = tickets[i];
                ticket.Lower = data.Lower;
                ticket.CellSize = data.CellSize;
                tickets[i] = ticket;
            }
            return buffer;
        }

        /// <summary>把结果交给各个传感器，它们随即触发事件。 // Hands the results to the sensors, which raise their events right away. // 結果を各センサーへ渡す（その場でイベントが発生する）。</summary>
        internal static void Apply(List<Liquid2DSensorTicket> tickets, NativeArray<uint> results)
        {
            // 先整份拷出来：事件里什么都可能做，回读的数组不一定还在。 // Copy it all first: event handlers may do anything, and the readback's array might not survive. // 先に全体をコピー（イベント内で何が起きても安全なように）。
            if (_resultScratch.Length < results.Length) _resultScratch = new uint[results.Length * 3 / 2];
            NativeArray<uint>.Copy(results, _resultScratch, results.Length);
            int stride = results.Length / tickets.Count;
            for (int i = 0; i < tickets.Count; i++)
                if (tickets[i].Sensor.Version == tickets[i].Version) tickets[i].Sensor.Apply(_resultScratch, i * stride, stride - 2 * Cells, tickets[i]);
        }

        /// <summary>液体整个换掉了（还原快照）：还在路上的结果作废，不触发事件。 // The liquid was replaced as a whole (a snapshot was restored): void the results still in flight without raising events. // 流体が丸ごと入れ替わった（スナップショットの復元）：未着の結果を無効にし、イベントは発生させない。</summary>
        internal static void Invalidate()
        {
            _restored++;
            foreach (var s in _active) s.Invalidate();
        }

        /// <summary>液体全部没了：所有传感器归零，还在路上的结果作废。 // All liquid is gone: zero every sensor and void the results still in flight. // 流体がなくなった：全センサーを 0 にし、未着の結果を無効にする。</summary>
        internal static void Drain()
        {
            // 从后往前，每次核对下标：事件里可能禁用、销毁别的传感器。事件里还原了快照时，流体又有了，其余的传感器由下一份结果决定。 // Backwards, checking the index each time: event handlers may disable or destroy other sensors. If one restores a snapshot, there is liquid again, and the next result decides for the remaining sensors. // 後ろから、毎回添字を確認（イベント内で他のセンサーが無効化・破棄され得る）。イベント内で復元されたら流体が戻っているため、残りのセンサーは次の結果で決まる。
            int restored = _restored;
            for (int i = _active.Count - 1; i >= 0 && restored == _restored; i--)
                if (i < _active.Count) _active[i].Drain();
        }
    }
}
