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
            #pragma multi_compile_local __ VISOR_GLASS VISOR_SKIRT
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float4 screen : TEXCOORD1; };
            half4 _Color;
            float3 _LightBearing;
            half _Reflection;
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
            half4 glass(float2 uv)
            {
                float2 xy=uv*2-1;
                float edge=smoothstep(.52,1.05,length(xy*float2(.94,.93)));
                float2 lightPos=float2(.52,.52)+_LightBearing.xy*float2(.38,.42);
                float2 d=(uv-lightPos)*float2(1.4,1);
                float highlight=saturate(max(_Incident.r,max(_Incident.g,_Incident.b)))*smoothstep(-.18,.65,_LightBearing.z)*_Reflection;
                float halo=exp(-dot(d,d)*19)*.054+exp(-abs(d.y)*90-abs(d.x)*9)*.054;
                float wipe=length((uv-float2(.18,-.46))*float2(.84,1.35));
                float smear=edge*(.5+.5*sin(wipe*150+sin(uv.x*28)*.6))*smoothstep(.2,.9,uv.x)*.017;
                float2 cell=uv*float2(13,10);
                float2 id=floor(cell);
                float2 local=frac(cell)-.5;
                float seed=grain(id);
                float grooveDistance=abs(local.y-local.x*(seed-.53)-.1*local.x*local.x);
                float abrasion=(1-smoothstep(.002,.014,grooveDistance))*(1-smoothstep(.08,.39,abs(local.x)));
                abrasion*=step(.74,seed)*edge*(.022+highlight*.08);
                float etch=smear+abrasion+halo*highlight;
                float shade=.008;
                float alpha=shade+etch;
                return half4((float3(.045,.077,.087)*shade+float3(.90,.83,.67)*etch)/max(.001,alpha),alpha);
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
                o.screen = ComputeScreenPos(o.pos);
                o.normal = mul((float3x3)UNITY_MATRIX_V,UnityObjectToWorldNormal(v.normal));
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                #if defined(VISOR_GLASS)
                return glass(i.screen.xy/i.screen.w);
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
                return half4(finish, _Color.a);
            }
            ENDHLSL
        }
    }
}
