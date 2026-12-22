Shader "TLD/SkyDusk"
{
    Properties
    {
        _MainTex ("Sky (equirect)", 2D) = "grey" {}
        _Exposure ("Exposure", Float) = 1.0
        _Tint ("Tint", Color) = (1,1,1,1)
        _HorizonColor ("Horizon", Color) = (0.11,0.13,0.16,1)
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
                float horizon = saturate(d.y * 4.0 + 0.15);
                c = lerp(_HorizonColor.rgb, c, horizon);
                return fixed4(c, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
