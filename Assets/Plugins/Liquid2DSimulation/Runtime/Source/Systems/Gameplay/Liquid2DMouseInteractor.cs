using Fs.Liquid2D.Localization;
using Unity.Mathematics;
using UnityEngine;

// 新版 InputSystem 可用时引入命名空间。ENABLE_INPUT_SYSTEM 只表示输入设置选了 New／Both，不保证装了包；
// ENABLE_INPUT_SYSTEM_PACKAGE 由本程序集的 versionDefines 在装了 com.unity.inputsystem 时定义。
// Import the new InputSystem namespace when available. ENABLE_INPUT_SYSTEM only reflects the New/Both input setting, not
// that the package is installed; ENABLE_INPUT_SYSTEM_PACKAGE comes from this asmdef's versionDefines when it is.
// 新しい InputSystem が利用可能な場合に名前空間をインポートします。ENABLE_INPUT_SYSTEM は入力設定のみを示し、
// パッケージの有無は asmdef の versionDefines が定義する ENABLE_INPUT_SYSTEM_PACKAGE で判定します。
#if ENABLE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM_PACKAGE
using UnityEngine.InputSystem;
#endif

namespace Fs.Liquid2D
{
    /// <summary>
    /// 鼠标 / 触屏流体交互器：作为 <see cref="Liquid2DForceFieldSource"/> 的使用范例 / 正式玩法的输入驱动。每帧读取输入，
    /// 按住左键或单指触摸时把范围内粒子吸向指针、按住右键或双指触摸时推开；有触点时触屏优先于鼠标，位置取第一根手指。
    /// 指针位置经相机转为世界坐标作为力场中心；没有输入时本帧不施力（被注册表跳过）。
    /// 同时兼容 Unity 新版 InputSystem（<c>ENABLE_INPUT_SYSTEM</c>）与旧版 Input Manager
    /// （<c>ENABLE_LEGACY_INPUT_MANAGER</c>），在 "Both" 模式下优先使用新版。
    /// <br/>
    /// Mouse / touch fluid interactor: a usage example of <see cref="Liquid2DForceFieldSource"/> / input driver for real gameplay.
    /// Each frame it reads input — hold LMB or touch with one finger to pull particles toward the pointer, hold RMB or
    /// touch with two fingers to push them away; touch takes priority over the mouse while fingers are down, positioned
    /// at the first finger. The pointer is converted to world space via the camera as the field center; with no input
    /// it applies no force this frame (skipped by the registry).
    /// Compatible with both the new InputSystem (<c>ENABLE_INPUT_SYSTEM</c>) and the legacy Input Manager
    /// (<c>ENABLE_LEGACY_INPUT_MANAGER</c>); when running in "Both" mode the new InputSystem takes priority.
    /// <br/>
    /// マウス / タッチ流体インタラクター：<see cref="Liquid2DForceFieldSource"/> の使用例 / 本番ゲームプレイの入力ドライバー。
    /// 左ボタンまたは 1 本指タッチで粒子をポインターへ引き寄せ、右ボタンまたは 2 本指タッチで押し出します。
    /// 指が触れている間はマウスよりタッチが優先され、位置は最初の指になります。
    /// 新しい InputSystem（<c>ENABLE_INPUT_SYSTEM</c>）と旧来の Input Manager（<c>ENABLE_LEGACY_INPUT_MANAGER</c>）
    /// の両方に対応しており、"Both" モードでは新しい InputSystem が優先されます。
    /// </summary>
    [AddComponentMenu("Liquid 2D/Gameplay/Liquid 2D Mouse Interactor")]
    public class Liquid2DMouseInteractor : Liquid2DForceFieldSource
    {
        [Header("Mouse Interaction")]
        [SerializeField, LocalizationTooltip(
             "用于把鼠标屏幕坐标转为世界坐标的相机。留空则使用 Camera.main。",
             "Camera used to convert the mouse screen position to world space. Leave empty to use Camera.main.",
             "マウスのスクリーン座標をワールド座標に変換するカメラ。空の場合は Camera.main を使用します。")]
        private Camera interactionCamera;

        [SerializeField, LocalizationTooltip(
             "是否启用吸引（左键或单指触摸，把粒子吸向指针）。",
             "Whether to enable attraction (left button or one-finger touch pulls particles toward the pointer).",
             "引き寄せ（左ボタンまたは 1 本指タッチで粒子をポインターへ）を有効にするかどうか。")]
        private bool enablePull = true;

        [SerializeField, LocalizationTooltip(
             "是否启用排斥（右键或双指触摸，把粒子从指针推开）。",
             "Whether to enable repulsion (right button or two-finger touch pushes particles away from the pointer).",
             "押し出し（右ボタンまたは 2 本指タッチで粒子をポインターから）を有効にするかどうか。")]
        private bool enablePush = true;

        // ── 输入读取辅助方法 ────────────────────────────────────────────────
        // Input helper methods / 入力ヘルパーメソッド

        /// <summary>
        /// 读取本帧的吸引 / 排斥输入与屏幕坐标。触屏优先：有手指按着时，单指=吸、双指及以上=推，位置取第一根手指；
        /// 没有触点时读鼠标（左键吸、右键推）。
        /// <br/>
        /// Reads this frame's pull / push input and screen position. Touch takes priority: while fingers are down,
        /// one finger pulls and two or more push, positioned at the first finger; with no touches the mouse is read
        /// (LMB pulls, RMB pushes).
        /// <br/>
        /// 今フレームの引き寄せ / 押し出し入力とスクリーン座標を読み取ります。タッチ優先：指が触れている間は
        /// 1 本指で引き寄せ、2 本指以上で押し出し、位置は最初の指。タッチがなければマウス（左で引き寄せ、右で押し出し）。
        /// </summary>
        private static void ReadInput(out bool pull, out bool push, out Vector2 screenPos)
        {
            pull = false;
            push = false;
            screenPos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM_PACKAGE
            var touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                int fingers = 0;
                var touches = touchscreen.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (!touches[i].press.isPressed) continue;
                    if (fingers++ == 0) screenPos = touches[i].position.ReadValue();
                }
                if (fingers > 0)
                {
                    pull = fingers == 1;
                    push = fingers >= 2;
                    return;
                }
            }

