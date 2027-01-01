shader_type spatial;
render_mode specular_disabled, unshaded;

uniform sampler2D prop_palette : source_color, filter_nearest, repeat_disable;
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
uniform float wind_speed = 0.22;
uniform float sway_strength = 1.0;
uniform vec3 horizon_fog_color = vec3(0.52, 0.67, 0.97);
uniform float horizon_fog_start = 42.0;
uniform float horizon_fog_end = 96.0;
uniform float horizon_fog_strength = 0.52;

varying vec3 voxel_position;
varying vec3 voxel_normal;
varying vec3 world_position;

void vertex() {
	vec3 cell_pos = (MODEL_MATRIX * vec4(VERTEX - NORMAL * 0.01, 1.0)).xyz
			/ length(MODEL_MATRIX[0].xyz);
	voxel_position = cell_pos;
	voxel_normal = NORMAL;
	float tip = fract(cell_pos.y);
	float sway_amp = (0.022 + abs(wind_speed) * 0.048) * smoothstep(0.18, 0.95, tip) * sway_strength;
	float phase = TIME * (1.8 + abs(wind_speed) * 3.0) + floor(cell_pos.x) * 1.13 + floor(cell_pos.z) * 0.87;
	vec3 local_v = VERTEX;
	local_v.x += sin(phase) * sway_amp;
	local_v.z += cos(phase * 0.83) * sway_amp * 0.65;
	VERTEX = local_v;
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float hash_cell(vec3 cell) {
	vec3 p = fract(cell * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

vec3 shade_voxel_light(vec3 position, vec3 normal, float facing) {
	float ndl = clamp(dot(normal, -normalize(sun_direction)), 0.0, 1.0);
	vec4 volume = vec4(0.0, 0.0, 0.0, far_sun_exposure);
	if (light_volume_enabled) {
		vec3 sample_pos = floor(position) + vec3(0.5) + normal * 0.35;
		vec3 raw_uvw = (sample_pos - light_origin) / light_size;
		float inside_xz = smoothstep(0.0, 0.06, min(min(raw_uvw.x, 1.0 - raw_uvw.x), min(raw_uvw.z, 1.0 - raw_uvw.z)));
		float inside_y = smoothstep(0.0, 0.06, min(raw_uvw.y, 1.0 - raw_uvw.y));
		float inside = min(inside_xz, inside_y);
		vec3 uvw = clamp(raw_uvw, vec3(0.0), vec3(1.0));
		vec4 sampled = texture(light_volume, uvw);
		volume.rgb = sampled.rgb * inside;
		float horiz_far_sun = far_sun_exposure * smoothstep(far_sun_min_y - 4.0, far_sun_min_y + 2.0, sample_pos.y);
		volume.a = raw_uvw.y < 0.0 ? sampled.a : mix(horiz_far_sun, sampled.a, inside_xz);
	}
	vec3 local_light = volume.rgb * mix(0.80, 1.0, facing);
	vec3 sun_lighted = sun_light * volume.a * mix(0.76, 1.02, ndl);
	vec3 ambient = ambient_light * mix(0.88, 1.0, facing);
	return max(max(local_light, sun_lighted), ambient);
}

void fragment() {
	if (!show_echo_blocks && hide_when_echo_hidden) discard;
	vec4 pal = texture(prop_palette, UV);
	float glow = clamp((pal.a - 128.0 / 255.0) * (255.0 / 127.0), 0.0, 1.0);
	float variation = hash_cell(floor(voxel_position));
	vec3 normal = normalize(voxel_normal);
	float facing = dot(normal, normalize(vec3(0.32, 1.0, 0.22))) * 0.5 + 0.5;
	vec3 light = shade_voxel_light(voxel_position, normal, facing);
	vec3 effective_light = max(light, vec3(glow));
	vec3 base = pal.rgb * COLOR.rgb * mix(0.97, 1.03, variation);
	vec3 shaded = base * effective_light;
	shaded *= tile_color_tint;
	if (horizon_fog_strength > 0.001) {
		float dist = length(world_position - CAMERA_POSITION_WORLD);
		float fog_t = smoothstep(horizon_fog_start, horizon_fog_end, dist) * horizon_fog_strength;
		shaded = mix(shaded, horizon_fog_color, fog_t);
	}
	ALBEDO = shaded;
	ROUGHNESS = 1.0;
}
