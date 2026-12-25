// 流体效果着色器，用于实现类似液体的视觉效果。
// Fluid effect shader for implementing liquid-like visual effects.
// 液体のような視覚効果を実現するための流体エフェクトシェーダー。
Shader "Custom/URP/2D/Liquid2DEffect"
{
    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }
        
        Pass
        {
            Name "Liquid2DEffect"
            
            // alpha 单独混合：不透明背景上的液体保持 alpha 为 1，输出到带 alpha 的 RenderTexture 时不会变透明。
            // Alpha blends separately so liquid over an opaque background keeps alpha 1 in a RenderTexture with alpha.
            // alpha は別ブレンド：不透明背景上の液体は alpha 1 のままで、alpha 付き RenderTexture でも透けない。
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            
            HLSLPROGRAM
            
            // ---- Keywords ------------------------------------- Start
            // 这些关键字均由 C# 在运行时通过 SetKeyword 切换（材质为运行时 new 创建，非序列化资源），
            // 因此必须用 multi_compile 保留全部变体，否则打包时 shader_feature 会剥离未被序列化材质引用的变体，
            // 导致运行时切换关键字失效（表现为打包后与编辑器不一致）。互斥的关键字合并为一组以压缩变体数。
            // These keywords are toggled at runtime from C# via SetKeyword (materials are runtime-created, not serialized
            // assets), so they must use multi_compile to keep all variants; shader_feature would strip variants not
            // referenced by a serialized material at build time, breaking runtime keyword switching (editor/build mismatch).
            // Mutually-exclusive keywords are grouped to reduce variant count.
            // これらのキーワードは C# から実行時に SetKeyword で切り替えられる（マテリアルは実行時に new 生成、非シリアライズ）ため、
            // multi_compile で全バリアントを保持する必要がある。shader_feature だとビルド時に剥離され不整合になる。排他キーワードはグループ化。

            // 开启遮挡纹理功能。 // Enable occluder texture feature. // 遮蔽テクスチャ機能を有効化。
            #pragma multi_compile_local _ _OCCLUDER_ENABLE

            // 透明度倍率：乘法 / 覆盖。 // Opacity multiplier: multiply / replace. // 透明度倍率：乗算 / 上書き。
            #pragma multi_compile_local _ _OPACITY_MULTIPLY _OPACITY_REPLACE

            // 独立透明度场（Gradient 透明度曲线）：开启时采样 RG 场，O=R/G 得覆盖度加权的逐区域透明度倍率，乘入最终 alpha。
            // Independent opacity field (Gradient opacity curve): when on, sample the RG field, O=R/G gives the coverage-weighted
            // per-region opacity multiplier folded into the final alpha. // 独立透明度場：ON で RG 場を採り O=R/G を最終 alpha に乗算。
            #pragma multi_compile_local _ _OPACITY_FIELD

            // 开启水体扰动。 // Enable water distortion. // 水体の歪みを有効化。
            #pragma multi_compile_local _ _DISTORT_ENABLE

            // 开启边缘颜色效果。 // Enable edge color effect. // エッジカラー効果を有効化。
            #pragma multi_compile_local _ _EDGE_ENABLE
            // 边缘颜色混合方式：SrcAlpha OneMinusSrcAlpha / lerp。 // Edge color blending: SrcAlpha OneMinusSrcAlpha / lerp. // エッジカラーのブレンド：SrcAlpha OneMinusSrcAlpha / lerp。
            #pragma multi_compile_local _ _EDGE_BLEND_SA_OMSA _EDGE_BLEND_LERP

            // 开启像素化水体效果。 // Enable pixelated water effect. // ピクセル化水体効果を有効化。
            #pragma multi_compile_local _ _PIXEL_ENABLE
            // 开启像素化背景。 // Enable pixelated background. // ピクセル化背景を有効化。
            #pragma multi_compile_local _ _PIXEL_BG
            // 液体受光：采样光照 Pass（本 Shader 的 Pass 1/2）画好的光照纹理，col.rgb = col.rgb × 调制 + 叠加。
            // Liquid lighting: sample the light textures drawn by the lighting passes (Pass 1/2 of this shader); col.rgb = col.rgb × modulate + additive.
            // 液体の受光：ライティングパス（本シェーダーの Pass 1/2）が描いたライトテクスチャを採り、col.rgb = col.rgb × 乗算 + 加算。
            #pragma multi_compile_local _ _LIGHT_ENABLE
            // ---- Keywords ------------------------------------- End

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "./ShaderLibrary/MathUtils.hlsl"

            #pragma vertex Vert
            #pragma fragment Frag

            struct  Attribute
            {
                uint vertexID : SV_VertexID;
            };

            struct Varying
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D_X(_MainTex);
            // https://docs.unity3d.com/Manual/SL-SamplerStates.html
            SAMPLER(sampler_linear_clamp_MainTex);
            
            TEXTURE2D_X(_ObstructorTex);
            SAMPLER(sampler_linear_clamp_ObstructorTex);

            // 独立透明度场（RG：R=Σ覆盖×O, G=Σ覆盖）。复用 _MainTex 的采样器。 // Independent opacity field (RG). Reuses the _MainTex sampler. // 独立透明度場(RG)。
            #if defined(_OPACITY_FIELD)
            TEXTURE2D_X(_OpacityTex);
            #endif
            
            // 背景纹理。当需要扰动或像素化背景时使用。将处理后的背景作为流体的背景。
            // 否则流体是透明的，可以看到真正的背景。
            // Background texture. Used when distortion or pixelated background is needed. Uses the processed background as the fluid's background.
            // Otherwise the fluid is transparent and you can see the real background.
            // 背景テクスチャ。歪みまたはピクセル化背景が必要な場合に使用。処理された背景を流体の背景として使用。
            // そうでなければ流体は透明で、実際の背景が見えます。
            #if defined(_DISTORT_ENABLE) || defined(_PIXEL_BG)
            TEXTURE2D_X(_BackgroundTex);
            SAMPLER(sampler_linear_clamp_BackgroundTex);
            #endif

            #if defined(_OCCLUDER_ENABLE)
            TEXTURE2D_X(_OccluderTex);
            SAMPLER(sampler_linear_clamp_OccluderTex);
            #endif

            // 光照纹理（调制 / 叠加）。复用 _MainTex 的采样器。 // Light textures (modulate / additive). Reuse the _MainTex sampler. // ライトテクスチャ（乗算／加算）。
            #if defined(_LIGHT_ENABLE)
            TEXTURE2D_X(_LiquidLightModTex);
            TEXTURE2D_X(_LiquidLightAddTex);
            #endif

            
CBUFFER_START(UnityPerMaterial)

            half _Cutoff; // 透明度裁剪阈值。 // Transparency cutoff threshold. // 透明度クリップ閾値。
            half _OpacityValue; // 透明度值，用法和模式相关。 // Opacity value, usage depends on mode. // 透明度値、使用方法はモードに依存。

            // 水体扰动相关参数。 // Water distortion related parameters. // 水体歪み関連パラメータ。
            #if defined(_DISTORT_ENABLE)
            // 计算扰动方式。 // Calculate distortion method. // 歪み計算方式。
            float _Magnitude; // 扰动采样缩放。 // Distortion sampling scale. // 歪みサンプリングスケール。
            float _Frequency; // 噪点频率。 // Noise frequency. // ノイズ周波数。
            float _Amplitude; // 扰动强度。 // Distortion intensity. // 歪み強度。
            float2 _DistortSpeed; // 扰动速度。 // Distortion speed. // 歪み速度。
            float4 _DistortTimeFactors; // 扰动时间系数。 // Distortion time factors. // 歪み時間係数。
            float _NoiseCoordOffset; // 噪点坐标偏移。 // Noise coordinate offset. // ノイズ座標オフセット。

            // 如果使用方式控制扰动效果，可以启用下面的代码。
            // If using texture to control distortion effects, you can enable the code below.
            // もしテクスチャを使用して歪み効果を制御する場合、以下のコードを有効にできます。
            // TEXTURE2D_X(_DistortTex);
            // 重复采样，防止边缘断裂。注意是 repeat 不是 clamp。 // Repeat sampling to prevent edge breaks. Note it's repeat not clamp. // エッジの破綻を防ぐためリピートサンプリング。clampではなくrepeatであることに注意。
            // SAMPLER(sampler_linear_repeat_DistortTex);
            // half _DistortIntensity; // 扰动强度。 // Distortion intensity. // 歪み強度。
            // half _AspectRatio; // 视口宽高比，用于修正UV坐标。 // Viewport aspect ratio for UV coordinate correction. // UV座標補正用のビューポートアスペクト比。
            #endif

            #if defined(_EDGE_ENABLE)
            // 注：_EdgeStart 已移除（着色器从未读取它，仅用 _EdgeMixStart/_EdgeEnd）。 // _EdgeStart removed (never read; only _EdgeMixStart/_EdgeEnd are used). // _EdgeStart 削除済み。
            half _EdgeEnd; // 边缘颜色结束位置。 // Edge color end position. // エッジカラー終了位置。
            half _EdgeMixStart; // 边缘颜色混合起始位置。 // Edge color blend start position. // エッジカラーブレンド開始位置。
            half4 _EdgeColor; // 边缘颜色。 // Edge color. // エッジカラー。
            #endif

            // 像素化相关参数。 // Pixelation related parameters. // ピクセル化関連パラメータ。
            #if defined(_PIXEL_ENABLE)
            float2 _PixelSize;
            #endif
            
CBUFFER_END
            
            Varying Vert(Attribute IN)
            {
                Varying OUT;
                
                // 使用方法库函数生成全屏三角形顶点位置和UV坐标。
                // Use utility library functions to generate full-screen triangle vertex positions and UV coordinates.
                // ユーティリティライブラリ関数を使用してフルスクリーン三角形の頂点位置とUV座標を生成。
                OUT.positionCS = GetFullScreenTriangleVertexPosition(IN.vertexID);
                OUT.uv = GetFullScreenTriangleTexCoord(IN.vertexID);
                
                return OUT;
            }
            
            half4 Frag(Varying IN) : SV_Target
            {
                float2 uvDefault = IN.uv;
                float2 uvProcess = IN.uv;

                // ---- 像素化处理 // Pixelation processing // ピクセル化処理 ---- //
                #if defined(_PIXEL_ENABLE)
                // 计算像素化后的UV坐标。 // Calculate pixelated UV coordinates. // ピクセル化後のUV座標を計算。
                uvProcess.xy = floor(uvProcess.xy * _PixelSize) / _PixelSize;
                // return half4(uvPixel,0,1);
                #endif
                
                half4 col = SAMPLE_TEXTURE2D_X(_MainTex, sampler_linear_clamp_MainTex, uvProcess);
                
                // ---- 透明度裁剪 // Transparency clipping // 透明度クリップ ---- //
                // 裁剪掉透明度低于阈值的像素，形成流体边缘效果。
                // Clip pixels with transparency below threshold to create fluid edge effects.
                // 閾値以下の透明度のピクセルをクリップして流体エッジ効果を作成。
                clip(col.a - _Cutoff);

                // ---- 边缘颜色-计算lerp值 // Edge color - calculate lerp value // エッジカラー - lerp値計算 ---- //
                #if defined(_EDGE_ENABLE)
                // 计算边缘颜色的混合值。使用透明度处理之前的透明度值才能分辨出边缘。
                // Calculate edge color blend value. Use transparency value before processing to distinguish edges.
                // エッジカラーのブレンド値を計算。処理前の透明度値を使用してエッジを識別。
                half edge = smoothstep(_EdgeMixStart, _EdgeEnd, col.a);
                #endif

                // ---- 透明度处理 // Transparency processing // 透明度処理 ---- //
                #if defined(_OPACITY_MULTIPLY)
                col.a = col.a * _OpacityValue; // 透明度乘以一个值，整体调节透明度。 // Multiply transparency by a value for overall transparency adjustment. // 透明度に値を乗算して全体的な透明度を調整。
                #elif defined(_OPACITY_REPLACE)
                col.a = _OpacityValue; // 直接覆盖透明度。 // Directly override transparency. // 透明度を直接上書き。
                #endif
                // 注意：如果不启用任何透明度模式，则保持原有透明度不变。
                // Note: If no transparency mode is enabled, keep original transparency unchanged.
                // 注意：透明度モードが有効でない場合、元の透明度を変更せず保持。

                // ---- 边缘颜色-应用边缘色 // Edge color - apply edge color // エッジカラー - エッジカラー適用 ---- //
                #if defined(_EDGE_ENABLE)
                
                #if defined(_EDGE_BLEND_SA_OMSA)
                // 计算边缘混合权重。 // Calculate edge blend weight. // エッジブレンド重みを計算。
                half edgeAlpha = _EdgeColor.a * (1 - edge);
                // 按 Alpha 混合公式叠加边缘色。
                // Overlay edge color according to Alpha blending formula.
                // アルファブレンド公式に従ってエッジカラーをオーバーレイ。
                col.rgb = col.rgb * (1 - edgeAlpha) + _EdgeColor.rgb * edgeAlpha;
                col.a   = col.a   * (1 - edgeAlpha) + _EdgeColor.a   * edgeAlpha;
                #elif defined(_EDGE_BLEND_LERP)
                // 使用lerp混合边缘色。 // Use lerp to blend edge color. // lerpを使用してエッジカラーをブレンド。
                col = lerp(col, _EdgeColor, (1 - edge));
                #endif

                #endif

                // ---- 液体受光 // Liquid lighting // 液体の受光 ---- //
                // 光照只作用在液体本色与边缘色上；之后的扭曲背景、阻挡物、遮挡物本来就是已受光的场景画面，不再乘。
                // Lighting applies only to the liquid's own color and edge color; the distorted background, obstructors and
                // occluders that follow are already-lit scene pixels and are not multiplied again.
                // ライティングは液体本色とエッジ色のみに適用。以降の歪み背景・阻害物・遮蔽物は受光済みのシーン画素なので再適用しない。
                #if defined(_LIGHT_ENABLE)
                half3 lightMod = SAMPLE_TEXTURE2D_X(_LiquidLightModTex, sampler_linear_clamp_MainTex, uvProcess).rgb;
                half3 lightAdd = SAMPLE_TEXTURE2D_X(_LiquidLightAddTex, sampler_linear_clamp_MainTex, uvProcess).rgb;
                col.rgb = col.rgb * lightMod + lightAdd;
                #endif

                // ---- 独立透明度场（Gradient 透明度曲线）// Independent opacity field (Gradient opacity curve) // 独立透明度場 ---- //
                // 采样 RG 场：O = R/G = Σ(覆盖×O)/Σ覆盖，即覆盖度加权的逐区域最终透明度倍率（与形状/Cutoff 解耦），乘入当前 alpha。
                // 与 OpacityMode 组合：Default→形状×O；Multiply→形状×OpacityValue×O；Replace→OpacityValue×O（此组合最可控，适合海浪）。
                // Sample the RG field: O = R/G = Σ(coverage×O)/Σcoverage — the coverage-weighted per-region final opacity multiplier
                // (decoupled from shape/Cutoff), folded into the current alpha. Combines with OpacityMode: Default→shape×O;
                // Multiply→shape×OpacityValue×O; Replace→OpacityValue×O (the most controllable combo, ideal for waves).
                #if defined(_OPACITY_FIELD)
                half4 opacField = SAMPLE_TEXTURE2D_X(_OpacityTex, sampler_linear_clamp_MainTex, uvProcess);
                half fieldO = opacField.r / max(1e-4, opacField.g);
                col.a *= saturate(fieldO);
                #endif

                // ---- 阻挡纹理处理 // Obstructor texture processing // 阻害テクスチャ処理 ---- //
                // 阻挡纹理完全阻挡流体颜色。一般是挡板、管道、瓶子的横截面等。
                // Obstructor texture completely blocks fluid color. Usually cross-sections of barriers, pipes, bottles, etc.
                // 阻害テクスチャは流体カラーを完全にブロック。通常はバリア、パイプ、ボトルの断面など。
                half4 colObstructorTex = SAMPLE_TEXTURE2D_X(_ObstructorTex, sampler_linear_clamp_ObstructorTex, uvDefault);
                // 阻挡物处留给场景里已画好（已受光）的阻挡物本身：最后把液体 alpha 乘上 liquidKeep（放在扭曲之后，扭曲会把 alpha 设为 1）。
                // 不再用阻挡纹理的颜色去盖：那张纹理没有 2D 光照，在受光场景里会比场景中的阻挡物亮。
                // Obstructor pixels are left to the obstructor already drawn (and lit) in the scene: the liquid alpha is multiplied
                // by liquidKeep at the end (after distortion, which sets alpha to 1). The obstructor texture's color is not used:
                // it has no 2D lighting, so in a lit scene it would be brighter than the obstructor in the scene.
                // 阻害物の画素はシーンに描画済み（受光済み）の阻害物に任せ、最後に液体 alpha に liquidKeep を掛ける（歪みが alpha を 1 にするため、その後）。
                // 阻害テクスチャの色は使わない：2D ライティングがないため、受光シーンではシーン内の阻害物より明るくなる。
                half liquidKeep = 1 - colObstructorTex.a;
                clip(liquidKeep - 0.001); // 完全被阻挡，不画。 // Fully obstructed: draw nothing. // 完全に阻害：描画しない。

                // Tips:
                // 我们只是裁剪掉了阻挡纹理的透明部分，阻挡纹理本身的颜色并没有参与混合。
                // 因为流体系统只专注于处理流体效果自身。
                // 关于遮挡流体的物体，比如一个玻璃瓶。你应当将玻璃瓶的横截面的 Rendering Layer 设置为阻挡层。
                // 但是正面盖在流体上的玻璃瓶部分的渲染，应当由用户自行处理。比如创建新的 Renderer Feature 来渲染玻璃瓶。
                // 这个玻璃瓶的 Renderer Feature 应当在流体 Renderer Feature 之后执行。

                // We only clipped the transparent parts of the obstructor texture, the obstructor texture's color itself doesn't participate in blending.
                // Because the fluid system only focuses on processing fluid effects themselves.
                // For objects that obstruct fluid, like a glass bottle, you should set the glass bottle's cross-section Rendering Layer to the obstructor layer.
                // But the rendering of the glass bottle parts that cover the fluid should be handled by the user. For example, create a new Renderer Feature to render the glass bottle.
                // This glass bottle Renderer Feature should execute after the fluid Renderer Feature.

                // 阻害テクスチャの透明部分のみクリップし、阻害テクスチャ自体の色はブレンドに参加しません。
                // 流体システムは流体エフェクト自体の処理にのみ集中するためです。
                // ガラス瓶のような流体を阻害するオブジェクトについては、ガラス瓶の断面のRendering Layerを阻害レイヤーに設定する必要があります。
                // しかし流体を覆うガラス瓶部分のレンダリングはユーザーが自分で処理する必要があります。例えば、ガラス瓶をレンダリングする新しいRenderer Featureを作成します。
                // このガラス瓶のRenderer Featureは流体Renderer Featureの後に実行される必要があります。
                
                // ---- 水体扰动背景 // Water distortion background // 水体歪み背景 ---- //
                #if defined(_DISTORT_ENABLE)

                // 像素化背景时，扰动使用像素化后的UV，否则使用默认UV。
                // When pixelating background, distortion uses pixelated UV, otherwise uses default UV.
                // 背景をピクセル化する場合、歪みはピクセル化されたUVを使用し、そうでなければデフォルトUVを使用。
                #if defined(_PIXEL_BG)
                float2 uvDistortGet = uvProcess;
                #else
                float2 uvDistortGet = uvDefault;
                #endif
                
                float time = _Time.y;
                float2 noisecoord1 = uvDistortGet * _Frequency * (_Magnitude);
                float2 noisecoord2 = uvDistortGet * _Frequency * (_Magnitude) + _NoiseCoordOffset;
                float2 motion1 = float2(time * _DistortTimeFactors.x, time * _DistortTimeFactors.y) * _DistortSpeed.x;
                float2 motion2 = float2(time * _DistortTimeFactors.z, time * _DistortTimeFactors.w) * _DistortSpeed.y;

                // - float2(0.5,0.5) 是为了让噪点图的值在 -0.5 到 0.5 之间波动，而不是 0 到 1 之间。
                // - float2(0.5,0.5) is to make noise values fluctuate between -0.5 to 0.5, not 0 to 1.
                // - float2(0.5,0.5) はノイズ値を0から1ではなく-0.5から0.5の間で変動させるため。
                float2 distort1 = float2(noise(noisecoord1 + motion1), noise(noisecoord2 + motion1)) - float2(0.5,0.5);
                float2 distort2 = float2(noise(noisecoord1 + motion2), noise(noisecoord2 + motion2)) - float2(0.5,0.5);
            
                // 计算最终采样偏移。 // Calculate final sampling offset. // 最終サンプリングオフセットを計算。
                float2 distort_sum = (distort1 + distort2) * _Amplitude;
                //return half4(distort_sum,0,1);
                float2 uvDistorted = saturate(uvDistortGet + distort_sum);
                
                // 采样背景纹理。 // Sample background texture. // 背景テクスチャをサンプリング。
				half4 colBg = SAMPLE_TEXTURE2D_X(_BackgroundTex, sampler_linear_clamp_BackgroundTex, uvDistorted);
                // 混合流体颜色和背景颜色。 // Blend fluid color and background color. // 流体カラーと背景カラーをブレンド。
                half4 distortBlendColor;
                distortBlendColor.rgb = col.rgb * col.a + colBg.rgb * (1 - col.a);
                // 正常混合是 col.a + colBg.a * (1 - col.a) 但是 colBg.a 是1，所以简化了。
                // Normal blending is col.a + colBg.a * (1 - col.a) but colBg.a is 1, so it's simplified.
                // 通常のブレンドはcol.a + colBg.a * (1 - col.a)ですが、colBg.aは1なので簡略化されました。
                distortBlendColor.a = 1.0; // 混合以后已经包含了背景色，不需要和原有背景混合了，直接不透明。 // After blending already contains background color, no need to blend with original background, directly opaque. // ブレンド後は既に背景色が含まれているため、元の背景とブレンドする必要はなく、直接不透明。
                col = distortBlendColor;
                
                // ---- 使用贴图控制扰动效果的方式 // Method using texture to control distortion effects // テクスチャを使用して歪み効果を制御する方法 ---- //
                // float2 distortUv = uvDefault;
                // distortUv.x *= _AspectRatio;
                //
                // float2 _DistortSpeed = float2(1,1);
                // float _DistortScale = 1;
                // _DistortIntensity = 0.01;
                // distortUv = distortUv * _DistortScale + _Time.y * _DistortSpeed;
                // half2 distort = SAMPLE_TEXTURE2D_X(_DistortTex, sampler_linear_repeat_DistortTex, distortUv) * 2 - 1;
                // float2 uvDistorted = saturate(uvDefault + distort * _DistortIntensity);
                // half4 bg = SAMPLE_TEXTURE2D_X(_BackgroundTex, sampler_linear_clamp_BackgroundTex, uvDistorted);
                // half4 finalCol = lerp(bg, col, col.a);
                
                #else

                // 开启像素化背景时，使用像素化后的UV采样背景，否则使用默认UV。
                // When pixelated background is enabled, use pixelated UV to sample background, otherwise use default UV.
                // ピクセル化背景が有効な場合、ピクセル化されたUVを使用して背景をサンプリング、そうでなければデフォルトUVを使用。
                #if defined(_PIXEL_BG)
                // 采样背景纹理。 // Sample background texture. // 背景テクスチャをサンプリング。
                half4 colBg = SAMPLE_TEXTURE2D_X(_BackgroundTex, sampler_linear_clamp_BackgroundTex, uvProcess);
                // 混合流体颜色和背景颜色。 // Blend fluid color and background color. // 流体カラーと背景カラーをブレンド。
                half4 pixelBlendColor;
                pixelBlendColor.rgb = col.rgb * col.a + colBg.rgb * (1 - col.a);
                // 正常混合是 col.a + colBg.a * (1 - col.a) 但是 colBg.a 是1，所以简化了。
                // 混合以后已经包含了背景色，不需要和原有背景混合了，直接不透明。 
                // Normal blending is col.a + colBg.a * (1 - col.a) but colBg.a is 1, so it's simplified.
                // After blending already contains background color, no need to blend with original background, directly opaque. 
                // 通常のブレンドはcol.a + colBg.a * (1 - col.a)ですが、colBg.aは1なので簡略化されました。
                // ブレンド後は既に背景色が含まれているため、元の背景とブレンドする必要はなく、直接不透明。
                pixelBlendColor.a = 1.0;
                col = pixelBlendColor;
                #else
                // 直接返回流体颜色。此时水体是透明的，可以看到真正的背景。
                // Directly return fluid color. At this time the water is transparent and you can see the real background.
                // 流体カラーを直接返します。この時水体は透明で、実際の背景が見えます。
                #endif
                
                #endif

                // ---- 遮挡纹理处理 // Occluder texture processing // 遮蔽テクスチャ処理 ---- //
                #if defined(_OCCLUDER_ENABLE)
                // 与阻挡物相同：按遮挡物的 alpha 让出液体，露出场景里已受光的遮挡物。
                // Same as obstructors: give way by the occluder's alpha so the lit occluder in the scene shows through.
                // 阻害物と同様：遮蔽物の alpha 分だけ液体を譲り、シーン内の受光済み遮蔽物を見せる。
                half4 colOccluderTex = SAMPLE_TEXTURE2D_X(_OccluderTex, sampler_linear_clamp_OccluderTex, uvDefault);
                liquidKeep *= 1 - colOccluderTex.a;
                #endif
                col.a *= liquidKeep;

                return col;
            }
            ENDHLSL
        }

        // 光照 Pass 1：2D Renderer。读 2D 渲染器最后一批 layer batch 留下的全局光照纹理（_ShapeLightTexture0～3），
        // 按 blend style 的系数拆成调制（Target0）与叠加（Target1），公式同 URP 的 CombinedShapeLightShared。
        // Lighting Pass 1: 2D Renderer. Reads the global light textures (_ShapeLightTexture0-3) left by the 2D renderer's last
        // layer batch and splits them by blend-style factors into modulate (Target0) and additive (Target1), same formula as
        // URP's CombinedShapeLightShared.
        // ライティング Pass 1：2D Renderer。最後のレイヤーバッチが残したグローバルライトテクスチャを乗算（Target0）と加算（Target1）に分ける。
        Pass
        {
            Name "Liquid2DLight2D"

            Blend Off
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #pragma vertex Vert
            #pragma fragment Frag

            TEXTURE2D(_ShapeLightTexture0); SAMPLER(sampler_ShapeLightTexture0);
            TEXTURE2D(_ShapeLightTexture1); SAMPLER(sampler_ShapeLightTexture1);
            TEXTURE2D(_ShapeLightTexture2); SAMPLER(sampler_ShapeLightTexture2);
            TEXTURE2D(_ShapeLightTexture3); SAMPLER(sampler_ShapeLightTexture3);
            half2 _ShapeLightBlendFactors0, _ShapeLightBlendFactors1, _ShapeLightBlendFactors2, _ShapeLightBlendFactors3;
            half4 _ShapeLightMaskFilter0, _ShapeLightMaskFilter1, _ShapeLightMaskFilter2, _ShapeLightMaskFilter3;
            half4 _ShapeLightInvertedFilter0, _ShapeLightInvertedFilter1, _ShapeLightInvertedFilter2, _ShapeLightInvertedFilter3;
            half _HDREmulationScale;

            struct Varying
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            struct LightOutput
            {
                half4 modulate : SV_Target0;
                half4 additive : SV_Target1;
            };

            Varying Vert(uint vertexID : SV_VertexID)
            {
                Varying OUT;
                OUT.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                OUT.uv = GetFullScreenTriangleTexCoord(vertexID);
                return OUT;
            }

            // 液体没有遮罩贴图，按遮罩为 1 处理（Sprite-Lit 的 _MaskTex 默认是白色）。
            // The liquid has no mask texture; treat the mask as 1 (Sprite-Lit's _MaskTex defaults to white).
            // 液体にマスクは無いので 1 として扱う（Sprite-Lit の _MaskTex 既定は白）。
            half3 ApplyMask(half3 light, half4 maskFilter, half4 invertedFilter)
            {
                return any(maskFilter) ? light * dot(1 - invertedFilter, maskFilter) : light;
            }

            LightOutput Frag(Varying IN)
            {
                half3 l0 = ApplyMask(SAMPLE_TEXTURE2D(_ShapeLightTexture0, sampler_ShapeLightTexture0, IN.uv).rgb, _ShapeLightMaskFilter0, _ShapeLightInvertedFilter0);
                half3 l1 = ApplyMask(SAMPLE_TEXTURE2D(_ShapeLightTexture1, sampler_ShapeLightTexture1, IN.uv).rgb, _ShapeLightMaskFilter1, _ShapeLightInvertedFilter1);
                half3 l2 = ApplyMask(SAMPLE_TEXTURE2D(_ShapeLightTexture2, sampler_ShapeLightTexture2, IN.uv).rgb, _ShapeLightMaskFilter2, _ShapeLightInvertedFilter2);
                half3 l3 = ApplyMask(SAMPLE_TEXTURE2D(_ShapeLightTexture3, sampler_ShapeLightTexture3, IN.uv).rgb, _ShapeLightMaskFilter3, _ShapeLightInvertedFilter3);

                LightOutput OUT;
                OUT.modulate = half4(_HDREmulationScale * (l0 * _ShapeLightBlendFactors0.x + l1 * _ShapeLightBlendFactors1.x
                                   + l2 * _ShapeLightBlendFactors2.x + l3 * _ShapeLightBlendFactors3.x), 1);
                OUT.additive = half4(_HDREmulationScale * (l0 * _ShapeLightBlendFactors0.y + l1 * _ShapeLightBlendFactors1.y
                                   + l2 * _ShapeLightBlendFactors2.y + l3 * _ShapeLightBlendFactors3.y), 1);
                return OUT;
            }
            ENDHLSL
        }

        // 光照 Pass 2：Universal Renderer（3D 光源）。液体当作 z=0 平面、法线朝向相机，算主光源与附加光源的漫反射，
        // 加上环境光（_LiquidAmbient，由 C# 从 RenderSettings.ambientProbe 求出）。只输出调制，叠加由 C# 绑定黑图。
        // Lighting Pass 2: Universal Renderer (3D lights). Treats the liquid as the z=0 plane with a camera-facing normal;
        // diffuse from the main and additional lights plus ambient (_LiquidAmbient, evaluated in C# from
        // RenderSettings.ambientProbe). Outputs modulate only; C# binds black for additive.
        // ライティング Pass 2：Universal Renderer（3D ライト）。液体を z=0 平面・カメラ向き法線として拡散光＋環境光を計算。
        Pass
        {
            Name "Liquid2DLight3D"

            Blend Off
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            // URP 每帧设置的全局光源关键字。URP 17 的 Forward+ 叫 _CLUSTER_LIGHT_LOOP，URP 14 叫 _FORWARD_PLUS。
            // Global light keywords set by URP each frame. Forward+ is _CLUSTER_LIGHT_LOOP in URP 17 and _FORWARD_PLUS in URP 14.
            // URP が毎フレーム設定するグローバルライトキーワード。Forward+ は URP 17 で _CLUSTER_LIGHT_LOOP、URP 14 で _FORWARD_PLUS。
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #if UNITY_VERSION >= 600000
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #else
            #pragma multi_compile _ _FORWARD_PLUS
            #endif

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #pragma vertex Vert
            #pragma fragment Frag

            half3 _LiquidAmbient;
            // 本帧可见附加光源数（URP 的 additionalLightsCount，由 C# 传入），Forward 下遍历用。 // Visible additional lights this frame (URP's additionalLightsCount, set from C#), looped over in Forward. // 今フレームの可視追加ライト数（C# から）。
            float _LiquidAdditionalLightsCount;

            struct Varying
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varying Vert(uint vertexID : SV_VertexID)
            {
                Varying OUT;
                OUT.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                OUT.uv = GetFullScreenTriangleTexCoord(vertexID);
                return OUT;
            }

            half3 Diffuse(Light light, float3 normalWS)
            {
                return light.color * (light.distanceAttenuation * saturate(dot(normalWS, light.direction)));
            }

            half4 Frag(Varying IN) : SV_Target
            {
                // 相机射线与 z=0 平面（粒子绘制平面）求交，得到该像素的液体世界坐标。
                // Intersect the camera ray with the z=0 plane (where particles are drawn) to get the liquid's world position.
                // カメラ光線と z=0 平面（粒子の描画平面）の交点から液体のワールド座標を得る。
                float3 p0 = ComputeWorldSpacePosition(IN.uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 p1 = ComputeWorldSpacePosition(IN.uv, UNITY_RAW_FAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 positionWS = lerp(p0, p1, p0.z / (p0.z - p1.z));
                // 平面法线朝向相机所在的一侧。 // Plane normal facing the camera's side. // カメラ側を向く平面法線。
                float3 normalWS = float3(0, 0, _WorldSpaceCameraPos.z < 0 ? -1 : 1);

                half3 light = _LiquidAmbient + Diffuse(GetMainLight(), normalWS);

                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                #if defined(_CLUSTER_LIGHT_LOOP) || defined(_FORWARD_PLUS)
                // LIGHT_LOOP_BEGIN 在 Forward+ 下要用名为 inputData 的变量取簇。 // LIGHT_LOOP_BEGIN needs a variable named inputData under Forward+. // Forward+ では inputData が必要。
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = IN.uv;

                // Forward+ 把方向光放在附加光源列表开头，不进簇。 // Forward+ keeps directional lights at the head of the list, outside the clusters. // Forward+ の平行光はクラスタ外。
                [loop] for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                {
                    light += Diffuse(GetAdditionalLight(dirIndex, positionWS), normalWS);
                }

                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    light += Diffuse(GetAdditionalLight(lightIndex, positionWS), normalWS);
                LIGHT_LOOP_END
                #else
                // Forward 下 GetAdditionalLightsCount／GetAdditionalLight 取逐物体的光源列表（unity_LightData），全屏 Pass 没有物体，拿到 0；
                // 改为遍历本帧全部可见附加光源。全局 _AdditionalLightsCount.x 是逐物体上限，不是可见数，数量由 C# 传入。
                // In Forward, GetAdditionalLightsCount / GetAdditionalLight read the per-object light list (unity_LightData), which is 0
                // for a full-screen pass with no object; loop over all visible additional lights of the frame instead. The global
                // _AdditionalLightsCount.x is the per-object limit, not the visible count, so the count comes from C#.
                // Forward では逐オブジェクトのライトリスト（unity_LightData）を読むため全画面パスでは 0 になる。フレームの可視追加ライトを全て巡回する。
                uint lightCount = min((uint)_LiquidAdditionalLightsCount, (uint)MAX_VISIBLE_LIGHTS);
                [loop] for (uint lightIndex = 0; lightIndex < lightCount; lightIndex++)
                {
                    light += Diffuse(GetAdditionalPerObjectLight(lightIndex, positionWS), normalWS);
                }
                #endif
                #endif

                return half4(light, 1);
            }
            ENDHLSL
        }
    }
}