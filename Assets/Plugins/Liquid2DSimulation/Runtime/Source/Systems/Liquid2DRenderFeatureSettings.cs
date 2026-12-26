using System;
using Fs.Liquid2D.Localization;
using UnityEngine;
// 单源版本别名：
//   U6  → 引擎内置 RenderingLayerMask struct（URP16+/2023.1+，自带遮罩下拉）。
//   2022 → 本仓库兼容垫片 Fs.Liquid2D.RenderingLayerMask（隐式 ↔ uint；配套 RenderingLayerMaskDrawer
//          从 URP Global Settings 读渲染层名画勾选下拉）。两者都可直接当 uint 喂给 FilteringSettings.renderingLayerMask。
#if UNITY_6000_0_OR_NEWER
using LayerMaskType = UnityEngine.RenderingLayerMask;
#else
using LayerMaskType = Fs.Liquid2D.RenderingLayerMask;
#endif

namespace Fs.Liquid2D
{
    public enum EScaleFactor
    {
        X1 = 1,
        X2 = 2,
        X4 = 4,
        X8 = 8
    }
    
    /// <summary>
    /// 透明度计算模式。 // Opacity calculation mode. // 透明度計算モード。
    /// </summary>
    public enum EOpacityMode
    {
        /// <summary>
        /// 默认模式，不会影响透明度。 // Default mode, does not affect opacity. // デフォルトモード、透明度に影響しません。
        /// </summary>
        Default,
        
        /// <summary>
        /// 透明度值作为倍率和原有透明度相乘。 // Opacity value is multiplied as a multiplier with the original opacity. // 透明度値は倍率として元の透明度と乗算されます。
        /// </summary>
        Multiply,
        
        /// <summary>
        /// 透明度值直接替代原有透明度。 // Opacity value directly replaces the original opacity. // 透明度値は元の透明度を直接置き換えます。
        /// </summary>
        Replace
    }
    
    /// <summary>
    /// 2D流体 Renderer Feature 设置。 // 2D fluid Renderer Feature settings. // 2D流体レンダラー機能の設定。
    /// </summary>
    [Serializable]
    public class Liquid2DRenderFeatureSettings
    {
        /// <summary>
        /// 模糊设置。 // Blur settings. // ブラー設定。
        /// </summary>
        [Serializable]
        public class BlurSettings
        {
            [Range(0, 16), LocalizationTooltip(
                  "迭代次数，越大越模糊。", 
                 "Number of iterations, the larger the more blurred.", 
                 "反復回数、値が大きいほどぼやけます。")]
            public int Iterations = 7;
        
            [Range(0.01f, 3f), LocalizationTooltip(
                  "每次迭代的模糊扩散度，越大越模糊。",
                 "Blur spread per iteration, larger values create more blur.",
                 "各反復でのブラー拡散度、値が大きいほどぼやけます。")]
            public float BlurSpread = 0.8f;
        
            [Range(0, 1), LocalizationTooltip(
                  "核心保持强度，越大流体核心部分越清晰。迭代次数增加时，建议适当调大此值以保持流体核心清晰。",
                 "Core retention intensity, higher values keep the fluid core clearer. When increasing iterations, adjust this value to maintain fluid core clarity.",
                 "コア保持強度、値が大きいほど流体のコア部分がより鮮明になります。反復回数を増やす場合、流体コアの明瞭さを保つためにこの値を適度に調整してください。")]
            public float CoreKeepIntensity = 0.4f;

            [LocalizationTooltip(
                 "渲染缩放比例，越大性能越好，但边界越不清晰。",
                 "Render scale factor, higher values improve performance but reduce edge clarity.",
                 "レンダースケール係数、値が大きいほどパフォーマンスが向上しますが、エッジの鮮明度が低下します。")]
            public EScaleFactor ScaleFactor = EScaleFactor.X4;

