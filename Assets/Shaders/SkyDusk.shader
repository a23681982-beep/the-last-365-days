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
