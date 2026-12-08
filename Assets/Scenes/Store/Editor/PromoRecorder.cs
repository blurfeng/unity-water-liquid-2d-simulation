using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Fs.Liquid2D.Dev
{
    /// <summary>
    /// 宣传视频素材批量录制（开发工程专用，不随包发布）。菜单 Tools/Liquid 2D Dev/Record Promo Clips：
    /// 依次打开 Clips 里的场景，Play 时挂上 PromoFrameCapture，按固定 60fps 步长逐帧存 1920x1080 JPG 到
    /// Pro 的 Documents~/Store/Video/Raw/&lt;镜头名&gt;/，录满自动退出 Play 再录下一条（进度存在 SessionState，跨域重载）。
    /// 序列帧由 make_video.py 合成 mp4。镜头表与剪辑见 make_video.py。
    /// Batch-records promo footage (dev project only, not shipped): plays each scene in Clips with a PromoFrameCapture
    /// that saves a fixed-60fps 1920x1080 JPG sequence into Pro's Documents~/Store/Video/Raw/&lt;clip&gt;/, chaining clips
    /// across domain reloads. make_video.py encodes the sequences.
    /// </summary>
    [InitializeOnLoad]
    internal static class PromoRecorder
    {
        // Warmup：开录前先跑的游戏秒数（同样按 60fps 定步长，不存帧），给要先流满的场景用。
        // Warmup: game seconds simulated (same fixed 60fps step, no frames saved) before recording, for scenes that need to fill up first.
        private static readonly (string Scene, string File, float Seconds, float Warmup)[] _clips =
        {
            ("Assets/Scenes/Store/StoreFree.unity", "free_hero", 8f, 0f),
            ("Assets/Scenes/1 WaterAndMagma/WaterAndMagma.unity", "free_water_magma", 10f, 0f),
            ("Assets/Scenes/2 WaterMix/WaterMix.unity", "free_mix", 10f, 0f),
            ("Assets/Scenes/5 Buoyancy/Buoyancy.unity", "free_buoyancy", 10f, 0f),
            ("Assets/Scenes/6 ForceField/ForceField.unity", "free_forcefield", 10f, 0f),
            ("Assets/Scenes/4 ObstructorOccluder/ObstructorOccluder.unity", "free_obstructor", 15f, 0f),
            ("Assets/Scenes/3 PixelMilk/PixelMilk.unity", "free_pixel", 8f, 0f),
            ("Assets/Scenes/7 Lighting/Lighting.unity", "free_lighting", 8f, 35f),
            ("Assets/Plugins/Liquid2DSimulationPro/Build/StoreArt/ShotPro01_Presets.unity", "pro_presets", 16f, 0f),
            ("Assets/Plugins/Liquid2DSimulationPro/Build/StoreArt/StorePro.unity", "pro_hero", 8f, 0f),
        };

        private const string _indexKey = "Liquid2DDev.PromoRecorder.Index"; // -1 = 不在录

        static PromoRecorder() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem("Tools/Liquid 2D Dev/Record Promo Clips (missing only)")]
        private static void RecordMissing() => Begin(true);

        [MenuItem("Tools/Liquid 2D Dev/Record Promo Clips (all)")]
        private static void RecordAll() => Begin(false);

        [MenuItem("Tools/Liquid 2D Dev/Stop Promo Recording")]
        private static void Stop()
        {
            SessionState.SetInt(_indexKey, -1);
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }

        private static string RawFolder => Path.Combine(Application.dataPath, "Plugins/Liquid2DSimulationPro/Documents~/Store/Video/Raw");

        /// <summary>已录好：有合成好的 mp4，或序列帧录满（有 done.txt）。</summary>
        private static bool IsRecorded(string file) =>
            File.Exists(Path.Combine(RawFolder, file + ".mp4")) || File.Exists(Path.Combine(RawFolder, file, "done.txt"));

        private static void Begin(bool skipExisting)
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetBool(_indexKey + ".Skip", skipExisting);
            OpenNext(0);
        }

        private static void OpenNext(int index)
        {
            bool skip = SessionState.GetBool(_indexKey + ".Skip", true);
            while (index < _clips.Length && skip && IsRecorded(_clips[index].File)) index++;
            if (index >= _clips.Length)
            {
                SessionState.SetInt(_indexKey, -1);
                Debug.Log("[PromoRecorder] done -> " + RawFolder);
                return;
            }
            SessionState.SetInt(_indexKey, index);
            string folder = Path.Combine(RawFolder, _clips[index].File);
            if (Directory.Exists(folder)) Directory.Delete(folder, true); // 上次没录满的残帧
            EditorSceneManager.OpenScene(_clips[index].Scene);
            EditorApplication.isPaused = true; // 停在第一帧，挂上抓帧组件再放开，保证从 0 秒录起
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            int index = SessionState.GetInt(_indexKey, -1);
            if (index < 0) return;
            if (change == PlayModeStateChange.EnteredPlayMode) StartClip(index);
            else if (change == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += () => OpenNext(index + 1);
        }

        private static void StartClip(int index)
        {
            var clip = _clips[index];
            // 示例里挂的 StoreCapture 会按时冻结画面，录视频时关掉（只改 Play 里的实例，不存场景）。
            foreach (var mb in Object.FindObjectsByType<StoreCapture>(FindObjectsSortMode.None)) mb.enabled = false;
            Time.timeScale = 1f;

            var capture = new GameObject("PromoFrameCapture").AddComponent<PromoFrameCapture>();
            capture.Folder = Path.Combine(RawFolder, clip.File);
            capture.FrameCount = Mathf.RoundToInt(clip.Seconds * PromoFrameCapture.Fps);
            capture.Warmup = clip.Warmup;
            capture.Finished = () => EditorApplication.isPlaying = false;
            Debug.Log($"[PromoRecorder] {index + 1}/{_clips.Length} {clip.File} ({clip.Seconds}s)");
            EditorApplication.isPaused = false;
        }
    }
}
