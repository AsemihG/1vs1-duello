Shader "TacticalArena/VolumetricBeam"
{
    Properties
    {
        _Color("Beam Color", Color) = (0.95, 0.94, 0.91, 0.22)
        _EdgePower("Fresnel Edge Power", Range(0.5, 6.0)) = 2.1
        _NearFade("Near Fade", Range(0.01, 0.5)) = 0.08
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _EdgePower;
                float _NearFade;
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
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 N = normalize(IN.normalWS);
                half fresnel = pow(abs(dot(N, V)), _EdgePower);
                float camDist = distance(_WorldSpaceCameraPos, IN.positionWS);
                half camFade = smoothstep(0.85, 2.4, camDist);
                // uv.y: 0 near lamp, 1 at far tip
                half along = smoothstep(0.0h, (half)_NearFade, (half)IN.uv.y) * pow(1.0h - (half)IN.uv.y, 1.5h);
                half alpha = _Color.a * fresnel * along * camFade;
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
