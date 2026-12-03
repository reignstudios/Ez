#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec4 color;
layout(location = 0) out vec4 vertexColor;
layout(location = 1) out vec3 worldPosition;
layout(set = 1, binding = 0) uniform MeshTransforms { mat4 transform; mat4 model; };
void main() {
    gl_Position = transform * vec4(position, 1.0);
    vertexColor = color;
    worldPosition = (model * vec4(position, 1.0)).xyz;
}
