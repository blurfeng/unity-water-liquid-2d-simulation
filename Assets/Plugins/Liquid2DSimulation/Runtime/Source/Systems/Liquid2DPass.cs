// 单源：Unity 6 / URP 17 Render Graph 渲染路径。仅在 U6（URP17+）编译；2022 走 Liquid2DPass.Imperative.cs 的命令式版本。
#if UNITY_6000_0_OR_NEWER
using System.Collections.Generic;
using Fs.Liquid2D.Volumes;
using Unity.Collections;
using UnityEngine;
using Unity.Mathematics;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Fs.Liquid2D
{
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
            internal static readonly int OpacityValue = Shader.PropertyToID("_OpacityValue");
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

            // GPU 常驻粒子绘制相关。 // GPU-resident particle draw related. // GPU 常駐粒子描画関連。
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

        // Liquid2DEffect 里的光照 Pass 序号（Pass 0 是合成）。 // Lighting pass indices in Liquid2DEffect (Pass 0 is the composite). // Liquid2DEffect のライティング Pass 番号。
        private const int EffectPassLight2D = 1;
        private const int EffectPassLight3D = 2;

        // 3D 光照的环境光：每帧在 CPU 上按平面法线求一次环境探针。 // 3D ambient: evaluate the ambient probe once per frame on the CPU along the plane normal. // 3D の環境光を CPU で評価。
        private static readonly Vector3[] _ambientDirs = new Vector3[1];
        private static readonly Color[] _ambientResults = new Color[1];
        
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

        private const string ShaderPathBlurCombineTwo = "Custom/URP/2D/CombineTwo";
        private Material _materialBlurCombineTwo;
        /// <summary>
        /// 合并两张纹理的材质。用于将两张模糊纹理进行叠加。
        /// Material for combining two textures. Used to overlay two blurred textures.
        /// 2つのテクスチャを合成するマテリアル。2つのブラーテクスチャのオーバーレイに使用。
        /// </summary>
        private Material MaterialBlurCombineTwo
        {
            get
            {
                if (!_materialBlurCombineTwo)
                {
                    _materialBlurCombineTwo = CoreUtils.CreateEngineMaterial(ShaderPathBlurCombineTwo);
                }
                return _materialBlurCombineTwo;
            }
        }
        
        private Material _materialBlur; // 流体模糊材质。 // Fluid blur material. // 流体ブラー材。
        private Material _materialEffect; // 流体效果材质。 // Fluid effect material. // 流体エフェクトマテリアル。

        private const string ShaderPathParticleGpu = "Custom/URP/2D/Liquid2DParticleGpu";
        private Material _materialParticleGpu; // GPU 常驻粒子程序化绘制材质（共享）。 // Shared material for GPU-resident procedural particle draw. // GPU 常駐粒子描画材（共有）。
        /// <summary>GPU 常驻粒子绘制材质（懒创建）。 // GPU-resident particle draw material (lazy). // GPU 常駐粒子描画材（遅延）。</summary>
        private Material MaterialParticleGpu
        {
            get
            {
                if (!_materialParticleGpu) _materialParticleGpu = CoreUtils.CreateEngineMaterial(ShaderPathParticleGpu);
                return _materialParticleGpu;
            }
        }
        private bool IsValidMat => _materialBlur && _materialEffect;
        
        private readonly Mesh _quadMesh; // 用于绘制流体粒子的四边形网格。 // Quad mesh for drawing fluid particles. // 流体粒子を描画するためのクアッドメッシュ。

        // GPU Instancing 单次绘制上限。DrawMeshInstanced 一次最多绘制 1023 个实例，超出需分批。
        // GPU Instancing per-draw limit. DrawMeshInstanced draws at most 1023 instances at once; batches are required beyond this.
        // GPUインスタンシングの1回あたりの上限。DrawMeshInstancedは一度に最大1023インスタンスまで描画でき、超過分はバッチが必要です。
        private const int MaxInstancesPerBatch = 1023;

        // 流体粒子绘制缓存。固定为单次批量上限大小，按批填充并绘制，避免每帧分配。
        // Fluid particle drawing caches. Fixed to the per-batch limit size, filled and drawn per batch to avoid per-frame allocation.
        // 流体粒子描画キャッシュ。バッチ上限サイズに固定し、バッチごとに充填・描画して毎フレームの割り当てを回避します。
        private readonly Matrix4x4[] _matricesCache = new Matrix4x4[MaxInstancesPerBatch];
        private readonly Vector4[] _colorArrayCache = new Vector4[MaxInstancesPerBatch];
        // CPU 路径逐实例最终透明度倍率 O 缓存（仅独立透明度场启用时填充）。 // CPU path per-instance opacity multiplier O cache (filled only when the opacity field is active). // CPU 逐実例 O キャッシュ。
        private readonly float[] _opacityArrayCache = new float[MaxInstancesPerBatch];
        // 视锥平面缓存。复用以避免每帧分配。 // Frustum planes cache. Reused to avoid per-frame allocation. // 視錐台平面キャッシュ。毎フレームの割り当てを避けるため再利用。
        private readonly Plane[] _frustumPlanes = new Plane[6];

        // 描述符绘制顺序缓存（按 RenderOrder 升序排出的 typeId 列表：值小者先画=下层，值大者后画=上层）。复用避免每帧分配。
        // Descriptor draw-order cache (typeIds sorted ascending by RenderOrder: smaller draws first = below, larger draws last = on top). Reused to avoid per-frame allocation.
        // 記述子の描画順キャッシュ（RenderOrder 昇順の typeId 列）。毎フレームの割り当てを回避するため再利用。
        private readonly List<int> _drawOrderCache = new List<int>(16);
        private readonly DescriptorDrawOrderComparer _drawOrderComparer = new DescriptorDrawOrderComparer();

        // 描述符材质 → 本 Pass 的运行时实例。CPU 路径只在实例上切 _OPACITY_FIELD，不改共享 .mat 资产（否则编辑器 Play 后保存会把关键字写进资产）。
        // Descriptor material → this Pass's runtime instance. The CPU path toggles _OPACITY_FIELD on the instance only, never on the
        // shared .mat asset (else saving after Play in the editor writes the keyword into the asset). // 記述子材質→本 Pass の実行時インスタンス（共有アセットを汚さない）。
        private readonly Dictionary<Material, Material> _particleMaterialInstances = new Dictionary<Material, Material>();

        // 各 Pass 复用的 MaterialPropertyBlock，避免每帧/每 Pass 重新分配。
        // (CommandBuffer 在调用绘制时会拷贝 MPB 内容，因此跨顺序执行的 Pass 复用同一实例是安全的。)
        // Reusable MaterialPropertyBlock per pass, to avoid per-frame/per-pass allocation.
        // (CommandBuffer copies MPB contents on draw, so reusing one instance across sequentially-executed passes is safe.)
        // 各Passで再利用するMaterialPropertyBlock。毎フレーム/毎Passの再割り当てを回避します。
        // (CommandBufferは描画時にMPB内容をコピーするため、順次実行されるPass間で同一インスタンスを再利用しても安全です。)
        private readonly MaterialPropertyBlock _mpbParticle = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock _mpbBlur = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock _mpbEffect = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock _mpbGrabAsBg = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock _mpbCombineCore = new MaterialPropertyBlock();

        // 默认设置。用于在没有 Volume 或 Volume 未启用时使用。
        // Default settings. Used when there is no Volume or Volume is not enabled.
        // デフォルト設定。ボリュームがない場合やボリュームが有効になっていない場合に使用されます。
        private readonly Liquid2DRenderFeatureSettings _settingsDefault;
        private readonly Liquid2DRenderFeatureSettings _settings;
        
        public Liquid2DPass(Material materialBlur, Material materialEffect, Liquid2DRenderFeatureSettings settings)
        {
            _materialBlur = materialBlur;
            _materialEffect = materialEffect;

            _settingsDefault = settings;
            _settings = settings.Clone();

            _quadMesh = GenerateQuadMesh();
            
            SetObstructorFilteringSettings();
            SetOccluderFilteringSettings();
            
            // 设置 Pass 执行时机。 // Set the execution timing of the Pass. // パスの実行タイミングを設定します。
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;

            // 要读写相机颜色，必须有中间纹理；否则 URP 可能直接画到后备缓冲或目标 RT（如关 HDR、输出到 RenderTexture），整个相机黑屏。
            // Reads and writes the camera color, so an intermediate texture is required; otherwise URP may render straight to the back
            // buffer or target RT (HDR off, output to a RenderTexture) and the whole camera goes black.
            // カメラカラーを読み書きするため中間テクスチャが必須。無いと URP がバックバッファや RT へ直接描画し、カメラ全体が黒くなる。
            requiresIntermediateTexture = true;
        }
        
        public void Dispose()
        {
            CoreUtils.Destroy(_materialBlur);
            _materialBlur = null;
            CoreUtils.Destroy(_materialBlurCombineTwo);
            _materialBlurCombineTwo = null;
            CoreUtils.Destroy(_materialEffect);
            _materialEffect = null;
            CoreUtils.Destroy(_materialParticleGpu);
            _materialParticleGpu = null;
            CoreUtils.Destroy(_materialClone);
            _materialClone = null;
            CoreUtils.Destroy(_materialGrabAsBg);
            _materialGrabAsBg = null;
            foreach (var instance in _particleMaterialInstances.Values) CoreUtils.Destroy(instance);
            _particleMaterialInstances.Clear();
            // 构造时生成的四边形 Mesh 也需销毁，否则每次 Feature 重建（编辑器重编译/域重载/OnValidate）泄漏一个 Mesh。
            // _quadMesh 为 readonly，不置 null。 // The constructor-created quad Mesh must be destroyed too, else each feature recreate leaks a Mesh. _quadMesh is readonly. // コンストラクタ生成の Mesh も破棄。
            CoreUtils.Destroy(_quadMesh);
        }

        // 描述符绘制顺序比较器：按 RenderSettings.RenderOrder 升序排序 typeId；RenderOrder 相同时按 typeId 升序（=注册顺序）作稳定次序，保证结果确定。
        // 复用单实例（每帧排序前设 Descriptors），避免闭包/委托的每帧分配。仅比较少量描述符，开销可忽略。
        // Descriptor draw-order comparer: sorts typeIds ascending by RenderSettings.RenderOrder; ties break by typeId (= registration order)
        // for a deterministic total order. A single reused instance (Descriptors set before each sort) avoids per-frame closure/delegate allocation.
        // 記述子の描画順コンパレータ：RenderOrder 昇順、同値は typeId 昇順（登録順）で決定的に。単一インスタンスを再利用。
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

        // 按 RenderOrder 生成描述符绘制顺序，填入复用列表。值小者先画（下层）、值大者后画（上层）；同值按 typeId 稳定。
        // ⚠ order 内是真实 typeId：绘制时仍用它做 typeArr==t 过滤与 _TargetType 设置，故本函数仅改变外层遍历顺序，不影响分组正确性。
        // Build the descriptor draw order by RenderOrder into the reused list. Smaller draws first (below), larger draws last (on top);
        // ties stable by typeId. The list holds real typeIds (still used for the typeArr==t filter and _TargetType at draw time), so this
        // only reorders the outer iteration and never breaks grouping. // RenderOrder で描画順を生成。値は実 typeId。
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

        private class PassData
        {
            public UniversalCameraData CameraData;
            public Liquid2DRenderFeatureSettings Settings;
            
            public TextureHandle SourceTh;
            
            public Material GrabAsBgMaterial;
            public Color GrabAsBgEdgeColor;
            public float GrabAsBgEdgeColorIntensity;
            
            public Material CloneMaterial;
            public TextureHandle CloneSourceTh;

            // 复用的 MaterialPropertyBlock 引用（指向 Pass 实例上的复用实例）。
            // Reference to a reusable MaterialPropertyBlock (points to the reusable instance on the Pass).
            // 再利用するMaterialPropertyBlockへの参照（Pass上の再利用インスタンスを指す）。
            public MaterialPropertyBlock Mpb;

            // 流体粒子绘制 Pass 相关。 // Fluid particle drawing Pass related. // 流体粒子描画Pass関連。
            // 引用 Pass 实例上的复用缓存，不在此分配。 // Reference reusable caches on the Pass instance; not allocated here. // Pass上の再利用キャッシュを参照し、ここでは割り当てません。
            public Matrix4x4[] MatricesCache;
            public Vector4[] ColorArrayCache;
            public float[] OpacityArrayCache; // CPU 路径逐实例 O 数组（引用 Pass 实例缓存）。 // CPU path per-instance O array. // CPU 逐実例 O。
            public Plane[] FrustumPlanes;
            public Mesh QuadMesh;

            // 描述符绘制顺序：复用列表与比较器（引用 Pass 实例缓存），CPU/GPU 两条绘制路径据此按 RenderOrder 遍历描述符。
            // Descriptor draw order: reused list + comparer (referencing Pass caches); both the CPU and GPU draw paths iterate descriptors by RenderOrder.
            // 記述子の描画順：再利用リストとコンパレータ（Pass キャッシュ参照）。
            public List<int> DrawOrder;
            public DescriptorDrawOrderComparer DrawOrderComparer;
            // 描述符材质的运行时实例缓存（引用 Pass 实例）。 // Runtime instances of descriptor materials (Pass cache). // 記述子材質の実行時インスタンス。
            public Dictionary<Material, Material> ParticleMaterialInstances;

            // 独立透明度场：本 Feature 本帧是否启用（有非恒1透明度曲线的粒子且非场景视图）。粒子绘制据此绑定第二渲染目标并开启关键字。
            // Independent opacity field: whether it is active this frame (some particle has a non-constant-1 opacity curve and not
            // scene view). The particle draw binds the 2nd render target and enables the keyword accordingly. // 独立透明度場が有効か。
            public bool OpacityFieldActive;

            // GPU 常驻粒子绘制（DrawProcedural 直读 GPU 缓冲）。 // GPU-resident particle draw (DrawProcedural). // GPU 常駐粒子描画。
            public bool GPUMode;
            public Material GPUMaterial;
            public ComputeBuffer GPUPositions;
            public ComputeBuffer GPUColors;
            public ComputeBuffer GPURadii;
            public ComputeBuffer GPUTypeIds;
            public ComputeBuffer GPUActive;
            public ComputeBuffer GPURenderScalars; // 渐变用逐粒子平滑标量 float3 (x=密度, y=速度, z=Impact 冲击泡沫累加器 F)。 // per-particle scalars float3 (x=density, y=speed, z=Impact accumulator F). // 平滑スカラー。
            public int GPUCount;
            public IReadOnlyList<Liquid2DParticleDescriptor> GPUDescriptors;

            // 模糊 Pass 相关。 // Blur Pass related. // ブラーPass関連。
            public Material MaterialBlur;
            public TextureHandle BlurSource;
            public int BlurIteration;
            // 模糊 Pass 的 MRT 透明度场：开启时第二源(RG)与颜色图共用同一批偏移一起模糊。 // Blur MRT opacity field: 2nd source (RG) blurred with the same offsets. // ブラー MRT 透明度場。
            public bool BlurOpacityField;
            public TextureHandle BlurOpacitySource;

            // 核心保持叠加 Pass 相关。 // Core-keep combine Pass related. // コア保持合成Pass関連。
            public Material CombineMaterial;
            public TextureHandle CombineMainTh;
            public TextureHandle CombineCoreTh;
            
            // 阻挡物、遮挡物的绘制列表；后一个只在 2D Renderer 下有。 // Renderer lists of obstructors / occluders; the second only under the 2D Renderer. // 障害物・遮蔽物の描画リスト。2 つ目は 2D Renderer のみ。
            public RendererListHandle LayerRendererList;
            public RendererListHandle LayerRendererList2D;
            public bool HasLayerRendererList2D;

            // 流体阻挡 Pass 相关。 // Fluid Obstructor Pass related. // 流体オブストラクターパス関連。
            public TextureHandle ObstructorTh;
            
            // 流体遮挡 Pass 相关。 // Fluid occluder Pass related. // 流体オクルーダーパス関連。
            public bool IsHaveOccluder;
            public TextureHandle OccluderTh;
            
            // 水体效果 Pass 相关。 // Water effect Pass related. // 水体エフェクトPass関連。
            public Material MaterialEffect;
            public TextureHandle BlurFinalTh;
            // 合成阶段独立透明度场：最终模糊后的透明度图(RG)，shader 内 O=R/G 并入最终 alpha。 // Composite opacity field: final-blurred RG texture; shader O=R/G into final alpha. // 合成の独立透明度場。
            public bool EffectOpacityField;
            public TextureHandle EffectOpacityTh;

            // 液体受光：光照 Pass 画出的调制／叠加纹理，合成时 col.rgb = col.rgb × 调制 + 叠加。 // Liquid lighting: modulate/additive textures from the lighting pass. // 液体の受光。
            public bool LightEnable;
            public bool Light3D;
            public Color LightAmbient;
            public int LightAdditionalCount;
            public TextureHandle LightModTh;
            public TextureHandle LightAddTh;

            // Display Overlay Pass 相关。 // Display Overlay Pass related. // Display Overlay Pass 関連。
            public IReadOnlyList<Liquid2DDebugParticleDisplay> Displays;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            // ---- 更新设置 // Update settings // 設定を更新する ---- //
            UpdateSettings();

            // ---- 无可渲染粒子时整条链路早退 // Early-out when no particle is renderable // 描画対象が無ければチェーン全体を早期離脱 ---- //
            // 该 Feature 当前帧若没有任何会被它渲染的存活粒子，则 GrabAsBg / 多趟全屏模糊 / Effect 合成都是纯浪费的全屏开销，
            // 且空流体纹理合成回去对画面无影响，可安全跳过整条链路（与 line 667 的 nameTag 门控一致）。
            // If this feature has no alive particle to draw this frame, GrabAsBg / the multi-pass full-screen blur / the Effect
            // composite are all wasted full-screen work, and compositing an empty fluid texture changes nothing — safe to skip
            // the whole chain (consistent with the draw-time nameTag gate at line 667).
            // この Feature が当該フレームで描画する生存粒子が無い場合、全画面処理は無駄なので連鎖全体をスキップします。
            if (Liquid2DSimulation.GetRenderableAliveCount(_settings.NameTag) == 0)
                return;

            // ---- 预热渐变 LUT // Warm up gradient LUTs // 渐変 LUT を予熱 ---- //
            // 在主线程的 Record 阶段确保 Gradient 模式描述符的 LUT 纹理已烘焙，避免在渲染执行回调内首次创建 Texture2D。
            // Ensure gradient-mode descriptors' LUT textures are baked here (Record phase, main thread), so no Texture2D is
            // first-created inside a render exec callback. // Record 段階（メインスレッド）で LUT を焼き込み済みにする。
            // 返回值：本 Feature 本帧是否有含非恒1透明度曲线的 Gradient 粒子（决定是否启用独立透明度场 MRT 链路）。
            // Return value: whether this feature draws any Gradient particle with a non-constant-1 opacity curve (drives the
            // independent-opacity-field MRT path). // 戻り値：独立透明度場 MRT を有効化するか。
            bool opacityFieldActive = PrepareGradientLuts();

            // ---- 获取基础数据 // Get basic data // 基本データを取得する ---- //
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();
            var sourceTextureHandle = resourceData.activeColorTexture;
            
            // ---- 创建主纹理描述符 // Create main texture descriptor // メインテクスチャ記述子を作成する ---- //
            // 主纹理描述。之后其他纹理描述都基于这个进行修改。
            // Main texture description. Other texture descriptions are based on this for modification.
            // メインテクスチャの説明。その他のテクスチャの説明はこれに基づいて変更されます。
            TextureDesc mainDesc = renderGraph.GetTextureDesc(sourceTextureHandle);
            // 不清理纹理，保留原有内容。 // Do not clear the texture, keep the original content. // テクスチャをクリアせず、元の内容を保持します。
            mainDesc.clearBuffer = false;
            mainDesc.msaaSamples = MSAASamples.None; // 不使用多重采样。 // Do not use multi-sampling. // マルチサンプリングを使用しません。
            mainDesc.depthBufferBits = 0; // 不需要深度缓冲。 // No depth buffer needed. // 深度バッファは不要です。
            // 关闭 mipmap 以节省内存和提升性能。开启后在 Effect 中的扰动采样会有问题。
            // Disable mipmap to save memory and improve performance. Enabling it will cause problems with distortion sampling in Effect.
            // メモリを節約し、パフォーマンスを向上させるためにミップマップを無効にします。有効にすると、Effectの歪みサンプリングに問題が発生します。
            mainDesc.useMipMap = false;
            mainDesc.autoGenerateMips = false; // 关闭自动生成 mipmap。 // Disable automatic mipmap generation. // 自動ミップマップ生成を無効にします。
            // 使用半精度格式以支持 HDR 颜色。 // Use half-precision format to support HDR colors. // HDRカラーをサポートするために半精度フォーマットを使用します。
            mainDesc.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;

            #region 获取当前相机纹理 // Get current camera texture // 現在のカメラテクスチャを取得する

            // 获取当前相机的渲染目标纹理作为底图，将alpha处理成0。这样在之后的 Blur 混合后流体边缘会融入背景颜色。
            // 使用单色纹理背景色会影响 Blur 混合，最终渲染回主纹理时如果背景色和场景色差异过大，边缘会有明显的色差。
            // Get the current camera's render target texture as the background and set alpha to 0. This way, after Blur blending, the fluid edges will blend into the background color.
            // Using a solid color texture background will affect Blur blending. When finally rendering back to the main texture, if the background color differs too much from the scene color, there will be obvious color differences at the edges.
            // 現在のカメラのレンダーターゲットテクスチャを背景として取得し、アルファを0に設定します。これにより、Blur ブレンド後に流体の端が背景色に溶け込みます。
            // 単色テクスチャの背景色はBlur ブレンドに影響します。最終的にメインテクスチャにレンダリングし直すとき、背景色とシーンの色の差が大きすぎると、端に明らかな色差が生じます。
            TextureDesc grabAsBgDesc = mainDesc;
            // 抓取当前相机渲染目标纹理作为背景图。之后在 Effect 中作为背景图使用。
            // Grab the current camera's render target texture as the background image. Later used as background in Effect.
            // 現在のカメラのレンダーターゲットテクスチャを背景画像として取得します。後でEffectで背景として使用されます。
            grabAsBgDesc.name = GetName("grabAsBgSourceTh");
            TextureHandle grabAsBgSourceTh = renderGraph.CreateTexture(grabAsBgDesc);
            // 抓取当前相机渲染目标纹理作为流体粒子绘制的背景图。这里 alpha 处理成 0。在之后的 Blur 混合后流体边缘会融入背景颜色。
            // Grab the current camera's render target texture as the background for fluid particle rendering. Here alpha is set to 0. After Blur blending, fluid edges will blend into the background color.
            // 現在のカメラのレンダーターゲットテクスチャを流体粒子レンダリングの背景として取得します。ここでアルファは0に設定されます。Blur ブレンド後、流体の端が背景色に溶け込みます。
            grabAsBgDesc.name = GetName("liquidParticleTh");
            TextureHandle liquidParticleTh = renderGraph.CreateTexture(grabAsBgDesc);
            PassGrabAsBg(renderGraph, sourceTextureHandle, grabAsBgSourceTh, liquidParticleTh, GetName("Grab As Bg"));
            
            #endregion
            
            #region 绘制流体粒子 // Draw fluid particles // 流体粒子を描画する
            
            // 判断当前相机是否为场景视图相机。 // Check if the current camera is a scene view camera. // 現在のカメラがシーンビューカメラかどうかを判断します。
            bool isSceneView = cameraData.cameraType == CameraType.SceneView;

            // ---- 独立透明度场纹理 // Independent opacity field texture // 独立透明度場テクスチャ ---- //
            // 仅在有非恒1透明度曲线的 Gradient 粒子且非场景视图时启用（场景视图直接绘制到相机、无后续模糊/合成，不需要）。
            // RG 半精度：R=Σ(覆盖×O)、G=Σ覆盖，由粒子加性累加；须每帧清零（加性混合）。合成阶段 O=R/G。
            // Enabled only when a Gradient particle has a non-constant-1 opacity curve and this is not the scene view (scene view
            // draws straight to the camera with no later blur/composite). RG half: R=Σ(coverage×O), G=Σcoverage, additively
            // accumulated by particles; must be cleared each frame (additive blend). The composite computes O=R/G. // RG 半精度。
            bool useOpacityField = opacityFieldActive && !isSceneView;
            TextureHandle liquidOpacityTh = default;
            if (useOpacityField)
            {
                TextureDesc opacityDesc = mainDesc;
                opacityDesc.colorFormat = GraphicsFormat.R16G16_SFloat;
                opacityDesc.name = GetName("liquidOpacityTh");
                opacityDesc.clearBuffer = true;
                opacityDesc.clearColor = Color.clear;
                liquidOpacityTh = renderGraph.CreateTexture(opacityDesc);
            }

            // ---- 添加绘制到 Pass // Add drawing to Pass // パスに描画を追加 ---- //
            using (var builder = renderGraph.AddRasterRenderPass<PassData>(GetName("Particles"), out var passData))
            {
                // 通道数据设置。 // Pass data setup.  // パスデータ設定。
                passData.CameraData = cameraData;
                passData.Settings = _settings;

                passData.QuadMesh = _quadMesh; // 用于绘制流体粒子的四边形网格。
                passData.MatricesCache = _matricesCache;
                passData.ColorArrayCache = _colorArrayCache;
                passData.OpacityArrayCache = _opacityArrayCache;
                passData.FrustumPlanes = _frustumPlanes;
                passData.Mpb = _mpbParticle;
                passData.OpacityFieldActive = useOpacityField;
                passData.DrawOrder = _drawOrderCache; // 描述符绘制顺序（按 RenderOrder）。 // descriptor draw order (by RenderOrder). // 記述子描画順。
                passData.DrawOrderComparer = _drawOrderComparer;
                passData.ParticleMaterialInstances = _particleMaterialInstances;

                // GPU 常驻模式：取 GPU 缓冲直读绘制（DrawProcedural），否则走 CPU 路径。
                // GPU resident mode: read GPU buffers and draw via DrawProcedural; otherwise the CPU path.
                // GPU 常駐モード：GPU バッファを直読して DrawProcedural、それ以外は CPU パス。
                // 渲染读平滑后的标量 float2 (x=密度, y=速度)，原始 velocity 不再需要（丢弃）。 // Render reads the smoothed scalars (x=density, y=speed); raw velocity no longer needed. // 平滑スカラーを使用。
                bool hasGpuBuffers = Liquid2DSimulation.TryGetRenderBuffers(out var gpuPos, out var gpuCol, out var gpuRad,
                    out var gpuType, out var gpuActive, out _, out var gpuScalars, out int gpuCount, out var gpuDesc);
                passData.GPUMode = Liquid2DSimulation.Mode == Liquid2DSimulationMode.Gpu && hasGpuBuffers;
                if (passData.GPUMode)
                {
                    passData.GPUMaterial = MaterialParticleGpu;
                    passData.GPUPositions = gpuPos;
                    passData.GPUColors = gpuCol;
                    passData.GPURadii = gpuRad;
                    passData.GPUTypeIds = gpuType;
                    passData.GPUActive = gpuActive;
                    passData.GPURenderScalars = gpuScalars; // 渐变用平滑标量 float3 (x=密度→Foam, y=速度→Speed, z=Impact 累加器 F)。 // smoothed scalars (x=density→Foam, y=speed→Speed, z=Impact accumulator F). // 平滑スカラー。
                    passData.GPUCount = gpuCount;
                    passData.GPUDescriptors = gpuDesc;
                }

                builder.SetRenderAttachment(
                    // 设置渲染目标纹理句柄和声明使用纹理句柄。
                    // Set render target texture handle and declare usage texture handle.
                    // レンダーターゲットテクスチャハンドルを設定し、使用テクスチャハンドルを宣言します。
                    isSceneView ? sourceTextureHandle : liquidParticleTh,
                    0, AccessFlags.Write);

                // 独立透明度场：绑定第二渲染目标(RG)。须与 shader 的 _OPACITY_FIELD 输出目标数一致（exec 内按 OpacityFieldActive 开关关键字）。
                // Independent opacity field: bind the 2nd render target (RG). Must match the shader's _OPACITY_FIELD output count
                // (the exec toggles the keyword by OpacityFieldActive). // 独立透明度場：第二 RT(RG) を束縛。
                if (useOpacityField)
                    builder.SetRenderAttachment(liquidOpacityTh, 1, AccessFlags.Write);

                // CPU 路径经 cmd 设置描述符材质的 _OPACITY_FIELD（材质关键字属全局状态），须声明允许。 // The CPU path sets the descriptor material's _OPACITY_FIELD via cmd (global state), so allow it. // CPU パスは cmd で材質キーワードを設定するため許可。
                builder.AllowGlobalStateModification(!passData.GPUMode);

                // 设置绘制方法。 // Set drawing method. // 描画メソッドを設定します。
                builder.SetRenderFunc((PassData data, RasterGraphContext context) => ExecutePassParticle(data, context));
            }

            // 编辑场景相机不进行后续模糊和效果处理。直接返回粒子，方便编辑操作。
            // Scene view cameras do not perform subsequent blur and effect processing. Directly return particles for convenient editing operations.
            // シーンビューカメラは後続のブラーとエフェクト処理を行いません。編集操作を容易にするために粒子を直接返します。
            if (isSceneView)
                return;
            #endregion
            
            #region 模糊处理 // Blur processing // ブラー処理
            
            // 最终模糊纹理句柄，给到之后的处理步骤。
            // Final blur texture handle for subsequent processing steps.
            // 後続の処理ステップに渡される最終ブラーテクスチャハンドル。
            TextureHandle blurThFinal;
            // 独立透明度场的最终模糊图(RG)。与颜色图并行走完模糊链，供合成阶段 O=R/G。 // Final-blurred opacity field (RG), parallel to the color chain, for composite O=R/G. // 最終透明度場(RG)。
            TextureHandle blurThFinalO = default;

            // 多次迭代模糊。 // Multiple iterations of blur. // ブラーの複数回反復。
            if (_settings.Blur.Iterations > 0)
            {
                // ----- 创建纹理句柄 // Create texture handles // テクスチャハンドルを作成 ---- //
                // 模糊纹理描述。 // Blur texture description. // ブラーテクスチャの説明。
                TextureDesc blurDesc = mainDesc;
                // 这里使用当前相机尺寸四分之一的尺寸来提升性能。// 注意。缩放尺寸也会影响模糊的效果。
                // Here use quarter size of current camera dimensions to improve performance. // Note: Scaling size also affects blur effects.
                // ここでは、パフォーマンスを向上させるために現在のカメラの4分の1のサイズを使用します。// 注意：スケールサイズはブラー効果にも影響します。
                blurDesc.width = cameraData.cameraTargetDescriptor.width / (int)_settings.Blur.ScaleFactor;
                blurDesc.height = cameraData.cameraTargetDescriptor.height / (int)_settings.Blur.ScaleFactor;
                
                blurDesc.name = GetName("Blur Left");
                TextureHandle blurThLeft = renderGraph.CreateTexture(blurDesc);
                blurDesc.name = GetName("Blur Right");
                TextureHandle blurThRight = renderGraph.CreateTexture(blurDesc);
                blurDesc.name = GetName("Blur Core");
                TextureHandle blurThCore = renderGraph.CreateTexture(blurDesc);

                // 独立透明度场的模糊图对(RG，ping-pong)。仅启用时创建。 // Opacity field blur pair (RG, ping-pong), created only when active. // 透明度場ブラー対(RG)。
                TextureHandle blurThLeftO = default, blurThRightO = default;
                if (useOpacityField)
                {
                    TextureDesc blurDescO = blurDesc;
                    blurDescO.colorFormat = GraphicsFormat.R16G16_SFloat;
                    blurDescO.name = GetName("Blur Left O");
                    blurThLeftO = renderGraph.CreateTexture(blurDescO);
                    blurDescO.name = GetName("Blur Right O");
                    blurThRightO = renderGraph.CreateTexture(blurDescO);
                }

                // 复制流体粒子纹理到第一个模糊纹理和源颜色纹理。因为尺寸不同不能直接使用 liquidParticleTh。
                // Copy fluid particle texture to first blur texture and source color texture. Cannot use liquidParticleTh directly due to different sizes.
                // 流体粒子テクスチャを最初のブラーテクスチャとソースカラーテクスチャにコピーします。サイズが異なるためliquidParticleThを直接使用できません。
                renderGraph.AddBlitPass(
                    liquidParticleTh, blurThLeft,
                    Vector2.one, Vector2.zero, passName: GetName("Particles to Blur"));
                // 透明度场同样下采样拷贝到第一张模糊图(RG)。 // Downscale-copy the opacity field into the first opacity blur texture (RG). // 透明度場も下採样コピー。
                if (useOpacityField)
                    renderGraph.AddBlitPass(
                        liquidOpacityTh, blurThLeftO,
                        Vector2.one, Vector2.zero, passName: GetName("Opacity to Blur"));
                
                // ---- 添加绘制到 Pass // Add drawing to Pass // パスに描画を追加 ---- //
                // 计算核心保持使用哪次迭代的模糊纹理。
                // Calculate which iteration of blur texture to use for core keeping.
                // コア保持にどの反復のブラーテクスチャを使用するかを計算します。
                bool coreKeep = _settings.Blur.Iterations > 1 && _settings.Blur.CoreKeepIntensity > 0f;
                int coreKeepIteration = Mathf.Clamp((int)(_settings.Blur.Iterations *  (1 - _settings.Blur.CoreKeepIntensity)), 1, _settings.Blur.Iterations - 1);
                
                TextureHandle blurThMain = blurThLeft; // 模糊迭代的最终纹理句柄。 // Final texture handle for blur iterations. // ブラー反復の最終テクスチャハンドル。
                TextureHandle blurThMainO = blurThLeftO; // 透明度场迭代的最终句柄(RG)。 // Final opacity iteration handle (RG). // 透明度場の最終句柄(RG)。
                for (var i = 0; i < _settings.Blur.Iterations; ++i)
                {
                    // 交替使用两个模糊纹理句柄进行模糊。透明度场(RG)与颜色图共用同一 PassBlur 的同一批偏移一起模糊(真 MRT)。
                    // Alternately use two blur texture handles for blurring. The opacity field (RG) is blurred together with the
                    // color texture in the same PassBlur using the same offsets (true MRT). // 透明度場(RG)は色図と同 PassBlur で同時ブラー。
                    PassBlur(
                        renderGraph,
                        i % 2 == 0 ? blurThLeft : blurThRight, i % 2 == 0 ? blurThRight : blurThLeft,
                        i, GetName(GetBlurIndexName(i)),
                        useOpacityField,
                        i % 2 == 0 ? blurThLeftO : blurThRightO, i % 2 == 0 ? blurThRightO : blurThLeftO);
                    
                    // 选择某次迭代的模糊图作为核心保持图。
                    // Select the blur image from a certain iteration as the core keep image.
                    // 特定の反復のブラー画像をコア保持画像として選択します。
                    if (coreKeep && i == coreKeepIteration)
                    {
                        // 必须按 PassBlur 的写入奇偶取第 i 次迭代的结果：偶数迭代写入 blurThRight，奇数迭代写入 blurThLeft。
                        // 之前固定取 blurThRight，在 coreKeepIteration 为奇数时会取到偏锐的上一级图。与下方最终图选择（line 398）同奇偶。
                        // Must pick iteration i's actual output by PassBlur's write parity: even iterations write blurThRight,
                        // odd iterations write blurThLeft. Previously this always read blurThRight, taking a one-level-too-sharp
                        // image when coreKeepIteration is odd. Same parity as the final-image pick below.
                        // PassBlur の書込み奇偶に合わせて第 i 反復の結果を取得（偶数→blurThRight、奇数→blurThLeft）。
                        TextureHandle blurThIterResult = i % 2 == 0 ? blurThRight : blurThLeft;
                        renderGraph.AddBlitPass(
                            blurThIterResult, blurThCore,
                            Vector2.one, Vector2.zero, passName: GetName("Blur: Get Blur Core"));
                    }
                    
                    // 记录最后一张模糊图作为最终模糊图。
                    // Record the last blur image as the final blur image.
                    // 最後のブラー画像を最終ブラー画像として記録します。
                    if (i == _settings.Blur.Iterations - 1)
                    {
                        blurThMain = i % 2 == 0 ? blurThRight : blurThLeft;
                        if (useOpacityField) blurThMainO = i % 2 == 0 ? blurThRightO : blurThLeftO;
                    }
                }

                // ---- 核心保持图叠加 // Core keep image overlay // コア保持画像オーバーレイ ---- //
                if (coreKeep)
                {
                    // 将前期模糊的一张图作为核心保持图，和最后一张模糊图进行叠加，得到最终的模糊图。
                    // 这样在模糊迭代多且强度大时，也能保持粒子核心的形状，防止孤立粒子被过度模糊透明度过低而被裁剪掉。
                    // 更接近 SDF 的效果。
                    // Use an early-stage blur image as the core keep image and overlay it with the final blur image to get the final blur image.
                    // This way, even with many blur iterations and high intensity, the particle core shape can be maintained, preventing isolated particles from being over-blurred with low transparency and being clipped.
                    // Closer to SDF effects.
                    // 早期のブラー画像をコア保持画像として使用し、最終的なブラー画像とオーバーレイして最終的なブラー画像を取得します。
                    // このように、ブラー反復が多く強度が高い場合でも、粒子のコア形状を維持でき、孤立した粒子が過度にぼかされて透明度が低くなりクリップされることを防げます。
                    // SDFエフェクトにより近い効果です。
                    
                    blurDesc.name = GetName("Blur Combine Core");
                    TextureHandle blurThCombineCore = renderGraph.CreateTexture(blurDesc);
                    using (var builder = renderGraph.AddRasterRenderPass<PassData>("Blur: Combine Core ", out var passData))
                    {
                        // 设置渲染目标纹理句柄和声明使用纹理句柄。
                        // Set render target texture handle and declare texture handle usage.
                        // レンダーターゲットテクスチャハンドルを設定し、テクスチャハンドル使用を宣言します。
                        builder.SetRenderAttachment(blurThCombineCore, 0, AccessFlags.Write);
                        builder.UseTexture(blurThMain, AccessFlags.Read);
                        builder.UseTexture(blurThCore, AccessFlags.Read);
                        passData.Mpb = _mpbCombineCore;
                        passData.CombineMaterial = MaterialBlurCombineTwo;
                        passData.CombineMainTh = blurThMain;
                        passData.CombineCoreTh = blurThCore;

                        // 设置绘制方法。 // Set drawing method. // 描画メソッドを設定します。
                        builder.SetRenderFunc((PassData data, RasterGraphContext context) => ExecutePassCombineCore(data, context));
                    }
                
                    // ---- 叠加后模糊 // Blur after overlay // オーバーレイ後のブラー ---- //
                    // 这一步使得核心保持图和最后的模糊图更好地融合在一起。
                    // This step makes the core keep image and the final blur image blend better together.
                    // このステップにより、コア保持画像と最終的なブラー画像がより良く融合します。
                    blurDesc.name = GetName("Blur: Final");
                    blurThFinal = renderGraph.CreateTexture(blurDesc);
                    // 透明度场不参与 CombineTwo（那是覆盖度/颜色的核心保持锐化，会破坏 R/G 比值）；仅取迭代末的透明度图，
                    // 与颜色的最终模糊共用同一 PassBlur 再模糊一次，与颜色链对齐。 // Opacity skips CombineTwo (a coverage/color core-keep
                    // sharpen that would break the R/G ratio); it takes the last-iteration opacity and shares the final PassBlur to
                    // stay aligned with the color chain. // 透明度場は CombineTwo に不参加、最終 PassBlur を共有。
                    if (useOpacityField)
                    {
                        TextureDesc blurDescO = blurDesc;
                        blurDescO.colorFormat = GraphicsFormat.R16G16_SFloat;
                        blurDescO.name = GetName("Blur: Final O");
                        blurThFinalO = renderGraph.CreateTexture(blurDescO);
                    }
                    PassBlur(renderGraph, blurThCombineCore, blurThFinal, 0, GetName("Blur: Final"),
                        useOpacityField, blurThMainO, blurThFinalO);
                }
                else
                {
                    // 不进行核心保持时，直接使用最后一张模糊图作为最终模糊图。
                    // When not performing core keeping, directly use the last blur image as the final blur image.
                    // コア保持を行わない場合、最後のブラー画像を最終ブラー画像として直接使用します。
                    blurThFinal = blurThMain;
                    if (useOpacityField) blurThFinalO = blurThMainO;
                }
            }
            else
            {
                // 不进行模糊时，直接使用流体粒子纹理作为最终模糊纹理。
                // When not performing blur, directly use fluid particle texture as the final blur texture.
                // ブラーを行わない場合、流体粒子テクスチャを最終ブラーテクスチャとして直接使用します。
                blurThFinal = liquidParticleTh;
                if (useOpacityField) blurThFinalO = liquidOpacityTh;
            }
            #endregion

            #region 流体阻挡物 // Fluid obstructor // 流体障害物
            
            // 创建阻挡纹理。用于之后的水体效果处理Shader。一般是挡板、管道、地形、容器等。
            // Create obstructor texture. Used for subsequent water effect processing shaders. Generally for baffles, pipes, terrain, containers, etc.
            // 阻挡纹理一般不需要模糊处理。

            // ---- 创建流体阻挡纹理 // Create fluid obstructor texture // 流体阻挡テクスチャを作成 ---- //
            TextureDesc liquidObstructorDesc = mainDesc;
            liquidObstructorDesc.name = GetName("liquid 2d Obstructor");
            // 必须先清成透明：本纹理是 RenderGraph 池化纹理，若不清会残留上一个 Pass（常是流体粒子图）的内容，
            // 其 alpha 会被效果 Shader 当成阻挡物画成黑块（且跟随流体运动）。mainDesc.clearBuffer 为背景图保留内容而设为 false，这里需覆盖。
            // Must clear to transparent: this is a pooled RenderGraph texture; without clearing it retains a previous pass's
            // content (often the fluid particle texture), whose alpha is treated as an obstructor and drawn black (moving with
            // the fluid). mainDesc.clearBuffer is false to keep the background's content, so override it here.
            // 透明にクリアする必要があります：プール化テクスチャのため、クリアしないと前のPass（多くは流体粒子図）の内容が残り、
            // その alpha が阻害物として黒く描画されます（流体に追従）。mainDesc.clearBuffer は背景保持のため false なのでここで上書きします。
            liquidObstructorDesc.clearBuffer = true;
            liquidObstructorDesc.clearColor = Color.clear;
            TextureHandle liquidObstructorTh = renderGraph.CreateTexture(liquidObstructorDesc);

            PassLayerRenderers(renderGraph, GetName("liquid 2d Obstructor"), liquidObstructorTh, _obstructorFilteringSettings, renderingData, cameraData, lightData);
            #endregion

            #region 流体遮挡物 // Fluid occluder // 流体オクルーダー

            // 创建遮挡纹理。用于之后的水体效果处理Shader。一般是正面的遮挡物，但不会阻碍流体的流动。
            // Create cloner texture. Used for subsequent water effect processing shaders. Generally for front cloners, but will not hinder fluid flow.
            // クローンターテクスチャを作成します。後で水エフェクト処理シェーダーに使用されます。一般的には前面のクローンですが、流体の流れを妨げることはありません。
            
            // ---- 创建流体遮挡纹理 // Create fluid occluder texture // 流体オクルーダーテクスチャを作成 ---- //
            TextureDesc liquidOccluderDesc = mainDesc;
            liquidOccluderDesc.name = GetName("liquid 2d Occluder");
            // 同阻挡纹理：必须先清成透明，否则池化纹理残留内容会被当成遮挡物。
            // Same as the obstructor texture: must clear to transparent, otherwise pooled residual content is treated as an occluder.
            // 阻害テクスチャと同様：透明にクリアしないと、プール化テクスチャの残留内容が遮蔽物として扱われます。
            liquidOccluderDesc.clearBuffer = true;
            liquidOccluderDesc.clearColor = Color.clear;
            TextureHandle liquidOccluderTh = renderGraph.CreateTexture(liquidOccluderDesc);
            
            // 判断是否配置了遮挡层：必须看「渲染层」掩码（renderingLayerMask），而不是 GameObject 层掩码（layerMask）。
            // 后者在构造过滤设置时被设成 ~0（全部），恒不为 0，会导致没配置遮挡时也误判为有遮挡、空跑遮挡 Pass。
            // Must test the rendering-layer mask, not the GameObject layerMask (set to ~0 in the ctor, so always non-zero,
            // which would wrongly report "has occluder" and run an empty occluder pass even when none is configured).
            // 遮挡層の有無は renderingLayerMask で判定する（layerMask は ~0 固定で常に非ゼロ）。
            bool isHaveOccluder = _occluderFilteringSettings.renderingLayerMask != 0;
            if (isHaveOccluder)
                PassLayerRenderers(renderGraph, GetName("liquid 2d Occluder"), liquidOccluderTh, _occluderFilteringSettings, renderingData, cameraData, lightData);
            
            #endregion
            
            #region 液体受光 // Liquid lighting // 液体の受光

            // 把光照画进一张与模糊同分辨率的光照纹理（光照变化平缓，降分辨率足够），合成时再乘进液体颜色。
            // 单独成 Pass 是为了不让 3D 光照的全局关键字乘进 Effect 合成 Pass 已有的变体。
            // Draw lighting into a light texture at the blur resolution (lighting varies smoothly, so low-res is enough); the
            // composite multiplies it into the liquid color. Kept in its own pass so the 3D global light keywords don't multiply
            // the Effect composite pass's existing variants.
            // ライティングをブラーと同解像度のライトテクスチャに描き、合成時に液体色へ乗算する。
            bool lightEnable = _settings.Lighting.Enable;
            bool light3D = cameraData.renderer is UniversalRenderer;
            TextureHandle lightModTh = default, lightAddTh = default;
            if (lightEnable)
            {
                TextureDesc lightDesc = mainDesc;
                lightDesc.width = Mathf.Max(1, cameraData.cameraTargetDescriptor.width / (int)_settings.Blur.ScaleFactor);
                lightDesc.height = Mathf.Max(1, cameraData.cameraTargetDescriptor.height / (int)_settings.Blur.ScaleFactor);
                lightDesc.name = GetName("Light Modulate");
                lightModTh = renderGraph.CreateTexture(lightDesc);
                if (light3D)
                {
                    lightAddTh = renderGraph.defaultResources.blackTexture;
                }
                else
                {
                    lightDesc.name = GetName("Light Additive");
                    lightAddTh = renderGraph.CreateTexture(lightDesc);
                }

                using (var builder = renderGraph.AddRasterRenderPass<PassData>(GetName("Lighting"), out var passData))
                {
                    passData.MaterialEffect = _materialEffect;
                    passData.Mpb = _mpbEffect;
                    passData.Light3D = light3D;
                    builder.SetRenderAttachment(lightModTh, 0, AccessFlags.Write);
                    if (light3D)
                    {
                        _ambientDirs[0] = new Vector3(0f, 0f, cameraData.worldSpaceCameraPos.z < 0f ? -1f : 1f);
                        RenderSettings.ambientProbe.Evaluate(_ambientDirs, _ambientResults);
                        passData.LightAmbient = _ambientResults[0];
                        passData.LightAdditionalCount = lightData.additionalLightsCount;
                    }
                    else
                    {
                        builder.SetRenderAttachment(lightAddTh, 1, AccessFlags.Write);
                        // 2D 光照纹理是 2D 渲染器设的全局纹理；Liquid2DLightDefaultsPass 保证它们本帧一定有值。
                        // The 2D light textures are globals set by the 2D renderer; Liquid2DLightDefaultsPass guarantees they are set this frame.
                        // 2D ライトテクスチャは 2D レンダラーのグローバル。Liquid2DLightDefaultsPass が今フレームの設定を保証する。
                        for (int i = 0; i < Liquid2DLightDefaultsPass.ShapeLightTextureIds.Length; i++)
                            builder.UseGlobalTexture(Liquid2DLightDefaultsPass.ShapeLightTextureIds[i]);
                    }
                    builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                    {
                        data.Mpb.Clear();
                        if (data.Light3D)
                        {
                            data.Mpb.SetColor(ShaderIds.LiquidAmbient, data.LightAmbient);
                            data.Mpb.SetFloat(ShaderIds.LiquidAdditionalLightsCount, data.LightAdditionalCount);
                        }
                        context.cmd.DrawProcedural(Matrix4x4.identity, data.MaterialEffect,
                            data.Light3D ? EffectPassLight3D : EffectPassLight2D, MeshTopology.Triangles, 3, 1, data.Mpb);
                    });
                }
            }

            #endregion

            #region 水体效果处理 // Water effect processing // 水エフェクト処理

            // ---- 添加绘制到 Pass // Add drawing to Pass // パスに描画を追加 ---- //
            using (var builder = renderGraph.AddRasterRenderPass<PassData>(GetName("liquid 2d Effect"), out var passData))
            {
                passData.LightEnable = lightEnable;
                if (lightEnable)
                {
                    passData.LightModTh = lightModTh;
                    passData.LightAddTh = lightAddTh;
                    builder.UseTexture(lightModTh, AccessFlags.Read);
                    builder.UseTexture(lightAddTh, AccessFlags.Read);
                }

                // 通道数据设置。 // Pass data setup.  // パスデータ設定。
                passData.CameraData = cameraData;
                passData.Settings = _settings;
                
                passData.MaterialEffect = _materialEffect;
                passData.Mpb = _mpbEffect;
                passData.SourceTh = grabAsBgSourceTh; // 当前相机纹理作为背景图。 // Current camera texture as background image. // 現在のカメラテクスチャを背景画像として。
                passData.BlurFinalTh = blurThFinal; // 最终模糊纹理。 // Final blur texture. // 最終ブラーテクスチャ。
                passData.ObstructorTh = liquidObstructorTh; // 流体阻挡纹理。 // Fluid obstructor texture. // 流体阻挡テクスチャ。

                passData.IsHaveOccluder = isHaveOccluder;
                if (isHaveOccluder)
                {
                    passData.OccluderTh = liquidOccluderTh;
                }

                // 独立透明度场：把最终模糊后的透明度图(RG)交给合成，shader 内 O=R/G 并入最终 alpha。 // Opacity field: hand the final-blurred RG texture to the composite; shader O=R/G into final alpha. // 独立透明度場を合成へ。
                passData.EffectOpacityField = useOpacityField;
                if (useOpacityField) passData.EffectOpacityTh = blurThFinalO;

                // 设置渲染目标纹理句柄和声明使用纹理句柄。
                // Set render target texture handle and declare usage texture handle.
                // レンダーターゲットテクスチャハンドルを設定し、使用テクスチャハンドルを宣言します。
                builder.SetRenderAttachment(sourceTextureHandle, 0, AccessFlags.Write);
                builder.UseTexture(passData.SourceTh, AccessFlags.Read);
                builder.UseTexture(passData.BlurFinalTh, AccessFlags.Read);
                builder.UseTexture(passData.ObstructorTh, AccessFlags.Read);
                if (isHaveOccluder)
                {
                    builder.UseTexture(passData.OccluderTh, AccessFlags.Read);
                }
                if (useOpacityField)
                {
                    builder.UseTexture(passData.EffectOpacityTh, AccessFlags.Read);
                }
                
                // 设置绘制方法。 // Set drawing method. // 描画メソッドを設定します。
                builder.SetRenderFunc((PassData data, RasterGraphContext context) => ExecutePassEffect(data, context));
            }
            #endregion

            #region Display Overlay // Display Overlay // Display Overlay

            // Effect Pass 之后，将 Liquid2DDebugParticleDisplay 粒子叠加绘制到相机颜色缓冲，使其覆盖在水体效果之上、
            // 不被扰动 Shader 干扰（Editor + Build 一致）。实例来自组件自维护的静态注册表，避免每帧 FindObjectsByType 全场景扫描。
            // After the Effect Pass, draw Liquid2DDebugParticleDisplay particles into the camera color buffer so they appear
            // above the water effect, undisturbed by the distortion shader (same for Editor + Build). Instances come from the
            // component's self-maintained static registry, avoiding a per-frame full-scene FindObjectsByType scan.
            // Effect Pass の後、Liquid2DDebugParticleDisplay の粒子をカメラカラーバッファに描画し、水体エフェクトの上に重ねます
            // （歪み Shader の影響を受けない、Editor + Build 共通）。インスタンスは静的レジストリから取得し全シーン走査を回避します。
            var activeDisplays = Liquid2DDebugParticleDisplay.Instances;
            if (activeDisplays.Count > 0)
            {
                using (var builder = renderGraph.AddRasterRenderPass<PassData>(
                    GetName("Particle Display Overlay"), out var passData))
                {
                    passData.Displays = activeDisplays;
                    builder.SetRenderAttachment(sourceTextureHandle, 0, AccessFlags.Write);
                    builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                    {
                        for (int i = 0; i < data.Displays.Count; i++)
                            data.Displays[i].ExecuteDraw(context.cmd);
                    });
                }
            }

            #endregion
        }
        
        /// <summary>
        /// 预热本 Feature 会绘制的 Gradient 模式描述符的渐变 LUT（主线程创建纹理）。仅烘焙尚未烘焙/已失效者，无粒子或非 Gradient 时零开销。
        /// Warm up gradient LUTs for the Gradient-mode descriptors this feature will draw (creates textures on the main thread).
        /// Only bakes those not yet baked / invalidated; zero cost when there are no particles or none use Gradient.
        /// 本 Feature が描画する Gradient モード記述子の LUT を予熱（メインスレッドで作成）。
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
                if (d == null || !d.IsValid()) continue;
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

        /// <summary>
        /// 流体粒子绘制 Pass。将所有注册的流体粒子绘制到流体绘制。
        /// Fluid particle drawing Pass. Draw all registered fluid particles to fluid rendering.
        /// 流体粒子描画Pass。登録されたすべての流体粒子を流体レンダリングに描画。
        /// </summary>
        /// <param name="data"></param>
        /// <param name="context"></param>
        private static void ExecutePassParticle(PassData data, RasterGraphContext context)
        {
            var cmd = context.cmd;

            // GPU 常驻路径：程序化绘制直读 GPU 缓冲，绕过 CPU 逐粒子矩阵与回读。 // GPU-resident path: procedural draw from GPU buffers. // GPU 常駐パス。
            if (data.GPUMode)
            {
                ExecutePassParticleGpu(data, cmd);
                return;
            }

            Camera cam = data.CameraData.camera;
            // 使用非分配重载填充复用的视锥平面缓存。 // Fill the reusable frustum planes cache using the non-allocating overload. // 非割り当てオーバーロードで再利用する視錐台平面キャッシュを充填します。
            GeometryUtility.CalculateFrustumPlanes(cam, data.FrustumPlanes);

            var mpb = data.Mpb;
            var matrices = data.MatricesCache;
            var colors = data.ColorArrayCache;
            var opacities = data.OpacityArrayCache; // 逐实例 O（仅独立透明度场启用时填充/上传）。 // Per-instance O (filled/uploaded only when the opacity field is active). // 逐実例 O。

            // 从模拟器（SoA）取数据绘制，绕过 Transform。按描述符（typeId）分组使用 GPU Instancing 批量绘制。
            // Read data from the simulation (SoA) and draw, bypassing Transform. Group by descriptor (typeId) and batch via GPU Instancing.
            // シミュレータ（SoA）からデータを取得して描画し、Transform を迂回します。記述子（typeId）でグループ化し GPU インスタンシングで描画。
            string nameTag = data.Settings.NameTag;
            if (!Liquid2DSimulation.TryGetRenderData(out var store, out var active, out var activeCount, out var descriptors))
                return;

            var positions = store.positions;
            var radiiArr = store.radii;
            var colorArr = store.colors;
            var typeArr = store.typeId;
            var speedArr = store.renderSpeeds; // 渐变 Speed 用（平滑速度）。 // for gradient Speed (smoothed speed). // Speed 用（平滑）。
            var densArr = store.densities;     // 渐变 Foam 用（平滑密度，纯密度亏空静态贴图）。 // for gradient Foam (smoothed density, pure density-deficit map). // Foam 用（平滑）。
            var foamArr = store.renderFoam;    // 渐变 Impact 用（冲击泡沫累加器 F，求解器每帧算好）。 // for gradient Impact (impact-foam accumulator F). // Impact 用。

            // 是否需在上传前把 store 的手调 sRGB 色转 linear（对齐 CPU 绘制路径与渐变 LUT 的上传边界）。循环外缓存，避免每粒子查询色彩空间。
            // Whether to convert the store's authored sRGB colors to linear before upload (aligning with the CPU draw path and the gradient LUT's upload boundary). Cached outside the loop to avoid a per-particle color-space query. // 上传前に sRGB→linear が要るか。ループ外でキャッシュ。
            bool toLinear = Liquid2DColorSpace.IsLinear;

            // 按描述符 RenderOrder 生成稳定的绘制顺序（值大者后画=在上层），消除多色流体重叠时因生成/销毁时序导致的随机遮挡。
            // Build a stable draw order by RenderOrder (larger draws last = on top), removing the spawn/despawn-timing-driven random occlusion when multi-color fluids overlap.
            // 記述子の RenderOrder で安定した描画順を生成（値が大きいほど後 = 上層）、多色流体重なりのランダム遮蔽を解消。
            var drawOrder = data.DrawOrder;
            BuildDrawOrder(descriptors, drawOrder, data.DrawOrderComparer);

            for (int oi = 0; oi < drawOrder.Count; oi++)
            {
                int t = drawOrder[oi];
                var d = descriptors[t];
                // 跳过无效组（缺少贴图或材质则无法绘制）。 // Skip invalid groups (cannot draw without sprite or material). // 無効なグループをスキップ。
                if (d == null || !d.IsValid()) continue;
                var settings = d.RenderSettings;

                // 当描述符 NameTag 不为空时，仅由相同 NameTag 的 Feature 渲染。
                // When the descriptor NameTag is not empty, only the Feature with the same NameTag renders it.
                // 記述子の NameTag が空でない場合、同じ NameTag の Feature のみが描画します。
                if (!string.IsNullOrEmpty(settings.NameTag) && !settings.NameTag.Equals(nameTag)) continue;

                // 独立透明度场：切换本描述符材质的 _OPACITY_FIELD，须与 Pass 绑定的渲染目标数一致（否则 shader 输出与附件不匹配）。
                // Toggle _OPACITY_FIELD on this descriptor's material; must match the render-target count the Pass bound (else the
                // shader's output count and the attachments mismatch). // 独立透明度場：材質の _OPACITY_FIELD を切替（附件数と一致必須）。
                // 只切本 Pass 的运行时实例，不改共享 .mat 资产。同一 Pass 服务多个相机（场景视图不开透明度场），且绘制在命令缓冲执行时才读关键字，故仍经 cmd 记录（按命令顺序生效）。
                // Toggle only this Pass's runtime instance, never the shared .mat asset. One Pass serves several cameras (scene view keeps the
                // field off) and draws read keywords at execution time, so still record via cmd (applied in command order).
                // 本 Pass の実行時インスタンスのみ切替（共有アセットは変更しない）。複数カメラで共用し実行時に読まれるため cmd 経由で記録。
                var material = GetParticleMaterialInstance(data.ParticleMaterialInstances, settings.Material);
                cmd.SetKeyword(material, new LocalKeyword(material.shader, OpacityFieldKeyword), data.OpacityFieldActive);

                // 渐变颜色映射参数（逐描述符预算，循环内每粒子按 t 采 CPU LUT 得色）。 // Gradient params (per descriptor; each particle samples the CPU LUT by t). // 渐変パラメータ。
                bool gradient = settings.ColorMode == EParticleColorMode.Gradient;
                var gradientSource = settings.GradientSource;
                float speedMin = settings.GradientSpeedMin;
                // 速度重映射：t = (speed − Min) / (Max − Min)，裁剪 0..1。低于 Min 视作 0（缓慢移动不出色/泡）。 // Speed remap; below Min → 0 (slow motion produces no color/foam). // 速度リマップ。
                float speedRangeInv = 1f / Mathf.Max(1e-4f, settings.GradientSpeedMax - settings.GradientSpeedMin);
                // 该类粒子静止密度 = 全局目标密度 × 材质密度倍率（与求解器 rho0 一致），用于把 SPH 密度归一化为密度比。 // rest density = global target × material scale (matches solver rho0). // 静止密度。
                float restDensity = Mathf.Max(1e-4f, Liquid2DSimulation.Params.TargetDensity *
                    (d.Material != null ? Mathf.Max(0.01f, d.Material.TargetDensityScale) : 1f));
                float foamStart = settings.GradientFoamStart;
                float foamRangeInv = 1f / Mathf.Max(1e-4f, settings.GradientFoamStart - settings.GradientFoamEnd);
                // 渐变 CPU LUT：Record 阶段（PrepareGradientLuts）已预热，这里每描述符取一次数组直接按索引查，
                // 避免每粒子调用 EnsureGradientLut（含 Unity 对象判空）的开销。 // Gradient CPU LUTs: warmed in Record; fetch the arrays once per descriptor and index directly, avoiding a per-particle EnsureGradientLut. // 記述子ごとに一度取得。
                Color[] cpuGradientLut = gradient ? settings.GetGradientLutCpu() : null;
                float[] cpuOpacityLut = gradient && data.OpacityFieldActive ? settings.GetOpacityLutCpu() : null;

                mpb.Clear();
                mpb.SetTexture(ShaderIds.MainTexId, settings.Sprite.texture);

                int count = 0; // 当前批次已填充的粒子数量。 // Number of particles in the current batch. // 現在のバッチの粒子数。
                for (int k = 0; k < activeCount; k++)
                {
                    int slot = active[k];
                    if (typeArr[slot] != t) continue;

                    float2 p = positions[slot];
                    // 可视直径 = 物理直径 × 描述符渲染倍率。metaball 融合需要远大于物理半径的可视 blob，
                    // 故渲染尺寸与物理半径解耦：radius 只管物理（碰撞/邻居/堆积），renderScale 单独管可视大小。
                    // Visual diameter = physical diameter × descriptor render multiplier; metaball fusion needs visual blobs
                    // much larger than the physics radius, so visual size is decoupled from physics radius: radius drives
                    // physics (collision/neighbor/packing) only, while renderScale drives the visual size.
                    // 可視直径 = 物理直径 × 記述子の描画倍率。メタボール融合には物理半径より大きい可視 blob が必要なため、
                    // 描画サイズは物理半径から分離：radius は物理（衝突/近傍/堆積）のみ、renderScale が可視サイズを担う。
                    float diameter = radiiArr[slot] * 2f * d.RenderScale;
                    var center = new Vector3(p.x, p.y, 0f);

                    // 视锥剔除。 // Frustum cull. // 視錐台カリング。
                    var bounds = new Bounds(center, new Vector3(diameter, diameter, diameter));
                    if (!GeometryUtility.TestPlanesAABB(data.FrustumPlanes, bounds)) continue;

                    // 直接构造「缩放 + 平移」矩阵，跳过 Matrix4x4.TRS 的四元数→矩阵换算（旋转恒为单位）。等价于 TRS(center, identity, (d,d,1))。
                    // Build the scale+translate matrix directly, skipping the quaternion→matrix work in Matrix4x4.TRS (rotation is always identity). Equivalent to TRS(center, identity, (d,d,1)). // 直接構築（回転は単位）。
                    Matrix4x4 m = Matrix4x4.identity;
                    m.m00 = diameter; m.m11 = diameter;
                    m.m03 = center.x; m.m13 = center.y; m.m23 = center.z;
                    matrices[count] = m;
                    // 颜色：Gradient 模式按每粒子标量采 CPU LUT（绕过运行时混色）；否则用 store 的每粒子色。
                    // Color: Gradient mode samples the CPU LUT by a per-particle scalar (bypassing runtime mixing); otherwise the store's per-particle color. // 色：Gradient は LUT サンプル、否則は store 色。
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
                            float ratio = densArr[slot] / restDensity;
                            tt = math.saturate((foamStart - ratio) * foamRangeInv);
                        }
                        else
                        {
                            // DensityWithImpact（=2）/ DensityWithSpeed（=3）/ Impact（=4）：求解器算好的动态泡沫累加器 F。 // solver's dynamic-foam accumulator F. // 動的泡累加器 F。
                            tt = foamArr[slot];
                        }
                        // 每粒子只算一次 LUT 索引，颜色与透明度共用（GradientLutIndex 内部已 saturate(t)）。 // One LUT index per particle, shared by color and opacity (GradientLutIndex saturates t internally). // 索引を1回だけ算出し色/透明度で共用。
                        int lutIdx = Liquid2DParticleRenderSettings.GradientLutIndex(tt);
                        Color gc = cpuGradientLut[lutIdx];
                        colors[count] = new Vector4(gc.r, gc.g, gc.b, gc.a);
                        // 透明度：按同一索引取 CPU 透明度 LUT。 // Opacity: index the CPU opacity LUT with the same index. // 透明度：同じ索引で CPU 透明度 LUT。
                        if (data.OpacityFieldActive) opacities[count] = cpuOpacityLut[lutIdx];
                    }
                    else
                    {
                        // store 存的是手调 sRGB 值；线性项目下按 SetColor 的口径转 linear 再上传（渐变分支的 LUT 已烘焙为上传值，不走这里）。
                        // The store holds authored sRGB values; in linear projects convert to linear per SetColor's convention before upload (the gradient branch's LUT is already baked to upload values). // store は sRGB 値。線形項目では SetColor に合わせ linear へ。
                        colors[count] = Liquid2DColorSpace.ToGpuUpload(colorArr[slot], toLinear);
                        // 非渐变粒子透明度倍率恒 1（不改变最终透明度）。 // Non-gradient particles: opacity multiplier is a constant 1 (no change). // 非渐変は O=1。
                        if (data.OpacityFieldActive) opacities[count] = 1f;
                    }
                    count++;

                    if (count == MaxInstancesPerBatch)
                    {
                        mpb.SetVectorArray(ShaderIds.ColorId, colors);
                        if (data.OpacityFieldActive) mpb.SetFloatArray(ShaderIds.Opacity, opacities);
                        cmd.DrawMeshInstanced(data.QuadMesh, 0, material, 0, matrices, count, mpb);
                        count = 0;
                    }
                }

                // 绘制剩余的最后一批。 // Draw the remaining last batch. // 残りの最後のバッチを描画します。
                if (count > 0)
                {
                    mpb.SetVectorArray(ShaderIds.ColorId, colors);
                    if (data.OpacityFieldActive) mpb.SetFloatArray(ShaderIds.Opacity, opacities);
                    cmd.DrawMeshInstanced(data.QuadMesh, 0, material, 0, matrices, count, mpb);
                }
            }
        }

        /// <summary>
        /// GPU 常驻路径的粒子绘制。按描述符（typeId）逐类用 DrawProcedural 绘制，直读 SphGpuSolver 的常驻 GPU 缓冲，
        /// Shader 内按 slot 取位置/颜色/半径并剔除非本类实例。绕过 CPU 逐粒子矩阵构建与每帧回读。
        /// Particle draw for the GPU-resident path. Draws per descriptor (typeId) via DrawProcedural, reading SphGpuSolver's
        /// resident GPU buffers directly; the shader fetches position/color/radius by slot and culls non-matching types.
        /// Bypasses CPU per-particle matrix building and per-frame readback.
        /// GPU 常駐パスの粒子描画。記述子ごとに DrawProcedural で描画し、常駐 GPU バッファを直読。
        /// </summary>
        private static void ExecutePassParticleGpu(PassData data, RasterCommandBuffer cmd)
        {
            var descriptors = data.GPUDescriptors;
            if (descriptors == null || data.GPUCount <= 0 || data.GPUMaterial == null) return;

            string nameTag = data.Settings.NameTag;
            var mpb = data.Mpb;

            // 独立透明度场：GPU 路径为共享材质，关键字整批统一切换（须与 Pass 绑定的渲染目标数一致）。 // Shared GPU material: toggle the keyword once for the whole batch (must match the Pass's attachment count). // 共有材質のためバッチ一括切替。
            SetKeyword(data.GPUMaterial, OpacityFieldKeyword, data.OpacityFieldActive);

            // 与 CPU 路径一致：按描述符 RenderOrder 生成稳定绘制顺序（值大者后画=在上层）。 // Same as the CPU path: stable draw order by RenderOrder (larger draws last = on top). // CPU パスと同様に RenderOrder で安定描画順。
            var drawOrder = data.DrawOrder;
            BuildDrawOrder(descriptors, drawOrder, data.DrawOrderComparer);

            for (int oi = 0; oi < drawOrder.Count; oi++)
            {
                int t = drawOrder[oi];
                var d = descriptors[t];
                if (d == null || !d.IsValid()) continue;
                var settings = d.RenderSettings;

                // NameTag 不为空时仅由同名 Feature 渲染（与 CPU 路径一致）。 // Same nameTag gating as the CPU path. // CPU パスと同じ nameTag ゲート。
                if (!string.IsNullOrEmpty(settings.NameTag) && !settings.NameTag.Equals(nameTag)) continue;

                mpb.Clear();
                mpb.SetBuffer(ShaderIds.PositionsBuf, data.GPUPositions);
                mpb.SetBuffer(ShaderIds.ColorsBuf, data.GPUColors);
                mpb.SetBuffer(ShaderIds.RadiiBuf, data.GPURadii);
                mpb.SetBuffer(ShaderIds.TypeIdsBuf, data.GPUTypeIds);
                mpb.SetBuffer(ShaderIds.ActiveIdxBuf, data.GPUActive);
                mpb.SetTexture(ShaderIds.MainTexId, settings.Sprite.texture);
                mpb.SetInteger(ShaderIds.TargetType, t);
                mpb.SetFloat(ShaderIds.RenderScale, d.RenderScale);

                // 渐变颜色映射：绑定速度/密度缓冲与 LUT，shader 内按每粒子标量采样（绕过 store 颜色）。速度/密度缓冲恒绑定
                // （GPU 模式下必有效），_UseGradient=0 时 shader 不会真正采样。
                // Gradient color mapping: bind velocity/density buffers + LUT; the shader samples by a per-particle scalar
                // (bypassing the store color). Velocity/density buffers are always bound (valid in GPU mode); the shader never
                // samples them when _UseGradient=0. // 渐変マッピング：速度/密度バッファと LUT を束縛。
                bool gradient = settings.ColorMode == EParticleColorMode.Gradient && data.GPURenderScalars != null;
                mpb.SetInteger(ShaderIds.UseGradient, gradient ? 1 : 0);
                if (data.GPURenderScalars != null) mpb.SetBuffer(ShaderIds.RenderScalarsBuf, data.GPURenderScalars);
                if (gradient)
                {
                    var lut = settings.GetGradientLut();
                    mpb.SetTexture(ShaderIds.GradientLut, lut ? lut : Texture2D.blackTexture);
                    mpb.SetInteger(ShaderIds.GradientSource, (int)settings.GradientSource);
                    mpb.SetFloat(ShaderIds.GradientSpeedMin, settings.GradientSpeedMin);
                    mpb.SetFloat(ShaderIds.GradientSpeedMax, settings.GradientSpeedMax);
                    // 该类粒子静止密度 = 全局目标密度 × 材质密度倍率（与 compute 的 rho0 一致）。 // rest density = global target × material scale (matches the compute's rho0). // 静止密度。
                    float restDensity = Mathf.Max(1e-4f, Liquid2DSimulation.Params.TargetDensity *
                        (d.Material != null ? Mathf.Max(0.01f, d.Material.TargetDensityScale) : 1f));
                    mpb.SetFloat(ShaderIds.RestDensity, restDensity);
                    mpb.SetFloat(ShaderIds.FoamStart, settings.GradientFoamStart);
                    mpb.SetFloat(ShaderIds.FoamEnd, settings.GradientFoamEnd);
                    // 独立透明度场：绑定透明度 LUT（shader 内按同一 t 采样得 O）。 // Opacity field: bind the opacity LUT (sampled by the same t → O). // 透明度 LUT を束縛。
                    if (data.OpacityFieldActive)
                    {
                        var olut = settings.GetOpacityLut();
                        mpb.SetTexture(ShaderIds.OpacityLut, olut ? olut : Texture2D.blackTexture);
                    }
                }
                else
                {
                    // 非渐变仍绑定一个占位 LUT，避免采样器未绑定告警（_UseGradient=0 时不会真正采样）。 // Bind a placeholder LUT to avoid unbound-sampler warnings. // 未使用時もプレースホルダ LUT を束縛。
                    mpb.SetTexture(ShaderIds.GradientLut, Texture2D.blackTexture);
                    // 非渐变但透明度场开启时，绑定占位透明度 LUT（shader 内 _UseGradient=0 不会真正采样）。 // Placeholder opacity LUT when the field is on but this descriptor is non-gradient. // 占位透明度 LUT。
                    if (data.OpacityFieldActive) mpb.SetTexture(ShaderIds.OpacityLut, Texture2D.blackTexture);
                }

                // 6 顶点/实例（两三角拼四边形），实例数 = 活动粒子数；Shader 内按 typeId 剔除非本类。
                // 6 verts/instance (quad), instances = active particle count; shader culls non-matching typeIds.
                // 6 頂点/インスタンス、インスタンス数 = アクティブ粒子数。
                cmd.DrawProcedural(Matrix4x4.identity, data.GPUMaterial, 0, MeshTopology.Triangles, 6, data.GPUCount, mpb);
            }
        }

        private void PassBlur(RenderGraph renderGraph, TextureHandle source, TextureHandle destination, int iteration, string passName,
            bool opacityField = false, TextureHandle opacitySource = default, TextureHandle opacityDest = default)
        {
            using (var builder = renderGraph.AddRasterRenderPass(passName, out PassData passData))
            {
                // 通道数据设置。 // Pass data setup.  // パスデータ設定。
                passData.Settings = _settings;

                passData.MaterialBlur = _materialBlur;
                passData.BlurSource = source;
                passData.BlurIteration = iteration;
                passData.Mpb = _mpbBlur;
                passData.BlurOpacityField = opacityField;
                passData.BlurOpacitySource = opacitySource;

                // 设置渲染目标纹理句柄和声明使用纹理句柄。
                // Set render target texture handle and declare usage texture handle.
                // レンダーターゲットテクスチャハンドルを設定し、使用テクスチャハンドルを宣言します。
                builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                builder.UseTexture(source, AccessFlags.Read);

                // 独立透明度场：第二源(RG)读、第二目标(RG)写，与颜色共用同一批模糊偏移。 // Opacity field: read 2nd source (RG), write 2nd target (RG), sharing the same offsets. // 独立透明度場：第二源/目標(RG)。
                if (opacityField)
                {
                    builder.SetRenderAttachment(opacityDest, 1, AccessFlags.Write);
                    builder.UseTexture(opacitySource, AccessFlags.Read);
                }

                // 设置绘制方法。 // Set drawing method. // 描画メソッドを設定します。
                builder.SetRenderFunc((PassData data, RasterGraphContext context) => ExecutePassBlur(data, context));
            }
        }
        
        /// <summary>
        /// 模糊 Pass。对输入的流体纹理进行模糊处理，并输出到下一个模糊纹理。
        /// Blur Pass. Apply blur processing to input fluid texture and output to next blur texture.
        /// ブラーPass。入力流体テクスチャにブラー処理を適用し、次のブラーテクスチャに出力。
        /// </summary>
        /// <param name="data"></param>
        /// <param name="context"></param>
        private static void ExecutePassBlur(PassData data, RasterGraphContext context)
        {
            var cmd = context.cmd;
            
            // 模糊偏移强度递增，并乘以缩放比例。 // Blur offset intensity increases, multiplied by scaling factor. // ブラーオフセット強度が増加し、スケーリングファクター。
            float offset = 
                (0.5f + data.BlurIteration * data.Settings.Blur.BlurSpread) * 3f / (int)data.Settings.Blur.ScaleFactor;

            // 设置模糊材质属性块，传入当前模糊材质和偏移强度。
            // Set blur material property block, pass in current blur material and offset intensity.
            // ブラーマテリアルプロパティブロックを設定し、現在のブラーマテリアルとオフセット強度を渡します。
            MaterialPropertyBlock mpb = data.Mpb;
            mpb.Clear();
            mpb.SetTexture(ShaderIds.MainTexId,data.BlurSource); // 传入当前模糊纹理。 // Pass in current blur texture. // 現在のブラーテクスチャを渡します。
            mpb.SetFloat(ShaderIds.BlurOffsetId, offset); // 设置模糊偏移强度。 // Set blur offset intensity. // ブラーオフセット強度を設定します。
            // 是否忽略背景色。 // Whether to ignore background color. // 背景色を無視するかどうか。
            SetKeyword(data.MaterialBlur, "_IGNORE_BG_COLOR", data.Settings.Blur.IgnoreBgColor);
            // 独立透明度场：开启第二渲染目标输出并绑定 RG 源。关键字须与 SetRenderAttachment 的目标数一致。 // Opacity field: enable the 2nd output and bind the RG source; keyword must match the attachment count. // 独立透明度場：第二出力 + RG 源。
            SetKeyword(data.MaterialBlur, OpacityFieldKeyword, data.BlurOpacityField);
            if (data.BlurOpacityField) mpb.SetTexture(ShaderIds.OpacityTex, data.BlurOpacitySource);

            // 绘制一个全屏三角形，使用模糊材质，并传入属性块。
            // Draw a full-screen triangle using blur material and pass in property block.
            // ブラー材質を使用して全画面三角形を描画し、プロ
            cmd.DrawProcedural(
                Matrix4x4.identity, data.MaterialBlur, 0,
                MeshTopology.Triangles, 3, 1, mpb);
        }

        /// <summary>
        /// 核心保持叠加 Pass。将核心保持图与最终模糊图叠加。
        /// Core-keep combine Pass. Overlays the core-keep image with the final blur image.
        /// コア保持合成Pass。コア保持画像と最終ブラー画像を合成します。
        /// </summary>
        /// <param name="data"></param>
        /// <param name="context"></param>
        private static void ExecutePassCombineCore(PassData data, RasterGraphContext context)
        {
            var cmd = context.cmd;

            MaterialPropertyBlock mpb = data.Mpb;
            mpb.Clear();
            mpb.SetTexture(ShaderIds.MainTexId, data.CombineMainTh);
            mpb.SetTexture(ShaderIds.SecondTex, data.CombineCoreTh);
            cmd.DrawProcedural(
                Matrix4x4.identity, data.CombineMaterial, 0,
                MeshTopology.Triangles, 3, 1, mpb);
        }

        /// <summary>
        /// 水体效果 Pass。将模糊后的流体纹理处理并绘制到当前相机的渲染目标上。
        /// Water effect Pass. Process blurred fluid texture and draw to current camera render target.
        /// 水エフェクトPass。ブラーされた流体テクスチャを処理し、現在のカメラのレンダーターゲットに描画。
        /// </summary>
        /// <param name="data"></param>
        /// <param name="context"></param>
        private static void ExecutePassEffect(PassData data, RasterGraphContext context)
        {
            var cmd = context.cmd;
            
            // 设置外描边材质属性块，传入绘制RT。
            // Set outline material property block, pass in draw RT.
            // アウライン材質プロパティブロックを設定し、描画RTを渡します。
            MaterialPropertyBlock mpb = data.Mpb;
            mpb.Clear();
            mpb.SetTexture(ShaderIds.MainTexId, data.BlurFinalTh); // 流体纹理。 //Fluid texture. //流体テクスチャ。
            mpb.SetTexture(ShaderIds.ObstructorTex, data.ObstructorTh); // 流体阻挡纹理。 //Fluid obstructor texture. //流体阻害テクスチャ。
            mpb.SetFloat(ShaderIds.Cutoff, data.Settings.Cutoff); // 裁剪阈值。 //Cutoff threshold. //カットオフ閾値。
            mpb.SetTexture(ShaderIds.BackgroundTex, data.SourceTh); // 背景纹理。用于扰动采样。 //Background texture. Used for distortion sampling. //背景テクスチャ。歪みサンプリングに使用。

            // 独立透明度场：切换关键字并绑定最终透明度图(RG)，shader 内 O=R/G 并入最终 alpha。 // Opacity field: toggle keyword and bind the final RG texture; shader O=R/G into final alpha. // 独立透明度場：キーワード切替 + RG 束縛。
            SetKeyword(data.MaterialEffect, OpacityFieldKeyword, data.EffectOpacityField);
            if (data.EffectOpacityField) mpb.SetTexture(ShaderIds.OpacityTex, data.EffectOpacityTh);

            // 液体受光。 // Liquid lighting. // 液体の受光。
            SetKeyword(data.MaterialEffect, "_LIGHT_ENABLE", data.LightEnable);
            if (data.LightEnable)
            {
                mpb.SetTexture(ShaderIds.LightModTex, data.LightModTh);
                mpb.SetTexture(ShaderIds.LightAddTex, data.LightAddTh);
            }

            // 流体遮挡纹理。 // Fluid occluder texture. // 流体オクルーダーテクスチャ。
            SetKeyword(data.MaterialEffect, "_OCCLUDER_ENABLE", data.IsHaveOccluder);
            if (data.IsHaveOccluder)
            {
                mpb.SetTexture(ShaderIds.OccluderTex, data.OccluderTh);
            }

            // 透明度调整参数。 // Opacity adjustment parameters. // 透明度調整パラメータ。
            SetKeyword(data.MaterialEffect, "_OPACITY_MULTIPLY", data.Settings.OpacityMode == EOpacityMode.Multiply);
            SetKeyword(data.MaterialEffect, "_OPACITY_REPLACE", data.Settings.OpacityMode == EOpacityMode.Replace);
            mpb.SetFloat(ShaderIds.OpacityValue, data.Settings.OpacityValue); // 透明度值。 // Opacity value. //透明度値。

            SetKeyword(data.MaterialEffect, "_EDGE_ENABLE", data.Settings.Edge.Enable);
            if (data.Settings.Edge.Enable)
            {
                float cutoff = data.Settings.Cutoff;
                float edgeRange = data.Settings.Edge.EdgeRange;
                float edgeIntensity = data.Settings.Edge.EdgeIntensity;
                
                // 计算边缘参数。 // Calculate edge parameters. // エッジパラメータを計算します。
                float edgeStart = cutoff;
                float edgeEnd = cutoff + edgeRange * (1 - cutoff);
                float edgeMixStart = Mathf.Lerp(edgeStart, edgeEnd, edgeIntensity * 0.999f);

                // _EdgeStart 已移除：shader 仅用 _EdgeMixStart/_EdgeEnd，不读 _EdgeStart（edgeStart 局部仍用于上面的 edgeMixStart 计算）。
                // _EdgeStart removed: the shader uses only _EdgeMixStart/_EdgeEnd, never _EdgeStart (the edgeStart local is still used for edgeMixStart above). // _EdgeStart は未使用のため削除。
                mpb.SetFloat(ShaderIds.EdgeEnd, edgeEnd); // 边缘结束位置。 // Edge end position. // エッジ終了位置。
                // 边缘混合开始位置。用于 smoothstep 计算。 // Edge mix start position. Used for smoothstep calculation. // エッジミックス開始位置。smoothstep計算に使用。
                mpb.SetFloat(ShaderIds.EdgeMixStart, edgeMixStart);
                mpb.SetColor(ShaderIds.EdgeColor, data.Settings.Edge.EdgeColor); // 边缘颜色。 // Edge color. // エッジカラー。

                bool lerpBlend = data.Settings.Edge.BlendType == Liquid2DRenderFeatureSettings.EdgeSettings.EdgeBlendType.Lerp;
                SetKeyword(data.MaterialEffect, "_EDGE_BLEND_SA_OMSA", !lerpBlend);
                SetKeyword(data.MaterialEffect, "_EDGE_BLEND_LERP", lerpBlend);
            }

            // 像素风格化。 // Pixel stylization. // ピクセルスタイリゼーション。
            SetKeyword(data.MaterialEffect, "_PIXEL_ENABLE", data.Settings.Pixel.Enable);
            // _PIXEL_BG 必须无条件设置：_materialEffect 是持久共享材质，若只在 Pixel.Enable 块内设置，关闭像素化后关键字会残留，
            // 导致 shader 持续走不透明合成路径而非「显示真实背景」。仅当像素化与背景像素化均开启时启用。
            // _PIXEL_BG must be set unconditionally: _materialEffect is a persistent shared material; setting it only inside the
            // Pixel.Enable block would leave the keyword stale-enabled after pixelation is turned off, making the shader take the
            // opaque composite path instead of showing the real background. Enable only when both pixelation and PixelBg are on.
            // _PIXEL_BG は無条件に設定（共有材質のキーワード残留を防ぐ）。ピクセル化と背景ピクセル化が両方有効な時のみ有効化。
            SetKeyword(data.MaterialEffect, "_PIXEL_BG", data.Settings.Pixel.Enable && data.Settings.Pixel.PixelBg);
            if (data.Settings.Pixel.Enable)
            {
                // 计算像素化尺寸。基于相机渲染目标尺寸（cameraTargetDescriptor），而非 Screen——后者在 RenderTexture 相机、
                // 分屏视口、URP Render Scale≠1 时与实际渲染目标不一致，会导致像素块大小/宽高比错乱（与模糊纹理 line 348-349 同口径）。
                // Calculate pixelation size from the camera render-target size (cameraTargetDescriptor), not Screen — Screen
                // diverges from the actual target for RenderTexture cameras, split-screen viewports, and URP Render Scale != 1,
                // giving mis-sized / non-square blocks. Mirrors the blur texture sizing at lines 348-349.
                // ピクセル化サイズは Screen ではなくカメラ描画ターゲット（cameraTargetDescriptor）から計算。
                var targetDesc = data.CameraData.cameraTargetDescriptor;
                float aspect = (float)targetDesc.width / targetDesc.height; // 渲染目标宽高比。 // Render-target aspect ratio. // 描画ターゲットのアスペクト比。
                int pixelWidthCount = targetDesc.width / data.Settings.Pixel.PixelSize; // 水平像素块数量。 // Number of horizontal pixel blocks. // 水平ピクセルブロックの数。
                Vector2 pixelSize = new Vector2(pixelWidthCount, pixelWidthCount / aspect); // 计算垂直像素块数量。 // Calculate number of vertical pixel blocks. // 垂直ピクセルブロックの数を計算します。
                mpb.SetVector(ShaderIds.PixelSize, pixelSize); // 传入像素化尺寸。 // Pass in pixelation size. // ピクセル化サイズを渡します。
            }

            // 水体扰动纹理和强度。 // Water distortion texture and intensity. // 水の歪みテクスチャと強度。
            bool distortEnable = data.Settings.Distort.Enable
                                 // 完全不透明时不进行扰动。 // No distortion when completely opaque. // 完全に不透明な場合は歪みを行いません。
                                 && !(data.Settings.OpacityMode == EOpacityMode.Replace && data.Settings.OpacityValue >= 1f);
            SetKeyword(data.MaterialEffect, "_DISTORT_ENABLE", distortEnable);
            if (distortEnable)
            {
                mpb.SetFloat(ShaderIds.Magnitude, data.Settings.Distort.Magnitude);
                mpb.SetFloat(ShaderIds.Frequency, data.Settings.Distort.Frequency);
                mpb.SetFloat(ShaderIds.Amplitude, data.Settings.Distort.Amplitude);
                mpb.SetVector(ShaderIds.DistortSpeed, data.Settings.Distort.DistortSpeed);
                mpb.SetVector(ShaderIds.DistortTimeFactors, data.Settings.Distort.DistortTimeFactors);
                mpb.SetFloat(ShaderIds.NoiseCoordOffset, data.Settings.Distort.NoiseCoordOffset);
            }
            
            // 绘制一个全屏三角形，使用外描边材质，并传入属性块。
            // Draw a full-screen triangle using the outline material and pass in the property block.
            // 全画面三角形をアウトラインマテリアルで描画し、プロパティブロックを渡します。
            cmd.DrawProcedural(Matrix4x4.identity, data.MaterialEffect, 0, MeshTopology.Triangles, 3, 1,
                mpb);
        }
        
        #region Grab as Bg Pass

        private const string ShaderPathGrabAsBg = "Custom/URP/2D/GrabAsBg";
        private Material _materialGrabAsBg;
        private Material MaterialGrabAsBg
        {
            get
            {
                if (!_materialGrabAsBg)
                {
                    _materialGrabAsBg = CoreUtils.CreateEngineMaterial(ShaderPathGrabAsBg);
                }
                return _materialGrabAsBg;
            }
        }

        /// <summary>
        /// 抓取源纹理作为背景 Pass。将源纹理拷贝到目标纹理，并将 alpha 设为 0。
        /// Grab source texture as background Pass. Copy source texture to target texture and set alpha to 0.
        /// ソーステクスチャを背景として取得するPass。ソーステクスチャをターゲットテクスチャにコピーし、アルファを0に設定。
        /// </summary>
        /// <param name="renderGraph"></param>
        /// <param name="source"></param>
        /// <param name="renderAttachment1"></param>
        /// <param name="renderAttachment2"></param>
        /// <param name="passNameSet"></param>
        private void PassGrabAsBg(
            RenderGraph renderGraph, TextureHandle source, TextureHandle renderAttachment1, TextureHandle renderAttachment2, string passNameSet  = "Grab As Bg")
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>(passNameSet, out var passData))
            {
                passData.GrabAsBgMaterial = MaterialGrabAsBg;
                passData.Mpb = _mpbGrabAsBg;
                passData.SourceTh = source;
                passData.GrabAsBgEdgeColor = _settings.Blur.BlurBgColor;
                passData.GrabAsBgEdgeColorIntensity = _settings.Blur.BlurBgColorIntensity;
            
                // 设置渲染目标纹理句柄和声明使用纹理句柄。
                builder.SetRenderAttachment(renderAttachment1, 0, AccessFlags.Write);
                builder.SetRenderAttachment(renderAttachment2, 1, AccessFlags.Write);
                builder.UseTexture(source, AccessFlags.Read);
            
                // 设置绘制方法。
                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    var cmd = context.cmd;
                    var material = data.GrabAsBgMaterial;
                    
                    // material.SetColor(ShaderIds.ColorId, data.grabAsBgEdgeColor);
                    // material.SetFloat(ShaderIds.ColorIntensityId, data.grabAsBgEdgeColorIntensity);
                    // Blitter.BlitTexture(cmd, sourceTh, Vector2.one, material, 0);
                    
                    MaterialPropertyBlock mpb = data.Mpb;
                    mpb.Clear();
                    mpb.SetTexture(ShaderIds.MainTexId, data.SourceTh);
                    mpb.SetColor(ShaderIds.ColorId, data.GrabAsBgEdgeColor);
                    mpb.SetFloat(ShaderIds.ColorIntensityId, data.GrabAsBgEdgeColorIntensity);
                    // 绘制一个全屏三角形，使用外描边材质，并传入属性块。
                    cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1,
                        mpb);
                });
            }
        }

        #endregion

        #region Layer

        /// <summary>
        /// 把某些渲染层上的物体画进阻挡或遮挡纹理。清屏由纹理描述的 clearBuffer 处理。
        /// Draw the objects on the given rendering layers into the obstructor or occluder texture. Clearing is handled by the texture desc's clearBuffer.
        /// 指定レンダリングレイヤーのオブジェクトを障害物・遮蔽物テクスチャへ描画。クリアはテクスチャ記述子の clearBuffer が処理。
        /// </summary>
        private static void PassLayerRenderers(RenderGraph renderGraph, string passName, TextureHandle target, FilteringSettings filtering,
            UniversalRenderingData renderingData, UniversalCameraData cameraData, UniversalLightData lightData)
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>(passName, out var passData))
            {
                builder.SetRenderAttachment(target, 0, AccessFlags.Write);

                var drawSettings = RenderingUtils.CreateDrawingSettings(_layerShaderTags, renderingData, cameraData, lightData, cameraData.defaultOpaqueSortFlags);
                passData.LayerRendererList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawSettings, filtering));
                builder.UseRendererList(passData.LayerRendererList);

                passData.HasLayerRendererList2D = !(cameraData.renderer is UniversalRenderer);
                if (passData.HasLayerRendererList2D)
                {
                    drawSettings = RenderingUtils.CreateDrawingSettings(_universal2DTag, renderingData, cameraData, lightData, cameraData.defaultOpaqueSortFlags);
                    var tagValues = new NativeArray<ShaderTagId>(1, Allocator.Temp) { [0] = ShaderTagId.none };
                    var stateBlocks = new NativeArray<RenderStateBlock>(1, Allocator.Temp) { [0] = _maxBlend };
                    passData.LayerRendererList2D = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawSettings, filtering)
                    {
                        tagValues = tagValues, stateBlocks = stateBlocks
                    });
                    builder.UseRendererList(passData.LayerRendererList2D);
                }

                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    context.cmd.DrawRendererList(data.LayerRendererList);
                    if (data.HasLayerRendererList2D) context.cmd.DrawRendererList(data.LayerRendererList2D);
                });
            }
        }

        private FilteringSettings _obstructorFilteringSettings;
        
        private FilteringSettings _occluderFilteringSettings;
        
        /// <summary>
        /// 设置阻挡层过滤设置。
        /// </summary>
        private void SetObstructorFilteringSettings()
        {
            _obstructorFilteringSettings = new FilteringSettings
            ( 
                RenderQueueRange.all,
                ~0,
                _settings.ObstructorRenderingLayerMask
            );
        }
        
        private void SetOccluderFilteringSettings()
        {
            _occluderFilteringSettings = new FilteringSettings 
            (
                RenderQueueRange.all,
                ~0,
                _settings.OccluderRenderingLayerMask
            );
        }

        #endregion
        
        #region Volume
        // 通过 Volume 设置，你可以在运行时动态修改流体效果的参数。
        // Through Volume settings, you can dynamically modify fluid effect parameters at runtime.
        // Volume設定により、ランタイムで流体エフェクトのパラメータを動的に変更できます。 
        
        /// <summary>
        /// 更新设置。
        /// 支持通过 Volume 系统重载当前 Renderer Feature 的配置。
        /// 如果没有 Volume 或 Volume 未启用，则使用默认设置。
        /// 
        /// Update settings.
        /// If there is no Volume or Volume is not enabled, use default settings.
        /// Support overriding current Renderer Feature configuration through Volume system.
        /// 
        /// 設定を更新。
        /// Volumeシステムを通じて現在のRenderer Featureの設定をオーバーライドすることをサポート。
        /// Volumeがないか、Volumeが有効でない場合は、デフォルト設定を使用。
        /// </summary>
        private void UpdateSettings()
        {
            if (!IsValidMat)
                return;

            // 整体合并：Volume 里有本 Feature 标签的启用条目就用它，否则用默认设置。标签取 Feature 当前的，运行时改名立即生效。
            // Whole-object merge: the Volume entry with this Feature's tag if there is an active one, else the default settings. The tag is the Feature's current one, so renaming at runtime applies at once.
            // 全体マージ：この Feature のタグの有効な項目が Volume にあればそれを、無ければ既定設定を使用。タグは Feature の現在値なので、実行時の改名もすぐ反映。
            Liquid2DVolume.ResolveSettings(_settings, _settingsDefault);

            // 渲染层掩码变化时重建过滤设置。比较渲染层掩码（renderingLayerMask），而非 GameObject 层掩码（layerMask，恒为 ~0 会每帧无谓重建）。
            // Rebuild filtering settings when the rendering-layer mask changes. Compare the rendering-layer mask, not the
            // GameObject layerMask (always ~0, which would rebuild every frame).
            // 渲染層マスク変化時に過滤設定を再構築（GameObject 層ではなく渲染層マスクで比較）。
            if (_obstructorFilteringSettings.renderingLayerMask != _settings.ObstructorRenderingLayerMask)
            {
                SetObstructorFilteringSettings();
            }
            if (_occluderFilteringSettings.renderingLayerMask != _settings.OccluderRenderingLayerMask)
            {
                SetOccluderFilteringSettings();
            }
        }

        #endregion

        #region Tools

        #region Clone Pass

        private const string ShaderPathClone = "Custom/URP/2D/Clone";
        private Material _materialClone;

        /// <summary>
        /// 克隆材质。直接将源纹理拷贝到目标纹理。
        /// Clone material. Directly copy source texture to target texture.
        /// クローンマテリアル。ソーステクスチャを直接ターゲットテクスチャにコピー。
        /// </summary>
        private Material MaterialClone
        {
            get
            {
                if (!_materialClone)
                {
                    _materialClone = CoreUtils.CreateEngineMaterial(ShaderPathClone);
                }
                return _materialClone;
            }
        }

        /// <summary>
        /// 复制 Pass。将源纹理拷贝到目标纹理。
        /// Copy Pass. Copy source texture to target texture.
        /// コピーPass。ソーステクスチャをターゲットテクスチャにコピー。
        /// </summary>
        /// <param name="renderGraph"></param>
        /// <param name="source"></param>
        /// <param name="renderAttachment"></param>
        /// <param name="passNameSet"></param>
        private void PassClone(RenderGraph renderGraph, TextureHandle source, TextureHandle renderAttachment, string passNameSet  = "liquid 2d Clone")
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>(passNameSet, out var passData))
            {
                passData.CloneMaterial = MaterialClone;
                passData.CloneSourceTh = source;
            
                // 设置渲染目标纹理句柄和声明使用纹理句柄。
                builder.SetRenderAttachment(renderAttachment, 0, AccessFlags.Write);
                builder.UseTexture(source, AccessFlags.Read);
            
                // 设置绘制方法。
                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    var cmd = context.cmd;
                    var material = data.CloneMaterial;
                    var sourceTh = data.CloneSourceTh;
                    
                    Blitter.BlitTexture(cmd, sourceTh, Vector2.one, material, 0);
                });
            }
        }

        #endregion
        
        /// <summary>
        /// 生成一个简单的四边形网格。用于全屏渲染。
        /// Generate a simple quad mesh. Used for full-screen rendering.
        /// シンプルな四辺形メッシュを生成します。全画面レンダリングに使用されます。
        /// </summary>
        /// <returns></returns>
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

        // Pass 名缓存。按 name 缓存完整 Pass 名，避免每帧字符串插值分配；nameTag 变化时清空。
        // Pass name cache. Caches full pass names by name to avoid per-frame string interpolation allocation; cleared when nameTag changes.
        // Pass名キャッシュ。nameをキーに完全なPass名をキャッシュし、毎フレームの文字列補間割り当てを回避。nameTag変更時にクリア。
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

        // 模糊迭代内层名（"Blur: i"）缓存，避免每帧为循环索引分配字符串。
        // Cache for blur iteration inner names ("Blur: i") to avoid per-frame string allocation for the loop index.
        // ブラー反復の内部名（"Blur: i"）キャッシュ。ループインデックスのための毎フレームの文字列割り当てを回避。
        private readonly List<string> _blurIndexNames = new List<string>();

        private string GetBlurIndexName(int i)
        {
            while (_blurIndexNames.Count <= i)
                _blurIndexNames.Add($"Blur: {_blurIndexNames.Count}");
            return _blurIndexNames[i];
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
                return instance;
            }

            instance = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            instances[source] = instance;
            return instance;
        }

        /// <summary>
        /// 仅在关键字状态变化时切换，避免每帧冗余的材质变体重算。
        /// ⚠ 关键字切换的是材质的「全局」状态（非逐 Pass）。_materialEffect / _materialBlur 是本 Pass 持有的实例，
        /// 单一相机/单一 Feature 下安全；但若多个相机或多个 Liquid2DFeature 以不同设置共享同一材质实例，关键字会互相串扰
        /// （后写覆盖先写）。每个 Feature 各自 new 一个 Pass（各自材质实例），通常不会共享；自定义复用材质时需注意。
        /// Toggle a shader keyword only when its state changes, avoiding redundant per-frame material variant recomputation.
        /// ⚠ Keywords are GLOBAL material state (not per-pass). _materialEffect / _materialBlur are this Pass's own instances —
        /// safe for a single camera/Feature, but if multiple cameras or Liquid2DFeatures with divergent settings shared one
        /// material instance, keywords would clobber each other (last write wins). Each Feature builds its own Pass (own material), so they normally aren't shared; beware when reusing materials.
        /// キーワードは材質のグローバル状態。複数カメラ/Feature が同一材質を共有すると相互干渉（後勝ち）。通常は各 Feature が自前の材質を持つ。
        /// </summary>
        private static void SetKeyword(Material material, string keyword, bool enable)
        {
            if (material.IsKeywordEnabled(keyword) == enable) return;
            if (enable) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        #endregion
    }

    /// <summary>
    /// 2D Renderer 下液体受光的前置 Pass：在 2D 渲染器画 sprite 之前，给 2D 光照全局纹理设默认值（0 号为白、其余为黑，
    /// 0 号 blend style 为纯调制、无遮罩）。场景里有 Light2D 时 2D 渲染器会覆盖这些值；没有时液体按"不受光"显示，与
    /// 无光照的 sprite 一致，且液体的光照 Pass 读这些全局纹理时一定有值。
    /// Pre-pass for liquid lighting under the 2D Renderer: before the 2D renderer draws sprites, give the 2D light globals
    /// defaults (index 0 white, others black; blend style 0 pure modulate, no mask). With Light2Ds in the scene the 2D
    /// renderer overwrites them; without, the liquid shows unlit like unlit sprites, and the liquid lighting pass always
    /// finds these globals set.
    /// 2D Renderer での液体受光の前置 Pass：sprite 描画前に 2D ライトのグローバルへ既定値を設定する。
    /// </summary>
    internal sealed class Liquid2DLightDefaultsPass : ScriptableRenderPass
    {
        // 名字须与 URP 2D 渲染器的 RendererLighting.k_ShapeLightTextureIDs 一致。 // Must match URP's RendererLighting.k_ShapeLightTextureIDs. // URP の名前と一致させる。
        internal static readonly int[] ShapeLightTextureIds =
        {
            Shader.PropertyToID("_ShapeLightTexture0"),
            Shader.PropertyToID("_ShapeLightTexture1"),
            Shader.PropertyToID("_ShapeLightTexture2"),
            Shader.PropertyToID("_ShapeLightTexture3"),
        };
        private static readonly int _blendFactors0 = Shader.PropertyToID("_ShapeLightBlendFactors0");
        private static readonly int _maskFilter0 = Shader.PropertyToID("_ShapeLightMaskFilter0");

        private class PassData { }

        public Liquid2DLightDefaultsPass()
        {
            // 2D 渲染器把 BeforeRenderingTransparents 及更早的 Pass 放在画所有 layer batch 之前。
            // The 2D renderer records passes at BeforeRenderingTransparents or earlier before all layer batches.
            // 2D レンダラーは BeforeRenderingTransparents 以前の Pass を全レイヤーバッチより前に記録する。
            renderPassEvent = RenderPassEvent.BeforeRendering;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            using (var builder = renderGraph.AddRasterRenderPass<PassData>("[Liquid 2D] Light Defaults", out _))
            {
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetGlobalTextureAfterPass(renderGraph.defaultResources.whiteTexture, ShapeLightTextureIds[0]);
                for (int i = 1; i < ShapeLightTextureIds.Length; i++)
                    builder.SetGlobalTextureAfterPass(renderGraph.defaultResources.blackTexture, ShapeLightTextureIds[i]);
                builder.SetRenderFunc((PassData _, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalVector(_blendFactors0, new Vector4(1f, 0f, 0f, 0f));
                    context.cmd.SetGlobalVector(_maskFilter0, Vector4.zero);
                });
            }
        }
    }
}
#endif