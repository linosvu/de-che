shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;
#include "res://assets/units/villager/farmer_vertex.gdshaderinc"
void fragment() {
    vec3 base = COLOR.rgb;
    if (abs(UV.x+9.0)<0.25) base = mix(vec3(0.58,0.37,0.065),vec3(0.34,0.38,0.43),stone_cargo);
    float paint_mask = team_mask;
    if (use_albedo && UV.x >= 0.0) {
        base = texture(albedo_texture, UV).rgb;
        // The source's blue fabric includes a thin strip above the geometric mask.
        // Recolor that painted fabric too; leave skin/linen/leather untouched.
        float blue_fabric = step(base.r*1.35,base.b)*step(base.g*1.12,base.b)*step(0.08,base.b);
        paint_mask = max(paint_mask,blue_fabric);
    }
    ALBEDO = mix(base,team_color.rgb,paint_mask);
    ROUGHNESS = 0.88;
}

