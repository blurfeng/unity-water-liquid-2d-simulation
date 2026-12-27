using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 用 Timeline 控制一个 <see cref="Liquid2DSpawner"/>：片段期间喷射，片段之外停。只在 Play 里起作用。
    /// Timeline 停止、暂停或播完时停止喷射，倍率还原成进入片段前的值。几条轨道绑定同一个喷射器时，先进入片段的说了算，直到它的片段结束。
    /// Controls a <see cref="Liquid2DSpawner"/> from Timeline: it sprays during the clips and stops outside them. Works in Play mode only.
    /// When the Timeline stops, pauses or ends, spraying stops and the factors return to their values from before the clip. If several tracks are bound to one spawner, the one whose clip started first controls it until that clip ends.
    /// Timeline から <see cref="Liquid2DSpawner"/> を制御します。クリップの間は噴射し、それ以外では止まります。Play モードでのみ動作します。
    /// Timeline が停止、一時停止、または終了すると噴射が止まり、係数はクリップに入る前の値に戻ります。複数のトラックが同じスポナーにバインドされている場合、先にクリップに入ったトラックがそのクリップの終わりまで制御します。
    /// </summary>
    [DisplayName("Liquid 2D/Liquid 2D Spawner Track")]
    [TrackColor(0.2f, 0.6f, 0.95f)]
    [TrackBindingType(typeof(Liquid2DSpawner))]
    [TrackClipType(typeof(Liquid2DSpawnerClip))]
    public class Liquid2DSpawnerTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) => ScriptPlayable<Liquid2DSpawnerMixer>.Create(graph, inputCount);
    }

    internal class Liquid2DSpawnerMixer : PlayableBehaviour
    {
        // 正被某条轨道的片段控制的喷射器，别的轨道不去动它。 // Spawners controlled by some track's clip; other tracks leave them alone. // いずれかのトラックのクリップが制御中のスポナー。他のトラックは触りません。
        private static readonly HashSet<Liquid2DSpawner> _controlled = new HashSet<Liquid2DSpawner>();

        private Liquid2DSpawner _spawner; // 自己正在控制的喷射器，片段之外为 null。 // The spawner this track controls, null outside clips. // このトラックが制御中のスポナー。クリップ外では null。
        private float _flowRateFactor;    // 进入片段前的倍率。 // Factors from before the clip. // クリップに入る前の係数。
        private float _ejectForceFactor;
        private double _time;             // 上一帧的时间轴时间。 // Timeline time in the last frame. // 前フレームのタイムライン時刻。

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _controlled.Clear();
#endif

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            // 编辑模式下预览、拖时间轴都不动喷射器，免得把场景标成已修改。 // Previewing or scrubbing in edit mode leaves the spawner alone, so the scene isn't marked dirty. // 編集モードのプレビューやスクラブではスポナーに触らず、シーンを変更済みにしません。
            if (!Application.isPlaying) return;

            // Wrap Mode 为 Hold 时播完后停在最后一帧，或者暂停后被手动 Evaluate：都不算在播。info.timeHeld、timeLooped 只有根节点收得到，所以看整条时间轴的时间；上层时间轴停在末尾时，子时间轴的时间会差一点点，留一点余量。
            // Resting on the last frame (Wrap Mode Hold) or evaluated by hand while paused: not playing. Only the root gets info.timeHeld and timeLooped, hence the timeline's own time. The margin is for a nested timeline whose parent is held at the end, which stops a rounding error short.
            // Wrap Mode が Hold で最終フレームに留まっている、または一時停止中に手動で Evaluate された場合は、再生中とみなしません。info.timeHeld と timeLooped はルートにしか届かないため、タイムライン自体の時刻を見ます。親が末尾で止まっている子タイムラインは丸め誤差の分だけ手前で止まるため、少し余裕を持たせます。
            var timeline = playable.GetGraph().GetRootPlayable(0);
            double time = timeline.GetTime();
            bool ended = time > timeline.GetDuration() - 1e-6 && !(playable.GetGraph().GetResolver() is PlayableDirector { extrapolationMode: DirectorWrapMode.Loop });
            if (ended || !playable.GetGraph().IsPlaying())
            {
                Release();
                return;
            }

            float flow = 0f, force = 0f, total = 0f;
            bool entered = false, continued = false;
            bool rewound = time < _time - 0.1; // Loop 或拨回前面算重新进入；倒放、嵌套时间轴的校准每次只退一点点，不算。 // Looping or moving back counts as entering again; reverse playback and nested timelines being resynced only step back a little and don't. // ループや前に戻した場合は入り直したとみなします。逆再生や入れ子タイムラインの同期は少ししか戻らないため、数えません。
            _time = time;
            for (int i = 0; i < playable.GetInputCount(); i++)
            {
                float weight = playable.GetInputWeight(i);
                var clip = ((ScriptPlayable<Liquid2DSpawnerBehaviour>)playable.GetInput(i)).GetBehaviour();
                bool inside = weight > 0f, stayed = inside && clip.IsInside && !rewound;
                entered |= inside && !stayed;
                continued |= stayed;
                clip.IsInside = inside;
                flow += weight * clip.FlowRateFactor;
                force += weight * clip.EjectForceFactor;
                total += weight;
            }

            var spawner = playerData as Liquid2DSpawner;
            if (total <= 0f || spawner != _spawner) Release();
            if (!spawner) return;
            if (total <= 0f)
            {
                if (!_controlled.Contains(spawner)) spawner.StopSpawn();
                return;
            }

            if (!_spawner)
            {
                if (!_controlled.Add(spawner)) return;
                _spawner = spawner;
                _flowRateFactor = spawner.FlowRateFactor;
                _ejectForceFactor = spawner.EjectForceFactor;
                entered = true;
            }

            // 淡入淡出时流量从 0 开始、到 0 结束，喷射力不变，否则水会掉在喷口。 // Easing in or out ramps the flow from and to 0; the force stays, or the liquid would just drop at the nozzle. // イーズでは流量だけが 0 から、または 0 へ変わります。噴射力はそのままです（下げると液体が噴射口で落ちてしまうため）。
            spawner.SetFlowRateFactor(flow / Mathf.Max(1f, total));
            spawner.SetEjectForceFactor(force / total);
            // 只在进入片段（或暂停后继续）时开始：喷射器自己到了持续时间或数量上限停下的，不再打开。 // Start only on entering a clip (or resuming), so a spawner that stopped by itself (duration, max count) stays stopped. // 開始はクリップに入ったとき（または再開時）だけ。持続時間や上限で自ら止まったスポナーは再開しません。
            if (!entered) return;
            // 首尾相接的下一个片段、Loop 的下一圈重新计持续时间；重叠过渡的不重新计。 // The next back-to-back clip or loop gets the full duration again; a blend between overlapping clips doesn't. // 隙間なく続く次のクリップやループの次の周では持続時間を計り直します。重なったクリップの間では計り直しません。
            if (!continued) spawner.ResetDuration();
            spawner.StartSpawnImmediately();
        }

        // 暂停、停止、播完、禁用或销毁 Director、切场景都会走到这两个回调。 // Pausing, stopping, ending, disabling or destroying the director and changing scenes all end up here. // 一時停止、停止、終了、Director の無効化や破棄、シーン切り替えはすべてここに来ます。
        public override void OnBehaviourPause(Playable playable, FrameData info) => Release();
        public override void OnPlayableDestroy(Playable playable) => Release();

        private void Release()
        {
            if (_spawner is null) return;
            _controlled.Remove(_spawner);
            if (_spawner)
            {
                _spawner.StopSpawn();
                _spawner.SetFlowRateFactor(_flowRateFactor);
                _spawner.SetEjectForceFactor(_ejectForceFactor);
            }
            _spawner = null;
        }
    }
}
