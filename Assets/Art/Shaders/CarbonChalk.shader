Shader "TacticalArena/CarbonChalk"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (0.08, 0.09, 0.11, 1)
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1.0

        [Header(Graphic Ink Shading)]
        _ShadowColor("Shadow Ink Color", Color) = (0.035, 0.04, 0.055, 1)
        _AmbientFloor("Ambient Floor", Range(0, 1)) = 0.22
        _CelSteps("Cel Band Sharpness", Range(0.02, 0.5)) = 0.14
        _CelMid("Cel Threshold", Range(0.05, 0.85)) = 0.28
        _HatchStrength("Pen Hatching Strength", Range(0, 1)) = 0.30
        _HatchScale("Pen Hatching Scale", Float) = 24.0
        _SpecStrength("Ink Specular", Range(0, 2)) = 0.25

        [Header(Chalk and Ink Edges)]
        _EdgeColor("Interior Edge Color", Color) = (0.95, 0.94, 0.91, 1)
        _EdgeStrength("Interior Edge Strength", Range(0, 1.5)) = 0.72
        _EdgeThreshold("Edge Normal Threshold", Range(0.05, 0.8)) = 0.22
        _EdgeSharpness("Edge Sharpness", Range(0.5, 8.0)) = 2.6
        _RimColor("Rim Highlight Color", Color) = (0.95, 0.94, 0.91, 1)
        _RimStrength("Rim Strength", Range(0, 1.5)) = 0.35
        _RimPower("Rim Power", Range(1.0, 8.0)) = 3.2
        _EdgeDimInBlackout("Dim Chalk Edges In Blackout", Range(0, 1)) = 1.0

        [Header(Silhouette Outline)]
        _OutlineColor("Outline Color", Color) = (0.95, 0.94, 0.91, 1)
        _OutlineWidth("Outline Width", Range(0, 0.04)) = 0.008
        _OutlineDimInBlackout("Dim Outline In Blackout", Range(0, 1)) = 1.0

        [Header(Emission)]
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _RedGlowBoost("Red Visor Emissive Boost", Range(0, 6)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _BumpScale;
                half4 _ShadowColor;
                float _AmbientFloor;
                float _CelSteps;
                float _CelMid;
                float _HatchStrength;
                float _HatchScale;
                float _SpecStrength;
                half4 _EdgeColor;
                float _EdgeStrength;
                float _EdgeThreshold;
                float _EdgeSharpness;
                half4 _RimColor;
                float _RimStrength;
                float _RimPower;
                float _EdgeDimInBlackout;
                half4 _OutlineColor;
                float _OutlineWidth;
                float _OutlineDimInBlackout;
                half4 _EmissionColor;
                float _RedGlowBoost;
            CBUFFER_END

            // Driven globally by ArenaLightingController:
            // _CarbonChalkBlackout: 0 = normal night/day, 1 = full power cut (pitch-dark void).
            // _CarbonChalkEdgeScale: 1 = normal, 0 = power cut.
            float _CarbonChalkEdgeScale;
            float _CarbonChalkBlackout;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 geoNormalWS : TEXCOORD3;
                float4 tangentWS   : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = nrmIn.normalWS;
                OUT.geoNormalWS = nrmIn.normalWS;
                OUT.tangentWS = float4(nrmIn.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posIn.positionCS.z);
                return OUT;
            }

            half SteppedToon(half ndotl)
            {
                half band1 = smoothstep(_CelMid - _CelSteps, _CelMid + _CelSteps, ndotl);
                half band2 = smoothstep(_CelMid + 0.34 - _CelSteps, _CelMid + 0.34 + _CelSteps, ndotl);
                return band1 * 0.65h + band2 * 0.35h;
            }

            half HatchPattern(float3 posWS, float3 nWS)
            {
                // World-locked diagonal ink hatching so lines never swim when turning the camera.
                float3 an = abs(nWS);
                float2 p = an.y > 0.6 ? posWS.xz : (an.x > 0.6 ? posWS.zy : posWS.xy);
                float diag = (p.x + p.y) * _HatchScale;
                float stripe = abs(frac(diag) - 0.5) * 2.0;
                float crossDiag = (p.x - p.y) * (_HatchScale * 0.72);
                float crossStripe = abs(frac(crossDiag) - 0.5) * 2.0;
                half line1 = smoothstep(0.16, 0.30, stripe);
                half line2 = smoothstep(0.10, 0.24, crossStripe);
                return saturate(min(line1, lerp(1.0h, line2, 0.45h)));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = texCol.rgb * _BaseColor.rgb;

                float3 geoN = normalize(IN.geoNormalWS);
                float3 N = geoN;
                #ifdef _NORMALMAP
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                    float3 T = normalize(IN.tangentWS.xyz);
                    float3 B = cross(geoN, T) * IN.tangentWS.w;
                    N = normalize(nTS.x * T + nTS.y * B + nTS.z * geoN);
                #endif

                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                half blackout = saturate((half)_CarbonChalkBlackout);

                // Main directional light (moonlight or sun)
                Light mainLight = GetMainLight(shadowCoord);
                half mainAtten = mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                half mainNdotL = saturate(dot(N, mainLight.direction));
                half mainStep = SteppedToon(mainNdotL * mainAtten);
                half3 mainContrib = mainLight.color * mainStep;

                // Additional lights (flashlights, floodlights, flares, wall lamps, beacons, muzzle, NVG IR)
                half3 addContrib = half3(0, 0, 0);
                half3 specContrib = half3(0, 0, 0);
                half dynPresence = 0.0h;

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = IN.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, IN.positionWS, half4(1, 1, 1, 1));
                        half atten = light.distanceAttenuation * light.shadowAttenuation;
                        half ndl = saturate(dot(N, light.direction));
                        half rawPower = ndl * atten;
                        // Graphic stepped pools with rich smooth edge for flashlight/flare/NVG falloff
                        half stepped = smoothstep(0.012h, 0.20h, rawPower) * 0.55h + saturate(rawPower * 1.25h) * 0.45h;
                        addContrib += light.color * stepped;
                        // Edge reveal also responds to grazing flashlight angles on corners/rims
                        half lightLum = dot(light.color, half3(0.299h, 0.587h, 0.114h));
                        dynPresence += lightLum * atten * (0.28h + 0.72h * ndl);

                        if (_SpecStrength > 0.01)
                        {
                            float3 H = normalize(light.direction + V);
                            half sp = pow(saturate(dot(N, H)), 28.0h);
                            specContrib += light.color * smoothstep(0.32h, 0.52h, sp) * atten * _SpecStrength;
                        }
                    LIGHT_LOOP_END
                #endif

                // True blackout plunges unlit surfaces into obsidian ink — flashlight/flare/NVG becomes mandatory!
                half worldDim = blackout * (half)_EdgeDimInBlackout;
                half3 ambient = SampleSH(N) * _AmbientFloor * lerp(1.0h, 0.02h, worldDim);
                half3 totalLight = ambient + mainContrib + addContrib;
                half lightLuma = dot(totalLight, half3(0.299h, 0.587h, 0.114h));
                half dynLuma = dot(addContrib, half3(0.299h, 0.587h, 0.114h));

                // Mix shadow ink and lit albedo with graphic pen-hatching in the mid-shadow transition
                half hatch = HatchPattern(IN.positionWS, geoN);
                half hatchZone = smoothstep(0.03h, 0.18h, lightLuma) * (1.0h - smoothstep(0.32h, 0.65h, lightLuma));
                half hatchMask = lerp(1.0h, hatch, _HatchStrength * hatchZone);

                // No self-illuminating brown/grey crates in total darkness: shadow floor drops to near-zero in blackout.
                half shadowFloor = lerp(0.24h, 0.004h, worldDim);
                half3 litColor = max(albedo * totalLight, albedo * _ShadowColor.rgb * shadowFloor) * hatchMask;
                litColor += specContrib * (0.25h + albedo);

                // Crisp 3D geometric edge chalk/ink contour lines via screen-space normal derivatives
                float3 dNx = ddx(geoN);
                float3 dNy = ddy(geoN);
                float normalEdge = sqrt(dot(dNx, dNx) + dot(dNy, dNy));
                half edgeMask = smoothstep(_EdgeThreshold, _EdgeThreshold + 1.0 / max(0.5, _EdgeSharpness), normalEdge);

                // Subtle Fresnel chalk/ink rim highlight
                half rim = pow(1.0h - saturate(dot(N, V)), _RimPower) * _RimStrength;

                // LIGHT-DRIVEN CHALK VISIBILITY:
                // - In normal night: dim moonlight whisper (0.14) in shadowed corners, full crisp chalk where lit.
                // - In blackout: world surfaces drop to 0.0 unlit (pitch black!); ONLY flashlight, flare, NVG IR,
                //   muzzle flash or red beacons snap the chalk lines back to razor-sharp life!
                half lightReveal = saturate(lightLuma * 2.2h + dynPresence * 2.8h);
                half nightWhisper = 0.14h;
                half vmBlackoutWhisper = 0.16h * (1.0h - (half)_EdgeDimInBlackout);
                half baseEdge = lerp(max(nightWhisper, lightReveal), saturate(vmBlackoutWhisper + dynPresence * 3.0h), blackout);
                half edgeVisibility = saturate(baseEdge);

                half edgeAmount = saturate(edgeMask * _EdgeStrength) * edgeVisibility;
                litColor = lerp(litColor, _EdgeColor.rgb, edgeAmount);
                litColor += _RimColor.rgb * rim * saturate(0.18h * (1.0h - worldDim) + lightLuma * 0.95h + dynPresence * 1.4h) * edgeVisibility;

                // Emission + red-visor / tritium sight dot auto-glow
                half3 emissive = _EmissionColor.rgb;
                if (_RedGlowBoost > 0.01)
                {
                    half redDom = saturate((texCol.r - max(texCol.g, texCol.b) * 1.25h) * 4.2h);
                    // In blackout, keep emissive red accents eerie & subtle rather than blinding beacons
                    half redDim = lerp(1.0h, 0.55h, worldDim);
                    emissive += half3(1.0h, 0.08h, 0.14h) * redDom * _RedGlowBoost * redDim;
                }
                litColor += emissive;

                litColor = MixFog(litColor, IN.fogFactor);
                return half4(litColor, 1.0h);
            }
            ENDHLSL
        }

        // Light-reactive inverted-hull silhouette outline pass:
        // vanishes into ink in blackout until a flashlight, flare, NVG IR or muzzle flash hits it!
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma target 3.5

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _BumpScale;
                half4 _ShadowColor;
                float _AmbientFloor;
                float _CelSteps;
                float _CelMid;
                float _HatchStrength;
                float _HatchScale;
                float _SpecStrength;
                half4 _EdgeColor;
                float _EdgeStrength;
                float _EdgeThreshold;
                float _EdgeSharpness;
                half4 _RimColor;
                float _RimStrength;
                float _RimPower;
                float _EdgeDimInBlackout;
                half4 _OutlineColor;
                float _OutlineWidth;
                float _OutlineDimInBlackout;
                half4 _EmissionColor;
                float _RedGlowBoost;
            CBUFFER_END

            float _CarbonChalkEdgeScale;
            float _CarbonChalkBlackout;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float dist = distance(_WorldSpaceCameraPos, posWS);
                float scaledWidth = _OutlineWidth * clamp(dist * 0.13, 0.20, 2.0);
                posWS += nrmWS * scaledWidth;

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.positionWS = posWS;
                OUT.normalWS = nrmWS;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                if (_OutlineWidth <= 0.0001) discard;

                half blackout = saturate((half)_CarbonChalkBlackout);
                half worldDim = blackout * (half)_OutlineDimInBlackout;
                float3 N = normalize(IN.normalWS);

                // Sample main + additional lights so silhouettes ONLY glow where real light hits them!
                Light mainLight = GetMainLight();
                half mainLum = dot(mainLight.color, half3(0.299h, 0.587h, 0.114h)) * mainLight.distanceAttenuation;
                half3 amb = SampleSH(N) * _AmbientFloor * lerp(1.0h, 0.02h, worldDim);
                half ambLum = dot(amb, half3(0.299h, 0.587h, 0.114h));

                half dynLum = 0.0h;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = IN.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();

                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, IN.positionWS, half4(1, 1, 1, 1));
                        half atten = light.distanceAttenuation * light.shadowAttenuation;
                        half lLum = dot(light.color, half3(0.299h, 0.587h, 0.114h));
                        // Silhouette rim catches grazing light from flashlights/flares/floodlights
                        half facing = 0.35h + 0.65h * abs(dot(N, light.direction));
                        dynLum += lLum * atten * facing;
                    LIGHT_LOOP_END
                #endif

                half nightVis = saturate(max(0.14h, mainLum * 1.4h + ambLum * 2.2h + dynLum * 2.8h));
                half vmBlackoutWhisper = 0.14h * (1.0h - (half)_OutlineDimInBlackout);
                half blackoutVis = saturate(vmBlackoutWhisper + dynLum * 3.0h);
                half vis = lerp(nightVis, blackoutVis, blackout);

                // In unlit blackout, fade outline smoothly into obsidian void (#020204)
                half3 col = lerp(half3(0.008h, 0.009h, 0.014h), _OutlineColor.rgb, vis);
                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
