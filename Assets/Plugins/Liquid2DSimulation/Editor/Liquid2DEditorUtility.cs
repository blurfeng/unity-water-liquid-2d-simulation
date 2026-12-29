using System.Collections.Generic;
using System.Linq;
#if !UNITY_6000_0_OR_NEWER
using System.Reflection;
#endif
using System.Runtime.CompilerServices;
using System.Text;
using Fs.Liquid2D.Localization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// Liquid2D 编辑器通用工具：集中处理对当前项目 URP 资源（Pipeline Asset / RendererData / Feature）的查找与修改，
    /// 供自定义 Inspector 与 Sample 自动化脚本共用，避免重复实现。
    /// Liquid2D editor utilities: centralizes access to the project's URP assets (Pipeline Asset / RendererData /
    /// Feature), shared by custom inspectors and sample automation scripts to avoid duplication.
    /// Liquid2D エディタ共通ユーティリティ：プロジェクトの URP アセット（Pipeline Asset / RendererData / Feature）への
    /// アクセスを集約し、カスタム Inspector とサンプル自動化スクリプトで共用します。
    /// </summary>
    public static class Liquid2DEditorUtility
    {
        /// <summary>
        /// 阻挡层的渲染层名称，用在 Feature 的 Obstructor Rendering Layer Mask 上。
        /// Rendering layer name for obstructors, used by a Feature's Obstructor Rendering Layer Mask.
        /// 障害物用レンダリングレイヤー名。Feature の Obstructor Rendering Layer Mask で使います。
        /// </summary>
        public const string ObstructorLayerName = "LiquidObstructor";

        /// <summary>
        /// 遮挡层的渲染层名称，用在 Feature 的 Occluder Rendering Layer Mask 上。
        /// Rendering layer name for occluders, used by a Feature's Occluder Rendering Layer Mask.
        /// 遮蔽物用レンダリングレイヤー名。Feature の Occluder Rendering Layer Mask で使います。
        /// </summary>
        public const string OccluderLayerName = "LiquidOccluder";

        private const int _maxRenderingLayers = 32;

        /// <summary>
        /// 获取当前生效的 URP 渲染管线资源；非 URP 或未配置时返回 null。
        /// Get the currently active URP pipeline asset; returns null when not using URP or none is configured.
        /// 現在有効な URP パイプラインアセットを取得します。URP 未使用/未設定の場合は null。
        /// </summary>
        public static UniversalRenderPipelineAsset GetCurrentUrpAsset()
        {
            return GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset
                   ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        }

        /// <summary>
        /// 读取 URP 资源的 RendererData 列表（通过 SerializedObject 读取 m_RendererDataList，兼容不同 URP 版本）。
        /// Read the URP asset's RendererData list (via SerializedObject on m_RendererDataList, compatible across URP versions).
        /// URP アセットの RendererData 一覧を取得します（m_RendererDataList を SerializedObject 経由で読み取り）。
        /// </summary>
        public static List<ScriptableRendererData> GetRendererDataList(UniversalRenderPipelineAsset urpAsset)
        {
            var result = new List<ScriptableRendererData>();
            if (!urpAsset) return result;

            var so = new SerializedObject(urpAsset);
            var list = so.FindProperty("m_RendererDataList");
            if (list == null) return result;

            for (int i = 0; i < list.arraySize; i++)
            {
                var data = list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;
                if (data) result.Add(data);
            }

            return result;
        }

        /// <summary>
        /// 在当前 URP 资源的 RendererData 中，查找名称标签与 <paramref name="nameTag"/> 相同的 <see cref="Liquid2DFeature"/>，
        /// 并返回其所在的 RendererData 资源。示例自带的 Renderer 只在它是默认 Renderer、或打开的场景里有相机在用时才算。
        /// Searches the RendererData of the current URP asset for a <see cref="Liquid2DFeature"/> whose name tag equals
        /// <paramref name="nameTag"/>, returning the owning RendererData asset. The samples' own renderers only count while one is
        /// the default renderer or used by a camera in the open scenes.
        /// 現在の URP アセットの RendererData から、名前タグが <paramref name="nameTag"/> と一致する
        /// <see cref="Liquid2DFeature"/> を探し、その RendererData を返します。サンプル付属の Renderer は、デフォルトの場合か、
        /// 開いているシーンのカメラが使っている場合だけ対象になります。
        /// </summary>
        public static bool TryFindFeatureRendererDataByNameTag(
            string nameTag, out ScriptableRendererData rendererData, out Liquid2DFeature feature)
        {
            rendererData = null;
            feature = null;
            if (string.IsNullOrEmpty(nameTag)) return false;

            var urpAsset = GetCurrentUrpAsset();
            if (!urpAsset) return false;

            foreach (var data in FeatureRenderers(urpAsset))
            {
                foreach (var f in data.rendererFeatures)
                {
                    if (f is Liquid2DFeature liquidFeature &&
                        string.Equals(liquidFeature.NameTag, nameTag, System.StringComparison.Ordinal))
                    {
                        rendererData = data;
                        feature = liquidFeature;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 收集当前 URP 资源中 <see cref="Liquid2DFeature"/> 的名称标签（去重、去空）。供「一键修复」下拉使用。
        /// 查找范围与 <see cref="TryFindFeatureRendererDataByNameTag"/> 相同。
        /// Collects the <see cref="Liquid2DFeature"/> name tags in the current URP asset (distinct, non-empty). Used by quick-fix
        /// dropdowns. Looks at the same renderers as <see cref="TryFindFeatureRendererDataByNameTag"/>.
        /// 現在の URP アセット内の <see cref="Liquid2DFeature"/> の名前タグを収集します（重複・空を除外）。
        /// 対象の Renderer は <see cref="TryFindFeatureRendererDataByNameTag"/> と同じです。
        /// </summary>
        public static List<string> GetAllFeatureNameTags()
        {
            var result = new List<string>();
            var urpAsset = GetCurrentUrpAsset();
            if (!urpAsset) return result;

            foreach (var data in FeatureRenderers(urpAsset))
            {
                foreach (var f in data.rendererFeatures)
                {
                    if (f is Liquid2DFeature liquidFeature &&
                        !string.IsNullOrEmpty(liquidFeature.NameTag) &&
                        !result.Contains(liquidFeature.NameTag))
                    {
                        result.Add(liquidFeature.NameTag);
                    }
                }
            }

            return result;
        }

        // 打开过示例的工程里，示例自带的 Renderer 会留在列表里，而用户的相机不用它，它上面的 Feature 不能算数。
        // Opening a sample leaves the samples' own renderer in the list; the user's cameras don't use it, so its Features don't count.
        // サンプルを開くと付属の Renderer が一覧に残るが、ユーザーのカメラは使わないため、その Feature は数えない。
        private static IEnumerable<ScriptableRendererData> FeatureRenderers(UniversalRenderPipelineAsset urpAsset)
        {
            var renderers = GetRendererDataArray(urpAsset, out int defaultIndex);
            for (int i = 0; i < renderers.Length; i++)
            {
                int current = i;
                if (renderers[i] && (i == defaultIndex || !IsSampleRenderer(renderers[i]) ||
                    Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Any(c =>
                        TryGetCameraRendererIndex(c, renderers, defaultIndex, out int index) && index == current)))
                    yield return renderers[i];
            }
        }

        private static bool IsSampleRenderer(ScriptableRendererData rendererData)
        {
            return rendererData.name == "Liquid2DRenderer2D" || rendererData.name == "Liquid2DUniversalRenderer";
        }

        /// <summary>
        /// 若指定 RendererData 尚未加入当前 URP 资源的 RendererData 列表，则添加并保存；返回其在列表中的索引（-1 表示失败）。
        /// Adds the given RendererData to the current URP asset's RendererData list if missing, then saves; returns its
        /// index in the list (-1 on failure).
        /// 指定の RendererData が URP アセットの一覧に無ければ追加・保存し、そのインデックスを返します（失敗時 -1）。
        /// </summary>
        public static int EnsureRendererDataInUrp(ScriptableRendererData rendererData)
        {
            if (!rendererData) return -1;

            var urpAsset = GetCurrentUrpAsset();
            if (!urpAsset) return -1;

            var so = new SerializedObject(urpAsset);
            var list = so.FindProperty("m_RendererDataList");
            if (list == null) return -1;

            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == rendererData)
                    return i;
            }

            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = rendererData;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(urpAsset);
            AssetDatabase.SaveAssets();

            return list.arraySize - 1;
        }

        /// <summary>
        /// 读取 URP 资源的 RendererData 列表并保留索引（空槽为 null，与相机的 Renderer 索引一一对应），同时给出默认 Renderer 的索引。
        /// Reads the URP asset's RendererData list keeping indices (empty slots stay null, matching camera renderer
        /// indices), and returns the default renderer index.
        /// URP アセットの RendererData 一覧をインデックスを保ったまま取得し（空きは null、カメラの Renderer インデックスと一致）、
        /// デフォルト Renderer のインデックスも返します。
        /// </summary>
        public static ScriptableRendererData[] GetRendererDataArray(UniversalRenderPipelineAsset urpAsset, out int defaultIndex)
        {
            defaultIndex = 0;
            if (!urpAsset) return new ScriptableRendererData[0];

            var so = new SerializedObject(urpAsset);
            var defaultProp = so.FindProperty("m_DefaultRendererIndex");
            if (defaultProp != null) defaultIndex = defaultProp.intValue;
            var list = so.FindProperty("m_RendererDataList");
            if (list == null) return new ScriptableRendererData[0];

            var result = new ScriptableRendererData[list.arraySize];
            for (int i = 0; i < result.Length; i++)
                result[i] = list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;
            return result;
        }

        /// <summary>
        /// 流体所用 Renderer 的索引，只考虑 2D Renderer 和 Universal Renderer。默认 Renderer 是 2D Renderer 或带 Liquid2DFeature 时用它；
        /// 否则用第一个带 Liquid2DFeature 的（示例自带的除外），再退到默认 Renderer、列表中第一个。没有则返回 -1。
        /// Index of the renderer used for liquid, considering only 2D Renderers and Universal Renderers. The default renderer if it is a
        /// 2D Renderer or has a Liquid2DFeature; else the first one that has a Liquid2DFeature (the samples' own renderers excluded),
        /// then the default renderer, then the first in the list. -1 if there is none.
        /// 流体に使う Renderer のインデックス。2D Renderer と Universal Renderer のみが対象です。デフォルトが 2D Renderer か
        /// Liquid2DFeature を持つ場合はそれ、そうでなければ Liquid2DFeature を持つ最初のもの（サンプル付属を除く）、次にデフォルト、一覧の最初。無い場合は -1。
        /// </summary>
        public static int FindLiquidRendererIndex(ScriptableRendererData[] renderers, int defaultIndex)
        {
            bool defaultOk = defaultIndex >= 0 && defaultIndex < renderers.Length && IsLiquidRenderer(renderers[defaultIndex]);
            // 默认是 2D Renderer 时，场景相机用的就是它，应当配它，不管别处有没有。默认是 Universal 时它常常只给 3D 用。
            // A 2D Renderer default is what the scene's cameras use, so it is the one to set up wherever else the Feature is.
            // A Universal default is often there for 3D only.
            if (defaultOk && (IsRenderer2D(renderers[defaultIndex]) || HasLiquidFeature(renderers[defaultIndex]))) return defaultIndex;
            // 打开过示例的工程里有示例自带的 Renderer，它不是用户自己配置的。
            // Projects that have opened a sample carry the samples' renderers, which are not the user's own setup.
            int configured = System.Array.FindIndex(renderers, r => IsLiquidRenderer(r) && HasLiquidFeature(r) && !IsSampleRenderer(r));
            if (configured >= 0) return configured;
            return defaultOk ? defaultIndex : System.Array.FindIndex(renderers, IsLiquidRenderer);
        }

        /// <summary>
        /// 要给流体配置的 Renderer 的索引。与 <see cref="FindLiquidRendererIndex"/> 相同，只是默认 Renderer 是 Universal Renderer、还没有哪个 Renderer 配好，
        /// 而打开的场景里的相机都用同一个 2D Renderer 或 Universal Renderer 时，返回相机用的那个。
        /// 相机在每个质量等级上用的是同一个索引，配到别的 Renderer 上，相机就看不到液体。
        /// Index of the renderer to set up for liquid. Same as <see cref="FindLiquidRendererIndex"/>, except that when the default renderer is a Universal
        /// Renderer, none is set up yet and the cameras in the open scenes all use the same 2D Renderer or Universal Renderer, that one is returned.
        /// Cameras use the same index on every quality level, so they would not show liquid set up on another renderer.
        /// 流体用に設定する Renderer のインデックス。<see cref="FindLiquidRendererIndex"/> と同じですが、デフォルトが Universal Renderer で、まだどの Renderer も設定されておらず、
        /// 開いているシーンのカメラがすべて同じ 2D Renderer または Universal Renderer を使っている場合は、それを返します。
        /// カメラはどの品質レベルでも同じインデックスを使うため、別の Renderer に設定すると液体が映りません。
        /// </summary>
        public static int FindLiquidRendererIndexForScene(ScriptableRendererData[] renderers, int defaultIndex)
        {
            int found = FindLiquidRendererIndex(renderers, defaultIndex);
            if (found < 0 || IsRenderer2D(renderers[found]) || HasLiquidFeature(renderers[found])) return found;

            int used = -1;
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (!TryGetCameraRendererIndex(camera, renderers, defaultIndex, out int index)) continue;
                if (used >= 0 && index != used) return found;
                used = index;
            }
            // 相机用的已有 Feature 时，它是示例自带的 Renderer（否则上面就选中它了），不替用户配它。
            // One that already has a Feature is a sample's own renderer (or it would have been found above), not the one to set up.
            // すでに Feature があるのはサンプル付属の Renderer（そうでなければ上で選ばれている）なので対象外。
            return used >= 0 && used < renderers.Length && IsLiquidRenderer(renderers[used]) && !HasLiquidFeature(renderers[used]) ? used : found;
        }

        // The renderer a camera uses; false for Overlay cameras, which draw on top of a base camera and are not given the liquid renderer.
        internal static bool TryGetCameraRendererIndex(Camera camera, ScriptableRendererData[] renderers, int defaultIndex, out int index)
        {
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            index = data ? new SerializedObject(data).FindProperty("m_RendererIndex")?.intValue ?? -1 : -1;
            // URP falls back to the default renderer for -1 and for invalid indices.
            if (index < 0 || index >= renderers.Length || !renderers[index]) index = defaultIndex;
            return !data || data.renderType == CameraRenderType.Base;
        }

        internal static bool HasLiquidFeature(ScriptableRendererData rendererData)
        {
            return rendererData && rendererData.rendererFeatures.Exists(f => f is Liquid2DFeature);
        }

        private static bool IsLiquidRenderer(ScriptableRendererData rendererData)
        {
            return IsRenderer2D(rendererData) || rendererData is UniversalRendererData;
        }

        /// <summary>
        /// 是否为 URP 的 2D Renderer（Renderer2DData）。
        /// Whether the renderer is URP's 2D Renderer (Renderer2DData).
        /// URP の 2D Renderer（Renderer2DData）かどうか。
        /// </summary>
        // Matched by name: Renderer2DData is in Unity.RenderPipelines.Universal.2D.Runtime on URP 17 but in the main URP
        // runtime on URP 14, and an asmdef reference would only resolve on one of them.
        public static bool IsRenderer2D(ScriptableRendererData rendererData)
        {
            return rendererData && rendererData.GetType().Name == "Renderer2DData";
        }

        /// <summary>
        /// 给 RendererData 添加一个 Liquid2DFeature（步骤与 URP Inspector 的「Add Renderer Feature」相同）并保存资源。
        /// Adds a Liquid2DFeature to the RendererData (same steps as the URP inspector's "Add Renderer Feature") and saves the asset.
        /// RendererData に Liquid2DFeature を追加し（URP Inspector の「Add Renderer Feature」と同じ手順）、アセットを保存します。
        /// </summary>
        public static Liquid2DFeature AddLiquid2DFeature(ScriptableRendererData rendererData)
        {
            if (!rendererData) return null;

            var feature = ScriptableObject.CreateInstance<Liquid2DFeature>();
            feature.name = nameof(Liquid2DFeature);
            Undo.RegisterCreatedObjectUndo(feature, "Add Liquid2DFeature");
            AssetDatabase.AddObjectToAsset(feature, rendererData);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            var so = new SerializedObject(rendererData);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedProperties();

            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssetIfDirty(rendererData);
            AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(rendererData));
            return feature;
        }

        /// <summary>
        /// 读取项目的渲染层名称（索引即层号，未命名为空串）。Unity 6 读 Tags and Layers；2022.3 读 URP Global Settings，
        /// 找不到该资源时返回 null。
        /// Reads the project's rendering layer names (index = layer, unnamed = empty string). Unity 6 reads Tags and
        /// Layers; 2022.3 reads URP Global Settings and returns null when that asset is missing.
        /// プロジェクトのレンダリングレイヤー名を取得します（インデックス＝レイヤー番号、未命名は空文字）。Unity 6 は
        /// Tags and Layers、2022.3 は URP Global Settings から読み取り、アセットが無い場合は null。
        /// </summary>
        public static List<string> GetRenderingLayerNames()
        {
#if UNITY_6000_0_OR_NEWER
            int count = RenderingLayerMask.GetRenderingLayerCount();
            var names = new List<string>(count);
            for (int i = 0; i < count; i++) names.Add(RenderingLayerMask.RenderingLayerToName(i));
            return names;
#else
            var list = GetUrpGlobalSettings()?.FindProperty("m_RenderingLayerNames");
            if (list == null) return null;
            var names = new List<string>(list.arraySize);
            for (int i = 0; i < list.arraySize; i++) names.Add(list.GetArrayElementAtIndex(i).stringValue);
            return names;
#endif
        }

        /// <summary>
        /// 确保渲染层 <see cref="ObstructorLayerName"/>、<see cref="OccluderLayerName"/> 存在，并给出它们的索引（-1 表示无法创建）。
        /// 同名层已存在就复用；否则放第一个空位（第 0 层除外，URP 3D 模板的 Light Layer 占着的层会跳过），没有空位就追加。
        /// <paramref name="apply"/> 为 false 时只计算将会使用的索引，不做任何修改。
        /// Ensures the <see cref="ObstructorLayerName"/> / <see cref="OccluderLayerName"/> rendering layers exist and
        /// returns their indices (-1 = cannot create). Same-named layers are reused; otherwise the first empty slot is
        /// used (never layer 0; layers taken by the URP 3D template's Light Layers are skipped), then appending. With <paramref name="apply"/>
        /// false, only computes the indices that would be used and changes nothing.
        /// レンダリングレイヤー <see cref="ObstructorLayerName"/> / <see cref="OccluderLayerName"/> を用意し、インデックスを返します
        /// （-1 は作成不可）。同名レイヤーがあれば再利用し、無ければ最初の空き（レイヤー 0 を除く。URP 3D テンプレートの Light Layer
        /// が使うレイヤーは飛ばす）、最後に末尾へ追加します。<paramref name="apply"/> が false の場合は使うインデックスを計算するだけで、何も変更しません。
        /// </summary>
        public static bool EnsureLiquidRenderingLayers(bool apply, out int obstructorIndex, out int occluderIndex)
        {
            obstructorIndex = occluderIndex = -1;
            var names = GetRenderingLayerNames();
            if (names == null) return false;

            obstructorIndex = EnsureRenderingLayer(names, ObstructorLayerName, apply);
            occluderIndex = EnsureRenderingLayer(names, OccluderLayerName, apply);
            return obstructorIndex >= 0 && occluderIndex >= 0;
        }

        // names is updated in place so the second layer's slot accounts for the first one (also in a dry run).
        private static int EnsureRenderingLayer(List<string> names, string name, bool apply)
        {
            int index = names.IndexOf(name);
            if (index >= 0) return index;

            // Layer 0 is "Default" and is never reused. In an empty 2D project this gives 1 and 2, the samples' layers.
            index = Mathf.Max(names.Count, 1);
            for (int i = 1; i < names.Count; i++)
            {
                if (string.IsNullOrEmpty(names[i])) { index = i; break; }
            }

            if (index >= _maxRenderingLayers || (apply && !SetRenderingLayerName(index, name)))
            {
                if (apply) Debug.LogError($"[Liquid2D] Could not create rendering layer '{name}'.");
                return -1;
            }

            while (names.Count <= index) names.Add(string.Empty);
            names[index] = name;
            return index;
        }

        private static bool SetRenderingLayerName(int index, string name)
        {
#if UNITY_6000_0_OR_NEWER
            return index < RenderingLayerMask.GetRenderingLayerCount()
                ? UnityEditor.Rendering.RenderPipelineEditorUtility.TrySetRenderingLayerName(index, name)
                : UnityEditor.Rendering.RenderPipelineEditorUtility.TryAddRenderingLayerName(name);
#else
            var so = GetUrpGlobalSettings();
            var list = so?.FindProperty("m_RenderingLayerNames");
            if (list == null) return false;

            if (index >= list.arraySize) list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).stringValue = name;
            so.ApplyModifiedProperties();
            // Same refresh URP's own Global Settings UI runs after editing the list (internal in URP 14).
            so.targetObject.GetType()
                .GetMethod("UpdateRenderingLayerNames", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(so.targetObject, null);
            EditorUtility.SetDirty(so.targetObject);
            return true;
#endif
        }

#if !UNITY_6000_0_OR_NEWER
        // URP 14's UniversalRenderPipelineGlobalSettings class is internal, so it is edited through SerializedObject.
        private static SerializedObject GetUrpGlobalSettings()
        {
            var settings = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
            return settings ? new SerializedObject(settings) : null;
        }
#endif

        // Machine-wide (not per project): the language is the person's preference. Shared by Free and Pro.
        private const string _editorLanguageKey = "Fs.Liquid2D.EditorLanguage";

        [InitializeOnLoadMethod]
        private static void LoadEditorLanguage()
        {
            LocalizationTooltipAttribute.LanguageOverride =
                (SystemLanguage)EditorPrefs.GetInt(_editorLanguageKey, (int)SystemLanguage.Unknown);
        }

        /// <summary>
        /// Liquid2D 编辑器界面的语言：<see cref="SystemLanguage.Unknown"/> 跟随系统，或 Chinese / English / Japanese。
        /// 本机所有工程共用，Free 与 Pro 共用。修改后会重新加载脚本域，使 Inspector 的 tooltip 与窗口标题一并切换。
        /// Language of the Liquid2D editor UI: <see cref="SystemLanguage.Unknown"/> follows the system, or Chinese / English /
        /// Japanese. Shared by all projects on this machine and by Free and Pro. Changing it reloads scripts so that
        /// Inspector tooltips and window titles switch as well.
        /// Liquid2D エディタ UI の言語：<see cref="SystemLanguage.Unknown"/> はシステムに従い、または Chinese / English / Japanese。
        /// このマシンの全プロジェクト、および Free と Pro で共用します。変更するとスクリプトを再読み込みし、Inspector のツールチップとウィンドウタイトルも切り替えます。
        /// </summary>
        public static SystemLanguage EditorLanguage
        {
            get => LocalizationTooltipAttribute.LanguageOverride;
            set
            {
                if (value == EditorLanguage) return;
                EditorPrefs.SetInt(_editorLanguageKey, (int)value);
                LocalizationTooltipAttribute.LanguageOverride = value;
                // Tooltip attributes bake their text when constructed; a reload rebuilds them (and window titles via OnEnable).
                EditorUtility.RequestScriptReload();
            }
        }

        /// <summary>
        /// 按 <see cref="EditorLanguage"/> 选择文案（跟随系统时：中文 / 日文，其他语言用英文）。
        /// Picks text by <see cref="EditorLanguage"/> (when following the system: Chinese / Japanese, English for any other language).
        /// <see cref="EditorLanguage"/> で文言を選びます（システムに従う場合：中国語 / 日本語、それ以外は英語）。
        /// </summary>
        public static string L(string zh, string en, string ja) => LocalizationTooltipAttribute.Localize(zh, en, ja);

        // EditorUtility.DisplayDialog cuts its message at 512 characters (Unity 6000.3) or about 512 UTF-8 bytes (2022.3) and shows only
        // "(For the full message, see the editor log file)" in place of the rest. UTF-8 bytes are the stricter of the two; a little is left spare.
        private const int _maxDialogBytes = 480;

        /// <summary>
        /// <see cref="DialogText"/> 的一段或清单里的一行：<see cref="string.Format(string, object[])"/> 的格式和参数。段落的参数可以是一份清单（一组这样的行）。
        /// A paragraph of <see cref="DialogText"/>, or a line of a list in it: format and arguments as for <see cref="string.Format(string, object[])"/>. An argument of a paragraph can be a list of such lines.
        /// <see cref="DialogText"/> の 1 段落、またはその中の一覧の 1 行：<see cref="string.Format(string, object[])"/> と同じ書式と引数。段落の引数には、このような行の一覧も渡せます。
        /// </summary>
        public static System.FormattableString DialogLine(string format, params object[] args) => FormattableStringFactory.Create(format, args);

        /// <summary>
        /// 拼出系统弹框的正文，保证 Unity 能完整显示（太长时 Unity 会把后面的截掉）。放不下时缩短参数里的文字、再截短清单并写明还有几项（靠前的清单优先显示），完整内容打到 Console；段落本身的文字不会缩短，所以要写得简短。
        /// Builds the message of a system dialog so that Unity shows all of it (Unity cuts off the end of a long one). When it does not fit, text arguments are shortened, then lists are cut with a note of how many
        /// items are left out (earlier lists get the room first), and the complete text goes to the Console. The wording of the paragraphs themselves is never shortened, so keep it brief.
        /// システムダイアログの本文を、Unity が全文を表示できる長さで組み立てます（長すぎると Unity が末尾を切り捨てます）。収まらない場合は引数の文字列を短縮し、次に一覧を途中までにして残りの件数を示し（前にある一覧を優先）、
        /// 全文を Console に出力します。段落自体の文言は短縮しないため、簡潔に書いてください。
        /// </summary>
        public static string DialogText(params System.FormattableString[] paragraphs)
        {
            var lists = paragraphs.SelectMany(p => p.GetArguments()).OfType<IReadOnlyList<System.FormattableString>>().ToList();
            var shown = lists.Select(l => l.Count).ToArray();

            string Compose(int maxArgBytes)
            {
                string Fill(System.FormattableString text) => string.Format(text.Format, text.GetArguments().Select(a => a switch
                {
                    IReadOnlyList<System.FormattableString> list => (object)List(list),
                    string s => Shorten(s, maxArgBytes),
                    _ => a
                }).ToArray());
                string List(IReadOnlyList<System.FormattableString> list)
                {
                    int count = shown[lists.IndexOf(list)];
                    var lines = list.Take(count).Select(l => "• " + Fill(l));
                    if (count < list.Count) lines = lines.Append(count == 0 ? "…" : string.Format(L("… 另有 {0} 项", "… and {0} more", "… ほか {0} 件"), list.Count - count));
                    return string.Join("\n", lines);
                }
                return string.Join("\n\n", paragraphs.Select(Fill));
            }
            bool Fits(string text) => Encoding.UTF8.GetByteCount(text) <= _maxDialogBytes;

            string full = Compose(int.MaxValue);
            if (Fits(full)) return full;

            Debug.Log("[Liquid 2D] " + full);
            string Cut(int maxArgBytes) => Compose(maxArgBytes) + "\n\n" + L("（关闭后可在 Console 看全文）", "(Full text in the Console after closing this)", "（全文は閉じて Console で）");
            const int minArgBytes = 44;
            foreach (int maxArgBytes in new[] { 160, 120, 80, 60, minArgBytes })
                if (Cut(maxArgBytes) is var shorter && Fits(shorter)) return shorter;

            // Still too long: show as many lines as there is room for, from the first list on.
            System.Array.Clear(shown, 0, shown.Length);
            for (int i = 0; i < lists.Count; i++)
            {
                while (shown[i] < lists[i].Count && Fits(Cut(minArgBytes))) shown[i]++;
                while (shown[i] > 0 && !Fits(Cut(minArgBytes))) shown[i]--;
                // Details of a later list would make it look like the more important one.
                if (shown[i] == 0 && lists[i].Count > 0) break;
            }
            return Cut(minArgBytes);
        }

        // Cuts the middle out: the ends tell paths and lists of names apart best.
        private static string Shorten(string text, int maxBytes)
        {
            if (Encoding.UTF8.GetByteCount(text) <= maxBytes) return text;
            int half = (maxBytes - 3) / 2, head = 0, tail = text.Length;
            while (Encoding.UTF8.GetByteCount(text.Substring(0, head + 1)) <= half) head++;
            while (Encoding.UTF8.GetByteCount(text.Substring(tail - 1)) <= half) tail--;
            // Not through the middle of a surrogate pair.
            if (head > 0 && char.IsHighSurrogate(text[head - 1])) head--;
            if (tail < text.Length && char.IsLowSurrogate(text[tail])) tail++;
            return text.Substring(0, head) + "…" + text.Substring(tail);
        }
    }
}
