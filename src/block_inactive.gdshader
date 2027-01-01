shader_type spatial;
render_mode specular_disabled, unshaded, blend_mix;

// WorldGen Wiring.DeActive inactive tile: actColor 0.4 darkening with alpha ghost blend.
uniform float inactive_tint = 0.4;
uniform float inactive_alpha = 0.62;

uniform sampler2D atlas : source_color, filter_nearest, repeat_disable;
uniform vec2 atlas_size;
uniform float atlas_variants = 3.0;
uniform float grass_row;
uniform float leaf_row;
uniform float echo_block_row = -1.0;
uniform bool show_echo_blocks = false;
uniform bool hide_when_echo_hidden = false;
uniform sampler3D light_volume : filter_linear, repeat_disable;
uniform bool light_volume_enabled = false;
uniform vec3 light_origin = vec3(0.0);
uniform vec3 light_size = vec3(64.0, 48.0, 64.0);
uniform float far_sun_exposure = 1.0;
uniform float far_sun_min_y = 32.0;
uniform vec3 sun_light = vec3(1.0, 0.98, 0.94);
uniform vec3 ambient_light = vec3(0.018, 0.022, 0.032);
uniform vec3 sun_direction = vec3(0.0, -1.0, 0.0);
uniform vec3 tile_color_tint = vec3(1.0);
uniform sampler2D biome_tint_map : source_color, filter_linear, repeat_disable;
uniform bool biome_tint_enabled = false;
uniform vec2 biome_tint_origin = vec2(0.0);
uniform vec2 biome_tint_size = vec2(128.0);
uniform vec3 horizon_fog_color = vec3(0.52, 0.67, 0.97);
uniform float horizon_fog_start = 42.0;
uniform float horizon_fog_end = 96.0;
uniform float horizon_fog_strength = 0.52;

varying vec3 voxel_position;
varying vec3 voxel_normal;
varying vec3 world_position;

void vertex() {
	// Local coordinates are in blocks, including when a terrain is scaled.
	vec4 world_v = MODEL_MATRIX * vec4(VERTEX, 1.0);
	world_position = world_v.xyz;
	voxel_position = (MODEL_MATRIX * vec4(VERTEX - NORMAL * 0.01, 1.0)).xyz
			/ length(MODEL_MATRIX[0].xyz);
	voxel_normal = NORMAL;
}

