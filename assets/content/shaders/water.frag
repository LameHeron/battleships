#version 450
layout(location = 0) in vec3 worldPosition;
layout(location = 0) out vec4 outColor;

void main()
{
    // Slopes of the same waves, plus finer ripples that the mesh is too coarse to show.
    vec2 p = worldPosition.xz;
    float e = 0.05, t = pc.scaleTime.w;
    float h = waveHeight(p);
    vec2 slope = vec2(waveHeight(p + vec2(e, 0)) - h, waveHeight(p + vec2(0, e)) - h) / e;
    slope += 0.05 * vec2(sin(p.x * 7.0 + p.y * 3.0 + t * 2.5), sin(p.y * 8.0 - p.x * 2.0 - t * 2.2));
    vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));

    vec3 toCamera = normalize(pc.camera.xyz - worldPosition);
    float fresnel = 0.04 + 0.96 * pow(1.0 - max(dot(n, toCamera), 0.0), 5.0);
    float glint = pow(max(dot(n, normalize(SUN + toCamera)), 0.0), 250.0);
    vec3 deep = pc.color.rgb * (0.75 + 2.0 * h + 0.25 * dot(n, SUN));
    vec3 lit = mix(deep, HORIZON, fresnel) + vec3(1.0, 0.95, 0.85) * glint * 0.8;
    outColor = vec4(withFog(lit, worldPosition), 1.0);
}
