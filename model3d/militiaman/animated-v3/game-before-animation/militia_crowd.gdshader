shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;
#include "res://assets/units/militiaman/militia_vertex.gdshaderinc"
void fragment() {
	ALBEDO = mix(COLOR.rgb,team_color.rgb,team_mask);
	ROUGHNESS = 0.88;
}
