Shader "UniSplines/Line"
{
    Properties
    {
        _BaseMap("Texture", 2D) = "white" {}
        _BaseColor("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.universal" }
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex LineVertex
            #pragma fragment LineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unisplines.core/Runtime/Shaders/SplineLine.hlsl"
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BuiltinForward"
            Tags { "LightMode" = "Always" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma target 2.0
            #pragma vertex BuiltinLineVertex
            #pragma fragment BuiltinLineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unisplines.core/Runtime/Shaders/SplineLineBuiltin.hlsl"
            ENDCG
        }
    }
}
