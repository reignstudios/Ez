#version 450

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec2 inUV;

struct InstanceData {
    vec4 position_scale;
    vec4 rotation;
};

layout(set = 0, binding = 0, std430) readonly buffer InstanceBuffer {
    InstanceData instances[];
} instance_buffer;

layout(set = 1, binding = 0, std140) uniform VertexUniforms {
    mat4 uViewProjection;
    mat4 uModel;
};

void main()
{
    InstanceData instance = instance_buffer.instances[gl_InstanceIndex];
    vec3 local_position = inPosition * instance.position_scale.w;
    vec3 rotated_position;
    vec3 rotated_x;
    vec3 rotated_xy;
    vec4 model_position;
    float cos_x = cos(instance.rotation.x);
    float sin_x = sin(instance.rotation.x);
    float cos_y = cos(instance.rotation.y);
    float sin_y = sin(instance.rotation.y);
    float cos_z = cos(instance.rotation.z);
    float sin_z = sin(instance.rotation.z);

    rotated_x = vec3(
        local_position.x,
        (local_position.y * cos_x) - (local_position.z * sin_x),
        (local_position.y * sin_x) + (local_position.z * cos_x));
    rotated_xy = vec3(
        (rotated_x.x * cos_y) + (rotated_x.z * sin_y),
        rotated_x.y,
        (-rotated_x.x * sin_y) + (rotated_x.z * cos_y));
    rotated_position = vec3(
        (rotated_xy.x * cos_z) - (rotated_xy.y * sin_z),
        (rotated_xy.x * sin_z) + (rotated_xy.y * cos_z),
        rotated_xy.z);
    model_position = uModel * vec4(
        rotated_position.x + instance.position_scale.x,
        rotated_position.y + instance.position_scale.y,
        rotated_position.z + instance.position_scale.z,
        1.0);

    gl_Position = uViewProjection * model_position;
}
