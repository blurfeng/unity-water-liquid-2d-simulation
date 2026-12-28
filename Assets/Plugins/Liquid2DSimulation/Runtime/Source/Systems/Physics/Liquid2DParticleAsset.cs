using System;
using System.Collections.Generic;
using Fs.Liquid2D.Localization;
using Unity.Mathematics;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 预先摆好的一片流体：每个粒子的位置和用哪种描述符，速度、颜色、寿命、大小可以没有。由 <see cref="Liquid2DInitialParticles"/> 在进 Play 时生成。
    /// 坐标是相对于那个组件的物体的。内容用 <see cref="SetParticles(IReadOnlyList{Liquid2DParticleDescriptor}, int[], float2[], float2[], Color[], float[], float[])"/> 写入，或者在 Play 时用组件 Inspector 上的按钮把当前的流体存成资产。
    /// Liquid laid out in advance: each particle's position and descriptor, optionally with velocities, colors, lifetimes and sizes. Spawned by <see cref="Liquid2DInitialParticles"/> when entering Play mode.
    /// Coordinates are relative to that component's object. Fill it with <see cref="SetParticles(IReadOnlyList{Liquid2DParticleDescriptor}, int[], float2[], float2[], Color[], float[], float[])"/>, or save the current liquid as an asset with the button in the component's Inspector during Play mode.
    /// あらかじめ配置した流体：各粒子の位置と記述子。速度・色・寿命・大きさは省略可。<see cref="Liquid2DInitialParticles"/> が Play 開始時に生成する。
    /// 座標はそのコンポーネントのオブジェクトに対する相対座標。<see cref="SetParticles(IReadOnlyList{Liquid2DParticleDescriptor}, int[], float2[], float2[], Color[], float[], float[])"/> で書き込むか、Play 中にコンポーネントの Inspector のボタンで現在の流体をアセットとして保存する。
    /// </summary>
    [PreferBinarySerialization] // 几万个粒子存成文本又大又慢。 // Tens of thousands of particles are big and slow as text. // 数万粒子をテキストで保存すると大きく遅い。
    public class Liquid2DParticleAsset : ScriptableObject
    {
        [SerializeField, LocalizationTooltip(
             "这片流体用到的描述符。换掉某一项，用它的粒子就全部变成新的那种流体。",
             "The descriptors used by this liquid. Replace an entry and all particles using it become the new liquid.",
             "この流体が使う記述子。項目を差し替えると、それを使う粒子がすべて新しい流体になります。")]
        private Liquid2DParticleDescriptor[] _descriptors = Array.Empty<Liquid2DParticleDescriptor>();

        [SerializeField, HideInInspector] private int[] _types = Array.Empty<int>();
        [SerializeField, HideInInspector] private float2[] _positions = Array.Empty<float2>();
        [SerializeField, HideInInspector] private float2[] _velocities = Array.Empty<float2>();
        [SerializeField, HideInInspector] private Color[] _colors = Array.Empty<Color>();
        [SerializeField, HideInInspector] private float[] _lifetimes = Array.Empty<float>();
        [SerializeField, HideInInspector] private float[] _sizeScales = Array.Empty<float>();

        /// <summary>粒子数。 // Number of particles. // 粒子数。</summary>
        public int Count => _types.Length;

        /// <summary>描述符表。 // Descriptor table. // 記述子表。</summary>
        public IReadOnlyList<Liquid2DParticleDescriptor> Descriptors => _descriptors;

        /// <summary>每个粒子用 <see cref="Descriptors"/> 里的第几个。 // Index into <see cref="Descriptors"/> of each particle. // 各粒子の <see cref="Descriptors"/> の添字。</summary>
        public IReadOnlyList<int> Types => _types;

        /// <summary>每个粒子的位置（局部坐标）。 // Position of each particle (local space). // 各粒子の位置（ローカル座標）。</summary>
        public IReadOnlyList<float2> Positions => _positions;

        /// <summary>每个粒子的初速度（局部坐标），空的表示都是 0。 // Initial velocity of each particle (local space); empty means all 0. // 各粒子の初速度（ローカル座標）。空ならすべて 0。</summary>
        public IReadOnlyList<float2> Velocities => _velocities;

        /// <summary>每个粒子的颜色，空的表示用描述符的。 // Color of each particle; empty means the descriptor's. // 各粒子の色。空なら記述子の色。</summary>
        public IReadOnlyList<Color> Colors => _colors;

        /// <summary>每个粒子能活几秒，0 表示不会到期；空的表示用描述符的。 // Lifetime of each particle in seconds, 0 = never expires; empty means the descriptor's. // 各粒子の寿命（秒）、0 は期限なし。空なら記述子の値。</summary>
        public IReadOnlyList<float> Lifetimes => _lifetimes;

        /// <summary>每个粒子的半径是描述符的几倍，空的表示都是 1。 // Radius of each particle as a multiple of the descriptor's; empty means all 1. // 各粒子の半径の倍率（記述子比）。空ならすべて 1。</summary>
        public IReadOnlyList<float> SizeScales => _sizeScales;

        /// <summary>
        /// 换掉全部内容（数组会复制一份）。后面四个可以是 null；给了就要和 <paramref name="positions"/> 一样长。在编辑器里改完要调 <c>EditorUtility.SetDirty</c> 才会存盘。
        /// 要让流体一开场不炸开，相邻粒子隔 <see cref="Liquid2DParticleMaterial.GetRestSpacing"/> 那么远。
        /// Replaces all contents (the arrays are copied). The last four may be null; otherwise they must be as long as <paramref name="positions"/>. In the editor, call <c>EditorUtility.SetDirty</c> afterwards or it won't be saved.
        /// To keep the liquid from bursting apart at the start, place neighbors <see cref="Liquid2DParticleMaterial.GetRestSpacing"/> apart.
        /// 内容をすべて置き換える（配列はコピーされる）。後ろの 4 つは null 可、指定する場合は <paramref name="positions"/> と同じ長さにすること。エディターでは変更後に <c>EditorUtility.SetDirty</c> を呼ばないと保存されない。
        /// 開始直後に流体が弾けないよう、隣り合う粒子は <see cref="Liquid2DParticleMaterial.GetRestSpacing"/> だけ離すこと。
        /// </summary>
        public void SetParticles(IReadOnlyList<Liquid2DParticleDescriptor> descriptors, int[] types, float2[] positions,
            float2[] velocities = null, Color[] colors = null, float[] lifetimes = null, float[] sizeScales = null)
        {
            if (descriptors == null) throw new ArgumentNullException(nameof(descriptors));
            if (types == null) throw new ArgumentNullException(nameof(types));
            if (positions == null) throw new ArgumentNullException(nameof(positions));
            int n = positions.Length;
            T[] Copy<T>(T[] a, string name)
            {
                if (a == null || a.Length == 0 && name != nameof(types)) return Array.Empty<T>();
                if (a.Length != n) throw new ArgumentException($"{a.Length} elements given for {n} positions.", name);
                return (T[])a.Clone();
            }
            foreach (int type in types)
                if ((uint)type >= (uint)descriptors.Count) throw new ArgumentException($"{type} is not an index into the {descriptors.Count} descriptors.", nameof(types));

            var newTypes = Copy(types, nameof(types));
            var newVelocities = Copy(velocities, nameof(velocities));
            var newColors = Copy(colors, nameof(colors));
            var newLifetimes = Copy(lifetimes, nameof(lifetimes));
            _sizeScales = Copy(sizeScales, nameof(sizeScales));
            (_types, _velocities, _colors, _lifetimes) = (newTypes, newVelocities, newColors, newLifetimes);
            _positions = (float2[])positions.Clone();
            _descriptors = new Liquid2DParticleDescriptor[descriptors.Count];
            for (int t = 0; t < _descriptors.Length; t++) _descriptors[t] = descriptors[t];
        }

        /// <summary>
        /// 换成快照里的流体。泡沫和寿命不存，生成后寿命按描述符从头算；和描述符一致的颜色、大小也不存，以后改描述符时它们跟着变。
        /// Replaces the contents with the liquid of a snapshot. Foam and lifetimes are not stored; once spawned, particles live as long as their descriptor says. Colors and sizes that match the descriptors are not stored either, so they follow later changes to the descriptors.
        /// スナップショットの流体に置き換える。泡と寿命は保存せず、生成後の寿命は記述子の値で最初から数える。記述子と同じ色・大きさも保存せず、後で記述子を変えると追従する。
        /// </summary>
        /// <param name="snapshot">来源。 // Source. // コピー元。</param>
        /// <param name="relativeTo">位置和速度换算到这个物体的局部坐标；null 表示用世界坐标。 // Positions and velocities are converted to this object's local space; null keeps world space. // 位置と速度をこのオブジェクトのローカル座標に変換する。null ならワールド座標。</param>
        public void SetParticles(Liquid2DParticleSnapshot snapshot, Transform relativeTo = null)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            int n = snapshot.Count;
            var toLocal = relativeTo ? relativeTo.worldToLocalMatrix : Matrix4x4.identity;
            var positions = new float2[n];
            var velocities = new float2[n];
            var colors = new Color[n];
            var sizeScales = new float[n];
            bool moving = false, colored = false, sized = false;
            for (int i = 0; i < n; i++)
            {
                positions[i] = TransformPoint(toLocal, snapshot.Positions[i]);
                velocities[i] = TransformVector(toLocal, snapshot.Velocities[i]);
                var c = snapshot.Colors[i];
                colors[i] = new Color(c.x, c.y, c.z, c.w);
                var d = snapshot.Table[snapshot.Types[i]];
                sizeScales[i] = d ? snapshot.Radii[i] / math.max(0.001f, d.Radius) : 1f;
                moving |= math.any(velocities[i] != 0f);
                colored |= !d || d.RenderSettings == null || colors[i] != d.RenderSettings.Color;
                sized |= math.abs(sizeScales[i] - 1f) > 1e-4f;
            }
            SetParticles(snapshot.Table, snapshot.Types, positions, moving ? velocities : null, colored ? colors : null, null, sized ? sizeScales : null);
        }

        internal static float2 TransformPoint(in Matrix4x4 m, float2 p) => ((float3)m.MultiplyPoint3x4(new Vector3(p.x, p.y, 0f))).xy;
        internal static float2 TransformVector(in Matrix4x4 m, float2 v) => ((float3)m.MultiplyVector(new Vector3(v.x, v.y, 0f))).xy;
    }
}
