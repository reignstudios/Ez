#version 450

layout(set = 3, binding = 0, std140) uniform FragmentUniforms {
    vec4 uLightPosition;
    vec4 uLightDirection;
    vec4 uLightColorEnabled;
    vec4 uCameraPositionFogDistance;
    vec4 uFogColorFogFalloff;
    vec4 uMaterialParams;
};

layout(location = 0) in vec2 fragUV;
layout(location = 1) in vec3 fragWorldPosition;
layout(location = 2) in float fragAlpha;
layout(location = 0) out vec4 outColor;

void main()
{
    vec2 centered_uv = (fragUV * 2.0) - 1.0;
    float circle = dot(centered_uv, centered_uv);
    vec3 camera_offset = fragWorldPosition - uCameraPositionFogDistance.xyz;
    float fog_distance = length(camera_offset);
    float fog_factor;
    vec3 base_color;
    float alpha;

    if (circle > 1.0) {
        discard;
    }

    base_color = vec3(0.85, 0.88, 0.92) * (1.0 - (circle * 0.5));
    fog_factor = clamp(
        (fog_distance - uCameraPositionFogDistance.w) / max(uFogColorFogFalloff.w, 0.0001),
        0.0,
        1.0);
    alpha = fragAlpha * (1.0 - (circle * 0.35));

    outColor = vec4(mix(base_color, uFogColorFogFalloff.xyz, fog_factor), alpha);
}
