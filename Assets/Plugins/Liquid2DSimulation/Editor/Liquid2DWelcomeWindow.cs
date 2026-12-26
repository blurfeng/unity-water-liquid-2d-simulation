using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Fs.Liquid2D.Editor.Liquid2DEditorUtility;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// 欢迎窗口（菜单 Tools/Liquid 2D Simulation/Welcome）：文档链接、示例场景、配置向导入口、支持渠道与 Pro 介绍。
    /// 首次导入后自动弹出一次，之后只在插件版本变化（升级）后再弹；取消勾选"升级后显示"则不再自动弹出。记录按工程存在本机。
    /// Welcome window (menu Tools/Liquid 2D Simulation/Welcome): documentation links, sample scenes, the setup wizard, support channels
    /// and the Pro introduction. Opens by itself once after the first import and then only after the plugin version changes (an upgrade),
    /// unless "Show after updates" is off. Stored per project on this machine.
    /// ウェルカムウィンドウ（メニュー Tools/Liquid 2D Simulation/Welcome）：ドキュメントリンク、サンプルシーン、
    /// セットアップウィザード、サポート窓口、Pro の紹介。初回インポート後に一度自動表示し、以降はプラグインのバージョンが変わった（アップデートした）後のみ表示します。
    /// 「アップデート後に表示」をオフにすると自動表示しません。記録はプロジェクトごとにこのマシンに保存します。
    /// </summary>
    public class Liquid2DWelcomeWindow : EditorWindow
    {
        private List<string> _sampleScenes = new List<string>();
        private Vector2 _scroll;

        // Per project and per machine: not written into the project, so it never reaches version control.
        private static string ShowAtStartupKey => "Fs.Liquid2D.WelcomeShowAtStartup." + Application.dataPath;
        // The plugin version the window was last opened for automatically.
        private static string ShownVersionKey => "Fs.Liquid2D.WelcomeShownVersion." + Application.dataPath;
        // Private matters only (purchases, licenses); bug reports go to GitHub Issues.
        private const string _supportEmail = "ablegamesstudio@gmail.com";

        private static bool ShowAtStartup
        {
            get => EditorPrefs.GetBool(ShowAtStartupKey, true);
            set => EditorPrefs.SetBool(ShowAtStartupKey, value);
        }

        private static bool ShouldShowAutomatically =>
            ShowAtStartup && EditorPrefs.GetString(ShownVersionKey, "") != Liquid2DAboutWindow.Version;

        // Not a static constructor: Unity restores an open window by constructing it, which would run the
        // static constructor inside the ScriptableObject constructor where Unity APIs are not allowed.
        [InitializeOnLoadMethod]
        private static void ShowAfterInstallOrUpgrade()
        {
            // Wait until the editor has finished loading. On update, not delayCall: on a plain Unity 6 startup a delayCall
            // queued here is dropped and the window would never open.
            if (!Application.isBatchMode) EditorApplication.update += ShowIfNeeded;
        }

        private static void ShowIfNeeded()
        {
            EditorApplication.update -= ShowIfNeeded;
            // Skip if the reload was for entering Play mode.
            if (EditorApplication.isPlayingOrWillChangePlaymode || !ShouldShowAutomatically) return;
            EditorPrefs.SetString(ShownVersionKey, Liquid2DAboutWindow.Version);
            Open();
        }

        /// <summary>
        /// 打开欢迎窗口。
        /// Opens the welcome window.
        /// ウェルカムウィンドウを開きます。
        /// </summary>
        [MenuItem("Tools/Liquid 2D Simulation/Welcome")]
        public static void Open()
        {
            GetWindow<Liquid2DWelcomeWindow>(true, Title).minSize = new Vector2(420f, 440f);
        }

        private static string Title => L("欢迎使用 Liquid 2D Simulation", "Welcome to Liquid 2D Simulation", "Liquid 2D Simulation へようこそ");

        private static readonly SystemLanguage[] _languages =
            { SystemLanguage.Unknown, SystemLanguage.Chinese, SystemLanguage.English, SystemLanguage.Japanese };

        private void OnEnable()
        {
            // Also runs after the script reload that a language change triggers.
            titleContent = new GUIContent(Title);
            FindSampleScenes();
        }

        private void OnFocus() => FindSampleScenes();

        private void FindSampleScenes()
        {
            // Store package: <package>/Samples/…; Git URL install: Package Manager imports into Assets/Samples/Liquid 2D Simulation/….
            _sampleScenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.Contains("/Liquid2DSimulation/Samples/") || p.StartsWith("Assets/Samples/Liquid 2D Simulation/"))
                .OrderBy(p => p)
                .ToList();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField($"Liquid 2D Simulation {Liquid2DAboutWindow.Version}", EditorStyles.boldLabel);
            DrawLanguagePopup();
            EditorGUILayout.HelpBox(L(
                "基于 SPH 的 2D 流体模拟与 URP 2D 渲染。建议按下面的顺序上手：先运行配置向导，再打开示例场景。",
                "SPH-based 2D liquid simulation with URP 2D rendering. To get started, run the setup wizard first, then open a sample scene.",
                "SPH ベースの 2D 流体シミュレーションと URP 2D 描画。まずセットアップウィザードを実行し、次にサンプルシーンを開いてください。"),
                MessageType.None);

            Section(L("1. 配置向导", "1. Setup Wizard", "1. セットアップウィザード"));
            EditorGUILayout.LabelField(L(
                "检查并修复 URP 渲染器（2D Renderer 或 Universal Renderer）、Liquid2DFeature 和渲染层的配置。导入新工程后渲染层失效的问题也在这里修复。",
                "Checks and fixes the URP renderer (2D Renderer or Universal Renderer), Liquid2DFeature and rendering layers, including rendering layers lost after importing into a new project.",
                "URP のレンダラー（2D Renderer または Universal Renderer）、Liquid2DFeature、レンダリングレイヤーの設定をチェックして修正します。新しいプロジェクトへのインポート後にレンダリングレイヤーが失われる問題もここで修正できます。"),
                EditorStyles.wordWrappedLabel);
            if (GUILayout.Button(L("打开配置向导", "Open Setup Wizard", "セットアップウィザードを開く"))) Liquid2DSetupWizard.Open();

            Section(L("2. 示例场景", "2. Sample Scenes", "2. サンプルシーン"));
            if (_sampleScenes.Count == 0)
            {
                EditorGUILayout.HelpBox(L(
                    "没有找到示例场景。用 Git URL 安装的，请在 Window → Package Manager → Liquid 2D Simulation → Samples 中导入。",
                    "No sample scenes found. If you installed via Git URL, import them from Window → Package Manager → Liquid 2D Simulation → Samples.",
                    "サンプルシーンが見つかりません。Git URL でインストールした場合は、Window → Package Manager → Liquid 2D Simulation → Samples からインポートしてください。"),
                    MessageType.Info);
            }
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                foreach (var path in _sampleScenes)
                {
                    if (GUILayout.Button(System.IO.Path.GetFileNameWithoutExtension(path))
                        && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        EditorSceneManager.OpenScene(path);
                }
            }

            Section(L("3. 文档", "3. Documentation", "3. ドキュメント"));
            if (GUILayout.Button(L("使用文档（GitHub）", "Documentation (GitHub)", "ドキュメント（GitHub）")))
                Application.OpenURL(Liquid2DAboutWindow.GithubUrl + L("/blob/main/README.md", "/blob/main/README_EN.md", "/blob/main/README_JA.md"));

            Section(L("4. 支持", "4. Support", "4. サポート"));
            EditorGUILayout.LabelField(L(
                "Bug 与功能建议请提到 GitHub Issues；购买、授权等不便公开的事请发邮件。",
                "Report bugs and request features on GitHub Issues; email us about purchases, licenses and other private matters.",
                "不具合報告・機能要望は GitHub Issues へ。購入・ライセンスなど公開しにくい件はメールでどうぞ。"),
                EditorStyles.wordWrappedLabel);
            if (GUILayout.Button(L("问题反馈（GitHub Issues）", "Report an Issue (GitHub Issues)", "不具合報告（GitHub Issues）")))
                Application.OpenURL(Liquid2DAboutWindow.GithubUrl + "/issues");
            using (new EditorGUILayout.HorizontalScope())
            {
                // Selectable so it can be copied when no mail client handles mailto:.
                EditorGUILayout.SelectableLabel(_supportEmail, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                if (GUILayout.Button(L("发邮件", "Send Email", "メールを送る"), GUILayout.Width(100)))
                    Application.OpenURL("mailto:" + _supportEmail);
            }

            Section("Pro");
            Liquid2DAboutWindow.DrawProSection();

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            ShowAtStartup = EditorGUILayout.ToggleLeft(L("升级后显示", "Show after updates", "アップデート後に表示"), ShowAtStartup);
            EditorGUILayout.LabelField(L(
                "随时可从 Tools/Liquid 2D Simulation/Welcome 打开此窗口。",
                "You can open this window at any time from Tools/Liquid 2D Simulation/Welcome.",
                "このウィンドウは Tools/Liquid 2D Simulation/Welcome からいつでも開けます。"),
                EditorStyles.wordWrappedMiniLabel);
        }

        private static void DrawLanguagePopup()
        {
            string[] names = { L("跟随系统", "Follow System", "システムに従う"), "中文", "English", "日本語" };
            int current = Mathf.Max(0, System.Array.IndexOf(_languages, EditorLanguage));
            // A change reloads scripts, which must not happen in the middle of Play mode.
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                // The label stays trilingual so it can be found whatever language is shown.
                int picked = EditorGUILayout.Popup(new GUIContent("语言 / Language / 言語", L(
                        "Liquid2D 编辑器界面的语言，本机所有工程共用。切换后会重新加载脚本，Inspector 的 tooltip 随之切换。",
                        "Language of the Liquid2D editor UI, shared by all projects on this machine. Changing it reloads scripts so that Inspector tooltips switch too.",
                        "Liquid2D エディタ UI の言語。このマシンの全プロジェクトで共用します。切り替えるとスクリプトを再読み込みし、Inspector のツールチップも切り替わります。")),
                    current, names);
                if (picked != current) EditorLanguage = _languages[picked];
            }
        }

        private static void Section(string title)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }
    }
}
