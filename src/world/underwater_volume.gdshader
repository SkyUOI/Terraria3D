shader_type spatial;
// Full-screen volumetric underwater immersion overlay (RenderPriority = 20).
// Uses blend_mix + hint_depth_texture (never hint_screen_texture) so it layers cleanly
// OVER terraria_water's Snell's window while applying true 3D distance-based Beer-Lambert
// underwater fog, depth darkening, sunlit seabed pixel caustics, and a wave-matched meniscus.
render_mode blend_mix, depth_test_disabled, depth_draw_never, cull_disabled, unshaded, fog_disabled;

uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform int fluid_kind = 0; // 0=Water, 1=Lava, 2=Honey, 3=Shimmer
uniform float surface_y = 22.25;
uniform float wave_amplitude = 0.045;
uniform float cam_near = 0.05;
uniform vec3 shallow_color = vec3(0.09, 0.32, 0.76);
uniform vec3 deep_color = vec3(0.04, 0.16, 0.53);
uniform vec3 crest_color = vec3(0.55, 0.85, 1.0);
uniform vec3 light_tint = vec3(1.0, 0.98, 0.95);
uniform float daylight = 1.0;
uniform float fog_density = 0.115;
uniform float base_tint = 0.22;
uniform float max_fog_alpha = 0.992;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.5);
	return fract(p.x * p.y);
}

// Identical to terraria_water.gdshader so the waterline meniscus tracks surface waves seamlessly.
float water_wave_height(vec2 xz, float t) {
	float w1 = sin(xz.x * 0.65 + t * 1.35 + sin(xz.y * 0.35 + t * 0.55) * 0.8);
	float w2 = cos(xz.y * 0.52 - t * 1.05 + xz.x * 0.28);
	float w3 = sin((xz.x - xz.y) * 1.15 + t * 1.85) * 0.35;
	return w1 * 0.50 + w2 * 0.32 + w3 * 0.18;
}

float sample_caustics(vec2 xz, float t) {
	// Quantized Terraria pixel caustics projected onto sunlit underwater sand & coral.
	vec2 px = floor(xz * 14.0) / 14.0;
	float a = sin(px.x * 2.6 + t * 1.45 + sin(px.y * 1.9 - t * 0.95));
	float b = cos(px.y * 2.8 - t * 1.25 + cos(px.x * 2.1 + t * 1.10));
	float net = 1.0 - abs(a + b) * 0.5;
	return smoothstep(0.62, 0.95, net);
}

void vertex() {
	// Full-screen clip-space quad (z=0.5 is safely inside both Vulkan [0,1] and OpenGL [-1,1]).
	POSITION = vec4(VERTEX.xy, 0.5, 1.0);
}

