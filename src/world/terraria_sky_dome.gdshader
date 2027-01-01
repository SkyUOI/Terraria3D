shader_type spatial;
// Render in the opaque pass at the far perimeter (500m) so the sky dome never sorts
// over transparent water/fluids and is captured in hint_screen_texture for water
// refraction and underwater Snell's window. fog_disabled preserves explicit sky/event tints.
render_mode unshaded, cull_front, fog_disabled;

uniform sampler2D sky_gradient : source_color, filter_linear, repeat_disable;
uniform sampler2D clouds_far : source_color, filter_nearest, repeat_enable;
uniform sampler2D clouds_near : source_color, filter_nearest, repeat_enable;
// Vanilla Main.DrawSurfaceBG cloudBG[0]=Background_112 / cloudBG[1]=Background_113
// overcast layers, composited after distant clouds and before near clouds / biome fronts.
uniform sampler2D overcast_far : source_color, filter_nearest, repeat_enable;
uniform sampler2D overcast_near : source_color, filter_nearest, repeat_enable;
uniform float overcast_opacity = 0.0;
uniform float overcast_scroll_far = 0.0;
uniform float overcast_scroll_near = 0.0;
uniform float overcast_far_screen_repeat = 0.5681818;
uniform float overcast_near_screen_repeat = 1.0135135;
uniform float overcast_far_height = 0.59675;
uniform float overcast_near_height = 0.8479167;
uniform float overcast_far_top = -0.181;
uniform float overcast_near_top = -0.189;
uniform float overcast_far_camera_offset = 0.5;
uniform float overcast_near_camera_offset = 0.5;
uniform vec3 overcast_tint = vec3(1.0, 1.0, 1.0);
uniform sampler2D sun_texture : source_color, filter_nearest, repeat_disable;
uniform sampler2D moon_texture : source_color, filter_nearest, repeat_disable;
// AuroraSky ribbon viewport texture (WeatherOverlay SubViewport) drawn into the sky
// layer before sun/moon/clouds/panoramas, so terrain occludes it naturally.
uniform sampler2D aurora_tex : source_color, filter_linear, repeat_disable;
uniform float aurora_strength = 0.0;
uniform sampler2D pano_primary : source_color, filter_nearest, repeat_enable;
uniform sampler2D pano_secondary : source_color, filter_nearest, repeat_enable;
// Vanilla Overlays.Scene[Sandstorm/Blizzard] SimpleOverlay Landscape branch
// (exact ScreenShader.fx pass FilterSandstormBackground / FilterBlizzardBackground).
uniform sampler2D storm_noise_tex : filter_linear, repeat_enable;
uniform float storm_overlay_opacity = 0.0;
uniform vec3 storm_overlay_primary = vec3(1.0);
uniform vec3 storm_overlay_secondary = vec3(0.7, 0.7, 1.0);
// uImageSize1 = noise texture size * imageScale (256,256 sandstorm / 768,192 blizzard).
uniform vec2 storm_overlay_image_size = vec2(256.0, 256.0);
uniform vec2 storm_overlay_screen_resolution = vec2(1920.0, 1200.0);
uniform vec2 storm_overlay_screen_position = vec2(0.0);
uniform vec2 storm_overlay_target_position = vec2(0.0);
uniform float storm_overlay_direction_x = 0.0;
uniform float storm_overlay_swirl_frequency = 0.407436669;
uniform float storm_overlay_direction_scale = 0.01;
uniform float storm_overlay_color_boost = 1.4;
uniform float storm_overlay_opacity_scale = 0.2;
uniform vec3 storm_overlay_sky_tint = vec3(1.0);

uniform float pano_blend = 0.0;
uniform vec3 sky_tint = vec3(1.0, 1.0, 1.0);
uniform vec3 sky_night_top = vec3(0.025, 0.042, 0.14);
uniform vec3 sky_night_horizon = vec3(0.08, 0.125, 0.27);
uniform float night_amount = 0.0;
uniform float twilight_amount = 0.0;
uniform vec3 twilight_color = vec3(1.0, 0.56, 0.34);
uniform vec3 cloud_color = vec3(1.0, 1.0, 1.0);
uniform vec3 horizon_cloud_color = vec3(1.0, 1.0, 1.0);
uniform float horizon_cloud_strength = 0.0;
uniform float cloud_opacity = 0.96;
uniform float cloud_scroll_far = 0.0;
uniform float cloud_scroll_near = 0.0;
uniform vec3 panorama_tint = vec3(1.0, 1.0, 1.0);
uniform vec3 nadir_color = vec3(0.15, 0.40, 0.29);
uniform float underground_dim = 0.0;
uniform bool is_underworld = false;

