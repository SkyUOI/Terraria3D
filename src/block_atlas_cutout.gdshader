shader_type spatial;
render_mode specular_disabled, unshaded, cull_disabled;

uniform sampler2D atlas : source_color, filter_nearest, repeat_disable;
uniform vec2 atlas_size;
uniform float grass_row;
uniform float leaf_row;
uniform float echo_block_row = -1.0;
uniform bool show_echo_blocks = false;
uniform bool hide_when_echo_hidden = false;
uniform sampler3D light_volume : filter_linear, repeat_disable;
uniform bool light_volume_enabled = false;
uniform vec3 light_origin = vec3(0.0);
uniform vec3 light_size = vec3(64.0, 48.0, 64.0);
uniform vec3 sun_light = vec3(1.0, 0.96, 0.88);
uniform vec3 ambient_light = vec3(0.03, 0.035, 0.05);
uniform vec3 sun_direction = vec3(0.0, -1.0, 0.0);
varying vec3 voxel_position;
varying vec3 voxel_normal;

void vertex() {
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
	vec4 volume = vec4(0.0);
	if (light_volume_enabled) {
		vec3 sample_pos = position + normal * 0.5;
		vec3 uvw = clamp((sample_pos - light_origin) / light_size, vec3(0.0), vec3(1.0));
		volume = texture(light_volume, uvw);
	} else {
		volume.a = 1.0;
	}
	vec3 local_light = volume.rgb * mix(0.72, 1.0, facing);
	vec3 sun_lighted = sun_light * volume.a * mix(0.60, 1.05, ndl);
	vec3 ambient = ambient_light * mix(0.85, 1.0, facing);
	return max(max(local_light, sun_lighted), ambient);
}

void fragment() {
	vec2 uv_scaled = UV * atlas_size;
	vec2 tile = clamp(floor(uv_scaled), vec2(0.0), atlas_size - vec2(1.0));
	if (!show_echo_blocks && (hide_when_echo_hidden || (echo_block_row >= 0.0 && tile.y == echo_block_row))) discard;
	vec2 within = clamp(uv_scaled - tile, vec2(0.001), vec2(0.999));
	vec4 tex = texture(atlas, (tile + within) / atlas_size);
	if (tex.a < 0.5) discard;
	float variation = hash_cell(floor(voxel_position));
	vec3 normal = normalize(voxel_normal);
	float facing = dot(normal, normalize(vec3(0.32, 1.0, 0.22))) * 0.5 + 0.5;
	vec3 light = shade_voxel_light(voxel_position, normal, facing);
	vec3 base = tex.rgb * COLOR.rgb * mix(0.96, 1.04, variation);
	ALBEDO = base * light;
	ROUGHNESS = 1.0;
}
