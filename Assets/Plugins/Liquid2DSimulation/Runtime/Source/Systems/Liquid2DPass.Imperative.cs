// 单源：Unity 2022.3 / URP 14 命令式渲染路径（无 Render Graph）。仅在非 U6（URP17 以下）编译；U6 走 Liquid2DPass.cs 的 Render Graph 版本。
#if !UNITY_6000_0_OR_NEWER
using System.Collections.Generic;
using Fs.Liquid2D.Volumes;
using Unity.Mathematics;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fs.Liquid2D
{
    /// <summary>
    /// 2D 流体渲染 Pass（Unity 2022.3 / URP 14 移植版）。
    /// 从 Unity 6 的 Render Graph 版本（RecordRenderGraph）改写为 URP14 Compatibility Mode 的命令式 Execute。
    /// 流程与 Unity 6 一致：背景拷贝（按需）与粒子底图 → 从仿真绘制粒子 → 迭代模糊+核心保持 →
    /// 障碍物/遮挡物渲染层纹理 → Liquid2DEffect 合成 → 调试显示 Overlay。
    /// Ported from the Unity 6 Render Graph pass; rewritten imperatively for URP 14 (no Render Graph).
    /// </summary>
    public class Liquid2DPass : ScriptableRenderPass
    {
        /// <summary>
        /// Shader 属性 ID。 // Shader property IDs. // シェーダープロパティID。
        /// </summary>
        private static class ShaderIds
        {
            internal static readonly int MainTexId = Shader.PropertyToID("_MainTex");
            internal static readonly int SecondTex = Shader.PropertyToID("_SecondTex");
            internal static readonly int OpacityTex = Shader.PropertyToID("_OpacityTex"); // 独立透明度场源纹理(RG)：模糊/合成的第二源。 // Independent opacity field source (RG): 2nd source for blur/composite. // 独立透明度場ソース(RG)。
            internal static readonly int ColorId = Shader.PropertyToID("_Color");
            internal static readonly int Opacity = Shader.PropertyToID("_Opacity"); // CPU 路径逐实例最终透明度倍率 O。 // CPU path per-instance opacity multiplier O. // CPU 逐実例 O。
            internal static readonly int ColorIntensityId = Shader.PropertyToID("_ColorIntensity");
            internal static readonly int BlurOffsetId = Shader.PropertyToID("_BlurOffset");
            internal static readonly int Cutoff = Shader.PropertyToID("_Cutoff");
            internal static readonly int ObstructorTex = Shader.PropertyToID("_ObstructorTex");
            internal static readonly int OccluderTex = Shader.PropertyToID("_OccluderTex");
            internal static readonly int OpacityScaleOffset = Shader.PropertyToID("_OpacityScaleOffset");
            internal static readonly int EdgeEnd = Shader.PropertyToID("_EdgeEnd");
            internal static readonly int EdgeMixStart = Shader.PropertyToID("_EdgeMixStart");
            internal static readonly int EdgeColor = Shader.PropertyToID("_EdgeColor");
            internal static readonly int BackgroundTex = Shader.PropertyToID("_BackgroundTex");

            // 扰动相关。 // Distortion related. // 歪み関連。
            internal static readonly int Magnitude = Shader.PropertyToID("_Magnitude");
            internal static readonly int Frequency = Shader.PropertyToID("_Frequency");
            internal static readonly int Amplitude = Shader.PropertyToID("_Amplitude");
            internal static readonly int DistortSpeed = Shader.PropertyToID("_DistortSpeed");
            internal static readonly int DistortTimeFactors = Shader.PropertyToID("_DistortTimeFactors");
            internal static readonly int NoiseCoordOffset = Shader.PropertyToID("_NoiseCoordOffset");

            // 像素化相关。 // Pixelation related. // ピクセル化関連。
            internal static readonly int PixelSize = Shader.PropertyToID("_PixelSize");

            // GPU 常驻粒子绘制相关（当前 CPU 优先，GPU 路径保留待验证）。 // GPU-resident particle draw (deferred).
            internal static readonly int PositionsBuf = Shader.PropertyToID("_Positions");
            internal static readonly int ColorsBuf = Shader.PropertyToID("_Colors");
            internal static readonly int RadiiBuf = Shader.PropertyToID("_Radii");
            internal static readonly int TypeIdsBuf = Shader.PropertyToID("_TypeIds");
            internal static readonly int ActiveIdxBuf = Shader.PropertyToID("_ActiveIndices");
            internal static readonly int TargetType = Shader.PropertyToID("_TargetType");
            internal static readonly int RenderScale = Shader.PropertyToID("_RenderScale");

            // GPU 渐变颜色映射相关。 // GPU gradient color-mapping related. // GPU 渐変カラーマッピング関連。
            internal static readonly int RenderScalarsBuf = Shader.PropertyToID("_RenderScalars"); // 平滑标量 float3 (x=密度, y=速度, z=Impact 冲击泡沫累加器 F)。 // smoothed scalars float3 (x=density, y=speed, z=Impact accumulator F). // 平滑スカラー。
            internal static readonly int GradientLut = Shader.PropertyToID("_GradientLut");
            internal static readonly int OpacityLut = Shader.PropertyToID("_OpacityLut"); // GPU 路径透明度 LUT。 // GPU path opacity LUT. // GPU 透明度 LUT。
            internal static readonly int UseGradient = Shader.PropertyToID("_UseGradient");
            internal static readonly int GradientSource = Shader.PropertyToID("_GradientSource");
            internal static readonly int GradientSpeedMin = Shader.PropertyToID("_SpeedMin");
            internal static readonly int GradientSpeedMax = Shader.PropertyToID("_GradientSpeedMax");
            internal static readonly int RestDensity = Shader.PropertyToID("_RestDensity");
            internal static readonly int FoamStart = Shader.PropertyToID("_FoamStart");
            internal static readonly int FoamEnd = Shader.PropertyToID("_FoamEnd");

            // 液体受光。 // Liquid lighting. // 液体の受光。
            internal static readonly int LightModTex = Shader.PropertyToID("_LiquidLightModTex");
            internal static readonly int LightAddTex = Shader.PropertyToID("_LiquidLightAddTex");
            internal static readonly int LiquidAmbient = Shader.PropertyToID("_LiquidAmbient");
            internal static readonly int LiquidAdditionalLightsCount = Shader.PropertyToID("_LiquidAdditionalLightsCount");
        }

        // 阻挡物、遮挡物按这些 Pass 绘制：URP 的两种 Forward，以及没写 LightMode 的（URP/Unlit、很多自写 Shader）。
        // Obstructors and occluders are drawn with these passes: URP's two Forward tags, and passes without a LightMode (URP/Unlit, many custom shaders).
        // 障害物・遮蔽物はこれらの Pass で描画：URP の 2 種類の Forward と、LightMode の無い Pass（URP/Unlit や多くの自作シェーダー）。
        private static readonly List<ShaderTagId> _layerShaderTags = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit"),
        };
        // 2D Renderer 下再补画一遍 Universal2D，照顾只写了这个 Pass 的 Shader。Sprite 的 Shader 两种 Pass 都有，正常混合会让半透明边缘变实，所以这一遍取最大值。
        // Under the 2D Renderer, Universal2D is drawn on top for shaders that only have that pass. Sprite shaders have both, and blending twice would harden their soft edges, so this draw takes the maximum.
        // 2D Renderer では Universal2D だけを持つシェーダーのためにもう一度描画。Sprite のシェーダーは両方を持ち、二重ブレンドで半透明の縁が濃くなるため、この描画は最大値を取る。
        private static readonly ShaderTagId _universal2DTag = new ShaderTagId("Universal2D");
        private static readonly RenderStateBlock _maxBlend = new RenderStateBlock(RenderStateMask.Blend)
        {
            blendState = new BlendState
            {
                blendState0 = new RenderTargetBlendState(ColorWriteMask.All, BlendMode.One, BlendMode.One, BlendMode.One, BlendMode.One, BlendOp.Max, BlendOp.Max)
            }
        };

        // 独立透明度场关键字（粒子/模糊/合成三处 shader 共用）。开启时绑定第二渲染目标(RG)：R=Σ覆盖×O, G=Σ覆盖。
        // Independent opacity field keyword (shared by the particle/blur/composite shaders). When on, a second RG target is bound.
        // 独立透明度場キーワード（粒子/ブラー/合成の3シェーダーで共有）。
        private const string OpacityFieldKeyword = "_OPACITY_FIELD";

        // ── 材质（惰性创建）Materials (lazy) ──────────────────────────────────
        private Material _materialBlur;   // 流体模糊材质（由 Feature 传入）。
        private Material _materialEffect;  // 流体效果材质（由 Feature 传入）。
        private bool IsValidMat => _materialBlur && _materialEffect;

        private const string ShaderPathBlurCombineTwo = "Custom/URP/2D/CombineTwo";
        private Material _materialBlurCombineTwo;
        private Material MaterialBlurCombineTwo
        {
            get
            {
                if (!_materialBlurCombineTwo)
                    _materialBlurCombineTwo = CoreUtils.CreateEngineMaterial(ShaderPathBlurCombineTwo);
                return _materialBlurCombineTwo;
            }
        }

        private const string ShaderPathGrabAsBg = "Custom/URP/2D/GrabAsBg";
        private Material _materialGrabAsBg;
        private Material MaterialGrabAsBg
        {
            get
            {
                if (!_materialGrabAsBg)
                    _materialGrabAsBg = CoreUtils.CreateEngineMaterial(ShaderPathGrabAsBg);
                return _materialGrabAsBg;
            }
        }

        private const string ShaderPathParticleGpu = "Custom/URP/2D/Liquid2DParticleGpu";
        private Material _materialParticleGpu;
        private Material MaterialParticleGpu
        {
            get
            {
                if (!_materialParticleGpu) _materialParticleGpu = CoreUtils.CreateEngineMaterial(ShaderPathParticleGpu);
                return _materialParticleGpu;
            }
        }

        private const string ShaderPathClone = "Custom/URP/2D/Clone";
        private Material _materialClone;

        // ── 绘制缓存 Draw caches ──────────────────────────────────────────────
        private readonly Mesh _quadMesh;
        private const int MaxInstancesPerBatch = 1023;
        private readonly Matrix4x4[] _matricesCache = new Matrix4x4[MaxInstancesPerBatch];
        private readonly Vector4[] _colorArrayCache = new Vector4[MaxInstancesPerBatch];
        // CPU 路径逐实例最终透明度倍率 O 缓存（仅独立透明度场启用时填充）。 // CPU path per-instance opacity multiplier O cache (filled only when the opacity field is active). // CPU 逐実例 O キャッシュ。
        private readonly float[] _opacityArrayCache = new float[MaxInstancesPerBatch];
        private readonly Plane[] _frustumPlanes = new Plane[6];

        // 描述符绘制顺序缓存（按 RenderOrder 升序的 typeId 列：值小者先画=下层、值大者后画=上层）。复用避免每帧分配。
        // Descriptor draw-order cache (typeIds sorted ascending by RenderOrder: smaller draws first = below, larger last = on top). Reused to avoid per-frame allocation.
        // 記述子の描画順キャッシュ（RenderOrder 昇順の typeId 列）。再利用。
        private readonly List<int> _drawOrderCache = new List<int>(16);
        private readonly DescriptorDrawOrderComparer _drawOrderComparer = new DescriptorDrawOrderComparer();

        // 描述符材质 → 本 Pass 的运行时实例。CPU 路径只在实例上切 _OPACITY_FIELD，不改共享 .mat 资产（否则编辑器 Play 后保存会把关键字写进资产）。
        // Descriptor material → this Pass's runtime instance. The CPU path toggles _OPACITY_FIELD on the instance only, never on the
        // shared .mat asset (else saving after Play in the editor writes the keyword into the asset). // 記述子材質→本 Pass の実行時インスタンス（共有アセットを汚さない）。
        private readonly Dictionary<Material, Material> _particleMaterialInstances = new Dictionary<Material, Material>();

        // 描述符绘制顺序比较器：按 RenderSettings.RenderOrder 升序排序 typeId；同值按 typeId 升序（=注册顺序）保证确定。复用单实例避免每帧分配。
        // Descriptor draw-order comparer: sorts typeIds ascending by RenderOrder; ties break by typeId (registration order) for determinism. Single reused instance.
        // 記述子の描画順コンパレータ：RenderOrder 昇順、同値は typeId 昇順で決定的に。単一インスタンスを再利用。
        private sealed class DescriptorDrawOrderComparer : IComparer<int>
        {
            public IReadOnlyList<Liquid2DParticleDescriptor> Descriptors;

            public int Compare(int a, int b)
            {
                int c = OrderOf(a).CompareTo(OrderOf(b));
                return c != 0 ? c : a.CompareTo(b);
            }

            private int OrderOf(int typeId)
            {
                var d = Descriptors[typeId];
                var rs = d ? d.RenderSettings : null;
                return rs != null ? rs.RenderOrder : 0;
            }
        }

        // 按 RenderOrder 生成描述符绘制顺序，填入复用列表。值小者先画（下层）、值大者后画（上层）；同值按 typeId 稳定。order 内是真实 typeId（绘制时仍用它做 typeArr==t 过滤与 _TargetType）。
        // Build the descriptor draw order by RenderOrder into the reused list. The list holds real typeIds (still used for the typeArr==t filter and _TargetType at draw time). // RenderOrder で描画順を生成。値は実 typeId。
        private static void BuildDrawOrder(
            IReadOnlyList<Liquid2DParticleDescriptor> descriptors, List<int> order, DescriptorDrawOrderComparer comparer)
        {
            order.Clear();
            int n = descriptors.Count;
            for (int t = 0; t < n; t++) order.Add(t);
            if (n > 1)
            {
                comparer.Descriptors = descriptors;
                order.Sort(comparer);
            }
        }

        private readonly MaterialPropertyBlock _mpbParticle = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock _mpbBlur = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock _mpbEffect = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock _mpbGrabAsBg = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock _mpbCombineCore = new MaterialPropertyBlock();

        private readonly Liquid2DRenderFeatureSettings _settingsDefault;
        private readonly Liquid2DRenderFeatureSettings _settings;

        private RTHandle _cameraColorRT;      // 相机颜色目标（renderer 持有，勿释放）。

        // ── 临时 RT：每次 Execute 按需从 Unity 的 RT 池借，相机提交之后归还 ──
        // 池按尺寸和格式配对，所以几台不同尺寸的相机轮流用也不会反复重建；没有液体时几帧后自动释放。同一台相机的几个 Feature 经 _idleRTs 共用一套。
        // Temporary RTs: borrowed from Unity's RT pool on demand in each Execute and returned once the camera has been submitted. The pool matches by size and format, so cameras of
        // different sizes never force a rebuild, and everything is freed a few frames after the liquid is gone. Several Features on one camera share one set through _idleRTs.
        // 一時 RT：Execute ごとに Unity の RT プールから必要な分だけ借り、カメラの送信後に返却。サイズと形式で照合されるため、サイズの異なるカメラでも作り直しが起きず、液体が無くなれば数フレームで解放される。同じカメラの複数 Feature は _idleRTs で 1 組を共有。
        private readonly List<RenderTexture> _tempRTs = new List<RenderTexture>(16);
        // 本相机里前面的液体 Pass 用完的 RT。提交之前不能还给 Unity：CommandBuffer.GetTemporaryRT 到提交时才分配，别的 Pass 会拿到同一张，内容被液体改写。
        // RTs earlier liquid passes of this camera are done with. They must not go back to Unity before submission: CommandBuffer.GetTemporaryRT allocates at submission time, so another pass would get the same texture and have it overwritten by the liquid.
        // このカメラで先の液体 Pass が使い終えた RT。送信前に Unity へ返してはならない：CommandBuffer.GetTemporaryRT は送信時に確保するため、別の Pass が同じ RT を得て液体に上書きされる。
        private static readonly List<RenderTexture> _idleRTs = new List<RenderTexture>(16);
        private RenderTextureDescriptor _mainDesc; // 全分辨率 HDR。 // Full-res HDR. // 全解像度 HDR。
        private RenderTextureDescriptor _blurDesc; // 按 ScaleFactor 降采样。 // Downscaled by ScaleFactor. // ScaleFactor で縮小。
        private GraphicsFormat _cameraFormat; // 相机颜色的格式，背景拷贝用。 // Camera color format, for the background copy. // カメラカラーの形式（背景コピー用）。

        // 液体受光仅 Universal Renderer 支持；2022 的 2D Renderer 画完 sprite 就释放了光照纹理，取不到。
        // Liquid lighting works under the Universal Renderer only; on 2022 the 2D Renderer releases its light textures right after drawing sprites.
        // 液体の受光は Universal Renderer のみ。2022 の 2D Renderer は sprite 描画後にライトテクスチャを解放する。
        private const int EffectPassLight3D = 2; // Liquid2DEffect 的 3D 光照 Pass。 // Liquid2DEffect's 3D lighting pass.
        private static readonly Vector3[] _ambientDirs = new Vector3[1];
        private static readonly Color[] _ambientResults = new Color[1];

        // MRT 目标数组，复用避免每帧分配。 // Reused MRT target arrays.
        private readonly RenderTargetIdentifier[] _particleMrt = new RenderTargetIdentifier[2]; // 粒子绘制 MRT[颜色, 透明度场(RG)]。 // particle MRT[color, opacity field]. // 粒子 MRT。
        private readonly RenderTargetIdentifier[] _blurMrt = new RenderTargetIdentifier[2];     // 模糊 MRT[颜色, 透明度场(RG)]。 // blur MRT[color, opacity field]. // ブラー MRT。
        private static readonly RenderBufferLoadAction[] _mrtDontLoad = { RenderBufferLoadAction.DontCare, RenderBufferLoadAction.DontCare };
        private static readonly RenderBufferStoreAction[] _mrtStore = { RenderBufferStoreAction.Store, RenderBufferStoreAction.Store };

        private FilteringSettings _obstructorFilteringSettings;
        private FilteringSettings _occluderFilteringSettings;

        public Liquid2DPass(Material materialBlur, Material materialEffect, Liquid2DRenderFeatureSettings settings)
        {
            _materialBlur = materialBlur;
            _materialEffect = materialEffect;

            _settingsDefault = settings;
            _settings = settings.Clone();

            _quadMesh = GenerateQuadMesh();

            SetObstructorFilteringSettings();
            SetOccluderFilteringSettings();

            RenderPipelineManager.endCameraRendering -= ReturnTempRTs; // 静态方法，只订阅一次。 // Static handler, subscribe once. // 静的メソッドなので登録は一度だけ。
            RenderPipelineManager.endCameraRendering += ReturnTempRTs;

            // 设置 Pass 执行时机。 // Set the execution timing of the Pass.
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        }

        public void Dispose()
        {
            CoreUtils.Destroy(_materialBlur); _materialBlur = null;
            CoreUtils.Destroy(_materialBlurCombineTwo); _materialBlurCombineTwo = null;
            CoreUtils.Destroy(_materialEffect); _materialEffect = null;
            CoreUtils.Destroy(_materialParticleGpu); _materialParticleGpu = null;
            CoreUtils.Destroy(_materialClone); _materialClone = null;
            CoreUtils.Destroy(_materialGrabAsBg); _materialGrabAsBg = null;
            foreach (var instance in _particleMaterialInstances.Values) CoreUtils.Destroy(instance);
            _particleMaterialInstances.Clear();
            CoreUtils.Destroy(_quadMesh);
        }

        // ── OnCameraSetup：合并设置 + 缓存 RT 描述 ──────────────
        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            // 先合并设置，使下面的 blur 描述符使用当前帧的 ScaleFactor。 // Merge settings first so blur desc uses current ScaleFactor.
            UpdateSettings();

            if (!IsValidMat) return;

            // 主纹理描述符（全分辨率 HDR）。 // Main descriptor (full-res HDR).
            var camDesc = renderingData.cameraData.cameraTargetDescriptor;
            RenderTextureDescriptor mainDesc = camDesc;
            mainDesc.msaaSamples = 1;
            mainDesc.depthBufferBits = 0;
            mainDesc.useMipMap = false;
            mainDesc.autoGenerateMips = false;
            mainDesc.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat; // HDR，色彩混合与扭曲采样需要。

            // 模糊描述符（按 ScaleFactor 降采样）。 // Blur descriptor (downscaled by ScaleFactor).
            int sf = (int)_settings.Blur.ScaleFactor;
            RenderTextureDescriptor blurDesc = mainDesc;
            blurDesc.width = Mathf.Max(1, camDesc.width / sf);
            blurDesc.height = Mathf.Max(1, camDesc.height / sf);
            _mainDesc = mainDesc;
            _blurDesc = blurDesc;
            _cameraFormat = camDesc.graphicsFormat;
        }

        private RenderTexture GetTempRT(RenderTextureDescriptor desc, string name, GraphicsFormat format = GraphicsFormat.R16G16B16A16_SFloat)
        {
            desc.graphicsFormat = format;
            int idle = _idleRTs.Count - 1;
            while (idle >= 0 && (_idleRTs[idle].width != desc.width || _idleRTs[idle].height != desc.height || _idleRTs[idle].graphicsFormat != format)) idle--;
            RenderTexture rt;
            if (idle >= 0)
            {
                rt = _idleRTs[idle];
                _idleRTs.RemoveAt(idle);
            }
            else
            {
                rt = RenderTexture.GetTemporary(desc);
                rt.filterMode = FilterMode.Bilinear;
                rt.wrapMode = TextureWrapMode.Clamp;
            }
            rt.name = GetName(name); // 帧调试器里好认。 // Readable in the Frame Debugger. // Frame Debugger で識別しやすく。
            _tempRTs.Add(rt);
            return rt;
        }

        // URP 在相机提交之后触发 endCameraRendering。 // URP raises endCameraRendering after the camera has been submitted. // URP はカメラの送信後に endCameraRendering を呼ぶ。
        private static void ReturnTempRTs(ScriptableRenderContext context, Camera camera)
        {
            foreach (var rt in _idleRTs) RenderTexture.ReleaseTemporary(rt);
            _idleRTs.Clear();
        }

        // ── Execute：整条链的命令式编排 ───────────────────────────────────────
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (!IsValidMat) return;

            // 若本 Feature（按 nameTag）本帧没有可渲染粒子，则跳过整条链。 // Early-out when nothing to render.
            if (Liquid2DSimulation.GetRenderableAliveCount(_settings.NameTag) == 0) return;

            // 在这里取而不是 OnCameraSetup：URP 14 先跑完所有 Pass 的 OnCameraSetup，之后前面的 Pass 用 Blit(cmd, ref renderingData, material) 会交换颜色缓冲。
            // Read here, not in OnCameraSetup: URP 14 runs every pass's OnCameraSetup first, and an earlier pass using Blit(cmd, ref renderingData, material) then swaps the color buffers.
            // OnCameraSetup ではなくここで取得：URP 14 は全 Pass の OnCameraSetup を先に実行し、その後に前の Pass の Blit(cmd, ref renderingData, material) がカラーバッファを入れ替える。
            _cameraColorRT = renderingData.cameraData.renderer.cameraColorTargetHandle;

            // 预热渐变 LUT（主线程创建纹理），并返回本 Feature 本帧是否有含非恒1透明度曲线的 Gradient 粒子（决定是否启用独立透明度场链路）。
            // Warm up gradient LUTs (creates textures on the main thread) and return whether any Gradient particle this feature draws
            // has a non-constant-1 opacity curve (drives the independent-opacity-field path). // 渐変 LUT を予熱、独立透明度場の要否を返す。
            bool opacityFieldActive = PrepareGradientLuts();

            bool isSceneView = renderingData.cameraData.cameraType == CameraType.SceneView;

            // 独立透明度场：仅在有非恒1透明度曲线的 Gradient 粒子且非场景视图时启用（场景视图直接绘制到相机、无后续模糊/合成，不需要）。
            // Enabled only when a Gradient particle has a non-constant-1 opacity curve and this is not the scene view. // 独立透明度場の有効判定。
            bool useOpacityField = opacityFieldActive && !isSceneView;

            CommandBuffer cmd = CommandBufferPool.Get("Liquid2D");
            try
            {
                // 1. Scene 视图：只画粒子到相机颜色即返回（不做模糊/效果，便于编辑），finally 会刷入已入队的绘制。
                if (isSceneView)
                {
                    cmd.SetRenderTarget(_cameraColorRT);
                    ExecuteParticles(cmd, ref renderingData, false);
                    return;
                }

                // 2. 背景拷贝：合成时要写相机颜色，又要按偏移采样它。只有扭曲和像素化背景用得到；格式与相机颜色相同，不多占带宽。
                // 2. Background copy: the composite writes the camera color while sampling it at an offset. Only distortion and the pixelated background use it; it has the camera color's format, so no extra bandwidth.
                // 2. 背景コピー：合成はカメラカラーへ書き込みつつオフセットして読む。使うのは歪みと背景ピクセル化のみ。カメラカラーと同じ形式。
                RenderTexture background = null;
                if (_settings.NeedsBackground)
                {
                    background = GetTempRT(_mainDesc, "Background", _cameraFormat);
                    ExecuteGrabAsBg(cmd, background, 0f);
                }

                // 粒子直接画在模糊分辨率，画完就是第一张模糊输入；先按全分辨率混合再缩小，多出来的像素没有用处。不模糊时合成直接采样粒子图，仍用全分辨率。
                // Particles are drawn at the blur resolution, and the result is the first blur input; blending at full resolution and shrinking afterwards only wastes pixels. Without blur the composite samples the particle texture directly, so it stays at full resolution.
                // 粒子はブラー解像度で直接描画し、そのまま最初のブラー入力になる。フル解像度で合成してから縮小するとピクセルの無駄になる。ブラー無しでは合成が粒子テクスチャを直接サンプリングするのでフル解像度のまま。
                var particleDesc = _settings.Blur.Iterations > 0 ? _blurDesc : _mainDesc;
                var particles = GetTempRT(particleDesc, "LiquidParticle");
                ExecuteGrabAsBg(cmd, particles, _settings.Blur.BlurBgColorIntensity);

                // 3. 从仿真绘制粒子（CPU 或 GPU 路径）。
                RenderTexture opacity = null; // 独立透明度场(RG)：R=Σ覆盖×O, G=Σ覆盖。
                if (useOpacityField)
                {
                    // 独立透明度场(RG)加性累加，须每帧清零；随后绑定 MRT[粒子色, 透明度场]。粒子色目标已由 GrabAsBg 写入 alpha=0 底，不清。
                    // The opacity field (RG) accumulates additively and must be cleared each frame; then bind MRT[color, opacity]. The color target keeps its GrabAsBg base and is not cleared.
                    // 透明度場(RG)は加算累加のため毎フレーム清零、その後 MRT を束縛。色目標は清零しない。
                    opacity = GetTempRT(particleDesc, "LiquidOpacity", GraphicsFormat.R16G16_SFloat);
                    CoreUtils.SetRenderTarget(cmd, opacity, ClearFlag.Color, Color.clear);
                    _particleMrt[0] = particles;
                    _particleMrt[1] = opacity;
                    cmd.SetRenderTarget(_particleMrt, particles);
                }
                ExecuteParticles(cmd, ref renderingData, useOpacityField);

                // 4. 迭代模糊 + 核心保持（独立透明度场并行走完同一条模糊链）。
                var blurFinal = ExecuteBlur(cmd, particles, opacity, out var blurFinalO);

                // 5. 障碍物、遮挡物渲染层纹理。
                var obstructor = ExecuteLayerRenderers(context, cmd, ref renderingData, "Obstructor", ref _obstructorFilteringSettings);
                var occluder = ExecuteLayerRenderers(context, cmd, ref renderingData, "Occluder", ref _occluderFilteringSettings);

                // 6. 液体受光（Universal Renderer 的 3D 光源）。 // Liquid lighting (3D lights under the Universal Renderer).
                bool useLight = _settings.Lighting.Enable && renderingData.cameraData.renderer is UniversalRenderer;
                RenderTexture lightMod = null; // 光照调制纹理（模糊分辨率）。 // Light modulate texture (blur resolution).
                if (useLight)
                {
                    lightMod = GetTempRT(_blurDesc, "LightModulate");
                    ExecuteLighting(cmd, ref renderingData, lightMod);
                }

                // 7. Liquid2DEffect 合成到相机颜色。
                ExecuteEffect(cmd, ref renderingData, background, blurFinal, blurFinalO, obstructor, occluder, lightMod);

                // 8. 调试显示 Overlay（在 Effect 之后叠加，Editor+Build 一致）。
                var displays = Liquid2DDebugParticleDisplay.Instances;
                if (displays.Count > 0)
                {
                    cmd.SetRenderTarget(_cameraColorRT);
                    for (int i = 0; i < displays.Count; i++)
                        displays[i].ExecuteDraw(cmd);
                }
            }
            finally
            {
                // URP 以为目标还是“相机颜色 + 深度”，不会替后面的 Pass 重设；要连同深度一起恢复，否则它们没有深度测试。
                // URP assumes the target is still camera color + depth and does not rebind it for later passes; restore both, or those passes lose depth testing.
                // URP はターゲットが「カメラカラー＋深度」のままと見なし再設定しない。深度も含めて戻さないと後続 Pass の深度テストが効かない。
                cmd.SetRenderTarget(_cameraColorRT, renderingData.cameraData.renderer.cameraDepthTargetHandle);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
                CommandBufferPool.Release(cmd);
                _idleRTs.AddRange(_tempRTs);
                _tempRTs.Clear();
            }
        }

        // 整张都会被覆盖的目标：不载入旧内容。 // For targets that get fully overwritten: the old content is not loaded. // 全面を上書きするターゲット：旧内容を読み込まない。
        private static void SetOverwrittenTarget(CommandBuffer cmd, RenderTexture target) =>
            cmd.SetRenderTarget(target, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);

        // ── GrabAsBg：拷贝相机颜色（尺寸可以不同），按强度混入自定义背景色，alpha 置 0。背景拷贝和粒子底图都用它 ──
        private void ExecuteGrabAsBg(CommandBuffer cmd, RenderTexture target, float bgColorIntensity)
        {
            SetOverwrittenTarget(cmd, target);

            _mpbGrabAsBg.Clear();
            _mpbGrabAsBg.SetTexture(ShaderIds.MainTexId, _cameraColorRT);
            _mpbGrabAsBg.SetColor(ShaderIds.ColorId, _settings.Blur.BlurBgColor);
            _mpbGrabAsBg.SetFloat(ShaderIds.ColorIntensityId, bgColorIntensity);
            cmd.DrawProcedural(Matrix4x4.identity, MaterialGrabAsBg, 0, MeshTopology.Triangles, 3, 1, _mpbGrabAsBg);
        }

        /// <summary>
        /// 取描述符材质在本 Pass 的运行时实例（首次用到时创建），并每帧从源材质同步属性与关键字，使 Play 中修改源材质仍实时生效。
        /// 实例为 HideAndDontSave，由 Dispose 销毁（Feature 销毁/域重载时调用）。
        /// Get this Pass's runtime instance of a descriptor material (created on first use) and sync properties and keywords from
        /// the source every frame, so source edits during Play still apply live. Instances are HideAndDontSave and destroyed in Dispose
        /// (called on Feature destroy / domain reload).
        /// 記述子材質の本 Pass 用実行時インスタンスを取得（初回生成）し、毎フレーム元材質からプロパティとキーワードを同期。Dispose で破棄。
        /// </summary>
        private static Material GetParticleMaterialInstance(Dictionary<Material, Material> instances, Material source)
        {
            if (instances.TryGetValue(source, out var instance) && instance)
            {
                if (instance.shader != source.shader) instance.shader = source.shader;
                instance.CopyPropertiesFromMaterial(source);
            }
            else
            {
                instance = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
                instances[source] = instance;
            }
            // 新建的材质默认不勾 Enable GPU Instancing，而 DrawMeshInstanced 必须要它；上面的同步会把它改回源材质的值，所以每次都设。
            // New materials have Enable GPU Instancing off by default, but DrawMeshInstanced requires it; the sync above resets it to the source's value, so set it every time.
            // 新規マテリアルは Enable GPU Instancing が既定でオフだが DrawMeshInstanced には必須。上の同期で元の値に戻るため毎回設定する。
            instance.enableInstancing = true;
            return instance;
        }

        // ── 预热渐变 LUT + 判定是否需要独立透明度场 ──────────────────────────
        /// <summary>
        /// 预热本 Feature 会绘制的 Gradient 模式描述符的渐变 LUT（主线程创建纹理）。仅烘焙尚未烘焙/已失效者，无粒子或非 Gradient 时零开销。
        /// 返回值：本 Feature 本帧是否有含非恒1透明度曲线的 Gradient 粒子（决定是否启用独立透明度场 MRT 链路）。
        /// Warm up gradient LUTs for the Gradient-mode descriptors this feature will draw (creates textures on the main thread).
        /// Returns whether this feature draws any Gradient particle with a non-constant-1 opacity curve (drives the opacity-field path).
        /// 本 Feature が描画する Gradient 記述子の LUT を予熱し、独立透明度場が要るかを返す。
        /// </summary>
        private bool PrepareGradientLuts()
        {
            if (!Liquid2DSimulation.TryGetRenderData(out _, out _, out _, out var descriptors) || descriptors == null)
                return false;
            string nameTag = _settings.NameTag;
            bool opacityActive = false;
            for (int t = 0; t < descriptors.Count; t++)
            {
                var d = descriptors[t];
                if (!d || !d.IsValid()) continue;
                var rs = d.RenderSettings;
                if (rs.ColorMode != EParticleColorMode.Gradient) continue;
                // 与绘制时一致的 nameTag 门控。 // Same nameTag gate as at draw time. // 描画時と同じ nameTag ゲート。
                if (!string.IsNullOrEmpty(rs.NameTag) && !rs.NameTag.Equals(nameTag)) continue;
                rs.EnsureGradientLut();
                // 本 Feature 会绘制的某个 Gradient 描述符含非恒1的透明度曲线 → 需要独立透明度场。
                // A Gradient descriptor this feature will draw has a non-constant-1 opacity curve → needs the opacity field.
                if (rs.GradientOpacityActive) opacityActive = true;
            }
            return opacityActive;
        }

        // ── 从仿真绘制粒子（CPU 路径）───────────────────────────────────────
        private void ExecuteParticles(CommandBuffer cmd, ref RenderingData renderingData, bool useOpacityField)
        {
            // GPU 常驻路径：能取到常驻 GPU 缓冲时，直接 DrawProcedural 读缓冲，绕过 CPU 逐粒子矩阵与回读。
            // 不看 Liquid2DSimulation.Mode：改了 Mode 之后要到下一个物理步才换求解器，这之前数据仍在 GPU 上，store 是旧的。 // Don't check Liquid2DSimulation.Mode: the solver is swapped only on the next physics step, and until then the data is on the GPU and the store is stale. // Mode は見ない：ソルバーの切替は次の物理ステップで、それまでデータは GPU 上にあり store は古い。
            // 渲染读平滑后的标量 float3 (x=密度, y=速度, z=Impact 冲击泡沫累加器 F)，供渐变采样；原始 velocity 丢弃。
            if (Liquid2DSimulation.TryGetRenderBuffers(out var gpuPositions, out var gpuColors, out var gpuRadii,
                    out var gpuTypeIds, out var gpuActive, out _, out var gpuScalars, out int gpuCount, out var gpuDescriptors))
            {
                ExecuteParticlesGpu(cmd, gpuPositions, gpuColors, gpuRadii, gpuTypeIds, gpuActive, gpuScalars, gpuCount, gpuDescriptors, useOpacityField);
                return;
            }

            // CPU 路径：从仿真 SoA 逐粒子构建矩阵，GPU Instancing 批量绘制。
            Camera cam = renderingData.cameraData.camera;
            GeometryUtility.CalculateFrustumPlanes(cam, _frustumPlanes);

            string nameTag = _settings.NameTag;
            if (!Liquid2DSimulation.TryGetRenderData(out var store, out NativeArray<int> active, out int activeCount,
                    out IReadOnlyList<Liquid2DParticleDescriptor> descriptors))
                return;

            var positions = store.RenderPositions;
            var radiiArr = store.radii;
            var colorArr = store.colors;
            var typeArr = store.typeId;
            var speedArr = store.renderSpeeds; // 渐变 Speed 用（平滑速度）。 // for gradient Speed (smoothed speed). // Speed 用（平滑）。
            var densArr = store.densities;     // 渐变 Foam 用（平滑密度，纯密度亏空静态贴图）。 // for gradient Foam (smoothed density). // Foam 用（平滑）。
            var foamArr = store.renderFoam;    // 渐变 Impact 用（冲击泡沫累加器 F，求解器每帧算好）。 // for gradient Impact (impact-foam accumulator F). // Impact 用。

            // 是否需在上传前把 store 的手调 sRGB 色转 linear（对齐 CPU 绘制路径与渐变 LUT 的上传边界）。循环外缓存，避免每粒子查询色彩空间。
            // Whether to convert the store's authored sRGB colors to linear before upload (aligning with the CPU draw path and the gradient LUT's upload boundary). // 上传前に sRGB→linear が要るか。
            bool toLinear = Liquid2DColorSpace.IsLinear;

            // 按描述符 RenderOrder 生成稳定绘制顺序（值大者后画=在上层），消除多色流体重叠时因生成/销毁时序导致的随机遮挡。 // Stable draw order by RenderOrder (larger draws last = on top). // RenderOrder で安定描画順。
            var drawOrder = _drawOrderCache;
            BuildDrawOrder(descriptors, drawOrder, _drawOrderComparer);

            for (int oi = 0; oi < drawOrder.Count; oi++)
            {
                int t = drawOrder[oi];
                var d = descriptors[t];
                if (!d || !d.IsValid()) continue;
                var settings = d.RenderSettings;

                // nameTag 门控：空 tag 的粒子被所有 Feature 绘制；有 tag 的仅由同名 Feature 绘制。
                if (!string.IsNullOrEmpty(settings.NameTag) && !settings.NameTag.Equals(nameTag)) continue;

                // 独立透明度场：切换本描述符材质的 _OPACITY_FIELD，须与 Pass 绑定的渲染目标数一致（否则 shader 输出与附件不匹配）。
                // Toggle _OPACITY_FIELD on this descriptor's material; must match the render-target count the Pass bound. // 材質の _OPACITY_FIELD を切替。
                // 只切本 Pass 的运行时实例，不改共享 .mat 资产。同一 Pass 服务多个相机（场景视图不开透明度场），且绘制在命令缓冲执行时才读关键字，故仍经 cmd 记录（按命令顺序生效）。
                // Toggle only this Pass's runtime instance, never the shared .mat asset. One Pass serves several cameras (scene view keeps the
                // field off) and draws read keywords at execution time, so still record via cmd (applied in command order).
                // 本 Pass の実行時インスタンスのみ切替（共有アセットは変更しない）。複数カメラで共用し実行時に読まれるため cmd 経由で記録。
                var material = GetParticleMaterialInstance(_particleMaterialInstances, settings.Material);
                cmd.SetKeyword(material, new LocalKeyword(material.shader, OpacityFieldKeyword), useOpacityField);

                // 渐变颜色映射参数（逐描述符预算，循环内每粒子按 t 采 CPU LUT 得色）。 // Gradient params (per descriptor; each particle samples the CPU LUT by t). // 渐変パラメータ。
                bool gradient = settings.ColorMode == EParticleColorMode.Gradient;
                var gradientSource = settings.GradientSource;
                float speedMin = settings.GradientSpeedMin;
                // 速度重映射：t = (speed − Min) / (Max − Min)，裁剪 0..1。低于 Min 视作 0（缓慢移动不出色/泡）。 // Speed remap; below Min → 0. // 速度リマップ。
                float speedRangeInv = 1f / Mathf.Max(1e-4f, settings.GradientSpeedMax - settings.GradientSpeedMin);
                // 该类粒子静止密度 = 全局目标密度 × 材质密度倍率（与求解器 rho0 一致），用于把 SPH 密度归一化为密度比。 // rest density = global target × material scale. // 静止密度。
                float restDensity = Mathf.Max(1e-4f, Liquid2DSimulation.Params.TargetDensity *
                    (d.Material != null ? Mathf.Max(0.01f, d.Material.TargetDensityScale) : 1f));
                float foamStart = settings.GradientFoamStart;
                float foamRangeInv = 1f / Mathf.Max(1e-4f, settings.GradientFoamStart - settings.GradientFoamEnd);
                // 渐变 CPU LUT：PrepareGradientLuts 已预热，这里每描述符取一次数组直接按索引查，避免每粒子调用 EnsureGradientLut（含 Unity 对象判空）的开销。
                // Gradient CPU LUTs: warmed above; fetch the arrays once per descriptor and index directly. // 記述子ごとに一度取得。
                Color[] cpuGradientLut = gradient ? settings.GetGradientLutCpu() : null;
                float[] cpuOpacityLut = gradient && useOpacityField ? settings.GetOpacityLutCpu() : null;

                _mpbParticle.Clear();
                settings.BindSprite(_mpbParticle);

                int count = 0;
                for (int k = 0; k < activeCount; k++)
                {
                    int slot = active[k];
                    if (typeArr[slot] != t) continue; // 按描述符分组。

                    float2 p = positions[slot];
                    float diameter = radiiArr[slot] * 2f * d.RenderScale; // 可视尺寸与物理半径解耦。
                    var center = new Vector3(p.x, p.y, 0f);

                    var bounds = new Bounds(center, new Vector3(diameter, diameter, diameter));
                    if (!GeometryUtility.TestPlanesAABB(_frustumPlanes, bounds)) continue; // 视锥剔除。

                    Matrix4x4 m = Matrix4x4.identity; // 只做缩放+平移（不用 TRS）。
                    m.m00 = diameter; m.m11 = diameter;
                    m.m03 = center.x; m.m13 = center.y; m.m23 = center.z;
                    _matricesCache[count] = m;
                    // 颜色：Gradient 模式按每粒子标量采 CPU LUT（绕过运行时混色）；否则用 store 的每粒子色。
                    // Color: Gradient mode samples the CPU LUT by a per-particle scalar; otherwise the store's per-particle color. // 色：Gradient は LUT サンプル、否則は store 色。
                    if (gradient)
                    {
                        float tt;
                        if (gradientSource == EGradientColorSource.Speed)
                        {
                            tt = math.saturate((speedArr[slot] - speedMin) * speedRangeInv); // 速度重映射。 // remapped speed. // 速度リマップ。
                        }
                        else if (gradientSource == EGradientColorSource.Density)
                        {
                            // Density（=1）：纯密度亏空静态贴图。 // Density: pure density-deficit static map. // 純密度不足。
                            // 负数是第一个物理步之前的占位值，大小才是要用的密度（见 Liquid2DSimulation.AssumeRestDensity）。 // Negative is a placeholder until the first physics step; its magnitude is the density to use (see Liquid2DSimulation.AssumeRestDensity). // 負の値は最初の物理ステップまでの仮の値で、絶対値が使う密度（Liquid2DSimulation.AssumeRestDensity を参照）。
                            float ratio = math.abs(densArr[slot]) / restDensity;
                            tt = math.saturate((foamStart - ratio) * foamRangeInv);
                        }
                        else
                        {
                            // DensityWithImpact（=2）/ DensityWithSpeed（=3）/ Impact（=4）：求解器算好的动态泡沫累加器 F。 // solver's dynamic-foam accumulator F. // 動的泡累加器 F。
                            tt = foamArr[slot];
                        }
                        // 每粒子只算一次 LUT 索引，颜色与透明度共用（GradientLutIndex 内部已 saturate(t)）。 // One LUT index per particle, shared by color and opacity. // 索引を1回だけ算出。
                        int lutIdx = Liquid2DParticleRenderSettings.GradientLutIndex(tt);
                        Color gc = cpuGradientLut[lutIdx];
                        _colorArrayCache[count] = new Vector4(gc.r, gc.g, gc.b, gc.a);
                        // 透明度：按同一索引取 CPU 透明度 LUT。 // Opacity: index the CPU opacity LUT with the same index. // 透明度：同じ索引で CPU 透明度 LUT。
                        if (useOpacityField) _opacityArrayCache[count] = cpuOpacityLut[lutIdx];
                    }
                    else
                    {
                        // store 存的是手调 sRGB 值；线性项目下按 SetColor 的口径转 linear 再上传（渐变分支的 LUT 已烘焙为上传值，不走这里）。
                        // The store holds authored sRGB values; convert to linear per SetColor in linear projects (the gradient branch's LUT is already baked to upload values). // store は sRGB 値。
                        _colorArrayCache[count] = Liquid2DColorSpace.ToGpuUpload(colorArr[slot], toLinear);
                        // 非渐变粒子透明度倍率恒 1（不改变最终透明度）。 // Non-gradient particles: opacity multiplier is a constant 1. // 非渐変は O=1。
                        if (useOpacityField) _opacityArrayCache[count] = 1f;
                    }
                    count++;

                    if (count == MaxInstancesPerBatch)
                    {
                        _mpbParticle.SetVectorArray(ShaderIds.ColorId, _colorArrayCache);
                        if (useOpacityField) _mpbParticle.SetFloatArray(ShaderIds.Opacity, _opacityArrayCache);
                        cmd.DrawMeshInstanced(_quadMesh, 0, material, 0, _matricesCache, count, _mpbParticle);
                        count = 0;
                    }
                }

                if (count > 0)
                {
                    _mpbParticle.SetVectorArray(ShaderIds.ColorId, _colorArrayCache);
                    if (useOpacityField) _mpbParticle.SetFloatArray(ShaderIds.Opacity, _opacityArrayCache);
                    cmd.DrawMeshInstanced(_quadMesh, 0, material, 0, _matricesCache, count, _mpbParticle);
                }
            }
        }

        // ── GPU 常驻路径的粒子绘制（DrawProcedural 直读 ComputeBuffer）───────
        private void ExecuteParticlesGpu(CommandBuffer cmd, ComputeBuffer positions, ComputeBuffer colors,
            ComputeBuffer radii, ComputeBuffer typeIds, ComputeBuffer active, ComputeBuffer renderScalars, int count,
            IReadOnlyList<Liquid2DParticleDescriptor> descriptors, bool useOpacityField)
        {
            if (descriptors == null || count <= 0) return;
            var gpuMat = MaterialParticleGpu;
            if (!gpuMat) return;

            // 独立透明度场：GPU 路径为共享材质，关键字整批统一切换（须与 Pass 绑定的渲染目标数一致）。 // Shared GPU material: toggle the keyword once for the whole batch. // 共有材質のためバッチ一括切替。
            SetKeyword(gpuMat, OpacityFieldKeyword, useOpacityField);

            // 与 CPU 路径一致：按描述符 RenderOrder 生成稳定绘制顺序（值大者后画=在上层）。 // Same as the CPU path: stable draw order by RenderOrder (larger draws last = on top). // CPU パスと同様に RenderOrder で安定描画順。
            var drawOrder = _drawOrderCache;
            BuildDrawOrder(descriptors, drawOrder, _drawOrderComparer);

            string nameTag = _settings.NameTag;
            for (int oi = 0; oi < drawOrder.Count; oi++)
            {
                int t = drawOrder[oi];
                var d = descriptors[t];
                if (!d || !d.IsValid()) continue;
                var settings = d.RenderSettings;
                if (!string.IsNullOrEmpty(settings.NameTag) && !settings.NameTag.Equals(nameTag)) continue;

                _mpbParticle.Clear();
                _mpbParticle.SetBuffer(ShaderIds.PositionsBuf, positions);
                _mpbParticle.SetBuffer(ShaderIds.ColorsBuf, colors);
                _mpbParticle.SetBuffer(ShaderIds.RadiiBuf, radii);
                _mpbParticle.SetBuffer(ShaderIds.TypeIdsBuf, typeIds);
                _mpbParticle.SetBuffer(ShaderIds.ActiveIdxBuf, active);
                settings.BindSprite(_mpbParticle);
                _mpbParticle.SetInteger(ShaderIds.TargetType, t);
                _mpbParticle.SetFloat(ShaderIds.RenderScale, d.RenderScale);

                // 渐变颜色映射：绑定速度/密度缓冲与 LUT，shader 内按每粒子标量采样（绕过 store 颜色）。标量缓冲恒绑定（GPU 模式下必有效），
                // _UseGradient=0 时 shader 不会真正采样。 // Gradient mapping: bind the scalar buffer + LUT; the shader samples by a per-particle scalar. // 渐変マッピング。
                bool gradient = settings.ColorMode == EParticleColorMode.Gradient && renderScalars != null;
                _mpbParticle.SetInteger(ShaderIds.UseGradient, gradient ? 1 : 0);
                if (renderScalars != null) _mpbParticle.SetBuffer(ShaderIds.RenderScalarsBuf, renderScalars);
                if (gradient)
                {
                    var lut = settings.GetGradientLut();
                    _mpbParticle.SetTexture(ShaderIds.GradientLut, lut ? lut : Texture2D.blackTexture);
                    _mpbParticle.SetInteger(ShaderIds.GradientSource, (int)settings.GradientSource);
                    _mpbParticle.SetFloat(ShaderIds.GradientSpeedMin, settings.GradientSpeedMin);
                    _mpbParticle.SetFloat(ShaderIds.GradientSpeedMax, settings.GradientSpeedMax);
                    // 该类粒子静止密度 = 全局目标密度 × 材质密度倍率（与 compute 的 rho0 一致）。 // rest density = global target × material scale. // 静止密度。
                    float restDensity = Mathf.Max(1e-4f, Liquid2DSimulation.Params.TargetDensity *
                        (d.Material != null ? Mathf.Max(0.01f, d.Material.TargetDensityScale) : 1f));
                    _mpbParticle.SetFloat(ShaderIds.RestDensity, restDensity);
                    _mpbParticle.SetFloat(ShaderIds.FoamStart, settings.GradientFoamStart);
                    _mpbParticle.SetFloat(ShaderIds.FoamEnd, settings.GradientFoamEnd);
                    // 独立透明度场：绑定透明度 LUT（shader 内按同一 t 采样得 O）。 // Opacity field: bind the opacity LUT. // 透明度 LUT を束縛。
                    if (useOpacityField)
                    {
                        var olut = settings.GetOpacityLut();
                        _mpbParticle.SetTexture(ShaderIds.OpacityLut, olut ? olut : Texture2D.blackTexture);
                    }
                }
                else
                {
                    // 非渐变仍绑定占位 LUT，避免采样器未绑定告警（_UseGradient=0 时不会真正采样）。 // Bind a placeholder LUT to avoid unbound-sampler warnings. // 占位 LUT。
                    _mpbParticle.SetTexture(ShaderIds.GradientLut, Texture2D.blackTexture);
                    if (useOpacityField) _mpbParticle.SetTexture(ShaderIds.OpacityLut, Texture2D.blackTexture);
                }

                // 6 顶点/实例（两三角拼四边形），实例数 = 活动粒子数；Shader 内按 typeId 剔除非本类。
                cmd.DrawProcedural(Matrix4x4.identity, gpuMat, 0, MeshTopology.Triangles, 6, count, _mpbParticle);
            }
        }

        // ── 迭代模糊 + 核心保持，返回最终模糊 RT ─────────────────────────────
        // opacity 不为空时透明度场(RG)与颜色图并行走完同一条模糊链（真 MRT），finalO 输出最终透明度图供合成 O=R/G。
        // With an opacity field (RG), it is blurred alongside the color texture (true MRT); finalO is the final opacity image.
        // opacity があれば透明度場(RG)も色と同じブラー連鎖を通し（MRT）、finalO に最終透明度図を出力。
        private RenderTexture ExecuteBlur(CommandBuffer cmd, RenderTexture particles, RenderTexture opacity, out RenderTexture finalO)
        {
            finalO = opacity;
            int iterations = _settings.Blur.Iterations;
            // 不模糊：Effect 直接采样粒子纹理与原始透明度场。 // No blur: Effect samples the particle texture and raw opacity field directly. // ブラーなし。
            if (iterations <= 0) return particles;

            // 粒子图就是第一张模糊输入。 // The particle texture is the first blur input. // 粒子テクスチャが最初のブラー入力。
            var left = particles;
            var right = GetTempRT(_blurDesc, "BlurRight");
            RenderTexture leftO = opacity, rightO = null;
            if (opacity) rightO = GetTempRT(_blurDesc, "BlurRightO", GraphicsFormat.R16G16_SFloat);

            bool coreKeep = iterations > 1 && _settings.Blur.CoreKeepIntensity > 0f;
            int coreKeepIteration = Mathf.Clamp(
                (int)(iterations * (1 - _settings.Blur.CoreKeepIntensity)), 1, iterations - 1);
            RenderTexture core = null;

            for (int i = 0; i < iterations; i++)
            {
                // 透明度场(RG)与颜色图共用同一批模糊偏移一起模糊。 // Opacity field (RG) blurred with the same offsets. // 透明度場は同時ブラー。
                ExecuteBlurPass(cmd, left, right, i, leftO, rightO);
                // 交换后 left 总是最新一次的结果。 // After the swap, left always holds the latest result. // 交換後、left は常に最新の結果。
                (left, right) = (right, left);
                (leftO, rightO) = (rightO, leftO);

                if (coreKeep && i == coreKeepIteration)
                {
                    core = GetTempRT(_blurDesc, "BlurCore");
                    Blit(cmd, left, core);
                }
            }

            finalO = leftO;
            if (!coreKeep) return left;

            // 合并最终模糊图与核心快照，再做一次模糊融合。 // Combine the final blur with the core snapshot, then blur once more to blend them. // 最終ブラーとコアを合成し、もう一度ブラー。
            var combined = GetTempRT(_blurDesc, "BlurCombineCore");
            _mpbCombineCore.Clear();
            _mpbCombineCore.SetTexture(ShaderIds.MainTexId, left);
            _mpbCombineCore.SetTexture(ShaderIds.SecondTex, core);
            SetOverwrittenTarget(cmd, combined);
            cmd.DrawProcedural(Matrix4x4.identity, MaterialBlurCombineTwo, 0, MeshTopology.Triangles, 3, 1, _mpbCombineCore);

            // 透明度场不参与 CombineTwo（那是覆盖度/颜色的核心保持锐化，会破坏 R/G 比值）；仅取迭代末的透明度图，与颜色的最终模糊共用同一 PassBlur。
            // Opacity skips CombineTwo (a coverage/color core-keep sharpen that would break the R/G ratio); it shares the final PassBlur.
            // 透明度場は CombineTwo に参加せず（R/G 比が崩れる）、最終ブラーだけを共有。
            var final = GetTempRT(_blurDesc, "BlurFinal");
            finalO = opacity ? GetTempRT(_blurDesc, "BlurFinalO", GraphicsFormat.R16G16_SFloat) : null;
            ExecuteBlurPass(cmd, combined, final, 0, leftO, finalO);
            return final;
        }

        // 同尺寸拷贝。 // Same-size copy. // 同サイズのコピー。
        private static void Blit(CommandBuffer cmd, RenderTexture source, RenderTexture target)
        {
            SetOverwrittenTarget(cmd, target);
            Blitter.BlitTexture(cmd, source, new Vector4(1f, 1f, 0f, 0f), Blitter.GetBlitMaterial(target.dimension), 0);
        }

        private void ExecuteBlurPass(CommandBuffer cmd, RenderTexture src, RenderTexture dst, int iteration,
            RenderTexture opacitySrc, RenderTexture opacityDst)
        {
            float offset = (0.5f + iteration * _settings.Blur.BlurSpread) * 3f / (int)_settings.Blur.ScaleFactor;
            _mpbBlur.Clear();
            _mpbBlur.SetTexture(ShaderIds.MainTexId, src);
            _mpbBlur.SetFloat(ShaderIds.BlurOffsetId, offset);
            SetKeyword(_materialBlur, "_IGNORE_BG_COLOR", _settings.Blur.IgnoreBgColor);
            // 独立透明度场：开启第二渲染目标输出并绑定 RG 源，与颜色共用同一批模糊偏移。关键字须与 SetRenderTarget 的目标数一致。
            // Opacity field: enable the 2nd output and bind the RG source, sharing the same offsets; keyword must match the target count.
            // 独立透明度場：第 2 出力を有効化し RG ソースを束縛。キーワードはターゲット数と一致させる。
            SetKeyword(_materialBlur, OpacityFieldKeyword, opacitySrc);
            if (opacitySrc)
            {
                _mpbBlur.SetTexture(ShaderIds.OpacityTex, opacitySrc);
                _blurMrt[0] = dst;
                _blurMrt[1] = opacityDst;
                // 模糊整张覆盖，两个目标都不载入旧内容。 // Blur overwrites both targets, so neither loads its old content. // 全面を上書きするため、どちらも旧内容を読み込まない。
                cmd.SetRenderTarget(new RenderTargetBinding(_blurMrt, _mrtDontLoad, _mrtStore, dst, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store));
            }
            else
            {
                SetOverwrittenTarget(cmd, dst);
            }
            cmd.DrawProcedural(Matrix4x4.identity, _materialBlur, 0, MeshTopology.Triangles, 3, 1, _mpbBlur);
        }

        // ── 障碍物/遮挡物渲染层纹理：DrawRenderers（须先刷 cmd）────────────────
        // 没设掩码时返回黑图（alpha 为 0，不挡液体），不占 RT。纹理只用 alpha，8 位就够。
        // With no mask, return the black texture (alpha 0, hides nothing) without using an RT. Only the alpha is used, so 8 bits are enough.
        // マスク未設定なら黒テクスチャ（alpha 0、液体を隠さない）を返し、RT を使わない。alpha のみ使うので 8 ビットで十分。
        private Texture ExecuteLayerRenderers(ScriptableRenderContext context, CommandBuffer cmd,
            ref RenderingData renderingData, string name, ref FilteringSettings filtering)
        {
            if (filtering.renderingLayerMask == 0) return Texture2D.blackTexture;

            // 绑定并清屏（池里借来的 RT 带着旧内容，不清的话它的 alpha 会在液体上挖洞）。
            var target = GetTempRT(_mainDesc, name, GraphicsFormat.R8G8B8A8_UNorm);
            CoreUtils.SetRenderTarget(cmd, target, ClearFlag.Color, Color.clear);
            context.ExecuteCommandBuffer(cmd); // 刷出 SetRenderTarget/Clear，使 DrawRenderers 落到该目标。
            cmd.Clear();

            var sortFlags = renderingData.cameraData.defaultOpaqueSortFlags;
            // CreateDrawingSettings 是 ScriptableRenderPass 继承的 protected 方法（URP14 保证可访问）。
            var drawSettings = CreateDrawingSettings(_layerShaderTags, ref renderingData, sortFlags);
            context.DrawRenderers(renderingData.cullResults, ref drawSettings, ref filtering);
            if (renderingData.cameraData.renderer is UniversalRenderer) return target;

            drawSettings = CreateDrawingSettings(_universal2DTag, ref renderingData, sortFlags);
            var maxBlend = _maxBlend;
            context.DrawRenderers(renderingData.cullResults, ref drawSettings, ref filtering, ref maxBlend);
            return target;
        }

        // ── 液体受光（3D）──────────────────────────────────────────────────
        // 液体当作 z=0 平面，把主光源、附加光源的漫反射与环境光画进模糊分辨率的光照纹理。
        // Treat the liquid as the z=0 plane; draw main/additional light diffuse plus ambient into a blur-resolution light texture.
        // 液体を z=0 平面とし、拡散光＋環境光をブラー解像度のライトテクスチャへ描く。
        private void ExecuteLighting(CommandBuffer cmd, ref RenderingData renderingData, RenderTexture target)
        {
            SetOverwrittenTarget(cmd, target);

            _ambientDirs[0] = new Vector3(0f, 0f, renderingData.cameraData.worldSpaceCameraPos.z < 0f ? -1f : 1f);
            RenderSettings.ambientProbe.Evaluate(_ambientDirs, _ambientResults);
            _mpbEffect.Clear();
            _mpbEffect.SetColor(ShaderIds.LiquidAmbient, _ambientResults[0]);
            _mpbEffect.SetFloat(ShaderIds.LiquidAdditionalLightsCount, renderingData.lightData.additionalLightsCount);
            cmd.DrawProcedural(Matrix4x4.identity, _materialEffect, EffectPassLight3D, MeshTopology.Triangles, 3, 1, _mpbEffect);
        }

        // ── Liquid2DEffect 合成 ───────────────────────────────────────────────
        // background、blurFinalO、lightMod 为空表示没开对应的功能。 // background, blurFinalO and lightMod are null when that feature is off. // background・blurFinalO・lightMod は機能オフ時 null。
        private void ExecuteEffect(CommandBuffer cmd, ref RenderingData renderingData, RenderTexture background, RenderTexture blurFinal, RenderTexture blurFinalO,
            Texture obstructor, Texture occluder, RenderTexture lightMod)
        {
            cmd.SetRenderTarget(_cameraColorRT); // 合成到相机颜色（不清屏，叠加在实景上）。

            _mpbEffect.Clear();
            _mpbEffect.SetTexture(ShaderIds.MainTexId, blurFinal);
            _mpbEffect.SetTexture(ShaderIds.ObstructorTex, obstructor);
            _mpbEffect.SetTexture(ShaderIds.OccluderTex, occluder);
            _mpbEffect.SetFloat(ShaderIds.Cutoff, _settings.Cutoff);
            if (background) _mpbEffect.SetTexture(ShaderIds.BackgroundTex, background);

            // 独立透明度场：切换关键字并绑定最终透明度图(RG)，shader 内 O=R/G 并入最终 alpha。 // Opacity field: toggle keyword and bind the final RG texture; shader O=R/G into final alpha. // 独立透明度場：キーワード切替 + RG 束縛。
            SetKeyword(_materialEffect, OpacityFieldKeyword, blurFinalO);
            if (blurFinalO) _mpbEffect.SetTexture(ShaderIds.OpacityTex, blurFinalO);

            // 液体受光：3D 只有调制，叠加绑黑图。 // Liquid lighting: 3D has modulate only; bind black for additive. // 3D は乗算のみ。
            SetKeyword(_materialEffect, "_LIGHT_ENABLE", lightMod);
            if (lightMod)
            {
                _mpbEffect.SetTexture(ShaderIds.LightModTex, lightMod);
                _mpbEffect.SetTexture(ShaderIds.LightAddTex, Texture2D.blackTexture);
            }

            // 透明度。 // Opacity.
            _mpbEffect.SetVector(ShaderIds.OpacityScaleOffset, _settings.OpacityScaleOffset);

            // 边缘。 // Edge.
            bool lerpBlend = _settings.Edge.BlendType == Liquid2DRenderFeatureSettings.EdgeSettings.EdgeBlendType.Lerp;
            SetKeyword(_materialEffect, "_EDGE_BLEND_SA_OMSA", _settings.Edge.Enable && !lerpBlend);
            SetKeyword(_materialEffect, "_EDGE_BLEND_LERP", _settings.Edge.Enable && lerpBlend);
            if (_settings.Edge.Enable)
            {
                float cutoff = _settings.Cutoff;
                float edgeRange = _settings.Edge.EdgeRange;
                float edgeIntensity = _settings.Edge.EdgeIntensity;
                float edgeEnd = cutoff + edgeRange * (1 - cutoff);
                float edgeMixStart = Mathf.Lerp(cutoff, edgeEnd, edgeIntensity * 0.999f);
                _mpbEffect.SetFloat(ShaderIds.EdgeEnd, edgeEnd);
                _mpbEffect.SetFloat(ShaderIds.EdgeMixStart, edgeMixStart);
                _mpbEffect.SetColor(ShaderIds.EdgeColor, _settings.Edge.EdgeColor);
            }

            // 像素化。两个关键字互斥，每次都要设，避免残留。 // Pixelation. The two keywords are mutually exclusive; set them every time so none lingers. // ピクセル化。2 つは排他で、残留しないよう毎回設定する。
            SetKeyword(_materialEffect, "_PIXEL_ENABLE", _settings.Pixel.Enable && !_settings.Pixel.PixelBg);
            SetKeyword(_materialEffect, "_PIXEL_BG", _settings.Pixel.Enable && _settings.Pixel.PixelBg);
            if (_settings.Pixel.Enable)
            {
                var targetDesc = renderingData.cameraData.cameraTargetDescriptor;
                float aspect = (float)targetDesc.width / targetDesc.height;
                int pixelWidthCount = targetDesc.width / _settings.Pixel.PixelSize;
                Vector2 pixelSize = new Vector2(pixelWidthCount, pixelWidthCount / aspect);
                _mpbEffect.SetVector(ShaderIds.PixelSize, pixelSize);
            }

            // 扭曲。 // Distortion.
            bool distortEnable = _settings.IsDistortActive;
            SetKeyword(_materialEffect, "_DISTORT_ENABLE", distortEnable);
            if (distortEnable)
            {
                _mpbEffect.SetFloat(ShaderIds.Magnitude, _settings.Distort.Magnitude);
                _mpbEffect.SetFloat(ShaderIds.Frequency, _settings.Distort.Frequency);
                _mpbEffect.SetFloat(ShaderIds.Amplitude, _settings.Distort.Amplitude);
                _mpbEffect.SetVector(ShaderIds.DistortSpeed, _settings.Distort.DistortSpeed);
                _mpbEffect.SetVector(ShaderIds.DistortTimeFactors, _settings.Distort.DistortTimeFactors);
                _mpbEffect.SetFloat(ShaderIds.NoiseCoordOffset, _settings.Distort.NoiseCoordOffset);
            }

            cmd.DrawProcedural(Matrix4x4.identity, _materialEffect, 0, MeshTopology.Triangles, 3, 1, _mpbEffect);
        }

        // ── Volume 合并 ───────────────────────────────────────────────────────
        private void UpdateSettings()
        {
            if (!IsValidMat) return;

            Liquid2DVolume.ResolveSettings(_settings, _settingsDefault);

            if (_obstructorFilteringSettings.renderingLayerMask != _settings.ObstructorRenderingLayerMask)
                SetObstructorFilteringSettings();
            if (_occluderFilteringSettings.renderingLayerMask != _settings.OccluderRenderingLayerMask)
                SetOccluderFilteringSettings();
        }

        private void SetObstructorFilteringSettings()
        {
            _obstructorFilteringSettings = new FilteringSettings(RenderQueueRange.all, ~0, _settings.ObstructorRenderingLayerMask);
        }

        private void SetOccluderFilteringSettings()
        {
            _occluderFilteringSettings = new FilteringSettings(RenderQueueRange.all, ~0, _settings.OccluderRenderingLayerMask);
        }

        // ── 工具 ─────────────────────────────────────────────────────────────
        private static void SetKeyword(Material material, string keyword, bool enable)
        {
            if (material.IsKeywordEnabled(keyword) == enable) return;
            if (enable) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        private Mesh GenerateQuadMesh()
        {
            var mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0),
                    new Vector3(0.5f, -0.5f, 0),
                    new Vector3(0.5f, 0.5f, 0),
                    new Vector3(-0.5f, 0.5f, 0)
                },
                uv = new[]
                {
                    new Vector2(0, 0),
                    new Vector2(1, 0),
                    new Vector2(1, 1),
                    new Vector2(0, 1)
                },
                triangles = new[] { 0, 1, 2, 2, 3, 0 }
            };
            return mesh;
        }

        // RT 命名缓存（按 nameTag）。 // RT name cache (by nameTag).
        private readonly Dictionary<string, string> _nameCache = new Dictionary<string, string>();
        private string _nameCacheTag;

        private string GetName(string name)
        {
            if (_nameCacheTag != _settings.NameTag)
            {
                _nameCache.Clear();
                _nameCacheTag = _settings.NameTag;
            }
            if (!_nameCache.TryGetValue(name, out var full))
            {
                full = $"[Liquid 2D] [{_settings.NameTag}] {name}";
                _nameCache[name] = full;
            }
            return full;
        }
    }
}
#endif
