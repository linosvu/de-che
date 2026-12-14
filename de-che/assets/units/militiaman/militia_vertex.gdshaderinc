uniform vec4 team_color : source_color = vec4(0.2,0.45,0.95,1.0);
uniform float crowd_time = 0.0;
uniform sampler2D animation_texture : filter_nearest, repeat_disable;
uniform vec3 idle_clip;
uniform vec3 walk_clip;
uniform vec3 run_clip;
uniform vec3 attack_clip;
uniform int normal_offset = 311;
varying float team_mask;
void vertex() {
 team_mask = step(0.5,UV2.y);
 float motion = abs(INSTANCE_CUSTOM.x);
 float phase = max(INSTANCE_CUSTOM.y,0.0);
 float clock = crowd_time;
 float rate = 1.0;
 vec3 clip = idle_clip;
 if (motion > 0.05) {
  bool running = INSTANCE_CUSTOM.x < 0.0;
  clip = running ? run_clip : walk_clip;
  rate = clamp(motion,0.65,1.5);
 } else if (INSTANCE_CUSTOM.z > 2.5) {
  clip = attack_clip;
  // Negative phase encodes the authoritative attack-state start clock.
  if (INSTANCE_CUSTOM.y < 0.0) clock = max(0.0,crowd_time+INSTANCE_CUSTOM.y+1.0);
  phase = 0.0;
 }
 float frame = fract(clock*rate/clip.z+phase)*clip.y;
 int row_a = int(clip.x)+int(floor(frame));
 int row_b = int(clip.x)+int(mod(floor(frame)+1.0,clip.y));
 int width = textureSize(animation_texture,0).x;
 int column = int(clamp(floor(UV2.x*float(width)),0.0,float(width-1)));
 float blend = fract(frame);
 VERTEX = mix(texelFetch(animation_texture,ivec2(column,row_a),0).xyz,texelFetch(animation_texture,ivec2(column,row_b),0).xyz,blend);
 NORMAL = normalize(mix(texelFetch(animation_texture,ivec2(column,row_a+normal_offset),0).xyz,texelFetch(animation_texture,ivec2(column,row_b+normal_offset),0).xyz,blend));
}
