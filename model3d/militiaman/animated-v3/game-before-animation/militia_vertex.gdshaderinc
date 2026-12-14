uniform vec4 team_color : source_color = vec4(0.2,0.45,0.95,1.0);
uniform float crowd_time = 0.0;
varying float team_mask;

vec3 militia_rotate_x(vec3 v, float a) {
	float s = sin(a);
	float c = cos(a);
	return vec3(v.x,c*v.y-s*v.z,s*v.y+c*v.z);
}

void vertex() {
	team_mask = step(0.5,UV2.y);
	int part = int(round(UV2.x));
	float motion = clamp(abs(INSTANCE_CUSTOM.x),0.0,1.5);
	float phase = max(INSTANCE_CUSTOM.y,0.0)*6.2831853;
	float gait = sin(crowd_time*8.0+phase)*min(motion,1.0);
	bool attacking = INSTANCE_CUSTOM.z > 2.5 && motion < 0.05;
	vec3 pivot = vec3(0.0);
	float angle = 0.0;
	if (part == 1 || part == 2) {
		pivot = vec3(part == 1 ? -0.1594 : 0.2125,0.6906,-0.0266);
		angle = gait*(part == 1 ? 0.6 : -0.6);
	} else if (part == 3 || part == 4) {
		pivot = vec3(part == 3 ? -0.1771 : 0.2568,1.3813,0.0);
		angle = gait*(part == 3 ? -0.3 : 0.45);
		if (attacking) {
			// Cosmetic two-second sword stroke; damage remains simulation-owned.
			float stroke = sin(crowd_time*3.14159265+phase);
			angle = part == 4 ? -0.65+1.15*stroke : -0.22;
		}
	}
	VERTEX = pivot+militia_rotate_x(VERTEX-pivot,angle);
	NORMAL = militia_rotate_x(NORMAL,angle);
	float bob = motion > 0.05 ? abs(gait)*0.025 : sin(crowd_time*2.3+phase)*0.008;
	VERTEX.y += bob;
}