uniform vec3 celestial_dir = vec3(0.25, 0.72, -0.64);
uniform vec3 celestial_color = vec3(1.0, 0.98, 0.88);
uniform bool is_moon = false;
uniform float moon_phase = 0.0;
uniform float star_alpha = 0.0;
uniform float blood_moon_amount = 0.0;

varying vec3 local_dir;

void vertex() {
	local_dir = normalize(VERTEX);
}

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

// Vanilla ScreenShader.fx swirl wave: minimax/Taylor cosine polynomial evaluated on
// squared angle (a = angle^2), identical constants to the Dex ps_2_0 preshader.
float storm_swirl_cos_poly(float a2) {
	float r = a2 * -2.52398507e-7 + 2.47609005e-5;
	r = a2 * r - 0.00138883968;
	r = a2 * r + 0.0416666418;
	r = a2 * r - 0.5;
	r = a2 * r + 1.0;
	return r;
}

vec3 sample_stars(vec3 dir, float az) {
	if (star_alpha <= 0.005 || dir.y < 0.02) return vec3(0.0);
	// Crisp pixel-art starfield inspired by vanilla Star_0..4.png
	vec2 grid_uv = vec2(az * 96.0, asin(clamp(dir.y, 0.0, 1.0)) * 64.0);
	vec2 cell = floor(grid_uv);
	vec2 f = fract(grid_uv) - 0.5;
	float h = hash21(cell);
	if (h < 0.925) return vec3(0.0);
	vec2 offset = (vec2(hash21(cell + 19.1), hash21(cell + 73.7)) - 0.5) * 0.45;
	vec2 d = abs(f - offset);
	float cross_shape = max(
		step(d.x, 0.055) * step(d.y, 0.19),
		step(d.y, 0.055) * step(d.x, 0.19)
	);
	float core = step(max(d.x, d.y), 0.09);
	float mask = max(cross_shape * 0.75, core);
	if (mask <= 0.0) return vec3(0.0);
	float twinkle = 0.55 + 0.45 * sin(TIME * (1.8 + fract(h * 17.3) * 2.8) + h * 62.8);
	float elev_fade = smoothstep(0.02, 0.22, dir.y);
	vec3 star_tint = mix(vec3(0.84, 0.91, 1.0), vec3(1.0, 0.96, 0.80), fract(h * 41.7));
	return star_tint * mask * twinkle * elev_fade * star_alpha;
}

