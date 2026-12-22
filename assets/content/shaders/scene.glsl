// Shared by every scene shader. Must match PushConstants in Rendering/Renderer.cs.
layout(push_constant) uniform Constants
{
    mat4 viewProjection;
    vec4 positionYaw;  // xyz: position, w: turn around the Y axis
    vec4 scaleTime;    // xyz: scale, w: seconds since start
    vec4 color;
    vec4 camera;       // xyz: camera position
} pc;

const vec3 SUN = normalize(vec3(0.45, 0.8, 0.35));
const vec3 HORIZON = vec3(0.50, 0.68, 0.80);

vec3 turn(vec3 v)
{
    float s = sin(pc.positionYaw.w), c = cos(pc.positionYaw.w);
    return vec3(c * v.x + s * v.z, v.y, -s * v.x + c * v.z);
}

float waveHeight(vec2 p)
{
    float t = pc.scaleTime.w;
    return 0.035 * sin(p.x * 1.1 + t * 1.3) + 0.03 * sin(p.y * 1.5 - t * 1.1 + p.x * 0.6)
         + 0.015 * sin((p.x - p.y) * 2.7 + t * 2.1);
}

vec3 withFog(vec3 color, vec3 position)
{
    float fog = smoothstep(35.0, 95.0, distance(position, pc.camera.xyz));
    return pow(mix(color, HORIZON, fog), vec3(1.0 / 2.2));
}
