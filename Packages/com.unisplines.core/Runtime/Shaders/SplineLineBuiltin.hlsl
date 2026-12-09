#ifndef UNISPLINES_LINE_BUILTIN_INCLUDED
#define UNISPLINES_LINE_BUILTIN_INCLUDED

#include "UnityCG.cginc"
#include "Packages/com.unisplines.core/Runtime/Shaders/SplineLineExpand.hlsl"

sampler2D _BaseMap;
float4 _BaseMap_ST;
half4 _BaseColor;

struct LineAttributes
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float4 tangent : TANGENT;
    half4 color : COLOR;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct LineVaryings
{
    float4 pos : SV_POSITION;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
    UNITY_FOG_COORDS(1)
    UNITY_VERTEX_OUTPUT_STEREO
};

LineVaryings BuiltinLineVertex(LineAttributes input)
{
    LineVaryings output;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    float3 towardCamera = unity_OrthoParams.w > 0.5
        ? mul((float3x3)unity_WorldToObject, UNITY_MATRIX_V[2].xyz)
        : mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz - input.vertex.xyz;
    float3 positionOS = ExpandLineToward(input.vertex.xyz, towardCamera, input.normal, input.tangent);
    output.pos = UnityObjectToClipPos(float4(positionOS, 1.0));
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.color = input.color * _BaseColor;
    UNITY_TRANSFER_FOG(output, output.pos);
    return output;
}

half4 BuiltinLineFragment(LineVaryings input) : SV_Target
{
    half4 color = tex2D(_BaseMap, input.uv) * input.color;
    UNITY_APPLY_FOG(input.fogCoord, color);
    return color;
}

#endif
