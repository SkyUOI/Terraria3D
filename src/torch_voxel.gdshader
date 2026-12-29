shader_type spatial;
render_mode unshaded, cull_back, depth_prepass_alpha;

uniform vec3 light_tint = vec3(1.0, 1.0, 1.0);
uniform float shade_strength = 0.28;
uniform float emissive_boost = 0.0;
uniform float is_flame = 0.0;
uniform float flame_base_y = 10.0;
uniform float phase_seed = 0.0;

varying vec3 v_world_normal;

void vertex() {
	if (is_flame > 0.5) {
		float h = max(0.0, VERTEX.y - flame_base_y);
		float sway = h * 0.042;
		float t = TIME * 6.5 + phase_seed;
		VERTEX.x += sin(t) * sway + sin(t * 1.9 + 1.1) * sway * 0.4;
		VERTEX.z += cos(t * 1.15 + 0.7) * sway + sin(t * 2.3) * sway * 0.35;
		VERTEX.y += sin(t * 1.6 + 0.4) * 0.042 * h;
	}
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 n = normalize(v_world_normal);
	float face = 1.0;
	if (n.y > 0.5) {
		face = 1.04;
	} else if (n.y < -0.5) {
		face = 1.0 - shade_strength * 1.15;
	} else {
		face = 1.0 - shade_strength * (0.32 + 0.48 * abs(n.x));
	}
	vec3 base_rgb = COLOR.rgb * light_tint * face;
	ALBEDO = base_rgb + COLOR.rgb * emissive_boost;
	ALPHA = COLOR.a;
}
