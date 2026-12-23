shader_type spatial;
render_mode specular_disabled;

// Per-surface Echo Monolith glow. The 8-frame Glow_330 strip is projected onto
// each outward voxel-mesh face, so the glow follows the 3D surface instead of
// billboarding toward the camera.
uniform sampler2D glow_tex : source_color, filter_nearest, repeat_disable;
uniform float frame_index = 0.0;
uniform vec3 glow_tint : source_color = vec3(0.78, 0.92, 1.0);
uniform float emission_strength = 1.55;

varying vec3 local_pos;
varying vec3 local_normal;

void vertex() {
	local_pos = VERTEX;
	local_normal = NORMAL;
}

void fragment() {
	// Preserve the original active-frame pixel colors from the voxel mesh.
	ALBEDO = COLOR.rgb;
	ROUGHNESS = 1.0;

	// Monolith mesh logical bounds are 14 x 22 x 10 pixels (x, y, z).
	vec3 n = abs(normalize(local_normal));
	vec2 face_uv;
	if (n.z >= n.x && n.z >= n.y) {
		face_uv = vec2((local_pos.x + 7.0) / 14.0, 1.0 - local_pos.y / 22.0);
	} else if (n.x >= n.y) {
		face_uv = vec2((local_pos.z + 5.0) / 10.0, 1.0 - local_pos.y / 22.0);
	} else {
		face_uv = vec2((local_pos.x + 7.0) / 14.0, (local_pos.z + 5.0) / 10.0);
	}
	face_uv = clamp(face_uv, vec2(0.02), vec2(0.98));
	vec4 glow = texture(glow_tex, vec2((face_uv.x + frame_index) / 8.0, face_uv.y));

	vec3 view_normal = normalize(NORMAL);
	float facing = clamp(dot(view_normal, normalize(VIEW)), 0.0, 1.0);
	float fresnel = pow(1.0 - facing, 2.2);

	vec3 emission = glow.rgb * glow.a * emission_strength;
	emission += glow_tint * (0.10 + 0.46 * fresnel) * (0.25 + 0.75 * glow.a) * emission_strength;
	EMISSION = emission;
}
