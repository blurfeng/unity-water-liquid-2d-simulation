using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 某一刻全部流体粒子的快照：位置、速度、颜色、大小、剩余寿命和泡沫。用 <see cref="Liquid2DSimulation.CaptureSnapshot"/> 拍，用 <see cref="Liquid2DSimulation.RestoreSnapshot"/> 还原，可以还原多次。
    /// 只管流体：刚体、喷射器、随机数、求解参数都不在里面。要写进存档时用 <see cref="ToBytes"/> 和 <see cref="FromBytes"/>。
    /// A snapshot of all fluid particles at one moment: positions, velocities, colors, sizes, remaining lifetimes and foam. Taken with <see cref="Liquid2DSimulation.CaptureSnapshot"/> and restored with <see cref="Liquid2DSimulation.RestoreSnapshot"/>, as many times as you like.
    /// It holds the liquid only, not rigidbodies, spawners, random numbers or solver parameters. To put it into a save file, use <see cref="ToBytes"/> and <see cref="FromBytes"/>.
    /// ある時点の全流体粒子のスナップショット：位置・速度・色・大きさ・残り寿命・泡。<see cref="Liquid2DSimulation.CaptureSnapshot"/> で撮り、<see cref="Liquid2DSimulation.RestoreSnapshot"/> で何度でも復元できる。
    /// 流体だけを含み、剛体・スポナー・乱数・ソルバーのパラメータは含まない。セーブデータに書き込むには <see cref="ToBytes"/> と <see cref="FromBytes"/> を使う。
    /// </summary>
    public sealed class Liquid2DParticleSnapshot
    {
        // 逐粒子的数组一样长，按 slot 顺序排：还原后画的先后不变，画面才和拍的时候一样。 // The per-particle arrays share one length and are in slot order: the drawing order, and so the picture, is the same after a restore. // 粒子ごとの配列は同じ長さで slot 順。復元後も描画順が変わらず、見た目が一致する。
        internal Liquid2DParticleDescriptor[] Table;
        internal string[] Names;      // 和 Table 对应。拍的时候就记下：转成字节时描述符可能已经销毁，名字也只能在主线程读。 // Matches Table. Noted when the snapshot is taken: by the time it is turned into bytes a descriptor may be gone, and names can only be read on the main thread. // Table に対応。バイト列にする時には記述子が破棄されていることがあり、名前はメインスレッドでしか読めないため、取得時に記録する。
        internal int[] Types;         // → Table。
        internal int[] Ages;          // 生成的先后，小的先生成；达到 MaxParticlesPerTag 时从小的开始淘汰。 // Spawn order, smaller = older; MaxParticlesPerTag evicts the smallest first. // 生成順（小さいほど古い）。MaxParticlesPerTag は小さい方から淘汰する。
        internal float2[] Positions, Velocities;
        internal float4[] Colors;
        internal float[] Radii;
        internal float[] Lifetimes;   // 还能活几秒，0 = 不会到期。 // Seconds left, 0 = never expires. // 残り秒数、0 = 期限なし。
        internal float3[] RenderScalars; // 平滑密度、平滑速度、泡沫。 // Smoothed density, smoothed speed, foam. // 平滑密度・平滑速度・泡。

        internal Liquid2DParticleSnapshot() { }

        /// <summary>粒子数。 // Number of particles. // 粒子数。</summary>
        public int Count => Types.Length;

        /// <summary>快照里出现的描述符。<see cref="FromBytes"/> 没找到的那几项是 null。 // The descriptors that occur in the snapshot. Entries <see cref="FromBytes"/> found no descriptor for are null. // スナップショットに含まれる記述子。<see cref="FromBytes"/> で見つからなかった項目は null。</summary>
        public IReadOnlyList<Liquid2DParticleDescriptor> Descriptors => Table;

        #region Bytes 字节 // バイト列

        // 开头 5 个 int：标记、格式版本、粒子数、描述符数、校验和；然后是各描述符的名字（长度 + UTF-8），再是逐粒子的数组，一个接一个。全部小端。
        // Starts with 5 ints: tag, format version, particle count, descriptor count, checksum; then the descriptor names (length + UTF-8) and the per-particle arrays one after another. All little-endian.
        // 先頭に int 5 個（識別子、形式の版、粒子数、記述子数、チェックサム）、続いて記述子名（長さ + UTF-8）、粒子ごとの配列。すべてリトルエンディアン。
        private const int _tag = 0x5344324C; // "L2DS"
        private const int _formatVersion = 1, _headerInts = 5, _checksumOffset = 16, _bytesPerParticle = 60;

        /// <summary>
        /// 转成字节，供写进存档，每个粒子 60 字节。描述符只记资产的名字，所以各种流体的描述符不要重名，存过档以后也不要改名。
        /// Converts the snapshot to bytes for a save file, 60 bytes per particle. Descriptors are stored by asset name only, so give them different names and don't rename them once saves exist.
        /// セーブデータ用のバイト列に変換する（1 粒子 60 バイト）。記述子はアセット名だけを記録するため、名前を重複させず、セーブ後は改名しないこと。
        /// </summary>
        public byte[] ToBytes()
        {
            var names = Array.ConvertAll(Names, Encoding.UTF8.GetBytes);
            int size = _headerInts * sizeof(int) + Count * _bytesPerParticle;
            foreach (var name in names) size += sizeof(int) + name.Length;

            var bytes = new byte[size];
            var to = bytes.AsSpan();
            Write(ref to, new[] { _tag, _formatVersion, Count, names.Length, 0 });
            foreach (var name in names) { Write(ref to, new[] { name.Length }); Write(ref to, name); }
            Write(ref to, Types); Write(ref to, Ages); Write(ref to, Positions); Write(ref to, Velocities);
            Write(ref to, Colors); Write(ref to, Radii); Write(ref to, Lifetimes); Write(ref to, RenderScalars);

            to = bytes.AsSpan(_checksumOffset);
            Write(ref to, new[] { Checksum(bytes) });
            return bytes;
        }

        /// <summary>
        /// 从 <see cref="ToBytes"/> 的字节读回。描述符按资产的名字从 <paramref name="descriptors"/> 里找，先后不限，多给不要紧；少给的那几种流体会跳过，并打一条警告。
        /// Reads a snapshot back from the bytes of <see cref="ToBytes"/>. Descriptors are looked up in <paramref name="descriptors"/> by asset name, in any order; extra ones are fine. Liquids whose descriptor is missing are skipped with a warning.
        /// <see cref="ToBytes"/> のバイト列から読み戻す。記述子は <paramref name="descriptors"/> からアセット名で探す（順不同、余分があってもよい）。見つからない流体は警告を出してスキップする。
        /// </summary>
        /// <param name="bytes"><see cref="ToBytes"/> 的结果。 // The result of <see cref="ToBytes"/>. // <see cref="ToBytes"/> の結果。</param>
        /// <param name="descriptors">存档里可能出现的全部描述符。 // Every descriptor the save may contain. // セーブに含まれ得るすべての記述子。</param>
        /// <exception cref="InvalidDataException">不是快照、已损坏或不完整，或者是更新版本的插件存的。 // Not a snapshot, damaged or incomplete, or saved by a newer version of the plugin. // スナップショットではない、破損・不完全、またはより新しい版で保存された。</exception>
        public static Liquid2DParticleSnapshot FromBytes(byte[] bytes, IReadOnlyList<Liquid2DParticleDescriptor> descriptors)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (descriptors == null) throw new ArgumentNullException(nameof(descriptors));

            // 长度全部核对过才分配内存，免得按损坏的数字去要几个 GB。 // Nothing is allocated before the lengths check out, so a damaged count can't ask for gigabytes. // 長さを確認するまで確保しない（壊れた数値で巨大な確保をしないため）。
            const int headerSize = _headerInts * sizeof(int);
            ReadOnlySpan<byte> from = bytes;
            if (bytes.Length < headerSize) throw new InvalidDataException($"[Liquid2D] Not a particle snapshot: only {bytes.Length} bytes.");
            var header = Read<int>(ref from, _headerInts);
            int version = header[1], count = header[2], tableCount = header[3];
            if (header[0] != _tag) throw new InvalidDataException("[Liquid2D] Not a particle snapshot: these bytes were not made by Liquid2DParticleSnapshot.ToBytes.");
            if (version > _formatVersion) throw new InvalidDataException($"[Liquid2D] This particle snapshot was saved by a newer version of Liquid 2D Simulation (format {version}, this version reads up to {_formatVersion}). Update the plugin to load it.");

            var names = new List<string>();
            bool ok = version > 0 && count >= 0 && tableCount >= 0;
            while (ok && names.Count < tableCount)
            {
                int length = from.Length >= sizeof(int) ? Read<int>(ref from, 1)[0] : -1;
                ok = length >= 0 && length <= from.Length;
                if (ok) names.Add(Encoding.UTF8.GetString(Read<byte>(ref from, length)));
            }
            if (!ok || from.Length != (long)count * _bytesPerParticle || Checksum(bytes) != header[4])
                throw new InvalidDataException($"[Liquid2D] This particle snapshot is damaged or incomplete ({bytes.Length} bytes).");

            var s = new Liquid2DParticleSnapshot
            {
                Types = Read<int>(ref from, count), Ages = Read<int>(ref from, count), Positions = Read<float2>(ref from, count), Velocities = Read<float2>(ref from, count),
                Colors = Read<float4>(ref from, count), Radii = Read<float>(ref from, count), Lifetimes = Read<float>(ref from, count), RenderScalars = Read<float3>(ref from, count),
            };
            foreach (int type in s.Types)
                if ((uint)type >= (uint)names.Count) throw new InvalidDataException("[Liquid2D] This particle snapshot is damaged: a particle refers to a liquid that is not in it.");
            s.FindDescriptors(names, descriptors);
            return s;
        }

        // 按名字对上描述符，去掉找不到描述符的粒子。 // Matches the descriptors by name and removes the particles whose descriptor is missing. // 名前で記述子を対応付け、見つからない粒子を取り除く。
        private void FindDescriptors(List<string> names, IReadOnlyList<Liquid2DParticleDescriptor> descriptors)
        {
            Names = names.ToArray();
            Table = new Liquid2DParticleDescriptor[names.Count];
            var given = new List<Liquid2DParticleDescriptor>();
            foreach (var d in descriptors) if (d && !given.Contains(d)) given.Add(d);
            for (int t = 0; t < names.Count; t++)
            {
                string name = names[t];
                // 重名的依次对应，尽量不混成一种。 // Descriptors sharing a name are matched one after another, so they at least stay apart. // 同名のものは順に対応させる。
                Table[t] = given.Find(d => d.name == name && Array.IndexOf(Table, d) < 0);
                if (given.FindAll(d => d.name == name).Count > 1)
                    Debug.LogWarning($"[Liquid2DParticleSnapshot] Several descriptors are named \"{name}\", so liquids may be mixed up. Give them different names.");
            }

            var keep = new List<int>(Count);
            for (int i = 0; i < Count; i++) if (Table[Types[i]]) keep.Add(i);
            if (keep.Count == Count) return;
            var missing = new List<string>();
            for (int t = 0; t < names.Count; t++) if (!Table[t]) missing.Add($"\"{names[t]}\"");
            Debug.LogWarning($"[Liquid2DParticleSnapshot] Skipped {Count - keep.Count} of {Count} particles: no descriptor named {string.Join(", ", missing)} was given.");

            T[] Pick<T>(T[] a) { var b = new T[keep.Count]; for (int i = 0; i < b.Length; i++) b[i] = a[keep[i]]; return b; }
            Types = Pick(Types); Ages = Pick(Ages); Positions = Pick(Positions); Velocities = Pick(Velocities);
            Colors = Pick(Colors); Radii = Pick(Radii); Lifetimes = Pick(Lifetimes); RenderScalars = Pick(RenderScalars);
        }

        private static void Write<T>(ref Span<byte> to, T[] values) where T : struct
        {
            var from = MemoryMarshal.AsBytes(values.AsSpan());
            from.CopyTo(to);
            to = to.Slice(from.Length);
        }

        private static T[] Read<T>(ref ReadOnlySpan<byte> from, int count) where T : struct
        {
            var values = new T[count];
            var to = MemoryMarshal.AsBytes(values.AsSpan());
            from.Slice(0, to.Length).CopyTo(to);
            from = from.Slice(to.Length);
            return values;
        }

        // FNV-1a，跳过校验和自己的 4 个字节。自己写一份：Unity 的哈希不保证换了版本结果还一样。 // FNV-1a, skipping the checksum's own 4 bytes. Our own copy, as Unity's hashes aren't guaranteed to stay the same across versions. // FNV-1a（チェックサム自身の 4 バイトは飛ばす）。Unity のハッシュは版をまたいだ一致が保証されないため自前。
        private static int Checksum(byte[] bytes)
        {
            uint hash = 2166136261;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (i == _checksumOffset) i += sizeof(int);
                if (i < bytes.Length) hash = unchecked((hash ^ bytes[i]) * 16777619);
            }
            return unchecked((int)hash);
        }

        #endregion
    }

    /// <summary>
    /// 一次正在进行的 <see cref="Liquid2DSimulation.CaptureSnapshot"/>。CPU 管的数据在请求那一刻就全部拷好了；GPU 模式的位置、速度、颜色、泡沫等回读到了再填，那时 slot 可能已经换了粒子，仿真可能已经清空、切换或销毁，都不影响。
    /// A <see cref="Liquid2DSimulation.CaptureSnapshot"/> in progress. Everything the CPU manages is copied at the moment of the request; in GPU mode positions, velocities, colors and foam are filled in when the readbacks land. By then slots may hold other particles and the simulation may have been cleared, switched or destroyed, none of which matters.
    /// 進行中の <see cref="Liquid2DSimulation.CaptureSnapshot"/>。CPU 側のデータは要求時にすべてコピー済みで、GPU モードの位置・速度・色・泡は回読が届いてから埋める。その間に slot の再利用やクリア、切替、破棄があっても影響しない。
    /// </summary>
    internal sealed class Liquid2DSnapshotCapture
    {
        private const byte _scalars = 8, _everything = 255; // 接在 Liquid2DPendingEdits 的 Position、Velocity、Color 后面。 // Follow Position, Velocity and Color of Liquid2DPendingEdits. // Liquid2DPendingEdits の Position・Velocity・Color に続く。

        private readonly Action<Liquid2DParticleSnapshot> _onCaptured;
        private readonly Liquid2DParticleSnapshot _snapshot;
        private readonly int[] _slots;     // 每个粒子的 slot。 // Slot of each particle. // 各粒子の slot。
        private readonly byte[] _keep;     // 逐 slot：哪几样以 store 为准，不用 GPU 上的。 // Per slot: what to take from the store instead of the GPU. // slot ごと：GPU ではなく store の値を使う項目。
        private readonly float2[] _deltas; // 逐 slot：还没上传的速度增量。 // Per slot: velocity increments not uploaded yet. // slot ごと：未アップロードの速度の増分。
        private AsyncGPUReadbackRequest[] _requests = Array.Empty<AsyncGPUReadbackRequest>();
        private bool[] _taken;
        private bool _failed;

        public Liquid2DSnapshotCapture(Action<Liquid2DParticleSnapshot> onCaptured, Liquid2DParticleStore store, IReadOnlyList<Liquid2DParticleDescriptor> descriptors, int[] ageOfSlot, float now)
        {
            _onCaptured = onCaptured;
            int n = store.Count;
            _slots = new int[n];
            _keep = new byte[store.HighWater];
            _deltas = new float2[store.HighWater];
            var s = _snapshot = new Liquid2DParticleSnapshot
            {
                Types = new int[n], Ages = new int[n], Positions = new float2[n], Velocities = new float2[n],
                Colors = new float4[n], Radii = new float[n], Lifetimes = new float[n], RenderScalars = new float3[n],
            };

            var table = new List<Liquid2DParticleDescriptor>();
            var indexOfType = new int[descriptors.Count];
            // 用 Span 读，不必每次都过 NativeArray 的安全检查。 // Spans skip the per-element safety checks of NativeArray. // Span なら NativeArray の要素ごとの安全チェックを避けられる。
            ReadOnlySpan<byte> alive = store.alive.AsReadOnlySpan();
            ReadOnlySpan<int> types = store.typeId.AsReadOnlySpan();
            ReadOnlySpan<float2> positions = store.positions.AsReadOnlySpan(), velocities = store.velocities.AsReadOnlySpan();
            ReadOnlySpan<float4> colors = store.colors.AsReadOnlySpan();
            ReadOnlySpan<float> radii = store.radii.AsReadOnlySpan(), ends = store.lifetimeEnd.AsReadOnlySpan();
            ReadOnlySpan<float> densities = store.densities.AsReadOnlySpan(), speeds = store.renderSpeeds.AsReadOnlySpan(), foam = store.renderFoam.AsReadOnlySpan();
            for (int slot = 0, i = 0; i < n; slot++)
            {
                if (alive[slot] == 0) continue;
                int type = types[slot];
                if (indexOfType[type] == 0) { table.Add(descriptors[type]); indexOfType[type] = table.Count; }
                _slots[i] = slot;
                s.Types[i] = indexOfType[type] - 1;
                s.Ages[i] = ageOfSlot[slot];
                s.Positions[i] = positions[slot];
                s.Velocities[i] = velocities[slot];
                s.Colors[i] = colors[slot];
                s.Radii[i] = radii[slot];
                s.Lifetimes[i] = ends[slot] > 0f ? math.max(1e-4f, ends[slot] - now) : 0f; // 刚好到期、还没回收的也要留一点，0 是不会到期。 // Keep a little for one that has just expired but isn't recycled yet: 0 means never. // 期限切れ直後でも少し残す（0 は期限なし）。
                s.RenderScalars[i] = new float3(densities[slot], speeds[slot], foam[slot]);
                i++;
            }
            s.Table = table.ToArray();
            s.Names = Array.ConvertAll(s.Table, d => d ? d.name : string.Empty);
        }

        /// <summary>GPU 模式：记下还没上传的新粒子和脚本改动，它们以 store 为准。 // GPU mode: note the new particles and script edits not uploaded yet; the store is right for those. // GPU モード：未アップロードの新粒子とスクリプトの変更を記録する（store が正しい）。</summary>
        public void KeepPending(List<int> pendingSpawns, Liquid2DPendingEdits edits)
        {
            foreach (int slot in pendingSpawns) _keep[slot] = _everything;
            foreach (int slot in edits.Slots)
            {
                _keep[slot] |= edits.Changes(slot);
                _deltas[slot] = edits.VelocityDelta(slot);
            }
        }

        /// <summary>GPU 上还没有任何数据，全部以 store 为准。 // Nothing is on the GPU yet: the store is right for everything. // GPU 上にまだデータがなく、すべて store が正しい。</summary>
        public void KeepAll() { _keep.AsSpan().Fill(_everything); SetVelocities(default); }

        public void SetPositions(ReadOnlySpan<float2> gpu) => Overwrite(_snapshot.Positions, gpu, Liquid2DPendingEdits.Position);
        public void SetColors(ReadOnlySpan<float4> gpu) => Overwrite(_snapshot.Colors, gpu, Liquid2DPendingEdits.Color);
        public void SetRenderScalars(ReadOnlySpan<float3> gpu) => Overwrite(_snapshot.RenderScalars, gpu, _scalars);
        public void SetVelocities(ReadOnlySpan<float2> gpu)
        {
            Overwrite(_snapshot.Velocities, gpu, Liquid2DPendingEdits.Velocity);
            for (int i = 0; i < _slots.Length; i++) _snapshot.Velocities[i] += _deltas[_slots[i]];
        }

        private void Overwrite<T>(T[] values, ReadOnlySpan<T> gpu, byte what)
        {
            for (int i = 0; i < _slots.Length; i++)
                if ((_keep[_slots[i]] & what) == 0) values[i] = gpu[_slots[i]];
        }

        /// <summary>位置、速度、颜色、渲染标量，依次四个请求。 // Four requests: positions, velocities, colors, render scalars. // 位置・速度・色・描画スカラーの 4 つの要求。</summary>
        public void WaitFor(params AsyncGPUReadbackRequest[] requests)
        {
            _requests = requests;
            _taken = new bool[requests.Length];
        }

        public bool IsWaiting => _requests.Length > 0;

        /// <summary>
        /// 收下已经到了的回读，返回是不是都齐了。要每帧调用：四份不一定同一帧到，而每份到了只保留一帧。
        /// Takes the readbacks that have landed and returns whether that was all. Call every frame: the four may land in different frames, and each is available for one frame only.
        /// 届いた回読を受け取り、すべて揃ったかを返す。4 つが同じフレームに届くとは限らず、それぞれ 1 フレームしか保持されないため毎フレーム呼ぶこと。
        /// </summary>
        /// <param name="wait">等到齐为止（WebGPU 不能等）。 // Wait until complete (WebGPU can't). // 揃うまで待つ（WebGPU は不可）。</param>
        public bool TryComplete(bool wait)
        {
            bool complete = true;
            for (int r = 0; r < _requests.Length; r++)
            {
                if (_taken[r]) continue;
                if (!SphGpuSolver.IsReady(_requests[r], wait ? int.MinValue / 2 : int.MaxValue)) { complete = false; continue; }
                _taken[r] = true;
                if (_requests[r].hasError) { _failed = true; continue; }
                if (r == 0) SetPositions(_requests[r].GetData<float2>().AsReadOnlySpan());
                else if (r == 1) SetVelocities(_requests[r].GetData<float2>().AsReadOnlySpan());
                else if (r == 2) SetColors(_requests[r].GetData<float4>().AsReadOnlySpan());
                else SetRenderScalars(_requests[r].GetData<float3>().AsReadOnlySpan());
            }
            return complete;
        }

        /// <summary>回调用户；没有收齐或回读出错时给 null。处理函数的异常只记到 Console。 // Calls the user back, with null if something is missing or a readback failed. An exception from the handler is only logged. // ユーザーへコールバックする（揃っていない、または回読に失敗したら null）。例外は記録するだけ。</summary>
        public void Deliver()
        {
            bool complete = !_failed && (_taken == null || Array.TrueForAll(_taken, t => t));
            if (!complete) Debug.LogWarning("[Liquid2DSimulation] CaptureSnapshot failed: the particle data could not be read back from the GPU.");
            try { _onCaptured(complete ? _snapshot : null); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
