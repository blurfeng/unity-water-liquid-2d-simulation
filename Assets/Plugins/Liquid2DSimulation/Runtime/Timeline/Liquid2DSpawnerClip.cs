using System;
using System.ComponentModel;
using Fs.Liquid2D.Localization;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Fs.Liquid2D
{
    /// <summary>
    /// <see cref="Liquid2DSpawnerTrack"/> 上的片段：片段期间喷射。两个倍率可以打关键帧，两个片段重叠时按权重过渡。
    /// Clip on a <see cref="Liquid2DSpawnerTrack"/>: the spawner sprays while it plays. Both factors can be keyframed, and overlapping clips blend them.
    /// <see cref="Liquid2DSpawnerTrack"/> 上のクリップ：再生中に噴射します。2 つの係数はキーフレームを打て、重なったクリップの間では滑らかに変わります。
    /// </summary>
    [DisplayName("Liquid 2D Spawner Clip")]
    public class Liquid2DSpawnerClip : PlayableAsset, ITimelineClipAsset
    {
        // Timeline 只给 PlayableBehaviour 类型的字段打关键帧，所以倍率放在里面一层。 // Timeline can only keyframe fields inside a PlayableBehaviour, hence the extra level. // Timeline は PlayableBehaviour 内のフィールドにしかキーフレームを打てないため、1 段深くしています。
        [SerializeField, LocalizationTooltip(
             "片段期间喷射器的流量倍率和喷射力倍率，可以打关键帧。",
             "The spawner's flow rate and ejection force factors while the clip plays. Both can be keyframed.",
             "クリップ再生中のスポナーの流量係数と噴射力係数。どちらもキーフレームを打てます。")]
        private Liquid2DSpawnerBehaviour _factors = new Liquid2DSpawnerBehaviour();

        /// <summary>
        /// 片段期间代替喷射器自己的 <see cref="Liquid2DSpawner.FlowRateFactor"/>。Timeline 播放中修改，要先 Stop 再播放才生效。
        /// Replaces the spawner's own <see cref="Liquid2DSpawner.FlowRateFactor"/> while the clip plays. A change made during playback applies once the Timeline is stopped and played again.
        /// クリップ再生中、スポナー自身の <see cref="Liquid2DSpawner.FlowRateFactor"/> の代わりに使われます。再生中の変更は、Timeline を Stop してから再生し直すと反映されます。
        /// </summary>
        public float FlowRateFactor { get => _factors.FlowRateFactor; set => _factors.FlowRateFactor = value; }

        /// <summary>
        /// 片段期间代替喷射器自己的 <see cref="Liquid2DSpawner.EjectForceFactor"/>。Timeline 播放中修改，要先 Stop 再播放才生效。
        /// Replaces the spawner's own <see cref="Liquid2DSpawner.EjectForceFactor"/> while the clip plays. A change made during playback applies once the Timeline is stopped and played again.
        /// クリップ再生中、スポナー自身の <see cref="Liquid2DSpawner.EjectForceFactor"/> の代わりに使われます。再生中の変更は、Timeline を Stop してから再生し直すと反映されます。
        /// </summary>
        public float EjectForceFactor { get => _factors.EjectForceFactor; set => _factors.EjectForceFactor = value; }

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => ScriptPlayable<Liquid2DSpawnerBehaviour>.Create(graph, _factors);
    }

    [Serializable]
    internal class Liquid2DSpawnerBehaviour : PlayableBehaviour
    {
        [SerializeField, Min(0f), LocalizationTooltip(
             "流量倍率，片段期间代替喷射器自己的 Flow Rate Factor。",
             "Flow rate factor, used instead of the spawner's own Flow Rate Factor while the clip plays.",
             "流量係数。クリップ再生中、スポナー自身の Flow Rate Factor の代わりに使われます。")]
        private float _flowRateFactor = 1f;

        [SerializeField, Min(0f), LocalizationTooltip(
             "喷射力倍率，片段期间代替喷射器自己的 Eject Force Factor。",
             "Ejection force factor, used instead of the spawner's own Eject Force Factor while the clip plays.",
             "噴射力係数。クリップ再生中、スポナー自身の Eject Force Factor の代わりに使われます。")]
        private float _ejectForceFactor = 1f;

        public float FlowRateFactor { get => _flowRateFactor; set => _flowRateFactor = value; }
        public float EjectForceFactor { get => _ejectForceFactor; set => _ejectForceFactor = value; }
        public bool IsInside { get; set; } // 上一帧是否在片段内。 // Whether the clip was playing in the last frame. // 前フレームでクリップ内だったか。
    }
}
