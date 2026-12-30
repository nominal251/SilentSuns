Shader "Silent Suns/Field sampler"
{
    Properties
    {
        _MainTex ("Minerals", 2D) = "white" {}
        _Stone ("Use mineral atlas", Float) = 0
        _Select ("Inspection light", Float) = 0
        _Scan ("Scan head Z", Float) = -2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half _Stone, _Select;
                float4 _Sweep;
                float _Scan, _Ground;
            CBUFFER_END
            struct Input {float4 pos:POSITION; float3 normal:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0;};
            struct Data {float4 clip:SV_POSITION; float3 normal:TEXCOORD0; float4 color:COLOR; float2 uv:TEXCOORD1; float3 world:TEXCOORD2;};
            Data vert(Input i)
            {
                Data o;
                o.world=TransformObjectToWorld(i.pos.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(i.normal);
                o.color=i.color;
                o.uv=i.uv;
                return o;
            }
            half4 frag(Data i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(i.world);
                half3 surface=i.color.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                surface=SRGBToLinear(surface);
                #endif
                if (_Stone>.5) surface=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 key=normalize(sun.direction+half3(-.35,.72,-.2));
                half3 halfDir=normalize(v+key);
                half glint=pow(saturate(dot(halfDir,n)),34);
                half rim=pow(1-saturate(dot(n,v)),3);
                half3 lit=surface*(.38+.25*n.y+.54*saturate(dot(n,key)))+glint*(.035+.24*_Stone);
                lit*=lerp(.66,1.,sun.shadowAttenuation);
                if(_Stone>.5)
                {
                    half height=saturate(TransformWorldToObject(i.world).z*22);
                    lit=lit*(.52+.59*height);
                }
                lit+=rim*(.027+.05*_Stone)+_Select*(.06+rim*.58)*half3(.48,1,.93);
                if(_Scan>-.5 && (_Stone>.5 || (i.world.y-_Ground>.94 && i.world.y-_Ground<1.121)))
                {
                    float z=dot(_Sweep,float4(i.world,1));
                    float deltaZ=abs(z-_Scan);
                    float emission=exp(-deltaZ*21)*.38;
                    lit+=half3(1,.68,.33)*emission;
                }
                return half4(lit,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
