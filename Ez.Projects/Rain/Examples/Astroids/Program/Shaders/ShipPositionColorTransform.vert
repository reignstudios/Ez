#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 normal;
layout(location = 0) out vec4 vertexColor;
layout(location = 1) out vec3 worldNormal;
layout(set = 1, binding = 0, std140) uniform MeshTransforms {
    mat4 transform;
    mat4 model;
    vec4 tint;
};
void main() {
    gl_Position = transform * vec4(position, 1.0);
    worldNormal = mat3(model) * normal;
    vertexColor = tint;
}