            [LocalizationTooltip(
                 "是否忽略背景色。启用后，背景色将不参与模糊计算，模糊时仅使用流体颜色(但实际上任然会受到一些影响)。补充说明：模糊算法实际上是对每个像素点和边缘颜色进行混合，所以流体粒子颜色会受到背景色影响，越靠近边缘越明显。",
                 "Whether to ignore background color. When enabled, background color will not participate in blur calculation, only fluid color is used during blur (but will still be affected to some extent). Note: The blur algorithm actually blends each pixel point with edge colors, so fluid particle color will be affected by background color, especially near edges.",
                 "背景色を無視するかどうか。有効にすると、背景色はブラー計算に参加せず、ブラー時には流体色のみが使用されます（ただし、実際にはある程度影響を受けます）。補足：ブラーアルゴリズムは実際に各ピクセル点とエッジ色をブレンドするため、流体パーティクルの色は背景色の影響を受け、エッジに近づくほど顕著になります。")]
            public bool IgnoreBgColor;
            
            [SerializeField, ColorUsage(true, true), LocalizationTooltip(
                  "流体模糊背景色。作为模糊时底图的颜色，最终影响整体水体的边缘色（默认为当前相机场景纹理颜色）。",
                 "Fluid blur background color. Used as the base color during blurring, ultimately affects the overall water body edge color (defaults to current camera scene texture color).",
                 "流体ブラー背景色。ブラー時のベース色として使用され、最終的に水体全体のエッジ色に影響します（デフォルトは現在のカメラシーンテクスチャ色）。")]
            public Color BlurBgColor = Color.clear;
        
            [Range(0f, 1f), LocalizationTooltip(
                  "流体模糊背景色强度。0时不使用背景色（默认为当前相机场景纹理颜色），1为完全显示背景色。",
                 "Fluid blur background color intensity. 0 means no background color (defaults to current camera scene texture color), 1 means fully display background color.",
                 "流体ブラー背景色の強度。0の場合は背景色を使用しません（デフォルトは現在のカメラシーンテクスチャ色）、1の場合は背景色を完全に表示します。")]
            public float BlurBgColorIntensity;

            /// <summary>逐字段拷贝（写入既有实例，无分配）。新增字段时只需在此补一行。 // Field-by-field copy into the existing instance (no alloc). // 既存インスタンスへ逐次コピー。</summary>
            public void CopyFrom(BlurSettings src)
            {
                Iterations = src.Iterations;
                BlurSpread = src.BlurSpread;
                CoreKeepIntensity = src.CoreKeepIntensity;
                ScaleFactor = src.ScaleFactor;
                IgnoreBgColor = src.IgnoreBgColor;
                BlurBgColor = src.BlurBgColor;
                BlurBgColorIntensity = src.BlurBgColorIntensity;
            }
        }

        /// <summary>
        /// 扭曲设置。 // Distortion settings. // 歪み設定。
        /// </summary>
        [Serializable]
        public class DistortSettings
        {
            [LocalizationTooltip(
                 "是否启用流体扭曲效果。",
                 "Whether to enable fluid distortion effect.",
                 "流体歪み効果を有効にするかどうか。")]
            public bool Enable = true;
            
            [Range(0.0001f, 1f), LocalizationTooltip(
                  "扰动采样缩放。值越大，扰动越频繁。",
                 "Disturbance sampling scale. Larger values result in more frequent disturbances.",
                 "外乱サンプリングスケール。値が大きいほど外乱が頻繁になります。")]
            public float Magnitude = 0.1f;
            
            [Range(1f, 500f), LocalizationTooltip(
                  "扰动频率。值越大，扰动越密集。",
                 "Disturbance frequency. Larger values result in denser disturbances.",
                 "外乱周波数。値が大きいほど外乱が密集します。")]
            public float Frequency = 380f;
            
            [Range(0.0001f, 0.1f), LocalizationTooltip(
                  "扰动振幅。值越大，扰动越明显。",
                 "Disturbance amplitude. Larger values make disturbances more noticeable.",
                 "外乱振幅。値が大きいほど外乱が顕著になります。")]
            public float Amplitude = 0.008f;
            
            [LocalizationTooltip(
                 "扰动速度。X控制水平扰动速度，Y控制垂直扰动速度。",
                 "Disturbance speed. X controls horizontal disturbance speed, Y controls vertical disturbance speed.",
                 "外乱速度。Xが水平外乱速度を制御し、Yが垂直外乱速度を制御します。")]
            public Vector2 DistortSpeed = new Vector2(0.1f, 1f);
            
