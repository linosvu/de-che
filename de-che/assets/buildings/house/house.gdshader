shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

uniform vec4 team_color : source_color = vec4(.2,.45,.95,1.0);
instance uniform float building_progress = 1.0;
instance uniform float damage_amount = 0.0;

void fragment() {
    // Vertex alpha is a team-color mask, never transparency.
    vec3 base = mix(COLOR.rgb, team_color.rgb * .72, COLOR.a * .85);
    base = mix(base, base * vec3(.62,.48,.35), clamp(damage_amount,0.0,1.0)*.45);
    ALBEDO = mix(base * vec3(.72,.62,.5),base,clamp(building_progress,0.0,1.0));
    ROUGHNESS = .88;
    METALLIC = 0.0;
}
