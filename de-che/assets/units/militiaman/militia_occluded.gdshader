shader_type spatial;
render_mode unshaded, cull_back, depth_test_disabled, depth_draw_never, shadows_disabled;
stencil_mode read, compare_equal, 1;
#include "res://assets/units/militiaman/militia_vertex.gdshaderinc"
#include "res://assets/units/villager/occluded_fragment.gdshaderinc"
