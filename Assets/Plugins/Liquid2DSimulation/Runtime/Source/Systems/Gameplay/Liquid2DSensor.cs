using System;
using System.Collections.Generic;
using Fs.Liquid2D.Localization;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Events;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 流体传感器：量出一块区域里有多少流体（粒子数、装满比例、液面高度），并在流体进来、全部离开、达到或低于设定比例时触发事件。做倒水、接水、液位开关用。
    /// CPU 与 GPU 模式都能用，主线程不等 GPU：CPU 模式当步就有结果，GPU 模式晚几帧（一般 1～3 帧）。区域跟着物体移动、旋转、缩放，宽和高最好是粒子直径的几倍到三十几倍：太小读不准；太大时零散的水滴会被算大，大水池请分成几个传感器。
    /// 禁用组件时各项归零，不触发事件；<see cref="Liquid2DSimulation.ClearAll"/> 和流体全部消失时归零并触发事件。
    /// Fluid sensor: measures how much liquid is in an area (particle count, fill ratio, surface height) and raises events when liquid enters, when all of it has left, and when a set ratio is reached or lost. For pouring, catching and level switches.
    /// Works in both CPU and GPU mode without making the main thread wait for the GPU: results are ready in the same step in CPU mode and a few frames late (usually 1–3) in GPU mode. The area moves, rotates and scales with its object. Its width and height are best kept between a few and thirty-odd particle diameters: smaller is inaccurate, and in a larger one scattered drops are overestimated, so split big pools into several sensors.
    /// Disabling the component zeroes everything without raising events; <see cref="Liquid2DSimulation.ClearAll"/>, or the last particle disappearing, zeroes everything and raises them.
    /// 流体センサー：領域内の流体の量（粒子数、充填率、液面の高さ）を測り、流体が入ったとき、すべて出たとき、設定した割合に達した・下回ったときにイベントを発生させる。注ぐ、受け止める、液位スイッチなどに使う。
    /// CPU・GPU どちらのモードでも使え、メインスレッドは GPU を待たない。CPU モードでは同じステップで、GPU モードでは数フレーム（通常 1～3）遅れて結果が出る。領域はオブジェクトの移動・回転・スケールに追従する。幅と高さは粒子直径の数倍～三十数倍が目安。小さすぎると不正確になり、大きすぎると飛び散った水滴が過大に数えられるため、大きな水槽は複数のセンサーに分けること。
    /// コンポーネントを無効にするとイベントなしで 0 に戻る。<see cref="Liquid2DSimulation.ClearAll"/> や流体がすべて消えたときは 0 に戻してイベントを発生させる。
    /// </summary>
    [AddComponentMenu("Liquid 2D/Gameplay/Liquid 2D Sensor")]
    public class Liquid2DSensor : Liquid2DZone
    {
        [SerializeField, LocalizationTooltip(
             "只数这些 nameTag 的流体，可以填几个。留空 = 全部流体。",
             "Count only liquids with one of these nameTags. Empty = all liquids.",
             "これらの nameTag の流体だけを数える（複数可）。空 = すべての流体。")]
        private List<string> _nameTags = new List<string>();

        [SerializeField, Range(0.01f, 1f), LocalizationTooltip(
             "设定比例：装满比例达到它时触发 On Threshold Reached。1 = 全满；液面总会晃动，表示“满了”建议用 0.8～0.95。",
             "Set ratio: On Threshold Reached fires when the fill ratio reaches it. 1 = completely full; the surface always sways, so 0.8–0.95 is better for \"full\".",
             "設定する割合：充填率がこの値に達すると On Threshold Reached が発生。1 = 完全に満杯。液面は常に揺れるため「満杯」には 0.8～0.95 を推奨。")]
        private float _threshold = 0.8f;

        [SerializeField, Range(0f, 0.5f), LocalizationTooltip(
             "回差：达到之后，装满比例要比设定比例低这么多，才触发 On Threshold Lost。水面晃动时事件来回触发就调大。要小于设定比例，否则流空才触发。",
             "Hysteresis: once reached, the fill ratio must drop this far below the set ratio before On Threshold Lost fires. Raise it if the events keep toggling while the surface sways. Keep it below the set ratio, or the event only fires once the area is empty.",
             "ヒステリシス：到達後、充填率が設定値よりこの分だけ下がると On Threshold Lost が発生。液面の揺れでイベントが繰り返し発生する場合は大きくする。設定値より小さくすること（そうでないと空になるまで発生しない）。")]
        private float _hysteresis = 0.05f;

        [Header("Events")]
        [SerializeField, LocalizationTooltip(
             "区域里原来没有流体，现在有了。",
             "The area had no liquid and now has some.",
             "空だった領域に流体が入ったとき。")]
        private UnityEvent _onLiquidEntered = new UnityEvent();

        [SerializeField, LocalizationTooltip(
             "区域里的流体全部离开了。",
             "All liquid has left the area.",
             "領域内の流体がすべてなくなったとき。")]
        private UnityEvent _onLiquidEmptied = new UnityEvent();

        [SerializeField, LocalizationTooltip(
             "装满比例达到设定比例。",
             "The fill ratio reached the set ratio.",
             "充填率が設定値に達したとき。")]
        private UnityEvent _onThresholdReached = new UnityEvent();

        [SerializeField, LocalizationTooltip(
             "达到之后又低于设定比例减去回差。",
             "After being reached, the fill ratio fell below the set ratio minus the hysteresis.",
             "到達後、充填率が設定値からヒステリシスを引いた値を下回ったとき。")]
        private UnityEvent _onThresholdLost = new UnityEvent();

        private int[] _counts = Array.Empty<int>(); // 按 typeId。区域空了也不清，读的时候先看 ParticleCount。 // By typeId. Not cleared when the area empties; readers check ParticleCount first. // typeId 順。空になっても消さず、読むときに先に ParticleCount を見る。
        private float2 _lower, _cellSize; // 最近一份结果的格子。 // Grid of the latest result. // 最新の結果のグリッド。
        private int _surfaceRow; // 液面在第几行格子的顶，0 = 没有液面。 // The surface is the top of this row (counted from 1), 0 = no surface. // 液面が何行目の上端か（0 = 液面なし）。
        private int _groupMask;
        private bool _matchAll;
        private int _disabled, _restored; // 禁用过几次，还原过几次快照。 // Times disabled, and times a snapshot was restored. // 無効化された回数と、スナップショットが復元された回数。

        /// <summary>只数这些 nameTag 的流体（空 = 全部）。运行时可以增删，从下一个物理步起生效。 // Count only liquids with one of these nameTags (empty = all). May be changed at runtime; takes effect from the next physics step. // これらの nameTag の流体だけを数える（空 = 全部）。実行時に変更可能で、次の物理ステップから有効。</summary>
        public List<string> NameTags => _nameTags;

        /// <summary>设定比例（0～1）。 // Set ratio (0–1). // 設定する割合（0～1）。</summary>
        public float Threshold { get => _threshold; set => _threshold = Mathf.Clamp01(value); }

        /// <summary>回差：达到之后，要低于设定比例这么多才算没达到。 // Hysteresis: how far below the set ratio the fill ratio must drop to count as lost. // ヒステリシス：到達後、設定値をどれだけ下回ったら未到達とみなすか。</summary>
        public float Hysteresis { get => _hysteresis; set => _hysteresis = Mathf.Max(0f, value); }

        /// <summary>中心在区域里的粒子数。 // Number of particles whose center is in the area. // 中心が領域内にある粒子の数。</summary>
        public int ParticleCount { get; private set; }

        /// <summary>
        /// 装满比例（0～1）：区域里被流体盖住的面积 ÷ 区域面积。不是数粒子算的：静止的粒子会被压密，也贴不到杯壁上，按数量算会差很多。没有粒子时为 0。
        /// Fill ratio (0–1): the part of the area covered by liquid. Not derived from the particle count, which would be far off: resting particles are compressed and stay a radius away from walls. 0 without particles.
        /// 充填率（0～1）：領域のうち流体に覆われた面積の割合。粒子数からは求めない（静止した粒子は圧縮され壁から半径分離れるため、大きくずれる）。粒子がなければ 0。
        /// </summary>
        public float FillRatio { get; private set; }

        /// <summary>装满比例是否达到了设定比例（带回差，和事件一致）。 // Whether the fill ratio has reached the set ratio (with hysteresis, in step with the events). // 充填率が設定値に達しているか（ヒステリシス込み、イベントと一致）。</summary>
        public bool IsThresholdReached { get; private set; }

        /// <summary>区域里原来没有流体，现在有了。 // The area had no liquid and now has some. // 空だった領域に流体が入ったとき。</summary>
        public UnityEvent OnLiquidEntered => _onLiquidEntered;

        /// <summary>区域里的流体全部离开了。 // All liquid has left the area. // 領域内の流体がすべてなくなったとき。</summary>
        public UnityEvent OnLiquidEmptied => _onLiquidEmptied;

        /// <summary>装满比例达到 <see cref="Threshold"/>。 // The fill ratio reached <see cref="Threshold"/>. // 充填率が <see cref="Threshold"/> に達したとき。</summary>
        public UnityEvent OnThresholdReached => _onThresholdReached;

        /// <summary>达到之后又低于 <see cref="Threshold"/> 减去 <see cref="Hysteresis"/>。 // After being reached, the fill ratio fell below <see cref="Threshold"/> minus <see cref="Hysteresis"/>. // 到達後、充填率が <see cref="Threshold"/> − <see cref="Hysteresis"/> を下回ったとき。</summary>
        public UnityEvent OnThresholdLost => _onThresholdLost;

        /// <summary>变了就说明还在路上的结果已经过期。 // A change means the results still in flight are out of date. // 変わったら未着の結果は期限切れ。</summary>
        internal int Version { get; private set; }

        /// <summary>区域里某种流体的粒子数。 // Number of particles of one liquid in the area. // 領域内の特定の流体の粒子数。</summary>
        public int GetParticleCount(Liquid2DParticleDescriptor descriptor)
        {
            // 描述符上记的序号可能是上一个仿真实例留下的，要核对。 // The index stored on the descriptor may be left over from a previous simulation instance, so verify it. // 記述子の番号は以前のシミュレーションの残りかもしれないため確認する。
            int id = descriptor ? descriptor.RuntimeTypeId : -1;
            if (ParticleCount == 0 || (uint)id >= (uint)_counts.Length || !Liquid2DSimulation.HasInstance) return 0;
            var known = Liquid2DSimulation.Instance.Descriptors;
            return id < known.Count && known[id] == descriptor ? _counts[id] : 0;
        }

        /// <summary>
        /// 液面的世界 Y 坐标。溅起的水滴和倒下来的细流不算。没有液面时（空的，或流体还没铺过区域的一半宽）返回 false，这时不要用 <paramref name="height"/>。
        /// World Y coordinate of the liquid surface. Splashed drops and a thin falling stream don't count. Returns false, and <paramref name="height"/> is meaningless, when there is no surface: the area is empty, or the liquid doesn't span half its width yet.
        /// 液面のワールド Y 座標。跳ねた水滴や細い流れは数えない。液面がない場合（空、または流体がまだ領域の幅の半分に広がっていない）は false を返す（そのとき <paramref name="height"/> は使わないこと）。
        /// </summary>
        public bool TryGetSurfaceHeight(out float height)
        {
            height = _lower.y + _surfaceRow * _cellSize.y;
            return _surfaceRow > 0;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Liquid2DSensorRegistry.Register(this);
        }

        protected virtual void OnDisable()
        {
            Liquid2DSensorRegistry.Unregister(this);
            Version++;
            _disabled++;
            ParticleCount = _surfaceRow = 0;
            FillRatio = 0f;
            IsThresholdReached = false;
        }

        /// <summary>注册表每步调用：nameTag 对应的组变了，按旧的组数出来的结果就作废。 // Called by the registry every step: when the groups behind the nameTags change, results counted with the old ones are void. // レジストリが毎ステップ呼ぶ。nameTag のグループが変わったら、古い条件で数えた結果を無効にする。</summary>
        internal void SetFilter(int groupMask, bool matchAll)
        {
            if (groupMask == _groupMask && matchAll == _matchAll) return;
            _groupMask = groupMask;
            _matchAll = matchAll;
            Version++;
        }

        /// <summary>收下一份结果，排列见 <see cref="Liquid2DSensorBuffer.Results"/>。 // Takes a result; for the layout see <see cref="Liquid2DSensorBuffer.Results"/>. // 結果を受け取る（並びは <see cref="Liquid2DSensorBuffer.Results"/>）。</summary>
        internal void Apply(uint[] results, int start, int typeCount, in Liquid2DSensorTicket ticket)
        {
            const int cells = Liquid2DSensorRegistry.Cells;
            int area = 0, covered = 0, particles = 0;
            for (int y = start; y < start + cells; y++)
            {
                area += math.countbits(results[y]);
                covered += math.countbits(results[y] & results[y + cells]);
            }
            int counts = start + 2 * cells;
            for (int t = 0; t < typeCount; t++) particles += (int)results[counts + t];
            if (particles > 0)
            {
                if (_counts.Length != typeCount) _counts = new int[typeCount];
                for (int t = 0; t < typeCount; t++) _counts[t] = (int)results[counts + t];
            }

            // 液面：从上往下，第一片够大的流体的顶。一片 = 相邻的、一半以上有流体的行。倾斜的杯口、圆的顶上很窄，一两滴水就能占满一行，所以不到全部流体 1/8 的不算。
            // Surface: from the top down, the top of the first large enough piece of liquid. A piece = adjacent rows that are more than half covered. The rim of a tilted cup and the top of a circle are so narrow that a drop or two fill a row, hence pieces under 1/8 of all the liquid don't count.
            // 液面：上から順に、最初の十分大きな流体のかたまりの上端。かたまり = 半分以上が流体の連続した行。傾いたコップの縁や円の上部は狭く 1～2 滴で 1 行が埋まるため、全体の 1/8 未満は数えない。
            int surface = 0;
            for (int y = cells - 1, top = 0, piece = 0; y >= 0 && surface == 0; y--)
            {
                int row = math.countbits(results[start + y] & results[start + y + cells]);
                if (row * 2 <= math.countbits(results[start + y])) { piece = 0; continue; }
                if (piece == 0) top = y + 1;
                piece += row;
                if (piece * 8 >= covered) surface = top;
            }

            _lower = ticket.Lower;
            _cellSize = ticket.CellSize;
            if (particles > 0) Publish(particles, (float)covered / math.max(1, area), surface);
            else Publish(0, 0f, 0); // 只有外面的粒子蹭到边上时，也算空的。 // Particles outside that merely brush the edge don't count. // 外側の粒子が縁に触れているだけなら空とみなす。
        }

        /// <summary>流体整个换掉了：还在路上的结果作废，读数留着，等下一份结果。 // The liquid was replaced as a whole: void the results still in flight, keep the readings until the next result. // 流体が丸ごと入れ替わった：未着の結果を無効にし、次の結果まで現在の値を保つ。</summary>
        internal void Invalidate() { Version++; _restored++; }

        /// <summary>流体全部没了：归零，还在路上的结果作废。 // All liquid is gone: zero everything and void the results still in flight. // 流体がなくなった：0 に戻し、未着の結果を無効にする。</summary>
        internal void Drain()
        {
            Version++;
            if (ParticleCount > 0) Publish(0, 0f, 0);
        }

        // 记下结果，再触发事件。事件里若禁用了组件或清空了流体（版本变了），这份结果就过期了，后面的事件不再触发。结果本来就是空的时，再清空一次也还是空的，只有禁用或还原了快照才算过期。
        // Stores the result, then raises the events. If a handler disables the component or clears the liquid (the version changes), this result is out of date and the remaining events are skipped. A result that is empty anyway stays valid when the liquid is cleared again; only disabling the component or restoring a snapshot voids it.
        // 結果を保存してからイベントを発生させる。ハンドラー内で無効化やクリアが行われたら（版が変わる）、残りのイベントは発生させない。もともと空の結果はクリアされても空のままなので、無効化かスナップショットの復元のときだけ無効とする。
        private void Publish(int particles, float fillRatio, int surfaceRow)
        {
            int version = Version, disabled = _disabled, restored = _restored;
            var before = (ParticleCount, FillRatio, _surfaceRow);
            bool had = ParticleCount > 0, has = particles > 0;
            bool Expired() => has ? version != Version : disabled != _disabled || restored != _restored;
            ParticleCount = particles;
            FillRatio = fillRatio;
            _surfaceRow = surfaceRow;

            if (has && !had) Raise(_onLiquidEntered);
            if (Expired()) return;
            bool reached = has && fillRatio >= (IsThresholdReached ? _threshold - _hysteresis : _threshold);
            if (reached != IsThresholdReached)
            {
                IsThresholdReached = reached;
                Raise(reached ? _onThresholdReached : _onThresholdLost);
                if (Expired())
                {
                    // 在“低于设定比例”里还原了快照：流空没流空由下一份结果决定，所以粒子数放回去，不然真流空了也不再触发。 // A snapshot was restored in "threshold lost": the next result decides whether the area is empty, so put the count back, or "emptied" would never be raised. // 「下回った」の中で復元された：空かどうかは次の結果で決まるため粒子数を戻す（戻さないと本当に空でもイベントが発生しない）。
                    if (!has && disabled == _disabled) (ParticleCount, FillRatio, _surfaceRow) = before;
                    return;
                }
            }
            if (had && !has) Raise(_onLiquidEmptied);
        }

        // 处理函数抛出的异常只记到 Console，不然会打断这一步的求解、别的传感器和 ClearAll。 // An exception from a handler is only logged; otherwise it would interrupt the physics step, the other sensors and ClearAll. // ハンドラーの例外は記録するだけにする（物理ステップ、他のセンサー、ClearAll を中断させないため）。
        private void Raise(UnityEvent e)
        {
            try { e.Invoke(); }
            catch (Exception x) { Debug.LogException(x, this); }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
            DrawOutline();
            if (!Application.isPlaying || !isActiveAndEnabled) return;

            // Play 时：液面画一条线，下面写装满比例和液面高度。写在左端，免得压在杯壁上看不清。 // In Play mode: a line at the surface with the fill ratio and surface height below its left end, where no cup wall hides them. // Play 中：液面に線を引き、その左端の下に充填率と液面の高さを表示（コップの壁に重ならないように）。
            Vector3 at = transform.position;
            string label = $"{FillRatio * 100f:F0}%";
            if (TryGetSurfaceHeight(out float y))
            {
                at = new Vector3(_lower.x, y, at.z);
                Gizmos.DrawLine(at, at + new Vector3(_cellSize.x * Liquid2DSensorRegistry.Cells, 0f, 0f));
                label = $"\n{label}  y = {y:F2}"; // 文字上下居中在这一点上，开头空一行才落在线的下面。 // The text is centered vertically on this point; the empty first line moves it below the line. // 文字はこの点で上下中央揃えになるため、先頭の空行で線の下に置く。
            }
            UnityEditor.Handles.Label(at, label);
        }
#endif
    }
}
