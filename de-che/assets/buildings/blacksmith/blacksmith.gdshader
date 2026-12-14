shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;
uniform vec4 team_color : source_color = vec4(.2,.45,.95,1);
instance uniform float building_progress = 1.0;
instance uniform float damage_amount = 0.0;

void fragment() {
    float team = step(.75,COLOR.a);
    float ember = step(.25,COLOR.a)*(1.0-team);
    vec3 base = mix(COLOR.rgb,team_color.rgb*.72,team*.85);
    base = mix(base,base*vec3(.62,.48,.35),damage_amount*.45);
    ALBEDO = mix(base*vec3(.72,.62,.5),base,building_progress);
    // Small opaque glow, no particles, transparency, shadow light or extra pass.
    float lit = smoothstep(.85,1.0,building_progress)*(1.0-damage_amount*.7);
    EMISSION = vec3(1.0,.17,.015)*ember*lit*(.65+.10*sin(TIME*3.0));
    ROUGHNESS = .9;
    METALLIC = 0.0;
}
