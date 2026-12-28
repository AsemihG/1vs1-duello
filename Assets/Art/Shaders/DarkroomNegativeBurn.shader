Shader "TacticalArena/DarkroomNegativeBurn"
{
    Properties
    {
        [PerRendererData] _MainTex("Captured Frame", 2D) = "white" {}
        _Color("Tint", Color) = (1, 1, 1, 1)
        _BurnAmount("Negative Burn Amount", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _BurnAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half burn = saturate((half)_BurnAmount);
                if (burn <= 0.002h) return half4(0, 0, 0, 0);

                half4 src = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half rawLuma = dot(src.rgb, half3(0.299h, 0.587h, 0.114h));
                // Lift night-scene exposure before inversion so lit crates/walls/rival invert into stark dark negatives!
                half exposed = saturate(pow(saturate(rawLuma * 2.6h), 0.72h));
                half neg = saturate(1.0h - exposed);
                // High-contrast 35mm Tri-X negative curve
                neg = saturate((neg - 0.48h) * 1.85h + 0.50h);

                // Scorched 35mm celluloid film border burn around screen edges
                float2 centered = abs(IN.uv - 0.5) * 2.0;
                float edge = max(centered.x, centered.y);
                half innerFrame = smoothstep(0.84, 0.94, edge);
                half outerFrame = smoothstep(0.92, 0.99, edge);

                half grain = (Hash21(IN.uv * 480.0 + floor(_Time.y * 24.0)) - 0.5h) * 0.11h;

                half3 negInk   = half3(0.05h, 0.045h, 0.04h);
                half3 negPaper = half3(0.94h, 0.91h, 0.85h);
                half3 negFlash = half3(1.00h, 0.99h, 0.96h);

                half3 filmCol = lerp(negInk, negPaper, neg);
                // Only pure initial detonation peak (>0.88) overexposes to blinding white; below that stays stark negative!
                filmCol = lerp(filmCol, negFlash, smoothstep(0.86h, 1.00h, burn));

                // Amber-scorched celluloid edge & black sprocket rim
                filmCol = lerp(filmCol, half3(0.55h, 0.34h, 0.14h), innerFrame * 0.55h);
                filmCol = lerp(filmCol, half3(0.03h, 0.025h, 0.02h), outerFrame * 0.85h);
                filmCol = saturate(filmCol + grain);

                half alpha = saturate(burn * 1.25h) * IN.color.a;
                return half4(filmCol, alpha);
            }
            ENDHLSL
        }
    }
}
