shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D normal_texture : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D team_mask_texture : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 team_color : source_color = vec4(.2,.45,.95,1.0);
instance uniform float building_progress = 1.0;
instance uniform float damage_amount = 0.0;

void fragment() {
    vec3 base = texture(albedo_texture,UV).rgb;
    float mask = texture(team_mask_texture,UV).r;
    base = mix(base,team_color.rgb,mask);
    base = mix(base,base*vec3(.62,.48,.35),clamp(damage_amount,0.0,1.0)*.45);
    ALBEDO = mix(base*vec3(.72,.62,.5),base,clamp(building_progress,0.0,1.0));
    NORMAL_MAP = texture(normal_texture,UV).rgb;
    ROUGHNESS = .85;
    METALLIC = 0.0;
}
