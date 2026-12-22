Shader "TLD/AtmosphericSky"
{
    // An analytic sky: Rayleigh-ish blue overhead, a pale washed horizon, a warm haze
    // band low down and a real sun disc. It replaces the flat two-colour gradient that
    // made the street look like a painted backdrop, and because it lives in Resources it
    // survives a player build (Shader.Find on a built-in does not).
    Properties
    {
        _SkyTint ("Sky tint", Color) = (0.52, 0.60, 0.78, 1)
        _GroundColor ("Ground colour", Color) = (0.22, 0.21, 0.20, 1)
        _Exposure ("Exposure", Float) = 1.0
        _SunSize ("Sun size", Float) = 0.0009
        _SunDir ("Sun direction", Vector) = (0, 0.6, 0.8, 0)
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

            float4 _SkyTint;
            float4 _GroundColor;
            float _Exposure;
            float _SunSize;
            float4 _SunDir;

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
                float3 dir = normalize(i.dir);
                float up = saturate(dir.y);
                float3 sunDir = normalize(_SunDir.xyz);
                float sunDot = saturate(dot(dir, sunDir));

                // Blue zenith, pale horizon. The exponent controls how fast the blue
                // arrives as you look up; 0.45 keeps a wide pale band at eye level, which
                // is what real haze does.
                float3 zenith = float3(0.26, 0.38, 0.56) * _SkyTint.rgb * 2.0;
                float3 horizon = float3(0.58, 0.66, 0.78);
                float3 sky = lerp(horizon, zenith, pow(up, 0.45));

                // Warm haze hugging the horizon.
                sky += float3(0.30, 0.26, 0.20) * pow(1.0 - up, 10.0) * 0.40;

                // Forward scattering around the sun: a broad glow plus a tighter core.
                sky += float3(1.00, 0.90, 0.74) * pow(sunDot, 8.0) * 0.10;
                sky += float3(1.00, 0.94, 0.84) * pow(sunDot, 90.0) * 0.85;

                // The disc itself. HDR, so the tonemapper and the bloom pick it up.
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.35, sunDot);
                sky += float3(1.0, 0.96, 0.90) * disc * 14.0;

                // Below the horizon: ground bounce, fading into the haze band.
                float3 ground = lerp(_GroundColor.rgb, horizon * 0.45, saturate(-dir.y * 2.5));
                sky = lerp(sky, ground, saturate(-dir.y * 12.0));

                return fixed4(sky * _Exposure, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
