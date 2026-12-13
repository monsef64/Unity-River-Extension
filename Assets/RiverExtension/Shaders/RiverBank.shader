Shader "RiverExtension/River Bank (BRP)"
{
    // Built-in Render Pipeline only. Simple Standard surface shader for the
    // generated bank ribbons. UV.x goes across the bank, UV.y is metres
    // along the river, so set the texture tiling to taste.
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Bump Scale", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        CGPROGRAM
        #pragma surface surf Standard fullshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        float _Smoothness;
        float _BumpScale;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Alpha = c.a;
            o.Smoothness = _Smoothness;
            float3 bump = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Normal = normalize(lerp(float3(0, 0, 1), bump, _BumpScale));
        }
        ENDCG
    }

    FallBack "Standard"
}
