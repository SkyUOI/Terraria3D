shader_type canvas_item;
// Exact port of vanilla PixelShader.effect shader 21 (WaterDistortionObject pass,
// no PRES/CTAB constants). Used to draw wet-entity wave quads / ripple sprites into
// the quarter-resolution distortion source target.
render_mode blend_mix, unshaded;

void fragment() {
	// v0 = vertex color (r=dirX*0.5+0.5, g=dirY*0.5+0.5, b=strength/scale).
	vec3 v0 = COLOR.rgb;
	// r0.xy = normalize(v0.xy - 0.5)
	vec2 dir_v = v0.xy - vec2(0.5);
	float len_v_sq = dot(dir_v, dir_v);
	dir_v *= inversesqrt(max(len_v_sq, 1e-20));
	// r1.xy = normalize(t0.xy - 0.5), r0.z = length(t0.xy - 0.5)
	vec2 dir_t = UV - vec2(0.5);
	float len_t_sq = dot(dir_t, dir_t);
	dir_t *= inversesqrt(max(len_t_sq, 1e-20));
	float dist_t = sqrt(max(len_t_sq, 0.0));
	// r1.z = max(dist_t * 25.12, 6.28)
	float radius = max(dist_t * 25.12, 6.28);
	// c0.z = -0.2; max(dot(-dir_v, dir_t) - 0.2, 0)
	float face = max(-dot(dir_v, dir_t) - 0.2, 0.0);
	// Angle from radius; cmp(y >= 0, -0.0063711135, angle)
	float angle = fract(radius * 0.15915494 + 0.5) * 6.2831855 - 3.1415927;
	float y_term = radius - 12.56;
	if (y_term >= 0.0) angle = -0.0063711135;
	// sincos dst.x = cos, then max(-cos, 0)
	float c = cos(angle);
	float wave = (c >= 0.0) ? 0.0 : -c;
	wave *= face;
	float value = wave * v0.z;
	COLOR = vec4(value, 0.0, 0.0, value);
}
