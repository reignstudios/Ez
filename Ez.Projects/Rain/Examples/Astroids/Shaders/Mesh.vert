#version 450

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec4 inTangent;
layout(location = 3) in vec2 inUV;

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

layout(location = 0) out vec3 fragNormal;
layout(location = 1) out vec3 fragWorldPosition;
layout(location = 2) out vec2 fragUV;
layout(location = 3) out vec4 fragTangent;

void main()
{
    InstanceData instance = instance_buffer.instances[gl_InstanceIndex];
    vec3 local_position = inPosition * instance.position_scale.w;
    vec3 rotated_position;
    vec3 rotated_x;
    vec3 rotated_xy;
    vec3 rotated_normal;
    vec3 rotated_normal_x;
    vec3 rotated_normal_xy;
    vec3 rotated_tangent;
    vec3 rotated_tangent_x;
    vec3 rotated_tangent_xy;
    vec4 model_position;
    float cos_x = cos(instance.rotation.x);
    float sin_x = sin(instance.rotation.x);
    float cos_y = cos(instance.rotation.y);
    float sin_y = sin(instance.rotation.y);
    float cos_z = cos(instance.rotation.z);
    float sin_z = sin(instance.rotation.z);
    vec3 world_position;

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
    rotated_normal_x = vec3(
        inNormal.x,
        (inNormal.y * cos_x) - (inNormal.z * sin_x),
        (inNormal.y * sin_x) + (inNormal.z * cos_x));
    rotated_normal_xy = vec3(
        (rotated_normal_x.x * cos_y) + (rotated_normal_x.z * sin_y),
        rotated_normal_x.y,
        (-rotated_normal_x.x * sin_y) + (rotated_normal_x.z * cos_y));
    rotated_normal = vec3(
        (rotated_normal_xy.x * cos_z) - (rotated_normal_xy.y * sin_z),
        (rotated_normal_xy.x * sin_z) + (rotated_normal_xy.y * cos_z),
        rotated_normal_xy.z);
    rotated_tangent_x = vec3(
        inTangent.x,
        (inTangent.y * cos_x) - (inTangent.z * sin_x),
        (inTangent.y * sin_x) + (inTangent.z * cos_x));
    rotated_tangent_xy = vec3(
        (rotated_tangent_x.x * cos_y) + (rotated_tangent_x.z * sin_y),
        rotated_tangent_x.y,
        (-rotated_tangent_x.x * sin_y) + (rotated_tangent_x.z * cos_y));
    rotated_tangent = vec3(
        (rotated_tangent_xy.x * cos_z) - (rotated_tangent_xy.y * sin_z),
        (rotated_tangent_xy.x * sin_z) + (rotated_tangent_xy.y * cos_z),
        rotated_tangent_xy.z);
    model_position = uModel * vec4(
        rotated_position.x + instance.position_scale.x,
        rotated_position.y + instance.position_scale.y,
        rotated_position.z + instance.position_scale.z,
        1.0);
    world_position = model_position.xyz;

    fragNormal = normalize((uModel * vec4(rotated_normal, 0.0)).xyz);
    fragTangent = vec4(normalize((uModel * vec4(rotated_tangent, 0.0)).xyz), inTangent.w);
    fragWorldPosition = world_position;
    fragUV = inUV;
    gl_Position = uViewProjection * vec4(world_position, 1.0);
}
