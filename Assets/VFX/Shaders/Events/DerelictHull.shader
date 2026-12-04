Shader "Silent Suns/Derelict Hull"
{
 Properties { _Color("Hull", Color) = (.14,.17,.19,1) _Presence("Presence", Range(0,1)) = 1 _Signal("Signal",Float)=0 _Age("Age",Float)=0 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
   struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float3 positionOS:TEXCOORD1; float3 positionWS:TEXCOORD2; };
   CBUFFER_START(UnityPerMaterial)
   float4 _Color;
   float _Presence,_Signal,_Age;
   CBUFFER_END
   Varyings vert(Attributes i) {
    Varyings o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
    o.normalWS=TransformObjectToWorldNormal(i.normalOS);
    o.positionOS=i.positionOS.xyz; o.positionWS=TransformObjectToWorld(i.positionOS.xyz); return o;
   }
   half4 frag(Varyings i):SV_Target {
    float3 normal=normalize(i.normalWS);
    float light=.16+.84*saturate(dot(normal,normalize(float3(-.5,.8,-.6))));
    float3 a=abs(i.positionOS);
    float edge=max(min(a.x,a.y),max(min(a.y,a.z),min(a.x,a.z)));
    float glint=smoothstep(.47,.5,edge);
    float grazing=pow(1-saturate(abs(dot(normal,normalize(_WorldSpaceCameraPos-i.positionWS)))),3);
    float shadow=.72+.28*smoothstep(-.25,.3,sin(dot(i.positionOS,float3(1.1,2.3,.8))*2-_Age*.38));
    half3 body=_Color.rgb*light*shadow*.85;
    half3 rim=half3(.09,.16,.18)*(glint*.65+grazing*.25)*(.55+_Signal*.45);
    return half4((body+rim)*_Presence,1);
   }
   ENDHLSL
  }
 }
}
