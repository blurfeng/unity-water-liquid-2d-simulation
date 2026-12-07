using System.Collections.Generic;
#if !UNITY_6000_0_OR_NEWER
using System.Reflection;
#endif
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

        // The samples' masks use layers 1 and 2 (bits 2 and 4): creating the layers there makes the samples show their names.
        private const int _obstructorPreferredIndex = 1;
        private const int _occluderPreferredIndex = 2;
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
        /// 在当前 URP 资源的所有 RendererData 中，查找名称标签与 <paramref name="nameTag"/> 相同的 <see cref="Liquid2DFeature"/>，
        /// 并返回其所在的 RendererData 资源。
        /// Searches all RendererData of the current URP asset for a <see cref="Liquid2DFeature"/> whose name tag equals
        /// <paramref name="nameTag"/>, returning the owning RendererData asset.
        /// 現在の URP アセットの全 RendererData から、名前タグが <paramref name="nameTag"/> と一致する
        /// <see cref="Liquid2DFeature"/> を探し、その RendererData を返します。
        /// </summary>
        public static bool TryFindFeatureRendererDataByNameTag(
            string nameTag, out ScriptableRendererData rendererData, out Liquid2DFeature feature)
        {
            rendererData = null;
            feature = null;
            if (string.IsNullOrEmpty(nameTag)) return false;

            var urpAsset = GetCurrentUrpAsset();
            if (!urpAsset) return false;

            foreach (var data in GetRendererDataList(urpAsset))
            {
                if (!data) continue;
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
        /// 收集当前 URP 资源中所有 <see cref="Liquid2DFeature"/> 的名称标签（去重、去空）。供「一键修复」下拉使用。
        /// Collects all <see cref="Liquid2DFeature"/> name tags in the current URP asset (distinct, non-empty). Used by quick-fix dropdowns.
        /// 現在の URP アセット内の全 <see cref="Liquid2DFeature"/> の名前タグを収集します（重複・空を除外）。
        /// </summary>
        public static List<string> GetAllFeatureNameTags()
        {
            var result = new List<string>();
            var urpAsset = GetCurrentUrpAsset();
            if (!urpAsset) return result;

            foreach (var data in GetRendererDataList(urpAsset))
            {
                if (!data) continue;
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
        /// 流体所用 2D Renderer 的索引：默认 Renderer 是 Renderer2DData 就用它，否则用列表中第一个 Renderer2DData；没有则返回 -1。
        /// Index of the 2D renderer used for liquid: the default renderer if it is a Renderer2DData, else the first
        /// Renderer2DData in the list; -1 if there is none.
        /// 流体に使う 2D Renderer のインデックス：デフォルトが Renderer2DData ならそれ、そうでなければ一覧の最初の
        /// Renderer2DData。無い場合は -1。
        /// </summary>
        public static int FindLiquidRendererIndex(ScriptableRendererData[] renderers, int defaultIndex)
        {
            if (defaultIndex >= 0 && defaultIndex < renderers.Length && IsRenderer2D(renderers[defaultIndex]))
                return defaultIndex;
            return System.Array.FindIndex(renderers, IsRenderer2D);
        }

        // Matched by name: Renderer2DData is in Unity.RenderPipelines.Universal.2D.Runtime on URP 17 but in the main URP
        // runtime on URP 14, and an asmdef reference would only resolve on one of them.
        private static bool IsRenderer2D(ScriptableRendererData rendererData)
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
        /// 同名层已存在就复用；否则优先放在第 1、2 层（与示例一致），被占用时放第一个空位，没有空位就追加。
        /// <paramref name="apply"/> 为 false 时只计算将会使用的索引，不做任何修改。
        /// Ensures the <see cref="ObstructorLayerName"/> / <see cref="OccluderLayerName"/> rendering layers exist and
        /// returns their indices (-1 = cannot create). Same-named layers are reused; otherwise layers 1 and 2 are
        /// preferred (matching the samples), then the first empty slot, then appending. With <paramref name="apply"/>
        /// false, only computes the indices that would be used and changes nothing.
        /// レンダリングレイヤー <see cref="ObstructorLayerName"/> / <see cref="OccluderLayerName"/> を用意し、インデックスを返します
        /// （-1 は作成不可）。同名レイヤーがあれば再利用し、無ければレイヤー 1・2（サンプルと同じ）、次に最初の空き、最後に末尾へ
        /// 追加します。<paramref name="apply"/> が false の場合は使うインデックスを計算するだけで、何も変更しません。
        /// </summary>
        public static bool EnsureLiquidRenderingLayers(bool apply, out int obstructorIndex, out int occluderIndex)
        {
            obstructorIndex = occluderIndex = -1;
            var names = GetRenderingLayerNames();
            if (names == null) return false;

            obstructorIndex = EnsureRenderingLayer(names, ObstructorLayerName, _obstructorPreferredIndex, apply);
            occluderIndex = EnsureRenderingLayer(names, OccluderLayerName, _occluderPreferredIndex, apply);
            return obstructorIndex >= 0 && occluderIndex >= 0;
        }

        // names is updated in place so the second layer's slot accounts for the first one (also in a dry run).
        private static int EnsureRenderingLayer(List<string> names, string name, int preferredIndex, bool apply)
        {
            int index = names.IndexOf(name);
            if (index >= 0) return index;

            if (preferredIndex == names.Count ||
                (preferredIndex < names.Count && string.IsNullOrEmpty(names[preferredIndex])))
            {
                index = preferredIndex;
            }
            else
            {
                // Layer 0 is "Default" and is never reused.
                index = Mathf.Max(names.Count, 1);
                for (int i = 1; i < names.Count; i++)
                {
                    if (string.IsNullOrEmpty(names[i])) { index = i; break; }
                }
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
    }
}
