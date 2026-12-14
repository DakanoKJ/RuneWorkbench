Shader "RuneWorkbench/BlueVortexPortal"
{
    Properties
    {
        _DeepColor ("Deep Cobalt", Color) = (0.02, 0.14, 0.44, 1)
        _MidColor ("Electric Blue", Color) = (0.07, 0.50, 1.0, 1)
        _BrightColor ("Cyan Foam", Color) = (0.36, 0.92, 1.0, 1)
        _CoreColor ("Plasma Highlights", Color) = (0.90, 1.0, 1.0, 1)
        _SwirlSpeed ("Swirl Speed", Float) = 2.6
        _Pulse ("Pulse", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BlueVortexUnlit"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _MidColor;
                float4 _BrightColor;
                float4 _CoreColor;
                float _SwirlSpeed;
                float _Pulse;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += amp * vnoise(p);
                    p = float2(p.x * 1.65 - p.y * 1.15, p.x * 1.15 + p.y * 1.65);
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float2 p = IN.uv * 2.0 - 1.0;
                // Slightly oval vertical silhouette like Rick & Morty portal
                p.x *= 1.06;

                float r = length(p);
                float theta = atan2(p.y, p.x);
                float t = _Time.y * _SwirlSpeed;

                // Organic wobbly bubbling silhouette
                float edgeNoise = fbm(float2(cos(theta) * 2.5 + t * 0.35, sin(theta) * 2.5 - t * 0.25));
                float wobble = sin(theta * 6.0 + t * 1.3) * 0.05
                             + sin(theta * 11.0 - t * 2.1) * 0.028
                             + (edgeNoise - 0.5) * 0.14;
                float outerRadius = 0.84 + wobble + _Pulse * 0.04;

                float alphaMask = 1.0 - smoothstep(outerRadius - 0.07, outerRadius, r);
                if (alphaMask <= 0.005)
                {
                    discard;
                }

                // Logarithmic swirling polar coordinates
                float swirlAngle = theta + 4.8 * (1.0 - saturate(r)) - t;
                float2 swirlUV = float2(cos(swirlAngle), sin(swirlAngle)) * (r * 3.2);

                // Domain-warped fluid plasma blobs (signature Rick & Morty look, in blue!)
                float warp1 = fbm(swirlUV + float2(t * 0.4, -t * 0.3));
                float warp2 = fbm(swirlUV * 1.45 + float2(warp1 * 2.2, -warp1 * 1.8) - t * 0.35);

                // Spiral cartoon-like fluid bands + bubbling plasma spots
                float spiralBands = sin(swirlAngle * 5.0 + warp2 * 6.5) * 0.5 + 0.5;
                float bubbles = smoothstep(0.62, 0.80, fbm(swirlUV * 2.4 + warp1 * 1.8 + t * 0.5));
                float plasma = saturate(warp2 * 0.65 + spiralBands * 0.35);

                // Rim glow and bright swirling core
                float rim = smoothstep(outerRadius - 0.22, outerRadius - 0.03, r);
                float core = exp(-r * 3.0);

                float3 col = lerp(_DeepColor.rgb, _MidColor.rgb, smoothstep(0.22, 0.58, plasma));
                col = lerp(col, _BrightColor.rgb, smoothstep(0.55, 0.82, plasma + rim * 0.35));
                col = lerp(col, _CoreColor.rgb, saturate(bubbles * 0.85 + core * 0.75 + _Pulse * 0.35));

                // Crisp bright outer plasma lip
                float lip = smoothstep(outerRadius - 0.09, outerRadius - 0.035, r) * (1.0 - smoothstep(outerRadius - 0.035, outerRadius, r));
                col += _BrightColor.rgb * lip * 0.75;

                return half4(col, alphaMask * 0.96);
            }
            ENDHLSL
        }
    }
}
