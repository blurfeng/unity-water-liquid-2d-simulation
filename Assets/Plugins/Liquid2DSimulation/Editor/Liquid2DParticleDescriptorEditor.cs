using UnityEditor;
using UnityEngine;
using static Fs.Liquid2D.Editor.Liquid2DEditorUtility;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// <see cref="Liquid2DParticleDescriptor"/> 的自定义 Inspector：高亮校验 NameTag/Sprite/Material 等关键配置，
    /// 提供「定位 RendererData」「一键修复 NameTag」等便捷操作与颜色/贴图预览。
    /// Custom inspector for <see cref="Liquid2DParticleDescriptor"/>: highlights validation of key settings
    /// (NameTag/Sprite/Material) and offers conveniences like "locate RendererData", "quick-fix NameTag", and previews.
    /// <see cref="Liquid2DParticleDescriptor"/> のカスタム Inspector：主要設定（NameTag/Sprite/Material）の検証を
    /// ハイライトし、「RendererData を表示」「NameTag のワンクリック修復」やプレビューを提供します。
    /// </summary>
    [CustomEditor(typeof(Liquid2DParticleDescriptor))]
    [CanEditMultipleObjects]
    public class Liquid2DParticleDescriptorEditor : UnityEditor.Editor
    {
        private static readonly Color _colorOk = new Color(0.55f, 0.9f, 0.55f);
        private static readonly Color _colorWarn = new Color(0.95f, 0.85f, 0.4f);
        private static readonly Color _colorError = new Color(0.95f, 0.5f, 0.5f);

        // private SerializedProperty _radius;
        private SerializedProperty _renderScale;
        private SerializedProperty _defaultLifetime;
        private SerializedProperty _renderSettings;
        private SerializedProperty _sprite;
        private SerializedProperty _material;
        private SerializedProperty _color;
        private SerializedProperty _nameTag;
        private SerializedProperty _renderOrder;
        private SerializedProperty _colorMode;
        private SerializedProperty _colorGradient;
        private SerializedProperty _gradientOpacity;
        private SerializedProperty _gradientSource;
        private SerializedProperty _gradientSpeedMin;
        private SerializedProperty _gradientSpeedMax;
        private SerializedProperty _gradientFoamStart;
        private SerializedProperty _gradientFoamEnd;
        private SerializedProperty _gradientImpactStrength;
        private SerializedProperty _gradientImpactRiseMin;
        private SerializedProperty _gradientFoamPersistence;
        private SerializedProperty _gradientFoamPersistenceCurve;
        private SerializedProperty _gradientSmoothing;

        private void OnEnable()
        {
            // _radius = serializedObject.FindProperty("Radius");
            _renderScale = serializedObject.FindProperty("RenderScale");
            _defaultLifetime = serializedObject.FindProperty("DefaultLifetime");
            _renderSettings = serializedObject.FindProperty("RenderSettings");
            if (_renderSettings != null)
            {
                _sprite = _renderSettings.FindPropertyRelative("Sprite");
                _material = _renderSettings.FindPropertyRelative("Material");
                _color = _renderSettings.FindPropertyRelative("Color");
                _nameTag = _renderSettings.FindPropertyRelative("NameTag");
                _renderOrder = _renderSettings.FindPropertyRelative("RenderOrder");
                _colorMode = _renderSettings.FindPropertyRelative("ColorMode");
                _colorGradient = _renderSettings.FindPropertyRelative("ColorGradient");
                _gradientOpacity = _renderSettings.FindPropertyRelative("GradientOpacity");
                _gradientSource = _renderSettings.FindPropertyRelative("GradientSource");
                _gradientSpeedMin = _renderSettings.FindPropertyRelative("GradientSpeedMin");
                _gradientSpeedMax = _renderSettings.FindPropertyRelative("GradientSpeedMax");
                _gradientFoamStart = _renderSettings.FindPropertyRelative("GradientFoamStart");
                _gradientFoamEnd = _renderSettings.FindPropertyRelative("GradientFoamEnd");
                _gradientImpactStrength = _renderSettings.FindPropertyRelative("GradientImpactStrength");
                _gradientImpactRiseMin = _renderSettings.FindPropertyRelative("GradientImpactRiseMin");
                _gradientFoamPersistence = _renderSettings.FindPropertyRelative("GradientFoamPersistence");
                _gradientFoamPersistenceCurve = _renderSettings.FindPropertyRelative("GradientFoamPersistenceCurve");
                _gradientSmoothing = _renderSettings.FindPropertyRelative("GradientSmoothing");
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // RenderSettings 可能为 null（资源刚创建）。 // RenderSettings may be null on a freshly created asset.
            if (_renderSettings == null || _sprite == null)
            {
                EditorGUILayout.HelpBox(
                    L("渲染设置 (RenderSettings) 缺失，无法渲染。",
                        "RenderSettings is missing; nothing can be rendered.",
                        "RenderSettings がありません。描画できません。"),
                    MessageType.Error);
                DrawDefaultInspector();
                return;
            }

            DrawSummaryBox();
            EditorGUILayout.Space();

            DrawNameTagRow();
            DrawRenderOrderRow();
            DrawSpriteRow();
            DrawMaterialRow();
            DrawSpritePreview();
            DrawColorModeRows();

            EditorGUILayout.Space();

            DrawMaterialPresetRow();

            // 其余字段走默认绘制，避免重复手绘。 // Remaining fields use default drawing.
            DrawPropertiesExcluding(serializedObject, "m_Script", "RenderSettings");
            DrawScaleAndLifetimeHints();

            serializedObject.ApplyModifiedProperties();
        }

        // ---------------------------------------------------------------------------------------------------------

        private void DrawSummaryBox()
        {
            bool spriteOk = _sprite.objectReferenceValue;
            bool materialOk = _material.objectReferenceValue;
            string tag = _nameTag.stringValue;
            bool tagEmpty = string.IsNullOrEmpty(tag);
            bool tagMatched = !tagEmpty &&
                Liquid2DEditorUtility.TryFindFeatureRendererDataByNameTag(tag, out _, out _);

            if (!spriteOk || !materialOk)
            {
                EditorGUILayout.HelpBox(
                    L("配置不完整：Sprite / Material 为渲染必需项，缺失将无法渲染。",
                        "Incomplete: Sprite / Material are required for rendering; missing them disables rendering.",
                        "未完成：Sprite / Material は描画に必須です。欠けると描画されません。"),
                    MessageType.Error);
            }
            else if (!tagEmpty && !tagMatched)
            {
                EditorGUILayout.HelpBox(
                    L("NameTag 在当前 URP 中找不到匹配的 Liquid2DFeature，流体将不会被渲染。示例自带的 Renderer 不算，除非它是默认 Renderer，或打开的场景里有相机在用它。",
                        "NameTag has no matching Liquid2DFeature in the current URP; the fluid will not be rendered. The samples' own renderers don't count unless one is the default renderer or used by a camera in the open scenes.",
                        "現在の URP に一致する Liquid2DFeature が無いため、流体は描画されません。サンプル付属の Renderer は、デフォルトの Renderer である場合か、開いているシーンのカメラが使っている場合を除き対象外です。"),
                    MessageType.Warning);
            }
            else if (tagEmpty)
            {
                EditorGUILayout.HelpBox(
                    L("NameTag 为空：将被所有 Liquid2DFeature 渲染。如需配合 Volume 控制，请设置唯一标签。",
                        "Empty NameTag: rendered by every Liquid2DFeature. Set a unique tag if you need Volume control.",
                        "NameTag が空：すべての Liquid2DFeature で描画されます。Volume 制御には一意のタグを設定してください。"),
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    L("配置有效：渲染必需项齐备，NameTag 已匹配到 Feature。",
                        "Valid: required render fields present and NameTag matches a Feature.",
                        "有効：必須項目が揃い、NameTag が Feature に一致しています。"),
                    MessageType.Info);
            }
        }

        private void DrawNameTagRow()
        {
            string tag = _nameTag.stringValue;
            bool tagEmpty = string.IsNullOrEmpty(tag);
            bool matched = Liquid2DEditorUtility.TryFindFeatureRendererDataByNameTag(
                tag, out var locatedData, out _);

            Color statusColor = tagEmpty ? _colorWarn : (matched ? _colorOk : _colorError);

            EditorGUILayout.BeginHorizontal();
            {
                Color prev = GUI.backgroundColor;
                GUI.backgroundColor = statusColor;
                EditorGUILayout.PropertyField(_nameTag, new GUIContent(
                    "NameTag",
                    _nameTag.tooltip));
                GUI.backgroundColor = prev;

                using (new EditorGUI.DisabledScope(!matched || !locatedData))
                {
                    if (GUILayout.Button(new GUIContent(L("定位 RendererData", "Locate RendererData", "RendererData を表示"),
                            L("在 Project 中选中并高亮对应的 RendererData 资源。",
                                "Select and ping the matching RendererData asset in the Project window.",
                                "対応する RendererData アセットを Project で選択・ハイライトします。")),
                            GUILayout.Width(140f)) && locatedData)
                    {
                        Selection.activeObject = locatedData;
                        EditorGUIUtility.PingObject(locatedData);
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            // 常驻显示当前 URP 中所有可用的 NameTag，方便直接选用。 // Always show all available NameTags in the current URP for direct selection.
            var tags = Liquid2DEditorUtility.GetAllFeatureNameTags();
            if (tags.Count > 0)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.BeginHorizontal();
                {
                    int current = tags.IndexOf(tag);
                    int picked = EditorGUILayout.Popup(new GUIContent(
                            L("可选标签", "Available", "選択可能"),
                            L("当前 URP 中可用的 Liquid2DFeature 的 NameTag，选择即写入上方字段。",
                                "NameTags of the Liquid2DFeatures available in the current URP; selecting one writes it into the field above.",
                                "現在の URP で使える Liquid2DFeature の NameTag。選択すると上のフィールドに反映されます。")),
                        current, tags.ToArray());
                    if (picked >= 0 && picked != current)
                    {
                        _nameTag.stringValue = tags[picked];
                    }
                }
                EditorGUILayout.EndHorizontal();
                EditorGUI.indentLevel--;
            }
        }

        // 渲染层级（RenderOrder）：决定同一 Feature 下多个不同颜色描述符重叠时的绘制先后（值大者在上层）。
        // RenderSettings 在本编辑器中手绘并排除于默认绘制，故此字段须显式绘制。
        // Render order: decides the draw order when multiple differently-colored descriptors overlap under the same Feature (larger = on top).
        // RenderSettings is hand-drawn and excluded from default drawing, so this field must be drawn explicitly. // 描画順を明示的に描画。
        private void DrawRenderOrderRow()
        {
            if (_renderOrder == null) return;
            EditorGUILayout.PropertyField(_renderOrder, new GUIContent("Render Order", _renderOrder.tooltip));
        }

        // 只在用户选中某一项时写入；下拉本身不回显当前值，多选时不会把第一个资产的值带给其他资产。
        // Writes only on an explicit pick; the popup never mirrors the current values, so multi-selection can't leak the first asset's values.
        // 明示的に選んだときだけ書き込みます。現在値は表示しないため、複数選択で先頭アセットの値が他へ移ることはありません。
        private void DrawMaterialPresetRow()
        {
            int picked = EditorGUILayout.Popup(new GUIContent(
                    L("材质预设", "Material Preset", "マテリアルプリセット"),
                    L("选择后用该预设覆盖下方 Material 的全部字段（可撤销）。",
                        "Picking one overwrites every field of Material below (undoable).",
                        "選ぶと下の Material の全フィールドを上書きします（元に戻せます）。")),
                0, new[]
                {
                    new GUIContent(L("选择…", "Choose…", "選択…")),
                    new GUIContent(L("水", "Water", "水")),
                    new GUIContent(L("熔岩", "Lava", "溶岩")),
                    new GUIContent(L("泡沫", "Foam", "泡")),
                    new GUIContent(L("沙", "Sand", "砂")),
                });
            if (picked <= 0) return;

            serializedObject.ApplyModifiedProperties();
            ApplyMaterialPreset(targets, picked);
            serializedObject.Update();
        }

        // index：1 水、2 熔岩、3 泡沫、4 沙。 // 1 water, 2 lava, 3 foam, 4 sand. // 1 水、2 溶岩、3 泡、4 砂。
        private static void ApplyMaterialPreset(Object[] descriptors, int index)
        {
            Undo.RecordObjects(descriptors, "Apply Material Preset");
            foreach (Object o in descriptors)
            {
                var descriptor = (Liquid2DParticleDescriptor)o;
                // 每个资产各建一份，不共用实例。 // One instance per asset. // アセットごとに別インスタンス。
                descriptor.Material = index switch
                {
                    1 => Liquid2DParticleMaterial.Water(),
                    2 => Liquid2DParticleMaterial.Lava(),
                    3 => Liquid2DParticleMaterial.Foam(),
                    _ => Liquid2DParticleMaterial.Sand(),
                };
                EditorUtility.SetDirty(descriptor);
            }
        }

        private void DrawSpriteRow()
        {
            DrawRequiredObjectRow(_sprite, "Sprite");
        }

        private void DrawMaterialRow()
        {
            DrawRequiredObjectRow(_material, "Material");

            if (!_material.hasMultipleDifferentValues && LacksInstancing(_material.objectReferenceValue as Material))
            {
                EditorGUILayout.HelpBox(
                    L("这个材质用的不是插件的 Liquid2DParticle Shader，又没有勾选 Enable GPU Instancing：打包后 CPU 模式（包括 WebGL 2）可能画不出液体。",
                        "This material doesn't use the plugin's Liquid2DParticle shader and has Enable GPU Instancing off: in builds, CPU mode (including WebGL 2) may draw no liquid.",
                        "このマテリアルはプラグインの Liquid2DParticle シェーダーを使用しておらず、Enable GPU Instancing がオフです。ビルドの CPU モード（WebGL 2 を含む）では液体が描画されないことがあります。"),
                    MessageType.Warning);
            }
        }

        // 编辑器里看不出来：运行时会替材质打开这个开关，但打包时按材质资产上的开关决定留不留变体。插件自己的 Shader 由自带的材质保住。
        // Not visible in the editor: the switch is turned on at runtime, but builds keep the variant only by the switch on the material asset. The plugin's own shader is covered by its bundled material.
        // エディタでは気付けない：実行時にはスイッチをオンにするが、ビルドではマテリアルアセット側のスイッチでバリアントの有無が決まる。プラグイン自身のシェーダーは付属マテリアルが保持する。
        private static bool LacksInstancing(Material material) =>
            material && !material.enableInstancing && material.shader && material.shader.name != "Custom/URP/2D/Liquid2DParticle";

        private void DrawRequiredObjectRow(SerializedProperty prop, string label)
        {
            bool ok = prop.objectReferenceValue;
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = ok ? prev : _colorError;
            EditorGUILayout.PropertyField(prop, new GUIContent(label, prop.tooltip));
            GUI.backgroundColor = prev;

            if (!ok)
            {
                EditorGUILayout.HelpBox(
                    L($"{label} 为渲染必需项。", $"{label} is required for rendering.", $"{label} は描画に必須です。"),
                    MessageType.Error);
            }
        }

        // 绘制 Color 字段 + 色相预览块。仅 Simple（简单）颜色模式使用此颜色，故由 DrawColorModeRows 在该模式下调用。
        // Draw the Color field + hue swatch. Only Simple color mode uses this color, so DrawColorModeRows calls it in that mode.
        // Color フィールド + 色相プレビューを描画。Simple モードのみ使用。
        private void DrawColorField()
        {
            EditorGUILayout.BeginHorizontal();
            {
                EditorGUILayout.PropertyField(_color, new GUIContent("Color", _color.tooltip));

                // 颜色预览块（HDR 颜色钳制到可显示范围）。 // Color preview swatch (HDR clamped for display).
                Rect r = GUILayoutUtility.GetRect(40f, EditorGUIUtility.singleLineHeight,
                    GUILayout.Width(40f));
                Color c = _color.colorValue;
                c.a = 1f;
                EditorGUI.DrawRect(r, c);

                // 透明覆盖一个带 tooltip 的标签，鼠标悬停时说明该颜色的含义。 // Overlay a transparent tooltip label so hovering explains the color's meaning.
                GUI.Label(r, new GUIContent(string.Empty,
                    L("流体粒子的渲染颜色（HDR）。预览块固定为不透明以便观察色相，实际透明度由 Color 的 Alpha 决定。",
                        "The fluid particle's render color (HDR). The swatch is forced opaque to show the hue; actual transparency comes from the Color alpha.",
                        "流体パーティクルの描画カラー（HDR）。プレビューは色相確認のため不透明固定で、実際の透明度は Color のアルファで決まります。")));
            }
            EditorGUILayout.EndHorizontal();
        }

        // Sprite 缩略图预览（与颜色模式无关，始终显示于 Sprite/Material 之后）。 // Sprite thumbnail preview (mode-independent; always shown after Sprite/Material). // Sprite サムネイル。
        private void DrawSpritePreview()
        {
            var sprite = _sprite.objectReferenceValue as Sprite;
            if (!sprite) return;
            Texture2D preview = AssetPreview.GetAssetPreview(sprite);
            if (preview)
            {
                Rect r = GUILayoutUtility.GetRect(64f, 64f, GUILayout.Width(64f), GUILayout.Height(64f));
                GUI.DrawTexture(r, preview, ScaleMode.ScaleToFit);
            }
        }

        /// <summary>
        /// 绘制颜色模式及其（仅 Gradient 时的）渐变子配置。RenderSettings 在本编辑器中手绘并被排除于默认绘制之外，
        /// 故新增字段须在此显式绘制。 // Draw the color mode and (Gradient-only) gradient sub-config. RenderSettings is
        /// hand-drawn here and excluded from default drawing, so new fields must be drawn explicitly. // カラーモードを描画。
        /// </summary>
        private void DrawColorModeRows()
        {
            if (_colorMode == null)
            {
                // 极端情况下（无 ColorMode 属性）仍需绘制 Color，避免其被完全隐藏。 // Fallback: still draw Color if ColorMode property is missing. // フォールバック。
                DrawColorField();
                return;
            }

            EditorGUILayout.PropertyField(_colorMode, new GUIContent("Color Mode", _colorMode.tooltip));

            EditorGUI.indentLevel++;

            // Simple（简单）模式：Color 生效，显示于此；Gradient 模式：Color 被忽略，改显示渐变配置。
            // Simple mode: Color applies, shown here; Gradient mode: Color is ignored, gradient config shown instead.
            // Simple：Color を表示；Gradient：Color を無視し渐変設定を表示。
            if (_colorMode.enumValueIndex != (int)EParticleColorMode.Gradient)
            {
                DrawColorField();
                EditorGUI.indentLevel--;
                return;
            }

            if (_colorGradient != null)
                DrawGradientWithCopyPaste(_colorGradient, new GUIContent("Color Gradient", _colorGradient.tooltip));
            // 透明度曲线：按同一标量 t 采样得逐区域最终透明度倍率（与颜色/形状解耦，恒 1 时零开销）。 // Opacity curve: per-region final opacity by the same t (decoupled from color/shape; zero cost when flat 1). // 透明度カーブ。
            if (_gradientOpacity != null)
                EditorGUILayout.PropertyField(_gradientOpacity, new GUIContent("Gradient Opacity", _gradientOpacity.tooltip));
            if (_gradientSource != null)
                EditorGUILayout.PropertyField(_gradientSource, new GUIContent("Gradient Source", _gradientSource.tooltip));

            // 按子模式只显示相关参数：
            //   Foam Start/End（密度门/贴图）→ Density / DensityWithImpact / DensityWithSpeed；Speed Min/Max（速度门/重映射）→ Speed / DensityWithSpeed；
            //   Impact Strength → DensityWithImpact；Foam Persistence → DensityWithImpact / DensityWithSpeed。
            // Show only the relevant params per sub-mode. // サブモード別に関連パラメータのみ表示。
            int src = _gradientSource != null ? _gradientSource.enumValueIndex : (int)EGradientColorSource.Speed;
            bool isImpact = src == (int)EGradientColorSource.DensityWithImpact;
            bool isSpeedFoam = src == (int)EGradientColorSource.DensityWithSpeed;
            bool isPureImpact = src == (int)EGradientColorSource.Impact; // 纯冲击：无密度门，只用冲击参数。 // pure impact: no density gate. // 純衝撃。
            bool usesImpactParams = isImpact || isPureImpact; // Impact Strength + Impact Rise Min：DensityWithImpact 与 Impact 共用。 // both impact sources. // 衝撃系 2 種。
            // 纯 Impact 本无密度门；但启用 Foam Persistence Curve（曲线非恒 1）后，持久度曲线的 X 轴（表面度）用 Foam Start/End 归一化，故此时补显它们。 // pure Impact reveals Foam Start/End when the persistence curve is active (they normalize the curve's X). // 純 Impact でも持続度カーブ有効時は表示。
            bool persistenceCurveActive = IsCurveActive(_gradientFoamPersistenceCurve);
            bool impactNeedsBand = isPureImpact && persistenceCurveActive;
            // Foam Start/End：Density 作贴图，DensityWith* 作密度区域门；纯 Impact 仅在启用持久度曲线时（作曲线 X 的密度带）显示。 // density map vs region gate; pure Impact only when the persistence curve is on. // 密度貼図/領域ゲート。
            bool usesDensity = src == (int)EGradientColorSource.Density || isImpact || isSpeedFoam || impactNeedsBand;
            bool usesSpeed = src == (int)EGradientColorSource.Speed || isSpeedFoam; // Speed Min/Max：Speed 重映射，DensityWithSpeed 速度门控。 // remap vs speed gate. // 速度。
            bool usesPersistence = isImpact || isSpeedFoam || isPureImpact; // Foam Persistence：三个动态来源。 // all dynamic sources. // 動的 3 種。

            if (usesDensity)
            {
                if (_gradientFoamStart != null)
                    EditorGUILayout.PropertyField(_gradientFoamStart, new GUIContent("Foam Start", _gradientFoamStart.tooltip));
                if (_gradientFoamEnd != null)
                    EditorGUILayout.PropertyField(_gradientFoamEnd, new GUIContent("Foam End", _gradientFoamEnd.tooltip));

                // FoamEnd 应小于 FoamStart（否则映射退化）。 // FoamEnd should be less than FoamStart (else the mapping degenerates). // FoamEnd < FoamStart。
                if (_gradientFoamStart != null && _gradientFoamEnd != null
                    && _gradientFoamEnd.floatValue >= _gradientFoamStart.floatValue)
                {
                    EditorGUILayout.HelpBox(
                        L("Foam End 应小于 Foam Start，否则泡沫映射无效。",
                            "Foam End should be less than Foam Start, otherwise the foam mapping is invalid.",
                            "Foam End は Foam Start より小さくしてください。さもないと泡マッピングが無効です。"),
                        MessageType.Warning);
                }
            }

            if (usesSpeed && _gradientSpeedMax != null)
            {
                // 速度归一化下限（缓慢移动不出色/泡）。 // Speed lower bound (slow motion produces no color/foam). // 速度下限。
                if (_gradientSpeedMin != null)
                    EditorGUILayout.PropertyField(_gradientSpeedMin, new GUIContent("Speed Min", _gradientSpeedMin.tooltip));

                EditorGUILayout.PropertyField(_gradientSpeedMax, new GUIContent("Speed Max", _gradientSpeedMax.tooltip));

                // Speed Min 应小于 Speed Max（否则速度重映射退化）。 // Speed Min should be less than Speed Max. // Speed Min < Speed Max。
                if (_gradientSpeedMin != null && _gradientSpeedMin.floatValue >= _gradientSpeedMax.floatValue)
                {
                    EditorGUILayout.HelpBox(
                        L("Speed Min 应小于 Speed Max，否则速度重映射无效（几乎所有速度都被归为 0 或 1）。",
                            "Speed Min should be less than Speed Max, otherwise the speed remap is invalid (almost all speeds collapse to 0 or 1).",
                            "Speed Min は Speed Max より小さくしてください。さもないと速度リマップが無効になります。"),
                        MessageType.Warning);
                }

                // 必须大于 0：0 或负值会让速度归一化溢出（t 恒饱和为 1），所有粒子都采样到渐变末端（最大速度色）。
                // 自动纠正为 1 使配置立即有效（含旧资产遗留的 0）。
                // Must be > 0: 0 or negative overflows the speed normalization (t saturates to 1), so every particle samples
                // the gradient's end (max-speed color). Auto-correct to 1 so the config is immediately valid (covers the
                // legacy 0 left in old assets). // 0 以下は不可、1 に自動補正。
                // 多选时不自动改：floatValue 是第一个资产的值，写回会改掉所有选中资产。 // Never auto-write in multi-edit: floatValue is the first asset's and writing it changes them all. // 複数選択時は自動補正しない。
                if (_gradientSpeedMax.floatValue <= 0f && !serializedObject.isEditingMultipleObjects)
                {
                    _gradientSpeedMax.floatValue = 1f;
                    EditorGUILayout.HelpBox(
                        L("Speed Max 必须大于 0，否则所有粒子都会采样到渐变末端（最大速度色）。已自动设为 1，请按流体实际速度上限调整。",
                            "Speed Max must be greater than 0, otherwise every particle samples the gradient's end (max-speed color). Reset to 1; tune it to your fluid's actual peak speed.",
                            "Speed Max は 0 より大きくしてください。さもないと全粒子がグラデーション末端（最大速度色）を採取します。1 にリセットしました。流体の実際の最大速度に調整してください。"),
                        MessageType.Warning);
                }
                else if (_gradientSpeedMax.floatValue < 1f)
                {
                    EditorGUILayout.HelpBox(
                        L("Speed Max 小于 1：速度略大即达渐变末端，可能大部分粒子都采样到最大速度色。建议按流体实际速度上限设置（如 5~20）。",
                            "Speed Max below 1: even small speeds reach the gradient end, so most particles may sample the max-speed color. Set it near your fluid's actual peak speed (e.g. 5~20).",
                            "Speed Max が 1 未満：わずかな速度でグラデーション末端に達し、多くの粒子が最大速度色になります。流体の実際の最大速度（例 5~20）に設定してください。"),
                        MessageType.Info);
                }
            }

            // 纯 Impact 说明：无密度区域门，任意位置（含内部/水底）快速压实都会发白。 // Pure Impact note: no density gate, any location whitens on rapid compression. // 純 Impact：門無し。
            if (isPureImpact)
            {
                EditorGUILayout.HelpBox(
                    L("纯 Impact：只按密度变化率（冲击）发白，不做密度区域门筛选——任意位置（含流体内部/水底）发生快速压实都会发白，不局限于表面。静止区域不发白；用 Impact Rise Min 滤除轻微扰动。若只想在表面起泡，请改用 DensityWithImpact。",
                        "Pure Impact: whitens purely by density rise rate (impact) with no density region gate — any location (including fluid interior/bottom) whitens on rapid compression, not just the surface. Static regions don't whiten; use Impact Rise Min to filter weak disturbances. For surface-only foam use DensityWithImpact.",
                        "純 Impact：密度変化率（衝撃）のみで白くなり、密度領域ゲートを行いません——任意の位置（内部/水底含む）で急激な圧縮があれば白くなります。静止領域は白くなりません。表面のみの泡は DensityWithImpact を使用してください。"),
                    MessageType.Info);
            }

            // Impact Strength / Impact Rise Min：DensityWithImpact（冲击=密度上升率）与 Impact（纯冲击）共用；密度门(Foam Start/End)与速度门(Speed Min/Max)在上方对应块显示。 // Impact params for DensityWithImpact & Impact. // 衝撃感度。
            if (usesImpactParams && _gradientImpactStrength != null)
                EditorGUILayout.PropertyField(_gradientImpactStrength, new GUIContent("Impact Strength", _gradientImpactStrength.tooltip));

            // Impact Rise Min：冲击死区下限，排除「密度从低到高但变化很小」的轻微扰动伪冲击波。 // impact deadzone floor. // 衝撃デッドゾーン下限。
            if (usesImpactParams && _gradientImpactRiseMin != null)
                EditorGUILayout.PropertyField(_gradientImpactRiseMin, new GUIContent("Impact Rise Min", _gradientImpactRiseMin.tooltip));

            // Foam Persistence：两个动态来源（DensityWithImpact / DensityWithSpeed）都用——生成后按此时长消退。 // both dynamic sources. // 消退時長。
            if (usesPersistence && _gradientFoamPersistence != null)
            {
                EditorGUILayout.PropertyField(_gradientFoamPersistence, new GUIContent("Foam Persistence", _gradientFoamPersistence.tooltip));
                if (_gradientFoamPersistence.floatValue <= 0f)
                {
                    EditorGUILayout.HelpBox(
                        L("Foam Persistence = 0：泡沫只在生成那一刻出现、瞬间消失。设为 >0 可让泡沫在生成后按此时长（秒）逐渐消退：海浪≈0.4~1.2、奶泡≈3~8、啤酒≈8~20。",
                            "Foam Persistence = 0: foam appears only at the instant it is generated and vanishes immediately. Set > 0 so foam fades over this many seconds: sea≈0.4~1.2, milk≈3~8, beer≈8~20.",
                            "Foam Persistence = 0：泡は生成の瞬間のみ現れ即消えます。>0 にするとこの秒数で徐々に消えます：波≈0.4~1.2、ミルク≈3~8、ビール≈8~20。"),
                        MessageType.Info);
                }

                // Foam Persistence Curve：按密度比重映射持久度（乘数）。X=密度比（水面≈0.85、水底≈1.0），Y=乘在 Foam Persistence 上的倍率。恒 1=无影响。 // density→persistence multiplier curve. // 密度→持続度倍率カーブ。
                if (_gradientFoamPersistenceCurve != null)
                {
                    EditorGUILayout.PropertyField(_gradientFoamPersistenceCurve, new GUIContent("Foam Persistence Curve", _gradientFoamPersistenceCurve.tooltip));
                    if (_gradientFoamPersistence.floatValue <= 0f)
                    {
                        EditorGUILayout.HelpBox(
                            L("Foam Persistence Curve 需要 Foam Persistence > 0 才生效：曲线是乘在 Foam Persistence 上的倍率，基础为 0 时乘任何倍率仍为 0。要实现「水面持久、水底快速消散」：把 Foam Persistence 设为基础秒数，曲线在 X=0(水底) 处设较小值、X=1(水面) 处设较大值（如水底系数 1、水面系数 10）。X 轴表面度由 Foam Start/End 定义，请确保它们卡准你流体的水底/水面密度。",
                                "Foam Persistence Curve needs Foam Persistence > 0 to take effect: the curve is a multiplier on Foam Persistence, and any multiple of 0 is still 0. For \"surface persists, bottom dissipates fast\": set Foam Persistence to the base seconds and make the curve a small value at X=0 (bottom) and a larger one at X=1 (surface) (e.g. bottom 1, surface 10). The X-axis surfaceness is defined by Foam Start/End — make sure they match your fluid's bottom/surface density.",
                                "Foam Persistence Curve は Foam Persistence > 0 が前提です：カーブは Foam Persistence への倍率で、0 に何を掛けても 0 です。「表面は持続、水底は速く消える」には Foam Persistence を基礎秒数にし、カーブを X=0(水底) で小さく、X=1(表面) で大きく（例 水底 1、表面 10）。X 軸の表面度は Foam Start/End で定義されるため、流体の水底/表面密度に合わせてください。"),
                            MessageType.Info);
                    }
                }
            }

            // 渐变时间平滑（所有渐变子模式通用，逐流体独立）。 // Gradient temporal smoothing (all gradient sub-modes; per-fluid). // 全渐変モード共通。
            if (_gradientSmoothing != null)
                EditorGUILayout.PropertyField(_gradientSmoothing, new GUIContent("Gradient Smoothing", _gradientSmoothing.tooltip));

            EditorGUI.indentLevel--;
        }

        private void DrawScaleAndLifetimeHints()
        {
            if (_renderScale != null)
            {
                float scale = _renderScale.floatValue;
                if (scale < 1f || scale > 8f)
                {
                    EditorGUILayout.HelpBox(
                        L("RenderScale 建议取 1~8：metaball 融合需要远大于物理半径的可视 blob。",
                            "RenderScale recommended 1~8: metaball fusion needs visual blobs much larger than the physics radius.",
                            "RenderScale は 1~8 推奨：メタボール融合には物理半径より大きな可視 blob が必要です。"),
                        MessageType.Info);
                }
            }

            if (_defaultLifetime != null && Mathf.Approximately(_defaultLifetime.floatValue, 0f))
            {
                EditorGUILayout.HelpBox(
                    L("DefaultLifetime = 0：存活时间无限（不会自动消亡）。",
                        "DefaultLifetime = 0: infinite lifetime (particles never auto-expire).",
                        "DefaultLifetime = 0：寿命は無限（自動消滅しません）。"),
                    MessageType.None);
            }
        }

        // ---------------------------------------------------------------------------------------------------------

        // systemCopyBuffer 中渐变数据的标记前缀，用于校验粘贴内容合法性。 // Marker prefix for gradient data in systemCopyBuffer; validates paste content. // 貼り付け内容の検証用マーカー。
        private const string _gradientClipboardPrefix = "Liquid2DGradient:";

        /// <summary>
        /// 绘制 Gradient 字段并补回右键 Copy/Paste 菜单。<see cref="GradientUsageAttribute"/>(HDR) 会使 Unity 内置的
        /// 属性右键 Copy/Paste 丢失，此处在渐变行 rect 上捕获 ContextClick 自行还原该交互。
        /// Draw a Gradient field and restore the right-click Copy/Paste menu. A <see cref="GradientUsageAttribute"/> (HDR)
        /// drops Unity's built-in property Copy/Paste, so we capture ContextClick over the field rect and rebuild it.
        /// Gradient フィールドを描画し、右クリック Copy/Paste メニューを復元する（HDR で失われるため自前で再現）。
        /// </summary>
        private void DrawGradientWithCopyPaste(SerializedProperty prop, GUIContent label)
        {
            EditorGUILayout.PropertyField(prop, label);

            Event evt = Event.current;
            Rect rect = GUILayoutUtility.GetLastRect();
            if (evt.type != EventType.ContextClick || !rect.Contains(evt.mousePosition))
                return;

            // 捕获属性路径的副本供闭包使用（prop 在延迟回调触发时可能已失效）。 // Snapshot the path for the deferred menu callbacks (prop may be invalid when they fire). // 遅延コールバック用にパスを退避。
            string propertyPath = prop.propertyPath;
            bool canPaste = TryParseGradientFromClipboard(out _);

            GenericMenu menu = new GenericMenu();
            var paste = new GUIContent(L("粘贴", "Paste", "貼り付け"));
            menu.AddItem(new GUIContent(L("复制", "Copy", "コピー")), false, () => CopyGradientToClipboard(propertyPath));
            if (canPaste)
                menu.AddItem(paste, false, () => PasteGradientFromClipboard(propertyPath));
            else
                menu.AddDisabledItem(paste);
            menu.ShowAsContext();

            evt.Use();
        }

        private void CopyGradientToClipboard(string propertyPath)
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyPath);
            Gradient gradient = prop != null ? prop.gradientValue : null;
            if (gradient == null)
                return;
            EditorGUIUtility.systemCopyBuffer = _gradientClipboardPrefix + JsonUtility.ToJson(GradientClipboardData.From(gradient));
        }

        private void PasteGradientFromClipboard(string propertyPath)
        {
            if (!TryParseGradientFromClipboard(out Gradient gradient))
                return;
            SerializedProperty prop = serializedObject.FindProperty(propertyPath);
            if (prop == null)
                return;
            prop.gradientValue = gradient;
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>
        /// 尝试从系统剪贴板解析出 Gradient（校验标记前缀与 JSON）。 // Try to parse a Gradient from the system clipboard (validates prefix + JSON). // クリップボードから Gradient を解析。
        /// </summary>
        private static bool TryParseGradientFromClipboard(out Gradient gradient)
        {
            gradient = null;
            string buffer = EditorGUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(buffer) || !buffer.StartsWith(_gradientClipboardPrefix))
                return false;

            try
            {
                var data = JsonUtility.FromJson<GradientClipboardData>(buffer.Substring(_gradientClipboardPrefix.Length));
                gradient = data != null ? data.ToGradient() : null;
                return gradient != null;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Gradient 的可 JSON 序列化载体（含 HDR 颜色）。 // JSON-serializable carrier for a Gradient (HDR colors included). // Gradient の JSON 用データ。
        /// </summary>
        [System.Serializable]
        private class GradientClipboardData
        {
            public int Mode;
            public Color[] ColorKeyColors;
            public float[] ColorKeyTimes;
            public float[] AlphaKeyAlphas;
            public float[] AlphaKeyTimes;

            public static GradientClipboardData From(Gradient gradient)
            {
                var colorKeys = gradient.colorKeys;
                var alphaKeys = gradient.alphaKeys;
                var data = new GradientClipboardData
                {
                    Mode = (int)gradient.mode,
                    ColorKeyColors = new Color[colorKeys.Length],
                    ColorKeyTimes = new float[colorKeys.Length],
                    AlphaKeyAlphas = new float[alphaKeys.Length],
                    AlphaKeyTimes = new float[alphaKeys.Length],
                };
                for (int i = 0; i < colorKeys.Length; i++)
                {
                    data.ColorKeyColors[i] = colorKeys[i].color;
                    data.ColorKeyTimes[i] = colorKeys[i].time;
                }
                for (int i = 0; i < alphaKeys.Length; i++)
                {
                    data.AlphaKeyAlphas[i] = alphaKeys[i].alpha;
                    data.AlphaKeyTimes[i] = alphaKeys[i].time;
                }
                return data;
            }

            public Gradient ToGradient()
            {
                if (ColorKeyColors == null || ColorKeyTimes == null || AlphaKeyAlphas == null || AlphaKeyTimes == null
                    || ColorKeyColors.Length != ColorKeyTimes.Length || AlphaKeyAlphas.Length != AlphaKeyTimes.Length)
                    return null;

                var colorKeys = new GradientColorKey[ColorKeyColors.Length];
                for (int i = 0; i < colorKeys.Length; i++)
                    colorKeys[i] = new GradientColorKey(ColorKeyColors[i], ColorKeyTimes[i]);

                var alphaKeys = new GradientAlphaKey[AlphaKeyAlphas.Length];
                for (int i = 0; i < alphaKeys.Length; i++)
                    alphaKeys[i] = new GradientAlphaKey(AlphaKeyAlphas[i], AlphaKeyTimes[i]);

                var gradient = new Gradient { mode = (GradientMode)Mode };
                gradient.SetKeys(colorKeys, alphaKeys);
                return gradient;
            }
        }

        // 持久度曲线是否「非恒 1」（是否需要重映射持久度、是否给纯 Impact 补显 Foam Start/End）。采样若干点判定，与运行时烘焙口径一致。
        // Whether the persistence curve is non-constant-1 (needs remap; reveals Foam Start/End for pure Impact). Sampled a few points, matching the runtime bake. // 持続度カーブが非定数1か。
        private static bool IsCurveActive(SerializedProperty curveProp)
        {
            if (curveProp == null) return false;
            var c = curveProp.animationCurveValue;
            if (c == null || c.length == 0) return false;
            const int samples = 16;
            for (int i = 0; i < samples; i++)
                if (Mathf.Abs(c.Evaluate(i / (float)(samples - 1)) - 1f) > 1e-4f) return true;
            return false;
        }
    }
}
