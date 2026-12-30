Shader "Silent Suns/Derelict Ripple"
{
 Properties { _Age("Wave age", Float)=10 _Strength("Strength",Float)=0 _Origin("Origin",Vector)=(.5,.5,0,0) }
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
   TEXTURE2D(_DerelictProfile);
   CBUFFER_START(UnityPerMaterial)
   float _Age, _PreviousAge, _Strength, _Speed, _Duration, _DepartureAge;
   float _Transit, _Crossing, _Apparition, _Calm;
   float4 _Origin, _Band;
   float4 _Fire;
   float _Motion;
   float3 _Course;
   float4 _RoarHistory[96];
   CBUFFER_END
   Varyings vert(Attributes i) { Varyings o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz); return o; }
   float3 Ring(float d,float age) {
    float offset=d-age*_Speed;
    float band=exp(-pow(offset/.075,2));
    float fade=saturate(1-age/_Duration)*_Strength;
    return float3(band*fade,sin(offset*70)*.026*band*fade,.0035*band*fade);
   }
   float hash(float2 p) {
    float3 q=frac(p.xyx*float3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p) {
    float2 u=frac(p);u=u*u*(3-2*u);
    float2 a=floor(p);
    return lerp(lerp(hash(a),hash(a+float2(1,0)),u.x),lerp(hash(a+float2(0,1)),hash(a+1),u.x),u.y);
   }
   // The fourth transmission resolves into a single, short-lived image.
   float3 resolveSignal(float2 p,float age,float grain) {
    float frame=floor(age*24);
    p.x+=.023*(hash(float2(floor(p.y*19),frame))-.5);
    p+=float2(.012,-.017);
    p*=lerp(1.32,.91,smoothstep(0,.16,age));
    p.y+=.06*p.x;
    float wrinkle=noise(p*17)*.023+noise(p*58)*.009;
    float arch=max(0,1-p.x*p.x*2.3);
    float lid=.29*pow(arch,.76)*smoothstep(-.015,.05,age);
    float opening=lid-abs(p.y+.026*sin(p.x*6)) +wrinkle-.019;
    float2 iris=p+float2(.065*(1-smoothstep(.045,.125,age)),.018);
    float r=length(iris),a=atan2(iris.y,iris.x);
    float fibers=noise(float2(a*67+r*11,r*11))*.54+noise(float2(a*23,r*15))*.46;
    float pupil=.129-.064*smoothstep(.055,.207,age);
    float pigment=smoothstep(pupil,pupil+.006,r)*(1-smoothstep(.212,.245,r+fibers*.014));
    float veins=noise(float2(a*34,r*8+sin(a*42)*.32));
    float white=smoothstep(.239,.256,r)*(.32+.44*veins+.24*grain)*saturate(opening*6);
    float ring=exp(-abs(r-pupil-.02)*54);
    float glint=1-smoothstep(.009,.019,length(iris-float2(-.082,.08)));
    glint+=.63*(1-smoothstep(.0,.008,length(iris-float2(-.06,.094))));
    float skin=exp(-abs(opening+.038)*85)*.08+exp(-abs(opening+.092+wrinkle)*41)*.025;
    float3 eye=white*float3(.47,.25,.19)+pigment*float3(1.43,.064,.017)*(.085+fibers*fibers*1.9+ring*.18)+glint;
    eye=lerp(skin*float3(1,.21,.08),eye,smoothstep(.0,.027,opening));
    return eye*(.67+.52*grain)*(.82+.18*cos(p.y*860))*(1-smoothstep(.39,.71,length(p)))+.006*grain;
   }
   // Only the visible wreck can seed a wisp. Nearby cabin surfaces occlude it.
   float hullDistance(float2 uv) {
    float inv=SAMPLE_TEXTURE2D_LOD(_DerelictProfile,sampler_LinearClamp,uv,0).r;
    return rcp(max(.00001,inv));
   }
   float hullAt(float2 uv,float behind) {
    float source=hullDistance(uv);
    return smoothstep(.38,2.1,behind-source)*smoothstep(.0,.65,behind/source-.98);
   }
   float3 hullFire(float2 uv) {
    float depth=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
    if(depth<max(2,_Fire.z)) return 0;
    float plating=hullDistance(uv);
    float strength=lerp(.13+.32*_Fire.y,1,smoothstep(480,900,plating));
    depth=min(depth,plating);
    float2 scale=float2(_ScaledScreenParams.y/_ScaledScreenParams.x,1);
    float2 p=uv/scale;
    float t=_Fire.w;
    float n=noise(p*76+float2(.3,-2.1)*t);
    float curl=noise(p*153+float2(n*1.9,-t*4));
    float heat=smoothstep(.29,.81,n*.66+curl*.34);
    float reach=.0015+(.011+.005*_Fire.y)*heat*heat;
    float2 x=float2(1,(curl-.5)*.73)*scale*reach;
    float2 y=float2((n-.5)*.8,1)*scale*reach;
    float base=max(max(hullAt(uv+x*.36,depth),hullAt(uv-x*.36,depth)),max(hullAt(uv+y*.36,depth),hullAt(uv-y*.36,depth)));
    float tip=max(max(hullAt(uv+x,depth),hullAt(uv-x,depth)),max(hullAt(uv+y,depth),hullAt(uv-y,depth)));
    return float3(.028,.77,1)*_Fire.x*(.04+.73*heat)*(.71*base+.29*tip)*strength*lerp(1,.49,_Fire.y);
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
    pressure*=_Motion;
    wave.x=max(wave.x,pressure.x*.9);
    wave.y+=pressure.y*.085;
    wave.z+=pressure.x*.0018;
    // Refract the entire camera colour, including the far rim and the view
    // through the aperture. A flat depth cutoff slices angled portholes.
    float2 direction=delta/max(d,.001)/float2(aspect,1);
    float deflection=lerp(.001,.09,smoothstep(.015,.26,d));
    float2 shift=direction*clamp(wave.y,-deflection,deflection);
    float2 blur=direction*wave.z;
    float crossing=max(0,_Crossing);
    float transit=_Transit;
    float grain=hash(floor(i.positionCS.xy*.51)+floor(_DepartureAge*29));
    // Let only nearby panels catch spill from the luminous slice of the hull.
    float3 contact=0;
    if(transit>.001) {
     float raw=SampleSceneDepth(uv);
     #if !UNITY_REVERSED_Z
       raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
     #endif
     float3 world=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
     float3 relative=world-_Band.xyz;
     float offset=dot(relative,_Course);
     float radius=length(relative-offset*_Course);
     float spill=1-smoothstep(.7,4.5,abs(radius-_Band.w*.79));
     float crest=exp2(-abs(offset)*1.55)*spill;
     float gain=transit*lerp(.68,.22,_Calm);
     float wash=exp2(-abs(offset)*.42)*spill;
     contact=(float3(.003,.067,.085)*crest+float3(.003,.012,.016)*wash)*gain;
     shift=shift*(1-transit)+direction*(.004*crest*gain*(1-_Calm));
     blur*=1-transit;
    }
    float3 flare=0;
    if(_Fire.x>.002 && _Transit<=0) {
     float2 at=saturate(uv+shift);
     if(LinearEyeDepth(SampleSceneDepth(at),_ZBufferParams)>=max(2,_Fire.z))
      flare=.56*hullFire(at)+.22*(hullFire(at+blur)+hullFire(at-blur));
    }
    clip(wave.x+transit+flare.b-.003);
    half3 c=SampleSceneColor(saturate(uv+shift))*.4;
    c+=SampleSceneColor(saturate(uv+shift+blur))*.2;
    c+=SampleSceneColor(saturate(uv+shift-blur))*.2;
    c+=SampleSceneColor(saturate(uv+shift+blur*2))*.1;
    c+=SampleSceneColor(saturate(uv+shift-blur*2))*.1;
    if(transit>.001) {
     c+=contact*(.97+.06*grain);
     if(_Apparition>.5 && _Crossing>=0 && crossing<.41) {
      float mask=(1-smoothstep(.21,.41,crossing))*smoothstep(-.015,.035,crossing);
      c=lerp(c,resolveSignal((uv-.5)*float2(aspect,1),crossing,grain),mask*.99);
     }
    }
    return half4(c+flare,1);
   }
   ENDHLSL
  }
 }
}
