shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;
uniform vec4 team_color : source_color = vec4(0.2,0.45,0.95,1.0);
uniform float crowd_time = 0.0;
uniform sampler2D animation_texture : filter_nearest, repeat_disable;
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform bool use_albedo = false;
uniform vec3 idle_clip;
uniform vec3 walk_clip;
uniform vec3 run_clip;
uniform vec3 chop_clip;
uniform int normal_offset = 353;
varying float team_mask;
void vertex() {
    team_mask = step(0.5,UV2.y);
    float moving = INSTANCE_CUSTOM.x;
    float phase = INSTANCE_CUSTOM.y;
    vec3 clip = idle_clip;
    float rate = 1.0;
    if (moving > 0.05) {
        clip = moving > 1.25 ? run_clip : walk_clip;
        rate = clamp(moving,0.5,1.5);
    } else if (INSTANCE_CUSTOM.z > 0.5) {
        clip = chop_clip;
    }
    float frame = fract(crowd_time*rate/clip.z + phase)*clip.y;
    int row_a = int(clip.x)+int(floor(frame));
    int row_b = int(clip.x)+int(mod(floor(frame)+1.0,clip.y));
    int column = int(clamp(floor(UV2.x*float(textureSize(animation_texture,0).x)),0.0,float(textureSize(animation_texture,0).x-1)));
    float blend = fract(frame);
    VERTEX = mix(texelFetch(animation_texture,ivec2(column,row_a),0).xyz,
                 texelFetch(animation_texture,ivec2(column,row_b),0).xyz,blend);
    NORMAL = normalize(mix(texelFetch(animation_texture,ivec2(column,row_a+normal_offset),0).xyz,
                           texelFetch(animation_texture,ivec2(column,row_b+normal_offset),0).xyz,blend));
    if (UV.x < -0.5 && abs(INSTANCE_CUSTOM.w+UV.x)>0.25) {
        VERTEX = vec3(0.0);
    }
}
void fragment() {
    vec3 base = COLOR.rgb;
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
