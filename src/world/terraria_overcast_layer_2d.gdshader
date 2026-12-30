shader_type spatial;
// Independent 2D overcast background layer: camera-facing quad at the back of the
// world (inside the sky dome, outside terrain) with depth testing so 3D terrain/walls
// occlude it like vanilla DrawSurfaceBG layers. fog_disabled/unshaded preserves exact
// pixel-art colors; transparent mix composites far then near cloudBG[0]/[1] strips.
render_mode unshaded, cull_disabled, depth_draw_never, fog_disabled;

uniform sampler2D overcast_far : source_color, filter_nearest, repeat_enable;
uniform sampler2D overcast_near : source_color, filter_nearest, repeat_enable;
uniform float overcast_opacity = 0.0;
uniform float overcast_scroll_far = 0.0;
uniform float overcast_scroll_near = 0.0;
// Vanilla DrawSurfaceBG screen-space placement on the 1920x1200 reference canvas:
// screen repeats = 1920/(textureWidth*bgScale), height fraction = textureHeight*bgScale/1200,
// top = (num3*900+600+scAdj+pushBGTopHack)/1200 for cloudBG[0],
//       (num3*1100+750+scAdj+pushBGTopHack)/1200 for cloudBG[1].
uniform float overcast_far_screen_repeat = 0.5681818;
uniform float overcast_near_screen_repeat = 1.0135135;
uniform float overcast_far_height = 0.59675;
uniform float overcast_near_height = 0.8479167;
uniform float overcast_far_top = -0.181;
uniform float overcast_near_top = -0.189;
uniform float overcast_far_camera_offset = 0.5;
uniform float overcast_near_camera_offset = 0.5;
uniform vec3 overcast_tint = vec3(1.0, 1.0, 1.0);

void fragment() {
	// QuadMesh UV spans the viewport; match vanilla DrawSurfaceBG screen coordinates.
	vec2 screen_uv = UV;
	vec3 premul = vec3(0.0);
	float trans = 1.0;
	if (overcast_opacity > 0.001) {
		float v_far = (screen_uv.y - overcast_far_top) / max(overcast_far_height, 0.0001);
		if (v_far >= 0.0 && v_far <= 1.0) {
			float u_far = screen_uv.x * overcast_far_screen_repeat - overcast_scroll_far +
				overcast_far_camera_offset;
			vec4 of = texture(overcast_far, vec2(fract(u_far), v_far));
			float a = clamp(of.a * overcast_opacity, 0.0, 1.0);
			premul += trans * a * (of.rgb * overcast_tint);
			trans *= 1.0 - a;
		}
		float v_near = (screen_uv.y - overcast_near_top) / max(overcast_near_height, 0.0001);
		if (v_near >= 0.0 && v_near <= 1.0) {
			float u_near = screen_uv.x * overcast_near_screen_repeat - overcast_scroll_near +
				overcast_near_camera_offset;
			vec4 on = texture(overcast_near, vec2(fract(u_near), v_near));
			float a = clamp(on.a * min(1.0, overcast_opacity * 1.5), 0.0, 1.0);
			premul += trans * a * (on.rgb * overcast_tint);
			trans *= 1.0 - a;
		}
	}
	float out_alpha = 1.0 - trans;
	if (out_alpha <= 0.001) {
		discard;
	}
	ALBEDO = premul / out_alpha;
	ALPHA = out_alpha;
}
