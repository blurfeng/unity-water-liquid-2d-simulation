// 拷贝当前相机渲染结果的颜色，alpha 置 0，可混入自定义背景色。用于背景拷贝和粒子的底图。
// Copy the color of the current camera rendering result with alpha set to 0; a custom background color can be mixed in. Used for the background copy and as the base for the particles.
// 現在のカメラのレンダリング結果の色をコピーします（アルファは 0、カスタム背景色を混ぜられます）。背景コピーと粒子の下地に使用します。
Shader "Custom/URP/2D/GrabAsBg"
{
    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }
        
        Pass
        {
            Name "GrabAsBg"
            
            Blend One Zero
            Cull Off
            ZWrite Off
            
            HLSLPROGRAM
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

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
            SAMPLER(sampler_linear_clamp_MainTex);

            half4 _Color;
            float _ColorIntensity;

            Varying Vert(Attribute IN)
            {
                Varying OUT;
                
                // 使用方法库函数生成全屏三角形顶点位置和UV坐标。
                // Use the utility library function to generate full-screen triangle vertex positions and UV coordinates.
                // ユーティリティライブラリ関数を使用して、フルスクリーントライアングルの頂点位置とUV座標を生成します。
                OUT.positionCS = GetFullScreenTriangleVertexPosition(IN.vertexID);
                OUT.uv = GetFullScreenTriangleTexCoord(IN.vertexID);
                
                return OUT;
            }
            
            half4 Frag(Varying IN) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D_X(_MainTex, sampler_linear_clamp_MainTex, IN.uv);

                // 只保留颜色，丢弃alpha。允许自定义背景颜色，否则使用当前相机纹理作为背景色。
                // Keep only the color and discard alpha. Allow custom background color, otherwise use current camera texture as background color.
                // 色のみを保持し、アルファを破棄します。カスタム背景色を許可します。そうしないと、現在のカメラテクスチャが背景色として使用されます。
                return half4(lerp(color.rgb, _Color.rgb, _ColorIntensity), 0);
            }
            
            ENDHLSL
        }
    }
}