shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

uniform sampler2D grass_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D sand_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D sand_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D building_mask : filter_linear_mipmap, repeat_disable;
uniform sampler2D blend_noise : filter_linear_mipmap, repeat_enable;
uniform vec2 land_size = vec2(512.0);
uniform vec2 noise_offset = vec2(0.0);
uniform float tile_size = 8.0;
uniform float beach_width = 7.0;
uniform bool detail_normals = true;
uniform bool has_surface = false;
uniform bool ocean_only = false;
uniform sampler2D height_field : filter_linear, repeat_disable;
uniform sampler2D surface_field : filter_linear, repeat_disable;
uniform float field_side = 257.0;
varying vec3 world_position;

float noise(vec2 p) {
	return texture(blend_noise,p/8.0).r;
}
void vertex() {
	world_position=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
	if (has_surface && abs(world_position.x) <= land_size.x * 0.5 && abs(world_position.z) <= land_size.y * 0.5) {
		vec2 field_uv = ((world_position.xz / land_size + vec2(0.5)) * (field_side - 1.0) + vec2(0.5)) / field_side;
		float h = texture(height_field, field_uv).r;
		VERTEX.y += max(h, -0.05);
		world_position.y += max(h, -0.05);
		vec2 texel = vec2(1.0 / field_side);
		float hx = texture(height_field, field_uv + vec2(texel.x, 0.0)).r - texture(height_field, field_uv - vec2(texel.x, 0.0)).r;
		float hz = texture(height_field, field_uv + vec2(0.0, texel.y)).r - texture(height_field, field_uv - vec2(0.0, texel.y)).r;
		NORMAL = normalize(vec3(-hx / (2.0 * land_size.x / (field_side - 1.0)), 1.0, -hz / (2.0 * land_size.y / (field_side - 1.0))));
		NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), texture(surface_field, field_uv).r));
	}
}
void fragment() {
	vec2 p=world_position.xz;
	vec2 uv=p/tile_size;
	float macro=noise((p+noise_offset)*0.045)*0.65+noise((p-noise_offset)*0.12)*0.35;
	float small=noise(p*0.9+noise_offset);
	// Both samples repeat; world-space coordinates keep adjacent ground meshes aligned.
	vec3 grass=texture(grass_albedo,uv).rgb;
	vec3 rotated_grass=texture(grass_albedo,vec2(-uv.y,uv.x)*0.73+vec2(0.31,0.17)).rgb;
	grass=mix(grass,rotated_grass,0.30)*mix(0.86,1.12,macro);
	vec3 dirt=texture(dirt_albedo,uv*0.8).rgb;
	vec3 sand=texture(sand_albedo,uv*0.7).rgb;
	float stamp=texture(building_mask,p/land_size+vec2(0.5)).r;
	float dirt_weight=max(smoothstep(0.64,0.83,macro)*0.48,smoothstep(0.08,0.92,stamp+(small-0.5)*0.14));
	vec2 border=abs(p)-land_size*0.5;
	float edge=max(border.x,border.y);
	if (ocean_only && edge < 0.0) {
		discard;
	}
	// Sand stays inside the playable boundary; water starts outside its collider/grid.
	float shore_noise=(noise(p*0.28+noise_offset)-0.5)*2.4;
	float sand_weight=smoothstep(-beach_width,-0.8,edge+shore_noise);
	float water_weight=smoothstep(0.15,1.8,edge);
	vec2 field_uv = ((p / land_size + vec2(0.5)) * (field_side - 1.0) + vec2(0.5)) / field_side;
	vec4 surface = has_surface ? texture(surface_field, field_uv) : vec4(0.0);
	float inside_land = (1.0 - step(0.0, edge));
	float river = surface.r * inside_land;
	sand_weight = max(sand_weight, surface.g * inside_land * 0.88);
	water_weight = max(water_weight, smoothstep(0.12, 0.88, river));
	vec3 land=mix(mix(grass,dirt,dirt_weight),sand,sand_weight);
	float wet=smoothstep(-2.3,0.2,edge)*(1.0-water_weight);
	land*=1.0-wet*0.18;
	float ripple=sin(p.x*1.7+p.y*0.8+TIME*0.8)*sin(p.y*1.4-TIME*0.55);
	vec3 water=mix(vec3(0.12,0.39,0.43),vec3(0.045,0.19,0.30),smoothstep(1.0,16.0,edge));
	water+=ripple*0.013;
	float flow = sin(p.y * 0.55 - TIME * 1.8 + sin(p.x * 0.8)) * 0.5 + 0.5;
	vec3 river_color = mix(vec3(0.045, 0.24, 0.34), vec3(0.19, 0.47, 0.49), 0.3 + flow * 0.16);
	river_color = mix(river_color, mix(vec3(0.38, 0.49, 0.33), vec3(0.56, 0.61, 0.44), small), surface.a * 0.78);
	water = mix(water, river_color, river);
	float river_foam = (1.0 - smoothstep(0.0, 0.22, abs(river - 0.5))) * (0.1 + flow * 0.12);
	water += river_foam * vec3(0.6, 0.7, 0.6);
	float foam=(1.0-smoothstep(0.4,2.8,edge))*water_weight*(1.0-river)*(0.35+0.15*sin(p.x*2.0+p.y*2.1+TIME));
	water=mix(water,vec3(0.68,0.76,0.65),foam);
	ALBEDO=mix(land,water,water_weight);
	vec3 normal=vec3(0.5,0.5,1.0);
	if (detail_normals) {
		normal=mix(texture(grass_normal,uv).rgb,texture(dirt_normal,uv*0.8).rgb,dirt_weight);
		normal=mix(normal,texture(sand_normal,uv*0.7).rgb,sand_weight);
	}
	NORMAL_MAP=mix(normal,vec3(0.5,0.5,1.0),water_weight);
	NORMAL_MAP_DEPTH=0.45;
	ROUGHNESS=mix(0.95,0.5,water_weight);
}
