#version 450
layout(location = 0) in vec4 vertexColor;
layout(location = 1) in vec3 worldPosition;
layout(location = 0) out vec4 color;
void main() {
    // Framebuffer Y points down, so reverse the derivative cross product.
    vec3 surface = cross(dFdy(worldPosition), dFdx(worldPosition));
    float areaSquared = dot(surface, surface);
    vec3 lightDirection = normalize(vec3(-0.5, 1.0, -0.6));
    float diffuse = 0.0;
    if (areaSquared > 0.0) {
        diffuse = max(dot(surface, lightDirection) * inversesqrt(areaSquared), 0.0);
    }
    color = vec4(vertexColor.rgb * (0.35 + 0.65 * diffuse), vertexColor.a);
}
