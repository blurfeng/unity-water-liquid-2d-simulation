using System.Collections.Generic;
using Fs.Liquid2D.Localization;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;
using System.Reflection;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 2D 流体效果渲染特性。
    /// 我们使用 2D 球体模拟每个流体粒子，然后使用自定义 Shader 对球体进行渲染处理，模拟出流体效果。
    /// 2D fluid effect rendering feature.
    /// We use 2D spheres to simulate each fluid particle, then use custom Shader to render the spheres and simulate fluid effects.
    /// 2D流体エフェクトレンダリング機能。
    /// 2D球体を使用して各流体粒子をシミュレーションし、カスタムシェーダーで球体をレンダリング処理して流体効果をシミュレーションします。
    /// </summary>
    public class Liquid2DFeature : ScriptableRendererFeature
    {
        [SerializeField, LocalizationTooltip(
             "用于模糊流体粒子的 Shader。",
             "Shader used for blurring fluid particles.",
             "流体パーティクルをブラーするために使用されるシェーダー。")]
        private Shader shaderBlur;
        
        [SerializeField, LocalizationTooltip(
             "用于渲染流体效果的 Shader。",
             "Shader used for rendering fluid effects.",
             "流体エフェクトをレンダリングするために使用されるシェーダー。")]
        private Shader shaderEffect;
        
        [SerializeField, LocalizationTooltip(
             "流体效果设置。",
             "Fluid effect settings.",
             "流体エフェクト設定。")] 
        private Liquid2DRenderFeatureSettings renderFeatureSettings;

        /// <summary>
        /// 该 Feature 的名称标签（来自流体效果设置）。
        /// The name tag of this feature (from the fluid effect settings).
        /// この Feature の名前タグ（流体エフェクト設定から）。
        /// </summary>
        public string NameTag => renderFeatureSettings != null ? renderFeatureSettings.NameTag : null;

        /// <summary>
        /// 该 Feature 的流体效果设置（供编辑器工具读写；修改后会直接作用于渲染）。
        /// The fluid effect settings of this feature (read/written by editor tools; changes apply to rendering directly).
        /// この Feature の流体エフェクト設定（エディタツールが読み書き。変更は描画に直接反映されます）。
        /// </summary>
        public Liquid2DRenderFeatureSettings RenderFeatureSettings => renderFeatureSettings;

        private Liquid2DPass _liquid2DPass;
#if UNITY_6000_0_OR_NEWER
        // 2D Renderer 下液体受光的前置 Pass（设 2D 光照全局纹理的默认值）。 // Pre-pass for liquid lighting under the 2D Renderer. // 2D Renderer の受光用前置 Pass。
        private Liquid2DLightDefaultsPass _lightDefaultsPass;
#endif
        // 是否已按渲染器声明 Color 输入。 // Whether the Color input was declared for the renderer. // レンダラーに応じて Color 入力を宣言済みか。
        private bool _colorInputConfigured;
        private Material _materialBlur;
        private Material _materialEffect;
        
        private void Awake()
        {
            CheckSettings();
        }
        
        private void OnValidate()
        {
            CheckSettings();
        }
        
        private void CheckSettings()
        {
            if (!shaderBlur)
            {
                shaderBlur = Shader.Find("Custom/URP/2D/Liquid2DBlur");
            }
            if (!shaderEffect)
            {
                shaderEffect = Shader.Find("Custom/URP/2D/Liquid2DEffect");
            }
            if (renderFeatureSettings == null)
            {
                renderFeatureSettings = new Liquid2DRenderFeatureSettings();
            }
        }

        public override void Create()
        {
            CheckSettings();

            // URP 会重复调用 Create()，先释放上一次的 Pass（连同它的材质与网格）。 // URP calls Create() repeatedly; release the previous pass (with its materials and mesh) first. // URP は Create() を繰り返し呼ぶため、前回の Pass（マテリアルとメッシュ含む）を先に解放。
            _liquid2DPass?.Dispose();
            _liquid2DPass = null;
            
            // 检查 Shader 是否可用。 // Check if Shader is available. // シェーダーが利用可能かチェック。
            if (!shaderBlur || !shaderBlur.isSupported ||
                !shaderEffect || !shaderEffect.isSupported)
            {
                Debug.LogWarning(
                    $"Liquid2dFeature: Missing or unsupported shader for {GetType().Name}. Liquid2dPass feature will not execute.");
                return;
            }
            
            // 使用 shader 创建材质，并创建 Pass。 // Create materials using shader and create Pass. // シェーダーを使用してマテリアルを作成し、Passを作成。
            _materialBlur = new Material(shaderBlur);
            _materialEffect = new Material(shaderEffect);
            _materialBlur.renderQueue = 3000;
            _materialEffect.renderQueue = 3000;
            _liquid2DPass = new Liquid2DPass(_materialBlur, _materialEffect, renderFeatureSettings);
#if UNITY_6000_0_OR_NEWER
            _lightDefaultsPass = new Liquid2DLightDefaultsPass();
#endif
            _colorInputConfigured = false;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            // Overlay 相机与 Base 相机共用画面，再画会多出一份液体；预览相机和反射探针相机也不画。
            // An Overlay camera shares the Base camera's image, so drawing again would duplicate the liquid; preview and reflection probe cameras are skipped too.
            // Overlay カメラは Base カメラと画面を共有し、再描画すると液体が二重になる。プレビューとリフレクションプローブのカメラも描画しない。
            if (renderingData.cameraData.renderType == CameraRenderType.Overlay ||
                renderingData.cameraData.cameraType == CameraType.Preview ||
                renderingData.cameraData.cameraType == CameraType.Reflection)
                return;

            // 相机输出到只有深度的 RenderTexture：没有颜色可画，拿它建颜色纹理还会每帧报错。
            // The camera renders to a depth-only RenderTexture: there is no color to draw to, and creating color textures from it fails every frame.
            // カメラの出力先が深度のみの RenderTexture：描く色が無く、それを元にカラーテクスチャを作ると毎フレームエラーになる。
            var target = renderingData.cameraData.targetTexture;
            if (target && target.graphicsFormat == GraphicsFormat.None) return;

            // 编辑模式里打开场景时，Unity 会把材质和 Pass 的网格当成没用到的资产卸掉，编辑模式预览要画时重建。 // When a scene is opened in edit mode, Unity unloads the materials and the pass's mesh as unused assets; recreate them for the edit-mode preview. // 編集モードでシーンを開くと、マテリアルと Pass のメッシュは未使用アセットとして破棄される。編集モードのプレビュー用に作り直す。
            if (_liquid2DPass != null && !_materialBlur && Liquid2DSimulation.GetRenderableAliveCount(NameTag) > 0) Create();

            // 确认 Pass 和材质是否可用。 // Confirm if Pass and materials are available. // Passとマテリアルが利用可能かを確認。
            if (_liquid2DPass == null || _materialBlur == null || _materialEffect == null)
            {
                // Debug.LogWarning($"Liquid2dFeature: Missing Liquid2d Pass. {GetType().Name} render pass will not execute.");
                return;
            }

            // 没有要画的粒子就不加 Pass，免得白占一张中间纹理。 // No particles to draw: skip the pass so no intermediate texture is forced. // 描画する粒子が無ければ Pass を追加せず、中間テクスチャを要求しない。
            if (Liquid2DSimulation.GetRenderableAliveCount(NameTag) == 0) return;

#if UNITY_6000_0_OR_NEWER
            // 光照开关可能由 Volume 在 Pass 内打开，所以 2D Renderer 下总是加上；它只设几个全局值，不画东西。
            // Lighting may be turned on by a Volume inside the Pass, so always add it under the 2D Renderer; it only sets a few globals and draws nothing.
            // ライティングは Volume で Pass 内から有効化され得るため 2D Renderer では常に追加（グローバル設定のみで描画しない）。
            if (!(renderer is UniversalRenderer)) renderer.EnqueuePass(_lightDefaultsPass);
#endif
            // 没有中间颜色纹理时整个相机会黑屏；requiresIntermediateTexture 管不到的渲染器用 Color 输入来要。
            // Without an intermediate color texture the whole camera goes black; renderers not covered by requiresIntermediateTexture get it through the Color input.
            // 中間カラーテクスチャが無いとカメラ全体が黒くなる。requiresIntermediateTexture が効かないレンダラーでは Color 入力で要求する。
            if (!_colorInputConfigured)
            {
                _colorInputConfigured = true;
                if (NeedsColorInput(renderer)) _liquid2DPass.ConfigureInput(ScriptableRenderPassInput.Color);
            }
            renderer.EnqueuePass(_liquid2DPass);
        }

        // 2D Renderer 总是声明：不会多拷贝，而 URP 14 没有 requiresIntermediateTexture，Unity 6000.2 的 2D Renderer 也不读它。
        // The 2D Renderer always declares it: no extra copy, and URP 14 has no requiresIntermediateTexture while the 2D Renderer of Unity 6000.2 ignores it.
        // 2D Renderer では常に宣言する。追加コピーは無く、URP 14 には requiresIntermediateTexture が無い上、Unity 6000.2 の 2D Renderer はそれを読まない。
        // Universal Renderer 声明 Color 输入会多一次颜色拷贝：Unity 6 用 requiresIntermediateTexture 就够；URP 14 只在 Intermediate Texture 为 Auto 时声明；该设置没有公开接口，只能反射，读不到按 Auto 处理。
        // Declaring Color input costs the Universal Renderer an extra color copy: Unity 6 relies on requiresIntermediateTexture; URP 14 declares it only when Intermediate Texture is Auto. The
        // setting has no public API, hence reflection, and is treated as Auto when unreadable.
        // Universal Renderer では Color 入力の宣言でコピーが 1 回増える。Unity 6 は requiresIntermediateTexture で足り、URP 14 は Intermediate Texture が Auto のときだけ宣言する。公開 API が無いのでリフレクションで読み、読めなければ Auto 扱い。
        private static bool NeedsColorInput(ScriptableRenderer renderer)
        {
            if (!(renderer is UniversalRenderer)) return true;
#if UNITY_6000_0_OR_NEWER
            return false;
#else
            var field = typeof(UniversalRenderer).GetField("m_IntermediateTextureMode", BindingFlags.Instance | BindingFlags.NonPublic);
            return !(field?.GetValue(renderer) is IntermediateTextureMode mode) || mode == IntermediateTextureMode.Auto;
#endif
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _liquid2DPass?.Dispose();
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// 检查指定 Camera 使用的 ScriptableRenderer 上，是否存在 renderFeatureSettings.nameTag 与 nameTag 相同的 Liquid2DFeature。
        /// Check if the ScriptableRenderer used by the specified Camera has a Liquid2DFeature with renderFeatureSettings.nameTag same as nameTag.
        /// 指定されたカメラが使用するScriptableRendererに、renderFeatureSettings.nameTagがnameTagと同じLiquid2DFeatureが存在するかどうかを確認します。
        /// </summary>
        /// <param name="nameTag"></param>
        /// <param name="camera"></param>
        /// <returns></returns>
        public static bool HasFeatureWithNameTag(string nameTag, Camera camera)
        {
            if (string.IsNullOrEmpty(nameTag) || camera == null) return false;

            var additional = camera.GetUniversalAdditionalCameraData();
            if (!additional) return false;

            var renderer = additional.scriptableRenderer;
            if (renderer == null) return false;

            // 通过反射尝试获取 renderer 的 rendererFeatures（支持不同 URP 版本的命名）。
            object featuresObj =
                renderer.GetType().GetProperty("rendererFeatures", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    ?.GetValue(renderer)
                ?? renderer.GetType().GetField("m_RendererFeatures", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    ?.GetValue(renderer)
                ?? renderer.GetType().GetField("rendererFeatures", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    ?.GetValue(renderer);

            if (featuresObj is IEnumerable<ScriptableRendererFeature> features)
            {
                foreach (var f in features)
                {
                    if (f is Liquid2DFeature feature)
                    {
                        var settings = feature.renderFeatureSettings;
                        if (settings != null && string.Equals(settings.NameTag, nameTag, System.StringComparison.Ordinal))
                            return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 检查主相机使用的 ScriptableRenderer 上，是否存在 renderFeatureSettings.nameTag 与 nameTag 相同的 Liquid2DFeature。
        /// Check if the ScriptableRenderer used by the main Camera has a Liquid2DFeature with renderFeatureSettings.nameTag same as nameTag.
        /// 主カメラが使用するScriptableRendererに、renderFeatureSettings.nameTagがnameTagと同じLiquid2DFeatureが存在するかどうかを確認します。
        /// </summary>
        /// <param name="nameTag"></param>
        /// <returns></returns>
        public static bool HasFeatureWithNameTag(string nameTag)
        {
            return HasFeatureWithNameTag(nameTag, Camera.main);
        }
#endif
    }
}