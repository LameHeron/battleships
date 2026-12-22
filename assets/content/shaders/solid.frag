#version 450
layout(location = 0) in vec3 worldPosition;
layout(location = 1) in vec3 worldNormal;
layout(location = 0) out vec4 outColor;

void main()
{
    vec3 n = normalize(worldNormal);
    vec3 toCamera = normalize(pc.camera.xyz - worldPosition);
    float sun = max(dot(n, SUN), 0.0);
    float sky = 0.5 + 0.5 * n.y;
    float shine = pow(max(dot(n, normalize(SUN + toCamera)), 0.0), 40.0) * 0.25;
    vec3 lit = pc.color.rgb * (vec3(1.0, 0.93, 0.82) * sun + vec3(0.30, 0.38, 0.48) * sky) + shine;
    outColor = vec4(withFog(lit, worldPosition), pc.color.a);
}