            [LocalizationTooltip(
                 "扰动时间系数。用于控制不同噪点的运动速度和方向。",
                 "Disturbance time factors. Used to control the movement speed and direction of different noise points.",
                 "外乱時間係数。異なるノイズ点の移動速度と方向を制御するために使用されます。")]
            public Vector4 DistortTimeFactors = new  Vector4(0.3f, -0.4f, 0.1f, 0.5f);
            
            [LocalizationTooltip(
                 "噪点坐标偏移。用于避免噪点纹理的重复性。",
                 "Noise coordinate offset. Used to avoid repetition in noise textures.",
                 "ノイズ座標オフセット。ノイズテクスチャの繰り返しを避けるために使用されます。")]
            public float NoiseCoordOffset = 4f;

            /// <summary>逐字段拷贝（写入既有实例，无分配）。新增字段时只需在此补一行。 // Field-by-field copy into the existing instance (no alloc). // 既存インスタンスへ逐次コピー。</summary>
            public void CopyFrom(DistortSettings src)
            {
                Enable = src.Enable;
                Magnitude = src.Magnitude;
                Frequency = src.Frequency;
                Amplitude = src.Amplitude;
                DistortSpeed = src.DistortSpeed;
                DistortTimeFactors = src.DistortTimeFactors;
                NoiseCoordOffset = src.NoiseCoordOffset;
            }
        }

        /// <summary>
        /// 边缘设置。 // Edge settings. // エッジ設定。
        /// </summary>
        [Serializable]
        public class EdgeSettings
        {
            public enum EdgeBlendType
            {
                /// <summary>
                /// 颜色混合。
                /// 边缘颜色是流体颜色和边缘颜色的混合，混合比例由边缘强度决定。能更好的和水体融合。
                /// Color Blending.
                /// The edge color is a blend of the fluid color and the edge color, with the blend ratio determined by the edge intensity. It blends better with the water body.
                /// 色のブレンド。
                /// エッジカラーは流体カラーとエッジカラーのブレンドであり、ブレンド比率はエッジ強度によって決まります。水体とよりよく融合します。
                /// </summary>
                BlendSrcAlphaOneMinusSrcAlpha,
                
                /// <summary>
                /// 线性插值混合。
                /// 边缘颜色是流体颜色和边缘颜色的线性插值，插值比例由边缘强度决定。可以实现边缘透明化，和水体有明显区别的效果。
                /// Linear Interpolation Blending.
                /// The edge color is a linear interpolation of the fluid color and the edge color, with the interpolation ratio determined by the edge intensity. This can achieve edge transparency and a distinct effect from the water body.
                /// 線形補間ブレンド。
                /// エッジカラーは流体カラーとエッジカラーの線形補間であり、補間比率はエッジ強度によって決まります。エッジの透明度を実現し、水体とは明確に異なる効果を得ることができます。
                /// </summary>
                Lerp,
            }
            
            public bool Enable;
            
            [Range(0f, 1f), LocalizationTooltip(
                  "液体边缘范围，越大边缘越宽。",
                 "Liquid edge range, larger values create wider edges.",
                 "液体エッジ範囲、値が大きいほどエッジが幅広くなります。")]
            public float EdgeRange = 0.6f;
        
            [Range(0f, 1f), LocalizationTooltip(
                  "液体边缘强度。越大边缘越明显。",
                 "Liquid edge intensity. Larger values make edges more prominent.",
                 "液体エッジ強度。値が大きいほどエッジが目立ちます。")]
            public float EdgeIntensity = 0.1f;
            
            [ColorUsage(true, true), LocalizationTooltip(
                  "液体边缘颜色。",
                 "Liquid edge color.",
                 "液体エッジカラー。")]
            public Color EdgeColor = new Color(1f, 1f, 1f, 0.8f);
            
            [LocalizationTooltip(
                 "液体边缘混合类型。",
                 "Liquid edge blend type.",
                 "液体エッジブレンドタイプ。")]
            public EdgeBlendType BlendType = EdgeBlendType.BlendSrcAlphaOneMinusSrcAlpha;

            /// <summary>逐字段拷贝（写入既有实例，无分配）。新增字段时只需在此补一行。 // Field-by-field copy into the existing instance (no alloc). // 既存インスタンスへ逐次コピー。</summary>
            public void CopyFrom(EdgeSettings src)
            {
                Enable = src.Enable;
                EdgeRange = src.EdgeRange;
                EdgeIntensity = src.EdgeIntensity;
                EdgeColor = src.EdgeColor;
                BlendType = src.BlendType;
            }
        }
        
