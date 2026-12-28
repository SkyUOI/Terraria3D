shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, unshaded;

uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform int fluid_kind = 0; // 0=Water, 1=Lava, 2=Honey, 3=Shimmer
uniform vec3 deep_color = vec3(0.08, 0.24, 0.68);
uniform vec3 shallow_color = vec3(0.16, 0.48, 0.88);
uniform vec3 crest_color = vec3(0.68, 0.90, 1.0);
uniform float base_alpha = 0.78;
uniform vec3 light_tint = vec3(1.0, 0.98, 0.95);
uniform vec3 horizon_fog_color = vec3(0.52, 0.67, 0.97);
uniform float horizon_fog_start = 44.0;
uniform float horizon_fog_end = 98.0;
uniform float horizon_fog_strength = 0.48;

varying vec3 world_pos;
varying vec3 world_normal;

float hash21(vec2 p) {
	p = fract(p * vec2(127.1, 311.7));
	p += dot(p, p + 34.5);
	return fract(p.x * p.y);
}

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_pos = wp;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	// Quantize to Terraria 16px-per-block pixel grid (0.5 world units = 1 block => 32 px/unit).
	// Softly blend out fine pixel ripples at far range so oceans never show moire striping.
	float cam_dist = length(world_pos - CAMERA_POSITION_WORLD);
	float detail_fade = 1.0 - smoothstep(14.0, 48.0, cam_dist);

	vec2 uv_plane = abs(world_normal.y) > 0.5 ? world_pos.xz : (abs(world_normal.x) > 0.5 ? world_pos.zy : world_pos.xy);
	vec2 px = floor(uv_plane * 24.0) / 24.0;

	// Depth fade against opaque geometry behind water (gives crisp translucent shallows & rich deep ocean).
	float water_depth = 3.0;
	if (fluid_kind == 0 || fluid_kind == 2) {
		float scene_depth = texture(depth_texture, SCREEN_UV).x;
		vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, scene_depth);
		vec4 view_scene = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
		view_scene.xyz /= view_scene.w;
		float linear_scene = -view_scene.z;
		float linear_frag = -VERTEX.z;
		water_depth = max(0.0, linear_scene - linear_frag);
	}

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
		alpha = 0.94;
	} else if (fluid_kind == 3) {
		// Terraria Shimmer: luminous pearlescent lavender-pink-cyan pixel sparkles.
		float wave = sin(px.x * 4.2 + TIME * 1.4) * 0.5 + cos(px.y * 4.6 - TIME * 1.1) * 0.5;
		vec3 c1 = vec3(0.76, 0.44, 0.98);
		vec3 c2 = vec3(0.98, 0.64, 0.94);
		vec3 c3 = vec3(0.62, 0.86, 1.0);
		col = mix(c1, c2, clamp(wave * 0.5 + 0.5, 0.0, 1.0));
		float sparkle = step(0.92, hash21(floor(uv_plane * 18.0) + vec2(floor(TIME * 3.0), 1.0))) * detail_fade;
		col = mix(col, c3, sparkle * 0.85);
		alpha = 0.84;
	} else if (fluid_kind == 2) {
		// Terraria Honey: thick golden translucent amber with slow viscous pixel bands.
		float wave = sin(px.x * 3.4 + TIME * 0.75 + sin(px.y * 2.8)) * 0.5 + 0.5;
		col = mix(vec3(0.86, 0.54, 0.06), vec3(1.0, 0.80, 0.18), wave * 0.65 + 0.25) * light_tint;
		alpha = clamp(0.78 + smoothstep(0.0, 2.2, water_depth) * 0.16, 0.72, 0.94);
	} else {
		// Terraria Water (calibrated to Sea.png cobalt ocean & Snow.png glacial cyan-teal water).
		float depth_t = smoothstep(0.18, 4.5, water_depth);
		col = mix(shallow_color, deep_color, depth_t);

		// Crisp elongated horizontal Terraria pixel wave crests & gentle shoreline foam.
		vec2 wave_px = floor(uv_plane * vec2(12.0, 28.0)) / vec2(12.0, 28.0);
		float streak = sin(wave_px.y * 9.5 + TIME * 1.45 + sin(wave_px.x * 2.2 + TIME * 0.55) * 1.4) * 0.5 + 0.5;
		float modulate = sin(wave_px.x * 1.7 - TIME * 0.65 + wave_px.y * 1.2) * 0.5 + 0.5;
		float crest_line = smoothstep(0.76, 0.94, streak * (0.45 + 0.55 * modulate)) * detail_fade;
		float shore_foam = (1.0 - smoothstep(0.0, 0.34, water_depth)) * 0.68;
		float top_face = smoothstep(0.4, 0.8, abs(world_normal.y));
		col = mix(col, crest_color, clamp((crest_line * 0.34 + shore_foam * 0.65) * top_face, 0.0, 0.78));

		// Subtle crisp pixel glints along wave ridges.
		float glint = step(0.94, hash21(floor(uv_plane * vec2(8.0, 20.0) + vec2(floor(TIME * 1.4), 0.0)))) * detail_fade;
		col = mix(col, crest_color, glint * 0.24 * top_face);

		col *= light_tint;
		alpha = clamp(mix(base_alpha * 0.68, min(0.94, base_alpha + 0.14), depth_t) + shore_foam * 0.16, 0.46, 0.95);
	}

	if (horizon_fog_strength > 0.001 && fluid_kind != 1) {
		float fog_t = smoothstep(horizon_fog_start, horizon_fog_end, cam_dist) * horizon_fog_strength;
		col = mix(col, horizon_fog_color, fog_t);
	}

	ALBEDO = col;
	ALPHA = alpha;
}
