Shader "Silent Suns/Oxygen Bell Glass"
{
    Properties
    {
        _Tint ("Glass", Color) = (0.33,0.56,0.59,0.14)
        _Condensation ("Condensation", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Condensation;
            CBUFFER_END
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float3 local : TEXCOORD2; };
            Varyings vert(float3 pos : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.local=pos * float3(length(unity_ObjectToWorld._m00_m10_m20),length(unity_ObjectToWorld._m01_m11_m21),length(unity_ObjectToWorld._m02_m12_m22));
                return o;
            }
            float hash(float2 p)
            {
                float3 t=frac(p.xyx*.1031);
                t+=dot(t,t.yzx+33.33);
                return frac((t.x+t.y)*t.z);
            }
            float noise(float2 p)
            {
                float2 a=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),
                    lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.normal), v=GetWorldSpaceNormalizeViewDir(i.world);
                float rim=pow(saturate(1-abs(dot(n,v))),2.5);
                float3 r=reflect(-v,n);
                Light sun=GetMainLight();
                float3 light=SampleSH(n)+sun.color*(.13+.56*abs(dot(n,sun.direction)));
                float glint=pow(saturate(dot(r,sun.direction)),36);
                float y=i.local.y;
                float2 p=float2(dot(i.local.xz,float2(.71,.92)),y);
                float grain=noise(p*112);
                float streaks=noise(p*float2(31,3.3));
                float cloud=noise(p*6.2)*.6+streaks*.25+grain*.15;
                float deposits=saturate((.81-y)*3.2)+.55*saturate(1-abs(y-2.47)*6.5);
                float dust=saturate((cloud+.52*deposits-.69)*2.3);
                float3 tint=lerp(_Tint.rgb,float3(.60,.49,.34),dust);
                float3 c=light*tint+sun.color*glint*.72+SampleSH(r)*(.23+rim);
                float alpha = saturate(_Tint.a+.39*rim+dust*.51+.3*glint);
                if (_Condensation > .001)
                {
                    // Moisture builds up around the cooler edges first. Keep the eye line clear.
                    float edge = smoothstep(.16,.91,abs(i.world.y-unity_ObjectToWorld._m13-1.54));
                    float film = smoothstep(.24,.81,cloud+.23*edge);
                    float2 grid = p * float2(53,42);
                    float2 id = floor(grid);
                    float2 d = frac(grid)-.2-.6*float2(hash(id),hash(id+9));
                    float drop = (1-smoothstep(.055,.15,length(d)))*step(.58,hash(id+4));
                    float fog = _Condensation * (.24+.76*edge) * (.36*film+.32*drop);
                    c = lerp(c, .42+.46*light, fog);
                    alpha = saturate(alpha+fog);
                }
                return half4(c,alpha);
            }
            ENDHLSL
        }
    }
}