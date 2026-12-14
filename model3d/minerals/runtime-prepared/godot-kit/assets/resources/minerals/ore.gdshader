shader_type spatial;
render_mode cull_back, depth_draw_opaque;

uniform vec4 rock_tint : source_color = vec4(1.0);
uniform vec4 gold_tint : source_color = vec4(0.97, 0.70, 0.13, 1.0);
uniform float gold_amount : hint_range(0.0, 1.0) = 0.0;
uniform float rock_roughness : hint_range(0.0, 1.0) = 0.90;
uniform float ore_roughness : hint_range(0.0, 1.0) = 0.78;

void fragment() {
	// Vertex alpha is an authored ore mask. The material stays opaque.
	float ore = clamp(COLOR.a * gold_amount, 0.0, 1.0);
	float shade = clamp(COLOR.r / 0.35, 0.65, 1.25);
	vec3 gold = clamp(gold_tint.rgb * shade, vec3(0.0), vec3(1.0));
	ALBEDO = mix(COLOR.rgb * rock_tint.rgb, gold, ore);
	ROUGHNESS = mix(rock_roughness, ore_roughness, ore);
	METALLIC = 0.0;
	SPECULAR = 0.22;
}
