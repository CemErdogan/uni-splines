#ifndef UNISPLINES_LINE_EXPAND_INCLUDED
#define UNISPLINES_LINE_EXPAND_INCLUDED

float3 ExpandLineToward(float3 positionOS, float3 towardCamera, float3 normalOS, float4 tangentOS)
{
    float3 side = cross(towardCamera, tangentOS.xyz);
    float sideLengthSq = dot(side, side);
    float limit = 1e-10 * max(dot(towardCamera, towardCamera), 1e-20);
    float3 fallback = cross(normalOS, tangentOS.xyz);
    fallback *= rsqrt(max(dot(fallback, fallback), 1e-20));
    side = sideLengthSq > limit ? side * rsqrt(sideLengthSq) : fallback;
    return positionOS + side * tangentOS.w;
}

#endif
