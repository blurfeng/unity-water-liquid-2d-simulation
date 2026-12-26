using UnityEditor;
using UnityEngine;
using static Fs.Liquid2D.Editor.Liquid2DEditorUtility;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// <see cref="Liquid2DRigidbodyBridge"/> 的自定义 Inspector：校验必需/推荐组件并给出提示，显示自动求得的体积与物体密度。
    /// - 必需：自身或子物体上的 <see cref="Liquid2DCollider"/>（缺失则流体无法推动此物体）。
    /// - 推荐：Unity <see cref="Collider2D"/>（缺失则不与普通场景碰撞，会穿过地面/墙）。
    /// Custom inspector for <see cref="Liquid2DRigidbodyBridge"/>: validates required/recommended components and shows the
    /// auto-computed volume and body density.
    /// <see cref="Liquid2DRigidbodyBridge"/> のカスタム Inspector：必須/推奨コンポーネントを検証し、体積と密度を表示。
    /// </summary>
    [CustomEditor(typeof(Liquid2DRigidbodyBridge))]
    [CanEditMultipleObjects]
    public class Liquid2DRigidbodyBridgeEditor : UnityEditor.Editor
    {
        // 播放模式下选中对象时 Inspector 会每帧重绘；若每帧重算（GetComponentsInChildren 数组分配 + 几何重建 + 字符串插值）
        // 会产生持续 GC 卡顿、表现为流体粒子闪烁。故缓存展示数据，仅在编辑模式（重绘不频繁）每次刷新、播放模式按间隔节流刷新。
        // While selected in play mode the Inspector repaints every frame; recomputing each frame (array alloc + geometry rebuild +
        // string interpolation) causes constant GC hitches that look like fluid flicker. So cache the display and refresh every
        // call in edit mode (repaints are infrequent) but only on an interval in play mode.
        // 再生中は毎フレーム再描画されるため、毎フレームの再計算は GC ヒッチ（粒子のちらつき）の原因。表示をキャッシュしスロットリング刷新。
        private const double _refreshInterval = 0.25; // 播放模式刷新间隔（秒）。 // Play-mode refresh interval (s). // 再生中の刷新間隔。

        private bool _hasFluidCollider;
        private bool _hasUnityCollider;
        private string _infoText = string.Empty;
        private double _nextRefreshTime;

        private void OnEnable()
        {
            Refresh();
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            // 编辑模式：每次刷新（Inspector 仅在交互时重绘，开销可忽略）。播放模式：按间隔节流，期间只画缓存。
            // Edit mode: refresh every call (the Inspector repaints only on interaction). Play mode: throttle; draw the cache between refreshes.
            // 編集モードは毎回刷新、再生中は間隔で刷新。
            if (!Application.isPlaying || EditorApplication.timeSinceStartup >= _nextRefreshTime)
                Refresh();

            // 必需：流体碰撞器。 // Required: fluid collider. // 必須：流体コライダー。
            if (!_hasFluidCollider)
            {
                EditorGUILayout.HelpBox(L(
                    "缺少 Liquid2DCollider（自身或子物体）：流体无法推动此物体。请添加一个 Liquid2D Box/Circle/Capsule/Polygon Collider。",
                    "Missing Liquid2DCollider (self or children): the fluid cannot push this body. Add a Liquid2D Box/Circle/Capsule/Polygon Collider.",
                    "Liquid2DCollider（自身または子）がありません：流体がこの物体を押せません。Liquid2D Box/Circle/Capsule/Polygon Collider を追加してください。"),
                    MessageType.Error);
            }

            // 推荐：Unity 碰撞器。 // Recommended: Unity collider. // 推奨：Unity コライダー。
            if (!_hasUnityCollider)
            {
                EditorGUILayout.HelpBox(L(
                    "未找到 Unity Collider2D：物体不会与普通场景碰撞体（地面/墙/其它刚体）交互，会直接穿过。需要落地/挡墙时请添加。",
                    "No Unity Collider2D: this body won't collide with normal scene colliders (ground/walls/other bodies) and will pass through. Add one if it should land or be stopped by walls.",
                    "Unity の Collider2D がありません：通常のシーンコライダー（地面/壁/他の剛体）と衝突せず、すり抜けます。着地や壁で止める必要がある場合は追加してください。"),
                    MessageType.Info);
            }

            // 体积 / 密度信息（缓存字符串，避免每帧插值分配）。多选时各不相同，不显示。
            // Volume / density info (cached string, no per-frame alloc). Differs per object, so hidden in multi-edit.
            // 体積/密度情報（キャッシュ）。複数選択ではオブジェクトごとに異なるため表示しない。
            if (targets.Length == 1) EditorGUILayout.HelpBox(_infoText, MessageType.None);
        }

        // 重算并缓存展示数据；体积取 EffectiveVolume()（运行时缓存，由 bridge.OnValidate 在调参时失效）。
        // Recompute and cache the display; volume comes from EffectiveVolume() (runtime cache, invalidated by bridge.OnValidate on tuning).
        // 表示データを再計算・キャッシュ。体積は EffectiveVolume()（OnValidate で無効化される実行時キャッシュ）。
        private void Refresh()
        {
            _nextRefreshTime = EditorApplication.timeSinceStartup + _refreshInterval;

            var bridge = target as Liquid2DRigidbodyBridge;
            if (!bridge) return;

            // 多选时只要有一个缺就提示。 // In multi-edit, warn if any selected object lacks it. // 複数選択では一つでも欠ければ警告。
            _hasFluidCollider = _hasUnityCollider = true;
            foreach (var t in targets)
            {
                if (!(t is Liquid2DRigidbodyBridge other) || !other) continue;
                _hasFluidCollider &= other.GetComponentInChildren<Liquid2DCollider>(true) != null;
                _hasUnityCollider &= other.GetComponentInChildren<Collider2D>(true) != null;
            }

            var rb = bridge.GetComponent<Rigidbody2D>();
            float volume = bridge.EffectiveVolume();
            float mass = rb ? rb.mass : 0f;
            float density = volume > 1e-6f ? mass / volume : 0f;
            _infoText = L(
                $"自动体积（2D 面积）≈ {volume:F3} | 质量 = {mass:F3} | 物体密度 ≈ {density:F3}\n" +
                "物体密度小于流体密度（描述符的 Density）时上浮，大于时下沉。",
                $"Auto volume (2D area) ≈ {volume:F3} | Mass = {mass:F3} | Body density ≈ {density:F3}\n" +
                "A body density below the fluid's (the descriptor's Density) floats; above it sinks.",
                $"自動体積（2D 面積）≈ {volume:F3} | 質量 = {mass:F3} | 物体密度 ≈ {density:F3}\n" +
                "物体密度が流体の密度（ディスクリプタの Density）より小さいと浮き、大きいと沈みます。");
        }
    }
}
