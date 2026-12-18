Shader"Custom/FogBlendedSkybox"
{
    Properties
    {
        _Tint ("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1.0
        _Rotation ("Rotation", Range(0, 360)) = 0
        [NoScaleOffset] _Tex ("Cubemap", Cube) = "grey" {}
        _HorizonStart ("Fog Blend Bottom", Range(-0.5, 0.5)) = 0.0
        _HorizonEnd ("Fog Blend Top", Range(0.0, 1.0)) = 0.3
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
Cull Off

ZWrite Off

        Pass
        {
HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_Tex);
            SAMPLER(sampler_Tex);

            CBUFFER_START(UnityPerMaterial)
half4 _Tint;
half _Exposure;
float _Rotation;
float _HorizonStart;
float _HorizonEnd;
            CBUFFER_END

struct Attributes
{
    float4 positionOS : POSITION;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 texcoord : TEXCOORD0;
};

float3 RotateAroundYInDegrees(float3 vertex, float degrees)
{
    float alpha = degrees * PI / 180.0;
    float sina, cosa;
    sincos(alpha, sina, cosa);
    float2x2 m = float2x2(cosa, -sina, sina, cosa);
    return float3(mul(m, vertex.xz), vertex.y).xzy;
}

Varyings vert(Attributes input)
{
    Varyings output;
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.texcoord = RotateAroundYInDegrees(input.positionOS.xyz, _Rotation);
    return output;
}

half4 frag(Varyings input) : SV_Target
{
    half4 tex = SAMPLE_TEXTURECUBE(_Tex, sampler_Tex, input.texcoord);
    half3 skyColor = tex.rgb * _Tint.rgb * 2.0 * _Exposure;

    float3 dir = normalize(input.texcoord);
    float fogBlend = 1.0 - smoothstep(_HorizonStart, _HorizonEnd, dir.y);
    half3 finalColor = lerp(skyColor, unity_FogColor.rgb, fogBlend);

    return half4(finalColor, 1.0);
}
            ENDHLSL
        }
    }
Fallback Off
}
