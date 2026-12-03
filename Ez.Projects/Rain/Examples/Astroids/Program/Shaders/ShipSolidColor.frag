#version 450
layout(location = 0) in vec4 vertexColor;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec3 worldPosition;
layout(location = 0) out vec4 color;
layout(set = 3, binding = 0, std140) uniform Environment {
    vec4 cameraPositionFogDistance;
};
void main() {
    vec3 lightDirection = normalize(vec3(-0.5, 1.0, -0.6));
    float diffuse = max(dot(normalize(worldNormal), lightDirection), 0.0);
    float fogDistance = cameraPositionFogDistance.w;
    float distanceToCamera = length(worldPosition - cameraPositionFogDistance.xyz);
    float fog = clamp((distanceToCamera - fogDistance) / fogDistance, 0.0, 1.0);
    vec3 litColor = vertexColor.rgb * (0.35 + 0.65 * diffuse);
    color = vec4(mix(litColor, vec3(0.0), fog), vertexColor.a);
}
