Shader "Silent Suns/UI/Acidity Waterline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Canvas texture", 2D) = "white" {}
        _Air ("Air above sample", Color) = (0.047, 0.114, 0.153, 1)
        _Phase ("Wave phase", Float) = 0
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

            float4 _Air;
            float _Phase;
            struct Interpolators { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Interpolators vert(appdata_base input)
            {
                Interpolators o;
                o.position = UnityObjectToClipPos(input.vertex);
                o.uv = input.texcoord.xy;
                return o;
            }

            float4 frag(Interpolators input) : SV_Target
            {
                float x = input.uv.x * UNITY_PI;
                float level = .78 + .054 * sin(_Phase) * cos(x)
                                  + .012 * sin(_Phase - .9) * cos(2 * x);
                float distanceToSurface = input.uv.y - level;
                float pixelWidth = max(fwidth(distanceToSurface), 0.00001);
                float coverage = smoothstep(-2.35, 2.35, distanceToSurface / pixelWidth);
                // Ease the dark side of the transition in linear-light rendering.
                #ifndef UNITY_COLORSPACE_GAMMA
                    coverage = 1.0 - pow(1.0 - coverage, 1.7);
                #endif
                return float4(_Air.rgb, coverage);
            }
            ENDCG
        }
    }
}
