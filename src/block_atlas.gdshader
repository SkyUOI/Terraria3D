shader_type spatial;
render_mode specular_disabled;

uniform sampler2D atlas : source_color, filter_nearest, repeat_disable;
uniform vec2 atlas_size;
uniform float grass_row;
uniform float leaf_row;
varying vec3 voxel_position;

void vertex() {
	// Local coordinates are in blocks, including when a terrain is scaled.
	voxel_position = (MODEL_MATRIX * vec4(VERTEX - NORMAL * 0.01, 1.0)).xyz
			/ length(MODEL_MATRIX[0].xyz);
}

float hash_cell(vec3 cell) {
	vec3 p = fract(cell * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

void fragment() {
	vec2 uv_scaled = UV * atlas_size;
	vec2 tile = clamp(floor(uv_scaled), vec2(0.0), atlas_size - vec2(1.0));
	vec2 within = clamp(uv_scaled - tile, vec2(0.001), vec2(0.999));
	float variation = hash_cell(floor(voxel_position));
	bool grass_side = tile.y == grass_row && tile.x == 0.0;
	bool grass_top = tile.y == grass_row && tile.x == 1.0;
	if (grass_side) {
		// Mirror grass sides horizontally only so the grass overhang stays on top.
		if (variation > 0.5) within.x = 1.0 - within.x;
	} else if (grass_top || tile.y == leaf_row) {
		// Mirror and rotate non-directional tiles to break up grid repetition.
		if (variation > 0.5) within.x = 1.0 - within.x;
		if (fract(variation * 2.0) > 0.5) within.y = 1.0 - within.y;
		if (fract(variation * 4.0) > 0.5) within = within.yx;
	}
	vec3 pixel = texture(atlas, (tile + within) / atlas_size).rgb;
	ALBEDO = pixel * COLOR.rgb * mix(0.96, 1.04, variation);
	ROUGHNESS = 1.0;
}
