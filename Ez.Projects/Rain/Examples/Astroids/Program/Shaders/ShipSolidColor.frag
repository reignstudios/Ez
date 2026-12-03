#version 450
layout(location = 0) in vec4 vertexColor;
layout(location = 1) in vec3 worldNormal;
layout(location = 0) out vec4 color;
void main() {
    vec3 lightDirection = normalize(vec3(-0.5, 1.0, -0.6));
    float diffuse = max(dot(normalize(worldNormal), lightDirection), 0.0);
    color = vec4(vertexColor.rgb * (0.35 + 0.65 * diffuse), vertexColor.a);
}