void fragment() {
	vec3 dir = normalize(local_dir);
	float az = atan(dir.z, dir.x) / TAU + 0.5;

	// 1. Authentic vanilla Background_0.png vertical sky gradient
	float sky_v = clamp(1.0 - pow(max(dir.y, 0.0), 0.72), 0.0, 1.0);
	vec3 day_sky = texture(sky_gradient, vec2(0.5, sky_v)).rgb * sky_tint;
	vec3 night_sky = mix(sky_night_horizon, sky_night_top, pow(max(dir.y, 0.0), 0.65));
	if (blood_moon_amount > 0.001) {
		vec3 blood_sky = mix(vec3(0.43, 0.07, 0.12), vec3(0.16, 0.02, 0.04), pow(max(dir.y, 0.0), 0.65));
		night_sky = mix(night_sky, blood_sky, blood_moon_amount);
	}
	vec3 col = mix(day_sky, night_sky, night_amount);
	if (twilight_amount > 0.001) {
		float hor_band = exp(-max(dir.y, 0.0) * 5.2);
		col = mix(col, twilight_color, hor_band * twilight_amount * 0.62);
	}
	if (is_underworld) {
		// Deep fiery obsidian cavern ceiling glow for Underworld
		col = mix(vec3(0.46, 0.11, 0.06), vec3(0.11, 0.03, 0.03), pow(max(dir.y, 0.0), 0.55));
	}

	// 2. Twinkling night stars
	if (!is_underworld) {
		col += sample_stars(dir, az);
	}

	// 2b. AuroraSky ribbons rendered offscreen by WeatherOverlay; composited in the
	// sky layer behind terrain, sun/moon, clouds and horizon panoramas.
	if (!is_underworld && aurora_strength > 0.001 && underground_dim < 0.95) {
		vec4 aurora = texture(aurora_tex, SCREEN_UV);
		col += aurora.rgb * aurora_strength;
	}

	// 3. Authentic vanilla Sun.png & Moon_0..8.png celestial disc
	if (!is_underworld && underground_dim < 0.95) {
		vec3 cdir = normalize(celestial_dir);
		float cos_ang = dot(dir, cdir);
		if (cos_ang > 0.84) {
			vec3 up_ref = abs(cdir.y) > 0.95 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 1.0, 0.0);
			vec3 right_axis = normalize(cross(up_ref, cdir));
			vec3 up_axis = normalize(cross(cdir, right_axis));
			vec2 proj = vec2(dot(dir, right_axis), dot(dir, up_axis));
			float rad = is_moon ? 0.072 : 0.088;
			float dist_n = length(proj) / rad;
			// Soft Terraria golden solar glow around the sun sprite (matches Desert/Sea/Snow references)
			if (!is_moon) {
				float glow = exp(-dist_n * dist_n * 1.45) * 0.52 * (1.0 - night_amount);
				col += celestial_color * glow;
			}
			vec2 suv = proj / (rad * 2.0) + 0.5;
			if (suv.x >= 0.0 && suv.x <= 1.0 && suv.y >= 0.0 && suv.y <= 1.0) {
				suv.y = 1.0 - suv.y;
				vec4 ctex;
				if (is_moon) {
					float phase_v = (clamp(floor(moon_phase), 0.0, 7.0) + suv.y) / 8.0;
					ctex = texture(moon_texture, vec2(suv.x, phase_v));
				} else {
					ctex = texture(sun_texture, suv);
				}
				float vis = smoothstep(-0.04, 0.05, dir.y);
				col = mix(col, ctex.rgb * celestial_color, ctex.a * vis);
			}
		}
	}

	// 4. Layered drifting vanilla pixel-art clouds (Cloud_0..21.png): distant layer.
	// NextHorizonRenderer.CloudsEnd applies HorizonClouds UseColor(tileColor) where
	// tileColor = celestial color * AuroraSky.ModifyTileColor(..., 1f).
	vec3 horizon_cloud_mod = mix(vec3(1.0), horizon_cloud_color,
		clamp(horizon_cloud_strength, 0.0, 1.0));
	if (!is_underworld && cloud_opacity > 0.005 && dir.y > -0.02 && dir.y < 0.72) {
		float cloud_v = clamp(1.0 - (dir.y + 0.02) / 0.66, 0.0, 1.0);
		float zenith_fade = smoothstep(0.70, 0.44, dir.y) * smoothstep(-0.02, 0.04, dir.y);
		vec4 cf = texture(clouds_far, vec2(fract(az * 2.0 + cloud_scroll_far), cloud_v));
		col = mix(col, cf.rgb * cloud_color * horizon_cloud_mod,
			cf.a * zenith_fade * cloud_opacity * 0.85);
	}

	// 4b. Main.DrawSurfaceBG cloudBG[0]/[1] overcast layers in exact vanilla order:
	// after DrawClouds_Distant, before DrawClouds_Closer / BackMountains / biome fronts.
	// Screen-space placement (1920x1200 reference), alpha-blended far then near.
	if (!is_underworld && overcast_opacity > 0.005 && underground_dim < 0.95) {
		float ov_opacity = overcast_opacity * (1.0 - underground_dim);
		vec3 premul = vec3(0.0);
		float trans = 1.0;
		float v_far = (SCREEN_UV.y - overcast_far_top) / max(overcast_far_height, 0.0001);
		if (v_far >= 0.0 && v_far <= 1.0) {
			float u_far = SCREEN_UV.x * overcast_far_screen_repeat - overcast_scroll_far +
				overcast_far_camera_offset;
			vec4 of = texture(overcast_far, vec2(fract(u_far), v_far));
			float a = clamp(of.a * ov_opacity, 0.0, 1.0);
			premul += trans * a * (of.rgb * overcast_tint);
			trans *= 1.0 - a;
		}
		float v_near = (SCREEN_UV.y - overcast_near_top) / max(overcast_near_height, 0.0001);
		if (v_near >= 0.0 && v_near <= 1.0) {
			float u_near = SCREEN_UV.x * overcast_near_screen_repeat - overcast_scroll_near +
				overcast_near_camera_offset;
			vec4 on = texture(overcast_near, vec2(fract(u_near), v_near));
			float a = clamp(on.a * min(1.0, ov_opacity * 1.5), 0.0, 1.0);
			premul += trans * a * (on.rgb * overcast_tint);
			trans *= 1.0 - a;
		}
		col = premul + col * trans;
	}

	// 4c. Near drifting clouds drawn in front of overcast cloudBG.
	if (!is_underworld && cloud_opacity > 0.005 && dir.y > -0.02 && dir.y < 0.72) {
		float cloud_v = clamp(1.0 - (dir.y + 0.02) / 0.66, 0.0, 1.0);
		float zenith_fade = smoothstep(0.70, 0.44, dir.y) * smoothstep(-0.02, 0.04, dir.y);
		vec4 cn = texture(clouds_near, vec2(fract(az * 2.0 + cloud_scroll_near), cloud_v));
		col = mix(col, cn.rgb * cloud_color * horizon_cloud_mod,
			cn.a * zenith_fade * cloud_opacity * 0.98);
	}

	// 5. 360-degree layered vanilla biome horizon panorama (Background_*.png)
	// Maps dir.y in [-0.30 .. +0.28] to v in [1.0 .. 0.0]; smoothly blends below -0.22
	// into the solid biome nadir color so bottom tree roots never streak vertically.
	float pano_v = clamp((0.28 - dir.y) / 0.58, 0.0, 0.992);
	if (dir.y < 0.28) {
		float pano_u = fract(az * 3.0);
		vec4 pa = texture(pano_primary, vec2(pano_u, pano_v));
		vec4 pano = pa;
		if (pano_blend > 0.001) {
			vec4 pb = texture(pano_secondary, vec2(pano_u, pano_v));
			pano = mix(pa, pb, pano_blend);
		}
		vec3 pano_col = pano.rgb * panorama_tint;
		float nadir_fade = smoothstep(-0.20, -0.34, dir.y);
		pano_col = mix(pano_col, nadir_color * panorama_tint, nadir_fade);
		float pano_alpha = max(pano.a, nadir_fade);
		col = mix(col, pano_col, pano_alpha);
	}

	// 6. Underground / Cavern darkening (matches Underground.png pitch-black backdrop)
	if (underground_dim > 0.001 && !is_underworld) {
		col = mix(col, vec3(0.015, 0.014, 0.020), underground_dim);
	}

	// 7. Vanilla SimpleOverlay Landscape noise branch (indoor/behind-backwall storm):
	// exact FilterSandstormBackground / FilterBlizzardBackground math from the
	// ScreenShader.fx ps_2_0 assembly. Vanilla texel math runs in gamma space, so
	// sample noise raw and convert the final overlay color to linear before blending.
	if (storm_overlay_opacity > 0.001 && !is_underworld) {
		vec2 image_size = max(storm_overlay_image_size, vec2(1.0));
		vec2 p = (SCREEN_UV * storm_overlay_screen_resolution + storm_overlay_screen_position) / image_size;
		vec2 swirl_angle = (fract(p * storm_overlay_swirl_frequency + 0.25) * 6.28318548 - 3.14159274);
		vec2 swirl_sq = swirl_angle * swirl_angle;
		float cos_x = storm_swirl_cos_poly(swirl_sq.x);
		float cos_y = storm_swirl_cos_poly(swirl_sq.y);
		p += vec2(cos_y, cos_x) * (storm_overlay_direction_x * storm_overlay_direction_scale);
		// PRES c2.xy = 1.2 * uTargetPosition, c3.xy = 1.4 * uTargetPosition,
		// c8.xy = uTargetPosition (already includes the -192 offscreen shift).
		vec4 n_u = texture(storm_noise_tex, p + storm_overlay_target_position * 1.2);
		vec4 n_v = texture(storm_noise_tex, p + storm_overlay_target_position * 1.4);
		vec4 n_w = texture(storm_noise_tex, p + storm_overlay_target_position);
		float a = clamp((n_u.g * 0.3 + 0.085) * 2.5, 0.0, 1.0);
		float r_a = a * a * (3.0 - 2.0 * a);
		float c = clamp((n_v.b - 0.52) * 10.0, 0.0, 1.0);
		float r_b = c * c * (3.0 - 2.0 * c);
		vec4 mixed_col = vec4(
			mix(storm_overlay_secondary * n_w.r, storm_overlay_primary, r_a),
			mix(n_w.r, 1.0, r_a));
		vec4 boosted = mix(mixed_col, vec4(storm_overlay_color_boost), r_b);
		vec4 src = boosted * storm_overlay_opacity * storm_overlay_opacity_scale;
		vec3 sky_keep = mix(vec3(0.05), vec3(1.0), storm_overlay_sky_tint);
		src.rgb *= sky_keep;
		// XNA BlendState.AlphaBlend (One, InverseSourceAlpha) with 8-bit clamped output.
		vec3 src_rgb_clamped = clamp(src.rgb, 0.0, 1.0);
		float src_a_clamped = clamp(src.a, 0.0, 1.0);
		vec3 src_linear = pow(src_rgb_clamped, vec3(2.2));
		col = src_linear + col * (1.0 - src_a_clamped);
	}

	ALBEDO = col;
}
