Shader"Custom/URP/MatrixDissolve"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _MatrixColor ("Matrix Rain Color (HDR)", Color) = (0.2, 4.0, 0.55, 1.0)
        [HDR] _CoreColor ("Dissolve Edge Color (HDR)", Color) = (0.85, 5.0, 0.9, 1.0)
        _AmbientGlow ("Ambient Green Fill", Range(0, 1)) = 0.22
        _MatrixBlend ("Matrix Digitization", Range(0, 1)) = 0
        _Dissolve ("Dissolve Progress", Range(0, 1)) = 0
        _Columns ("Digital Columns", Float) = 26.0
        _RainSpeed ("Rain Speed", Float) = 3.2
        _EdgeWidth ("Dissolve Edge Width", Range(0.02, 0.35)) = 0.14
        _BoundsMin ("Root Bounds Min", Vector) = (-0.5, 0, -0.5, 0)
        _BoundsSize ("Root Bounds Size", Vector) = (1, 1.5, 1, 0)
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
Off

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
    float3 positionRoot : TEXCOORD1;
};

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;
half4 _MatrixColor;
half4 _CoreColor;
float _AmbientGlow;
float _MatrixBlend;
float _Dissolve;
float _Columns;
float _RainSpeed;
float _EdgeWidth;
float4 _BoundsMin;
float4 _BoundsSize;
float4x4 _RootWorldToLocal;
            CBUFFER_END

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float Hash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

Varyings vert(Attributes input)
{
    Varyings output;
    float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(posWS);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.positionRoot = mul(_RootWorldToLocal, float4(posWS, 1.0)).xyz;
    return output;
}

half4 frag(Varyings input) : SV_Target
{
    float3 safeSize = max(_BoundsSize.xyz, float3(0.001, 0.001, 0.001));
    float3 normPos = (input.positionRoot - _BoundsMin.xyz) / safeSize;

    float3 gridScale = float3(_Columns, _Columns * 1.8, _Columns);
    float3 cellId = floor(normPos * gridScale);
    float3 cellUv = frac(normPos * gridScale);

    float colHash = Hash21(cellId.xz);
    float colSpeed = lerp(0.75, 1.55, frac(colHash * 17.3));

    float stream = frac(normPos.y * 2.4 + _Time.y * _RainSpeed * colSpeed + colHash * 11.0);
    float dropHead = smoothstep(0.80, 1.0, stream);
    float dropTrail = lerp(0.35, 1.0, pow(stream, 1.35));

    float tick = floor(_Time.y * 14.0 + colHash * 25.0);
    float bitNoise = Hash31(float3(cellId.x, cellId.y + tick, cellId.z));
    float2 cellFrame = step(0.10, cellUv.xy) * step(cellUv.xy, 0.90);
    float glyph = step(0.25, bitNoise) * cellFrame.x * cellFrame.y;

    float colStagger = (colHash - 0.5) * 0.32;
    float blockJitter = (Hash31(cellId) - 0.5) * 0.16;
    float sweepPos = (1.0 - normPos.y) + colStagger + blockJitter;

    float threshold = lerp(-0.30, 1.30, _Dissolve);
    float remain = sweepPos - threshold;
    clip(remain);

    float edge = (1.0 - smoothstep(0.0, _EdgeWidth, remain)) * step(0.001, _Dissolve);

    half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
    half3 litBase = baseCol * half3(0.55, 0.95, 0.65) + _MatrixColor.rgb * _AmbientGlow;
    half3 rainCol = _MatrixColor.rgb * (dropTrail * (0.45 + 0.55 * glyph)) + _CoreColor.rgb * (dropHead * 0.9);
    half3 digitizedCol = litBase + rainCol;

    half3 finalCol = lerp(baseCol, digitizedCol, _MatrixBlend);
    finalCol = lerp(finalCol, _CoreColor.rgb, edge);

    return half4(finalCol, 1.0);
}
            ENDHLSL
        }
    }
}