// Procedural URP shader for Arena 2's magical cloud boundary walls.
// Renders billowing, domain-warped twilight clouds with moonlit cyan-lavender rim crests,
// flowing arcane aurora wisps, and twinkling stardust motes.
// Uses premultiplied alpha (Blend One OneMinusSrcAlpha) so dense outer cloud banks
// occlude cleanly while glowing inner crests and stardust trigger URP Bloom.
Shader "ForgottenKing/MagicalCloudWall"
{
    Properties
    {
        [Header(Cloud Palette)]
        _ShadowColor ("Shadow Color", Color) = (0.06, 0.09, 0.24, 1)
        _MidColor ("Midtone Color", Color) = (0.19, 0.33, 0.66, 1)
        _RimColor ("Rim Highlight Color", Color) = (0.64, 0.88, 1.0, 1)
        _AuroraColor ("Aurora Accent Color", Color) = (0.58, 0.38, 1.0, 1)
        _SparkColor ("Stardust Color", Color) = (0.85, 0.96, 1.0, 1)

        [Header(Layout)]
        // (worldLength, worldThickness, edgeDirX, edgeDirY)
        // edgeDir: (+1,0)=leftWall (fluffy on right), (-1,0)=rightWall (fluffy on left), (0,-1)=topWall (fluffy on bottom)
        _WallDimensions ("Wall Dimensions & Edge Dir", Vector) = (25, 6, 1, 0)
        _EndFade ("End Fade (world units)", Range(0, 8)) = 1.5
        _Seed ("Layer Seed", Float) = 0.0

        [Header(Cloud Shape and Motion)]
        _CloudScale ("Cloud Scale", Range(0.05, 1.2)) = 0.24
        _DriftSpeed ("Drift Speed", Range(-2.0, 2.0)) = 0.32
        _BillowSpeed ("Billow Speed", Range(0.0, 2.0)) = 0.28
        _EdgeReach ("Inner Edge Reach", Range(0.2, 0.9)) = 0.64
        _EdgeBillow ("Edge Billow Amplitude", Range(0.05, 0.5)) = 0.26
        _EdgeSoftness ("Edge Softness", Range(0.04, 0.45)) = 0.17
        _Opacity ("Opacity", Range(0, 1)) = 0.96

        [Header(Magical Glow and Stardust)]
        _RimGlow ("Rim Glow Intensity", Range(0, 4)) = 1.45
        _AuroraIntensity ("Aurora Intensity", Range(0, 2.5)) = 0.65
        _SparkDensity ("Stardust Density", Range(0.1, 2.5)) = 0.85
        _SparkIntensity ("Stardust Intensity", Range(0, 5)) = 2.1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShadowColor;
                float4 _MidColor;
                float4 _RimColor;
                float4 _AuroraColor;
                float4 _SparkColor;

                float4 _WallDimensions;
                float  _EndFade;
                float  _Seed;

                float  _CloudScale;
                float  _DriftSpeed;
                float  _BillowSpeed;
                float  _EdgeReach;
                float  _EdgeBillow;
                float  _EdgeSoftness;
                float  _Opacity;

                float  _RimGlow;
                float  _AuroraIntensity;
                float  _SparkDensity;
                float  _SparkIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p)
            {
                float n = Hash21(p);
                return float2(n, Hash21(p + n * 17.31 + 3.17));
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i + float2(0.0, 0.0));
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // 4-octave smooth FBM for billowing cloud volumes
            float Fbm(float2 p)
            {
                float value = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    value += amp * ValueNoise(p);
                    p = mul(rot, p) * 2.04 + float2(13.7, 9.2);
                    amp *= 0.5;
                }
                return value;
            }

            // Procedural twinkling stardust motes in world-scaled coordinates
            float StardustLayer(float2 worldPos, float density, float t, float seedOffset)
            {
                float2 grid = worldPos * density;
                float2 cell = floor(grid);
                float2 local = frac(grid) - 0.5;

                float2 rnd = Hash22(cell + seedOffset);
                // Keep only a sparse subset of cells so motes look delicate, not noisy
                float exists = step(0.68, Hash21(cell + seedOffset * 1.9 + 5.1));

                float2 offset = (rnd - 0.5) * 0.62;
                offset.x += sin(t * (0.9 + rnd.y) + rnd.x * 6.2831) * 0.12;
                offset.y += cos(t * (0.7 + rnd.x) + rnd.y * 6.2831) * 0.12;

                float dist = length(local - offset);
                float twinkle = 0.5 + 0.5 * sin(t * (2.4 + rnd.x * 3.8) + rnd.y * 6.2831);
                twinkle = pow(twinkle, 2.2);

                float core = smoothstep(0.11, 0.0, dist);
                float halo = smoothstep(0.28, 0.0, dist) * 0.35;
                return (core + halo) * twinkle * exists;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float wallLen = max(1.0, _WallDimensions.x);
                float wallThick = max(0.5, _WallDimensions.y);
                float2 edgeDir = _WallDimensions.zw;

                // Map UV into (along, depth) where:
                //   along = 0..wallLen along the wall span
                //   depth = 0 at the deep outer side of the cloud bank, 1 at the inner arena-facing edge
                float alongNorm;
                float depth;
                if (abs(edgeDir.x) > 0.5)
                {
                    // Vertical side wall: Y is along the wall, X is thickness
                    alongNorm = IN.uv.y;
                    depth = (edgeDir.x > 0.0) ? IN.uv.x : (1.0 - IN.uv.x);
                }
                else
                {
                    // Horizontal ceiling wall: X is along the wall, Y is thickness
                    alongNorm = IN.uv.x;
                    depth = (edgeDir.y < 0.0) ? (1.0 - IN.uv.y) : IN.uv.y;
                }

                float along = alongNorm * wallLen;
                float across = depth * wallThick;

                // Domain-warped coordinates for organic, rolling magical cloud puffs
                float2 p = float2(along + t * _DriftSpeed + _Seed * 19.3, across + _Seed * 7.1) * _CloudScale;
                float2 warp;
                warp.x = Fbm(p + float2(t * _BillowSpeed * 0.35, -t * _BillowSpeed * 0.22));
                warp.y = Fbm(p + float2(-t * _BillowSpeed * 0.26, t * _BillowSpeed * 0.31) + float2(5.2, 1.3));

                float cloudMain = Fbm(p + (warp - 0.5) * 1.45);
                float cloudFine = Fbm(p * 2.15 - (warp - 0.5) * 0.85 + float2(t * _DriftSpeed * 0.45, 0.0));

                // Large puffy silhouette lobes along the inner edge
                float edgeNoise = Fbm(float2((along + t * _DriftSpeed * 1.15 + _Seed * 11.7) * _CloudScale * 0.92, _Seed * 3.1 + t * _BillowSpeed * 0.25));
                float edgeDetail = ValueNoise(float2((along - t * _DriftSpeed * 0.6) * _CloudScale * 2.4, _Seed * 5.7));
                float combinedEdge = lerp(edgeNoise, edgeDetail, 0.28);

                float edgeThreshold = _EdgeReach + (combinedEdge - 0.5) * 2.0 * _EdgeBillow;
                float edgeMask = smoothstep(edgeThreshold + _EdgeSoftness, edgeThreshold - _EdgeSoftness, depth);

                // Softly fade the far ends of the wall strip if _EndFade > 0
                float endMask = 1.0;
                if (_EndFade > 0.001)
                {
                    float fadeA = smoothstep(0.0, _EndFade, along);
                    float fadeB = smoothstep(0.0, _EndFade, wallLen - along);
                    endMask = fadeA * fadeB;
                }

                // Internal volumetric puff shading: brighter toward the arena-facing crests & lobe tops
                float puffHeight = saturate(cloudMain * 0.72 + cloudFine * 0.38);
                float innerLight = smoothstep(0.08, 0.88, depth);
                float shade = saturate(puffHeight * 0.78 + innerLight * 0.32 - 0.12);

                float3 col = lerp(_ShadowColor.rgb, _MidColor.rgb, smoothstep(0.18, 0.65, shade));
                col = lerp(col, _RimColor.rgb, smoothstep(0.58, 0.95, shade) * 0.72);

                // Luminous moonlit / magical rim crest right along the billowing inner boundary
                float rimBand = smoothstep(edgeThreshold - _EdgeSoftness * 2.4, edgeThreshold - _EdgeSoftness * 0.15, depth)
                              * smoothstep(edgeThreshold + _EdgeSoftness * 0.85, edgeThreshold - _EdgeSoftness * 0.25, depth);
                float rimCrest = rimBand * smoothstep(0.32, 0.82, cloudFine) * _RimGlow;

                // Flowing arcane aurora wisps weaving through the clouds
                float auroraWave = sin(along * 0.32 + warp.x * 5.2 - t * 0.85 + _Seed * 4.0) * 0.5 + 0.5;
                float auroraMask = pow(auroraWave, 3.0) * smoothstep(0.15, 0.75, depth) * (1.0 - smoothstep(edgeThreshold - 0.05, edgeThreshold + 0.12, depth));
                float3 auroraGlow = _AuroraColor.rgb * auroraMask * _AuroraIntensity * (0.65 + 0.35 * cloudFine);

                // Twinkling arcane stardust embedded inside and slightly hugging the cloud edge
                float2 starPos = float2(along + t * _DriftSpeed * 0.55, across - t * _BillowSpeed * 0.25);
                float sparks = StardustLayer(starPos, _SparkDensity, t, _Seed * 13.7);
                sparks += StardustLayer(starPos * 1.45 + float2(7.3, 2.9), _SparkDensity, t * 1.18, _Seed * 29.1 + 4.0) * 0.65;
                float sparkRegion = smoothstep(edgeThreshold + _EdgeSoftness * 1.35, edgeThreshold - _EdgeSoftness * 0.4, depth)
                                  * smoothstep(0.05, 0.45, depth);
                float3 sparkGlow = _SparkColor.rgb * sparks * sparkRegion * _SparkIntensity;

                // Combine opaque-ish cloud body + additive HDR magical highlights (premultiplied alpha)
                float alpha = saturate(edgeMask * endMask * _Opacity * (0.86 + 0.14 * puffHeight));
                // Make sure the outer 25% of the cloud bank is dense and seamless
                alpha = saturate(max(alpha, smoothstep(0.32, 0.05, depth) * endMask * _Opacity));

                float3 premulColor = col * alpha
                                   + _RimColor.rgb * rimCrest * endMask * _Opacity
                                   + auroraGlow * endMask * _Opacity
                                   + sparkGlow * endMask * _Opacity;

                // Tiny alpha contribution from sparks near the soft edge so they stay crisp
                float finalAlpha = saturate(alpha + sparks * sparkRegion * endMask * 0.25);
                return half4(premulColor, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
