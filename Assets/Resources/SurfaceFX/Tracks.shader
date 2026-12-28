Shader "Silent Suns/Sand impressions"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off Cull Off Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 clip:SV_POSITION; float4 mark:TEXCOORD0; float2 ground:TEXCOORD1; };
            V vert(float3 p:POSITION, float4 mark:TEXCOORD0)
            {
                V o;
                o.clip=TransformObjectToHClip(p);
                o.ground=TransformObjectToWorld(p).xz;
                o.mark=mark;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.mark.xy;
                float age=_Time.y-i.mark.z;
                float grain=frac(52.982*frac(dot(floor(i.ground*139),float2(.06711,.00584))));
                float shape,lip;
                if(abs(i.mark.w)<.5)
                {
                    float x=abs(p.x)+grain*.058;
                    float ends=1-smoothstep(.3,1,abs(p.y));
                    shape=ends*((1-smoothstep(.64,.8,x))*.63+.24*sin(x*50));
                    lip=ends*(1-smoothstep(.02,.11,abs(x-.83)));
                }
                else
                {
                    float x=p.x*i.mark.w;
                    float sole=length(float2(x*.99,max(abs(p.y-.27)-.23,0)*1.9));
                    float heel=length(float2(x*1.18,(p.y+.567)*2.8));
                    float boundary=min(sole,heel)+grain*.085;
                    float ridges=abs(sin((p.y-.13*abs(x))*21));
                    shape=(1-smoothstep(.68,.82,boundary))*(.39+.61*smoothstep(.24,.72,ridges));
                    lip=1-smoothstep(.02,.115,abs(boundary-.84));
                }
                float fade=1-smoothstep(2,12,age);
                return half4(lerp(float3(.14,.073,.026),float3(1,.84,.56),lip),
                    (.49+.21*grain)*fade*saturate(shape+.57*lip));
            }
            ENDHLSL
        }
    }
}
