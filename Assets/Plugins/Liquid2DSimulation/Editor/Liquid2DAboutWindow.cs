using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using static Fs.Liquid2D.Editor.Liquid2DEditorUtility;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// "About" 窗口（菜单 Tools/Liquid 2D Simulation/About）：显示版本与链接；Pro 未安装时提供 "Get Pro" 入口。
    /// "About" window (menu Tools/Liquid 2D Simulation/About): shows the version and links; offers "Get Pro" while Pro is not installed.
    /// "About" ウィンドウ（メニュー Tools/Liquid 2D Simulation/About）：バージョンとリンクを表示し、Pro 未導入時は "Get Pro" を表示します。
    /// </summary>
    public class Liquid2DAboutWindow : EditorWindow
    {
        internal const string GithubUrl = "https://github.com/blurfeng/unity-water-liquid-2d-simulation";
        private const string _proStoreUrl = "https://assetstore.unity.com/packages/slug/441550";

        private static string _version;

        /// <summary>
        /// Free 包的版本号（读取自 package.json）；读取失败时为 "?"。
        /// The Free package version (read from package.json); "?" if it cannot be read.
        /// Free パッケージのバージョン（package.json から読み込み）。読み込めない場合は "?"。
        /// </summary>
        public static string Version
        {
            get
            {
                // Failures are not cached: the AssetDatabase may not be ready yet during an early domain reload.
                if (_version == null) { var v = ReadVersion(); if (v != "?") _version = v; return v; }
                return _version;
            }
        }

        /// <summary>
        /// 已注册的 Pro 版本号；未安装 Pro 时为 null。
        /// The registered Pro version; null when Pro is not installed.
        /// 登録された Pro のバージョン。Pro 未導入時は null。
        /// </summary>
        public static string ProVersion { get; private set; }

        /// <summary>
        /// 由 Pro 在编辑器加载时调用（[InitializeOnLoad]），声明 Pro 已安装。
        /// Called by Pro on editor load ([InitializeOnLoad]) to declare that Pro is installed.
        /// Pro がエディタ読み込み時（[InitializeOnLoad]）に呼び出し、Pro の導入を宣言します。
        /// </summary>
        /// <param name="version">
        /// Pro 版本号。
        /// The Pro version.
        /// Pro のバージョン。
        /// </param>
        public static void RegisterPro(string version)
        {
            ProVersion = string.IsNullOrEmpty(version) ? "?" : version;
        }

        [MenuItem("Tools/Liquid 2D Simulation/About")]
        private static void Open()
        {
            var window = GetWindow<Liquid2DAboutWindow>(true, Title);
            window.minSize = window.maxSize = new Vector2(360f, 170f);
        }

        private static string Title => L("关于 Liquid 2D Simulation", "About Liquid 2D Simulation", "Liquid 2D Simulation について");

        // Also runs after the script reload that a language change triggers.
        private void OnEnable() => titleContent = new GUIContent(Title);

        private static string ReadVersion()
        {
            // Package root = parent of this script's Editor/ folder; works for both Assets/ and Packages/ installs.
            foreach (var guid in AssetDatabase.FindAssets("Liquid2DAboutWindow t:MonoScript"))
            {
                var scriptPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!scriptPath.EndsWith("/Editor/Liquid2DAboutWindow.cs")) continue;
                var packageJson = Path.GetFullPath(scriptPath.Substring(0, scriptPath.LastIndexOf("/Editor/")) + "/package.json");
                if (!File.Exists(packageJson)) continue;
                var match = Regex.Match(File.ReadAllText(packageJson), "\"version\"\\s*:\\s*\"([^\"]+)\"");
                if (match.Success) return match.Groups[1].Value;
            }
            return "?";
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Liquid 2D Simulation", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(L("版本", "Version", "バージョン"), Version);
            if (GUILayout.Button("GitHub")) Application.OpenURL(GithubUrl);

            EditorGUILayout.Space();
            DrawProSection();
        }

        /// <summary>
        /// 绘制 Pro 状态与 "Get Pro" 入口（About 与欢迎窗口共用）。
        /// Draws the Pro status and the "Get Pro" entry (shared by the About and Welcome windows).
        /// Pro の状態と "Get Pro" を描画します（About とウェルカムウィンドウで共用）。
        /// </summary>
        internal static void DrawProSection()
        {
            if (ProVersion != null)
            {
                EditorGUILayout.HelpBox(string.Format(L("已安装 Liquid 2D Simulation Pro {0}。\n窗口都在菜单 Tools/Liquid 2D Simulation 下；选中带 Liquid 2D Initial Particles 的物体时，Scene 视图的工具栏里有「画液体」工具。",
                    "Liquid 2D Simulation Pro {0} is installed.\nIts windows are in the menu Tools/Liquid 2D Simulation. While an object with Liquid 2D Initial Particles is selected, the Scene view's toolbar has the Paint Liquid tool.",
                    "Liquid 2D Simulation Pro {0} がインストールされています。\nウィンドウはメニュー Tools/Liquid 2D Simulation にあります。Liquid 2D Initial Particles の付いたオブジェクトを選択すると、Scene ビューのツールバーに「液体を描く」ツールが表示されます。"),
                    ProVersion), MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(L("Liquid 2D Simulation Pro 提供更多编辑器工具：液体预设库、调试与调参窗口、批量加碰撞器、在 Scene 视图里画液体、不进 Play 预览液体。",
                "Liquid 2D Simulation Pro adds editor tools: a liquid preset library, a debugging and tuning window, batch-adding colliders, painting liquid in the Scene view, and previewing it without Play mode.",
                "Liquid 2D Simulation Pro はエディタツールを追加します：液体プリセットライブラリ、デバッグ・調整ウィンドウ、コライダーの一括追加、Scene ビューでの液体の描画、Play なしの液体プレビュー。"), MessageType.None);
            if (GUILayout.Button(L("获取 Pro", "Get Pro", "Pro を入手")))
                Application.OpenURL(_proStoreUrl);
        }
    }
}
