shader_type canvas_item;
// Exact port of vanilla ScreenShader.fx ps_2_0 pass FilterSandstormForeground /
// FilterBlizzardForeground (ScreenShader.xnb 1.4.6.2) used by Filters.Scene[
// "Sandstorm"/"Blizzard"]. Drawn as the full-screen WeatherOverlay ColorRect; it
// replaces the captured frame with the filtered color (vanilla EndCapture path).
// Vanilla projection math is gamma-space; noise_tex (not source_color) and the
// canvas screen backbuffer are both sampled in gamma space to keep mask thresholds
// and screen-average math identical to the XNA shader.
render_mode blend_disabled, unshaded;

uniform sampler2D screen_texture : hint_screen_texture, filter_linear, repeat_disable;
uniform sampler2D noise_tex : filter_linear, repeat_enable;
uniform vec3 primary_color = vec3(1.1, 1.0, 0.5);
uniform vec3 secondary_color = vec3(0.7, 0.5, 0.3);
// uImageSize1 = noise texture size (256x256) * imageScale: sandstorm (256,256),
// blizzard (768,192) for UseImageScale(new Vector2(3,0.75)).
uniform vec2 image_size = vec2(256.0, 256.0);
uniform vec2 screen_resolution = vec2(1920.0, 1200.0);
// uScreenPosition / uTargetPosition after ScreenShaderData.Apply subtracts
// Main.offScreenRange (192 px in vanilla render-target sizing).
uniform vec2 screen_position = vec2(0.0);
uniform vec2 target_position = vec2(0.0);
// uDirection.x before the shader's per-storm preshader scale (0.01 sandstorm, 0.06 blizzard).
uniform float direction_x = 0.0;
uniform float intensity = 0.4;
uniform float opacity = 0.0;
uniform vec3 sky_tint = vec3(1.0);
uniform float swirl_frequency = 0.407436669;
uniform float direction_scale = 0.01;
uniform float color_boost = 1.2;
uniform float feather = 0.4;
// dp2add radius² bias: c17.x=0 (sandstorm) / c17.y=0 (blizzard) in ScreenShader.fx.
uniform float vignette_radius_offset = 0.0;

float storm_swirl_cos_poly(float a2) {
	float r = a2 * -2.52398507e-7 + 2.47609005e-5;
	r = a2 * r - 0.00138883968;
	r = a2 * r + 0.0416666418;
	r = a2 * r - 0.5;
	r = a2 * r + 1.0;
	return r;
}

void fragment() {
	vec4 screen = texture(screen_texture, SCREEN_UV);
	vec2 uv = UV;
	if (opacity > 0.001) {
		vec2 size = max(image_size, vec2(1.0));
		vec2 p = (uv * screen_resolution + screen_position) / size;
		// Vanilla swirl: fract(p.yx * freq + 0.25) * 2pi - pi, then minimax cosine.
		vec2 swirl_angle = fract(p * swirl_frequency + 0.25) * 6.28318548 - 3.14159274;
		vec2 swirl_sq = swirl_angle * swirl_angle;
		float cos_x = storm_swirl_cos_poly(swirl_sq.x);
		float cos_y = storm_swirl_cos_poly(swirl_sq.y);
		p += vec2(cos_y, cos_x) * (direction_x * direction_scale);
		// PRES c2.xy = 1.2 * uTargetPosition, c3.xy = 1.4 * uTargetPosition and
		// c9.xy = uTargetPosition; target_position is already offset-space (panning
		// position minus Main.offScreenRange 192), not a UV texel delta.
		vec4 n_u = texture(noise_tex, p + target_position * 1.2);
		vec4 n_v = texture(noise_tex, p + target_position * 1.4);
		vec4 n_w = texture(noise_tex, p + target_position);
		float a = clamp((n_u.g * 0.3 + 0.085) * 2.5, 0.0, 1.0);
		float r_a = a * a * (3.0 - 2.0 * a);
		float c = clamp((n_v.b - 0.52) * 10.0, 0.0, 1.0);
		float r_b = c * c * (3.0 - 2.0 * c);
		vec4 mixed_col = vec4(
			mix(secondary_color * n_w.r, primary_color, r_a),
			mix(n_w.r, 1.0, r_a));
		vec4 boosted = mix(mixed_col, vec4(color_boost), r_b);

		// t2 = lerp(uIntensity, 1, (screen.r + screen.g + screen.b) / 3)
		float screen_average = (screen.r + screen.g + screen.b) / 3.0;
		float k = mix(intensity, 1.0, screen_average);
		vec4 diff = boosted * k - screen;
		float blend = boosted.a * k * opacity * feather;
		vec4 out_col = screen + blend * diff;

		float radius = sqrt(dot(uv - vec2(0.5), uv - vec2(0.5)) + vignette_radius_offset);
		float vignette = min(radius, 0.5) * opacity * intensity * 4.0;
		vec3 edge_rgb = sky_tint * secondary_color * 0.4;
		vec4 edge = vec4(edge_rgb, 1.0);
		COLOR = mix(out_col, edge, vignette);
	} else {
		COLOR = screen;
	}
}
