Shader "Silent Suns/Derelict Ripple"
{
 Properties { _Age("Wave age", Float)=10 _Strength("Strength",Float)=0 _Origin("Origin",Vector)=(.5,.5,0,0) _InteriorDepth("Interior depth",Float)=8 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off ZTest Always Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   struct Attributes { float4 positionOS:POSITION; };
   struct Varyings { float4 positionCS:SV_POSITION; };
   CBUFFER_START(UnityPerMaterial)
   float _Age, _PreviousAge, _Strength, _InteriorDepth, _Speed, _Duration, _DepartureAge, _DepartureSpeed, _DepartureStart, _DepartureDuration;
   float4 _ExitDirection;
   float4 _Origin;
   float4 _RoarHistory[96];
   CBUFFER_END
   Varyings vert(Attributes i) { Varyings o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz); return o; }
   float3 Ring(float d,float age) {
    float offset=d-age*_Speed;
    float band=exp(-pow(offset/.075,2));
    float fade=saturate(1-age/_Duration)*_Strength;
    return float3(band*fade,sin(offset*70)*.026*band*fade,.0035*band*fade);
   }
   half4 frag(Varyings i):SV_Target {
    float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
    float aspect=_ScaledScreenParams.x/_ScaledScreenParams.y;
    float2 delta=(uv-_Origin.xy)*float2(aspect,1);
    float d=length(delta);
    float3 wave=Ring(d,_Age)+Ring(d,_PreviousAge);
    float historyIndex=clamp(d/_Speed*30,0,95);
    int historyFloor=(int)historyIndex;
    float2 pressure=lerp(_RoarHistory[historyFloor].xy,_RoarHistory[min(historyFloor+1,95)].xy,frac(historyIndex));
    wave.x=max(wave.x,pressure.x*.9);
    wave.y+=pressure.y*.085;
    wave.z+=pressure.x*.0018;
    float depth=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
    float interior=1-smoothstep(_InteriorDepth-.2,_InteriorDepth+.6,depth);
    float2 direction=delta/max(d,.001)/float2(aspect,1);
    float2 shift=direction*wave.y;
    float2 blur=direction*wave.z;
    float departureBand=0;
    if(_DepartureAge>=0) {
     float offset=dot(delta,_ExitDirection.xy)-(_DepartureStart-_DepartureAge*_DepartureSpeed);
     departureBand=exp(-pow(offset/.23,2))*smoothstep(0,.1,_DepartureAge)*(1-smoothstep(_DepartureDuration-.3,_DepartureDuration,_DepartureAge));
     float2 dir=_ExitDirection.xy/float2(aspect,1);
     shift+=dir*sin(offset*18)*.072*departureBand;
     blur+=dir*.006*departureBand;
    }
    float alpha=saturate(wave.x+departureBand)*interior;
    shift*=interior; blur*=interior;
    clip(alpha-.003);
    half3 c=SampleSceneColor(saturate(uv+shift))*.4;
    c+=SampleSceneColor(saturate(uv+shift+blur))*.2;
    c+=SampleSceneColor(saturate(uv+shift-blur))*.2;
    c+=SampleSceneColor(saturate(uv+shift+blur*2))*.1;
    c+=SampleSceneColor(saturate(uv+shift-blur*2))*.1;
    return half4(c,interior);
   }
   ENDHLSL
  }
 }
}
