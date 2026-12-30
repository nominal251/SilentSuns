Shader "Silent Suns/Derelict Hull"
{
 Properties
 {
    [HideInInspector] _Cull("Cull", Float) = 2
    [HideInInspector] _DepthWrite("Depth write",Float) = 1
    [HideInInspector] _DepthTest("Depth test",Float) = 4
    [HideInInspector] _Echo("Spectral",Float) = 0
    _HullMap("Hull plating", 2D) = "white" {}
    _RoughnessMap("Surface wear", 2D) = "white" {}
    _LightMap("Window mask", 2D) = "black" {}
    _Color("Orbital light", Color) = (.78,.87,1,1)
    _Presence("Presence", Range(0,1)) = 1
    _Signal("Signal",Float)=0
    _Age("Age",Float)=0
    _Ignition("Ignition",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   Cull [_Cull]
   ZWrite [_DepthWrite]
   ZTest [_DepthTest]
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   TEXTURE2D(_HullMap); SAMPLER(sampler_HullMap);
   TEXTURE2D(_LightMap); SAMPLER(sampler_LightMap);
   TEXTURE2D(_RoughnessMap); SAMPLER(sampler_RoughnessMap);
   struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float4 paint:COLOR; };
   struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float2 uv:TEXCOORD1; float3 positionWS:TEXCOORD2; float4 paint:COLOR; float axial:TEXCOORD3; };
   CBUFFER_START(UnityPerMaterial)
   float4 _Color, _Course, _Band;
   float4 _Wake;
   float _Presence,_Signal,_Fire,_Age,_Ignition,_Echo,_Lock,_Calm,_Veil;
   CBUFFER_END
   Varyings vert(Attributes i) {
    Varyings o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
    o.normalWS=TransformObjectToWorldNormal(i.normalOS);
    o.uv=i.uv; o.positionWS=TransformObjectToWorld(i.positionOS.xyz);
    o.paint=i.paint; o.axial=i.positionOS.x;
    return o;
   }
   // Interpolated noise in hull space keeps the vapour attached as the viewer turns.
   float4 mistCorners(float3 cell) {
    float4 h=dot(cell,float3(1,57,113))+float4(0,1,57,58);
    h=frac(h*.1031);
    h*=h+33.33;
    return frac(h*(h+h));
   }
   float eddy(float3 q) {
    float3 cell=floor(q);
    float3 t=frac(q);
    t=t*t*(3-2*t);
    float4 v=lerp(mistCorners(cell),mistCorners(cell+float3(0,0,1)),t.z);
    float2 u=lerp(v.xz,v.yw,t.x);
    return lerp(u.x,u.y,t.y);
   }
   half4 frag(Varyings i):SV_Target {
    float3 n=normalize(i.normalWS);
    float3 v=normalize(_WorldSpaceCameraPos-i.positionWS);
    if(_Echo>.5) {
     float depth=distance(_WorldSpaceCameraPos,i.positionWS);
     float range=smoothstep(.58,1.62,depth)*(1-smoothstep(4,19,depth));
     clip(range-.004);
     float sceneZ=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)),_ZBufferParams);
     // Compare both surfaces in metres along the same camera ray.
     float viewZ=-TransformWorldToView(i.positionWS).z;
     float gap=(sceneZ-viewZ)*depth/max(.01,viewZ);
     float visibility=lerp(.045,1,smoothstep(-6.5,.08,gap));
     float facing=dot(n,v);
     float rim=1-abs(facing);
     // Blend the hull's motion with the slower crossing light. Trails stretch
     // along the course and curl across it, continuous over separate plates.
     float offset=dot(i.positionWS-_Band.xyz,_Course.xyz);
     float3 p=TransformWorldToObject(i.positionWS);
     float3 q=float3(p.x*.36+offset*.098,p.yz*3.2);
     float billow=eddy(q*.82);
     float drift=eddy(q*1.31+float3(7.2,2.9,1.4));
     q.yz+=float2(billow-.5,drift-.5)*1.85;
     float fold=eddy(q*float3(1.05,1.96,1.96));
     float curl=eddy(q*float3(1.48,4.2,4.2)+fold*1.3);
     float ridge=fold-.5+(curl-.5)*.38;
     float crest=abs(ridge);
     float fray=abs(ridge+.13*(drift-.5)+.07*sin(14*curl+billow*5));
     float veil=exp2(-crest*11);
     float silk=exp2(-crest*48)+.47*exp2(-fray*53);
     float density=smoothstep(.30,.74,billow*.55+drift*.45)*smoothstep(.08,.59,curl);
     float wave=abs(offset+(billow-.5)*1.9+(fold-.5)*.55);
     float glow=exp2(-wave*1.32);
     float thread=exp2(-wave*7.5)*(1-smoothstep(.8,.99,abs(dot(n,_Course.xyz))));
     float strands=density*(veil*.084+silk*.28);
     float light=(strands+.034*rim*rim*veil)*(1+.95*glow)+thread*(.033+.32*veil);
     // Attenuate the streaks that stretch across the eye as the shell
     // cuts the near plane. The contact flames have their own depth field.
     float grazing=smoothstep(.045,.36,abs(facing));
     float alpha=.16*light*range*visibility*grazing*lerp(.18,.85,smoothstep(-.47,.12,facing));
     float3 color=lerp(float3(.009,.28,.47),float3(.07,.69,.88),saturate(veil*.74+glow*.48));
     alpha*=smoothstep(.0,2.2,_Wake.x)*(1-smoothstep(.0,8.0,_Wake.y+5.0*(drift-.5)));
     alpha*=(1-.77*_Veil)*lerp(1,.3,_Calm);
     clip(alpha-.003);
     return half4(color,saturate(alpha));
    }
    float3 sun=normalize(float3(.48,.84,-.51));
    float3 base=SAMPLE_TEXTURE2D(_HullMap,sampler_HullMap,i.uv).rgb*i.paint.rgb/.35;
    float wear=SAMPLE_TEXTURE2D(_RoughnessMap,sampler_RoughnessMap,i.uv).r;
    float edge=pow(1-saturate(abs(dot(n,v))),3);
    float3 lit=base*(_Color.rgb*(.16+1.25*saturate(dot(n,sun)))+float3(.54,.08,.028)*_Signal);
    lit+=float3(.13,.25,.34)*edge*(.31+.55*saturate(n.y));
    lit+=_Color.rgb*pow(saturate(dot(n,normalize(v+sun))),18)*(.18-.14*wear);
    // The four vertex alpha bands select plating, recessed windows, arcs and filaments.
    float3 glow=SAMPLE_TEXTURE2D(_LightMap,sampler_LightMap,i.uv).rgb*1.35;
    if(i.paint.a>.50) glow=float3(.29,.79,1.15)*(1+_Ignition*step(i.axial,-5)*3);
    if(i.paint.a>.84) glow=float3(1.36,.25,.05);
    float surge=.69+.56*_Signal+.07*sin(_Age*6.4+i.axial*2.6);
    float glass=step(.50,i.paint.a)*step(i.paint.a,.83)*step(5.0,i.axial);
    glow=lerp(glow, float3(2.75,.055,.014),glass*_Lock);
    float3 body=(lit+step(.16,i.paint.a)*glow*surge)*_Presence;
    // Flicker along grazing surfaces, leaving the bow and running lights clear.
    if (_Fire>.002) {
     float3 uvw=TransformWorldToObject(i.positionWS)*float3(3.5,1.6,4.8);
     uvw.y-=_Age*1.65;
     float drift=eddy(uvw);
     float filament=eddy(uvw*2.2+drift*1.9);
     float heat=smoothstep(.42,.79,.59*drift+.41*filament);
     float rim=1-smoothstep(.08,.58,abs(dot(n,v)));
     body+=float3(.016,.72,.96)*_Presence*_Fire*rim*(.06+heat*.87);
    }
    return half4(body,1);
   }
   ENDHLSL
  }

  Pass {
   Name "Hull intersections"
   Tags { "LightMode"="HullContact" }
   Cull Off ZTest Always ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment seed
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   float4 _SeamSize;
   struct Vertex { float4 clipPos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; };
   Vertex vert(float3 p:POSITION, float3 n:NORMAL) {
    Vertex o;
    o.clipPos=TransformObjectToHClip(p);
    o.world=TransformObjectToWorld(p);
    o.normal=TransformObjectToWorldNormal(n);
    return o;
   }
   float4 seed(Vertex i):SV_Target {
    float2 uv=i.clipPos.xy*_SeamSize.zw;
    float z=-TransformWorldToView(i.world).z;
    float room=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
    float gap=room-z;
    float2 g=float2(ddx(gap),ddy(gap));
    float slope=max(.00001,length(g));
    float2 axis=g/slope;
    float offset=gap/slope;
    float2 roomGradient=float2(ddx(room),ddy(room));
    clip(min(min(z-.26,15-z),min(.96-abs(offset),.10*z-abs(gap))));
    clip(.077*room-length(roomGradient));
    clip(slope*_SeamSize.y-.075*z);
    float side=dot(i.normal,_WorldSpaceCameraPos-i.world)<0?-1:1;
    // Store contact depth in the length of the inward vector. Close
    // plating must not cast a full-bright sheet across the player's eyes.
    return float4((i.clipPos.xy-axis*offset)*_SeamSize.w,axis*side*(1+z));
   }
   ENDHLSL
  }
  Pass {
   Name "Nearest seam"
   Tags { "LightMode"="HullSpread" }
   Cull Off ZTest Always ZWrite Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment spread
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_SeamField);
   float4 _SeamSize;
   float _SeamStep;
   float4 vert(uint id:SV_VertexID):SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
   float4 spread(float4 pos:SV_POSITION):SV_Target {
    float2 p=pos.xy*_SeamSize.w;
    float best=10;
    float4 result=0;
    [unroll] for(int y=-1;y<=1;y++) {
     [unroll] for(int x=-1;x<=1;x++) {
      int2 cell=int2(clamp(pos.xy+float2(x,y)*_SeamStep,0,_SeamSize.xy-1));
      float4 s=LOAD_TEXTURE2D(_SeamField,cell);
      float d=dot(s.xy-p,s.xy-p);
      if(dot(s.zw,s.zw)>.25 && d<best) { best=d; result=s; }
     }
    }
    // At the last step keep a continuous distance, even where two
    // separate contact lines are equidistant from the same pixel.
    if(_SeamStep<1.5) {
     float d=sqrt(best);
     float mag=length(result.zw);
     float side=dot(p-result.xy,result.zw)/max(1,mag);
     return float4(min(.5,d),smoothstep(-.015,.015,side),max(0,mag-1),0);
    }
    return result;
   }
   ENDHLSL
  }
  Pass {
   Name "Cyan fire"
   Tags { "LightMode"="HullFire" }
   Blend One One
   ColorMask RGB
   Cull Off ZTest Always ZWrite Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment fire
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   TEXTURE2D(_SeamField);
   float4 _SeamSize, _SeamTime;
   float4 vert(uint id:SV_VertexID):SV_POSITION { return GetFullScreenTriangleVertexPosition(id); }
   float noise2(float2 uv) {
    float2 f=frac(uv); f=f*f*(3-2*f);
    float4 h=frac((dot(floor(uv),float2(1,57))+float4(0,1,57,58))*.1031);
    h*=h+33.33;
    h=frac(h*(h+h));
    return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
   }
   float3 field(float2 uv) {
    return SAMPLE_TEXTURE2D_LOD(_SeamField,sampler_LinearClamp,uv,0).rgb;
   }
   half4 fire(float4 pos:SV_POSITION):SV_Target {
    float2 uv=GetNormalizedScreenSpaceUV(pos);
    float2 p=uv*_SeamSize.xy*_SeamSize.w;
    float3 sampleAtPixel=field(uv);
    float dist=sampleAtPixel.x;
    clip(.21-dist);
    // Follow the smooth slope of the field rather than a single seed's
    // normal. This lets ribbons from two different plates merge freely.
    float stride=.010+.28*dist;
    float2 stepUV=stride*_SeamSize.y*_SeamSize.zw;
    float2 dx=float2(stepUV.x,0),dy=float2(0,stepUV.y);
    float3 a=field(uv+dx),b=field(uv-dx),c=field(uv+dy),e=field(uv-dy);
    float2 dir=clamp(float2(a.x-b.x,c.x-e.x)/(.0001+2*stride),-1,1);
    float2 tangent=float2(-dir.y,dir.x);
    float inside=(a.y+b.y+c.y+e.y+sampleAtPixel.y)*.2;
    float raw=SampleSceneDepth(uv);
    float z=LinearEyeDepth(raw,_ZBufferParams);
    float seamZ=sampleAtPixel.z;
    // Roll off contacts near the lens and keep distant fire behind
    // nearer panels. Allow a soft fringe over the rims of the hardware.
    float nearGain=smoothstep(.31,1.38,min(seamZ,z));
    float occlusion=smoothstep(.21,.72,(seamZ-z)/max(.2,seamZ));
    float exposure=nearGain*(1-occlusion*smoothstep(.004,.058,dist));
    // Keep single contacts bright. Where many ribs pass at once,
    // taper the light according to the empty space between them.
    float2 span=.059*_SeamSize.y*_SeamSize.zw;
    float2 u=span*float2(.92,.38),v=span*float2(-.38,.92);
    float space=field(uv+u).x+field(uv-u).x+field(uv+v).x+field(uv-v).x;
    space+=field(uv+(u+v)*.63).x+field(uv-(u+v)*.63).x;
    space+=field(uv+(u-v)*.63).x+field(uv-(u-v)*.63).x;
    exposure*=lerp(.39,1,smoothstep(.065,.26,space));
    exposure*=1-.49*smoothstep(4.5,11,seamZ);
    float calm=_SeamTime.z;
    float t=_SeamTime.x*lerp(1,.22,calm);
    float h=dist*5.1;
    float phase=h*2.6-t*1.75;
    float2 stream=p-dir*dist*.79;
    float swell=noise2(p*11+float2(.7,-.8)*phase);
    float roll=noise2(p*26+phase+2.3*swell);
    float2 sway=tangent*h*((swell-.5)*.10+(roll-.5)*.038);
    float2 f=(stream+sway)*29;
    float tongue=noise2(f+float2(.19,.39)*phase);
    float split=noise2(f*2.27+float2(.42,.52)*phase+1.45*tongue);
    float fray=noise2(f*4.77+phase+split*1.38);
    float flame=tongue*.58+split*.26+fray*.16;
    float ridge=flame-.419-.39*h;
    // Fade unresolved filaments where multiple walls meet in projection.
    float detail=1-smoothstep(.075,.35,fwidth(ridge));
    float lace=(exp2(-abs(ridge)*58)+.42*exp2(-abs(ridge+.049)*65))*detail;
    float thin=smoothstep(-.07,.055,ridge)*(1-smoothstep(.04,.165,ridge));
    float glow=exp2(-dist*48)*(.18+.28*roll);
    float lip=abs(dist-.006*(.4*fray+.6*roll));
    float arc=exp2(-lip*270)*(.26+.92*split)*(.63+.62*tongue);
    float mask=(1-smoothstep(.36,1,h))*lerp(.12,1,inside);
    float wisps=mask*(.46*thin+.58*lace+.30*smoothstep(.04,.29,ridge));
    float3 col=arc*float3(.45,1.05,1.14)+glow*float3(.005,.59,.95)
                +wisps*float3(.046,.83,1.08);
    // A shallow second front glimmers in the struck material. Anchor its
    // pattern to the room, with a soft wisp across changes in depth.
    if(dist<.14 && inside<.98) {
     float panel=1-smoothstep(8,16,z);
     #if !UNITY_REVERSED_Z
      raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
     #endif
     float3 world=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
     float2 wall=float2(world.x+.73*world.z,world.y-.39*world.x+.26*world.z);
     float metres=dist*2*z/abs(UNITY_MATRIX_P._m11);
     float pulse=metres*6-t*2.5;
     float wave=noise2(wall*3.6+float2(.47,-.62)*pulse);
     float ripple=noise2(wall*9.4+float2(wave*1.8,pulse*.8));
     float fleck=noise2(wall*21+float2(ripple*1.4,pulse));
     float burn=.41*wave+.29*ripple+.18*fleck+.12*tongue;
     float fade=(1-smoothstep(.025,.136,dist))*(1-smoothstep(.10,.69,metres));
     float crest=burn-.39-.53*metres;
     float filament=exp2(-abs(crest)*41)+.42*exp2(-abs(crest+.078)*57);
     float shimmer=.37*filament+.18*smoothstep(-.09,.13,crest)+.17*exp2(-metres*7);
     float bleed=fade*panel*(1-inside)*(.52+.49*split);
     float veil=(1-inside)*exp2(-dist*23)*(.07+.36*thin+.19*lace);
     col+=(bleed*shimmer+veil)*float3(.027,.74,1.12);
    }
    return half4(col*exposure*_SeamTime.y*lerp(1,.3,calm),0);
   }
   ENDHLSL
  }
  Pass {
   Name "Derelict profile"
   Tags { "LightMode"="DerelictProfile" }
   Cull Back ZWrite Off ZTest Always Blend One One BlendOp Max
   HLSLPROGRAM
   #pragma vertex profileVertex
   #pragma fragment profileDepth
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Profile { float4 positionCS:SV_POSITION; float depth:TEXCOORD0; };
   Profile profileVertex(float4 positionOS : POSITION) {
    Profile o;
    o.positionCS=TransformObjectToHClip(positionOS.xyz);
    o.depth=o.positionCS.w;
    return o;
   }
   float profileDepth(Profile i) : SV_Target {
    return rcp(max(.001,i.depth));
   }
   ENDHLSL
  }
 }
}
