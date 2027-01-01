shader_type canvas_item;
// Exact port of vanilla ScreenShader.effect shader 9 (FilterWaterDistortion) and its
// PRES block (shader 9 @ 0x3088 / PRES @ 0x3280), with optional sequential HeatDistortion
// pre-shift for the single combined screen pass.
//   c0 = 1/uImageSize1 (Images/Misc/noise 256x256, s1)
//   c1.x = +uProgress*0.04, c2.x = -uProgress*0.04
//   c3 = 1/uImageSize2 (quarter-res distortion/ripple target, s2)
//   c5 = uOpacity*32/uScreenResolution (offset scale)
//   c6 = 1/uImageSize3 (water coverage target, s3)
// vanilla sampler states: s0 PointClamp, s1 LinearWrap, s2 anisotropic clamp,
// s3 PointClamp. In this 3D mapping the screen-aligned water coverage target uses
// uTargetPosition=(0,0) and uImageSize3=uScreenResolution so its UV is screen UV.
render_mode blend_disabled, unshaded;

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_nearest;
uniform sampler2D noise_tex : repeat_enable, filter_linear;
uniform sampler2D distortion_tex : repeat_disable, filter_linear;
uniform sampler2D water_tex : repeat_disable, filter_linear;

uniform vec2 u_screen_resolution = vec2(1920.0, 1200.0);
uniform vec2 u_screen_position = vec2(0.0);
uniform vec2 u_target_position = vec2(0.0);
uniform vec2 u_image_offset = vec2(0.0);
uniform float u_intensity = 1.0;
uniform float u_opacity = 1.0;
uniform float u_progress = 0.0;
uniform vec2 u_image_size1 = vec2(256.0, 256.0);
uniform vec2 u_image_size2 = vec2(480.0, 300.0);
uniform vec2 u_image_size3 = vec2(1920.0, 1200.0);

// Combined pass only: FilterManager applies WaterDistortion (VeryHigh) then
// HeatDistortion (Low), so combined output is Water(p + heatOffset(p)).
uniform float u_heat_enabled = 0.0;
uniform float u_time = 0.0;
uniform float u_heat_intensity = 0.0;
uniform float u_heat_opacity = 1.0;
uniform vec2 u_heat_screen_position = vec2(0.0);
uniform vec2 u_heat_image_size1 = vec2(256.0, 256.0);

vec2 heat_offset_for(vec2 uv) {
	vec2 noise_uv = (uv * u_screen_resolution + u_heat_screen_position) /
		max(u_heat_image_size1, vec2(1.0));
	vec2 n0 = texture(noise_tex,
		vec2(noise_uv.x * 0.5, noise_uv.y * 0.5 - 0.04 * u_time)).rg;
	vec2 n1 = texture(noise_tex,
		vec2(noise_uv.x * 0.5, noise_uv.y * 0.5 + 0.04 * u_time)).rg;
	return (n1 - n0 - vec2(0.5)) *
		(u_heat_opacity * u_heat_intensity / max(u_screen_resolution, vec2(1.0)));
}

vec4 sample_water_screen(vec2 uv) {
	// s0 is PointClamp in WaterShaderData.Apply; repeat_disable provides clamp.
	return texture(screen_texture, clamp(uv, vec2(0.0), vec2(1.0)));
}

