shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

instance uniform float building_progress = 1.0;
instance uniform float damage_amount = 0.0;
instance uniform float food_ratio = 1.0;

varying vec3 farm_position;
varying float crop_mask;
varying float row_index;

void vertex() {
    farm_position = VERTEX;
    crop_mask = COLOR.a;
    row_index = VERTEX.x < -1.45 ? 0.0 : (VERTEX.x < 0.0 ? 1.0 : (VERTEX.x < 1.45 ? 2.0 : 3.0));
    float growth = smoothstep(.46 + row_index*.025, .98, building_progress);
    if (crop_mask > .75) {
        VERTEX.y = .04 + max(VERTEX.y-.04,0.0) * mix(.08,1.0,growth);
    }
}

void fragment() {
    float progress = clamp(building_progress,0.0,1.0);
    // The terrain dirt stamp remains after the crops and fence disappear.
    if (food_ratio <= 0.0 && crop_mask >= .25) { discard; }
    // First till each row, then sow seedlings. Opaque cutouts avoid alpha blending.
    if (crop_mask < .25 && progress < .045 + row_index*.13) { discard; }
    if (crop_mask > .75 && progress < .48 + row_index*.025) { discard; }
    if (crop_mask >= .25 && crop_mask <= .75 && progress < .12) { discard; }
    // Soil overlays are only a construction cue. Finished fields use terrain's
    // existing dirt stamp directly, with no second hard-edged soil surface.
    if (crop_mask < .25 && progress >= .86 + row_index*.035) { discard; }
    vec3 base = COLOR.rgb;
    if (crop_mask > .75) {
        vec3 dry_crop = vec3(.72,.52,.075) * (.75 + COLOR.g);
        base = mix(base,dry_crop,1.0-clamp(food_ratio,0.0,1.0));
    }
    if (progress < .999 && crop_mask < .25) {
        float sweep = mix(-2.6,2.6,fract(TIME*.65));
        float work_band = 1.0-smoothstep(.025,.13,abs(farm_position.z-sweep));
        base = mix(base,vec3(.27,.19,.075),work_band*.38);
    }
    base = mix(base,base*vec3(.62,.48,.35),clamp(damage_amount,0.0,1.0)*.45);
    ALBEDO = base;
    ROUGHNESS = .95;
    METALLIC = 0.0;
}
