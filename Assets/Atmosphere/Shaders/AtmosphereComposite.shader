// Water surface, underwater look, sky above water, height fog and local fog volumes in one full screen pass.
Shader "Hidden/Atmosphere/Composite"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #define MAX_LOCAL_FOG 8

            TEXTURE2D_X_FLOAT(_AtmosphereDepth);
            float _AtmosphereTime;

            // water
            float _WaterEnabled, _WaterLevel;
            float4 _Waves;      // amplitude, k, phase
            float4 _Ripples;    // strength, scale
            float4 _ShallowColor, _DeepColor;
            float4 _WaterFog;   // density, start, max opacity, color depth
            float4 _AbsorptionTint;
            float4 _Absorption; // per metre, distortion
            float4 _ShaftColor, _Shafts;    // frequency, slant, depth
            float4 _Caustics;   // intensity, scale, speed, depth
            float4 _SurfaceColor;   // a = opacity
            float4 _UndersideColor; // a = see through
            float _Reflectivity;
            float4 _BackdropReveal; // fade start, fade end, cover
            float4 _FoamColor;
            float _FoamWidth;
            float4 _WaterlineColor;
            float _WaterlineWidth;
            // sky
            float4 _SkyHorizon, _SkyZenith, _CloudColor, _SunColor, _SunDirection;
            float _BackdropDistance;
            // height fog
            float4 _HeightFogColor;
            float4 _HeightFog;  // density, base height, falloff, start
            float _HeightFogMaxOpacity;
            // local fog
            int _LocalFogCount;
            float4x4 _LocalFogWorldToLocal[MAX_LOCAL_FOG];
            float4 _LocalFogColor[MAX_LOCAL_FOG];   // a = density
            float4 _LocalFogParams[MAX_LOCAL_FOG];  // shape, softness, noise strength, noise scale
            float4 _LocalFogDrift[MAX_LOCAL_FOG];

            // ------------------------------------------------------------------ noise

            float Hash21(float2 p)
            {
                float3 p3 = frac(p.xyx * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            // x = value, yz = derivative
            float3 NoiseD(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                float2 du = 6 * f * (1 - f);
                float a = Hash21(i), b = Hash21(i + float2(1, 0)), c = Hash21(i + float2(0, 1)), d = Hash21(i + 1);
                float k = a - b - c + d;
                return float3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y,
                              du * (float2(b - a, c - a) + k * u.yx));
            }

            float Noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash31(i),                  Hash31(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash31(i + float3(0, 1, 0)), Hash31(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash31(i + float3(0, 0, 1)), Hash31(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash31(i + float3(0, 1, 1)), Hash31(i + 1),               f.x), f.y), f.z);
            }

            // ------------------------------------------------------------------ waves

            // Keep in sync with WaterSurface.GetHeight()
            float WaveHeight(float2 p)
            {
                float k = _Waves.y, t = _Waves.z;
                float h = 0.55 * sin(dot(p, float2(0.970, 0.243)) * k + t)
                        + 0.30 * sin(dot(p, float2(-0.800, 0.600)) * k * 1.87 + t * 1.37)
                        + 0.15 * sin(dot(p, float2(0.330, -0.944)) * k * 3.71 + t * 1.93);
                return _WaterLevel + h * _Waves.x;
            }

            float3 SurfaceNormal(float2 p, float dist)
            {
                float k = _Waves.y, t = _Waves.z;
                float2 g = 0;
                g += float2(0.970, 0.243)  * (0.55 * k        * cos(dot(p, float2(0.970, 0.243)) * k + t));
                g += float2(-0.800, 0.600) * (0.30 * k * 1.87 * cos(dot(p, float2(-0.800, 0.600)) * k * 1.87 + t * 1.37));
                g += float2(0.330, -0.944) * (0.15 * k * 3.71 * cos(dot(p, float2(0.330, -0.944)) * k * 3.71 + t * 1.93));
                g *= _Waves.x;

                float time = _AtmosphereTime;
                float2 q = p * _Ripples.y;
                g += (NoiseD(q + float2(time * 0.35, time * 0.21)).yz
                    + NoiseD(q * 2.3 - float2(time * 0.23, -time * 0.41)).yz * 0.6) * _Ripples.x;

                g /= 1 + dist * 0.03; // calm down far away to avoid sparkling noise
                return normalize(float3(-g.x, 1, -g.y));
            }

            // Distance along the ray to the water surface, or -1.
            float TraceSurface(float3 ro, float3 rd, bool under)
            {
                float amplitude = _Waves.x * 1.05 + 0.001;
                float ry = abs(rd.y) < 1e-5 ? 1e-5 : rd.y;
                float flatT = (_WaterLevel - ro.y) / ry;

                float a = (_WaterLevel - amplitude - ro.y) / ry;
                float b = (_WaterLevel + amplitude - ro.y) / ry;
                float t0 = max(min(a, b), 0);
                float t1 = max(a, b);
                if (t1 <= 0) return -1;
                if (t0 > 60) return flatT > 0 ? flatT : -1;

                float end = min(t1, t0 + 40);
                float side = under ? -1 : 1;
                float previous = t0;
                const int STEPS = 32;
                [loop] for (int i = 1; i <= STEPS; i++)
                {
                    float f = i / (float)STEPS;
                    float t = lerp(t0, end, f * sqrt(f));
                    float3 p = ro + rd * t;
                    if ((p.y - WaveHeight(p.xz)) * side < 0)
                    {
                        float lo = previous, hi = t;
                        for (int j = 0; j < 5; j++)
                        {
                            float mid = (lo + hi) * 0.5;
                            float3 m = ro + rd * mid;
                            if ((m.y - WaveHeight(m.xz)) * side < 0) hi = mid; else lo = mid;
                        }
                        return hi;
                    }
                    previous = t;
                }
                return (flatT > end) ? flatT : -1;
            }

            // ------------------------------------------------------------------ colors

            float3 SkyColor(float3 d)
            {
                float up = saturate(d.y);
                float3 col = lerp(_SkyHorizon.rgb, _SkyZenith.rgb, sqrt(saturate(up * 2.2)));

                float2 cuv = d.xz / (up + 0.12) * 1.3 + float2(_AtmosphereTime * 0.012, 0);
                float cloud = NoiseD(cuv * float2(0.6, 1.3)).x * 0.6 + NoiseD(cuv * 2.1 + 7.3).x * 0.28 + NoiseD(cuv * 4.7 + 1.9).x * 0.12;
                cloud = smoothstep(0.48, 0.78, cloud) * smoothstep(0.0, 0.1, up) * _CloudColor.a;
                col = lerp(col, _CloudColor.rgb, cloud);

                float s = saturate(dot(d, _SunDirection.xyz));
                col += _SunColor.rgb * (smoothstep(0.99975, 0.9999, s) * 4 + pow(s, 300) * 0.5 + pow(s, 20) * 0.18) * (1 - cloud * 0.7);
                return col;
            }

            float3 WaterFogColor(float y)
            {
                return lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0, 1, saturate((_WaterLevel - y) / _WaterFog.w)));
            }

            // Everything the water does to light travelling from tEnd back to tStart.
            float3 ApplyWater(float3 col, float3 ro, float3 rd, float tStart, float tEnd)
            {
                float len = max(0, tEnd - tStart);
                col *= lerp(1, _AbsorptionTint.rgb, 1 - exp(-len * _Absorption.x));
                float fog = min(1 - exp(-len * _WaterFog.x), _WaterFog.z);
                float y = ro.y + rd.y * min(tEnd, tStart + 35);
                return lerp(col, WaterFogColor(y), fog);
            }

            float Cells(float2 p, float t)
            {
                float2 i = floor(p), f = frac(p);
                float best = 8;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 h = 0.5 + 0.4 * sin(t + 6.2831 * Hash22(i + o));
                    float2 d = o + h - f;
                    best = min(best, dot(d, d));
                }
                return best;
            }

            float3 ApplyCaustics(float3 col, float3 p)
            {
                float below = _WaterLevel - p.y;
                if (below <= 0 || _Caustics.x <= 0) return col;
                float fade = exp(-below / _Caustics.w) * saturate(below * 3);
                float2 uv = float2(p.x + p.y * 0.35, p.z + p.y * 0.85) * _Caustics.y;
                float t = _AtmosphereTime * _Caustics.z;
                float c = min(Cells(uv + t * 0.08, t), Cells(uv * 1.31 - t * 0.11 + 5.2, t * 1.23));
                c = saturate(c * 2.4);
                c = c * c * c;
                return col * (1 + c * fade * _Caustics.x * 5);
            }

            float3 LightShafts(float3 ro, float3 rd, float tEnd)
            {
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float3 right = UNITY_MATRIX_V[0].xyz;
                float cosine = dot(rd, forward);
                if (cosine < 0.1) return 0;

                float sum = 0;
                float layer = 9.5;
                for (int i = 0; i < 4; i++)
                {
                    float t = layer / cosine;
                    layer *= 1.45;
                    if (t >= tEnd) continue;
                    float3 p = ro + rd * t;
                    float below = _WaterLevel - p.y;
                    if (below <= 0) continue;
                    float s = (dot(p.xz, right.xz) + below * _Shafts.y) * _Shafts.x + i * 13.7;
                    float n = NoiseD(float2(s + _AtmosphereTime * 0.13, i * 7.31)).x * 0.65
                            + NoiseD(float2(s * 2.7 - _AtmosphereTime * 0.21, i * 3.17 + 5)).x * 0.35;
                    float beam = smoothstep(0.5, 0.85, n);
                    float fade = exp(-below / _Shafts.z) * saturate(below * 1.5);
                    sum += beam * fade * saturate((tEnd - t) * 0.5);
                }
                return _ShaftColor.rgb * sum * 0.5;
            }

            // Bright rim where nearby objects pierce the surface (not where the water meets the backdrop).
            float Foam(float sceneDist, float tHit)
            {
                if (sceneDist >= _BackdropDistance) return 0;
                return (1 - saturate((sceneDist - tHit) / max(_FoamWidth, 1e-3))) * _FoamColor.a;
            }

            // ------------------------------------------------------------------ fog

            float3 ApplyHeightFog(float3 col, float3 ro, float3 rd, float tEnd)
            {
                float len = min(tEnd, 400) - _HeightFog.w;
                if (_HeightFog.x <= 0 || len <= 0) return col;

                float optical = 0, previous = 0;
                const int STEPS = 12;
                for (int i = 1; i <= STEPS; i++)
                {
                    float f = i / (float)STEPS;
                    float next = len * f * f;
                    float y = ro.y + rd.y * (_HeightFog.w + (previous + next) * 0.5);
                    optical += exp(-max(0, y - _HeightFog.y) * _HeightFog.z) * (next - previous);
                    previous = next;
                }
                float fog = min(1 - exp(-optical * _HeightFog.x), _HeightFogMaxOpacity);
                return lerp(col, _HeightFogColor.rgb, fog);
            }

            float3 ApplyLocalFog(float3 col, float3 ro, float3 rd, float tEnd, float jitter)
            {
                [loop] for (int v = 0; v < _LocalFogCount; v++)
                {
                    float4x4 m = _LocalFogWorldToLocal[v];
                    float3 o = mul(m, float4(ro, 1)).xyz;
                    float3 d = mul((float3x3)m, rd); // not normalized: t stays in world units

                    float3 inv = 1 / (abs(d) < 1e-6 ? 1e-6 : d);
                    float3 a = (-0.5 - o) * inv, b = (0.5 - o) * inv;
                    float3 lo = min(a, b), hi = max(a, b);
                    float t0 = max(max(lo.x, lo.y), max(lo.z, 0));
                    float t1 = min(min(hi.x, hi.y), min(hi.z, tEnd));
                    if (t1 <= t0) continue;

                    float4 params = _LocalFogParams[v];
                    const int STEPS = 14;
                    float stepLength = (t1 - t0) / STEPS;
                    float transmittance = 1;
                    for (int i = 0; i < STEPS; i++)
                    {
                        float t = t0 + (i + jitter) * stepLength;
                        float3 p = o + d * t;

                        float edge;
                        if (params.x < 0.5) // box
                        {
                            float3 q = saturate((1 - abs(p) * 2) / params.y);
                            edge = q.x * q.y * q.z;
                        }
                        else // ellipsoid
                        {
                            edge = saturate((1 - length(p) * 2) / params.y);
                        }
                        if (edge <= 0) continue;
                        edge = edge * edge * (3 - 2 * edge);

                        float3 n = (ro + rd * t - _LocalFogDrift[v].xyz * _AtmosphereTime) * params.w;
                        float noise = Noise3(n) * 0.65 + Noise3(n * 2.3 + 11.7) * 0.35;
                        float patchy = lerp(1, smoothstep(0.35, 0.7, noise) * 2, params.z);

                        transmittance *= exp(-_LocalFogColor[v].a * edge * patchy * stepLength);
                    }
                    col = lerp(_LocalFogColor[v].rgb, col, transmittance);
                }
                return col;
            }

            // How far this pixel's point on the near plane (the "lens") is above the water.
            float AboveSurface(float3 ro)
            {
                float time = _AtmosphereTime;
                // A little extra wobble, so the waterline is lively when the camera crosses it.
                float lens = (NoiseD(float2(ro.x * 11 + time * 0.9, ro.z * 11 + time * 0.6)).x - 0.5) * 0.025;
                return ro.y - (WaveHeight(ro.xz) + lens);
            }
        ENDHLSL

        Pass
        {
            Name "AtmosphereComposite"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // ------------------------------------------------------------------ main

            float DeviceDepth(float2 uv)
            {
                float d = SAMPLE_TEXTURE2D_X_LOD(_AtmosphereDepth, sampler_PointClamp, uv, 0).r;
            #if !UNITY_REVERSED_Z
                d = lerp(UNITY_NEAR_CLIP_VALUE, 1, d);
            #endif
                return d;
            }

            float3 ScenePosition(float2 uv) { return ComputeWorldSpacePosition(uv, DeviceDepth(uv), UNITY_MATRIX_I_VP); }

            float3 SceneColor(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);

                float3 ro = ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 scenePos = ScenePosition(uv);
                float sceneDist = length(scenePos - ro);
                float3 rd = (scenePos - ro) / max(sceneDist, 1e-4);
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);

                float3 col = source.rgb;
                float visibleDist = sceneDist; // how far the fog volumes reach

                if (_WaterEnabled > 0.5)
                {
                    float time = _AtmosphereTime;
                    float aboveSurface = AboveSurface(ro);
                    bool under = aboveSurface < 0;

                    float tHit = TraceSurface(ro, rd, under);
                    // Seen from above, the tall underwater backdrop does not exist: it must not block the water.
                    bool ghost = !under && sceneDist > _BackdropDistance && scenePos.y > _WaterLevel;
                    bool hit = tHit >= 0 && (tHit < sceneDist || ghost);
                    float3 hitPos = ro + rd * max(tHit, 0);

                    if (under)
                    {
                        float fogStart = _WaterFog.y;
                        if (!hit)
                        {
                            float2 wobble = float2(sin(uv.y * 38 + time * 1.7) + sin(uv.y * 17 - time * 1.1),
                                                   cos(uv.x * 31 + time * 1.3)) * 0.0012 * _Absorption.y;
                            col = SceneColor(uv + wobble);
                            if (sceneDist < _BackdropDistance) col = ApplyCaustics(col, scenePos);
                            col = ApplyWater(col, ro, rd, fogStart, sceneDist);
                            col += LightShafts(ro, rd, sceneDist);
                        }
                        else
                        {
                            // The surface seen from below. A real one would be a plain mirror at these angles,
                            // so this is deliberately stylized: moving bright ripples that things show through.
                            float3 n = SurfaceNormal(hitPos.xz, tHit);
                            float glint = saturate(0.5 + (n.x * 1.6 + n.z * 2.6) * 1.4);
                            glint = glint * glint * glint;
                            float3 surface = lerp(WaterFogColor(_WaterLevel - 2), _UndersideColor.rgb, 0.12 + glint * 0.88);

                            float2 offsetUV = uv + n.xz * 0.045;
                            float3 behindPos = ScenePosition(offsetUV);
                            if (behindPos.y < _WaterLevel || length(behindPos - ro) < tHit) { offsetUV = uv; behindPos = scenePos; }

                            float up = saturate(dot(rd, n));
                            float window = smoothstep(0.45, 0.8, up); // Snell's window when looking steeply up
                            float3 skyThrough = SkyColor(normalize(float3(rd.x, abs(rd.y) * 1.4, rd.z) + float3(n.x, 0, n.z) * 0.6));
                            if (length(behindPos - ro) < _BackdropDistance)
                                surface = lerp(surface, SceneColor(offsetUV), _UndersideColor.a);
                            else
                                surface = lerp(surface, skyThrough * _ShallowColor.rgb * 2.2, _UndersideColor.a * 0.35);
                            surface = lerp(surface, skyThrough, window);

                            float foam = Foam(sceneDist, tHit);
                            surface = lerp(surface, _FoamColor.rgb, foam);

                            col = ApplyWater(surface, ro, rd, fogStart, tHit);
                            visibleDist = tHit;

                            // The painted backdrop stays visible through the far part of the surface.
                            if (sceneDist >= _BackdropDistance)
                            {
                                float cover = (1 - smoothstep(_BackdropReveal.x, _BackdropReveal.y, tHit)) * _BackdropReveal.z;
                                float3 backdrop = ApplyWater(SceneColor(uv + n.xz * 0.012), ro, rd, fogStart, sceneDist);
                                col = lerp(backdrop, col, cover);
                                visibleDist = lerp(sceneDist, tHit, cover);
                            }
                            col += LightShafts(ro, rd, visibleDist);
                        }
                    }
                    else
                    {
                        if (hit)
                        {
                            float3 n = SurfaceNormal(hitPos.xz, tHit);

                            // what is below
                            float2 offsetUV = uv + n.xz * 0.03 * saturate(sceneDist - tHit);
                            float3 belowPos = ScenePosition(offsetUV);
                            if (belowPos.y > _WaterLevel) { offsetUV = uv; belowPos = scenePos; }
                            float belowDist = length(belowPos - ro);
                            // keep things close to the gameplay plane readable through the surface
                            float clarity = (1 - smoothstep(14, 24, belowDist)) * 0.6;

                            float3 below = _DeepColor.rgb;
                            if (belowDist < _BackdropDistance)
                            {
                                below = ApplyCaustics(SceneColor(offsetUV), belowPos);
                                below = ApplyWater(below, hitPos, rd, 0, (belowDist - tHit) * 2.5);
                            }
                            below = lerp(below, _SurfaceColor.rgb, _SurfaceColor.a * (1 - clarity));

                            // what is reflected
                            float3 r = reflect(rd, n);
                            r.y = abs(r.y);
                            float fresnel = 0.02 + 0.98 * pow(1 - saturate(dot(n, -rd)), 5);
                            col = lerp(below, SkyColor(r), fresnel * _Reflectivity * (1 - clarity));
                            col += _SunColor.rgb * pow(saturate(dot(r, _SunDirection.xyz)), 220) * 2.5;

                            float foam = Foam(sceneDist, tHit);
                            col = lerp(col, _FoamColor.rgb, foam);

                            // melt into the horizon
                            col = lerp(col, _SkyHorizon.rgb, saturate((tHit - 40) / 250) * 0.85);
                            visibleDist = tHit;
                        }
                        else if (sceneDist > _BackdropDistance)
                        {
                            // The sky is already here: the Background pass painted it before the
                            // transparent objects, so effects in front of it stay visible.
                            visibleDist = min(sceneDist, _BackdropDistance);
                        }
                    }

                    col = ApplyHeightFog(col, ro, rd, visibleDist);
                    col = ApplyLocalFog(col, ro, rd, visibleDist, jitter);

                    // the line where the camera itself cuts through the surface
                    if (_WaterlineWidth > 0)
                    {
                        float pixels = aboveSurface / max(fwidth(ro.y), 1e-7);
                        float lineMask = 1 - saturate(abs(pixels) / _WaterlineWidth);
                        float shade = (pixels < 0) ? 1 - saturate(-pixels / (_WaterlineWidth * 5)) : 0;
                        col *= 1 - shade * 0.35 * _WaterlineColor.a;
                        col = lerp(col, _WaterlineColor.rgb, smoothstep(0, 1, lineMask) * _WaterlineColor.a);
                    }
                }
                else
                {
                    col = ApplyHeightFog(col, ro, rd, visibleDist);
                    col = ApplyLocalFog(col, ro, rd, visibleDist, jitter);
                }

                return half4(col, source.a);
            }
            ENDHLSL
        }

        // Runs after the opaque objects and before the transparent ones.
        // Under water: fills the empty background with water, so the skybox never shows through.
        // Above water: paints sky over everything farther than the backdrop distance and writes depth
        // there, so that the underwater backdrop sprites do not draw over it.
        Pass
        {
            Name "AtmosphereBackground"
            ZTest LEqual
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex BackgroundVert
            #pragma fragment BackgroundFrag

            float4 BackgroundVert(uint id : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id, UNITY_RAW_FAR_CLIP_VALUE);
            }

            half4 BackgroundFrag(float4 positionCS : SV_POSITION, out float depth : SV_Depth) : SV_Target
            {
                float2 uv = positionCS.xy / _ScaledScreenParams.xy;
            #if UNITY_REVERSED_Z
                float farDepth = UNITY_RAW_FAR_CLIP_VALUE;
            #else
                float farDepth = 1; // in the -1..1 range that ComputeWorldSpacePosition expects here
            #endif
                float3 ro = ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 rd = normalize(ComputeWorldSpacePosition(uv, farDepth, UNITY_MATRIX_I_VP) - ro);

                // Writing "far" passes the depth test only where nothing has been drawn.
                depth = UNITY_RAW_FAR_CLIP_VALUE;

                if (AboveSurface(ro) < 0)
                    return half4(WaterFogColor(ro.y + rd.y * (_WaterFog.y + 35)), 1);

                float3 p = ro + rd * _BackdropDistance;
                if (p.y > _WaterLevel - _Waves.x)
                {
                    float4 clipPos = mul(UNITY_MATRIX_VP, float4(p, 1));
                    depth = clipPos.z / clipPos.w;
                #if !UNITY_REVERSED_Z
                    depth = depth * 0.5 + 0.5;
                #endif
                }
                return half4(SkyColor(rd), 1);
            }
            ENDHLSL
        }
    }
}
