using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using System.Linq;
using Fs.Liquid2D.Editor;

namespace Fs.Liquid2D.Samples.Editor
{
    /// <summary>
    /// 打开 Sample 场景时（含编辑器启动时恢复的和打包时 Unity 打开的）：按工程默认 Renderer 的类型（2D Renderer 或 Universal Renderer）选用示例自带的 Liquid2DRenderer2D 或
    /// Liquid2DUniversalRenderer，加入 URP Renderer 列表并让场景相机使用它；再按渲染层名称把示例存的阻挡/遮挡层（第 1、2 层）
    /// 换成本工程里 LiquidObstructor / LiquidOccluder 的实际位号。
    /// When a Sample scene opens (including one restored at editor startup, or opened by Unity while building): picks the bundled Liquid2DRenderer2D or Liquid2DUniversalRenderer to match the project's
    /// default renderer type (2D Renderer or Universal Renderer), adds it to the URP renderer list and makes the scene's
    /// cameras use it; then remaps the samples' obstructor/occluder layers (layers 1 and 2) by name to where this project
    /// actually has LiquidObstructor / LiquidOccluder. Only scenes under the sample folders, and only their own objects, are touched.
    /// サンプルシーンを開くとき（エディタ起動時の復元、ビルド中に Unity が開く場合を含む）：プロジェクトのデフォルト Renderer の種類（2D Renderer / Universal Renderer）に合わせて、同梱の
    /// Liquid2DRenderer2D か Liquid2DUniversalRenderer を URP の Renderer 一覧に追加し、シーン内のカメラで使用します。さらに
    /// サンプルが保存しているブロック/遮蔽レイヤー（レイヤー 1・2）を、レイヤー名でこのプロジェクトの LiquidObstructor /
    /// LiquidOccluder の実際の番号に置き換えます。変更するのはサンプルフォルダ内のシーンと、そのシーン自身のオブジェクトだけです。
    /// </summary>
    [InitializeOnLoad]
    public static class AutoAddRendererDataOnSceneOpen
    {
        private static readonly string[] _searchPaths = new string[]{
            "Assets/Samples/Liquid 2D Simulation",
            "Assets/Plugins/Liquid2DSimulation/Samples"
        };

        private const string _renderer2DName = "Liquid2DRenderer2D";
        private const string _rendererUniversalName = "Liquid2DUniversalRenderer";

        // 示例场景与示例 Renderer 里保存的阻挡/遮挡层位号。 // Obstructor/occluder layer indices saved in the sample scenes and renderers.
        private const int _sampleObstructorLayer = 1;
        private const int _sampleOccluderLayer = 2;

        private const string _startupDoneKey = "Fs.Liquid2D.SampleScenesChecked";

        static AutoAddRendererDataOnSceneOpen()
        {
            EditorSceneManager.sceneOpened += (scene, _) => Apply(scene);

            // 编辑器启动时恢复的场景不触发 sceneOpened，启动后补一次。用 update 而不是 delayCall：
            // Unity 6 正常启动时，这里早于场景恢复，排进 delayCall 的回调会被丢掉。
            // Scenes restored at editor startup do not raise sceneOpened, so check them once per editor launch. On update rather
            // than delayCall: on a plain Unity 6 startup this runs before the scene is restored and the delayCall is dropped.
            // 起動時に復元されたシーンは sceneOpened が発生しないため、起動ごとに一度確認します。Unity 6 の通常起動では
            // ここがシーン復元より前で delayCall は破棄されるため、update を使います。
            if (!SessionState.GetBool(_startupDoneKey, false)) EditorApplication.update += CheckLoadedScenes;
        }

        private static void CheckLoadedScenes()
        {
            EditorApplication.update -= CheckLoadedScenes;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // 跑完才记：启动时脚本域可能重载两次。
            // Recorded only once it has run: scripts can reload twice at startup.
            // 実行後に記録します（起動時にスクリプトが 2 回リロードされることがあります）。
            SessionState.SetBool(_startupDoneKey, true);
            for (int i = 0; i < SceneManager.sceneCount; i++) Apply(SceneManager.GetSceneAt(i));
        }

