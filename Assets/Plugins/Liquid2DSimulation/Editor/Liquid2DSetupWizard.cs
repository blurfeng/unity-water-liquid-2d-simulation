using System.Collections.Generic;
using System.Linq;
using Fs.Liquid2D.Volumes;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Fs.Liquid2D.Editor.Liquid2DEditorUtility;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// 一键配置向导（菜单 Tools/Liquid 2D Simulation/Setup Wizard）：检查 URP 的 2D Renderer 或 Universal Renderer、Liquid2DFeature、渲染层，
    /// 以及当前打开场景中的相机与 Volume；列出问题并可一键修复，执行前先列出将要修改的内容，经确认后才修改。
    /// Setup wizard (menu Tools/Liquid 2D Simulation/Setup Wizard): checks the URP 2D Renderer or Universal Renderer, Liquid2DFeature,
    /// rendering layers, and the cameras and Volumes in the open scenes; lists the problems and fixes them in one click,
    /// listing the changes for confirmation before anything is modified.
    /// セットアップウィザード（メニュー Tools/Liquid 2D Simulation/Setup Wizard）：URP の 2D Renderer または Universal Renderer、Liquid2DFeature、
    /// レンダリングレイヤー、開いているシーンのカメラと Volume をチェックし、問題を一覧表示してワンクリックで修正します。
    /// 変更内容は実行前に確認します。
    /// </summary>
    public class Liquid2DSetupWizard : EditorWindow
    {
        private class Check
        {
            public MessageType Type;
            public string Message;
            public string FixLabel;
            public System.Action Fix;
            // Not part of "Fix All": it changes something the user may have set on purpose.
            public bool Manual;
        }

#if UNITY_6000_0_OR_NEWER
        private const string _layerSettingsLocation = "Project Settings → Tags and Layers → Rendering Layers";
#else
        private const string _layerSettingsLocation = "Project Settings → Graphics → URP Global Settings → Rendering Layers (3D)";
#endif

        private readonly List<Check> _checks = new List<Check>();
        private Vector2 _scroll;

        /// <summary>
        /// 打开配置向导。
        /// Opens the setup wizard.
        /// セットアップウィザードを開きます。
        /// </summary>
        [MenuItem("Tools/Liquid 2D Simulation/Setup Wizard")]
        public static void Open()
        {
            GetWindow<Liquid2DSetupWizard>(false, Title).minSize = new Vector2(420f, 320f);
        }

        private static string Title => L("Liquid 2D 配置向导", "Liquid 2D Setup", "Liquid 2D セットアップ");

        private void OnEnable()
        {
            // Also runs after the script reload that a language change triggers.
            titleContent = new GUIContent(Title);
            Scan();
        }
        private void OnFocus() => Scan();

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(L(
                "检查当前项目的流体渲染配置。有「修复」按钮的项可以一键修复，执行前会列出将要修改的内容，确认后才执行。相机和停用的 Feature 要逐个修复，「全部修复」不改它们。相机和 Volume 只检查当前打开的场景。",
                "Checks this project's liquid rendering setup. Items with a Fix button can be fixed in one click; the changes are listed for your confirmation first. Cameras and disabled Features are fixed one at a time: \"Fix All\" leaves them alone. Cameras and Volumes are checked in the open scenes only.",
                "このプロジェクトの流体描画設定をチェックします。「修正」ボタンのある項目はワンクリックで修正でき、実行前に変更内容を確認します。カメラと無効な Feature は一つずつ修正します（「すべて修正」の対象外）。カメラと Volume は開いているシーンのみチェックします。"),
                MessageType.None);

            // Scene changes made in Play mode would be lost on exit.
            bool playing = EditorApplication.isPlayingOrWillChangePlaymode;
            if (playing)
            {
                EditorGUILayout.HelpBox(L("Play 模式中不能修复，请先退出 Play 模式。", "Fixes are disabled in Play mode.",
                    "Play モード中は修正できません。"), MessageType.Warning);
            }

            List<Check> toApply = null;
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var check in _checks)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(check.Fix == null ? check.Message : $"{check.Message}\n→ {check.FixLabel}", check.Type);
                    using (new EditorGUI.DisabledScope(playing))
                    {
                        if (check.Fix != null && GUILayout.Button(L("修复", "Fix", "修正"), GUILayout.Width(70f)))
                            toApply = new List<Check> { check };
                    }
                }
            }
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(L("重新检查", "Refresh", "再チェック"))) Scan();
                var fixes = _checks.FindAll(c => c.Fix != null && !c.Manual);
                using (new EditorGUI.DisabledScope(playing || fixes.Count == 0))
                {
                    if (GUILayout.Button(L("全部修复", "Fix All", "すべて修正"))) toApply = fixes;
                }
            }

            if (toApply != null)
            {
                // The dialog is modal and the fixes rebuild the list being drawn, so run them after this GUI pass.
                EditorApplication.delayCall += () => { if (this) Apply(toApply); };
            }
        }

        private void Apply(List<Check> checks)
        {
            string list = "• " + string.Join("\n• ", checks.Select(c => c.FixLabel));
            if (!EditorUtility.DisplayDialog(Title, string.Format(L(
                        "将进行以下修改：\n\n{0}\n\n项目设置和资源会立即保存；场景里的修改需要你自己保存。",
                        "The following changes will be made:\n\n{0}\n\nProject settings and assets are saved immediately; save scene changes yourself.",
                        "次の変更を行います：\n\n{0}\n\nプロジェクト設定とアセットはすぐに保存されます。シーンの変更はご自身で保存してください。"), list),
                    L("执行", "Apply", "実行"), L("取消", "Cancel", "キャンセル")))
                return;

            foreach (var check in checks) check.Fix();
            AssetDatabase.SaveAssets();
            Scan();
            Repaint();
        }

        private void Add(MessageType type, string message, string fixLabel = null, System.Action fix = null, bool manual = false)
        {
            _checks.Add(new Check { Type = type, Message = message, FixLabel = fixLabel, Fix = fix, Manual = manual });
        }

        private void Scan()
        {
            _checks.Clear();

            var urpAsset = GetCurrentUrpAsset();
            if (!urpAsset)
            {
                Add(MessageType.Error, L(
                    "没有启用 URP。本插件需要 URP（2D Renderer 或 Universal Renderer），请在 Project Settings → Graphics 中指定 URP 资产。",
                    "URP is not active. This plugin needs URP (2D Renderer or Universal Renderer): assign a URP asset in Project Settings → Graphics.",
                    "URP が有効ではありません。本プラグインには URP（2D Renderer または Universal Renderer）が必要です。Project Settings → Graphics で URP アセットを指定してください。"));
                return;
            }
            Add(MessageType.None, "✓ " + string.Format(L("URP 资产：{0}", "URP asset: {0}", "URP アセット：{0}"), urpAsset.name));
            var liquidTags = SceneLiquidTags();
            CheckQualityLevels(urpAsset, liquidTags);

            var renderers = GetRendererDataArray(urpAsset, out int defaultIndex);
            int liquidIndex = FindLiquidRendererIndex(renderers, defaultIndex);
            if (liquidIndex < 0)
            {
                Add(MessageType.Error, string.Format(L(
                    "URP 资产 {0} 里没有 2D Renderer 或 Universal Renderer。请用 Create → Rendering → URP 2D Renderer（或 URP Universal Renderer）创建一个，加进该资产的 Renderer List 并设为默认。",
                    "URP asset {0} has no 2D Renderer or Universal Renderer. Create one with Create → Rendering → URP 2D Renderer (or URP Universal Renderer), add it to the asset's Renderer List and set it as the default.",
                    "URP アセット {0} に 2D Renderer も Universal Renderer もありません。Create → Rendering → URP 2D Renderer（または URP Universal Renderer）で作成し、Renderer List に追加してデフォルトに設定してください。"),
                    urpAsset.name));
                return;
            }
            var liquidRenderer = renderers[liquidIndex];
            string rendererType = IsRenderer2D(liquidRenderer) ? "2D Renderer" : "Universal Renderer";
            Add(MessageType.None, "✓ " + string.Format(liquidIndex == defaultIndex
                ? L("{1}：{0}（默认 Renderer）", "{1}: {0} (default)", "{1}：{0}（デフォルト）")
                : L("{1}：{0}（不是默认 Renderer，相机要指定它）", "{1}: {0} (not the default; cameras must be set to it)",
                    "{1}：{0}（デフォルトではないため、カメラでの指定が必要）"), liquidRenderer.name, rendererType));

            bool layersReady = CheckRenderingLayers(out bool layersMissing);
            // Mask fixes create missing layers on the way, so their confirmation text has to say so.
            string layerNote = layersMissing
                ? L("（会一并创建缺少的渲染层）", " (also creates the missing rendering layers)", "（不足しているレンダリングレイヤーも作成）")
                : "";
            CheckFeatures(liquidRenderer, layersReady, layerNote);
            // With no Feature at all, CheckFeatures has already said so.
            var missingTags = HasLiquidFeature(liquidRenderer) ? MissingTags(urpAsset, liquidTags) : new List<string>();
            if (missingTags.Count > 0)
                Add(MessageType.Warning, string.Format(L(
                    "打开的场景里有喷射器使用 NameTag 为 {0} 的液体，但 {1} 上没有同名的 Liquid2DFeature，这些液体不会被渲染。请在 {1} 上添加同名的 Liquid2DFeature，或改描述符的 NameTag。",
                    "Spawners in the open scenes use liquids with NameTag {0}, but {1} has no Liquid2DFeature with that NameTag, so those liquids are not rendered. Add one to {1}, or change the descriptor's NameTag.",
                    "開いているシーンのスポナーが NameTag {0} の液体を使っていますが、{1} に同名の Liquid2DFeature がないため描画されません。{1} に同名の Liquid2DFeature を追加するか、記述子の NameTag を変更してください。"),
                    string.Join(", ", missingTags), liquidRenderer.name));
            CheckCameras(renderers, defaultIndex, liquidIndex);
            CheckVolumes();

            Add(MessageType.Info, string.Format(L(
                "还需要手动做：给阻挡物的 SpriteRenderer → Additional Settings → Rendering Layer Mask 勾选 {0}，遮挡物勾选 {1}。要在物理上挡住流体，还需要加 Liquid2DCollider。",
                "Still manual: tick {0} in the obstructors' SpriteRenderer → Additional Settings → Rendering Layer Mask, and {1} for occluders. To block the flow physically, also add a Liquid2DCollider.",
                "手動で行う作業：障害物の SpriteRenderer → Additional Settings → Rendering Layer Mask で {0} を、遮蔽物は {1} をチェックします。流れを物理的に止めるには Liquid2DCollider も追加してください。"),
                ObstructorLayerName, OccluderLayerName));
        }

        private void CheckQualityLevels(RenderPipelineAsset current, List<string> liquidTags)
        {
            var others = new List<string>();
            var configured = new List<string>();
            var untagged = new List<string>();
            var levels = QualitySettings.names;
            for (int i = 0; i < levels.Length; i++)
            {
                var asset = QualitySettings.GetRenderPipelineAssetAt(i);
                if (!asset) asset = GraphicsSettings.defaultRenderPipeline;
                if (asset == current) continue;
                // Levels already set up by an earlier run on that level no longer warn, so the warning can be cleared.
                var urp = asset as UniversalRenderPipelineAsset;
                if (!IsConfigured(urp)) { others.Add(levels[i]); continue; }
                var missing = MissingTags(urp, liquidTags);
                if (missing.Count == 0) configured.Add(levels[i]);
                else untagged.Add($"{levels[i]} ({asset.name}): {string.Join(", ", missing)}");
            }
            if (configured.Count > 0)
                Add(MessageType.None, "✓ " + string.Format(L(
                    "质量等级 {0} 的渲染管线资产已配置好 Liquid2DFeature",
                    "Quality level(s) {0}: their render pipeline asset already has Liquid2DFeature set up",
                    "品質レベル {0} のレンダーパイプラインアセットは Liquid2DFeature 設定済み"), string.Join(", ", configured)));
            if (untagged.Count > 0)
                Add(MessageType.Warning, string.Format(L(
                    "这些质量等级缺少打开的场景里用到的液体的 Liquid2DFeature，切到这些等级（或在用它们的平台上）看不到对应的液体。请给相机在这些等级下使用的 Renderer 添加同 NameTag 的 Liquid2DFeature：\n{0}",
                    "These quality levels lack a Liquid2DFeature for liquids used in the open scenes, so those liquids are invisible on these levels (and on platforms that use them). Add Liquid2DFeatures with these NameTags to the renderers that the cameras use on these levels:\n{0}",
                    "次の品質レベルには、開いているシーンで使う液体の Liquid2DFeature がなく、そのレベル（およびそれを使うプラットフォーム）では液体が表示されません。これらのレベルでカメラが使う Renderer に同じ NameTag の Liquid2DFeature を追加してください：\n{0}"),
                    string.Join("\n", untagged)));
            if (others.Count == 0) return;

            Add(MessageType.Warning, string.Format(L(
                "质量等级 {0} 使用其他渲染管线资产，向导只配置当前的 {1}。请在 Project Settings → Quality 切换到这些质量等级，再运行一次向导。",
                "Quality level(s) {0} use another render pipeline asset; the wizard only configures the current one, {1}. Switch to those levels in Project Settings → Quality and run the wizard again.",
                "品質レベル {0} は別のレンダーパイプラインアセットを使用しています。ウィザードは現在の {1} のみ設定します。Project Settings → Quality でそのレベルに切り替え、もう一度実行してください。"),
                string.Join(", ", others), current.name));
        }

        // Same bar CheckFeatures sets for the current asset: its liquid renderer has enabled Liquid2DFeatures with no Nothing mask.
        private static bool IsConfigured(UniversalRenderPipelineAsset asset)
        {
            if (!asset) return false;
            var renderers = GetRendererDataArray(asset, out int defaultIndex);
            int index = FindLiquidRendererIndex(renderers, defaultIndex);
            if (index < 0) return false;
            var features = renderers[index].rendererFeatures.OfType<Liquid2DFeature>().ToList();
            return features.Count > 0 && features.All(f => f.isActive && (f.RenderFeatureSettings == null || DescribeEmptyMasks(f.RenderFeatureSettings) == null));
        }

        // NameTags of the liquids the spawners in the open scenes use. Untagged liquid is drawn by every Feature, so it is left out.
        private static List<string> SceneLiquidTags()
        {
            var tags = new List<string>();
            void Add(Liquid2DParticleDescriptor descriptor)
            {
                string tag = descriptor ? descriptor.RenderSettings?.NameTag : null;
                if (!string.IsNullOrEmpty(tag) && !tags.Contains(tag)) tags.Add(tag);
            }

            foreach (var spawner in FindObjectsByType<Liquid2DSpawner>(FindObjectsSortMode.None))
                foreach (var config in spawner.LiquidParticles)
                    Add(config?.Descriptor);
            foreach (var spawner in FindObjectsByType<Liquid2DRegionSpawner>(FindObjectsSortMode.None))
            {
                using var so = new SerializedObject(spawner);
                var regions = so.FindProperty("spawnRegions");
                for (int i = 0; i < regions.arraySize; i++)
                {
                    // Same choice as Liquid2DRegionSpawner.ResolveConfigs: the region's own list if overridden and not empty, else the shared one.
                    var region = regions.GetArrayElementAtIndex(i);
                    var list = region.FindPropertyRelative(nameof(Liquid2DSpawnRegion.Particles));
                    if (!region.FindPropertyRelative(nameof(Liquid2DSpawnRegion.OverrideParticles)).boolValue || list.arraySize == 0) list = so.FindProperty("particles");
                    for (int j = 0; j < list.arraySize; j++)
                        Add(list.GetArrayElementAtIndex(j).FindPropertyRelative(nameof(Liquid2DParticleConfig.Descriptor)).objectReferenceValue as Liquid2DParticleDescriptor);
                }
            }
            return tags;
        }

        // The tags with no Liquid2DFeature on a renderer the open scenes' cameras use with this asset. The current asset's liquid renderer counts
        // too: a camera that does not use it is reported on its own.
        // Unticked Features count as present here: they are reported on their own.
        private static List<string> MissingTags(UniversalRenderPipelineAsset asset, List<string> tags)
        {
            var renderers = GetRendererDataArray(asset, out int defaultIndex);
            var inUse = new HashSet<int>();
            foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (TryGetRendererIndex(camera, renderers, defaultIndex, out int index)) inUse.Add(index);
            if (inUse.Count == 0 || asset == GetCurrentUrpAsset()) inUse.Add(FindLiquidRendererIndex(renderers, defaultIndex));
            var present = inUse.Where(i => i >= 0 && i < renderers.Length && renderers[i])
                .SelectMany(i => renderers[i].rendererFeatures.OfType<Liquid2DFeature>()).Select(f => f.NameTag).ToList();
            return tags.Where(t => !present.Contains(t)).ToList();
        }

        // Returns whether both liquid layers exist or can be created, i.e. whether mask fixes can be offered.
        private bool CheckRenderingLayers(out bool layersMissing)
        {
            layersMissing = false;
            var names = GetRenderingLayerNames();
            if (names == null)
            {
                Add(MessageType.Error, L(
                    "找不到 URP Global Settings 资产，无法读取渲染层。请打开 Project Settings → Graphics → URP Global Settings，让 URP 创建它。",
                    "The URP Global Settings asset is missing, so the rendering layers cannot be read. Open Project Settings → Graphics → URP Global Settings to let URP create it.",
                    "URP Global Settings アセットがないため、レンダリングレイヤーを読み取れません。Project Settings → Graphics → URP Global Settings を開いて URP に作成させてください。"));
                return false;
            }

            // Indices of the existing layers, or of the slots they would be created in.
            bool ready = EnsureLiquidRenderingLayers(false, out int obstructor, out int occluder);
            var layers = new[] { (Name: ObstructorLayerName, Index: obstructor), (Name: OccluderLayerName, Index: occluder) };
            var missing = layers.Where(l => !names.Contains(l.Name)).ToList();
            layersMissing = missing.Count > 0;
            string layerFormat = L("{0}（第 {1} 层）", "{0} (layer {1})", "{0}（レイヤー {1}）");
            string Describe((string Name, int Index) l) => string.Format(layerFormat, l.Name, l.Index);

            if (missing.Count == 0)
            {
                Add(MessageType.None, "✓ " + L("渲染层：", "Rendering layers: ", "レンダリングレイヤー：") +
                    string.Join(", ", layers.Select(Describe)));
            }
            else if (!ready)
            {
                Add(MessageType.Error, string.Format(L(
                    "没有空余的渲染层，无法创建 {0}。请在 {1} 中腾出位置。",
                    "No free rendering layer for {0}. Free one in {1}.",
                    "{0} を作成する空きレンダリングレイヤーがありません。{1} で空きを作ってください。"),
                    string.Join(", ", missing.Select(l => l.Name)), _layerSettingsLocation));
            }
            else
            {
                Add(MessageType.Warning,
                    string.Format(L(
                        "缺少渲染层 {0}。示例场景和 Liquid2DFeature 用它们标记阻挡物和遮挡物；层没有名字时，Inspector 里选不到（显示为 Unnamed Layer）。",
                        "Missing rendering layer(s) {0}. The samples and Liquid2DFeature use them to mark obstructors and occluders; unnamed layers cannot be picked in the Inspector (they show as Unnamed Layer).",
                        "レンダリングレイヤー {0} がありません。サンプルと Liquid2DFeature は障害物・遮蔽物の指定に使います。名前のないレイヤーは Inspector で選べません（Unnamed Layer と表示）。"),
                        string.Join(", ", missing.Select(l => l.Name))),
                    string.Format(L("在 {0} 中创建渲染层：{1}", "Create rendering layer(s) in {0}: {1}", "{0} にレンダリングレイヤーを作成：{1}"),
                        _layerSettingsLocation, string.Join(", ", missing.Select(Describe))),
                    () => EnsureLiquidRenderingLayers(true, out _, out _));
            }
            return ready;
        }

        private void CheckFeatures(ScriptableRendererData renderer, bool layersReady, string layerNote)
        {
            var features = renderer.rendererFeatures.OfType<Liquid2DFeature>().ToList();
            if (features.Count == 0)
            {
                Add(MessageType.Warning,
                    string.Format(L("{0} 上没有 Liquid2DFeature，流体不会被渲染。", "{0} has no Liquid2DFeature, so liquid is not rendered.",
                        "{0} に Liquid2DFeature がないため、流体が描画されません。"), renderer.name),
                    layersReady
                        ? string.Format(L("在 {0} 上添加 Liquid2DFeature（NameTag「Liquid2D」，阻挡层 {1}，遮挡层 {2}）",
                            "Add a Liquid2DFeature to {0} (NameTag \"Liquid2D\", obstructor layer {1}, occluder layer {2})",
                            "{0} に Liquid2DFeature を追加（NameTag「Liquid2D」、障害物レイヤー {1}、遮蔽レイヤー {2}）"),
                            renderer.name, ObstructorLayerName, OccluderLayerName) + layerNote
                        : string.Format(L("在 {0} 上添加 Liquid2DFeature（NameTag「Liquid2D」）",
                            "Add a Liquid2DFeature to {0} (NameTag \"Liquid2D\")", "{0} に Liquid2DFeature を追加（NameTag「Liquid2D」）"),
                            renderer.name),
                    () =>
                    {
                        var feature = AddLiquid2DFeature(renderer);
                        if (feature && layersReady) FillEmptyMasks(feature, feature.RenderFeatureSettings);
                    });
                return;
            }

            CheckDisabledFeatures(renderer);
            foreach (var feature in features)
            {
                var settings = feature.RenderFeatureSettings;
                if (!feature.isActive || settings == null) continue;

                string emptyMasks = DescribeEmptyMasks(settings);
                if (emptyMasks == null)
                {
                    Add(MessageType.None, "✓ " + string.Format(L("Liquid2DFeature「{0}」：阻挡 / 遮挡层已设置",
                        "Liquid2DFeature \"{0}\": obstructor / occluder layers set", "Liquid2DFeature「{0}」：障害物 / 遮蔽レイヤー設定済み"),
                        feature.NameTag));
                    continue;
                }
                if (!layersReady) continue;

                Add(MessageType.Warning,
                    string.Format(L(
                        "Liquid2DFeature「{0}」的阻挡或遮挡层掩码为 Nothing，对应的物体不会挡住或盖住流体。",
                        "Liquid2DFeature \"{0}\" has an obstructor or occluder mask set to Nothing, so those objects will not block or cover the liquid.",
                        "Liquid2DFeature「{0}」の障害物または遮蔽マスクが Nothing のため、該当オブジェクトが流体を遮ったり覆ったりしません。"),
                        feature.NameTag),
                    string.Format(L("设置 Liquid2DFeature「{0}」：{1}", "Set on Liquid2DFeature \"{0}\": {1}", "Liquid2DFeature「{0}」に設定：{1}"),
                        feature.NameTag, emptyMasks) + layerNote,
                    () => FillEmptyMasks(feature, settings));
            }
        }

        private void CheckDisabledFeatures(ScriptableRendererData renderer)
        {
            foreach (var feature in renderer.rendererFeatures.OfType<Liquid2DFeature>().Where(f => !f.isActive))
            {
                Add(MessageType.Warning,
                    string.Format(L("{1} 上的 Liquid2DFeature「{0}」被取消了勾选，它的流体不会被渲染。",
                        "Liquid2DFeature \"{0}\" on {1} is unticked, so its liquid is not rendered.",
                        "{1} の Liquid2DFeature「{0}」のチェックが外れているため、その流体は描画されません。"), feature.NameTag, renderer.name),
                    string.Format(L("勾选 {1} 上的 Liquid2DFeature「{0}」", "Enable Liquid2DFeature \"{0}\" on {1}",
                        "{1} の Liquid2DFeature「{0}」を有効にする"), feature.NameTag, renderer.name),
                    () =>
                    {
                        Undo.RecordObject(feature, "Enable Liquid2DFeature");
                        feature.SetActive(true);
                        EditorUtility.SetDirty(feature);
                    }, manual: true);
            }
        }

        private void CheckCameras(ScriptableRendererData[] renderers, int defaultIndex, int liquidIndex)
        {
            var liquidRenderer = renderers[liquidIndex];
            // -1 = "Default Renderer", which keeps following the URP asset's default.
            int targetIndex = liquidIndex == defaultIndex ? -1 : liquidIndex;
            var cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            var ok = new List<string>();
            // Renderers already checked for disabled features (the liquid renderer is done in CheckFeatures).
            var checkedRenderers = new HashSet<ScriptableRendererData> { liquidRenderer };

            foreach (var camera in cameras)
            {
                if (!TryGetRendererIndex(camera, renderers, defaultIndex, out int index)) continue;
                var renderer = index >= 0 && index < renderers.Length ? renderers[index] : null;
                if (index == liquidIndex || HasLiquidFeature(renderer))
                {
                    ok.Add(camera.name);
                    if (renderer && checkedRenderers.Add(renderer)) CheckDisabledFeatures(renderer);
                    continue;
                }

                Add(MessageType.Warning,
                    string.Format(L(
                        "相机「{0}」用的 Renderer {1} 上没有 Liquid2DFeature，这个相机看不到流体。",
                        "Camera \"{0}\" uses renderer {1}, which has no Liquid2DFeature, so it will not show liquid.",
                        "カメラ「{0}」が使う Renderer {1} に Liquid2DFeature がないため、流体が映りません。"),
                        camera.name, renderer ? renderer.name : "-"),
                    string.Format(L("把相机「{0}」的 Renderer 改为 {1}", "Set the renderer of camera \"{0}\" to {1}",
                        "カメラ「{0}」の Renderer を {1} に変更"), camera.name, liquidRenderer.name),
                    () => SetCameraRenderer(camera, targetIndex), manual: true);
            }

            if (cameras.Length == 0)
            {
                Add(MessageType.Info, L("当前打开的场景中没有相机。", "No cameras in the open scenes.", "開いているシーンにカメラがありません。"));
            }
            else if (ok.Count > 0)
            {
                Add(MessageType.None, "✓ " + string.Format(L("相机 {0}：Renderer 正确", "Camera(s) {0}: renderer OK",
                    "カメラ {0}：Renderer OK"), string.Join(", ", ok)));
            }
        }

        // The renderer a camera uses; false for Overlay cameras, which draw on top of a base camera and are not given the liquid renderer.
        private static bool TryGetRendererIndex(Camera camera, ScriptableRendererData[] renderers, int defaultIndex, out int index)
        {
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            index = data ? new SerializedObject(data).FindProperty("m_RendererIndex")?.intValue ?? -1 : -1;
            // URP falls back to the default renderer for -1 and for invalid indices.
            if (index < 0 || index >= renderers.Length || !renderers[index]) index = defaultIndex;
            return !data || data.renderType == CameraRenderType.Base;
        }

        private void CheckVolumes()
        {
            var featureTags = GetAllFeatureNameTags();
            var seen = new HashSet<Liquid2DVolume>();

            foreach (var volume in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                var profile = volume.sharedProfile;
                // Only an active component with an overridden data list replaces Feature settings (Liquid2DVolume.ResolveSettings).
                if (!profile || !profile.TryGet<Liquid2DVolume>(out var component) || !seen.Add(component) || !component.active ||
                    (component.IsActive.overrideState && !component.IsActive.value) ||
                    !component.Liquid2DVolumeDataList.overrideState || component.Liquid2DVolumeDataList.value == null)
                    continue;

                foreach (var entry in component.Liquid2DVolumeDataList.value)
                {
                    if (entry == null || !entry.IsActive) continue;

                    if (!string.IsNullOrEmpty(entry.NameTag) && !featureTags.Contains(entry.NameTag))
                    {
                        Add(MessageType.Warning, string.Format(L(
                            "Volume Profile「{0}」里 NameTag 为「{1}」的 Liquid2D 条目没有对应的 Liquid2DFeature，不会生效。",
                            "The Liquid2D entry with NameTag \"{1}\" in Volume Profile \"{0}\" matches no Liquid2DFeature and has no effect.",
                            "Volume Profile「{0}」の NameTag「{1}」の Liquid2D エントリは、対応する Liquid2DFeature がないため効果がありません。"),
                            profile.name, entry.NameTag));
                    }
                }
            }
        }

        // "Field → layer" for each mask that is Nothing; null when both are set (masks on other layers are kept as intentional).
        private static string DescribeEmptyMasks(Liquid2DRenderFeatureSettings settings)
        {
            uint obstructor = settings.ObstructorRenderingLayerMask;
            uint occluder = settings.OccluderRenderingLayerMask;
            var parts = new List<string>();
            if (obstructor == 0) parts.Add($"Obstructor Rendering Layer Mask → {ObstructorLayerName}");
            if (occluder == 0) parts.Add($"Occluder Rendering Layer Mask → {OccluderLayerName}");
            return parts.Count > 0 ? string.Join(", ", parts) : null;
        }

        private static void FillEmptyMasks(Object owner, Liquid2DRenderFeatureSettings settings)
        {
            if (!owner) return;
            EnsureLiquidRenderingLayers(true, out int obstructor, out int occluder);

            Undo.RecordObject(owner, "Set Liquid2D Rendering Layers");
            uint obstructorMask = settings.ObstructorRenderingLayerMask;
            uint occluderMask = settings.OccluderRenderingLayerMask;
            if (obstructorMask == 0 && obstructor >= 0) settings.ObstructorRenderingLayerMask = 1u << obstructor;
            if (occluderMask == 0 && occluder >= 0) settings.OccluderRenderingLayerMask = 1u << occluder;
            EditorUtility.SetDirty(owner);
        }

        private static void SetCameraRenderer(Camera camera, int rendererIndex)
        {
            if (!camera) return;
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            if (!data) data = Undo.AddComponent<UniversalAdditionalCameraData>(camera.gameObject);

            // SerializedObject records undo, dirties the scene and keeps prefab-instance overrides.
            var so = new SerializedObject(data);
            so.FindProperty("m_RendererIndex").intValue = rendererIndex;
            so.ApplyModifiedProperties();
        }
    }
}
