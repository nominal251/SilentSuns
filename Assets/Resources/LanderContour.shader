Shader "SilentSuns/LanderContour"
{
    Properties { [PerRendererData] _MainTex ("Terrain",2D) = "black" {} }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"}
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Profiles, _Footprint;
            float _SiteRadius, _HasFootprint;
            float _Span, _Datum, _Flash;
            float4 _Plot, _Flight, _Gate, _Axis;
            float4 _Openings[6], _Axes[5], _Planes[6];
            float2 _Nose;
            float _Crossing;
            float _PadRadius;
            struct V {float4 position:SV_POSITION; float2 uv:TEXCOORD0;};
            V vert(float4 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o; o.position=UnityObjectToClipPos(p); o.uv=uv; return o;
            }
            float stroke(float d,float w) {return 1-smoothstep(w,w+.005,abs(d));}
            float clockAngle(float2 p){return frac(.25-atan2(p.y,p.x+.000001)/6.2831853);}
            float hash(float2 p)
            {
                float3 v=frac(p.xyx*float3(.1031,.1030,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            float noise(float2 p)
            {
                float2 cell=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                    lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
            }

            // Sample the radial profile also used to build the contact polygon.
            float aperture(float2 q,float4 opening,float2 axis,float index)
            {
                float2 d=q-opening.xy;
                float2 uv=float2(dot(d,axis),dot(d,float2(-axis.y,axis.x)))/opening.zw;
                float u=atan2(uv.y,uv.x+.000001)/6.2831853+.5/128;
                float rim=.5+tex2Dlod(_Profiles,float4(u,(index+.5)/6,0,0)).r;
                return (length(uv)-rim)*min(opening.z,opening.w);
            }

            float clouds(float2 q)
            {
                float2 f=q;
                float sum=0;
                [unroll] for(int i=0;i<4;i++)
                {
                    sum+=noise(f)*(.54*exp2(-i));
                    f=float2(1.69*f.x+1.24*f.y,1.69*f.y-1.24*f.x)+4.32;
                }
                return sum;
            }

            float3 atmosphere(float2 q,float layer,float gap,float time)
            {
                float high=step(layer,1.5);
                float2 flow=q+float2(.17,-.035)*time;
                float2 warp=flow+float2(.53,-.32)*clouds(flow*2.9);
                float mass=clouds(warp*3.7);
                float crest=clouds(warp*3.7+float2(.057,-.087))-mass;
                float light=saturate(.9*mass+crest*4+.13*noise(flow*19));
                light=floor(light*10)/10;
                float3 night=lerp(float3(.017,.105,.137),float3(.018,.027,.129),high);
                float3 mid=lerp(float3(.24,.54,.49),float3(.25,.23,.57),high);
                float3 day=lerp(float3(.98,.95,.67),float3(.56,.91,1),high);
                float3 col=lerp(night,mid,saturate(light*1.6));
                col=lerp(col,day,smoothstep(.42,.92,light));
                float fold=abs(frac(2.6*warp.y+.5*noise(q*12)+.18*noise(q*46)+.21*time)-.5);
                col+=day*high*(1-smoothstep(0,.019,fold))*.65*smoothstep(.36,.58,mass);
                col+=day*.39*(1-smoothstep(0,.17,gap));
                return col;
            }

            // Separate chunks of ejecta, with lit rims and crater pits.
            float3 asteroids(float2 q,float gap,float3 sky)
            {
                float2 v=q*2.95, tile=floor(v);
                float best=9, next=9, seed=0;
                float2 rel=0;
                [unroll] for(int y=-1;y<=1;y++)
                [unroll] for(int x=-1;x<=1;x++)
                {
                    float2 k=tile+float2(x,y);
                    float2 d=v-k-.14-.72*float2(hash(k),hash(k+4.95));
                    float sq=dot(d,d);
                    if(sq<best){next=best;best=sq;rel=d;seed=hash(k+21.24);}
                    else next=min(next,sq);
                }
                float grain=noise(v*4.8);
                float radius=.39+.25*seed+.18*(grain-.5);
                float edge=min(radius-sqrt(best),sqrt(next)-sqrt(best)-.066);
                float face=dot(rel,float2(-.68,.77));
                float l=floor(7*(.29+face+.21*grain+.16*seed+.13*noise(v*11)))/7;
                float3 body=lerp(float3(.081,.047,.078),float3(.83,.49,.26),saturate(l));
                float pit=length(rel+.14*float2(cos(seed*41),sin(seed*41)));
                if(pit<.14 && seed>.38)body*=pit<.11?.42:1.25;
                if(edge<.046)body=lerp(float3(.27,.105,.092),float3(1,.84,.52),smoothstep(-.17,.17,face));
                return edge>0 || gap<.034 ? body : sky*.53;
            }

            // Cell fractures and sloping faces stay locked to the moving shelf.
            float3 basalt(float2 q,float seed,float edge,float lip)
            {
                float2 fault=float2(.82*q.x+.57*q.y,.82*q.y-.57*q.x);
                float2 v=fault*float2(2.9,6.4)+seed*17;
                v+=float2(.34,.49)*(noise(q*6.5+seed)-.5);
                float2 id=floor(v), d=frac(v);
                float best=10, second=10, grain=0;
                float2 slope=0;
                [unroll] for(int y=-1;y<=1;y++)
                [unroll] for(int x=-1;x<=1;x++)
                {
                    float2 offset=float2(x,y);
                    float2 cell=id+offset;
                    float2 to=d-offset-.15-.70*float2(hash(cell),hash(cell+7.4));
                    float dist=dot(to,to);
                    if(dist<best)
                    {
                        second=best;
                        best=dist;
                        slope=to;
                        grain=hash(cell+11.8);
                    }
                    else second=min(second,dist);
                }
                float crack=sqrt(second)-sqrt(best);
                float light=.17+.56*grain+dot(slope,float2(-.55,.81));
                light+=.43*(noise(v*2.2)-.5)+.13*(noise(v*5.7)-.5);
                light+=.24*(1-smoothstep(0,.17,edge));
                light=floor(light*6)/6;
                float3 col=lerp(float3(.058,.032,.088),float3(.60,.236,.11),saturate(light));
                col=lerp(col,float3(.945,.58,.205),saturate((light-.67)*1.8));
                if(crack<.11 && slope.y>.12)col+=float3(.18,.105,.057);
                if(crack<.068)col*=.52;
                if(crack<.028)col*=.44;
                if(edge<lip*2.8)col=lerp(col,float3(.94,.47,.09),.53);
                if(edge<lip)col=float3(1,.855,.44);
                return col;
            }

            float gapDistance(float2 q,int n)
            {
                float d=aperture(q,_Openings[n],_Axes[n].xy,n);
                if(n==0)d=min(d,aperture(q,_Openings[5],_Axes[0].xy,5));
                return d;
            }

            // Fractured edges outside the flight envelope. Each shelf has its own bearing.
            float shelf(float2 q,int n)
            {
                float2 axis=_Axes[n].xy;
                float2 v=float2(dot(q,axis),dot(q,float2(-axis.y,axis.x)));
                float2 cut=abs(v+float2(.06,-.07));
                float d=max(max(cut.x*.72,cut.y),.64*(cut.x+cut.y));
                if(n==0)return 1.3-length(q)+.38*(noise(q*3.3)-.5);
                if(n<3)return 2.04-length(q)+.41*(noise(q*4.5)-.5);
                float broken=noise(floor(v*8)*.32+9*n);
                float lip=1.19+.48*broken-d;
                float shard=hash(floor(v*6)+n);
                if(lip<0 && lip>-.26 && shard>.85)
                    lip=.065-length(frac(v*6)-.5)*.166;
                return lip;
            }

            // Pixel plan view of the capsule, twin tanks, feet and dark canopy.
            float craft(float2 v)
            {
                float x=abs(v.x), y=v.y;
                float body=step(x,3)*step(-4,y)*step(y,8-1.32*x);
                float arms=step(x,6)*step(-2,y)*step(y,4-x);
                float tanks=step(abs(x-6),1)*step(-5,y)*step(y,2-abs(x-6));
                return max(max(body,arms),tanks);
            }
            float4 frag(V i):SV_Target
            {
                float2 p=(i.uv-.5)*2.22;
                float r=length(p), arc=clockAngle(p);
                float t=_Flight.w;
                float3 bg=float3(.009,.021,.085), ink=float3(.88,.94,1);
                float3 aqua=float3(.28,.98,.81), gold=float3(1,.71,.22);
                float3 cue=lerp(gold,aqua,_Gate.w);
                float2 ship=_Plot.xy, delta=p-ship;


                // Same world scale and origin for the surveyed ground and the
                // parked hull outline. The four brackets show steering tolerance.
                float2 pad=(p-_Planes[5].xy)*_Planes[5].z;
                float2 ground=pad*_SiteRadius;
                float h=tex2D(_MainTex,.5+ground/_Span).r-_Datum;
                float iso=h*1.7;
                float contour=1-smoothstep(.35,1.08,abs(frac(iso+.5)-.5)/max(.001,fwidth(iso)));
                float shade=clamp(.48+h*.14+(ddy(h)-ddx(h))*3,.1,1);
                float3 site=bg+float3(.055,.294,.282)*(shade+.55*contour);
                float2 grid=abs(frac(ground/5+.5)-.5);
                site+=float3(.034,.077,.10)*step(min(grid.x,grid.y),.014);
                float2 a=abs(pad);
                float footprint=tex2D(_Footprint,pad*.5+.5).a*_HasFootprint*step(max(a.x,a.y),1);
                // Extrude the real footprint by a couple of display pixels.
                float2 baseUV=pad*.5+.5;
                float shadeMask=tex2D(_Footprint,baseUV+float2(-.012,.019)).a*_HasFootprint;
                float deck=tex2D(_Footprint,baseUV+float2(.004,-.008)).a*_HasFootprint;
                site=lerp(site,float3(.013,.068,.12),shadeMask);
                site=lerp(site,lerp(float3(.63,.95,1),float3(.22,.62,.77),deck),saturate(footprint*1.45));
                float rim=length(pad)-_PadRadius;
                float angle=clockAngle(pad);
                float brackets=step(.65,frac(angle*4+.825));
                site+=lerp(gold,cue,_Gate.y)*(brackets*stroke(rim,.009)+.55*stroke(min(a.x,a.y),.003)*step(max(a.x,a.y),.13));
                site+=aqua*stroke(rim-.042,.013)*step(angle,_Gate.z)*_Gate.y;
                float2 stars=p*71;
                float dotStar=step(.976,hash(floor(stars)))*step(length(frac(stars)-.5),.14);
                float3 sky=float3(.005,.008,.036)+ink*dotStar;
                float3 c=lerp(sky,site,smoothstep(.86,1.51,_Gate.x));

                if(_Gate.y<.5)
                {
                    float depth=_Gate.x;
                    c*=lerp(.63+.37*r,1,smoothstep(4.6,5,depth));
                    float2 raster=(floor(p*186)+.5)/186;
                    // Project each successive opening behind the last one. At the
                    // crossing q == raster, identical to the collision plane.
                    float nearest=-1, gap=0, edge=0, zoom=0, wall=0, distanceBelow=0;
                    float2 local=0;
                    int first=(int)floor(depth);
                    [loop] for(int n=first;n<5;n++)
                    {
                        float4 plane=_Planes[n];
                        float z=plane.w;
                        if(z<-.218)continue;
                        float2 q=(raster-plane.xy)*plane.z+_Openings[n].xy;
                        float outer=shelf(q,n);
                        if(outer<0)continue;
                        float hole=gapDistance(q,n);
                        if(hole<0)
                        {
                            float thickness=(n<3 ? 0 : .115)*smoothstep(0,.34,abs(z)*plane.z);
                            float2 back=q+(raster-plane.xy)*thickness;
                            float behind=gapDistance(back,n);
                            if(behind<0)continue;
                            wall=saturate(-hole/max(.0001,behind-hole));
                        }
                        nearest=n;
                        edge=min(outer,hole);
                        local=q;
                        zoom=1/plane.z;
                        gap=hole;
                        distanceBelow=z;
                        break;
                    }
                    if(nearest>=0)
                    {
                        float lip=clamp(.009/zoom,.006,.046);
                        float3 rock;
                        if(nearest==0)rock=asteroids(local,gap,sky);
                        else if(nearest<3)rock=atmosphere(local,nearest,gap,depth*_Axis.w);
                        else if(nearest==3)
                        {
                            float wind=clouds(local*2.8);
                            float band=frac(8*local.y+6*wind+3*edge);
                            rock=lerp(float3(.24,.079,.056),float3(.96,.68,.32),wind+.22*band);
                            rock*=.66+.33*floor(band*5)/4;
                            if(band<.071)rock*=.56;
                            rock+=float3(.33,.18,.09)*(1-smoothstep(0,.17,edge));
                        }
                        else
                        {
                            float3 stone=basalt(local,nearest,edge,lip);
                            rock=stone*float3(.78,.86,1.04)+float3(.03,.017,.033);
                            float fault=abs(clouds(local*4)-.50);
                            rock+=float3(.21,.68,.53)*(1-smoothstep(.004,.021,fault))*smoothstep(.36,.65,noise(local*5));
                        }
                        float nearWeight=1-smoothstep(.59,1.32,distanceBelow);
                        float deep=smoothstep(1.13,2.02,distanceBelow);
                        float3 cool=lerp(float3(.06,.29,.38),float3(.035,.086,.21),deep);
                        float3 lit=lerp(float3(.38,.98,1),float3(.36,.60,1),deep);
                        float light=dot(rock,float3(.57,.33,.1));
                        rock=lerp(cool*(.28+1.07*light)+rock*.17,rock,nearWeight);
                        if(wall>0 && nearest>2)
                        {
                            float band=floor(wall*6);
                            float facing=noise(local*11+nearest);
                            rock=lerp(lerp(cool*.67,float3(.38,.139,.073),nearWeight),float3(.016,.022,.06),band*.19)*(.65+.52*facing);
                        }
                        else if(abs(gap)<lip)rock=lerp(lit,nearest<1 || nearest>=3 ? float3(1,.835,.48):float3(.77,.96,1),nearWeight);
                        c=lerp(c,rock,smoothstep(-.217,-.145,distanceBelow));
                    }
                    // A radial stream of fines accelerates towards the rim.
                    float sector=floor(arc*124);
                    float seed=hash(float2(sector,.37));
                    float reach=frac(seed+depth*(1.45+.86*seed));
                    float rr=.09+reach*reach;
                    float dash=step(abs(frac(arc*124)-.5),.093)*step(abs(r-rr),.072*rr+.006);
                    c+=float3(.58,.79,1)*dash*rr*step(.44,seed)*_Axis.w;
                }

                if(_Flash<0)
                {
                    float2 debris=p-_Axis.xy;
                    float ray=hash(floor(clockAngle(debris)*32).xx);
                    float blast=(1+_Flash)*(.18+.37*ray);
                    c+=gold*(-_Flash)*stroke(length(debris)-blast,.023)*_Axis.w;
                    c=lerp(c,float3(.98,.064,.02),-_Flash*(.06+.58*r*r));
                }
                float major=step(.891,frac(arc*12+.445));
                float minor=step(.78,frac(arc*60+.39));
                c=lerp(c,bg,step(1,r));
                c+=float3(.32,.52,.72)*(stroke(r-1,.005)+step(1.026,r)*max(major*step(r,1.091),minor*step(r,1.054)));
                c+=cue*stroke(r-1.006,.012)*step(arc,lerp(saturate(t/_Crossing),_Gate.z,_Gate.y));

                float2 right=float2(_Nose.y,-_Nose.x);
                float2 v=floor(float2(dot(delta,right),dot(delta,_Nose))*8/_Axis.z+.5);
                float2 thrust=float2(dot(_Plot.zw,right),dot(_Plot.zw,_Nose));
                float2 dx=float2(1,0);
                float x=abs(v.x), y=v.y;
                float outline=max(max(craft(v+dx),craft(v-dx)),max(craft(v+dx.yx),craft(v-dx.yx)));
                c=lerp(c,float3(.002,.004,.032),outline);
                float exhaust=step(abs(x-6),.5)*step(y,-6)*step(-6-floor(frac(17*_Gate.x)*2)-floor(2*length(thrust)),y);
                float jet=step(8,x)*step(x,8+floor(2*abs(thrust.x)))*step(v.x*thrust.x,-1)*step(abs(y+2),.5);
                float brake=step(8,abs(y))*step(abs(y),8+floor(2*abs(thrust.y)))*step(y*thrust.y, -1)*step(abs(x-2),.5);
                c=lerp(c,gold,max(brake,max(exhaust,jet))*(1-_Gate.z));
                float3 hull=ink;
                if(x<=2 && y<=4 && y>=2) hull=float3(.04,.105,.26);
                if(x<=1 && y==2) hull=float3(.2,.78,.95);
                if(x>=5 && (y==-2 || y==-3)) hull=float3(.96,.345,.09);
                if(x==3 || x==7 || y==-4) hull*=.66;
                // Polarised canopy and painted chevron distinguish the nose at CRT scale.
                if(y>=4 && y<=8-x && y>=6-x)hull=float3(1,.74,.12);
                if(y>=4 && y<6-x)hull=float3(.08,.18,.32);
                if(x<=2 && y<=-3)hull=float3(.13,.23,.36);
                // Bevel the leading edge and mark the actual crossing point.
                hull*=lerp(1.08,.77,step(0,v.x)*step(2,x));
                if(y==0 && x<=1 || x==0 && abs(y)<=1) hull=float3(.014,.07,.14);
                if(x==0 && y==0) hull=cue;
                c=lerp(c,hull,craft(v));
                return float4(c,1);
            }
            ENDHLSL
        }
    }
}


