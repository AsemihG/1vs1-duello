Shader "TacticalArena/VolumetricBeam"
{
    Properties
    {
        _Color("Beam Color", Color) = (1.0, 0.89, 0.71, 0.11)
        _EdgePower("Fresnel Edge Power", Range(0.5, 6.0)) = 3.2
        _NearFade("Near Fade", Range(0.01, 0.5)) = 0.10
        _SoftDepth("Depth Softness", Range(0.05, 2.0)) = 0.55
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "VolumetricBeam"
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _EdgePower;
                float _NearFade;
                float _SoftDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 N = normalize(IN.normalWS);
                half fresnel = pow(saturate(abs(dot(N, V))), _EdgePower);
                float camDist = distance(_WorldSpaceCameraPos, IN.positionWS);
                half camFade = smoothstep(0.65, 2.2, camDist);

                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                float fragEye = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                half depthFade = saturate((sceneEye - fragEye) / max(0.05, _SoftDepth));

                half along = smoothstep(0.0h, (half)_NearFade, (half)IN.uv.y) * pow(saturate(1.0h - (half)IN.uv.y), 1.85h);
                half alpha = _Color.a * fresnel * along * camFade * depthFade;
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
