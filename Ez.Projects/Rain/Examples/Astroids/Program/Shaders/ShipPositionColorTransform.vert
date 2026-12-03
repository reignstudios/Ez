#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 normal;
layout(location = 0) out vec4 vertexColor;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec3 worldPosition;
layout(set = 0, binding = 0, std430) readonly buffer Models {
    mat4 models[];
};
layout(set = 1, binding = 0, std140) uniform MeshTransforms {
    mat4 transform;
    vec4 tint;
    vec4 field;
};
mat4 rockModel(int i, float time) {
    float x = float(4 + (i * 13) % 16);
    if (i % 2 == 0) x = -x;
    float y = float((i * 7) % 13 - 6);
    float z = float(5 + (i * 19) % 58);
    float scale = 0.7 + float(i % 7) * 0.3;
    float phase = time * 0.2 + float(i) * 1.7;
    vec3 center = vec3(x + cos(phase) * 1.5, y + sin(phase) * 1.5, z);
    float spin = (0.2 + float(i % 5) * 0.1) * (i % 2 == 0 ? -1.0 : 1.0);
    float angle = float(i) * 1.7 + time * spin;
    vec3 axis = normalize(vec3(1.0, float(2 + i % 3), 3.0));
    float c = cos(angle);
    float s = sin(angle);
    mat3 crossAxis = mat3(0, axis.z, -axis.y, -axis.z, 0, axis.x, axis.y, -axis.x, 0);
    mat3 rotation = c * mat3(1.0) + (1.0 - c) * outerProduct(axis, axis) + s * crossAxis;
    return mat4(vec4(rotation[0] * scale, 0), vec4(rotation[1] * scale, 0),
                vec4(rotation[2] * scale, 0), vec4(center, 1));
}
void main() {
    mat4 model = field.x > 0.0 ? rockModel(gl_InstanceIndex, field.y) : models[0];
    vec4 world = model * vec4(position, 1.0);
    gl_Position = transform * world;
    worldNormal = mat3(model) * normal;
    worldPosition = world.xyz;
    vertexColor = tint;
}
