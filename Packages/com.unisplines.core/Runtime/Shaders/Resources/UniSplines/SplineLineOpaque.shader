Shader "UniSplines/Line Opaque"
{
    Properties
    {
        _BaseMap("Texture", 2D) = "white" {}
        _BaseColor("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.universal" }
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            ZWrite On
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

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex LineVertex
            #pragma fragment LineDepthFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unisplines.core/Runtime/Shaders/SplineLine.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex LineVertex
            #pragma fragment LineDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "Packages/com.unisplines.core/Runtime/Shaders/SplineLine.hlsl"
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "BuiltinForward"
            Tags { "LightMode" = "Always" }
            ZWrite On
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
