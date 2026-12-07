// [Tambahan] Skybox that cross-fades two equirectangular HDRIs (one per weather mode) and blends the
// current fog colour into the horizon so the sky matches the exponential fog of WeatherController.
Shader "Skyward/SkyboxBlend"
{
    Properties
    {
        [NoScaleOffset] _TexA ("Sky A (equirect HDR)", 2D) = "grey" {}
        [NoScaleOffset] _TexB ("Sky B (equirect HDR)", 2D) = "grey" {}
        _Blend ("Blend A->B", Range(0, 1)) = 0
        _ExposureA ("Exposure A", Range(0, 4)) = 1
        _ExposureB ("Exposure B", Range(0, 4)) = 1
        _TintA ("Tint A", Color) = (1, 1, 1, 1)
        _TintB ("Tint B", Color) = (1, 1, 1, 1)
        _RotationA ("Rotation A", Range(0, 360)) = 0
        _RotationB ("Rotation B", Range(0, 360)) = 0
        _HorizonFog ("Horizon Fog Amount", Range(0, 1)) = 0.55
        _HorizonFalloff ("Horizon Fog Falloff", Range(1, 20)) = 6
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TexA); SAMPLER(sampler_TexA);
            TEXTURE2D(_TexB); SAMPLER(sampler_TexB);
            CBUFFER_START(UnityPerMaterial)
                float _Blend, _ExposureA, _ExposureB, _RotationA, _RotationB, _HorizonFog, _HorizonFalloff;
                float4 _TintA, _TintB;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float3 RotateY(float3 d, float deg)
            {
                float a = deg * PI / 180.0;
                float s = sin(a), c = cos(a);
                return float3(c * d.x - s * d.z, d.y, s * d.x + c * d.z);
            }

            // same mapping as the built-in Skybox/Panoramic shader (used while baking)
            float2 RadialUV(float3 d)
            {
                float lat = acos(clamp(d.y, -1.0, 1.0));
                float lon = atan2(d.z, d.x);
                return float2(0.5, 1.0) - float2(lon * (0.5 / PI), lat / PI);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 a = SAMPLE_TEXTURE2D_LOD(_TexA, sampler_TexA, RadialUV(RotateY(d, _RotationA)), 0).rgb * _TintA.rgb * _ExposureA;
                float3 b = SAMPLE_TEXTURE2D_LOD(_TexB, sampler_TexB, RadialUV(RotateY(d, _RotationB)), 0).rgb * _TintB.rgb * _ExposureB;
                float3 col = lerp(a, b, _Blend);
                float h = saturate(1.0 - abs(d.y) * _HorizonFalloff);
                col = lerp(col, unity_FogColor.rgb, h * _HorizonFog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
