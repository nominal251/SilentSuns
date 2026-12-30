Shader "Silent Suns/Helmet Interior"
{
    Properties { _Color ("Finish", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Overlay+700" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma multi_compile_local __ VISOR_GLASS VISOR_SKIRT VISOR_RIM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float4 screen : TEXCOORD1; float2 section : TEXCOORD2; };
            float4x4 _MeshToAperture;
            half4 _Color;
            float3 _LightBearing;
            half _Reflection;
            half _Boot;
            float4 _ExposureFX, _Runoff;
            float _Fracture;
            half _EdgeShade;
            float3 _FillBearing;
            half4 _Incident, _FillIncident, _RoomLight;
            // Curved wipe marks and short abrasions stay fixed to the inside of the lens.
            float grain(float2 p)
            {
                p=frac(p*float2(.1031,.11369));
                p+=dot(p,p.yx+19.19);
                return frac((p.x+p.y)*p.x);
            }
            float noise2(float2 p)
            {
                float2 i=floor(p), t=frac(p);
                t=t*t*(3-2*t);
                return lerp(lerp(grain(i),grain(i+float2(1,0)),t.x),
                            lerp(grain(i+float2(0,1)),grain(i+1),t.x),t.y);
            }

            // Signed groove with a dark core and a displaced, light-catching lip.
            float2 scrape(float2 p, float2 start, float2 end, float bend, float width)
            {
                float2 span=end-start;
                float2 across=normalize(float2(-span.y,span.x));
                float t=saturate(dot(p-start,span)/dot(span,span));
                float dist=dot(p-start,across)-bend*t*(1-t)*4;
                float aa=max(fwidth(dist),.00035);
                float tip=smoothstep(0,.12,t)*(1-smoothstep(.74,1,t));
                float ridge=width*tip;
                float2 edges=abs(float2(dist,dist-width*1.45));
                return (1-smoothstep(max(0,ridge-aa*.6),ridge+aa*.7,edges))*tip;
            }

            // A dragged cloth leaves broken arcs, with clear glass between swipes.
            float wipeMark(float2 uv, float2 center, float2 axes, float tilt)
            {
                float2 delta=uv-center;
                delta.y+=tilt*delta.x;
                float2 p=delta/axes;
                float envelope=exp(-dot(p,p)*2.2);
                float sweep=p.y+.44*p.x*p.x;
                float drag=noise2(float2(sweep*8,p.x*1.1));
                float breakup=noise2(uv*36)+.5*noise2(uv*91);
                return envelope*smoothstep(.18,.82,drag)*smoothstep(.19,1.0,breakup);
            }

            // Each narrow strip has its own contact time, travel distance and capillary pauses.
            // The trail follows the same curve as its bead, even after the splash ends.
            float3 runoff(float2 uv, float scale, float seed, float slide)
            {
                float2 grid = float2(scale,scale*.32);
                float2 field = uv*grid + seed;
                field.y += grain(float2(floor(field.x), seed+3.6));
                float2 id = floor(field);
                float2 p = frac(field)/float2(1,.32);
                float a = grain(id+seed);
                float b = grain(id.yx+float2(6.39,seed));
                float period = 2.9 + 3.3*b;
                float start = (a*a*1.85 + .03) + period*floor(max(0,_Runoff.y-a*a*1.85-.03)/period);
                float cycle = floor(start/period);
                float c = grain(id+float2(19.8+cycle,2.7));
                float age = (_Runoff.x-start)/period;
                float activity = smoothstep(.10,.37,grain(id+float2(1.43,cycle+seed)));
                slide *= smoothstep(.04,.74,c);
                float alive = smoothstep(0,.038,age)*(1-smoothstep(.71,1,age));
                float size = (.041+.109*c*c)*lerp(.56,1,smoothstep(0,.26,age));
                float fall = (.52*smoothstep(.06+.25*b,.39+.12*b,age)
                           + .48*smoothstep(.48+.08*a,.84,age))*slide*_Runoff.z;
                float height = .32 + (2.47-1.96*slide)*b + 1.96*slide;
                float distance = fall*(.84+1.06*c);
                float dy = p.y-height+distance;
                float dx = p.x - (.21+.58*grain(id.yx+float2(27.4,cycle))) + .027*sin(6*p.y+27*b)+.01*sin(17*p.y+51*b);
                float2 q = float2(dx,dy)/size;
                q.x *= 1+.25*smoothstep(0,1,q.y);
                q.y *= 1-.36*slide*smoothstep(-.6,1.1,q.y);
                float d = length(q);
                float wick = smoothstep(.0,.12,dy)*(1-smoothstep(distance,distance+.045,dy));
                float width = size*(.09+.24*pow(.5+.5*sin(21*p.y+34*c),4));
                float streak = wick*(1-smoothstep(width*.3,width+.01,abs(dx)))*saturate(1.04-dy*.4);
                float bead = 1-smoothstep(.80,1.05,d);
                float rim = 1-smoothstep(.02,.24,abs(d-.87));
                float2 spec = float2(-.31,.43)+_LightBearing.xy*.17;
                float glint = 1-smoothstep(.04,.28,length(q-spec));
                float edge = smoothstep(-.3,.81,q.y)*rim;
                float crust = (rim*.42+streak)*smoothstep(.0,.14,age)*(.35+.65*(1-smoothstep(.82,1.2,age)));
                return activity*float3((bead*.48+streak*.32)*alive, (edge*.56+glint+streak*.13)*alive, crust);
            }

            half4 glass(float2 uv)
            {
                float2 xy=uv*2-1;
                float edge=smoothstep(.50,.94,length(xy*float2(.98,1)));
                float2 d=(uv-(.52+_LightBearing.xy*float2(.38,.42)))*float2(1.4,1);
                float highlight=saturate(max(_Incident.r,max(_Incident.g,_Incident.b)))*
                                smoothstep(-.18,.65,_LightBearing.z)*_Reflection;
                float halo=(exp(-dot(d,d)*19)+exp(-abs(d.y)*90-abs(d.x)*9))*.043*highlight;

                float grime=wipeMark(uv,float2(.855,.68),float2(.15,.067),-.23)
                           +wipeMark(uv,float2(.13,.32),float2(.13,.072),.30)
                           +wipeMark(uv,float2(.66,.91),float2(.14,.049),.09);

                float2 grooves=scrape(uv,float2(.771,.716),float2(.917,.668),.009,.00065)
                             +scrape(uv,float2(.81,.694),float2(.899,.665),.003,.00042)
                             +scrape(uv,float2(.856,.635),float2(.884,.706),-.0015,.00052)
                             +scrape(uv,float2(.058,.361),float2(.155,.406),-.005,.00073)
                             +scrape(uv,float2(.078,.374),float2(.121,.398),-.002,.00042)
                             +scrape(uv,float2(.318,.886),float2(.402,.868),.003,.00052);
                float2 cell=uv*float2(16,12), id=floor(cell), pos=frac(cell)-.5;
                float seed=grain(id);
                float fineDistance=pos.y-pos.x*(seed-.53)-.08*pos.x*pos.x;
                float aa=max(.003,fwidth(fineDistance));
                float fine=(1-smoothstep(0,.009+aa*.6,abs(fineDistance)))*
                           (1-smoothstep(.025,.28,abs(pos.x)))*step(.77,seed)*edge;
                float mottling=.64+.36*noise2(uv*145);
                float dark=.006+.17*grime+.22*saturate(grooves.x)*mottling+.032*fine;
                float sheen=halo+(.045+.09*highlight)*grime+
                           (.14+.13*highlight)*saturate(grooves.y)*mottling+.055*fine;
                float alpha=dark+sheen;
                return half4((float3(.052,.061,.065)*dark+float3(.86,.87,.84)*sheen)/max(alpha,.001),saturate(alpha));
            }
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                #if defined(VISOR_SKIRT)
                // Extend the exterior row past the frustum, preserving the seal's inner seam.
                float2 ndc = o.pos.xy / o.pos.w;
                if (max(abs(ndc.x),abs(ndc.y)) > 1.13) o.pos.xy *= 3.0;
                #endif
                #if defined(VISOR_RIM)
                o.section=mul(_MeshToAperture,v.vertex).xy;
                #else
                o.section=0;
                #endif
                o.screen = ComputeScreenPos(o.pos);
                o.normal = mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal));
                return o;
            }
            // Connected fracture segments with a dark core and a narrow reflective lip.
            float fissure(float2 p, float2 a, float2 b)
            {
                float2 d = b-a;
                return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
            }
            float2 splinter(float2 p, float severity)
            {
                float2 a=float2(0,0), b=float2(.044,.015), c=float2(.063,.01);
                float2 d=float2(.084,.034), e=float2(.123,.042);
                float dist=min(fissure(p,a,b), fissure(p,b,c));
                dist=min(dist,min(fissure(p,c,d),fissure(p,d,e)));
                dist=min(dist,fissure(p,b,float2(.059,.043)));
                dist=min(dist,fissure(p,c,float2(.096,-.013)));
                dist=min(dist,fissure(p,d,float2(.094,.067)));
                float mask = smoothstep(0,.11,severity)*(1-smoothstep(.12*severity,.12*severity+.018,p.x));
                float width = max(1.0/_ScreenParams.y,.00072);
                return mask*(1-smoothstep(width*.25,width*1.12,abs(dist-float2(0,width*1.31))));
            }
            half4 frag(v2f i) : SV_Target
            {
                #if defined(VISOR_GLASS)
                float2 pos = i.screen.xy/i.screen.w;
                half4 lens = glass(pos);
                // Two scales of spray. Wet highlights dry before the etched residue.
                float rim = smoothstep(.48, .90, length((pos - .5) * 2));
                if (_ExposureFX.y > 0 && rim > 0)
                {
                    float2 uv = pos*float2(_ScreenParams.x/_ScreenParams.y,1);
                    float3 drops = runoff(uv,10.5,_Runoff.w,1) + runoff(uv,23.1,_Runoff.w+7.81,.12);
                    float film = drops.x*rim*_ExposureFX.x;
                    float shine = drops.y*rim*_ExposureFX.x;
                    float dry = drops.z*rim*.19*_ExposureFX.y;
                    float opacity = saturate(film+shine+dry);
                    float3 tint = film*float3(.13,.18,.052) + shine*float3(.89,1,.68) + dry*float3(.61,.62,.29);
                    lens.rgb = (lens.rgb*lens.a*(1-opacity)+tint) / max(.001,lens.a*(1-opacity)+opacity);
                    lens.a = saturate(lens.a*(1-opacity)+opacity);
                }
                if (_ExposureFX.w > .001 && pos.y < .33)
                {
                    float2 q = float2(abs(pos.x-.5),pos.y);
                    float cloud = noise2(pos*13)*.68 + noise2(pos*42)*.32;
                    float border = q.y + 1.17*abs(q.x-.214) + .086*(cloud-.5);
                    float mist = .29*_ExposureFX.w * (1-smoothstep(.02,.32,border)) * (.55+.64*cloud);
                    lens.rgb = (lens.rgb*lens.a + mist*float3(.77,.86,.87))/max(.001,lens.a+mist);
                    lens.a = saturate(lens.a+mist);
                }
                if (_Fracture > 0 && rim > .5)
                {
                    float2 aspect=float2(_ScreenParams.x/_ScreenParams.y,1);
                    float2 split=splinter((pos-float2(.012,.412))*aspect,_Fracture);
                    float2 rightCrack=(float2(.988,.63)-pos)*aspect;
                    rightCrack.y=rightCrack.x*.24-rightCrack.y*.79;
                    split+=splinter(rightCrack,saturate((_Fracture-.27)*1.38));
                    split+=splinter((float2(.612,.997)-pos).yx*aspect.yx,saturate((_Fracture-.65)*2.8));
                    float shade=split.x*.79, edge=split.y*.39;
                    float opacity=saturate(shade+edge);
                    float3 tint=shade*float3(.01,.014,.022)+edge*float3(.93,.96,1);
                    lens.rgb=(lens.rgb*lens.a*(1-opacity)+tint)/max(.001,lens.a*(1-opacity)+opacity);
                    lens.a=saturate(lens.a*(1-opacity)+opacity);
                }
                float bruise = rim*rim*_ExposureFX.z*.35;
                lens.rgb = (lens.rgb*lens.a + bruise*float3(.35,.025,.01))/max(.001,lens.a+bruise);
                lens.a = saturate(lens.a+bruise);
                if (_Boot > 0 && _Boot < 1)
                {
                    float t = 1.15 * _Boot - .08;
                    float sweep = 1 - smoothstep(.001,.03,abs(pos.y-t));
                    float dark = smoothstep(t-.06,t+.06,pos.y);
                    lens.rgb = lerp(lens.rgb, float3(.005,.018,.035), dark);
                    lens.rgb += float3(.05,.43,.51)*sweep;
                    lens.a = saturate(lens.a + dark*.56 + sweep*.43);
                }
                return lens;
                #endif
                float3 n = normalize(i.normal);
                if (n.z < 0) n = -n;
                float2 eye = i.screen.xy / i.screen.w * 2 - 1;
                float2 uv = abs(eye);
                float radius = pow(pow(uv.x,3.0)+pow(uv.y,3.0),1.0/3.0);
                float recess = smoothstep(.90,1.14,radius);
                float lipDistance = (radius-.965)*50;
                float lip = exp(-lipDistance*lipDistance);
                float3 bevel = normalize(float3(-eye.x,-eye.y,.38));
                float3 inward = normalize(bevel + n*.3);
                // Incoming directions are in camera space (+Z through the glass).
                float facing = saturate(dot(inward,_LightBearing));
                float fillFacing = saturate(dot(inward,_FillBearing));
                float3 direct = facing*_Incident.rgb + fillFacing*_FillIncident.rgb;
                float3 ambient = .095 + min(_RoomLight.rgb,1)*.38;
                float3 finish = _Color.rgb*(ambient*(1-.52*recess) +
                    direct*(.60+.48*lip)*(1-_EdgeShade*recess));
                finish += (.065*lip+.009)*(pow(facing,5)*_Incident.rgb + pow(fillFacing,5)*_FillIncident.rgb);
                float coverage=1;
                #if defined(VISOR_RIM)
                // Cut the seal just inside its bevel with analytic pixel coverage.
                // These exponents match the asymmetric superellipse in the FBX.
                float2 q=abs(i.section);
                float contour=pow(q.x,2.0/.70)+pow(q.y,2.0/.64)-1;
                float pixel=max(fwidth(contour),.0001);
                coverage=smoothstep(-.62*pixel,.62*pixel,contour);
                #endif
                return half4(finish, _Color.a*coverage);
            }
            ENDHLSL
        }
    }
}
