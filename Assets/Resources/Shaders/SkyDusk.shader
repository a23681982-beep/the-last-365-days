Shader "TLD/SkyDusk"
{
    Properties
    {
        _MainTex ("Sky (equirect)", 2D) = "grey" {}
        _Exposure ("Exposure", Float) = 1.0
        _Tint ("Tint", Color) = (1,1,1,1)
        _HorizonColor ("Horizon", Color) = (0.11,0.13,0.16,1)
        _SunDir ("Sun direction", Vector) = (0.3,0.12,0.9,0)
        _SunColor ("Sun colour", Color) = (1.0,0.62,0.32,1)
        _SunPower ("Sun glow", Float) = 6.0
        _SunSize ("Sun size", Float) = 0.9993
        _CloudColor ("Cloud colour", Color) = (0.52,0.47,0.50,1)
        _CloudAmount ("Cloud amount", Float) = 0.55
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Exposure;
            float4 _Tint;
            float4 _HorizonColor;
            float4 _SunDir;
            float4 _SunColor;
            float _SunPower;
            float _SunSize;
            float4 _CloudColor;
            float _CloudAmount;

            float hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c2 = hash21(i + float2(0.0, 1.0));
                float d2 = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c2, d2, f.x), f.y);
            }
            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * vnoise(p); p *= 2.03; a *= 0.5; }
                return v;
            }

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float u = atan2(d.z, d.x) * 0.15915494 + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * 0.31830989 + 0.5;
                float3 c = tex2D(_MainTex, float2(u, v)).rgb * _Exposure * _Tint.rgb;

                // warm glow around the sun, so the sky has a direction
                float3 sunDir = normalize(_SunDir.xyz);
                float cosAngle = dot(d, sunDir);
                float glow = pow(saturate(cosAngle), _SunPower);
                c += _SunColor.rgb * glow * 1.6;

                // A thin broken cloud layer: without it the sky is a clean gradient and
                // reads as a backdrop rather than as weather.
                float2 cuv = float2(u * 7.0, v * 11.0);
                float clouds = fbm(cuv + float2(_Time.y * 0.004, 0.0));
                float mask = smoothstep(0.02, 0.30, d.y) * (1.0 - smoothstep(0.45, 0.95, d.y));
                float band = smoothstep(0.52, 0.86, clouds) * mask * _CloudAmount;
                float3 cloudLit = _CloudColor.rgb * (0.65 + 0.9 * glow);
                c = lerp(c, cloudLit, band);
                float disc = smoothstep(_SunSize, 1.0, cosAngle);
                c += _SunColor.rgb * disc * 8.0;

                // haze into the horizon colour so the fog meets the sky
                float horizon = saturate(d.y * 4.0 + 0.18);
                c = lerp(_HorizonColor.rgb, c, horizon);
                return fixed4(c, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
