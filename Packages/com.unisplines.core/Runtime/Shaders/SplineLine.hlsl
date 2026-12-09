#ifndef UNISPLINES_LINE_INCLUDED
#define UNISPLINES_LINE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unisplines.core/Runtime/Shaders/SplineLineExpand.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
CBUFFER_END

struct Attributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    half4 color : COLOR;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
    float fogCoord : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 ExpandLine(float3 positionOS, float3 normalOS, float4 tangentOS)
{
    float3 towardCamera = unity_OrthoParams.w > 0.5
        ? TransformWorldToObjectDir(-GetViewForwardDir(), false)
        : TransformWorldToObject(GetCameraPositionWS()) - positionOS;
    return ExpandLineToward(positionOS, towardCamera, normalOS, tangentOS);
}

Varyings LineVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    float3 positionOS = ExpandLine(input.positionOS, input.normalOS, input.tangentOS);
    output.positionCS = TransformObjectToHClip(positionOS);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.color = input.color * _BaseColor;
    output.fogCoord = ComputeFogFactor(output.positionCS.z);
    return output;
}

half4 LineFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * input.color;
    color.rgb = MixFog(color.rgb, input.fogCoord);
    return color;
}

half4 LineDepthFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    return input.positionCS.z;
}

half4 LineDepthNormalsFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    float3 normalWS = -GetViewForwardDir();
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormalWS = saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5);
    return half4(PackFloat2To888(octNormalWS), 0.0);
#else
    return half4(NormalizeNormalPerPixel(normalWS), 0.0);
#endif
}

#endif
