using System;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Fs.Liquid2D.Dev
{
    /// <summary>
    /// 商店素材出图（开发工程专用，不随包发布）。Play 模式下按 F9 把每个条目用指定相机按精确尺寸渲染成 PNG，
    /// 存到 Pro 的 Documents~/Store/Raw/；按 P 冻结／恢复画面（timeScale），方便挑时机。不受 Game 视图尺寸影响。
    /// 示例场景的开发副本里也挂着它，但组件默认关闭，平时 Play 不受影响；出图时勾选组件再 Play。
    /// Store art capture (dev project only, not shipped). In Play mode, F9 renders each entry with its camera at an exact size
    /// into Pro's Documents~/Store/Raw/ as PNG; P freezes/resumes time to pick the moment. Independent of the Game view size.
    /// The dev copies of the sample scenes carry one too, disabled by default so normal Play is unaffected; enable it to capture.
    /// ストア素材の撮影（開発プロジェクト専用、同梱しない）。Play モードで F9 を押すと各エントリを指定カメラで正確なサイズの PNG として
    /// Pro の Documents~/Store/Raw/ に保存します。P で時間を停止／再開できます。Game ビューのサイズに依存しません。
    /// サンプルシーンの開発用コピーにも付いていますが、既定では無効なので通常の Play には影響しません。撮影時は有効にしてから Play します。
    /// </summary>
    public class StoreCapture : MonoBehaviour
    {
        [Serializable]
        private class Shot
        {
            [SerializeField] private string _fileName = "free_shot_01";
            [SerializeField] private Vector2Int _size = new Vector2Int(2400, 1600);
            [SerializeField] private Camera _camera; // 为空用 Camera.main。

            public string FileName => _fileName;
            public Vector2Int Size => _size;
            public Camera Camera => _camera;
        }

        [Header("Shots")]
        [SerializeField] private Shot[] _shots = { new Shot() };

        [Header("Timing")]
        [SerializeField, Min(0f)] private float _freezeAtTime; // 游戏时间到这一秒自动冻结，便于每次截同一瞬间；0 = 不自动冻结。
        [SerializeField, Range(0.05f, 1f)] private float _timeScale = 1f; // 慢放，便于手动挑时机。

        private const string _rawFolder = "Plugins/Liquid2DSimulationPro/Documents~/Store/Raw";

        private bool _frozen;
        private bool _autoFrozen;

        private void Start() => Time.timeScale = _timeScale;

        private void Update()
        {
            if (CapturePressed()) CaptureAll();
            if (FreezePressed()) SetFrozen(!_frozen);
            if (_freezeAtTime > 0f && !_autoFrozen && Time.time >= _freezeAtTime)
            {
                _autoFrozen = true;
                SetFrozen(true);
            }
        }

        private void SetFrozen(bool frozen)
        {
            _frozen = frozen;
            Time.timeScale = frozen ? 0f : _timeScale;
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
        }

        /// <summary>按条目逐个渲染并保存。 / Render and save every entry. / 各エントリを描画して保存します。</summary>
        [ContextMenu("Capture All")]
        public void CaptureAll()
        {
            string folder = Path.Combine(Application.dataPath, _rawFolder);
            Directory.CreateDirectory(folder);
            foreach (var shot in _shots)
            {
                var cam = shot.Camera ? shot.Camera : Camera.main;
                if (!cam)
                {
                    Debug.LogError($"[StoreCapture] {shot.FileName}: no camera.");
                    continue;
                }
                string path = Path.Combine(folder, shot.FileName + ".png");
                File.WriteAllBytes(path, Render(cam, shot.Size.x, shot.Size.y));
                Debug.Log($"[StoreCapture] {shot.Size.x}x{shot.Size.y} -> {path}");
            }
        }

        private static byte[] Render(Camera cam, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, GraphicsFormat.R8G8B8A8_SRGB);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                Destroy(rt);
                Destroy(tex);
            }
        }

#if ENABLE_INPUT_SYSTEM
        private static bool CapturePressed() => Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame;
        private static bool FreezePressed() => Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame;
#else
        private static bool CapturePressed() => Input.GetKeyDown(KeyCode.F9);
        private static bool FreezePressed() => Input.GetKeyDown(KeyCode.P);
#endif
    }
}
