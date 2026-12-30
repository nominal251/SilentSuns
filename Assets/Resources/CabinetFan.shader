Shader "Silent Suns/Cabinet fan"
{
    SubShader
    {
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4x4 _ToCabinet;
            float _Phase, _Light;
            struct Varyings { float4 pos : SV_POSITION; float2 local : TEXCOORD0; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = mul(_ToCabinet, mul(unity_ObjectToWorld, v.vertex)).xy;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // Two recessed impellers per grille, visible only through the existing slits.
                float2 p = (abs(i.local) - float2(.3244, .2502));
                p.y = abs(p.y) - .030;
                p /= .025;
                float r = length(p);
                float sweep = sin(5*atan2(p.y, p.x+.0001) + 2.7*r - _Phase);
                float blade = smoothstep(-.25,.35,sweep) * (1-smoothstep(.85,1,r));
                float metal = max(blade,1-smoothstep(.17,.24,r));
                return half4((.003 + _Light * (.005 + .043*metal))*half3(.82,.9,1),1);
            }
            ENDHLSL
        }
    }
}

