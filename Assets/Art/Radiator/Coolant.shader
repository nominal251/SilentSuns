Shader "Silent Suns/Coolant"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            struct Vertex { float3 pos : POSITION; float3 normal : NORMAL; };
            struct Varyings { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; };
            Varyings Vert(Vertex v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(p);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.view = GetWorldSpaceViewDir(p);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 eye = normalize(i.view);
                float edge = 1 - saturate(dot(n,eye));
                float3 r = TransformWorldToViewDir(reflect(-eye,n));
                float2 uv = GetNormalizedScreenSpaceUV(i.pos);
                float2 shift = TransformWorldToViewDir(n).xy;
                // Bend the metal and red gasket beneath each bead. The rim catches the CRT.
                half3 col = SampleSceneColor(saturate(uv - shift * .012 / max(.7,i.pos.w)));
                col = col * half3(.60,.93,1.08) + half3(.008,.058,.079);
                col += half3(.12,.39,.48) * pow(edge,1.6);
                float strip = (1-smoothstep(.05,.21,abs(r.y-.54))) * saturate(1-r.x*r.x*1.7);
                float spec = pow(saturate(dot(r,normalize(float3(-.52,.68,-.55)))),22);
                float lower = pow(saturate(dot(r,normalize(float3(.22,-.83,-.48)))),7);
                col += strip*half3(.28,.46,.60) + spec*1.58 + lower*half3(.17,.53,.62);
                return half4(col,saturate(.69 + spec + edge*.34 + lower*.4));
            }
            ENDHLSL
        }
    }
}
