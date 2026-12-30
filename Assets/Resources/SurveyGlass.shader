Shader "Silent Suns/Survey Glass"
{
    Properties
    {
        _GlassWear("Glass wear atlas",2D)="black"{}
        _GlassTile("Glass pattern",Float)=0
        _Lines("Raster lines",Float)=144
        _ColorTest("Preserve reagent colors",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+25" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/VFX/Shaders/Menu/PanelGlassWear.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _GlassTile, _Lines, _ColorTest;
            CBUFFER_END
            float _InstrumentCRTStrength, _InstrumentCRTMotion;
            struct Vertex {float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0;};
            struct Pixel {float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half3 glint:TEXCOORD1; half edge:TEXCOORD2; float3 reflected:TEXCOORD3;};
            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.clip=TransformObjectToHClip(v.positionOS.xyz);
                float3 normal=TransformObjectToWorldNormal(v.normalOS);
                float3 view=GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(v.positionOS.xyz));
                o.edge=1-saturate(dot(normal,view));
                o.glint=TubeReflection(normal,view,o.edge);
                float3 reflection=reflect(-view,normal);
                o.reflected=float3(dot(reflection,TransformObjectToWorldDir(float3(1,0,0))),
                    dot(reflection,TransformObjectToWorldDir(float3(0,1,0))),
                    dot(reflection,TransformObjectToWorldDir(float3(0,0,1))));
                o.uv=v.uv;
                return o;
            }
            half4 Frag(Pixel i):SV_Target
            {
                float2 p=i.uv*2-1;
                float2 tube=p*(1+.039*p.yx*p.yx);
                float2 q=abs(p)-float2(.913,.869);
                float d=length(max(q,0)*float2(1.55,1))+min(max(q.x*1.55,q.y),0)-.115;
                float aa=max(fwidth(d),.001);
                float edge=1-smoothstep(-aa,aa,d);
                float seal=BezelShadow(i.uv)*edge;
                float rim=1-smoothstep(.003,.022+aa,abs(d+.027));
                float strength=clamp(_InstrumentCRTStrength,0,1.35);
                float row=tube.y*.5*_Lines;
                float detail=1-smoothstep(.34,.65,fwidth(row));
                float scanline=.5+.5*cos(row*6.2831853);
                float sweep=1-smoothstep(.006,.1,abs(frac(tube.y*.5-_Time.y*.115)-.5));
                float raster=(scanline*detail*.32+.038*sweep*_InstrumentCRTMotion)*strength;
                float2 cell=floor(i.uv*float2(415,236));
                float dust=frac(52.9829189*frac(dot(cell,float2(.06711056,.00583715))));
                float falloff=saturate(dot(p,p)*.56);
                float dim=.15*falloff*falloff+.035*dust*detail*strength+raster;
                float3 r=normalize(i.reflected);
                float band=1-smoothstep(.01,.13,abs(r.y-.32+.24*r.x));
                float glancing=pow(saturate(i.edge),1.5);
                half3 reflection=i.glint*.14+half3(.63,.8,1)*(
                    (.005+.032*glancing)*band+.015*rim+.013*glancing);
                half3 scatter=ApplyGlassWear(half3(0,0,0),i.uv,_GlassTile,i.edge);
                scatter+=.72*ApplyGlassWear(half3(0,0,0),i.uv,fmod(_GlassTile+21,64),i.edge);
                half3 glimmer=half3(.0006,.0017,.009)*(1-falloff)*strength;
                // The central swatches are matched by color, including brightness.
                float coated=1-_ColorTest*(1-smoothstep(.52,.72,abs(p.y-.1)));
                half3 light=(reflection+scatter*1.62+glimmer)*coated*(1-raster);
                return half4(light*seal+half3(.001,.002,.004)*(1-seal),1-seal*(1-saturate(dim)*coated));
            }
            ENDHLSL
        }
    }
}
