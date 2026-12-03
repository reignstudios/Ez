#version 450

const vec2 corners[6] = vec2[6](
    vec2(-0.5, -0.5), vec2(0.5, -0.5), vec2(0.5, 0.5),
    vec2(-0.5, -0.5), vec2(0.5, 0.5), vec2(-0.5, 0.5));

struct DustParticle {
    vec4 position_scale;
    vec4 velocity_age;
    vec4 state;
};

layout(set = 0, binding = 0, std430) readonly buffer ParticleBuffer {
    DustParticle particles[];
} particle_buffer;

layout(set = 1, binding = 0, std140) uniform VertexUniforms {
    mat4 uViewProjection;
    vec4 uCameraRight;
    vec4 uCameraUp;
};

layout(location = 0) out vec2 fragUV;
layout(location = 1) out vec3 fragWorldPosition;
layout(location = 2) out float fragAlpha;

void main()
{
    vec2 corner = corners[gl_VertexIndex];
    DustParticle particle = particle_buffer.particles[gl_InstanceIndex];
    vec3 center = particle.position_scale.xyz;
    float scale = particle.position_scale.w;
    float lifetime = particle.state.x;
    float age = particle.velocity_age.w;
    float fade_duration = max(lifetime * 0.3, 0.001);
    float fade_in = clamp(age / fade_duration, 0.0, 1.0);
    float fade_out = clamp((lifetime - age) / fade_duration, 0.0, 1.0);
    vec3 world_position = center +
        (uCameraRight.xyz * corner.x * (0.35 * scale)) +
        (uCameraUp.xyz * corner.y * (0.35 * scale));

    fragUV = corner + 0.5;
    fragWorldPosition = world_position;
    fragAlpha = fade_in * fade_out * step(0.0, scale);
    gl_Position = uViewProjection * vec4(world_position, 1.0);
}
