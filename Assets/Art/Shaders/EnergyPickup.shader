Shader"Custom/URP/EnergyPickup"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [HDR] _GlowColor ("Glow Color (HDR)", Color) = (0.15, 1.8, 5.0, 1.0)
        _GlowAmount ("Full Blue Glow", Range(0, 1)) = 0
        _Dissolve ("Dissolve Amount", Range(0, 1)) = 0
        _NoiseScale ("Dissolve Noise Scale", Float) = 6.0
        _EdgeWidth ("Dissolve Edge Width", Range(0.01, 0.3)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
Name"ForwardUnlit"
            Cull
Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionOS : TEXCOORD1;
};

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;
half4 _EmissionColor;
half4 _GlowColor;
float _GlowAmount;
float _Dissolve;
float _NoiseScale;
float _EdgeWidth;
            CBUFFER_END

float Hash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float ValueNoise3D(float3 x)
{
    float3 i = floor(x);
    float3 f = frac(x);
    f = f * f * (3.0 - 2.0 * f);

    float n000 = Hash31(i + float3(0, 0, 0));
    float n100 = Hash31(i + float3(1, 0, 0));
    float n010 = Hash31(i + float3(0, 1, 0));
    float n110 = Hash31(i + float3(1, 1, 0));
    float n001 = Hash31(i + float3(0, 0, 1));
    float n101 = Hash31(i + float3(1, 0, 1));
    float n011 = Hash31(i + float3(0, 1, 1));
    float n111 = Hash31(i + float3(1, 1, 1));

    float nx00 = lerp(n000, n100, f.x);
    float nx10 = lerp(n010, n110, f.x);
    float nx01 = lerp(n001, n101, f.x);
    float nx11 = lerp(n011, n111, f.x);

    return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
}

Varyings vert(Attributes input)
{
    Varyings output;
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.positionOS = input.positionOS.xyz;
    return output;
}

half4 frag(Varyings input) : SV_Target
{
    float n = ValueNoise3D(input.positionOS * _NoiseScale);
    float cutoff = _Dissolve * 1.05;
    clip(n - cutoff);

    float edge = (1.0 - smoothstep(0.0, _EdgeWidth, n - cutoff)) * step(0.001, _Dissolve);

    half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb + _EmissionColor.rgb;
    float glowFactor = saturate(_GlowAmount + edge);
    half3 finalCol = lerp(baseCol, _GlowColor.rgb, glowFactor);

    return half4(finalCol, 1.0);
}
            ENDHLSL
        }
    }
}