        /// <summary>
        /// 像素化设置。 // Pixelation settings. // ピクセル化設定。
        /// </summary>
        [Serializable]
        public class PixelSettings
        {
            public bool Enable;
            
            [Range(1, 32), LocalizationTooltip(
                  "像素化尺寸，值越大像素化效果越明显。",
                 "Pixelation size, larger values create more pronounced pixelation effects.",
                 "ピクセル化サイズ、値が大きいほどピクセル化効果が顕著になります。")]
            public int PixelSize = 6;

            [LocalizationTooltip(
                 "是否使用像素化背景色。开启后，在流体透明的情况下，背景色会被像素化。",
                 "Whether to use pixelated background color. When enabled, background color will be pixelated when fluid is transparent.",
                 "ピクセル化背景色を使用するかどうか。有効にすると、流体が透明な場合に背景色がピクセル化されます。")]
            public bool PixelBg = true;

            /// <summary>逐字段拷贝（写入既有实例，无分配）。新增字段时只需在此补一行。 // Field-by-field copy into the existing instance (no alloc). // 既存インスタンスへ逐次コピー。</summary>
            public void CopyFrom(PixelSettings src)
            {
                Enable = src.Enable;
                PixelSize = src.PixelSize;
                PixelBg = src.PixelBg;
            }
        }

        [Serializable]
        public class LightingSettings
        {
            [LocalizationTooltip(
                 "是否让液体受场景光照影响。2D Renderer 下受 Light2D 影响（Unity 6，取最上层 sorting layer 的光照；2022.3 不支持）；Universal Renderer 下受 3D 光源影响（主光源、附加光源的漫反射加环境光）。关闭时液体不受光，与以前相同。",
                 "Whether the liquid is affected by scene lighting. Under the 2D Renderer it is lit by Light2D (Unity 6, using the topmost sorting layer's lighting; not supported on 2022.3); under the Universal Renderer it is lit by 3D lights (diffuse from the main and additional lights plus ambient). When off, the liquid is unlit as before.",
                 "液体をシーンのライティングの影響を受けるようにするかどうか。2D Renderer では Light2D の影響を受けます（Unity 6、最上位の Sorting Layer のライティングを使用。2022.3 は非対応）。Universal Renderer では 3D ライト（メイン・追加ライトの拡散光＋環境光）の影響を受けます。オフの場合は従来通り受光しません。")]
            public bool Enable;

            public void CopyFrom(LightingSettings src)
            {
                Enable = src.Enable;
            }
        }
        
        [LocalizationTooltip(
             "2D流体 Renderer Feature 名称标签，用于区分不同的 Renderer Feature 配置对应的流体粒子。如果你要使用 Volume 来控制流体效果，请确保名称标签唯一且和 Volume Profile 中的标签一致。",
             "2D fluid Renderer Feature name tag, used to distinguish fluid particles corresponding to different Renderer Feature configurations. If you want to use Volume to control fluid effects, please ensure that the name tag is unique and consistent with the tag in the Volume Profile.",
             "2D流体レンダラーフィーチャーの名前タグ。異なるレンダラーフィーチャー構成に対応する流体パーティクルを区別するために使用されます。ボリュームを使用して流体効果を制御する場合は、名前タグが一意であり、ボリュームプロファイルのタグと一致していることを確認してください。")]
        public string NameTag = "Liquid2D";
        
        [LocalizationTooltip(
             "液体阻挡层遮罩。指定哪些层的物体会阻挡液体效果。一般是挡板或容器等，他们会完全阻挡液体及时自身是透明的。相当于阻挡物的横截面。在 Volume 条目里设为 Nothing 时沿用 Feature 的遮罩。",
             "Liquid obstructor layer mask. Specifies which layers of objects will block liquid effects. Usually barriers or containers that completely block liquid even if they are transparent. Equivalent to the cross-section of obstructor. In a Volume entry, Nothing means the Feature's mask is used.",
             "液体障害物レイヤーマスク。どのレイヤーのオブジェクトが液体効果をブロックするかを指定します。通常は障壁やコンテナなどで、自身が透明であっても液体を完全にブロックします。障害物の断面に相当します。Volume の項目で Nothing の場合は Feature のマスクを使用します。")]
        public LayerMaskType ObstructorRenderingLayerMask;

