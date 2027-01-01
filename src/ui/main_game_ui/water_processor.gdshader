shader_type canvas_item;
// Exact port of vanilla PixelShader.effect shader 22 (WaterProcessor pass) and its
// PRES block (shader 22 @ 0x69c4: oc0.x = 1/uImageSize0.y, oc1.x = 1/uImageSize0.x).
// Reads the quarter-res distortion/ripple source target with a 4-neighbour cross
// filter and writes packed (red, green, 0, 1) distortion data.
// When WaveQuality >= 3 (_useViscosityFilter), the blue channel is replaced by the
// per-pixel viscosity mask (vanilla VISCOSITY_MASK: water/shimmer 0, lava 200/255,
// honey 240/255) rendered into the 3D-mapped fluid coverage target.
render_mode blend_disabled, unshaded;

uniform sampler2D source_tex : filter_linear, repeat_disable;
uniform sampler2D viscosity_tex : source_color, filter_linear, repeat_disable;
uniform vec2 u_image_size0 = vec2(480.0, 300.0);
uniform float u_use_viscosity = 0.0;

void fragment() {
	vec2 inv = vec2(1.0) / max(u_image_size0, vec2(1.0));
	vec2 uv = UV;
	// c1.x = 1/width (x tap), c0.x = 1/height (y tap).
	vec4 left = texture(source_tex, uv + vec2(-inv.x, 0.0));
	vec4 right = texture(source_tex, uv + vec2(inv.x, 0.0));
	vec4 down = texture(source_tex, uv + vec2(0.0, -inv.y));
	vec4 up = texture(source_tex, uv + vec2(0.0, inv.y));
	vec4 center = texture(source_tex, uv);

	// r4.w = (2*L.r - 1) + 2*R.r + (2*D.r - 1) + (2*U.r - 1) - 1
	float w = (2.0 * left.r - 1.0) + 2.0 * right.r +
		(2.0 * down.r - 1.0) + (2.0 * up.r - 1.0) - 1.0;
	float center_r = 2.0 * center.r - 1.0;
	float y = 0.25 * w - center_r;
	float z = 1.0 - center.b;
	float g = center.g * 3.3333333 - 1.6666666;

	y *= z;
	y += y; // * 2
	// cmp sign encoding: sign(g)
	float sign_g = ((-g >= 0.0) ? 0.0 : 1.0) + ((g >= 0.0) ? 0.0 : -1.0);
	float g2 = g * g;
	y += g2 * sign_g;
	y += center_r;

	float exp_arg = z * -0.055141553;
	float blue_scale = 1.0 - 0.05 * center.b;
	float e = exp2(exp_arg);
	float new_c = blue_scale * (y * e - center_r);
	float new_y = y * e;
	new_y = 512.0 * (0.5 * new_y + 0.5) + 0.5;
	float sign_c = ((-new_c >= 0.0) ? 0.0 : 1.0) +
		((new_c >= 0.0) ? 0.0 : -1.0);
	float signed_sqrt = sqrt(abs(new_c)) * sign_c;
	float green = 0.3 * signed_sqrt + 0.5;
	float floor_y = new_y - fract(new_y);
	float red = floor_y * 0.001953125;

	float viscosity = 0.0;
	if (u_use_viscosity > 0.5) {
		vec4 vis = texture(viscosity_tex, uv);
		viscosity = vis.r > 0.01 ? vis.b : 0.0;
	}
	COLOR = vec4(red, green, viscosity, 1.0);
}
