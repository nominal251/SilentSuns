Shader "Silent Suns/Instrument CRT"
{
    Properties
    {
        [MainTexture] _BaseMap ("Instrument feed", 2D) = "black" {}
        [MainColor] _BaseColor ("Screen power", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _BaseMap_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END
            float _InstrumentCRTStrength;
            float _InstrumentCRTMotion;
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 feed = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float strength = clamp(_InstrumentCRTStrength, 0, 1.4);
                float2 tap = max(abs(_BaseMap_TexelSize.xy), fwidth(i.uv)) * .9;
                // Let bright strokes spill gently onto the phosphor beside them.
                half3 left = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(i.uv - float2(tap.x, 0))).rgb;
                half3 right = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(i.uv + float2(tap.x, 0))).rgb;
                half3 above = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(i.uv + float2(0, tap.y))).rgb;
                half3 glow = max((left + right + above) / 3 - feed, 0);
                // Bring saturated terminal blue down behind the live text and colored signals.
                half blue = saturate((feed.b - max(feed.r, feed.g)) * 3.0);
                half3 phosphor = lerp(feed, feed * half3(.9, .88, .51) + feed.b * half3(.045, .075, 0), blue);
                phosphor += .23 * glow;
                float2 glassUV = i.uv * 2 - 1;
                float rasterPhase = (i.uv.y + .004 * glassUV.x * glassUV.x * glassUV.y) * 128;
                float detail = 1 - smoothstep(.22, .78, fwidth(rasterPhase));
                float raster = .5 + .5 * cos(rasterPhase * 6.2831853) * detail;
                float2 edge = abs(glassUV);
                float glass = 1 - .23 * smoothstep(.50, 1.32, length(edge));
                float maskPhase = i.uv.x * 210;
                float mask = .5 + .5 * cos(maskPhase * 6.2831853);
                float grille = .075 * mask * (1 - smoothstep(.22, .78, fwidth(maskPhase)));
                float sweep = frac(i.uv.y - _Time.y * .12);
                float retrace = .055 * (1 - smoothstep(.01, .13, abs(sweep - .5))) * _InstrumentCRTMotion;
                // Fixed phosphor grain falls away once individual cells are too small to resolve.
                float2 cell = floor(i.uv * float2(310, 192));
                float grain = frac(52.9829189 * frac(dot(cell, float2(.06711056, .00583715)))) - .5;
                float faceLight = 1 + .16 * saturate(1 - dot(glassUV, glassUV));
                phosphor *= glass * faceLight * (1 - .34 * raster) * (1 - grille) * (1 - retrace) * (1 + .12 * grain * detail);
                return half4(max(0, lerp(feed, phosphor, strength)) * _BaseColor.rgb, 1);
            }
            ENDHLSL
        }
    }
}
