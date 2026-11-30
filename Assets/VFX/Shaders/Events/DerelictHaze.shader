Shader "Silent Suns/Window Haze"
{
 Properties { _Beam("Beam", Float)=1 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
  Pass {
   Blend SrcAlpha One
   ZWrite Off
   ZTest LEqual
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
   struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
   CBUFFER_START(UnityPerMaterial)
   float _Beam;
   CBUFFER_END
   Varyings vert(Attributes i) { Varyings o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz); o.uv=i.uv; o.color=i.color; return o; }
   half4 frag(Varyings i):SV_Target {
    float soft=pow(saturate(1-abs(i.uv.y*2-1)),2);
    float along=sin(saturate(i.uv.x)*3.14159);
    float dust=pow(saturate(1-length(i.uv*2-1)),3);
    float alpha=lerp(dust,soft*along,_Beam);
    return half4(i.color.rgb,i.color.a*alpha);
   }
   ENDHLSL
  }
 }
}
