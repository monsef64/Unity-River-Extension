Shader "RiverExtension/River Water (BRP)"
{
    // Lightweight Built-in Render Pipeline water.
    //
    // Reflections come from the planar reflection texture rendered by the
    // RiverWater component (mirrored camera), falling back to a sky gradient
    // where no planar reflection is available. No GrabPass and no ray-marching:
    // per pixel this shader does a single depth sample (shore fade), a handful
    // of value-noise lookups (flow normals) and one reflection sample.
    Properties
    {
        _Color ("Deep Color", Color) = (0.05, 0.25, 0.35, 1)
        _ShallowColor ("Shallow Color", Color) = (0.30, 0.60, 0.65, 1)
        _ReflectionColor ("Reflection Tint", Color) = (1, 1, 1, 1)
        _SkyZenithColor ("Sky Zenith", Color) = (0.20, 0.40, 0.70, 1)
        _SkyHorizonColor ("Sky Horizon", Color) = (0.70, 0.85, 0.95, 1)
        _SunDirection ("Sun Direction", Vector) = (0.3, 0.5, 0.2, 0)
        _SunColor ("Sun Color", Color) = (1, 0.95, 0.80, 1)
        _SunIntensity ("Sun Intensity", Range(0, 10)) = 2
        _FlowSpeed ("Flow Speed", Range(-5, 5)) = 1
        _FlowScale ("Flow Scale", Range(0.01, 2)) = 0.08
        _Distortion ("Normal Distortion", Range(0, 2)) = 0.35
        _DetailScale ("Detail Scale", Range(0.1, 5)) = 1.5
        _FresnelPower ("Fresnel Power", Range(0.1, 5)) = 3
        _ReflectionIntensity ("Reflection Intensity", Range(0, 3)) = 1
        _Opacity ("Opacity", Range(0, 1)) = 0.92
        _DepthFade ("Depth Fade Distance", Range(0.1, 10)) = 2.5
        _FoamAmount ("Foam Amount", Range(0, 2)) = 0.6
        _FoamThreshold ("Foam Threshold", Range(0, 2)) = 0.4
        // Set to 1 by RiverWater while it renders the planar reflection.
        [HideInInspector] _UsePlanarReflection ("Use Planar Reflection", Float) = 0
        [HideInInspector] _ReflectionTex ("Planar Reflection (auto)", 2D) = "black" {}
        // _ReflectionMatrix is set by RiverWater via Material.SetMatrix.
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _ReflectionTex;
            float4x4 _ReflectionMatrix;
            float _UsePlanarReflection;
            // Not declared by any include — Unity's own shaders declare it too.
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            fixed4 _Color;
            fixed4 _ShallowColor;
            fixed4 _ReflectionColor;
            fixed4 _SkyZenithColor;
            fixed4 _SkyHorizonColor;
            float4 _SunDirection;
            fixed4 _SunColor;
            float _SunIntensity;
            float _FlowSpeed;
            float _FlowScale;
            float _Distortion;
            float _DetailScale;
            float _FresnelPower;
            float _ReflectionIntensity;
            float _Opacity;
            float _DepthFade;
            float _FoamAmount;
            float _FoamThreshold;

            // ---- Procedural noise (no texture dependency) ------------------
            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                float eyeDepth : TEXCOORD3;
                float3 worldTangent : TEXCOORD4;
                float3 worldSide : TEXCOORD5;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screenPos = ComputeScreenPos(o.pos);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                o.eyeDepth = -UnityObjectToViewPos(v.vertex).z;
                float3 tangentWS = normalize(mul((float3x3)unity_ObjectToWorld, v.tangent.xyz));
                o.worldTangent = tangentWS;
                float3 sideWS = normalize(cross(float3(0, 1, 0), tangentWS));
                o.worldSide = sideWS;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // UV.y is metres along the river; scroll it for flow.
                float2 flowUV = i.uv * _FlowScale;
                flowUV.y -= _Time.y * _FlowSpeed * _FlowScale;
                float2 p1 = flowUV * _DetailScale;
                float2 p2 = flowUV * _DetailScale * 2.7
                    + float2(_Time.y * _FlowSpeed * _FlowScale * _DetailScale * 0.6,
                             _Time.y * _FlowSpeed * _FlowScale * _DetailScale * 1.3);

                // ---- Flow normal from a two-layer height field --------------
                // Six single-octave noise lookups total (vs. dozens of FBM
                // octaves in the old SSR shader).
                float e = 0.07;
                float h = Noise(p1) * 0.65 + Noise(p2) * 0.35;
                float hx = Noise(p1 + float2(e, 0.0)) * 0.65 + Noise(p2 + float2(e, 0.0)) * 0.35;
                float hz = Noise(p1 + float2(0.0, e)) * 0.65 + Noise(p2 + float2(0.0, e)) * 0.35;
                float3 perturb = float3(hx - h, 0.0, hz - h) * (_Distortion * 6.0);
                // perturb.x = across-river (side), perturb.z = along-river (tangent)
                float3 normalWS = normalize(i.worldSide * perturb.x + float3(0, 1, 0) + i.worldTangent * perturb.z);

                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float fresnel = pow(1.0 - max(dot(viewDir, normalWS), 0.0), _FresnelPower);
                fresnel = clamp(fresnel * _ReflectionIntensity, 0.0, 1.0);
                float3 reflectDir = reflect(-viewDir, normalWS);

                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                // ---- Shore depth fade (single depth sample) -----------------
                float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, screenUV));
                float depthDiff = max(sceneDepth - i.eyeDepth, 0.0);
                float depthFade = clamp(depthDiff / _DepthFade, 0.0, 1.0);

                // Water body: tint that blends over the scene through normal
                // alpha blending (no GrabPass screen copy).
                float3 waterTint = lerp(_ShallowColor.rgb, _Color.rgb, depthFade);
                float3 baseColor = waterTint;

                // ---- Reflection: planar (RiverWater) or sky gradient --------
                float3 sky = lerp(_SkyHorizonColor.rgb, _SkyZenithColor.rgb,
                                  pow(max(reflectDir.y, 0.0), 0.6));
                float3 reflectionColor = sky;
                if (_UsePlanarReflection > 0.5)
                {
                    float4 reflClip = mul(_ReflectionMatrix, float4(i.worldPos, 1.0));
                    if (reflClip.w > 0.0)
                    {
                        float2 reflUV = reflClip.xy / reflClip.w * 0.5 + 0.5;
                        float inBounds = step(0.0, reflUV.x) * step(reflUV.x, 1.0)
                                       * step(0.0, reflUV.y) * step(reflUV.y, 1.0);
                        float2 edge = min(reflUV, 1.0 - reflUV);
                        float edgeFade = clamp(min(edge.x, edge.y) * 6.0, 0.0, 1.0);
                        float3 planar = tex2D(_ReflectionTex, reflUV).rgb;
                        reflectionColor = lerp(sky, planar, inBounds * edgeFade);
                    }
                }
                reflectionColor *= _ReflectionColor.rgb;

                // ---- Sun specular ------------------------------------------
                float3 sunDir = normalize(_SunDirection.xyz);
                float spec = pow(max(dot(reflectDir, sunDir), 0.0), 128.0) * _SunIntensity;

                // ---- Shore foam --------------------------------------------
                float foamNoise = Noise(flowUV * _DetailScale * 3.0
                                        + float2(0.0, -_Time.y * _FlowSpeed * 0.2));
                float foam = clamp(smoothstep(_FoamThreshold, 0.0, depthDiff)
                                   * _FoamAmount
                                   * smoothstep(0.3, 0.7, foamNoise), 0.0, 1.0);

                float3 finalColor = lerp(baseColor, reflectionColor, fresnel);
                finalColor += spec * _SunColor.rgb;
                finalColor = lerp(finalColor, float3(1, 1, 1), foam * 0.8);

                // Solid where reflective, slightly translucent overhead so the
                // riverbed shows through.
                float alpha = clamp(lerp(_Opacity, 1.0, fresnel), 0.0, 1.0);
                return fixed4(finalColor, alpha);
            }
            ENDCG
        }
    }

    FallBack "Standard"
}
