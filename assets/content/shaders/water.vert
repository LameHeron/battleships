#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 normal;
layout(location = 0) out vec3 worldPosition;

void main()
{
    worldPosition = position * pc.scaleTime.xyz + pc.positionYaw.xyz;
    worldPosition.y += waveHeight(worldPosition.xz);
    gl_Position = pc.viewProjection * vec4(worldPosition, 1.0);
}
