uniform vec4 team_color : source_color = vec4(0.2,0.45,0.95,1.0);
uniform float crowd_time = 0.0;
uniform sampler2D animation_texture : filter_nearest, repeat_disable;
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform bool use_albedo = false;
uniform vec3 idle_clip;
uniform vec3 walk_clip;
uniform vec3 run_clip;
uniform vec3 chop_clip;
uniform vec3 carry_wood_walk_clip;
uniform vec3 carry_wood_idle_clip;
uniform vec3 berry_pick_clip;
uniform vec3 carry_berry_walk_clip;
uniform vec3 carry_berry_idle_clip;
uniform vec3 mine_clip;
uniform vec3 farm_clip;
uniform vec3 build_clip;
uniform float farm_playback_speed = 3.0;
uniform float mine_playback_speed = 2.0;
// Visual playback only; wood yield, work duration and movement stay in simulation.
uniform float wood_chop_playback_speed = 4.0;
// Food currently fills the base ten-unit load in half a game second.
uniform float berry_pick_playback_speed = 4.0;
uniform int normal_offset = 353;
varying float team_mask;
varying float stone_cargo;
void vertex() {
    team_mask = step(0.5,UV2.y);
    float moving = abs(INSTANCE_CUSTOM.x);
    bool running = INSTANCE_CUSTOM.x < 0.0;
    float phase = INSTANCE_CUSTOM.y;
    float tool = INSTANCE_CUSTOM.w;
    stone_cargo = abs(tool-9.0)<0.25 ? 1.0 : 0.0;
    bool carrying_wood = INSTANCE_CUSTOM.z > 3.5 && abs(tool-3.0)<0.25;
    bool carrying_berries = INSTANCE_CUSTOM.z > 3.5 && abs(tool-5.0)<0.25;
    bool carrying_ore = INSTANCE_CUSTOM.z > 3.5 && (abs(tool-8.0)<0.25 || abs(tool-9.0)<0.25);
    bool carrying_farm = INSTANCE_CUSTOM.z > 3.5 && abs(tool-11.0)<0.25;
    bool carrying_bag = carrying_berries || carrying_ore || carrying_farm;
    bool carrying = carrying_wood || carrying_bag;
    bool farming = INSTANCE_CUSTOM.z > 0.5 && INSTANCE_CUSTOM.z < 1.5 && abs(tool-10.0)<0.25;
    bool building = INSTANCE_CUSTOM.z > 1.5 && INSTANCE_CUSTOM.z < 2.5 && abs(tool-12.0)<0.25;
    bool mining = INSTANCE_CUSTOM.z > 0.5 && INSTANCE_CUSTOM.z < 1.5 && abs(tool-7.0)<0.25;
    bool berry_picking = INSTANCE_CUSTOM.z > 0.5 && INSTANCE_CUSTOM.z < 1.5 && (abs(tool-4.0)<0.25 || abs(tool-6.0)<0.25);
    vec3 clip = carrying_wood ? carry_wood_idle_clip : (carrying_bag ? carry_berry_idle_clip : idle_clip);
    float rate = 1.0;
    float clip_time = crowd_time;
    float carry_blend = 1.0;
    if ((carrying || berry_picking || mining || farming || building) && phase < 0.0) {
        clip_time = max(0.0,crowd_time + phase + 1.0);
        carry_blend = smoothstep(0.0,(berry_picking || mining || farming) ? 0.07 : 0.18,clip_time);
        phase = 0.0;
    }
    if (moving > 0.05) {
        clip = carrying_wood ? carry_wood_walk_clip : (carrying_bag ? carry_berry_walk_clip : (running ? run_clip : walk_clip));
        rate = clamp(moving / (running ? 2.0 : 1.0),0.5,1.5);
    } else if (building) {
        clip = build_clip;
    } else if (farming) {
        clip = farm_clip;
        rate = farm_playback_speed;
    } else if (mining) {
        clip = mine_clip;
        rate = mine_playback_speed;
    } else if (berry_picking) {
        clip = berry_pick_clip;
        rate = berry_pick_playback_speed;
    } else if (INSTANCE_CUSTOM.z > 0.5 && !carrying) {
        clip = chop_clip;
        if (INSTANCE_CUSTOM.z < 1.5 && INSTANCE_CUSTOM.w > 1.5) {
            rate = wood_chop_playback_speed;
        }
        if (INSTANCE_CUSTOM.z < 1.5 && INSTANCE_CUSTOM.w > 1.5 && phase < 0.0) {
            // Work begins on arrival, not at a random position in the global loop.
            clip_time = max(0.0,crowd_time + phase + 1.0);
            phase = 0.0;
        }
    }
    if (phase < 0.0) phase = 0.0;
    float frame = fract(clip_time*rate/clip.z + phase)*clip.y;
    int row_a = int(clip.x)+int(floor(frame));
    int row_b = int(clip.x)+int(mod(floor(frame)+1.0,clip.y));
    int column = int(clamp(floor(UV2.x*float(textureSize(animation_texture,0).x)),0.0,float(textureSize(animation_texture,0).x-1)));
    float blend = fract(frame);
    VERTEX = mix(texelFetch(animation_texture,ivec2(column,row_a),0).xyz,
                 texelFetch(animation_texture,ivec2(column,row_b),0).xyz,blend);
    NORMAL = normalize(mix(texelFetch(animation_texture,ivec2(column,row_a+normal_offset),0).xyz,
                           texelFetch(animation_texture,ivec2(column,row_b+normal_offset),0).xyz,blend));
    if ((carrying || berry_picking || mining || farming || building) && carry_blend < 1.0 && UV.x >= 0.0) {
        vec3 source_clip = moving > 0.05 ? walk_clip : idle_clip;
        float source_frame = fract(clip_time*rate/source_clip.z)*source_clip.y;
        int a = int(source_clip.x)+int(floor(source_frame));
        int b = int(source_clip.x)+int(mod(floor(source_frame)+1.0,source_clip.y));
        vec3 p = mix(texelFetch(animation_texture,ivec2(column,a),0).xyz,texelFetch(animation_texture,ivec2(column,b),0).xyz,fract(source_frame));
        vec3 n = mix(texelFetch(animation_texture,ivec2(column,a+normal_offset),0).xyz,texelFetch(animation_texture,ivec2(column,b+normal_offset),0).xyz,fract(source_frame));
        VERTEX = mix(p,VERTEX,carry_blend);
        NORMAL = normalize(mix(n,NORMAL,carry_blend));
    }
    bool attachment_visible = abs(tool+UV.x)<0.25;
    if (abs(UV.x+4.0)<0.25) attachment_visible = tool>3.5 && tool<6.5;
    if (abs(UV.x+5.0)<0.25) attachment_visible = abs(tool-5.0)<0.25 || abs(tool-6.0)<0.25;
    if (abs(UV.x+8.0)<0.25) attachment_visible = carrying_ore || carrying_farm;
    if (abs(UV.x+9.0)<0.25) attachment_visible = carrying_ore;
    if (UV.x < -0.5 && !attachment_visible) {
        VERTEX = vec3(0.0);
    }
}

