using System.Collections.Generic;
using Fs.Liquid2D.Localization;
using Unity.Mathematics;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 一进场景就有的流体：在 Start 里按自己的 Transform 生成 <see cref="Liquid2DParticleAsset"/> 里的粒子。位置和速度按生成那一刻物体的位置、旋转、翻转换算，之后移动物体，流体不会跟着走；缩放会拉开粒子的间距，不改变粒子大小，所以一般保持 1。
    /// 不想自动生成就先禁用组件，再用脚本调 <see cref="Spawn"/>。切场景时用 <see cref="Liquid2DSimulation.RestoreSnapshot"/> 读档，初始流体会被换掉，不会叠成两份。
    /// Liquid that is there from the start: in Start, spawns the particles of a <see cref="Liquid2DParticleAsset"/> with its own Transform. Positions and velocities use the object's position, rotation and mirroring at the moment of spawning; moving the object later doesn't move the liquid. Scaling spreads the particles apart without changing their size, so it is usually best left at 1.
    /// To avoid spawning automatically, disable the component and call <see cref="Spawn"/> from a script. When a save is loaded with <see cref="Liquid2DSimulation.RestoreSnapshot"/> on a scene change, the initial liquid is replaced rather than doubled.
    /// シーン開始時からある流体：Start で <see cref="Liquid2DParticleAsset"/> の粒子を自身の Transform に従って生成する。位置と速度は生成時点のオブジェクトの位置・回転・反転で決まり、後でオブジェクトを動かしても流体は動かない。スケールは粒子の間隔だけを変え大きさは変えないため、通常は 1 のままにする。
    /// 自動生成したくない場合はコンポーネントを無効にし、スクリプトから <see cref="Spawn"/> を呼ぶ。シーンの切り替え時に <see cref="Liquid2DSimulation.RestoreSnapshot"/> でロードした場合、初期流体は二重にならず置き換えられる。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [AddComponentMenu("Liquid 2D/Gameplay/Liquid 2D Initial Particles")]
    public class Liquid2DInitialParticles : MonoBehaviour
    {
        [SerializeField, LocalizationTooltip(
             "要生成的粒子。",
             "The particles to spawn.",
             "生成する粒子。")]
        private Liquid2DParticleAsset _particles;

        /// <summary>要生成的粒子，换掉后从下一次 <see cref="Spawn"/> 起生效。 // The particles to spawn; a change takes effect with the next <see cref="Spawn"/>. // 生成する粒子。変更は次の <see cref="Spawn"/> から有効。</summary>
        public Liquid2DParticleAsset Particles { get => _particles; set => _particles = value; }

        private readonly List<Liquid2DParticleHandle> _handles = new List<Liquid2DParticleHandle>();

        // 不能放在 Awake、OnEnable 里：切场景时，它们之后还会清空一次粒子（Liquid2DSimulation.ClearOnSceneLoad）。 // Not in Awake or OnEnable: on a scene load the particles are cleared once more after those (Liquid2DSimulation.ClearOnSceneLoad). // Awake・OnEnable では不可：シーンロード時、その後に粒子がもう一度クリアされる（Liquid2DSimulation.ClearOnSceneLoad）。
        private void Start()
        {
            if (!Liquid2DSimulation.RestoredOnSceneLoad) Spawn();
        }

        /// <summary>
        /// 生成资产里的全部粒子。上一次生成的先销毁，所以重复调用就是重来，不会叠在一起（还原过快照的话，请先 <see cref="Liquid2DSimulation.ClearAll"/>，见 <see cref="Clear"/>）。只在 Play 模式有效。
        /// 某个 nameTag 到了 <see cref="Liquid2DSimulation.MaxParticlesPerTag"/> 时，它剩下的粒子不再生成，并打一条警告。
        /// GPU 模式下画面从下一个物理步起才变，所以暂停（timeScale = 0）时要等恢复。暂停中要当场换掉流体，请用 <see cref="Liquid2DSimulation.RestoreSnapshot"/>。
        /// Spawns all particles of the asset. Those from the previous call are destroyed first, so calling again starts over instead of piling up (after restoring a snapshot, call <see cref="Liquid2DSimulation.ClearAll"/> first; see <see cref="Clear"/>). Play mode only.
        /// Once a nameTag reaches <see cref="Liquid2DSimulation.MaxParticlesPerTag"/>, its remaining particles are left out with a warning.
        /// In GPU mode the picture changes from the next physics step on, so while paused (timeScale = 0) it waits until the game resumes. To replace the liquid at once while paused, use <see cref="Liquid2DSimulation.RestoreSnapshot"/>.
        /// アセットの全粒子を生成する。前回生成した粒子は先に破棄するため、再度呼ぶとやり直しになり重ならない（スナップショットを復元した後は先に <see cref="Liquid2DSimulation.ClearAll"/> を呼ぶこと。<see cref="Clear"/> 参照）。Play モードのみ有効。
        /// nameTag が <see cref="Liquid2DSimulation.MaxParticlesPerTag"/> に達すると、残りの粒子は警告を出して生成しない。
        /// GPU モードでは次の物理ステップから描画が変わるため、一時停止中（timeScale = 0）は再開後になる。一時停止中にその場で流体を入れ替えるには <see cref="Liquid2DSimulation.RestoreSnapshot"/> を使うこと。
        /// </summary>
        public void Spawn()
        {
            Clear();
            var sim = Liquid2DSimulation.Instance;
            if (!sim || !_particles) return;

            var toWorld = transform.localToWorldMatrix;
            var a = _particles;
            bool hasVelocities = a.Velocities.Count > 0, hasColors = a.Colors.Count > 0, hasLifetimes = a.Lifetimes.Count > 0, hasSizes = a.SizeScales.Count > 0;
            int full = 0, missing = 0;
            for (int i = 0; i < a.Count; i++)
            {
                var d = a.Types[i] < a.Descriptors.Count ? a.Descriptors[a.Types[i]] : null; // 描述符表可以在 Inspector 里删短。 // The descriptor table can be shortened in the Inspector. // 記述子表は Inspector で短くできる。
                if (!d) { missing++; continue; }
                if (sim.IsTagFull(d)) { full++; continue; }
                var h = sim.Spawn(d, Liquid2DParticleAsset.TransformPoint(toWorld, a.Positions[i]),
                    hasVelocities ? Liquid2DParticleAsset.TransformVector(toWorld, a.Velocities[i]) : float2.zero,
                    hasSizes ? a.SizeScales[i] : 1f, hasLifetimes ? a.Lifetimes[i] : 0f);
                sim.AssumeRestDensity(h);
                if (hasColors) sim.SetColor(h, a.Colors[i]);
                if (hasLifetimes && a.Lifetimes[i] <= 0f) sim.SetLifetime(h, 0f); // Spawn 里 0 是用描述符的寿命。 // For Spawn, 0 means the descriptor's lifetime. // Spawn では 0 は記述子の寿命を意味する。
                _handles.Add(h);
            }
            if (full > 0) Debug.LogWarning($"[Liquid2DInitialParticles] {full} of {a.Count} particles in \"{a.name}\" were not spawned: MaxParticlesPerTag ({Liquid2DSimulation.MaxParticlesPerTag}) was reached.", this);
            if (missing > 0) Debug.LogWarning($"[Liquid2DInitialParticles] {missing} of {a.Count} particles in \"{a.name}\" were not spawned: their descriptor is missing.", this);
        }

        /// <summary>
        /// 销毁由本组件生成、还活着的粒子。<see cref="Liquid2DSimulation.RestoreSnapshot"/> 还原出来的是新粒子，不归本组件管。
        /// Destroys the particles spawned by this component that are still alive. Those brought back by <see cref="Liquid2DSimulation.RestoreSnapshot"/> are new particles and no longer belong to it.
        /// 本コンポーネントが生成し、まだ生存している粒子を破棄する。<see cref="Liquid2DSimulation.RestoreSnapshot"/> で復元されたものは新しい粒子なので対象外。
        /// </summary>
        public void Clear()
        {
            if (Liquid2DSimulation.HasInstance)
                foreach (var h in _handles) Liquid2DSimulation.Instance.Despawn(h);
            _handles.Clear();
        }
    }
}
