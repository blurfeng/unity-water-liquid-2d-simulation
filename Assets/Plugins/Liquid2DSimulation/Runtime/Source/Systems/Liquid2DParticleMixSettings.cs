using System;
using UnityEngine;
using Fs.Liquid2D.Localization;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 流体粒子混合设置。用于定义不同颜色流体粒子颜色混合时的行为。
    /// Fluid particle mix settings. Used to define the behavior when different colored fluid particles mix colors.
    /// 流体パーティクルミックス設定。異なる色の流体パーティクルが色を混ぜるときの動作を定義するために使用されます。
    /// </summary>
    [Serializable]
    public class Liquid2DParticleMixSettings
    {
        [LocalizationTooltip(
             "启用颜色混合。两个粒子都启用、又互相接触时，颜色会混合在一起，静止时也一样。NameTag 要相同，或其中一个留空。",
             "Enable color mixing. When two particles that both have it on touch each other, their colors mix, also at rest. Their NameTags must be the same, or one of them empty.",
             "色の混合を有効にします。両方で有効なパーティクル同士が接触すると、静止中でも色が混ざり合います。NameTag が同じか、どちらかが空である必要があります。")]
        public bool MixColors;

        [LocalizationTooltip(
            "（已弃用）不起作用：粒子接触时才混色。保留以兼容旧数据。",
            "(Deprecated) Has no effect: particles mix only when they touch. Kept for backward compatibility.",
            "（非推奨）効果はありません。混色はパーティクルが接触したときだけ行われます。旧データとの互換性のために残しています。")]
        public float MixColorsRadiusRate = 2f;
        
        [Range(0f, 1f)]
        [LocalizationTooltip(
            "颜色混合速度。0为不混合，1为瞬间混合。",
            "Color mix speed. 0 means no mixing, 1 means instant mixing.",
            "色の混合速度。0は混合しない、1は即座に混合します。")]
        public float MixColorsSpeed = 0.3f;
        
        [LocalizationTooltip(
            "是否根据粒子运动混合颜色。如果启用，粒子在运动时会更快地混合颜色。",
            "Whether to mix colors based on particle movement. If enabled, particles will mix colors faster when moving.",
            "粒子の動きに基づいて色を混ぜるかどうか。有効にすると、粒子は動いているときにより速く色を混ぜます。")]
        public bool MixColorsWithMovement;
        
        [LocalizationTooltip(
            "用于根据粒子速度调整颜色混合速度的最大速度。仅在启用根据粒子运动混合颜色时使用。",
            "Maximum speed used to adjust color mix speed based on particle velocity. Only used when mixing colors based on particle movement is enabled.",
            "粒子の速度に基づいて色の混合速度を調整するために使用される最大速度。粒子の動きに基づいて色を混ぜることが有効になっている場合にのみ使用されます。")]
        public float MixColorsWithMovementMaxSpeed = 100f;

        /// <summary>
        /// 不起作用，静止的粒子总会混色。保留以兼容旧数据和引用它的脚本。
        /// Has no effect: particles at rest always mix. Kept for old data and for scripts that refer to it.
        /// 効果はなく、静止中のパーティクルも常に混色します。旧データと、これを参照するスクリプトのために残しています。
        /// </summary>
        [HideInInspector, Obsolete("Has no effect: particles at rest always mix. / 不起作用，静止的粒子总会混色。 / 効果はなく、静止中のパーティクルも常に混色します。")]
        public bool MixColorsWhenStationary;
        
        [LocalizationTooltip(
             "一个粒子两次混色之间的间隔（秒）。",
             "Time between two color mixes of a particle (seconds).",
             "1 つのパーティクルが次に混色するまでの間隔（秒）。")]
        public float MixColorsWithContactParticlesInternal = 0.1f;

        [LocalizationTooltip(
             "（已弃用）不起作用，间隔由上一项决定。保留以兼容旧数据。",
             "(Deprecated) Has no effect; the interval is the setting above. Kept for backward compatibility.",
             "（非推奨）効果はありません。間隔は上の項目で決まります。旧データとの互換性のために残しています。")]
        public float MixColorsWithContactParticlesCheckInternal = 0.1f;
    }
}