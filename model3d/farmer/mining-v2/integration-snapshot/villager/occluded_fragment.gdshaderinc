uniform sampler2D scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
void fragment() {
	float depth=textureLod(scene_depth,SCREEN_UV,0.0).r;
	vec4 scene=INV_PROJECTION_MATRIX*vec4(SCREEN_UV*2.0-1.0,depth,1.0);
	scene.xyz/=scene.w;
	// Reverse-Z: compare reconstructed view distances, never raw depth values.
	// The stencil gate admits buildings/resources only, including near-body cover.
	if (-VERTEX.z <= -scene.z+0.08) discard;
	float edge=pow(1.0-abs(dot(normalize(NORMAL),normalize(VIEW))),2.0);
	ALBEDO=mix(team_color.rgb,vec3(0.78,0.91,1.0),edge*0.42);
	ALPHA=0.48+edge*0.28;
}
