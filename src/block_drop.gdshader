shader_type spatial;
render_mode specular_disabled, unshaded;

uniform sampler2D atlas : source_color, filter_nearest, repeat_disable;
uniform vec2 atlas_size;
uniform float atlas_variants = 3.0;
uniform float block_size = 0.5;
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
uniform vec3 horizon_fog_color = vec3(0.52, 0.67, 0.97);
uniform float horizon_fog_start = 42.0;
uniform float horizon_fog_end = 96.0;
uniform float horizon_fog_strength = 0.52;

varying vec3 drop_voxel_center;
varying vec3 world_normal;
varying vec3 world_position;

void vertex() {
	vec4 world_v = MODEL_MATRIX * vec4(VERTEX, 1.0);
	world_position = world_v.xyz;
	vec3 drop_center = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	drop_voxel_center = drop_center / max(block_size, 0.001);
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

vec3 shade_drop_light(vec3 center_voxel, vec3 normal, float facing) {
	float ndl = clamp(dot(normal, -normalize(sun_direction)), 0.0, 1.0);
	float side_shade = mix(0.74, 0.94, max(ndl, facing * 0.45));
	float face_sun = normal.y > 0.5
		? mix(0.94, 1.0, ndl)
		: (normal.y < -0.5 ? 0.58 : side_shade);
	vec4 volume = vec4(0.0, 0.0, 0.0, far_sun_exposure);
	if (light_volume_enabled) {
		vec3 sample_pos = center_voxel + vec3(0.0, 0.25, 0.0);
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
	vec3 sun_lighted = sun_light * volume.a * face_sun;
	vec3 ambient = ambient_light * mix(0.82, 1.0, facing);
	return max(max(local_light, sun_lighted), ambient);
}

void fragment() {
	vec2 uv_scaled = UV * atlas_size;
	vec2 tile = clamp(floor(uv_scaled), vec2(0.0), atlas_size - vec2(1.0));
	vec2 within = clamp(uv_scaled - tile, vec2(0.001), vec2(0.999));
	vec2 atlas_uv = vec2((tile.x + within.x) / (atlas_size.x * atlas_variants), (tile.y + within.y) / atlas_size.y);
	vec3 pixel = texture(atlas, atlas_uv).rgb;
	vec3 normal = normalize(world_normal);
	float facing = dot(normal, normalize(vec3(0.32, 1.0, 0.22))) * 0.5 + 0.5;
	vec3 light = shade_drop_light(drop_voxel_center, normal, facing);
	vec3 shaded = pixel * light * tile_color_tint;
	if (horizon_fog_strength > 0.001) {
		float dist = length(world_position - CAMERA_POSITION_WORLD);
		float fog_t = smoothstep(horizon_fog_start, horizon_fog_end, dist) * horizon_fog_strength;
		shaded = mix(shaded, horizon_fog_color, fog_t);
	}
	ALBEDO = shaded;
	ROUGHNESS = 1.0;
}
