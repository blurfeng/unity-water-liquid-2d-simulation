// 流体粒子着色器，用于将所有流体粒子通过 GPU Instancing 一次性渲染到纹理上。
// Liquid particle shader, used to render all liquid particles to a texture at once through GPU Instancing.
// 流体粒子シェーダー。GPUインスタンシングを使用して、すべての流体粒子を一度にテクスチャにレンダリングします。
Shader "Custom/URP/2D/Liquid2DParticle"
{
    // 默认值是整张贴图：拿这个 Shader 画别的东西、没有设这几项时也画得出来。
    // The defaults mean the whole texture, so anything else drawn with this shader without setting these still shows.
    // 既定値はテクスチャ全体。これらを設定せずにこのシェーダーで別の物を描いても表示される。
    Properties
    {
        [HideInInspector] _SpriteUV("", Vector) = (0, 0, 1, 1)
        [HideInInspector] _SpriteUVClamp("", Vector) = (-1000000, -1000000, 1000000, 1000000)
        [HideInInspector] _SpriteQuad("", Vector) = (0, 0, 1, 1)
    }

    // 两个 SubShader 共用的代码；各 Pass 用 #pragma fragment 选择片元入口（Frag / FragOverBlend）。
    // Code shared by both SubShaders; each Pass picks its fragment entry (Frag / FragOverBlend) via #pragma fragment.
    // 両 SubShader 共通のコード。各 Pass は #pragma fragment でフラグメント入口（Frag / FragOverBlend）を選ぶ。
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    UNITY_INSTANCING_BUFFER_START(UnityPerMaterial)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
        // 逐实例最终透明度倍率 O（0..1）。仅 _OPACITY_FIELD 开启时由 C# 逐粒子填充；否则未使用。
        // Per-instance final opacity multiplier O (0..1). Filled per particle by C# only when _OPACITY_FIELD; unused otherwise.
        UNITY_DEFINE_INSTANCED_PROP(float, _Opacity)
    UNITY_INSTANCING_BUFFER_END(UnityPerMaterial)

    struct Attribute
    {
        float4 positionOS : POSITION;
        float2 uv : TEXCOORD0;

        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Varying
    {
        float2 uv : TEXCOORD0;
        float4 positionCS : SV_POSITION;

        UNITY_VERTEX_INPUT_INSTANCE_ID
        UNITY_VERTEX_OUTPUT_STEREO
    };

    TEXTURE2D(_MainTex);
    SAMPLER(sampler_MainTex);

    // 图片在贴图里的范围，由 Liquid2DParticleRenderSettings.BindSprite 设置。 // The sprite's area in the texture, set by Liquid2DParticleRenderSettings.BindSprite. // テクスチャ内でのスプライトの範囲（Liquid2DParticleRenderSettings.BindSprite が設定）。
    float4 _SpriteUV;      // xy = 左下角，zw = 宽高。 // xy = lower left corner, zw = size. // xy = 左下、zw = 幅と高さ。
    float4 _SpriteUVClamp; // 采样范围：xy = 最小，zw = 最大。 // Sampling limits: xy = min, zw = max. // サンプリング範囲：xy = 最小、zw = 最大。
    float4 _SpriteQuad;    // 要画的那块在整张图片里的范围（0..1），xy = 左下角，zw = 宽高。 // The part of the whole sprite to draw (0..1), xy = lower left corner, zw = size. // スプライト全体のうち描く範囲（0..1）。

    half4 SampleSprite(float2 uv)
    {
        return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, clamp(uv, _SpriteUVClamp.xy, _SpriteUVClamp.zw));
    }

    Varying Vert(Attribute IN)
    {
        Varying OUT = (Varying)0;

        UNITY_SETUP_INSTANCE_ID(IN);
        UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

        OUT.uv = _SpriteUV.xy + IN.uv * _SpriteUV.zw;
        OUT.positionCS = TransformObjectToHClip(float3(_SpriteQuad.xy + IN.uv * _SpriteQuad.zw - 0.5, IN.positionOS.z)); // 四边形是 [-0.5,0.5]。 // The quad spans [-0.5,0.5]. // 四角形は [-0.5,0.5]。
        return OUT;
    }

    // 采样出 RT0 颜色（tex×color），并取出逐实例透明度倍率 O（供 RT1 使用）。
    // Sample the RT0 color (tex×color) and fetch the per-instance opacity multiplier O (for RT1).
    half4 SampleParticle(Varying IN, out half opacityMul)
    {
        UNITY_SETUP_INSTANCE_ID(IN);
        float4 color = UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _Color);
        opacityMul = (half)UNITY_ACCESS_INSTANCED_PROP(UnityPerMaterial, _Opacity);
        half4 texCol = SampleSprite(IN.uv);
        return texCol * color;
    }

    #if defined(_OPACITY_FIELD)
    struct FragOut
    {
        half4 color : SV_Target0; // RGB=颜色, A=覆盖度。 // RGB=color, A=coverage.
        half2 op    : SV_Target1; // R=覆盖×O, G=覆盖。 // R=coverage×O, G=coverage.
    };
    FragOut Frag(Varying IN)
    {
        half o;
        half4 col = SampleParticle(IN, o);
        FragOut OUT;
        OUT.color = col;
        half cov = col.a;
        OUT.op = half2(cov * o, cov);
        return OUT;
    }

    // 备用 SubShader 用：RT1 与 RT0 同为 SrcAlpha 混合，输出 (O, 1, 0, 覆盖)，混合后 R/G 仍是 O 的加权平均（越靠前权重越大）。
    // For the fallback SubShader: RT1 shares RT0's SrcAlpha blend; output (O, 1, 0, coverage) so after blending R/G is still a
    // weighted average of O (front-most weighted). // 予備 SubShader 用：RT1 も SrcAlpha ブレンド、R/G は O の加重平均。
    struct FragOutOverBlend
    {
        half4 color : SV_Target0;
        half4 op    : SV_Target1;
    };
    FragOutOverBlend FragOverBlend(Varying IN)
    {
        half o;
        half4 col = SampleParticle(IN, o);
        FragOutOverBlend OUT;
        OUT.color = col;
        OUT.op = half4(o, 1, 0, col.a);
        return OUT;
    }
    #else
    half4 Frag(Varying IN) : SV_Target
    {
        half o;
        return SampleParticle(IN, o);
    }

    half4 FragOverBlend(Varying IN) : SV_Target
    {
        return Frag(IN);
    }
    #endif
    ENDHLSL

    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Liquid2DParticle"

            // alpha 使用 One OneMinusSrcAlpha 能使粒子在更远就开始融合。虽然 alpha 可能会超过1，但视觉上没问题。
            // 并且防止 SrcAlpha OneMinusSrcAlpha 混合方式在 alpha 过低时反而 alpha 降低。
            // 关于配置的 sprite: 如果你想使粒子在更远时黏连，可以使用更大的甚至超出尺寸范围的圆形扩散图形。

            // Use "One OneMinusSrcAlpha" blending mode to make particles start to merge from a farther distance. Although alpha may exceed 1, it looks fine visually.
            // It also prevents the issue where "SrcAlpha OneMinusSrcAlpha" blending mode reduces alpha when it's too low.
            // Regarding the sprite configuration: If you want particles to stick together from a farther distance, you can use a larger circular diffusion graphic, even exceeding the size range.

            // 「One OneMinusSrcAlpha」ブレンドモードを使用すると、粒子がより遠くから融合し始めます。アルファが1を超えることがありますが、視覚的には問題ありません。
            // また、「SrcAlpha OneMinusSrcAlpha」のブレンドモードがアルファが低すぎるとアルファを減少させる問題を防ぎます。
            // スプライトの設定について：粒子がより遠くから結合するようにしたい場合は、サイズ範囲を超える大きな円形の拡散グラフィックを使用できます。

            // RT0：颜色(RGB) + 覆盖度(A)，与原先一致。RT1（仅 _OPACITY_FIELD 开启时绑定）：独立透明度场，
            // 加性累加 R=Σ(覆盖×O)、G=Σ覆盖，合成阶段 O=R/G 得到覆盖度加权的最终透明度倍率（与形状解耦）。
            // RT1 用加性混合 One One，故不依赖目标自身的 src-alpha，单通道对累加无影响；RT1 每帧须清零（由 Pass 端保证）。
            // RT0: color(RGB) + coverage(A), unchanged. RT1 (bound only when _OPACITY_FIELD): the independent opacity field,
            // additively accumulating R=Σ(coverage×O), G=Σcoverage; the composite computes O=R/G (coverage-weighted final opacity,
            // decoupled from shape). RT1 uses additive One One (no dependence on its own dst src-alpha); Pass clears RT1 each frame.
            Blend 0 SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Blend 1 One One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            // 独立透明度场开关（由 C# 运行时按「是否有非恒1透明度曲线的粒子」切换；随之绑定第二渲染目标）。
            // Independent opacity field toggle (switched at runtime by C# based on whether any drawn particle has a non-constant-1
            // opacity curve; the second render target is bound together with it). // 独立透明度場スイッチ（C# が実行時に切替）。
            #pragma multi_compile_local _ _OPACITY_FIELD
            ENDHLSL
        }
    }

    // 备用 SubShader：不支持「逐渲染目标不同混合」的平台（WebGL、部分 GLES3.0/3.1 设备）会整体拒绝上面的 SubShader，
    // 此时 Unity 自动改用这里。所有渲染目标同一混合；透明度场改用 FragOverBlend 的编码，合成端 R/G 不变。
    // Fallback SubShader: platforms without per-render-target blend (WebGL, some GLES3.0/3.1 devices) reject the SubShader
    // above entirely, and Unity picks this one instead. One blend for all targets; the opacity field uses FragOverBlend's
    // encoding, so the composite's R/G is unchanged.
    // 予備 SubShader：レンダーターゲット別ブレンド非対応の環境（WebGL、一部の GLES3.0/3.1 端末）では上の SubShader が拒否され、
    // Unity が自動でこちらを使う。全ターゲット同一ブレンド、透明度場は FragOverBlend の符号化。
    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Liquid2DParticle"

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragOverBlend
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile_local _ _OPACITY_FIELD
            ENDHLSL
        }
    }
}
