Shader "RuneWorkbench/RunicWorkbenchMat"
{
    Properties
    {
        _GlowColor ("Rune Glow Color", Color) = (1.0, 0.68, 0.20, 1.0)
        _AccentColor ("Hot Core Color", Color) = (1.0, 0.88, 0.48, 1.0)
        _Intensity ("Intensity", Range(0, 2)) = 0.75
        _Aspect ("Aspect (Width / Depth)", Float) = 1.6
        _SpinSpeed ("Spin Speed", Float) = 1.0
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
            Name "RunicMatAdditive"
            Blend SrcAlpha One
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
                float4 _GlowColor;
                float4 _AccentColor;
                float _Intensity;
                float _Aspect;
                float _SpinSpeed;
            CBUFFER_END

            float ring(float r, float radius, float thickness)
            {
                return 1.0 - smoothstep(thickness * 0.4, thickness, abs(r - radius));
            }

            float polygonLine(float2 p, float sides, float radius, float thickness)
            {
                float a = atan2(p.y, p.x);
                float seg = 6.2831853 / sides;
                float d = cos(floor(0.5 + a / seg) * seg - a) * length(p);
                return 1.0 - smoothstep(thickness * 0.4, thickness, abs(d - radius));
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

                float2 uv = IN.uv * 2.0 - 1.0;
                float aspect = max(0.5, _Aspect);
                float2 p = float2(uv.x * aspect, uv.y);

                float t = _Time.y * max(0.2, _SpinSpeed);
                float r = length(p);
                float angle = atan2(p.y, p.x);

                // Slowly counter-rotating alchemy rings
                float outerRing = ring(r, 0.82, 0.022) + ring(r, 0.72, 0.014);
                float innerRing = ring(r, 0.46, 0.015);

                // Runic tick marks rotating between outer rings
                float runeBand = smoothstep(0.72, 0.735, r) * (1.0 - smoothstep(0.805, 0.82, r));
                float ticks = step(0.45, sin((angle + t * 0.25) * 24.0)) * runeBand * 0.75;

                // Rotating hexagram (two counter-rotated triangles) inside
                float ca1 = cos(t * 0.12);
                float sa1 = sin(t * 0.12);
                float2 pRot1 = float2(p.x * ca1 - p.y * sa1, p.x * sa1 + p.y * ca1);
                float2 pRot2 = float2(pRot1.x, -pRot1.y);
                float hexagram = (polygonLine(pRot1, 3.0, 0.36, 0.014) + polygonLine(pRot2, 3.0, 0.36, 0.014)) * 0.65;

                // Subtle corner brackets on rectangular workbench perimeter
                float2 absUV = abs(uv);
                float edgeX = smoothstep(0.955, 0.985, absUV.x) * step(0.72, absUV.y);
                float edgeY = smoothstep(0.945, 0.985, absUV.y) * step(0.78, absUV.x);
                float borderFade = (smoothstep(0.978, 0.995, absUV.x) + smoothstep(0.972, 0.995, absUV.y)) * 0.35;
                float corners = saturate(edgeX + edgeY) * 0.9 + borderFade;

                // Soft breathing ambient glow
                float pulse = 0.88 + 0.12 * sin(t * 1.8);
                float radialWarmth = exp(-r * 2.2) * 0.18;

                float pattern = saturate(outerRing + innerRing + ticks + hexagram + corners + radialWarmth);
                float3 col = lerp(_GlowColor.rgb, _AccentColor.rgb, saturate(outerRing * 0.6 + corners * 0.5));

                float alpha = pattern * _Intensity * pulse * 0.62;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
