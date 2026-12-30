Shader "Silent Suns/Visor Phosphor"
{
    Properties { [PerRendererData] _MainTex ("Ink atlas",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Overlay+710" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ VISOR_RASTER
            #include "UnityCG.cginc"
            struct App { float4 position:POSITION; float2 uv:TEXCOORD0; float4 lens:TEXCOORD1; half4 ink:COLOR; };
            struct Vary { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 lens:TEXCOORD1; half4 ink:COLOR; };
            sampler2D _MainTex;
            float3 _KeyBearing, _FillBearing;
            half4 _KeyLight, _FillLight;
            Vary vert(App v)
            {
                Vary o;
                o.position=UnityObjectToClipPos(v.position);
                o.uv=v.uv; o.ink=v.ink; o.lens=v.lens;
                return o;
            }
            half3 spill(float2 p, float3 bearing, half3 color)
            {
                float2 fromLamp = (p-.5)*float2(1.9,.8) - bearing.xy*.85;
                float strength = exp(-dot(fromLamp,fromLamp)*3.5)*smoothstep(-.48,.6,bearing.z);
                return min(color,2)*strength;
            }
            half4 frag(Vary i):SV_Target
            {
                #if !defined(VISOR_RASTER)
                half4 ink = tex2D(_MainTex,i.uv)*i.ink;
                // The molded housing is the only surface that receives scene light.
                if (i.lens.z > 1.5 && i.lens.z < 2.5)
                {
                    half3 incident = spill(i.lens.xy,_KeyBearing,_KeyLight.rgb)
                                   + spill(i.lens.xy,_FillBearing,_FillLight.rgb);
                    // Diffuse blue from the powered tube on the surrounding
                    // rubber and plastic. Distance is measured in faceplate units.
                    float2 local = (i.lens.xy-.5)*float2(300,84);
                    float2 outside = max(abs(local)-float2(144,36),0);
                    float gap = max(length(outside)-6,0);
                    float nearLip = exp2(-gap/3.4);
                    float spillAcrossPanel = exp2(-gap/11);
                    half3 phosphorBounce = half3(.006,.016,.046)*nearLip
                                         + half3(.002,.006,.018)*spillAcrossPanel;
                    ink.rgb += incident * .075 + phosphorBounce;
                    return ink;
                }
                if (i.lens.z < .5) return ink;

                float2 p = i.lens.xy;
                #else
                float2 p = i.uv;
                #endif
                float2 centered = (p-.5)*2;
                float2 corner = abs((p-.5)*float2(300,84))-float2(144,36);
                float glass = 1-smoothstep(5,6,length(max(corner,0)));
                float rim = saturate(dot(centered*centered,centered*centered)*.5);
                // Optical recess measured in faceplate units: a little deeper under the upper lip.
                float2 clearance = (1-abs(centered))*float2(150,42);
                float inset = min(clearance.x, clearance.y * lerp(1.13,.78,p.y));
                float recess = 1-smoothstep(0,8.5,inset);
                #if defined(VISOR_RASTER)
                // Rows and phosphor columns are fixed in tube space. Fade out
                // detail near the display's sampling limit to avoid shimmer.
                float2 beam = p + .011*centered*centered.yx*centered.yx;
                float row = beam.y*28;
                float column = beam.x*86;
                float rowVisibility = 1-smoothstep(.34,.57,fwidth(row));
                float dotVisibility = 1-smoothstep(.30,.55,fwidth(column));
                float scan = .5+.5*cos(6.2831853*row);
                float slot = .5+.5*cos(6.2831853*column);
                float shade = .39*scan*scan*rowVisibility + .052*slot*slot*dotVisibility;
                return half4(.009,.014,.043,saturate(shade+.065*rim+.23*recess)*glass);
                #else
                // Emission stays steady in shadow, sunlight and passing lamps.
                ink.rgb = (ink.rgb*(1.08-.21*rim) + half3(.016,.032,.088)*(1-.74*rim))*(1-.24*recess);
                ink.a = glass;
                return ink;
                #endif
            }
            ENDHLSL
        }
    }
}
