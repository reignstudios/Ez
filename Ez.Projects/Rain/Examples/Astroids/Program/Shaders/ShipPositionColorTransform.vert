#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec4 color;
layout(location = 0) out vec4 vertexColor;
layout(set = 1, binding = 0) uniform Camera { mat4 transform; };
void main() {
    gl_Position = transform * vec4(position, 1.0);
    vertexColor = color;
}