void fragment() {
	// Reconstruct unit world-space view ray using finite mid-depth z=0.5.
	vec4 ray_view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, 0.5, 1.0);
	ray_view.xyz /= ray_view.w;
	vec3 ray_dir_view = normalize(ray_view.xyz);
	vec3 ray_dir_world = normalize((INV_VIEW_MATRIX * vec4(ray_dir_view, 0.0)).xyz);

	// Split-waterline check at camera near plane with gentle organic wave ripple across the lens.
	float t_near = max(0.02, cam_near) / max(0.20, -ray_dir_view.z);
	vec3 near_world = CAMERA_POSITION_WORLD + ray_dir_world * t_near;
	float lens_ripple = (sin(SCREEN_UV.x * 11.0 + TIME * 2.3) * 0.006 + sin(SCREEN_UV.x * 21.0 - TIME * 1.7) * 0.003) * (wave_amplitude > 0.001 ? 1.0 : 0.3);
	float local_surface_y = surface_y + water_wave_height(near_world.xz, TIME) * wave_amplitude + lens_ripple;
	float signed_submerge = local_surface_y - near_world.y;
	if (signed_submerge < -0.018) {
		discard;
	}

	// Reconstruct opaque world geometry hit from scene depth buffer.
	float scene_dist = 500.0;
	bool hit_terrain = false;
	vec3 scene_world_pos = CAMERA_POSITION_WORLD + ray_dir_world * 500.0;
	float raw_depth = texture(depth_texture, SCREEN_UV).x;
	if (raw_depth > 0.00005) {
		vec4 vs = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw_depth, 1.0);
		if (abs(vs.w) > 0.00001) {
			vs.xyz /= vs.w;
			float ld = -vs.z;
			if (ld < 220.0) {
				hit_terrain = true;
				scene_dist = length(vs.xyz);
				scene_world_pos = (INV_VIEW_MATRIX * vec4(vs.xyz, 1.0)).xyz;
			}
		}
	}

	// Exact optical path length through the fluid volume:
	// - Looking up toward the surface exits at t_exit, keeping Snell's window bright & legible.
	// - Looking horizontally or down through deep water integrates out to seabed or abyssal fog.
	float cam_depth = max(0.0, surface_y - CAMERA_POSITION_WORLD.y);
	float t_exit = 500.0;
	if (ray_dir_world.y > 0.001) {
		t_exit = max(0.0, (surface_y - CAMERA_POSITION_WORLD.y) / ray_dir_world.y);
	}
	float water_dist = min(scene_dist, t_exit);
	bool exiting_to_sky = ray_dir_world.y > 0.001 && t_exit < scene_dist;

	// Volumetric exponential extinction (Beer-Lambert distance fog + near-camera submersion tint).
	float dist_fog = 1.0 - exp(-water_dist * fog_density);
	float fog_alpha = clamp(mix(base_tint, max_fog_alpha, dist_fog), base_tint, max_fog_alpha);
	// Keep overhead Snell's window bright & translucent while far horizon fades to rich deep ocean.
	if (exiting_to_sky && fluid_kind == 0) {
		float snell_clear = smoothstep(0.40, 0.84, ray_dir_world.y);
		fog_alpha *= mix(1.0, 0.56, snell_clear);
	}

	// Directional scattering & depth darkening (brighter looking up toward sunlight, deeper cobalt looking down).
	float up_scatter = smoothstep(-0.50, 0.70, ray_dir_world.y);
	float depth_dim = mix(1.0, 0.46, clamp(cam_depth / 14.0, 0.0, 1.0));
	vec3 fog_col;
	if (fluid_kind == 1) {
		fog_col = mix(vec3(0.76, 0.16, 0.02), vec3(1.0, 0.50, 0.08), up_scatter * 0.55);
	} else if (fluid_kind == 2) {
		fog_col = mix(vec3(0.68, 0.40, 0.04), vec3(0.98, 0.76, 0.16), up_scatter * 0.55) * light_tint;
	} else if (fluid_kind == 3) {
		fog_col = mix(vec3(0.58, 0.30, 0.86), vec3(0.94, 0.64, 0.98), up_scatter * 0.65);
	} else {
		fog_col = mix(deep_color * 0.58, shallow_color * 0.96, up_scatter * 0.58) * depth_dim * light_tint;
	}

	// Sunlit underwater pixel caustics projected onto upward-facing seabed terrain, coral & chests.
	if (fluid_kind == 0 && hit_terrain && !exiting_to_sky && daylight > 0.05 && scene_world_pos.y < surface_y - 0.10) {
		vec3 dpx = dFdx(scene_world_pos);
		vec3 dpy = dFdy(scene_world_pos);
		float max_step = max(length(dpx), length(dpy));
		vec3 cross_n = cross(dpx, dpy);
		float n_len = length(cross_n);
		float upward = (n_len > 0.00001 && max_step < 1.2) ? abs(cross_n.y / n_len) : 0.0;
		float depth_below = max(0.0, surface_y - scene_world_pos.y);
		float caustic_fade = smoothstep(0.45, 0.80, upward) * exp(-depth_below * 0.12) * exp(-water_dist * 0.095) * daylight;
		if (caustic_fade > 0.01) {
			float c_val = sample_caustics(scene_world_pos.xz, TIME) * caustic_fade;
			fog_col = mix(fog_col, crest_color * light_tint, clamp(c_val * 0.68, 0.0, 0.60));
			fog_alpha = clamp(fog_alpha + c_val * 0.12, 0.0, max_fog_alpha);
		}
	}

	// Delicate drifting underwater micro-motes (subtle & soft, scaled by daylight/shimmer).
	float mote_vis = fluid_kind == 3 ? 0.65 : (0.18 + 0.42 * daylight);
	if ((fluid_kind == 0 || fluid_kind == 3) && cam_depth > 0.35 && mote_vis > 0.05) {
		vec2 mote_uv = SCREEN_UV * vec2(110.0, 62.0) + vec2(sin(TIME * 0.30 + SCREEN_UV.y * 4.0) * 0.9, TIME * 0.65);
		vec2 mcell = floor(mote_uv);
		vec2 mf = fract(mote_uv) - 0.5;
		float mh = hash21(mcell);
		if (mh > 0.982) {
			vec2 moff = (vec2(hash21(mcell + 13.7), hash21(mcell + 41.3)) - 0.5) * 0.55;
			float mdist = length(mf - moff);
			float mspot = (1.0 - smoothstep(0.05, 0.16, mdist));
			float mtwinkle = (0.45 + 0.55 * sin(TIME * 2.1 + mh * 40.0)) * mote_vis;
			vec3 mote_col = fluid_kind == 3 ? vec3(0.95, 0.82, 1.0) : mix(shallow_color, crest_color, 0.65) * light_tint;
			fog_col = mix(fog_col, mote_col, mspot * mtwinkle * 0.28);
			fog_alpha = clamp(fog_alpha + mspot * mtwinkle * 0.04, 0.0, max_fog_alpha);
		}
	}

	// Gentle deep-water screen vignette for tactile underwater framing without cluttering HUD.
	vec2 centered = SCREEN_UV * 2.0 - 1.0;
	float vig = smoothstep(0.68, 1.44, length(centered)) * (0.12 + 0.10 * clamp(cam_depth / 10.0, 0.0, 1.0));
	fog_col = mix(fog_col, deep_color * 0.32 * light_tint, vig * (fluid_kind == 0 ? 1.0 : 0.4));
	fog_alpha = clamp(fog_alpha + vig * 0.24, 0.0, max_fog_alpha);

	// Soft luminous cyan-white waterline meniscus right at the half-submerged wave boundary.
	float meniscus = 1.0 - smoothstep(0.0, 0.024, abs(signed_submerge));
	float meniscus_fade = smoothstep(-0.018, 0.010, signed_submerge);
	vec3 meniscus_col = fluid_kind == 1
		? vec3(1.0, 0.82, 0.35)
		: (fluid_kind == 2 ? vec3(1.0, 0.88, 0.42) : crest_color * light_tint);
	fog_col = mix(fog_col, meniscus_col, meniscus * 0.55);
	fog_alpha = max(fog_alpha * meniscus_fade, meniscus * 0.46);

	ALBEDO = fog_col;
	ALPHA = clamp(fog_alpha, 0.0, 0.995);
}
