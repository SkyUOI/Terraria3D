shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

uniform sampler2D sprite_tex : source_color, filter_nearest, repeat_disable;
uniform vec4 outline_color : source_color = vec4(1.0, 0.98, 0.33, 1.0);
uniform vec2 uv_pad = vec2(0.05, 0.05);
uniform float alpha_threshold = 0.5;
uniform bool fixed_y_billboard = true;
uniform float outline_radius_px = 1.5;

void vertex() {
	if (fixed_y_billboard) {
		float scale_x = length(MODEL_MATRIX[0].xyz);
		float scale_y = length(MODEL_MATRIX[1].xyz);
		float scale_z = length(MODEL_MATRIX[2].xyz);
		vec3 cam_z = MAIN_CAM_INV_VIEW_MATRIX[2].xyz;
		vec3 forward = vec3(cam_z.x, 0.0, cam_z.z);
		float f_len = length(forward);
		if (f_len > 1e-4) {
			forward /= f_len;
		} else {
			vec3 cam_x = MAIN_CAM_INV_VIEW_MATRIX[0].xyz;
			vec3 horiz_x = vec3(cam_x.x, 0.0, cam_x.z);
			float x_len = length(horiz_x);
			if (x_len > 1e-4) {
				horiz_x /= x_len;
				forward = normalize(cross(horiz_x, vec3(0.0, 1.0, 0.0)));
			} else {
				forward = vec3(0.0, 0.0, 1.0);
			}
		}
		vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), forward));
		vec3 up = vec3(0.0, 1.0, 0.0);
		mat4 billboard_model = mat4(
			vec4(right * scale_x, 0.0),
			vec4(up * scale_y, 0.0),
			vec4(forward * scale_z, 0.0),
			MODEL_MATRIX[3]
		);
		MODELVIEW_MATRIX = VIEW_MATRIX * billboard_model;
	}
}

float sample_alpha(vec2 p) {
	if (p.x < 0.0 || p.x > 1.0 || p.y < 0.0 || p.y > 1.0) {
		return 0.0;
	}
	return texture(sprite_tex, p).a;
}

void fragment() {
	vec2 uv = UV * (vec2(1.0) + 2.0 * uv_pad) - uv_pad;
	if (sample_alpha(uv) >= alpha_threshold) {
		discard;
	}
	vec2 texel = (vec2(1.0) / vec2(textureSize(sprite_tex, 0))) * outline_radius_px;
	float max_a = 0.0;
	max_a = max(max_a, sample_alpha(uv + vec2(-texel.x, -texel.y)));
	max_a = max(max_a, sample_alpha(uv + vec2(0.0, -texel.y)));
	max_a = max(max_a, sample_alpha(uv + vec2(texel.x, -texel.y)));
	max_a = max(max_a, sample_alpha(uv + vec2(-texel.x, 0.0)));
	max_a = max(max_a, sample_alpha(uv + vec2(texel.x, 0.0)));
	max_a = max(max_a, sample_alpha(uv + vec2(-texel.x, texel.y)));
	max_a = max(max_a, sample_alpha(uv + vec2(0.0, texel.y)));
	max_a = max(max_a, sample_alpha(uv + vec2(texel.x, texel.y)));
	if (max_a < alpha_threshold) {
		discard;
	}
	ALBEDO = outline_color.rgb;
}
