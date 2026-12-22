Shader "Hidden/TLD/PostFX"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // 0 - bright pass
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBright
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Threshold;
            fixed4 fragBright (v2f_img i) : SV_Target
            {
                fixed3 c = tex2D(_MainTex, i.uv).rgb;
                float lum = dot(c, float3(0.2126, 0.7152, 0.0722));
                float k = saturate((lum - _Threshold) / max(0.0001, 1.0 - _Threshold));
                return fixed4(c * k, 1.0);
            }
            ENDCG
        }

        // 1 - blur
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlur
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _BlurDir;
            fixed4 fragBlur (v2f_img i) : SV_Target
            {
                float2 d = _BlurDir.xy;
                fixed3 sum = tex2D(_MainTex, i.uv).rgb * 0.2270270;
                sum += tex2D(_MainTex, i.uv + d * 1.3846154).rgb * 0.3162162;
                sum += tex2D(_MainTex, i.uv - d * 1.3846154).rgb * 0.3162162;
                sum += tex2D(_MainTex, i.uv + d * 3.2307692).rgb * 0.0702703;
                sum += tex2D(_MainTex, i.uv - d * 3.2307692).rgb * 0.0702703;
                return fixed4(sum, 1.0);
            }
            ENDCG
        }

        // 2 - atmosphere, tonemap, grade, vignette, grain
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragComposite
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _BloomTex;
            sampler2D _CameraDepthTexture;

            float _Exposure;
            float _Contrast;
            float _Saturation;
            float _BloomIntensity;
            float _Vignette;
            float _Grain;
            float4 _ShadowTint;
            float4 _HighlightTint;
            float4 _FogNear;      // rgb colour, a = density
            float4 _FogFar;       // rgb colour at the horizon, a = max distance the fog reaches
            float _FogStart;

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            // FXAA 3.11 (console variant). MSAA fixes geometry edges but leaves the thin
            // stuff - railings, window frames, a crowd at distance - shimmering, and that
            // shimmer is what "بيكسلات كتير" means. This is the cheap, reliable answer.
            float fxLuma(float3 c)
            {
                return dot(c, float3(0.299, 0.587, 0.114));
            }

            float3 fxFetch(float2 uv)
            {
                return tex2D(_MainTex, uv).rgb;
            }

            float3 ApplyFXAA(float2 uv)
            {
                float2 px = _MainTex_TexelSize.xy;
                float3 rgbM = fxFetch(uv);
                float3 rgbNW = fxFetch(uv + float2(-px.x, -px.y));
                float3 rgbNE = fxFetch(uv + float2(px.x, -px.y));
                float3 rgbSW = fxFetch(uv + float2(-px.x, px.y));
                float3 rgbSE = fxFetch(uv + float2(px.x, px.y));

                float lM = fxLuma(rgbM);
                float lNW = fxLuma(rgbNW);
                float lNE = fxLuma(rgbNE);
                float lSW = fxLuma(rgbSW);
                float lSE = fxLuma(rgbSE);

                float lMin = min(lM, min(min(lNW, lNE), min(lSW, lSE)));
                float lMax = max(lM, max(max(lNW, lNE), max(lSW, lSE)));

                if (lMax - lMin < max(0.0312, lMax * 0.125)) return rgbM;

                float2 dir = float2(-((lNW + lNE) - (lSW + lSE)), (lNW + lSW) - (lNE + lSE));
                float dirReduce = max((lNW + lNE + lSW + lSE) * 0.25 * 0.03125, 1.0 / 128.0);
                float rcpDirMin = 1.0 / (min(abs(dir.x), abs(dir.y)) + dirReduce);
                dir = clamp(dir * rcpDirMin, -8.0, 8.0) * px;

                float3 rgbA = 0.5 * (fxFetch(uv + dir * (1.0 / 3.0 - 0.5)) + fxFetch(uv + dir * (2.0 / 3.0 - 0.5)));
                float3 rgbB = rgbA * 0.5 + 0.25 * (fxFetch(uv + dir * -0.5) + fxFetch(uv + dir * 0.5));
                float lB = fxLuma(rgbB);
                return (lB < lMin || lB > lMax) ? rgbA : rgbB;
            }

            fixed4 fragComposite (v2f_img i) : SV_Target
            {
                float3 c = ApplyFXAA(i.uv);

                // ---- distance atmosphere, coloured like the sky ----
                float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
                float eye = LinearEyeDepth(rawDepth);
                float span = max(0.001, _FogFar.a - _FogStart);
                float t = saturate((eye - _FogStart) / span);
                float fogAmount = 1.0 - exp(-t * t * 3.2);
                // the sky is at the far plane and must keep its own colour
                fogAmount *= step(eye, _FogFar.a * 0.985);
                float3 fogCol = lerp(_FogNear.rgb, _FogFar.rgb, saturate(i.uv.y * 0.85 + 0.15));
                c = lerp(c, fogCol, saturate(fogAmount));

                // ---- bloom ----
                float3 b = tex2D(_BloomTex, i.uv).rgb;
                c += b * _BloomIntensity;
                c *= _Exposure;

                // ---- tonemap ----
                c = (c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14);
                c = saturate(c);

                // ---- grade ----
                c = pow(c, 1.0 / 2.2);
                c = (c - 0.5) * _Contrast + 0.5;
                float lum = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = lerp(float3(lum, lum, lum), c, _Saturation);
                float3 tint = lerp(_ShadowTint.rgb, _HighlightTint.rgb, saturate(lum * 1.15));
                c *= tint;
                // lift the blacks a touch so shadows read as air, not as holes
                c = saturate(c);
                c = c * 0.97 + 0.018;
                c = pow(c, 2.2);

                // ---- vignette ----
                float2 d = i.uv - 0.5;
                float v = saturate(1.0 - dot(d, d) * _Vignette * 2.4);
                c *= lerp(1.0, v, 0.85);

                // ---- grain ----
                float g = hash(i.uv * _ScreenParams.xy + _Time.y) - 0.5;
                c += g * _Grain;

                return fixed4(max(c, 0.0), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
