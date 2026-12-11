Shader "Silent Suns/Instrument CRT"
{
    Properties
    {
        _GlassWear ("Glass wear atlas", 2D) = "black" {}
        _GlassTile ("Glass wear pattern", Float) = 0
        [MainTexture] _BaseMap ("Instrument feed", 2D) = "black" {}
        _LegendAtlas ("Instrument headers and instructions", 2D) = "black" {}
        _LegendRow ("Instrument index", Float) = -1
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
            #include "PanelGlassWear.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _BaseMap_TexelSize;
            TEXTURE2D(_LegendAtlas);
            SAMPLER(sampler_LegendAtlas);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _LegendRow, _GlassTile;
                half4 _BaseColor;
            CBUFFER_END
            float _InstrumentCRTStrength;
            float _InstrumentCRTMotion;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half grazing : TEXCOORD1; half3 reflection : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                float3 normal = TransformObjectToWorldNormal(v.normalOS);
                float3 view = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(v.positionOS.xyz));
                o.grazing = 1 - saturate(abs(dot(normal, view)));
                o.reflection = TubeReflection(normal, view, o.grazing);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float strength = clamp(_InstrumentCRTStrength, 0, 1.4);
                float2 glassUV = i.uv * 2 - 1;
                // Bend the phosphor field gently into the recess. Keep the physical glass boundary fixed.
                float2 uv = saturate(i.uv + .012 * strength * glassUV * (1 - glassUV * glassUV) * dot(glassUV, glassUV));
                float2 feedUV = uv;
                bool framed = _LegendRow >= 0;
                // Use the tube for the instrument itself. Only the operating hint uses the legend atlas.
                if (framed) feedUV = saturate((uv - float2(.024, .103)) / float2(.952, .87));
                bool legend = framed && uv.y < .103;
                half3 field = half3(.009, .015, .037);
                half3 feed = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, feedUV).rgb;
                if (legend)
                {
                    // Isolate the type from the printed rules and fill in the original atlas.
                    float atlasY = (8 - _LegendRow + lerp(.008, .415, saturate(uv.y / .103))) / 9;
                    half ink = SAMPLE_TEXTURE2D(_LegendAtlas, sampler_LegendAtlas, float2(uv.x, atlasY)).r;
                    feed = field + ink * half3(.74, .82, .85);
                }
                else if (framed)
                {
                    float background = saturate((feed.b - max(feed.r, feed.g)) * 4);
                    feed = lerp(feed, field, background * .94);
                    if (uv.x < .024 || uv.x > .976 || uv.y > .973) feed = field;
                }
                float2 tap = max(abs(_BaseMap_TexelSize.xy), fwidth(i.uv)) * .9;
                // Let bright strokes spill gently onto the phosphor beside them.
                half3 left = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(feedUV - float2(tap.x, 0))).rgb;
                half3 right = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(feedUV + float2(tap.x, 0))).rgb;
                half3 above = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(feedUV + float2(0, tap.y))).rgb;
                half3 glow = max((left + right + above) / 3 - feed, 0);
                // Bring saturated terminal blue down behind the live text and colored signals.
                half blue = saturate((feed.b - max(feed.r, feed.g)) * 3.0);
                half3 phosphor = lerp(feed, feed * half3(.9, .88, .51) + feed.b * half3(.045, .075, 0), blue);
                if (!legend) phosphor += .13 * glow * saturate(max(feed.r, feed.g) * 7 + .15);
                float rasterPhase = (i.uv.y + .004 * glassUV.x * glassUV.x * glassUV.y) * 128;
                float detail = 1 - smoothstep(.22, .78, fwidth(rasterPhase));
                float raster = (.5 + .5 * cos(rasterPhase * 6.2831853)) * detail;
                float2 edge = abs(glassUV);
                float rim = 1 - smoothstep(0, .085, 1 - max(edge.x, edge.y));
                float glass = (1 - .30 * smoothstep(.55, 1.30, length(edge))) * (1 - .56 * rim);
                // The top lip casts a slightly longer shadow over the glass.
                glass *= 1 - .16 * smoothstep(.86, 1, glassUV.y);
                float maskPhase = i.uv.x * 210;
                float mask = .5 + .5 * cos(maskPhase * 6.2831853);
                float grille = .075 * mask * (1 - smoothstep(.22, .78, fwidth(maskPhase)));
                float sweep = frac(i.uv.y - _Time.y * .12);
                float retrace = .055 * (1 - smoothstep(.01, .13, abs(sweep - .5))) * _InstrumentCRTMotion;
                // Fixed phosphor grain falls away once individual cells are too small to resolve.
                float2 cell = floor(i.uv * float2(310, 192));
                float grain = frac(52.9829189 * frac(dot(cell, float2(.06711056, .00583715)))) - .5;
                float faceLight = 1 + .16 * saturate(1 - dot(glassUV, glassUV));
                phosphor *= glass * faceLight * (1 - .39 * raster) * (1 - grille) * (1 - retrace) * (1 + .12 * grain * detail);
                half3 outputColor = max(0, lerp(feed, phosphor, strength));
                if (framed)
                {
                    // A rounded inner gasket seats the picture under the existing casing.
                    float2 inset = abs(i.uv - .5) - float2(.484, .480);
                    float gasket = length(max(inset, 0)) + min(max(inset.x, inset.y), 0) - .011;
                    float aa = max(fwidth(gasket), .0001);
                    float visible = 1 - smoothstep(-aa, aa, gasket);
                    outputColor = lerp(half3(.003, .006, .009), outputColor, visible);
                }
                outputColor = ApplyGlassWear(outputColor, i.uv, _GlassTile, i.grazing) + i.reflection;
                return half4(outputColor * BezelShadow(i.uv) * _BaseColor.rgb, 1);
            }
            ENDHLSL
        }
    }
}
