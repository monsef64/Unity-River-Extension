Shader "RiverExtension/River Water SSR (BRP)"
{
    // Built-in Render Pipeline ONLY.
    // True screen-space reflections: the reflected ray is marched in view
    // space against _CameraDepthTexture; on a hit the scene colour captured
    // by the GrabPass (_GrabTexture) is sampled at the hit UV. On a miss a
    // planar reflection (if RiverWater provides one) or a sky gradient is
    // used. Refraction, shore depth fade and foam use the same buffers.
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
        _RefractionStrength ("Refraction Strength", Range(0, 0.5)) = 0.05
        _Opacity ("Opacity", Range(0, 1)) = 0.92
        _DepthFade ("Depth Fade Distance", Range(0.1, 10)) = 2.5
        _FoamAmount ("Foam Amount", Range(0, 2)) = 0.6
        _FoamThreshold ("Foam Threshold", Range(0, 2)) = 0.4
        _SSRSteps ("SSR Steps", Range(1, 64)) = 32
        _SSRMaxDistance ("SSR Max Distance", Range(1, 100)) = 40
        _SSRThickness ("SSR Thickness", Range(0, 2)) = 0.5
        [HideInInspector] _ReflectionTex ("Planar Reflection (auto)", 2D) = "black" {}
        // _ReflectionMatrix is set by RiverWater via Material.SetMatrix (not a
        // ShaderLab property, so it defaults to identity in the shader).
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

        // Capture the opaque scene colour for refraction + SSR sampling.
        GrabPass { "_GrabTexture" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            // Not declared by any include — Unity's own shaders declare it too.
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            sampler2D _GrabTexture;
            sampler2D _ReflectionTex;
            float4x4 _ReflectionMatrix;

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
            float _RefractionStrength;
            float _Opacity;
            float _DepthFade;
            float _FoamAmount;
            float _FoamThreshold;
            float _SSRSteps;
            float _SSRMaxDistance;
            float _SSRThickness;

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

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    v += a * Noise(p);
                    p *= 2.03;
                    a *= 0.5;
                }
                return v;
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

                // ---- Perturbed water normal (two scrolling noise layers) ---
                float2 p1 = flowUV * _DetailScale + float2(0.0, -_Time.y * _FlowSpeed * _FlowScale * _DetailScale * 1.7);
                float2 p2 = flowUV * _DetailScale * 2.7 + float2(_Time.y * _FlowSpeed * _FlowScale * 0.6, _Time.y * _FlowSpeed * _FlowScale * 1.3);
                float n1 = Fbm(p1);
                float n2 = Fbm(p2);
                float e = 0.08;
                float gx = (Fbm(p1 + float2(e, 0.0)) - n1) + (Fbm(p2 + float2(e, 0.0)) - n2) * 0.5;
                float gz = (Fbm(p1 + float2(0.0, e)) - n1) + (Fbm(p2 + float2(0.0, e)) - n2) * 0.5;
                float3 perturb = float3(gx, 0.0, gz) * _Distortion * 4.0;
                // perturb.x = across-river (side), perturb.z = along-river (tangent)
                float3 normalWS = normalize(i.worldSide * perturb.x + float3(0, 1, 0) + i.worldTangent * perturb.z);

                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float fresnel = pow(1.0 - max(dot(viewDir, normalWS), 0.0), _FresnelPower);
                fresnel = clamp(fresnel * _ReflectionIntensity, 0.0, 1.0);
                float3 reflectDir = reflect(-viewDir, normalWS);

                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                // ---- Depth / shore fade ------------------------------------
                float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, screenUV));
                float depthDiff = max(sceneDepth - i.eyeDepth, 0.0);
                float depthFade = clamp(depthDiff / _DepthFade, 0.0, 1.0);

                // ---- Refraction (distorted GrabPass sample) ----------------
                float2 refractOffset = perturb.xz * _RefractionStrength * (1.0 - fresnel * 0.5);
                float2 refractUV = clamp(screenUV + refractOffset, 0.001, 0.999);
                float3 refractionColor = tex2D(_GrabTexture, refractUV).rgb;
                float3 waterTint = lerp(_ShallowColor.rgb, _Color.rgb, depthFade);
                float3 baseColor = refractionColor * waterTint * 1.6 + waterTint * 0.10;

                // ---- Screen-space reflection ray-march ---------------------
                float3 reflectionColor = float3(0, 0, 0);
                bool ssrHit = false;
                float2 hitUV = screenUV;

                float3 viewPos = mul(UNITY_MATRIX_V, float4(i.worldPos, 1.0)).xyz;
                float3 viewNormal = mul((float3x3)UNITY_MATRIX_V, normalWS);
                float3 viewReflect = mul((float3x3)UNITY_MATRIX_V, reflectDir);

                if (viewReflect.z < 0.0)
                {
                    float3 rayPos = viewPos + viewNormal * 0.05 + viewReflect * 0.1;
                    float stepSize = _SSRMaxDistance / max(_SSRSteps, 1.0);

                    for (int s = 0; s < 64; s++)
                    {
                        if (s >= _SSRSteps) break;
                        rayPos += viewReflect * stepSize;
                        if (rayPos.z > -0.1) break;

                        float4 rayClip = mul(UNITY_MATRIX_P, float4(rayPos, 1.0));
                        if (rayClip.w <= 0.0) break;
                        float2 uv = rayClip.xy / rayClip.w * 0.5 + 0.5;
                        if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) break;

                        float sceneD = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
                        float rayD = -rayPos.z;
                        if (rayD > sceneD - _SSRThickness)
                        {
                            // Binary-search refinement between previous and current step.
                            float3 lo = rayPos - viewReflect * stepSize;
                            float3 hi = rayPos;
                            for (int r = 0; r < 8; r++)
                            {
                                float3 mid = (lo + hi) * 0.5;
                                float4 mc = mul(UNITY_MATRIX_P, float4(mid, 1.0));
                                if (mc.w <= 0.0) break;
                                float2 muv = mc.xy / mc.w * 0.5 + 0.5;
                                float md = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, muv));
                                float mray = -mid.z;
                                if (mray > md) hi = mid; else lo = mid;
                            }
                            float4 hc = mul(UNITY_MATRIX_P, float4(hi, 1.0));
                            if (hc.w > 0.0)
                            {
                                hitUV = hc.xy / hc.w * 0.5 + 0.5;
                                ssrHit = true;
                            }
                            break;
                        }
                    }
                }

                if (ssrHit)
                {
                    reflectionColor = tex2D(_GrabTexture, hitUV).rgb;
                    float2 edge = min(hitUV, 1.0 - hitUV);
                    float edgeFade = clamp(min(edge.x, edge.y) * 8.0, 0.0, 1.0);
                    reflectionColor *= edgeFade;
                    // Fade to sky where the hit is near the screen edge.
                    float3 sky = lerp(_SkyHorizonColor.rgb, _SkyZenithColor.rgb, pow(max(reflectDir.y, 0.0), 0.6));
                    reflectionColor = lerp(sky, reflectionColor, edgeFade);
                }
                else
                {
                    // Fallback: planar reflection if RiverWater supplied one, else sky.
                    float3 sky = lerp(_SkyHorizonColor.rgb, _SkyZenithColor.rgb, pow(max(reflectDir.y, 0.0), 0.6));
                    float4 reflClip = mul(_ReflectionMatrix, float4(i.worldPos, 1.0));
                    if (reflClip.w > 0.0)
                    {
                        float2 reflUV = reflClip.xy / reflClip.w * 0.5 + 0.5;
                        float inBounds = step(0.0, reflUV.x) * step(reflUV.x, 1.0) * step(0.0, reflUV.y) * step(reflUV.y, 1.0);
                        float3 planar = tex2D(_ReflectionTex, reflUV).rgb;
                        reflectionColor = lerp(sky, planar, inBounds);
                    }
                    else
                    {
                        reflectionColor = sky;
                    }
                }
                reflectionColor *= _ReflectionColor.rgb;

                // ---- Sun specular ------------------------------------------
                float3 sunDir = normalize(_SunDirection.xyz);
                float spec = pow(max(dot(reflectDir, sunDir), 0.0), 128.0) * _SunIntensity;
                float3 sunColor = spec * _SunColor.rgb;

                // ---- Shore foam --------------------------------------------
                float foamNoise = Fbm(flowUV * _DetailScale * 3.0 + float2(0.0, -_Time.y * _FlowSpeed * 0.2));
                float foam = smoothstep(_FoamThreshold, 0.0, depthDiff) * _FoamAmount * smoothstep(0.3, 0.7, foamNoise);
                foam = clamp(foam, 0.0, 1.0);

                float3 finalColor = lerp(baseColor, reflectionColor, fresnel);
                finalColor += sunColor;
                finalColor = lerp(finalColor, float3(1, 1, 1), foam * 0.8);

                float alpha = _Opacity * clamp(0.35 + depthFade, 0.0, 1.0);
                return fixed4(finalColor, alpha);
            }
            ENDCG
        }
    }

    FallBack "Standard"
}
