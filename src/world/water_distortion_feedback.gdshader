shader_type canvas_item;
// WaterShaderData.StepLiquids frame cadence: the distortion target preserves previous
// contents, shifts them by the per-step screen/world delta, clears out-of-rect texels
// to (0.5,0.5,0.5,1), then new wave/ripple quads draw on top before WaterProcessor.
render_mode blend_disabled, unshaded;

uniform sampler2D prev_tex : repeat_disable, filter_linear;
uniform vec2 u_target_size = vec2(384.0, 225.0);
uniform vec2 u_scroll = vec2(0.0);
uniform float u_use_feedback = 0.0;

void fragment() {
	vec4 col = vec4(0.5, 0.5, 0.0, 1.0);
	if (u_use_feedback > 0.5) {
		vec2 uv = UV - u_scroll / max(u_target_size, vec2(1.0));
		if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) {
			col = vec4(0.5, 0.5, 0.5, 1.0);
		} else {
			col = texture(prev_tex, uv);
		}
	}
	COLOR = col;
}
