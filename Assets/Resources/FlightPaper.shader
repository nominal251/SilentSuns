Shader "SilentSuns/FlightPaper"
{
    Properties
    {
        _MainTex ("UI",2D)="white" {}
        _Binding ("Layer",Float)=0
        _Spread ("Open spread",Float)=0
        _Progress ("Page stack balance",Range(0,1))=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            v2f vert(appdata_full v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;o.tint=v.color;return o; }
            float _Binding, _Spread, _Progress;

            float hash(float2 p) {
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 p) {
                float2 q=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);
            }
            float box(float2 p,float2 b,float r){
                float2 d=abs(p)-b+r;
                return length(max(d,0))+min(max(d.x,d.y),0)-r;
            }
            float inside(float d){return 1-smoothstep(-.66,.66,d);}
            float bell(float x){return exp2(-x*x);}

            // Cloth over board, rounded piping, recessed stitch and worn thread.
            float4 boards(float2 p, float grit) {
                float d=box(p,float2(638,418),21);
                float4 c=float4(.03,.022,.017,.64*exp(-max(0.,d+min(p.y,0)*.014)*.14));
                if(d>1) return c;
                float seam=abs(d+8);
                float2 weave=p*float2(2.19,2.37);
                float thread=sin(weave.x)*cos(weave.y);
                float abrasion=noise(.081*p)+.35*grit+.14*thread;
                float3 cover=float3(.112,.188,.194)+.058*thread+.065*grit+.047*abrasion;
                cover+=float3(.34,.255,.14)*smoothstep(.52,.97,abrasion)*bell((d+3)/5);
                cover*=.55+.45*smoothstep(0,5,-d);
                cover+=.16*bell((d+3)*.91)-.07*bell(seam*.45);
                float stitch=length(float2(seam,max(0.,abs(frac((abs(p.x)+abs(p.y))/7)-.5)*7-1.84)));
                cover+=float3(.46,.381,.272)*inside(stitch-.58)*(.8+.25*grit);
                cover*=.38+.62*smoothstep(2,15,abs(p.x));
                return lerp(c,float4(cover,1),inside(d));
            }

            // The rings sit above the page. Their shadows fall away from the
            // upper left light and widen towards the crown of each loop.
            float4 rings(float2 p) {
                if(abs(p.x)>52 || abs(p.y)>362) return 0;
                float row=floor(p.y/42+.5);
                float jitter=hash(float2(row,13))-.5;
                float t=p.y-row*42;
                float x=abs(p.x);
                float lift=saturate(1-x*x/729.);
                float2 hole=float2(x-25-jitter,t-.8*jitter);
                float r=length(hole*float2(.95,1));
                float arc=t-6.4*lift-p.x*(.025+.035*jitter);
                float shade=box(float2(p.x-4*lift,arc+12*lift+1),float2(26,3.1),3);
                float4 c=float4(.077,.047,.027,.55*exp2(-max(0.,shade)/(.88+lift*3.8)));
                c.a=max(c.a,.32*bell(r/13));
                float rim=r+.45*(hash(floor(p*1.7))-.5);
                float3 edge=lerp(float3(.52,.407,.27),float3(1,.94,.77),saturate(.48-hole.y*.09));
                c=lerp(c,float4(edge,1),inside(rim-10.2));
                float inner=length(hole+float2(.2,1.1));
                float3 recess=float3(.049,.037,.028)+float3(.26,.21,.159)*smoothstep(5,9,inner);
                c=lerp(c,float4(recess,1),inside(rim-8.45));
                float rod=box(float2(p.x,arc),float2(28.3,3.48),3.3);
                float shine=arc-1.12+.52*sin(p.x*.18)+jitter*.46;
                float spec=.205+.68*bell((p.x+13)/6.3)+.36*bell((p.x-16)/3.3);
                float metal=.114+.16*bell((arc-1.1)*.58)+.17*bell((arc+2.42)*2);
                metal+=spec*(.42*bell(shine*.7)+.76*bell(shine*2.5))+.028*hash(floor(p));
                metal*=.38+.62*smoothstep(0,6,28-x);
                return lerp(c,float4(float3(1,.966,.88)*metal,1),inside(rod));
            }

            // Dyed cloth tape with a folded lip, scuffed pigment and a cast shadow.
            float4 tab(float2 uv, float4 tint) {
                bool top=_Binding>2.5;
                float2 b=top ? float2(45.5,19) : float2(33.5,42);
                float2 q=(uv-.5)*2*b;
                float grain=hash(floor(q*1.6))-.5;
                float d=box(q+float2(1,-2),b-float2(4,6),4)+grain*.94;
                float fold=top ? q.y+8 : q.x+19;
                float rib=.56*sin(q.x*2.2)+.44*sin(q.y*2.55);
                float4 c=float4(.024,.014,.008,.56*inside(box(q-float2(2,-2),b-float2(3,5),5)));
                float v=.94+.083*rib+.165*grain+.1*noise(q*.16);
                v-=.35*bell(fold/2.1)+.24*bell(d+1.7);
                v+=.25*bell((fold-2.7)/1.6)+.28*bell(d+.4);
                float fray=smoothstep(-3,0,d)*saturate(.44+grain);
                float3 dye=tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                dye=LinearToGammaSpace(dye);
                #endif
                return lerp(c,float4(dye*v+fray*float3(.53,.44,.28),1),inside(d))*float4(1,1,1,tint.a);
            }

            float4 stock(float2 p) {
                float x=abs(p.x);
                float side=step(0,p.x);
                float depth=lerp(_Progress,1-_Progress,side);
                float seed=2*_Spread+side;
                float2 q=p+seed*float2(131.8,29.7);
                float grit=hash(floor(q*1.37))-.5;
                // Outer edge sags a little. Each stack gets thicker towards
                // its cover as the reader moves through the notebook.
                float curl=bell((x-89)*.011);
                float wave=sin(p.y*.024+seed)*.55+sin(p.y*.053)*.27;
                float2 leaf=float2(x+wave,p.y-2.8-.005*(310-x)-curl*3);
                float2 pageSize=float2(302,387+3*curl);
                float2 center=float2(310,0);
                float d=box(leaf-center,pageSize,6)+grit*.55;
                float corner=(612-x)+(leaf.y+387);
                float fold=(side==1 ? (seed==1 ? 42:27+14*hash(seed.xx)) : 0);
                bool bent=side==1 && fmod(_Spread,3)!=1;
                float foldDist=corner-fold;
                float cut=bent ? max(d,-foldDist*.707) : d;
                float4 c;
                if(cut> -1) {
                    c=boards(p,grit);
                    float stack=4+8*depth;
                    float2 under=float2(x,p.y+1+stack*.26);
                    float base=box(under-float2(312+stack*.27,0),float2(306+stack*.56,391+stack*.37),9);
                    c.rgb*=1-.67*exp(-max(base,0)*.24);
                    if(base<1) {
                        float n=base+.39*wave+.55*sin(x*.029+base*.26)+.24*grit;
                        float edge=.69+.094*sin(n*3.6)+.056*sin(n*5.3)+grit*.108;
                        edge+=.097*bell(n+1.6)-.12*bell(n+.19);
                        edge*=.61+.39*smoothstep(0,4,cut);
                        if(bent && foldDist<0 && d<0)edge=lerp(edge,.81,.82*smoothstep(0,6,-d));
                        c=lerp(c,float4(float3(1,.923,.775)*edge,1),inside(base));
                    }
                    if(cut>1)return c;
                }
                else c=0;
                // Paper tooth, tiny fibres and broad uneven areas in the pulp.
                float wash=noise(q*.011);
                float fibre=noise(q*float2(.15,.68));
                float grain=noise(q*.19);
                float pulp=.47*wash+.33*noise(q*.045)+.2*grain;
                float rough=grit*.061+(pulp-.5)*.113+.034*(fibre-.5);
                rough-=.111*smoothstep(.81,.98,.64*fibre+.36*grain);
                float edge=smoothstep(-48,0,d);
                float wear=edge*(.22+.76*wash+.27*grain);
                float scuff=smoothstep(.52,.89,grain*.58+pulp*.42+grit*.26)*edge;
                float3 col=float3(.961,.931,.852)+rough-float3(.104,.148,.208)*wear;
                col-=scuff*float3(.127,.146,.151);
                // Darken the gutter and roll off the light on the far side.
                float v=.982+.029*p.y/390-.03*p.x/612;
                v-=.41*exp(-x*.025)+.22*exp(-x*.090);
                v+=.061*curl-.068*smoothstep(515,624,x);
                v-=.09*bell((x-575)/27)*smoothstep(222,415,-p.y);
                v+=.041*bell((x-602)/10);
                v+=.025*bell((p.y-368)/9)-.062*bell((p.y+374)/11);
                // Shallow wrinkles beginning at the binding and at thumb level.
                float crease=p.y+235+side*40+(612-x)*.57+3*wash;
                v+=.055*(bell(crease/3)-bell((crease+5)/4))*smoothstep(475,615,x);
                float wrinkle=sin((p.y+.053*x+3*wash)*.149);
                v+=wrinkle*.039*bell((x-25)/42);
                // A partial dried tide mark on the first leaf, outside the notes.
                if(seed==0){
                    float stain=length((p-float2(-623,-268))*float2(1.23,.96))+3*pulp-86;
                    col-=float3(.102,.153,.177)*(bell(stain*.42)+.31*inside(stain))*(.13+.81*grain);
                }
                if(bent){
                    float k=foldDist+.56*grain;
                    v+=.08*bell((k-2)/1.6)-.1*bell(k/1.8);
                    float flap=max(612-x,leaf.y+387)-fold;
                    float occlusion=exp(-max(flap,0)*.27);
                    v-=.24*occlusion*smoothstep(0,8,-d);
                    if(flap<0) {
                        float light=.77+.23*bell((k-7)/11)+.036*grit;
                        col=float3(1,.947,.823)*light;
                        v=1-.18*bell(flap*.73);
                    }
                }
                return lerp(c,float4(col*v,1),inside(cut));
            }

            float4 frag(v2f i):SV_Target
            {
                float2 p=(i.uv-.5)*float2(1312,854);
                float4 c;
                if(_Binding>3.5){
                    float2 uv=i.uv;
                    return float4(.018,.012,.009,i.tint.a*exp(-uv.x*4.1)*smoothstep(0,.05,min(uv.y,1-uv.y)));
                }
                if(_Binding>1.5)c=tab(i.uv,i.tint);
                else if(_Binding>.5)c=rings(p);
                else c=stock(p);
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb=GammaToLinearSpace(c.rgb);
                #endif
                return _Binding>1.5 ? c : c*i.tint;
            }
            ENDCG
        }
    }
}
