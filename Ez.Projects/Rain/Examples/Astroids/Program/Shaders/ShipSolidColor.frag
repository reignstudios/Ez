#version 450
layout(location = 0) in vec4 vertexColor;
layout(location = 1) in vec3 worldNormal;
layout(location = 2) in vec3 worldPosition;
layout(location = 3) in vec2 textureUV;
layout(location = 4) flat in int useAlbedo;
layout(set = 2, binding = 0) uniform sampler2D albedo;
layout(location = 0) out vec4 color;
layout(set = 3, binding = 0, std140) uniform Environment {
    vec4 lightPosition;
    vec4 lightDirection;
    vec4 lightColorEnabled;
    vec4 cameraPositionFogDistance;
    vec4 fogColorFogFalloff;
    vec4 materialParams;
};
void main() {
    vec3 toLight = normalize(-lightDirection.xyz);
    float diffuse = max(dot(normalize(worldNormal), toLight), 0.0);
    float fogDistance = cameraPositionFogDistance.w;
    float distanceToCamera = length(worldPosition - cameraPositionFogDistance.xyz);
    float fog = clamp((distanceToCamera - fogDistance) / max(fogColorFogFalloff.w, 0.0001), 0.0, 1.0);
    vec3 baseColor = useAlbedo != 0 ? texture(albedo, textureUV).rgb : vertexColor.rgb;
    vec3 litColor = baseColor * mix(vec3(1.0), lightColorEnabled.rgb * (0.2 + diffuse), lightColorEnabled.w);
    color = vec4(mix(litColor, fogColorFogFalloff.rgb, fog), vertexColor.a);
}
