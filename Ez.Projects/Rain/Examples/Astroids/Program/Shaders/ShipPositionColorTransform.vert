#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 normal;
layout(location = 0) out vec4 vertexColor;
layout(location = 1) out vec3 worldNormal;
layout(location = 2) out vec3 worldPosition;
struct InstanceData { vec4 positionScale; vec4 rotation; };
layout(set = 0, binding = 0, std430) readonly buffer Models {
    InstanceData instances[];
};
layout(set = 1, binding = 0, std140) uniform MeshTransforms {
    mat4 transform;
    mat4 shipModel;
    vec4 tint;
    vec4 field;
};
void main() {
    mat4 model = shipModel;
    if (field.x != 0.0) {
        InstanceData instance = instances[gl_InstanceIndex];
        vec3 c = cos(instance.rotation.xyz);
        vec3 s = sin(instance.rotation.xyz);
        mat3 rx = mat3(1, 0, 0, 0, c.x, s.x, 0, -s.x, c.x);
        mat3 ry = mat3(c.y, 0, -s.y, 0, 1, 0, s.y, 0, c.y);
        mat3 rz = mat3(c.z, s.z, 0, -s.z, c.z, 0, 0, 0, 1);
        mat3 basis = rz * ry * rx * instance.positionScale.w;
        model = mat4(vec4(basis[0], 0), vec4(basis[1], 0), vec4(basis[2], 0), vec4(instance.positionScale.xyz, 1));
    }
    vec4 world = model * vec4(position, 1.0);
    gl_Position = transform * world;
    worldNormal = mat3(model) * normal;
    worldPosition = world.xyz;
    vertexColor = tint;
}
