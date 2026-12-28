Shader "Silent Suns/Tribunal Charge"
{
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // Zero is the idle charge, negative the shaft, positive its leading face.
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float _Pulse, _Heat;
            struct V { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            V vert(float3 p:POSITION, float2 uv:TEXCOORD0, half4 c:COLOR)
            {
                V o; o.clip=TransformObjectToHClip(p); o.uv=uv; o.color=c; return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.uv*2-1;
                float d=dot(p,p);
                float a=saturate(1-d);
                if (_Pulse < 0)
                {
                    // A narrow opaque center keeps the beam legible over sunlit terrain.
                    // The softer outer glow, tip and charging light remain additive.
                    float across = p.y*p.y;
                    float opacity = 1-smoothstep(.045,.38,across);
                    float3 hot = float3(.95,.5,.32)*exp(-across*68);
                    float3 glow = i.color.rgb * saturate(1-across);
                    return half4(hot+glow, opacity);
                }
                if (_Pulse > 0)
                {
                    float3 red=float3(1.65,.025,.012)*exp(-d*8);
                    float3 core=float3(1,.54,.39)*exp(-d*92);
                    return half4((red+core)*a*a, 0);
                }
                float3 light=(i.color.rgb+float3(1,.83,.64)*exp(-d*38))*a*a*i.color.a;
                if (_Heat > .001)
                {
                    // Refract only the hot air around the emitter. Leave the beam and HUD alone.
                    float veil = _Heat*smoothstep(.03,.24,d)*(1-smoothstep(.55,.95,d));
                    float2 screen=GetNormalizedScreenSpaceUV(i.clip);
                    float2 waves=sin(p.yx*17+p.xy*5-_Time.y*float2(10,6));
                    float2 offset=waves*float2(.0021,.0034)*veil;
                    return half4(light+SampleSceneColor(saturate(screen+offset))*veil,veil);
                }
                return half4(light, 0);
            }
            ENDHLSL
        }
    }
}