        [LocalizationTooltip(
             "液体遮挡层遮罩。指定哪些层的物体会遮挡液体效果，但不会阻挡流体流动。一般是地形、墙壁、玻璃瓶的正面等。在 Volume 条目里设为 Nothing 时沿用 Feature 的遮罩。",
             "Liquid occlusion layer mask. Specifies which layers of objects will occlude liquid effects but will not block fluid flow. Usually terrain, walls, the front of glass bottles, etc. In a Volume entry, Nothing means the Feature's mask is used.",
             "液体遮蔽レイヤーマスク。どのレイヤーのオブジェクトが液体効果を遮蔽するかを指定しますが、流体の流れをブロックしません。通常は地形、壁、ガラス瓶の前面などです。Volume の項目で Nothing の場合は Feature のマスクを使用します。"
             )]
        public LayerMaskType OccluderRenderingLayerMask;
        
        // Tips: 这里的遮挡物只会简单的渲染覆盖在流体上方，不会对背后的画面进行扭曲等效果处理。
        // 如果你希望实现更复杂的遮挡效果，应当实现自定义的 Renderer Feature 并添加到 URP 的 Renderer 的流体渲染之后。
        // Tips: The obstructor here will only be simply rendered over the fluid and will not apply distortion effects to the background.
        // If you want to achieve more complex occlusion effects, you should implement a custom Renderer Feature and add it after the fluid rendering in URP's Renderer.
        // ヒント：ここでの障害物は流体の上に単純にレンダリングされ、背景に歪み効果を適用しません。
        // より複雑な遮蔽効果を実現したい場合は、カスタムレンダラーフィーチャーを実装し、URPのレンダラーの流体レンダリングの後に追加する必要があります。
        
        [Range(0f, 1f), LocalizationTooltip(
              "流体透明边缘的裁剪阈值，越大边缘越锐利，水体范围膨胀越少。",
             "Clipping threshold for fluid transparent edges, larger values create sharper edges and less water body expansion.",
             "流体透明エッジのクリッピング閾値、値が大きいほどエッジが鋭く、水体の膨張が少なくなります。")]
        public float Cutoff = 0.45f;
        
        [LocalizationTooltip(
             "透明度计算模式。",
             "Opacity calculation mode.",
             "透明度計算モード。")]
        public EOpacityMode OpacityMode = EOpacityMode.Default;
        
        [Range(0f, 1f), LocalizationTooltip(
              "透明度值，根据模式作用到最终的流体颜色。",
             "Opacity value, applied to the final fluid color according to the mode.",
             "透明度値、モードに従って最終的な流体色に適用されます。")]
        public float OpacityValue = 1f;

        [LocalizationTooltip(
             "流体模糊设置。过强的模糊会让流体粒子尺寸变小，建议适当调整流体粒子尺寸或材质边缘不透明度以获得更好的效果。",
             "Fluid blur settings. Excessive blur can make fluid particles appear smaller, it is recommended to adjust fluid particle size or material edge opacity for better results.",
             "流体ブラー設定。過度なブラーは流体パーティクルのサイズを小さく見せる可能性があるため、より良い結果を得るために流体パーティクルのサイズやマテリアルのエッジ不透明度を調整することをお勧めします。")]
        public BlurSettings Blur = new BlurSettings();
        
        [LocalizationTooltip(
             "流体扭曲设置。可以让流体后面的画面产生扭曲效果。",
             "Fluid distortion settings. Can create distortion effects for the scene behind the fluid.",
             "流体歪み設定。流体の後ろのシーンに歪み効果を作成できます。")]
        public DistortSettings Distort = new DistortSettings();
        
        [LocalizationTooltip(
             "流体边缘设置。模拟流体边缘的高光效果，近似菲涅尔反射。",
             "Fluid edge settings. Simulates highlight effects on fluid edges, approximating Fresnel reflection.",
             "流体エッジ設定。流体エッジのハイライト効果をシミュレートし、フレネル反射を近似します。")]
        public EdgeSettings Edge = new EdgeSettings();
        
