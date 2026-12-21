// Seedverse : sol toon par biome. Motifs procéduraux en coordonnées monde :
// 0 = sable (grain, vagues, sable mouillé près de l'eau), 1 = herbe (taches claires et foncées),
// 2 = sol de forêt (mousse), 3 = roche (strates).
Shader "Seedverse/ToonTerrain"
{
    Properties
    {
        _BaseColor ("Couleur", Color) = (1, 1, 1, 1)
        _Pattern ("Motif (0 sable, 1 herbe, 2 forêt, 3 roche)", Float) = 1
        _ShadeSteps ("Paliers d'ombrage", Range(1, 5)) = 3
        _ShadowTint ("Teinte de l'ombre", Color) = (0.62, 0.56, 0.82, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Pattern;
            float _ShadeSteps;
            float4 _ShadowTint;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "TerrainForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _SvAmbientSky;
            float4 _SvAmbientGround;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half3 ApplyPattern(half3 albedo, float3 ws)
            {
                float2 xz = ws.xz;
                if (_Pattern < 0.5)
                {
                    // Sable : grain fin, vagues laissées par le vent, sable mouillé près de l'eau.
                    float grain = Hash(floor(xz * 14.0)) - 0.5;
                    albedo *= 1.0 + grain * 0.10;
                    float ripple = sin(xz.x * 1.6 + xz.y * 0.4 + Noise(xz * 0.35) * 5.0) * 0.5 + 0.5;
                    albedo = lerp(albedo, albedo * 0.90, smoothstep(0.75, 0.95, ripple) * 0.7);
                    float wet = 1.0 - smoothstep(0.1, 0.7, ws.y);
                    albedo = lerp(albedo, albedo * half3(0.78, 0.74, 0.72), wet);
                }
                else if (_Pattern < 1.5)
                {
                    // Herbe : grandes taches claires et foncées, quelques points jaunes.
                    float n = Noise(xz * 0.12) * 0.6 + Noise(xz * 0.5) * 0.4;
                    albedo = lerp(albedo * 0.86, albedo * 1.08 + half3(0.04, 0.03, -0.02), n);
                    float dots = step(0.985, Hash(floor(xz * 3.0)));
                    albedo = lerp(albedo, half3(1.0, 0.92, 0.55), dots * 0.5);
                }
                else if (_Pattern < 2.5)
                {
                    // Sol de forêt : mousse et taches plus sombres.
                    float n = Noise(xz * 0.25) * 0.7 + Noise(xz * 1.3) * 0.3;
                    albedo = lerp(albedo * 0.82, albedo * 1.06, n);
                    float moss = step(0.8, Noise(xz * 2.2));
                    albedo = lerp(albedo, albedo * half3(0.85, 1.05, 0.95), moss * 0.6);
                }
                else
                {
                    // Roche : strates horizontales et petites fissures.
                    float strata = frac(ws.y * 0.9 + Noise(xz * 0.2) * 0.6);
                    albedo *= lerp(0.88, 1.04, smoothstep(0.0, 0.15, strata));
                    albedo *= 1.0 + (Hash(floor(xz * 6.0)) - 0.5) * 0.08;
                }
                return albedo;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float lit = saturate(dot(n, light.direction)) * light.shadowAttenuation;
                float steps = max(1.0, _ShadeSteps);
                float t = lit * steps;
                float band = saturate((floor(t) + smoothstep(0.42, 0.58, frac(t))) / steps);

                half3 albedo = ApplyPattern(_BaseColor.rgb * input.color.rgb, input.positionWS);
                half3 ambient = lerp(_SvAmbientGround.rgb, _SvAmbientSky.rgb, n.y * 0.5 + 0.5);
                half3 color = albedo * (ambient * 0.85 + light.color * band * 0.8);
                color *= lerp(_ShadowTint.rgb, half3(1, 1, 1), band);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }

    FallBack "Universal Render Pipeline/Lit"
}
