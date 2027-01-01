shader_type spatial;
// Full-screen spatial post quad in the WaterCoverageViewport. The viewport first
// renders the normal world so hint_depth_texture contains opaque terrain/entity depth;
// then this quad reads the proxy-only depth/viscosity target and keeps only proxy pixels
// that are not occluded by closer scene geometry.
//
// 3D-mapped coverage target channels (sampled downstream):
//   R = visible liquid coverage (1 covered, 0 otherwise)
//   G = 0 (unused)
//   B = vanilla VISCOSITY_MASK (0 water/shimmer, 200/255 lava, 240/255 honey)
//   A = 1 (full-screen replace; coverage lives in R because spatial blending cannot
//       write alpha 0 over the opaque scene color)
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, fog_disabled;

uniform sampler2D proxy_tex : source_color, filter_nearest, repeat_disable;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float u_inv_depth_range = 0.0009765625; // 1 / 1024 world units
uniform float u_occlusion_bias = 0.05;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

void fragment() {
	// Proxy texture is sRGB-encoded on write (source_color decodes it back to the
	// linear hi/lo bytes produced in FluidSystem.GetCoverageMaterial).
	vec4 proxy = texture(proxy_tex, SCREEN_UV);
	float hi = floor(proxy.r * 255.0 + 0.5);
	float lo = floor(proxy.g * 255.0 + 0.5);
	float proxy_dn = (hi * 256.0 + lo) / 65535.0;
	float proxy_depth = proxy_dn / max(u_inv_depth_range, 1e-8);
	float coverage = step(0.5, proxy.a);

	float scene_depth = 1e9;
	float raw_depth = texture(depth_tex, SCREEN_UV).x;
	if (raw_depth > 0.00005) {
		vec4 view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw_depth, 1.0);
		if (abs(view.w) > 0.00001) {
			view.xyz /= view.w;
			scene_depth = -view.z;
		}
	}
	float visible = 1.0;
	if (coverage > 0.5 && raw_depth > 0.00005 &&
			scene_depth + u_occlusion_bias < proxy_depth) {
		visible = 0.0;
	}
	float cov = coverage * visible;
	ALBEDO = vec3(cov, 0.0, cov > 0.5 ? proxy.b : 0.0);
	ALPHA = 1.0;
}
