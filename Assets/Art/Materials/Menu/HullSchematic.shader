Shader "Silent Suns/Hull Schematic"
{
    Properties { _MainTex ("Surface", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float3 _ProjectionScale;
            float _Region;
            struct VertexOut { float4 pos : SV_POSITION; float3 surface : TEXCOORD0; };
            VertexOut vert(appdata_base v)
            {
                VertexOut o;
                o.surface = mul(unity_ObjectToWorld, v.vertex).xyz;
                float z = o.surface.z * _ProjectionScale.z;
                #if !defined(UNITY_REVERSED_Z)
                    z = -z;
                #endif
                o.pos = float4(o.surface.xy * _ProjectionScale.xy, .5 + z, 1);
                return o;
            }
            float4 frag(VertexOut i) : SV_Target
            {
                float3 normal = normalize(cross(ddx(i.surface), ddy(i.surface)));
                return float4(normal * .5 + .5, _Region);
            }
            ENDCG
        }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            int _Damage;
            float edge(float4 a, float4 b)
            {
                return max(step(.05,abs(a.a-b.a)),smoothstep(.09,.20,length(a.rgb-b.rgb)));
            }
            float4 frag(v2f_img i) : SV_Target
            {
                float2 d = abs(_MainTex_TexelSize.xy);
                float4 c = tex2D(_MainTex,i.uv);
                if (c.a < .05) return 0;
                float outline = max(max(edge(c,tex2D(_MainTex,i.uv+float2(d.x,0))),edge(c,tex2D(_MainTex,i.uv-float2(d.x,0)))),
                    max(edge(c,tex2D(_MainTex,i.uv+float2(0,d.y))),edge(c,tex2D(_MainTex,i.uv-float2(0,d.y)))));
                int region = (int)round(c.a * 8) - 1;
                bool damaged = (_Damage & (1 << region)) != 0;
                return float4(damaged ? float3(1,.28,.19) : float3(.46,.87,.94), lerp(damaged ? .46 : .14,1,outline));
            }
            ENDCG
        }
    }
}