            var mouse = Mouse.current;
            if (mouse == null) return;
            pull = mouse.leftButton.isPressed;
            push = mouse.rightButton.isPressed;
            screenPos = mouse.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
            // 旧版输入默认 simulateMouseWithTouches，触屏时鼠标左键也会被模拟按下，所以必须先看触点。
            // Legacy input simulates the mouse from touches by default, so touches must be checked first.
            // 旧入力は既定でタッチからマウスを模擬するため、先にタッチを確認する必要があります。
            int fingers = Input.touchCount;
            if (fingers > 0)
            {
                pull = fingers == 1;
                push = fingers >= 2;
                screenPos = Input.GetTouch(0).position;
                return;
            }

            pull = Input.GetMouseButton(0);
            push = Input.GetMouseButton(1);
            screenPos = Input.mousePosition;
#endif
        }

        // ── Gizmos 缓存 ─────────────────────────────────────────────────────
        // TryGetField 每帧由 Player Loop 调用，此时 Input / Mouse.current 读值可靠。
        // OnDrawGizmos 由 Editor Scene 窗口调用，其上下文里 Input / Mouse.current 读到的
        // 是 Game 窗口视口坐标，与 Scene 相机不匹配，直接转换会产生位置错误和上下颠倒。
        // 解决方案：在 TryGetField 里缓存当帧世界坐标和激活状态，Gizmos 直接使用缓存。
        //
        // TryGetField is called each frame from the Player Loop, where Input / Mouse.current
        // values are reliable. OnDrawGizmos is invoked by the Editor Scene view; reading input
        // there yields Game-view viewport coordinates that mismatch the Scene camera, causing
        // wrong positions and a vertically-flipped result.
        // Fix: cache the world position and active state inside TryGetField; Gizmos reads the cache.
        //
        // TryGetField は Player Loop から毎フレーム呼ばれるため Input / Mouse.current は正確。
        // OnDrawGizmos は Editor の Scene ビューから呼ばれ、Input はゲームビューのスクリーン座標を
        // 返すため Scene カメラとずれ、位置がずれて上下反転する。
        // 対策：TryGetField でワールド座標をキャッシュし、Gizmos はキャッシュを参照する。
#if UNITY_EDITOR
        private bool  _gizmosActive;
        private bool  _gizmosPull;
        private Vector3 _gizmosWorldPos;
#endif

        // ── 核心逻辑 ────────────────────────────────────────────────────────

        public override bool TryGetField(out Liquid2DForceFieldData data)
        {
            data = default;
#if UNITY_EDITOR
            _gizmosActive = false; // 默认本帧无 Gizmos / reset each frame / 毎フレームリセット
#endif

            ReadInput(out bool pull, out bool push, out Vector2 screenPos);
            pull &= enablePull;
            push &= enablePush;
            if (!pull && !push) return false;

            var cam = interactionCamera ? interactionCamera : Camera.main;
            if (!cam) return false;

            // 世界坐标取指针射线与液体所在的 z = 0 平面的交点，透视相机也对得上。
            // The world position is where the pointer ray meets the liquid's z = 0 plane, so perspective cameras work too.
            // ワールド座標はポインターのレイと液体の z = 0 平面の交点（透視カメラにも対応）。
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Mathf.Abs(ray.direction.z) < 1e-6f) return false;
            float distance = -ray.origin.z / ray.direction.z;
            if (distance < 0f && !cam.orthographic) return false; // 透视相机背对这个平面。 // Perspective camera facing away. // 透視カメラが平面の反対を向いている。
            Vector3 world = ray.GetPoint(distance);

#if UNITY_EDITOR
            // 缓存供 OnDrawGizmos 使用，z 归零对齐 2D 场景。
            // Cache for OnDrawGizmos; z zeroed to align with the 2D scene plane.
            // OnDrawGizmos 用にキャッシュ。z をゼロにして 2D シーン平面に合わせます。
            _gizmosActive   = true;
            _gizmosPull     = pull;
            _gizmosWorldPos = new Vector3(world.x, world.y, 0f);
#endif

            // 吸引取正强度，排斥取负强度（与 Strength 的符号约定一致）。
            // Pull uses positive strength, push uses negative strength (matching the Strength sign convention).
            // 引き寄せは正の強度、押し出しは負の強度。
            float s = Mathf.Abs(Strength) * (push ? -1f : 1f);

            data = new Liquid2DForceFieldData
            {
                Center = new float2(world.x, world.y),
                Radius = Radius,
                Strength = s,
                VelocityDamping = VelocityDamping,
            };
            ApplyAdvanced(ref data);
            return true;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            // 仅在运行时、且 TryGetField 本帧已成功写入缓存时绘制。
            // Only draw when playing and TryGetField has populated the cache this frame.
            // 再生中かつ TryGetField が今フレームにキャッシュを書き込んだ場合のみ描画。
            if (!Application.isPlaying || !_gizmosActive) return;

            Gizmos.color = _gizmosPull ? Color.green : Color.red;
            Gizmos.DrawWireSphere(_gizmosWorldPos, Radius);
        }
#endif
    }
}