        private static void Apply(Scene scene)
        {
            if (!scene.isLoaded) return; // 只加进层级、没加载的场景。 // Only listed in the Hierarchy. // 未ロードのシーン。
            var scenePath = scene.path.Replace("\\", "/");
            // 只认本插件示例所在的目录：别的包的示例路径里也有 /Samples/。
            // Only this plugin's sample folders: other packages' samples have /Samples/ in their path too.
            // このプラグインのサンプルフォルダのみ対象（他のパッケージのサンプルも /Samples/ を含むため）。
            if (!_searchPaths.Any(p => scenePath.StartsWith(p + "/", System.StringComparison.OrdinalIgnoreCase)))
                return;

            // 只搜存在的目录：FindAssets 遇到不存在的目录会出 Folder not found 警告；全不存在时传空数组会变成搜全工程，所以直接返回。
            // Search existing folders only: FindAssets warns "Folder not found" otherwise, and an empty array would search the whole project.
            var folders = _searchPaths.Where(AssetDatabase.IsValidFolder).ToArray();
            if (folders.Length == 0) return;

            var urpAsset = Liquid2DEditorUtility.GetCurrentUrpAsset();
            if (!urpAsset) return;

            // 默认 Renderer 是 2D Renderer 就用 2D 版，否则用 Universal 版。 // 2D version when the default renderer is a 2D Renderer, else the Universal one.
            var renderers = Liquid2DEditorUtility.GetRendererDataArray(urpAsset, out int defaultIndex);
            bool use2D = defaultIndex >= 0 && defaultIndex < renderers.Length && Liquid2DEditorUtility.IsRenderer2D(renderers[defaultIndex]);
            var rendererData = FindSampleRenderer(use2D ? _renderer2DName : _rendererUniversalName, folders);
            if (!rendererData) return;

            RemapRenderingLayers(scene, folders);

            // 通过通用工具，确保 RendererData 已加入当前 URP 资源并取得其索引。 // Use the shared utility to ensure the RendererData is in the URP asset and get its index.
            int rendererIndex = Liquid2DEditorUtility.EnsureRendererDataInUrp(rendererData);
            if (rendererIndex == -1) return;

            // 只设置这个场景里的相机。改了就把场景标脏，打开后能存下来。
            // Only this scene's cameras. A changed scene is marked dirty so the index can be saved.
            // このシーンのカメラのみ。変更したらシーンを dirty にして保存できるようにします。
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var urpCam in root.GetComponentsInChildren<UniversalAdditionalCameraData>(true))
                {
                    var so = new SerializedObject(urpCam);
                    var index = so.FindProperty("m_RendererIndex");
                    if (index == null || index.intValue == rendererIndex) continue;
                    index.intValue = rendererIndex;
                    so.ApplyModifiedProperties();
                    EditorSceneManager.MarkSceneDirty(scene);
                    Debug.Log($"Auto set Camera '{urpCam.name}' to use {rendererData.name}.");
                }
            }
        }

        private static ScriptableRendererData FindSampleRenderer(string name, string[] folders)
        {
            string assetPath = AssetDatabase.FindAssets($"{name} t:ScriptableRendererData", folders)
                                            .Select(AssetDatabase.GUIDToAssetPath)
                                            .FirstOrDefault(p => p.EndsWith($"/{name}.asset"));
            return string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(assetPath);
        }

        /// <summary>
        /// 把场景 Renderer 与两份示例 Renderer 的 Feature 里的第 1、2 层换成本工程的流体层位号（例如 URP 3D 模板里是 8、9）。
        /// Moves layers 1 and 2 to this project's liquid layer indices (e.g. 8 and 9 in the URP 3D template) on the scene's
        /// renderers and on both sample renderers' features.
        /// シーンの Renderer と 2 つのサンプル Renderer の Feature で、レイヤー 1・2 をこのプロジェクトの流体レイヤー番号
        /// （URP 3D テンプレートでは 8・9 など）に置き換えます。
        /// </summary>
        private static void RemapRenderingLayers(Scene scene, string[] folders)
        {
            var names = Liquid2DEditorUtility.GetRenderingLayerNames();
            int obstructor = names?.IndexOf(Liquid2DEditorUtility.ObstructorLayerName) ?? -1;
            int occluder = names?.IndexOf(Liquid2DEditorUtility.OccluderLayerName) ?? -1;
            if (obstructor == _sampleObstructorLayer && occluder == _sampleOccluderLayer) return;

            if (obstructor < 0 || occluder < 0)
            {
                Debug.LogWarning("[Liquid2D] Rendering layers 'LiquidObstructor' / 'LiquidOccluder' are missing, so sample " +
                                 "obstructors and occluders will not work. Run Tools > Liquid 2D Simulation > Setup Wizard.");
                return;
            }

            // shortcut: 一个流体层落在另一个的示例位号上时，重复打开会来回交换，所以不改；层名这样排的工程很少，遇到再加"已重映射"标记。
            // shortcut: if a liquid layer sits on the other one's sample index, reopening would swap them back and forth, so
            // skip; projects laid out like that are rare, add an "already remapped" marker if one shows up.
            if (obstructor == _sampleOccluderLayer || occluder == _sampleObstructorLayer)
            {
                Debug.LogWarning("[Liquid2D] LiquidObstructor / LiquidOccluder are in an unexpected order; set the samples' " +
                                 "rendering layer masks by hand.");
                return;
            }

            const uint sampleBits = (1u << _sampleObstructorLayer) | (1u << _sampleOccluderLayer);
            uint Remap(uint mask)
            {
                uint result = mask & ~sampleBits;
                if ((mask & (1u << _sampleObstructorLayer)) != 0) result |= 1u << obstructor;
                if ((mask & (1u << _sampleOccluderLayer)) != 0) result |= 1u << occluder;
                return result;
            }

            bool sceneChanged = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    uint mask = Remap(renderer.renderingLayerMask);
                    if (mask == renderer.renderingLayerMask) continue;
                    renderer.renderingLayerMask = mask;
                    sceneChanged = true;
                }
            }
            if (sceneChanged) EditorSceneManager.MarkSceneDirty(scene);

            foreach (var name in new[] { _renderer2DName, _rendererUniversalName })
            {
                var data = FindSampleRenderer(name, folders);
                if (!data) continue;
                bool dataChanged = false;
                foreach (var feature in data.rendererFeatures.OfType<Liquid2DFeature>())
                {
                    var settings = feature.RenderFeatureSettings;
                    if (settings == null) continue;
                    uint obstructorMask = Remap(settings.ObstructorRenderingLayerMask);
                    uint occluderMask = Remap(settings.OccluderRenderingLayerMask);
                    if (obstructorMask == settings.ObstructorRenderingLayerMask &&
                        occluderMask == settings.OccluderRenderingLayerMask) continue;
                    settings.ObstructorRenderingLayerMask = obstructorMask;
                    settings.OccluderRenderingLayerMask = occluderMask;
                    EditorUtility.SetDirty(feature);
                    EditorUtility.SetDirty(data);
                    dataChanged = true;
                }
                if (dataChanged) AssetDatabase.SaveAssetIfDirty(data);
            }

            if (sceneChanged)
                Debug.Log($"[Liquid2D] Remapped sample rendering layers 1/2 to {obstructor}/{occluder} (LiquidObstructor/LiquidOccluder).");
        }
    }
}
