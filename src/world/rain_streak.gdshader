shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled;

// Vanilla Main.DrawRain source rectangle (type * 4, 0, 2, 40) on the 168x42
// Rain.png sheet. MultiMesh custom data carries the 0..41 water-style frame.
uniform sampler2D rain_tex : source_color, filter_nearest, repeat_disable;

varying float v_rain_type;

void vertex() {
	v_rain_type = INSTANCE_CUSTOM.x;
}

void fragment() {
	vec2 frame_uv = vec2(
		(v_rain_type * 4.0 + UV.x * 2.0) / 168.0,
		UV.y * 40.0 / 42.0);
	vec4 c = texture(rain_tex, frame_uv);
	ALBEDO = c.rgb;
	ALPHA = c.a * 0.85;
}
