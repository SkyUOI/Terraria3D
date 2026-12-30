shader_type spatial;
// Transparent surface reading scene depth & color for real refraction, Beer-Lambert depth
// absorption, and underwater Snell's window. fog_disabled avoids double-fogging with
// explicit ocean horizon matching and underwater volumetric fog.
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded, fog_disabled;

uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform sampler2D screen_texture : hint_screen_texture, filter_linear_mipmap;
uniform int fluid_kind = 0; // 0=Water, 1=Lava, 2=Honey, 3=Shimmer
uniform vec3 deep_color = vec3(0.04, 0.16, 0.53);
uniform vec3 shallow_color = vec3(0.09, 0.32, 0.76);
uniform vec3 crest_color = vec3(0.55, 0.85, 1.0);
uniform float base_alpha = 0.78;
uniform vec3 light_tint = vec3(1.0, 0.98, 0.95);
uniform vec3 horizon_fog_color = vec3(0.08, 0.24, 0.62);
uniform vec3 sky_reflect_color = vec3(0.52, 0.67, 0.97);
uniform float horizon_fog_start = 48.0;
uniform float horizon_fog_end = 150.0;
uniform float horizon_fog_strength = 0.84;

// Subtle Terraria-scale surface swell & visual ocean horizon skirt controls.
uniform float wave_amplitude = 0.0;
uniform float is_ocean_surface = 0.0;
uniform float ocean_shore_x = 0.0;
uniform float ocean_outer_x = 0.0;
uniform float ocean_half_z = 0.0;
uniform vec2 edge_damp_center = vec2(0.0);
uniform vec2 edge_damp_half = vec2(0.0);
uniform float horizon_fade_start = 0.0;
uniform float horizon_fade_end = 0.0;

varying vec3 world_pos;
varying vec3 world_normal;
varying float wave_damp_v;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.5);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

// Organic non-grid fbm wave pattern (eliminates Cartesian checkerboard / polka-dot artifacts).
float organic_water_fbm(vec2 p, float t) {
	vec2 p1 = p * 0.55 + vec2(t * 0.24, -t * 0.14);
	// Rotate second octave by ~37 deg so wave interference never forms axis-aligned grids.
	vec2 p2 = mat2(vec2(0.80, -0.60), vec2(0.60, 0.80)) * (p * 1.12) + vec2(-t * 0.31, t * 0.19);
	float n1 = value_noise(p1);
	float n2 = value_noise(p2 + vec2(n1 * 1.35, -n1 * 0.95));
	float n3 = value_noise(p * 2.15 + vec2(t * 0.42, n2 * 1.1));
	return n1 * 0.45 + n2 * 0.38 + n3 * 0.17;
}

// Shared wave elevation function (mirrored in underwater_volume.gdshader for exact meniscus alignment).
float water_wave_height(vec2 xz, float t) {
	float w1 = sin(xz.x * 0.65 + t * 1.35 + sin(xz.y * 0.35 + t * 0.55) * 0.8);
	float w2 = cos(xz.y * 0.52 - t * 1.05 + xz.x * 0.28);
	float w3 = sin((xz.x - xz.y) * 1.15 + t * 1.85) * 0.35;
	return w1 * 0.50 + w2 * 0.32 + w3 * 0.18;
}

