using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Linq;
using Fs.Liquid2D.Editor;

namespace Fs.Liquid2D.Samples.Editor
{
    /// <summary>
    /// 自动在打开 Sample 场景时，将 Liquid2DRenderer2D 添加到 URP Renderer 列表中，并设置场景中的相机使用该 Renderer。
    /// Automatically add Liquid2DRenderer2D to URP Renderer list and set cameras in the scene to use it when opening Sample scenes.
    /// サンプルシーンを開くときに、Liquid2DRenderer2DをURPレンダラーリストに自動的に追加し、シーン内のカメラがそれを使用するように設定します。
    /// </summary>
    [InitializeOnLoad]
    public static class AutoAddRendererDataOnSceneOpen
    {
        private static readonly string[] _searchPaths = new string[]{
            "Assets/Samples/Liquid 2D Simulation",
            "Assets/Plugins/Liquid2DSimulation/Samples"
        };
        
        static AutoAddRendererDataOnSceneOpen()
        {
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        private static void OnSceneOpened(UnityEngine.SceneManagement.Scene scene, OpenSceneMode mode)
        {
            var scenePath = scene.path.Replace("\\", "/");
            if (!scenePath.Contains("/Samples~/", System.StringComparison.OrdinalIgnoreCase) &&
                !scenePath.Contains("/Samples/", System.StringComparison.OrdinalIgnoreCase))
                return;

            // 查找 Samples 目录下的 Liquid2DRenderer2D.asset。 // Find Liquid2DRenderer2D.asset in Samples directory. // SamplesディレクトリでLiquid2DRenderer2D.assetを検索。
            // 只搜存在的目录：FindAssets 遇到不存在的目录会出 Folder not found 警告；全不存在时传空数组会变成搜全工程，所以直接返回。
            // Search existing folders only: FindAssets warns "Folder not found" otherwise, and an empty array would search the whole project.
            var folders = _searchPaths.Where(AssetDatabase.IsValidFolder).ToArray();
            if (folders.Length == 0) return;
            var guids = AssetDatabase.FindAssets("Liquid2DRenderer2D t:ScriptableRendererData", folders);
            string assetPath = guids.Select(AssetDatabase.GUIDToAssetPath)
                                    .FirstOrDefault(p => p.EndsWith("Liquid2DRenderer2D.asset"));
            if (string.IsNullOrEmpty(assetPath)) return;

            var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(assetPath);
            if (!rendererData) return;

            // 通过通用工具，确保 RendererData 已加入当前 URP 资源并取得其索引。 // Use the shared utility to ensure the RendererData is in the URP asset and get its index.
            int rendererIndex = Liquid2DEditorUtility.EnsureRendererDataInUrp(rendererData);
            if (rendererIndex == -1) return;

            // 设置所有相机使用新 Renderer。 // Set all cameras to use new Renderer. // すべてのカメラで新しいRendererを使用するよう設定。
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
                if (urpCam)
                {
                    urpCam.SetRenderer(rendererIndex);
                    Debug.Log($"Auto set Camera '{cam.name}' to use Liquid2DRenderer2D.");
                }
            }
        }
    }
}