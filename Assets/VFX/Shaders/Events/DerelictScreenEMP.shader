Shader "Silent Suns/Screen EMP"
{
 Properties { _MainTex("Screen",2D)="black"{} _Age("Age",Float)=0 _Strength("Strength",Float)=0 _Seed("Seed",Float)=0 _Threat("Threat",Float)=0 _MessageTex("Message",2D)="black"{} _Message("Message",Float)=0 _MessageAge("Message age",Float)=0 }
 SubShader { Pass {
 ZTest Always ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex, _MessageTex;
 float _Age,_Strength,_Seed,_Threat,_Message,_MessageAge;
 float noise(float2 p) { return frac(sin(dot(p,float2(127.1,311.7))+_Seed)*43758.5453); }
 half4 frag(v2f_img i):SV_Target {
  float2 uv=i.uv;
  float roll=frac(uv.y+_Age*.18+_Seed*.13);
  float band=exp(-pow((roll-.5)/.035,2));
  float row=floor(uv.y*64);
  float tick=floor(_Age*9);
  float tear=(noise(float2(row,tick))-.5)*(.025+_Strength*.12);
  float broadRow=floor(uv.y*12);
  float rupture=step(.73,noise(float2(broadRow,floor(_Age*7))))*_Strength;
  float drag=band*(.035+_Strength*.14)+rupture*sin(_Age*4+broadRow)*.095;
  float2 bent=float2(frac(uv.x+tear+drag),frac(uv.y+_Age*.035));
  half3 image=tex2D(_MainTex,bent).rgb;
  half3 ghost=tex2D(_MainTex,frac(bent+float2(.018+band*.08,.006))).rgb;
  float scan=.35+.65*step(.38,frac(uv.y*90));
  float grit=noise(floor(uv*float2(240,120))+tick)*(.035+rupture*.12);
  // Coherent scan fragments linger between waves instead of filling the screen with white noise.
  float cells=noise(float2(floor(uv.x*28),floor(uv.y*18)));
  float marks=step(.73,cells)*step(.32,frac(uv.x*28))*step(.7,frac(uv.y*18));
  float trace=exp(-pow((uv.y-(.5+.015*sin(uv.x*19+_Age*.8)))/.006,2));
  float dropout=smoothstep(.04,.12,abs(roll-.58));
  half3 phosphor=lerp(half3(.18,.34,.36),half3(.42,.15,.12),_Threat*_Strength*.55);
  half3 c=(image*.25+ghost*.15)*dropout;
  c+=phosphor*(grit+marks*(.25+band*.9+rupture*.25)+band*.4+trace*.18);
  float comb=step(.78,frac(uv.y*32+_Age*.27))*rupture;
  c+=phosphor*comb*.22;
  // Words occupy different rows and overlap only briefly inside the interference.
  float2 messageUV=uv+float2(tear*.04+drag*.025,0);
  float wordDelay=uv.y>.64?0:(uv.y>.4?.18:.36);
  float local=_MessageAge-wordDelay;
  float reveal=smoothstep(0,.09,local)*(1-smoothstep(.65,.85,local));
  float scar=lerp(.7,1,step(.2,noise(float2(floor(uv.y*90),floor(_Age*12)))));
  float message=tex2D(_MessageTex,messageUV).r*_Message*reveal*scar;
  c=c*scan+half3(.7,.83,.8)*message*1.05*(.7+.3*scan);
  float edge=smoothstep(0,.06,uv.x)*smoothstep(0,.06,1-uv.x)*smoothstep(0,.06,uv.y)*smoothstep(0,.06,1-uv.y);
  return half4(c*edge*_Strength,1);
 }
 ENDHLSL
 } }
}