float compute_edge_damp(vec3 wp) {
	float damp = 1.0;
	if (is_ocean_surface > 0.5 && abs(ocean_shore_x) > 0.01) {
		float shore_dist = max(0.0, abs(wp.x) - abs(ocean_shore_x));
		damp *= smoothstep(0.0, 2.0, shore_dist);
		// Damp smoothly to 0 along the outer/flank skirt seams so BoxMesh and horizon PlaneMeshes match with zero crack.
		if (ocean_outer_x > 0.01) {
			float outer_dist = max(0.0, ocean_outer_x - abs(wp.x));
			damp *= smoothstep(0.0, 3.0, outer_dist);
		}
		if (ocean_half_z > 0.01) {
			float z_dist = max(0.0, ocean_half_z - abs(wp.z));
			damp *= smoothstep(0.0, 3.0, z_dist);
		}
	} else if (edge_damp_half.x > 0.01 && edge_damp_half.y > 0.01) {
		vec2 d = edge_damp_half - abs(wp.xz - edge_damp_center);
		float border = min(d.x, d.y);
		damp *= smoothstep(0.0, 0.45, border);
	}
	return damp;
}

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	float damp = compute_edge_damp(wp);
	wave_damp_v = damp;
	if (wave_amplitude > 0.0001 && wn.y > 0.5) {
		float dist_cam = length(wp - CAMERA_POSITION_WORLD);
		float far_calm = 1.0 - smoothstep(42.0, 120.0, dist_cam);
		// Calm vertex waves immediately at the camera lens when crossing the waterline to avoid grazing slice strips.
		float near_calm = smoothstep(0.25, 1.6, dist_cam);
		float dy = water_wave_height(wp.xz, TIME) * wave_amplitude * damp * far_calm * near_calm;
		VERTEX.y += dy;
		wp.y += dy;
	}
	world_pos = wp;
	world_normal = wn;
}

vec2 compute_wave_grad(vec2 xz, float t, float amp) {
	float eps = 0.22;
	float h0 = water_wave_height(xz, t);
	float hx = water_wave_height(xz + vec2(eps, 0.0), t);
	float hz = water_wave_height(xz + vec2(0.0, eps), t);
	return vec2(hx - h0, hz - h0) * (amp / eps);
}

