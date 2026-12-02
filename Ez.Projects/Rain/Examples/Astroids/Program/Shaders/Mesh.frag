#version 450

layout(set = 2, binding = 0) uniform sampler2D uAlbedo;
layout(set = 2, binding = 1) uniform sampler2D uNormalMap;

layout(set = 3, binding = 0, std140) uniform FragmentUniforms {
    vec4 uLightPosition;
    vec4 uLightDirection;
    vec4 uLightColorEnabled;
    vec4 uCameraPositionFogDistance;
    vec4 uFogColorFogFalloff;
    vec4 uMaterialParams;
};

layout(location = 0) in vec3 fragNormal;
layout(location = 1) in vec3 fragWorldPosition;
layout(location = 2) in vec2 fragUV;
layout(location = 3) in vec4 fragTangent;
layout(location = 0) out vec4 outColor;

vec3 CalculateNormal()
{
    vec3 tangent_normal = texture(uNormalMap, fragUV).xyz * 2.0 - 1.0;
    tangent_normal.xy *= uMaterialParams.x;
    vec3 normal = normalize(fragNormal);
    vec3 tangent = normalize(fragTangent.xyz - (normal * dot(fragTangent.xyz, normal)));
    vec3 bitangent = normalize(cross(normal, tangent) * fragTangent.w);
    mat3 tbn = mat3(tangent, bitangent, normal);

    return normalize(tbn * tangent_normal);
}

void main()
{
    vec3 normal = CalculateNormal();
    vec3 light_direction = normalize(-uLightDirection.xyz);
    vec3 camera_offset = fragWorldPosition - uCameraPositionFogDistance.xyz;
    vec3 base_color = texture(uAlbedo, fragUV).rgb;
    float fog_distance = length(camera_offset);
    float diffuse = max(dot(normal, light_direction), 0.0);
    float lighting_enabled = uLightColorEnabled.w;
    float light_factor = mix(1.0, 0.2 + diffuse, lighting_enabled);
    vec3 lit_color = base_color * mix(vec3(1.0), uLightColorEnabled.xyz, lighting_enabled) * light_factor;
    float fog_factor = clamp(
        (fog_distance - uCameraPositionFogDistance.w) / max(uFogColorFogFalloff.w, 0.0001),
        0.0,
        1.0);
    vec3 fogged_color = mix(lit_color, uFogColorFogFalloff.xyz, fog_factor);

    outColor = vec4(fogged_color, 1.0);
}