        [LocalizationTooltip(
             "流体像素化设置。用于生成像素化风格效果。",
             "Fluid pixelation settings. Used to generate pixelated style effects.",
             "流体ピクセル化設定。ピクセル化スタイル効果を生成するために使用されます。")]
        public PixelSettings Pixel = new PixelSettings();

        [LocalizationTooltip(
             "流体光照设置。让液体本色与边缘色受场景光照影响。",
             "Fluid lighting settings. Lets the liquid's own color and edge color be affected by scene lighting.",
             "流体ライティング設定。液体本色とエッジ色をシーンのライティングの影響を受けるようにします。")]
        public LightingSettings Lighting = new LightingSettings();

        // 扭曲是否生效：透明度模式为 Replace 且值为 1（不透明）时不做，看不到背景。 // Whether distortion takes effect: skipped when Opacity Mode is Replace with value 1 (opaque), as no background shows through. // 歪みが有効か：Opacity Mode が Replace で値が 1（不透明）のときは背景が見えないため行わない。
        internal bool IsDistortActive => Distort.Enable && !(OpacityMode == EOpacityMode.Replace && OpacityValue >= 1f);

        // 合成要不要采样背景：只有扭曲和像素化背景用得到，用得到才拷贝背景。 // Whether the composite samples the background: only distortion and the pixelated background do, and only then is it copied. // 合成が背景をサンプリングするか：歪みと背景ピクセル化のみ。必要なときだけ背景をコピーする。
        internal bool NeedsBackground => IsDistortActive || Pixel.Enable && Pixel.PixelBg;

        // 透明度 = 原透明度 × x + y。三种模式写成同一个式子，Shader 不用为它们分变体。 // Opacity = original × x + y. One formula for the three modes, so the shader needs no variants for them. // 透明度 = 元の値 × x + y。3 つのモードを 1 つの式で表し、シェーダーバリアントを不要にする。
        internal Vector4 OpacityScaleOffset => OpacityMode switch
        {
            EOpacityMode.Multiply => new Vector4(OpacityValue, 0f),
            EOpacityMode.Replace => new Vector4(0f, OpacityValue),
            _ => new Vector4(1f, 0f),
        };

        /// <summary>
        /// 把 src 的所有字段逐一拷贝到本实例（写入既有的嵌套子对象，不分配新对象）。
        /// 这是 Liquid2DVolume.ResolveSettings 每帧合并 Volume/默认设置的唯一入口——新增配置字段时只需在对应
        /// CopyFrom 补一行，避免在 Pass 里逐字段三元合并时遗漏（曾导致 Distort.Magnitude 被静默丢弃）。
        /// Copy every field of src into this instance (writing into the existing nested sub-objects, no allocation).
        /// Single source of truth for the per-frame Volume/default merge in Liquid2DVolume.ResolveSettings; adding a config
        /// field only needs a line here, preventing the kind of omission that silently dropped Distort.Magnitude.
        /// src の全フィールドを本インスタンスへ逐次コピー（既存のネスト子オブジェクトに書込み、無確保）。
        /// </summary>
        public void CopyFrom(Liquid2DRenderFeatureSettings src)
        {
            NameTag = src.NameTag;
            ObstructorRenderingLayerMask = src.ObstructorRenderingLayerMask;
            OccluderRenderingLayerMask = src.OccluderRenderingLayerMask;
            Cutoff = src.Cutoff;
            OpacityMode = src.OpacityMode;
            OpacityValue = src.OpacityValue;
            Blur.CopyFrom(src.Blur);
            Distort.CopyFrom(src.Distort);
            Edge.CopyFrom(src.Edge);
            Pixel.CopyFrom(src.Pixel);
            Lighting.CopyFrom(src.Lighting);
        }

        public Liquid2DRenderFeatureSettings Clone()
        {
            // 先序列化再反序列化，得到一个全新的对象。
            // First serialize and then deserialize to get a completely new object.
            // 最初にシリアル化し、次に逆シリアル化して、完全に新しいオブジェクトを取得します。
            return JsonUtility.FromJson<Liquid2DRenderFeatureSettings>(JsonUtility.ToJson(this)); 
        }
    }
}