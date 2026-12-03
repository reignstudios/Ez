#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 normal;
layout(location = 0) out vec4 vertexColor;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec3 worldPosition;
layout(set = 1, binding = 0, std140) uniform MeshTransforms {
    mat4 transform;
    mat4 model;
    vec4 tint;
};
void main() {
    gl_Position = transform * vec4(position, 1.0);
    worldNormal = mat3(model) * normal;
    worldPosition = (model * vec4(position, 1.0)).xyz;
    vertexColor = tint;
}
