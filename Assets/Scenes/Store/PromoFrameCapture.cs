using System;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Fs.Liquid2D.Dev
{
    /// <summary>
    /// 宣传视频逐帧抓取（开发工程专用，不随包发布）。由编辑器的 PromoRecorder 在 Play 时挂上：固定 60fps 步长，
    /// 每帧把主相机渲染成 1920x1080 JPG 存进 Folder，录满 FrameCount 帧后写 done.txt 并调用 Finished。
    /// 不用 Unity Recorder：它的 Game View 输入受编辑器重绘节奏拖累越录越慢，Targeted Camera 输入又录不到液体；
    /// cam.Render() 是商店截图（StoreCapture）用的路子，液体正常。
    /// Promo frame grabber (dev project only, not shipped): attached by PromoRecorder in Play mode; renders the main camera
    /// to a 1920x1080 JPG every frame at a fixed 60fps step, then writes done.txt and invokes Finished.
    /// </summary>
    public class PromoFrameCapture : MonoBehaviour
    {
        public const int Fps = 60;
        private const int _width = 1920;
        private const int _height = 1080;

        public string Folder;
        public int FrameCount;
        public float Warmup; // 游戏时间到这里才开始存帧。 // Frames are saved from this game time on.
        public Action Finished;

        private RenderTexture _rt;
        private Texture2D _tex;
        private int _frame;

        private void Awake()
        {
            Time.captureFramerate = Fps; // 游戏时间每帧固定走 1/60 秒，渲染再慢也不掉帧
            _rt = new RenderTexture(_width, _height, 24, GraphicsFormat.R8G8B8A8_SRGB);
            _tex = new Texture2D(_width, _height, TextureFormat.RGB24, false);
        }

        private void LateUpdate()
        {
            if (_frame >= FrameCount || Time.time < Warmup) return;
            var cam = Camera.main;
            if (!cam)
            {
                Debug.LogError("[PromoFrameCapture] no main camera.");
                enabled = false;
                return;
            }
            if (_frame == 0) Directory.CreateDirectory(Folder);

            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = _rt;
            cam.Render();
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, _width, _height), 0, 0);
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;

            File.WriteAllBytes(Path.Combine(Folder, $"f_{_frame:D5}.jpg"), _tex.EncodeToJPG(95));
            if (++_frame < FrameCount) return;
            File.WriteAllText(Path.Combine(Folder, "done.txt"), FrameCount.ToString());
            Finished?.Invoke();
        }

        private void OnDestroy()
        {
            Time.captureFramerate = 0;
            if (_rt) { _rt.Release(); Destroy(_rt); }
            if (_tex) Destroy(_tex);
        }
    }
}
