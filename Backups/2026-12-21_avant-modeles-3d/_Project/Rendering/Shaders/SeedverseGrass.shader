// Seedverse : touffes d'herbe dessinées en instances (GPU), qui ondulent au vent.
Shader "Seedverse/Grass"
{
    Properties
    {
        _BaseColor ("Couleur du pied", Color) = (0.38, 0.68, 0.40, 1)
        _TipColor ("Couleur de la pointe", Color) = (0.72, 0.93, 0.56, 1)
        _WindStrength ("Force du vent", Range(0, 0.5)) = 0.12
        _WindSpeed ("Vitesse du vent", Range(0, 5)) = 1.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        Pass
        {
            Name "GrassForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _TipColor;
                float _WindStrength;
                float _WindSpeed;
            CBUFFER_END

            float4 _SvAmbientSky;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float height : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                float h = input.uv.y;
                float phase = ws.x * 0.35 + ws.z * 0.27;
                float bend = h * h * _WindStrength;
                ws.x += sin(_Time.y * _WindSpeed + phase) * bend;
                ws.z += cos(_Time.y * _WindSpeed * 0.8 + phase * 1.3) * bend * 0.6;
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.height = h;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float shadow = lerp(0.6, 1.0, light.shadowAttenuation);
                half3 col = lerp(_BaseColor.rgb, _TipColor.rgb, input.height);
                col *= _SvAmbientSky.rgb * 0.55 + light.color * 0.6 * shadow;
                col = MixFog(col, input.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
