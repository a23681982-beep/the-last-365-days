Shader "TLD/HDRIsky"
{
    // A photographed sky. The HDRI is an equirectangular panorama; the direction under
    // each pixel is turned back into latitude/longitude and sampled. Because the sun in
    // the panorama and the sun light in the scene are placed from the same direction, the
    // shadows and the sky agree, which is what makes a frame read as a photograph rather
    // than as a scene lit by hand.
    Properties
    {
        _MainTex ("HDRI", 2D) = "grey" {}
        _Exposure ("Exposure", Float) = 0.55
        _Rotation ("Rotation", Float) = 0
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
            float _Rotation;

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
                float u = atan2(dir.z, dir.x) * 0.15915494 + 0.5 + _Rotation;
                float v = asin(clamp(dir.y, -1.0, 1.0)) * 0.31830989 + 0.5;
                float3 c = tex2D(_MainTex, float2(u, v)).rgb;
                return fixed4(c * _Exposure, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
