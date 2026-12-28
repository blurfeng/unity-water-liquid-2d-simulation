using System;
using Fs.Liquid2D.Localization;
using UnityEngine;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 流体销毁区域。位于此区域内的流体粒子会被销毁（从模拟中移除）。取代旧的基于 Unity 物理触发器 + LayerMask 的实现，
    /// 适配纯数据 SPH 流体系统：启用时注册到 <see cref="Liquid2DDeadZoneRegistry"/>，由 <see cref="Liquid2DSimulation"/>
    /// 每帧在求解后回收落入区域的粒子（CPU/GPU 双模式）。形状复用碰撞体的 <see cref="Liquid2DColliderShape"/> 与判定数学。
    /// Fluid dead zone. Fluid particles inside this region are destroyed (removed from the simulation). Replaces the old
    /// Unity-physics-trigger + LayerMask implementation to fit the pure-data SPH system: on enable it registers into
    /// <see cref="Liquid2DDeadZoneRegistry"/>; <see cref="Liquid2DSimulation"/> recycles particles that fall inside each
    /// frame after solving (CPU/GPU). Shapes reuse the collider <see cref="Liquid2DColliderShape"/> and projection math.
    /// 流体破棄領域。この領域内の流体粒子は破棄されます。旧 Unity 物理トリガー + LayerMask 実装を置き換え、純データ
    /// SPH システムに適応。有効時に <see cref="Liquid2DDeadZoneRegistry"/> へ登録します。
    ///
    /// Bounds 模式（<see cref="BoundsMode"/>）反转判定：销毁形状【外】的粒子，使区域成为容器边界（类比
    /// <see cref="Liquid2DBounds"/> 之于碰撞体），常用于回收飞出play区域的粒子。
    /// Bounds mode (<see cref="BoundsMode"/>) inverts the test: destroys particles OUTSIDE the shape, turning the region
    /// into a containment boundary (analogous to <see cref="Liquid2DBounds"/> vs a collider) — handy for recycling escapees.
    /// Bounds モード（<see cref="BoundsMode"/>）は判定を反転し、形状の【外】の粒子を破棄します。
    /// </summary>
    [AddComponentMenu("Liquid 2D/Gameplay/Liquid 2D Dead Zone")]
    public class Liquid2DDeadZone : Liquid2DZone
    {
        /// <summary>1.7.0 及以前的名字，改用 <see cref="Liquid2DZone.ZoneShape"/>。 // The name up to 1.7.0; use <see cref="Liquid2DZone.ZoneShape"/>. // 1.7.0 までの名前。<see cref="Liquid2DZone.ZoneShape"/> を使うこと。</summary>
        [Obsolete("Use Liquid2DZone.ZoneShape.")]
        public enum DeadZoneShape { Box = 0, Circle = 1, Capsule = 2, Polygon = 3 }

        [SerializeField, LocalizationTooltip(
             "Bounds 模式：开启后销毁形状【外】的粒子（区域作为容器边界，逃逸的粒子被回收）；关闭则销毁形状【内】的粒子。",
             "Bounds mode: when on, destroys particles OUTSIDE the shape (the region acts as a containment boundary; escaping particles are recycled); when off, destroys particles INSIDE the shape.",
             "Bounds モード：オンで形状の【外】の粒子を破棄（領域を容器境界として扱い、逃げた粒子を回収）、オフで形状の【内】を破棄。")]
        private bool boundsMode;

        [SerializeField, LocalizationTooltip(
             "过滤的目标 nameTag。留空 = 销毁区域内全部流体粒子；填写 = 仅销毁该 nameTag 的流体粒子。",
             "Target nameTag filter. Empty = destroy all fluid particles in range; set = only destroy particles with this nameTag.",
             "絞り込み対象 nameTag。空 = 範囲内のすべての流体粒子を破棄、指定 = その nameTag の粒子のみ破棄。")]
        private string nameTag = string.Empty;

        /// <summary>过滤的目标 nameTag（空 = 全部）。 // Target nameTag filter (empty = all). // 絞り込み対象 nameTag。</summary>
        public string NameTag => nameTag;

        /// <summary>Bounds 模式：销毁形状外的粒子（容器边界）。 // Bounds mode: destroy particles outside the shape (containment). // Bounds モード：形状外を破棄。</summary>
        public bool BoundsMode => boundsMode;

        protected override void OnEnable()
        {
            base.OnEnable();
            Liquid2DDeadZoneRegistry.Register(this);
        }

        protected virtual void OnDisable()
        {
            Liquid2DDeadZoneRegistry.Unregister(this);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            // 销毁区域用醒目的红色线框；Bounds 模式（销毁区域外）改用橙色以区分。
            // Dead zones use a striking red wireframe; bounds mode (kill-outside) uses orange to distinguish.
            // 破棄領域は赤の枠線。Bounds モード（外側破棄）はオレンジで区別。
            Gizmos.color = boundsMode ? new Color(1f, 0.55f, 0.1f, 0.8f) : new Color(1f, 0.2f, 0.2f, 0.7f);
            DrawOutline();
        }
#endif
    }
}
