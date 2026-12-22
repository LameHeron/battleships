#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 normal;
layout(location = 0) out vec3 worldPosition;
layout(location = 1) out vec3 worldNormal;

void main()
{
    worldPosition = turn(position * pc.scaleTime.xyz) + pc.positionYaw.xyz;
    worldNormal = turn(normal / pc.scaleTime.xyz);
    gl_Position = pc.viewProjection * vec4(worldPosition, 1.0);
}
