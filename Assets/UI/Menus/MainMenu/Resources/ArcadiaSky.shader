Shader "Silent Suns/UI/Arcadia sky"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sky", 2D) = "white" {}
        [Toggle] _PlanetOnly ("Transparent instrument globe", Float) = 0
        _Seconds ("Flight time", Float) = 0
        _Record ("Contact", Float) = -1
        _Springs ("Acid springs", Float) = 0
        _Tint ("Planet palette", Color) = (0.3,0.65,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Seconds, _Record, _Springs, _PlanetOnly;
            float4 _Tint;
            struct Vertex { float4 pos: SV_POSITION; float2 uv: TEXCOORD0; float alpha: TEXCOORD1; };
            Vertex vert(appdata_full v)
            {
                Vertex o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.alpha = v.color.a;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1051,.1031,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }

            float3 globe(float2 p, float3 sky)
            {
                float r = length(p);
                float3 tint = _Tint.rgb;
                float angle = atan2(p.y, p.x);
                if (r > 1)
                {
                    float scale = step(.94,cos(60*angle));
                    float rule = 1-smoothstep(.003,.012,abs(r-1.136));
                    float tick = scale * step(abs(r-1.136),.032);
                    float arc = step(.965,cos(angle*4)) * step(abs(r-1.21),.009);
                    return sky + tint * (.34*exp(-15*(r-1)) + .23*rule + .5*tick) + arc*float3(.81,.57,.26);
                }
                float z = sqrt(saturate(1-r*r));
                float3 normal = float3(p,z);
                float sun = saturate(dot(normal,normalize(float3(-.84,-.45,.36))));
                // Two layers rotate at different rates. A smooth seam at the limb is hidden by the atmosphere.
                float2 uv = float2(atan2(p.x,max(.001,z)) + _Record * .37 + _Seconds*.14, p.y);
                float turbulence = noise(uv*3) + .42*noise(uv*8) + .23*noise(uv*19);
                float terrain = noise(uv*5 + turbulence*1.9) + .22*noise(uv*23);
                float fog = noise(uv*float2(6,19) + float2(_Seconds*.125,turbulence*3));
                float highlands = smoothstep(.48,.73,terrain);
                float bands = .5+.5*sin(uv.y*32 + turbulence*4);
                float tone = lerp(highlands,bands,step(.5,frac(_Record*.37)));
                float3 ground = tint*(.19+tone*.61) + .1*highlands;
                float3 clouds = lerp(ground, float3(.92,.88,.79),smoothstep(.56,.95,fog)*.81);
                if (_Springs > .5)
                {
                    // Acheron: teal springs, sulfur terraces, iron-stained crust and steam.
                    float shore = smoothstep(.35,.51,terrain);
                    float3 pools = lerp(float3(.01,.15,.16),float3(.07,.68,.53),shore);
                    float3 crust = lerp(float3(.95,.73,.18),float3(.64,.18,.041),smoothstep(.54,.84,terrain));
                    float terraces = floor(saturate(terrain)*14)/14;
                    float3 minerals = lerp(pools,crust*(1.17-.38*terraces),smoothstep(.49,.54,terrain));
                    clouds = lerp(minerals, float3(.95,.94,.76),.78*smoothstep(.48,.91,fog));
                }
                float3 color = float3(.003,.007,.026) + clouds*(.032+sun*sun);
                color += tint * (pow(r,8)*(.15+.55*sun)) + pow(r,42)*(.06+.75*sun);
                return floor(saturate(color)*62 + .5)/62;
            }

            float3 stars(float2 px)
            {
                float2 cell = floor(px / 48);
                float phase = hash(cell);
                float2 d = abs(fmod(px,48)-floor(9+30*float2(phase,hash(cell+23))));
                float size = 1.5+3.5*pow(.5+.5*sin(_Seconds*(1.7+phase)+39*phase),4);
                float flare = saturate(1-d.x-d.y/size) + saturate(1-d.y-1.5*d.x/size);
                float3 light = step(.78,phase)*flare*float3(.56,.74,.99)*size*.16;
                float time = fmod(_Seconds+6.1,7.5);
                float2 trail = px - float2(631-172*time,80+66*time);
                float tail = saturate(1-abs(trail.y+trail.x*(66.0/172.0)))*step(0,trail.x)*saturate(1-trail.x/41);
                return light + float3(.72,.86,1)*tail*tail*smoothstep(0,.25,time)*(1-smoothstep(.65,1.1,time));
            }

            // Ordered dithering in display space, locked to the source pixels.
            // The monitor handles the CRT beam separately, after the type is composited.
            float3 indexedArt(float3 c, float2 p)
            {
                float2 a = fmod(p,2);
                float2 b = fmod(floor(p*.5),2);
                float d = (4*(2*abs(a.x-a.y)+a.y) + 2*abs(b.x-b.y)+b.y+.5)/16;
                float3 levels = float3(10,12,14);
                float3 q = floor(sqrt(saturate(c))*levels + lerp(.5,d,.77)) / levels;
                return q*q;
            }

            float4 frag(Vertex i) : SV_Target
            {
                float2 px = floor(float2(i.uv.x,1-i.uv.y)*float2(640,360));
                float3 sky = tex2D(_MainTex,i.uv).rgb;
                // The original recording's intensity selects phosphor brightness.
                if (_Record < -1.5)
                {
                    float level = pow(saturate(max(sky.x,max(sky.y,sky.z))),.34);
                    float2 ticks = abs(frac(i.uv*float2(10,4)+.5)-.5);
                    float grid = max(step(ticks.x,.009),step(ticks.y,.012));
                    float3 ink = float3(.002,.006,.019) + grid*float3(.006,.022,.035);
                    ink += lerp(float3(.11,.61,1),float3(1,.73,.3),smoothstep(.66,1,level))*level;
                    return float4(ink,i.alpha);
                }
                if (_Record >= 0)
                {
                    float2 p = (px-float2(150,165))/76;
                    p = mul(float2x2(.975,-.222,.222,.975),p);
                    if (_PlanetOnly > .5)
                    {
                        float r = length(p);
                        if (r > 1.32) return 0;
                        float3 art = globe(p, float3(0,0,0));
                        if (r <= 1) return float4(indexedArt(art,px),i.alpha);
                        // Only the halo and engraved markings cover the instrument's own glass.
                        float coverage = max(art.r,max(art.g,art.b));
                        return float4(art/max(coverage,.00001),i.alpha*coverage*(1-smoothstep(1.23,1.32,r)));
                    }
                    float3 field = float3(.0025,.004,.114) + .018*sky;
                    if (px.x >= 24 && px.x < 276 && px.y > 54 && px.y < 299)
                        field = float3(.001,.003,.029) + .057*sky;
                    field += .65*stars(px) * (1-smoothstep(198,312,px.x)) * smoothstep(53,85,px.y) * (1-smoothstep(246,284,px.y));
                    return float4(indexedArt(globe(p,field),px),i.alpha);
                }

                float horizon = 225+.00049*(px.x-310)*(px.x-310)-px.y;
                float t = smoothstep(0,4.8,_Seconds);
                float2 d = px-float2(408-12*t,248-30*t-1.7*sin(_Seconds*.63));
                float r = length(d);
                float3 dawn = float3(1,.49,.16)*exp(-r*.044) + float3(.27,.13,.047)*exp(-r*.015);
                dawn += float3(1,.85,.51)*step(r,16);
                dawn += float3(.32,.23,.15)*(exp(-abs(d.x)*1.25-abs(d.y)*.04)+exp(-abs(d.y)*.63-abs(d.x)*.011));
                sky += (stars(px)*smoothstep(12,30,horizon)+dawn*smoothstep(-.5,1.5,horizon))*(.37+.63*t);
                sky += float3(.001,.001,.019);
                return float4(indexedArt(sky,px),i.alpha);
            }
            ENDCG
        }
    }
}
