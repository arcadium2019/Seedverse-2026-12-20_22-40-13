// Seedverse : ciel en dégradé doux avec un soleil rond. Les couleurs sont pilotées par le cycle jour/nuit.
Shader "Seedverse/SkyGradient"
{
    Properties
    {
        _TopColor ("Haut du ciel", Color) = (0.55, 0.72, 1, 1)
        _HorizonColor ("Horizon", Color) = (0.95, 0.88, 0.95, 1)
        _BottomColor ("Sous l'horizon", Color) = (0.70, 0.80, 0.95, 1)
        _SunColor ("Soleil", Color) = (1, 0.96, 0.85, 1)
        _SunSize ("Taille du soleil", Range(0.001, 0.1)) = 0.02
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _TopColor;
            float4 _HorizonColor;
            float4 _BottomColor;
            float4 _SunColor;
            float _SunSize;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float h = d.y;
                half3 col = h >= 0 ? lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(h), 0.55))
                                   : lerp(_HorizonColor.rgb, _BottomColor.rgb, pow(saturate(-h), 0.5));
                float s = dot(d, normalize(_MainLightPosition.xyz));
                float sun = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.5, s);
                float glow = pow(saturate(s), 64.0) * 0.35;
                col = lerp(col, _SunColor.rgb, sun) + _SunColor.rgb * glow;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
