// Seedverse : rendu toon doux pour URP.
// Ombrage en paliers, ombre teintée (violet doux), liseré lumineux et contour optionnel.
Shader "Seedverse/Toon"
{
    Properties
    {
        _BaseColor ("Couleur", Color) = (1, 1, 1, 1)
        _BaseMap ("Texture", 2D) = "white" {}
        _ShadeSteps ("Paliers d'ombrage", Range(1, 5)) = 3
        _ShadowTint ("Teinte de l'ombre", Color) = (0.62, 0.56, 0.82, 1)
        _RimStrength ("Liseré lumineux", Range(0, 1)) = 0.3
        _OutlineWidth ("Épaisseur du contour (m)", Range(0, 0.1)) = 0.025
        _OutlineColor ("Couleur du contour", Color) = (0.25, 0.2, 0.35, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float _ShadeSteps;
            float4 _ShadowTint;
            float _RimStrength;
            float _OutlineWidth;
            float4 _OutlineColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _SvAmbientSky;
            float4 _SvAmbientGround;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord);

                // Lumière en paliers, avec une transition douce entre chaque palier.
                float lit = saturate(dot(n, light.direction)) * light.shadowAttenuation;
                float steps = max(1.0, _ShadeSteps);
                float t = lit * steps;
                float band = saturate((floor(t) + smoothstep(0.42, 0.58, frac(t))) / steps);

                half3 albedo = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 ambient = lerp(_SvAmbientGround.rgb, _SvAmbientSky.rgb, n.y * 0.5 + 0.5);

                half3 color = albedo * (ambient * 0.85 + light.color * band * 0.8);
                color *= lerp(_ShadowTint.rgb, half3(1, 1, 1), band);

                // Liseré lumineux sur les bords, côté lumière.
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                float rim = pow(1.0 - saturate(dot(n, v)), 3.0) * _RimStrength * (0.35 + 0.65 * band);
                color += rim * light.color * 0.6;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogFactor : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                // Pousse la coque vers l'extérieur depuis le centre de l'objet (évite les trous aux coins des cubes).
                float3 dirOS = input.positionOS.xyz;
                dirOS = dot(dirOS, dirOS) > 1e-6 ? dirOS : input.normalOS;
                float3 dirWS = normalize(TransformObjectToWorldDir(dirOS));
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz) + dirWS * _OutlineWidth;
                o.positionCS = TransformWorldToHClip(posWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                if (_OutlineWidth <= 0.0) o.positionCS = float4(0, 0, -1, 1); // pas de contour : rien à dessiner
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fogFactor), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }

    FallBack "Universal Render Pipeline/Lit"
}
