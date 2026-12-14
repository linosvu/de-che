// Historical reference for reproducible performance A/B only; never used in game.
shader_type spatial;
render_mode unshaded, cull_back, depth_test_disabled, depth_draw_never, shadows_disabled;
stencil_mode write, compare_always, 1;
uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
void fragment() {
	float depth=textureLod(scene_depth,SCREEN_UV,0.0).r;
	vec4 scene=INV_PROJECTION_MATRIX*vec4(SCREEN_UV*2.0-1.0,depth,1.0);
	scene.xyz/=scene.w;
	if (abs(VERTEX.z-scene.z)>0.035) discard;
	ALBEDO=vec3(0.0);
	ALPHA=0.0;
}
