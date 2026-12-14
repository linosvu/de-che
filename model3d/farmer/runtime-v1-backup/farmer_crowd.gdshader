shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

uniform vec4 team_color : source_color = vec4(0.2, 0.45, 0.95, 1.0);
uniform float crowd_time = 0.0;
varying float team_mask;

// Authoring contract: +Z forward, feet Y=0, height 1.75; UV2.x rigid part.
// Instance custom: normalized speed, phase seed, work action, tool selector.
void vertex() {
    team_mask = step(0.5, UV2.y);
    float part = round(UV2.x);
    float phase = INSTANCE_CUSTOM.y * 6.2831853;
    float stride = sin(crowd_time * 9.0 + phase);
    float moving = clamp(INSTANCE_CUSTOM.x, 0.0, 1.5);
    float working = step(0.5, INSTANCE_CUSTOM.z) * (1.0 - step(0.08, moving));
    float swing = stride * 0.48 * moving;
    vec3 pivot = vec3(0.0);
    float angle = 0.0;
    if (part > 0.5 && part < 2.5) {
        pivot = vec3(part < 1.5 ? -0.13 : 0.13, 0.79, 0.0);
        angle = part < 1.5 ? swing : -swing;
    } else if (part > 2.5) {
        bool left_arm = part < 3.5;
        pivot = vec3(left_arm ? -0.28 : 0.28, 1.29, 0.0);
        angle = left_arm ? -swing * 0.8 : swing * 0.8;
        angle = mix(angle, -0.7 + sin(crowd_time * 6.0 + phase) * 0.65, working);
        if (part > 4.5) {
            float tool = part < 5.5 ? 1.0 : 2.0;
            if (abs(INSTANCE_CUSTOM.w - tool) > 0.25) {
                VERTEX = vec3(0.50, 0.81, 0.0);
            }
        }
    }
    if (part > 0.5) {
        float s = sin(angle);
        float c = cos(angle);
        // Godot matrices are column-major. Rotate rigid limbs and normals together.
        mat3 r = mat3(vec3(1.0,0.0,0.0), vec3(0.0,c,s), vec3(0.0,-s,c));
        VERTEX = pivot + r * (VERTEX - pivot);
        NORMAL = normalize(r * NORMAL);
    }
}

void fragment() {
    ALBEDO = mix(COLOR.rgb, team_color.rgb, team_mask);
    ROUGHNESS = 0.88;
}
