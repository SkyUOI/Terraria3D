shader_type spatial;
render_mode cull_front, unshaded, shadows_disabled;

uniform vec4 outline_color : source_color = vec4(1.0, 0.98, 0.33, 1.0);
uniform float outline_width_px = 3.0;
uniform float min_world_thickness = 0.014;
uniform float max_world_thickness = 0.050;

void vertex() {
	vec3 world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 world_n = MODEL_NORMAL_MATRIX * NORMAL;
	float n_len = length(world_n);
	world_n = n_len > 1e-4 ? (world_n / n_len) : vec3(0.0, 1.0, 0.0);
	float dist = length(CAMERA_POSITION_WORLD - world_pos);
	float thickness = clamp(dist * 0.0085 * (outline_width_px / 3.0), min_world_thickness, max_world_thickness);
	world_pos += world_n * thickness;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world_pos, 1.0);
}

void fragment() {
	ALBEDO = outline_color.rgb;
}
