Shader "Silent Suns/Vent Steam"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma multi_compile_local_fragment __ BUBBLE
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };
            Varyings vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(p);
                o.uv=uv;
                o.tint=color;
                return o;
            }
            float hash(float2 p) { float3 v=frac(p.xyx*float3(.1031,.103,.0973));v+=dot(v,v.yzx+33.33);return frac((v.x+v.y)*v.z); }
            float cloud(float2 p)
            {
                float2 a=floor(p), t=frac(p);
                t=t*t*(3-2*t);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),t.x),lerp(hash(a+float2(0,1)),hash(a+1),t.x),t.y);
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 q=i.uv*2-1;
                #if defined(BUBBLE)
                float r = length(q);
                float glint = 1-smoothstep(.06,.23,length(q-float2(-.35,.41)));
                float edge = (1-smoothstep(.08,.23,abs(r-.72)));
                return half4(i.tint.rgb*(.48+.55*edge)+glint, i.tint.a*saturate(.17*(1-r)+.73*edge+glint));
                #endif
                float2 p=i.uv*4+float2(0,-_Time.y*.44);
                float w=.57*cloud(p)+.29*cloud(p*2.9)+.14*cloud(p*6.3);
                float density=saturate(1-dot(q,q)) * smoothstep(.12,.83,w);
                return half4(i.tint.rgb,i.tint.a*density);
            }
            ENDHLSL
        }
    }
}