float hash_cell(vec3 cell) {
	vec3 p = fract(cell * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

vec3 shade_voxel_light(vec3 position, vec3 normal, float facing) {
	float ndl = clamp(dot(normal, -normalize(sun_direction)), 0.0, 1.0);
	// Crisp Terraria face separation: bright sunlit top, clean readable sides, rich underside.
	float face_sun = normal.y > 0.5
		? mix(0.92, 1.0, ndl)
		: (normal.y < -0.5 ? 0.56 : mix(0.75, 0.93, ndl));
	vec4 volume = vec4(0.0, 0.0, 0.0, far_sun_exposure);
	float crevice_ao = 1.0;
	if (light_volume_enabled) {
		vec3 sample_pos = position + normal * 0.5;
		vec3 raw_uvw = (sample_pos - light_origin) / light_size;
		float inside_xz = smoothstep(0.0, 0.06, min(min(raw_uvw.x, 1.0 - raw_uvw.x), min(raw_uvw.z, 1.0 - raw_uvw.z)));
		float inside_y = smoothstep(0.0, 0.06, min(raw_uvw.y, 1.0 - raw_uvw.y));
		float inside = min(inside_xz, inside_y);
		vec3 uvw = clamp(raw_uvw, vec3(0.0), vec3(1.0));
		vec4 sampled = texture(light_volume, uvw);
		// Subtle voxel crevice darkening using neighboring air light falloff.
		vec3 outer_uvw = clamp((position + normal * 1.15 - light_origin) / light_size, vec3(0.0), vec3(1.0));
		float outer_sun = texture(light_volume, outer_uvw).a;
		crevice_ao = mix(1.0, mix(0.84, 1.0, clamp(sampled.a / max(outer_sun, 0.05), 0.0, 1.0)), inside * 0.55);
		volume.rgb = sampled.rgb * inside;
		float horiz_far_sun = far_sun_exposure * smoothstep(far_sun_min_y - 4.0, far_sun_min_y + 2.0, sample_pos.y);
		volume.a = raw_uvw.y < 0.0 ? sampled.a : mix(horiz_far_sun, sampled.a, inside_xz);
	}
	vec3 local_light = volume.rgb * mix(0.78, 1.0, facing);
	vec3 sun_lighted = sun_light * volume.a * face_sun * crevice_ao;
	vec3 ambient = ambient_light * mix(0.82, 1.0, facing);
	return max(max(local_light, sun_lighted), ambient);
}

void fragment() {
	vec2 uv_scaled = UV * atlas_size;
	vec2 tile = clamp(floor(uv_scaled), vec2(0.0), atlas_size - vec2(1.0));
	if (!show_echo_blocks && (hide_when_echo_hidden || (echo_block_row >= 0.0 && tile.y == echo_block_row))) discard;
	vec2 within = clamp(uv_scaled - tile, vec2(0.001), vec2(0.999));
	vec3 cell = floor(voxel_position);
	float variation = hash_cell(cell);
	float variant = floor(hash_cell(cell + vec3(17.0, 31.0, 47.0)) * atlas_variants);
	variant = clamp(variant, 0.0, max(0.0, atlas_variants - 1.0));
	bool grass_side = tile.y == grass_row && tile.x == 0.0;
	bool grass_top = tile.y == grass_row && tile.x == 1.0;
	bool is_leaves = tile.y == leaf_row;
	if (grass_side) {
		// Mirror grass sides horizontally only so the grass overhang stays on top.
		if (variation > 0.5) within.x = 1.0 - within.x;
	} else if (grass_top || is_leaves) {
		// Mirror and rotate non-directional organic turf/foliage to eliminate grid repetition.
		if (variation > 0.5) within.x = 1.0 - within.x;
		if (fract(variation * 2.0) > 0.5) within.y = 1.0 - within.y;
		if (fract(variation * 4.0) > 0.5) within = within.yx;
	}
	float phys_col = variant * atlas_size.x + tile.x;
	vec2 atlas_uv = vec2((phys_col + within.x) / (atlas_size.x * atlas_variants), (tile.y + within.y) / atlas_size.y);
	vec3 pixel = texture(atlas, atlas_uv).rgb;
	if (is_leaves && biome_tint_enabled) {
		vec2 tint_uv = (voxel_position.xz - biome_tint_origin) / biome_tint_size;
		if (tint_uv.x >= 0.0 && tint_uv.x <= 1.0 && tint_uv.y >= 0.0 && tint_uv.y <= 1.0) {
			vec4 bt = texture(biome_tint_map, tint_uv);
			if (bt.a > 0.01) {
				// Remap Tiles_192 leaf luminance onto the biome's vanilla Tree_Tops palette
				// while preserving crisp pixel leaf shadows and dark outlines.
				float lum = dot(pixel, vec3(0.24, 0.62, 0.14));
				float t = clamp((lum - 0.05) * 2.15, 0.0, 1.0);
				vec3 tinted = mix(bt.rgb * 0.26, bt.rgb * 1.24, t);
				pixel = mix(pixel, tinted, bt.a);
			}
		}
	}
	vec3 normal = normalize(voxel_normal);
	float facing = dot(normal, normalize(vec3(0.32, 1.0, 0.22))) * 0.5 + 0.5;
	vec3 light = shade_voxel_light(voxel_position, normal, facing);
	// Subtle micro-contrast only; primary variation now comes from authentic 3-variant vanilla tiles.
	vec3 base = pixel * COLOR.rgb * mix(0.98, 1.02, variation);
	vec3 shaded = base * light;
	shaded *= tile_color_tint;
	if (horizon_fog_strength > 0.001) {
		float dist = length(world_position - CAMERA_POSITION_WORLD);
		float fog_t = smoothstep(horizon_fog_start, horizon_fog_end, dist) * horizon_fog_strength;
		shaded = mix(shaded, horizon_fog_color, fog_t);
	}
	ALBEDO = shaded * inactive_tint;
	ALPHA = inactive_alpha;
	ROUGHNESS = 1.0;
}