void fragment() {
	vec2 t0 = SCREEN_UV;
	if (u_heat_enabled > 0.5) {
		t0 += heat_offset_for(SCREEN_UV);
	}
	vec2 res = max(u_screen_resolution, vec2(1.0));
	vec2 inv_noise = vec2(1.0) / max(u_image_size1, vec2(1.0));
	vec2 inv_dist = vec2(1.0) / max(u_image_size2, vec2(1.0));
	vec2 inv_water = vec2(1.0) / max(u_image_size3, vec2(1.0));
	// PRES c5 = uOpacity * 32 / uScreenResolution.
	vec2 c5 = u_opacity * 32.0 / res;

	// r0.zw = (v*H + uScreenPosition.y, u*W + uScreenPosition.x) / noiseSize.
	vec2 noise_base = vec2(t0.x * res.x + u_screen_position.x,
		t0.y * res.y + u_screen_position.y) * vec2(inv_noise.x, inv_noise.y);
	vec2 noise_uv_a = vec2(noise_base.x * 0.1,
		noise_base.y * 0.1 + u_progress * 0.04);
	vec2 noise_uv_b = vec2(noise_base.x * 0.2,
		noise_base.y * 0.2 - u_progress * 0.04);

	// r3.xy = 0.25 * (screenPixel + uImageOffset) / distortionTargetSize.
	vec2 dist_uv = vec2(t0.x * res.x + u_image_offset.x,
		t0.y * res.y + u_image_offset.y) * 0.25 *
		vec2(inv_dist.x, inv_dist.y);

	vec4 noise_a = texture(noise_tex, noise_uv_a);
	vec4 noise_b = texture(noise_tex, noise_uv_b);
	vec4 dist_sample = texture(distortion_tex, dist_uv);

	// mul(r1.xy, r0.wzyx, 0.1): (noise_a.r-noise_b.r, noise_a.g-noise_b.g)*0.1
	vec2 diff = vec2(noise_a.r - noise_b.r, noise_a.g - noise_b.g) * 0.1;
	// add/mad: (dist.r - 0.5) * (1 - 0.4*dist.b)
	float dist_term = (dist_sample.r - 0.5) * (1.0 - 0.4 * dist_sample.b);
	float clamped_dist = clamp(-dist_term, -0.3, 0.3);
	vec2 offset_term = vec2(diff.x * u_intensity,
		diff.y * u_intensity + clamped_dist);
	float noise_len = length(diff);
	float brightness_term = dist_term * 0.3 + noise_len;

	// mul(r1.xy, r2, c14): x *= 0.1, y *= 1.0; then scale by c5 and add t0.
	vec2 screen_offset = vec2(offset_term.x * 0.1, offset_term.y) * c5;
	vec2 distorted_uv = t0 + screen_offset;
	// r0.w = 0.001 + offset_term.y*c5.y, then saturate(*500) and smoothstep factor.
	float smooth_in = clamp((0.001 + offset_term.y * c5.y) * 500.0, 0.0, 1.0);
	float smooth_factor = smooth_in * smooth_in * (3.0 - 2.0 * smooth_in);

	// mad(r1.zw, r1.wzyx, r0.wzyx, c9.wzyx) -> distorted pixel + targetPosition.
	vec2 water_distorted_uv = vec2(distorted_uv.x * res.x + u_target_position.x,
		distorted_uv.y * res.y + u_target_position.y) * vec2(inv_water.x, inv_water.y);
	vec2 water_original_uv = vec2(t0.x * res.x + u_target_position.x,
		t0.y * res.y + u_target_position.y) * vec2(inv_water.x, inv_water.y);

	vec4 screen_distorted = sample_water_screen(distorted_uv);
	vec4 water_distorted = texture(water_tex, water_distorted_uv);
	vec4 water_original = texture(water_tex, water_original_uv);
	vec4 screen_original = sample_water_screen(t0);

	// 3D-mapped coverage target stores visible liquid coverage in R (vanilla
	// waterTarget alpha in the 2D pipeline).
	float w_dist = min(water_distorted.r * 100.0, 1.0);
	float w_orig = min(water_original.r * 100.0, 1.0);
	float w_diff = w_dist - w_orig;
	float w_sum = min((w_dist + w_orig) * 100.0, 1.0);
	float mask = clamp(abs(w_diff) *
		(1.0 - abs(smooth_factor * 2.0 + w_diff - 1.0)), 0.0, 1.0);
	float one_minus_mask = 1.0 - mask;
	float blend = w_sum * one_minus_mask;

	// lrp(r3, r0.y, r1, r4) = mix(screen_original, screen_distorted, r0.y)
	vec4 mixed = mix(screen_original, screen_distorted, blend);
	float sum_rgb = mixed.r + mixed.g + mixed.b;
	float boost = one_minus_mask * w_dist * brightness_term * sum_rgb;
	COLOR = vec4(mixed.rgb + boost * 0.33333334, mixed.a);
}
