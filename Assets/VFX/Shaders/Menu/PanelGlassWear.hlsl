#ifndef SILENT_SUNS_PANEL_GLASS_WEAR
#define SILENT_SUNS_PANEL_GLASS_WEAR

#ifdef PANEL_GLASS_LEGACY_SAMPLER
sampler2D _GlassWear;
#else
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Use the cabin's reflection probe and key light. Limit the reflection so
// small lettering on dark glass keeps its contrast at oblique angles.
half3 TubeReflection(float3 normal, float3 view, half grazing)
{
    half3 reflected = reflect(-view, normal);
    half3 environment = GlossyEnvironmentReflection(reflected, .32h, 1.h);
    Light lamp = GetMainLight();
    half glint = pow(saturate(dot(reflected, lamp.direction)), 20.h);
    return min(.035h, (environment + lamp.color * glint)
        * (.009h + .055h * grazing * grazing));
}

TEXTURE2D(_GlassWear);
SAMPLER(sampler_GlassWear);
#endif

// Distance into the glass from the rounded bezel opening, in panel UVs.
half BezelShadow(float2 uv)
{
    const float radius = .045;
    float2 q = abs(uv - .5) - (.5 - radius);
    float depth = radius - length(max(q, 0)) - min(max(q.x, q.y), 0);
    // Tight contact against the seal, then a softer falloff under the upper lip.
    float width = lerp(.045, .080, smoothstep(.55, 1, uv.y));
    return lerp(.24h, 1.h, smoothstep(0, .012, depth))
         * lerp(.45h, 1.h, smoothstep(0, width, depth));
}

// A pattern packs the atlas cell, two mirror bits, and a fractional wear level.
half3 ApplyGlassWear(half3 picture, float2 uv, float pattern, half grazing)
{
    float cell = fmod(floor(pattern), 16);
    float mirror = floor(pattern / 16);
    if (fmod(mirror, 2) >= 1) uv.x = 1 - uv.x;
    if (mirror >= 2) uv.y = 1 - uv.y;
    float2 offset = float2(fmod(cell, 4), floor(cell * .25));
    float2 glassUV = (offset + clamp(uv, .002, .998)) * .25;
#ifdef PANEL_GLASS_LEGACY_SAMPLER
    half3 wear = tex2D(_GlassWear, glassUV).rgb;
#else
    half3 wear = SAMPLE_TEXTURE2D(_GlassWear, sampler_GlassWear, glassUV).rgb;
#endif
    half strength = lerp(.82, 1.16, frac(pattern));
    // Pale abrasion scatters light at grazing angles. A nick also has a dark bed.
    // Preserve the contrast of illuminated letters and instrument traces.
    half ink = saturate(max(picture.r, max(picture.g, picture.b)));
    half scatter = wear.r * strength * lerp(.80, 1.55, grazing) * (1 - .68 * ink);
    return picture * (1 - .38 * wear.g) * (1 - .90 * wear.b)
        + scatter * half3(.12, .14, .16);
}
#endif
