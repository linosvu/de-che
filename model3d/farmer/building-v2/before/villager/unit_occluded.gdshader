shader_type spatial;
render_mode unshaded, cull_back, depth_test_disabled, depth_draw_never, shadows_disabled;
stencil_mode read, compare_equal, 1;
uniform vec4 team_color : source_color = vec4(0.2,0.45,0.95,1.0);
#include "res://assets/units/villager/occluded_fragment.gdshaderinc"