void fragment() {
	bool is_top_face = world_normal.y > 0.5;
	// Never render hollow inside walls or bottom floor of a fluid box when the camera is inside it.
	if (!FRONT_FACING && !is_top_face) {
		discard;
	}

	float cam_dist = length(world_pos - CAMERA_POSITION_WORLD);
	float detail_fade = 1.0 - smoothstep(18.0, 72.0, cam_dist);

	// Smoothly melt visual ocean horizon skirts into the sky-dome pano_ocean sea color.
	float skirt_alpha = 1.0;
	if (horizon_fade_end > horizon_fade_start + 0.1) {
		skirt_alpha = 1.0 - smoothstep(horizon_fade_start, horizon_fade_end, cam_dist);
		if (skirt_alpha <= 0.002) {
			discard;
		}
	}

	// Quantize to Terraria pixel grid (16 px/block = 32 px/m; 24 px/m keeps crisp pixel feel without shimmer).
	vec2 uv_plane = abs(world_normal.y) > 0.5
		? world_pos.xz
		: (abs(world_normal.x) > 0.5 ? world_pos.zy : world_pos.xy);
	vec2 px = floor(uv_plane * 24.0) / 24.0;

	// Safe reverse-Z & standard-Z depth reconstruction (avoids NaN/Inf on far/sky pixels).
	float linear_frag = -VERTEX.z;
	float linear_scene = 500.0;
	bool hit_terrain = false;
	float raw_depth = texture(depth_texture, SCREEN_UV).x;
	if (raw_depth > 0.00005) {
		vec4 view_scene = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw_depth, 1.0);
		if (abs(view_scene.w) > 0.00001) {
			view_scene.xyz /= view_scene.w;
			linear_scene = -view_scene.z;
			// Sky dome sits at ~500m (or scaled far); anything < 220m is real terrain/objects.
			hit_terrain = linear_scene < 220.0;
		}
	}
	float water_depth = hit_terrain ? max(0.0, linear_scene - linear_frag) : 24.0;

	// Analytical surface ripple slope for refraction, Fresnel, and Snell's window.
	float eff_amp = max(wave_amplitude, 0.022) * mix(0.45, 1.0, wave_damp_v);
	vec2 wave_grad = is_top_face ? compute_wave_grad(world_pos.xz, TIME, eff_amp * 2.0) : vec2(0.0);
	vec3 surf_normal = normalize(vec3(-wave_grad.x, 1.0, -wave_grad.y));
	if (!is_top_face) {
		surf_normal = normalize(world_normal);
	}
	vec3 view_dir = normalize(CAMERA_POSITION_WORLD - world_pos);

	// ── Underwater looking UP through the water surface (Snell's Window) ──
	if (!FRONT_FACING && is_top_face) {
		vec3 under_normal = -surf_normal;
		float cos_theta = clamp(dot(under_normal, view_dir), 0.0, 1.0);

		if (fluid_kind == 1) {
			// Molten lava ceiling from beneath.
			float flow = sin(px.x * 3.8 + TIME * 1.1) * cos(px.y * 3.4 - TIME * 0.85);
			ALBEDO = mix(vec3(0.88, 0.22, 0.04), vec3(1.0, 0.62, 0.12), flow * 0.5 + 0.5);
			ALPHA = 0.92 * skirt_alpha;
		} else if (fluid_kind == 2) {
			// Viscous golden honey ceiling from beneath.
			float wave = organic_water_fbm(px * 0.8, TIME * 0.5);
			vec3 honey_up = mix(vec3(0.76, 0.46, 0.06), vec3(1.0, 0.82, 0.22), wave * 0.65 + cos_theta * 0.30) * light_tint;
			ALBEDO = honey_up;
			ALPHA = clamp(mix(0.88, 0.56, smoothstep(0.45, 0.85, cos_theta)), 0.52, 0.90) * skirt_alpha;
		} else if (fluid_kind == 3) {
			// Shimmer pearlescent ceiling from beneath.
			float wave = organic_water_fbm(px * 0.9, TIME * 0.9);
			vec2 refr_uv = clamp(SCREEN_UV + wave_grad * 0.024 * detail_fade, vec2(0.002), vec2(0.998));
			vec3 sky_up = texture(screen_texture, refr_uv).rgb;
			vec3 shimmer_tint = mix(vec3(0.78, 0.46, 1.0), vec3(0.98, 0.68, 0.96), wave);
			float window = smoothstep(0.35, 0.78, cos_theta);
			ALBEDO = mix(shimmer_tint, mix(sky_up, shimmer_tint, 0.32), window);
			ALPHA = skirt_alpha;
		} else {
			// Organic water Snell's Window: bright rippled sky/clouds/palm trees overhead,
			// smooth total-internal-reflection into shimmering deep cobalt water at grazing angles.
			vec2 rip_px = floor(world_pos.xz * 14.0) / 14.0;
			float fbm_a = organic_water_fbm(rip_px * 0.85, TIME * 0.95);
			float fbm_b = organic_water_fbm(rip_px * 1.45 + vec2(17.3, -9.1), -TIME * 0.75);
			// Organic caustic-like shimmer bands along the underside (no grid squares).
			float under_ridge = smoothstep(0.58, 0.84, 1.0 - abs(fbm_a - fbm_b) * 2.2) * detail_fade;
			float under_swell = smoothstep(0.54, 0.82, fbm_a) * detail_fade;

			vec2 organic_disp = vec2(fbm_a - 0.5, fbm_b - 0.5) * 0.024;
			vec2 refr_uv = clamp(SCREEN_UV + (wave_grad * 0.028 + organic_disp) * detail_fade, vec2(0.002), vec2(0.998));
			// Keep refracted sample strictly behind the surface plane.
			float r_raw = texture(depth_texture, refr_uv).x;
			bool r_ok = true;
			if (r_raw > 0.00005) {
				vec4 rv = INV_PROJECTION_MATRIX * vec4(refr_uv * 2.0 - 1.0, r_raw, 1.0);
				if (abs(rv.w) > 0.00001) {
					rv.xyz /= rv.w;
					if (-rv.z < linear_frag - 0.03) {
						r_ok = false;
					}
				}
			}
			vec3 above_col = texture(screen_texture, r_ok ? refr_uv : SCREEN_UV).rgb;
			float snell = smoothstep(0.32, 0.70, cos_theta);
			float rim = smoothstep(0.24, 0.52, cos_theta) * (1.0 - smoothstep(0.52, 0.78, cos_theta));

			// Overhead refracted view: clear luminous sky, sun & palm silhouettes with soft ripple sheen.
			vec3 window_col = above_col * mix(vec3(0.88, 0.97, 1.0), crest_color * 1.12, 0.14);
			window_col += crest_color * (under_ridge * 0.12 + rim * 0.16) * light_tint;

			// Total internal reflection outside Snell's window: rich organic rippled cobalt underside.
			vec3 tir_col = mix(deep_color * 0.62, shallow_color * 0.88, clamp(0.18 + under_swell * 0.42 + rim * 0.35, 0.0, 1.0)) * light_tint;
			tir_col = mix(tir_col, crest_color * light_tint, under_ridge * 0.22);

			ALBEDO = mix(tir_col, window_col, snell);
			ALPHA = skirt_alpha;
		}
	} else {
		// ── Front-facing fluid surface (viewed from above / outside) ──
		vec3 col;
		float alpha = base_alpha;

		if (fluid_kind == 1) {
			// Terraria molten lava: glowing pixel magma crust & bright orange-yellow veins.
			float flow = sin(px.x * 3.8 + TIME * 1.1) * cos(px.y * 3.4 - TIME * 0.85);
			float band = sin((px.x * 5.2 + px.y * 4.4) - TIME * 1.6 + flow * 1.6);
			float hot = smoothstep(0.15, 0.82, band * 0.5 + 0.5);
			float spark = step(0.86, hash21(floor(uv_plane * 16.0 + vec2(floor(TIME * 2.0), 0.0)))) * detail_fade;
			col = mix(vec3(0.88, 0.20, 0.03), vec3(1.0, 0.58, 0.08), hot);
			col = mix(col, vec3(1.0, 0.90, 0.34), spark * 0.65);
			alpha = 0.94 * skirt_alpha;
		} else if (fluid_kind == 3) {
			// Terraria Shimmer: luminous pearlescent lavender-pink-cyan pixel sparkles.
			float wave = organic_water_fbm(px * 0.9, TIME * 0.85);
			vec3 c1 = vec3(0.76, 0.44, 0.98);
			vec3 c2 = vec3(0.98, 0.64, 0.94);
			vec3 c3 = vec3(0.62, 0.86, 1.0);
			col = mix(c1, c2, clamp(wave, 0.0, 1.0));
			float sparkle = step(0.92, hash21(floor(uv_plane * 18.0) + vec2(floor(TIME * 3.0), 1.0))) * detail_fade;
			col = mix(col, c3, sparkle * 0.85);
			alpha = 0.84 * skirt_alpha;
		} else if (fluid_kind == 2) {
			// Terraria Honey: thick golden translucent amber with slow viscous pixel bands.
			float wave = organic_water_fbm(px * 0.7, TIME * 0.45);
			col = mix(vec3(0.86, 0.54, 0.06), vec3(1.0, 0.80, 0.18), wave * 0.65 + 0.25) * light_tint;
			if (horizon_fog_strength > 0.001 && is_ocean_surface > 0.5) {
				float fog_t = smoothstep(horizon_fog_start, horizon_fog_end, cam_dist) * horizon_fog_strength;
				col = mix(col, vec3(0.78, 0.50, 0.08) * light_tint, fog_t);
			}
			alpha = clamp(0.78 + smoothstep(0.0, 2.2, water_depth) * 0.16, 0.72, 0.94) * skirt_alpha;
		} else {
			// Terraria Water: refracted seabed + Beer-Lambert depth absorption (vanilla LightingEngine RGB ratios)
			// + organic horizontal Terraria pixel wave crests (Sea.png cobalt palette) + gentle shoreline foam.
			float refr_scale = is_top_face ? 0.013 : 0.006;
			vec2 refr_uv = clamp(SCREEN_UV + wave_grad * refr_scale * clamp(water_depth * 0.55, 0.0, 1.0) * detail_fade, vec2(0.002), vec2(0.998));
			bool refr_ok = false;
			float eff_depth = water_depth;
			bool eff_hit = hit_terrain;
			float refr_raw = texture(depth_texture, refr_uv).x;
			if (refr_raw > 0.00005) {
				vec4 rv = INV_PROJECTION_MATRIX * vec4(refr_uv * 2.0 - 1.0, refr_raw, 1.0);
				if (abs(rv.w) > 0.00001) {
					rv.xyz /= rv.w;
					float rl = -rv.z;
					if (rl >= linear_frag - 0.02) {
						refr_ok = true;
						eff_hit = rl < 220.0;
						eff_depth = eff_hit ? max(0.0, rl - linear_frag) : 24.0;
					}
				}
			}
			vec3 behind_col = texture(screen_texture, refr_ok ? refr_uv : SCREEN_UV).rgb;

			// Beer-Lambert color absorption & body color transition (clear sandy shallows -> deep Sea.png cobalt).
			float depth_t = 1.0 - exp(-eff_depth * 0.42);
			vec3 water_body = mix(shallow_color, deep_color, smoothstep(0.02, 0.88, depth_t)) * light_tint;
			vec3 absorb = exp(-eff_depth * vec3(0.52, 0.25, 0.11));
			vec3 biome_filter = mix(vec3(1.0), clamp(shallow_color * 1.35 + vec3(0.14), vec3(0.22), vec3(1.08)), clamp(depth_t * 0.65, 0.0, 0.65));
			vec3 seabed_col = behind_col * absorb * biome_filter;

			float ndv = clamp(dot(surf_normal, view_dir), 0.0, 1.0);
			// Crisp narrow grazing sky sheen preserves rich cobalt ocean saturation at normal viewing angles.
			float fresnel = pow(1.0 - ndv, 4.4) * 0.28;
			float top_face = is_top_face ? 1.0 : 0.0;

			// Organic elongated pixel wave crests (quantized in Terraria style, zero regular polka dots).
			vec2 surf_px = floor(uv_plane * vec2(12.0, 20.0)) / vec2(12.0, 20.0);
			float fbm_main = organic_water_fbm(surf_px * vec2(0.75, 0.45), TIME * 0.85);
			float fbm_fine = organic_water_fbm(surf_px * vec2(1.65, 0.95) + vec2(31.4, 12.7), -TIME * 0.65);
			// Thin horizontal rippling crest highlights along fbm ridges.
			float wave_ridge = smoothstep(0.64, 0.88, fbm_main * 0.65 + fbm_fine * 0.35) * detail_fade;
			float crest_spark = smoothstep(0.72, 0.90, 1.0 - abs(fbm_main - fbm_fine) * 2.4) * detail_fade;
			// Delicate dark-cobalt trough variation gives real 3D liquid depth instead of a flat single color.
			float trough = smoothstep(0.42, 0.18, fbm_main) * detail_fade;

			// Animated pixel shoreline foam right where water meets sloping sand/terrain.
			float shore_wobble = (fbm_fine - 0.5) * 0.12;
			float shore_foam = eff_hit ? (1.0 - smoothstep(0.0, 0.26 + shore_wobble, eff_depth)) * 0.60 : 0.0;

			// Composite refracted seabed + rich cobalt water body + subtle wave troughs & crests.
			float body_mix = is_top_face
				? clamp(mix(base_alpha * 0.30, 0.96, depth_t) + fresnel * 0.22, 0.22, 0.98)
				: clamp(mix(0.48, 0.90, depth_t), 0.48, 0.90);
			col = mix(seabed_col, water_body, body_mix);
			col = mix(col, deep_color * 0.72 * light_tint, trough * 0.24 * top_face);

			vec3 refl_tint = mix(deep_color * 0.95, sky_reflect_color, 0.42) * light_tint;
			col = mix(col, refl_tint, fresnel * 0.36 * top_face);
			col = mix(col, crest_color * light_tint, clamp((wave_ridge * 0.18 + crest_spark * 0.14 + shore_foam * 0.58) * top_face, 0.0, 0.72));

			if (horizon_fog_strength > 0.001) {
				float fog_t = smoothstep(horizon_fog_start, horizon_fog_end, cam_dist) * horizon_fog_strength;
				col = mix(col, horizon_fog_color, fog_t);
			}

			// Soft shoreline feather prevents hard polygon seam where water enters sand;
			// gentle near-lens fade avoids streaky grazing triangles when bobbing right at the waterline.
			float edge_feather = (eff_hit && is_top_face) ? smoothstep(0.0, 0.05, eff_depth) : 1.0;
			float near_lens_fade = (is_top_face && abs(CAMERA_POSITION_WORLD.y - world_pos.y) < 0.14)
				? smoothstep(0.10, 0.65, cam_dist)
				: 1.0;
			alpha = edge_feather * near_lens_fade * skirt_alpha;
		}

		ALBEDO = col;
		ALPHA = alpha;
	}
}
