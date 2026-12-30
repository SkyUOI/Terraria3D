shader_type canvas_item;

// Vanilla Filters.Scene["Sandstorm"/"Blizzard"] foreground screen shader approximation.
// Colors, image scale, target position pan, intensity and opacity are driven by
// ScreenEffectInitializer + SceneState/SandstormShaderData/BlizzardShaderData in C#.
uniform sampler2D noise_tex : filter_linear, repeat_enable;
uniform vec3 primary_color = vec3(1.0, 1.0, 1.0);
uniform vec3 secondary_color = vec3(0.7, 0.7, 1.0);
uniform vec2 image_scale = vec2(1.0, 1.0);
uniform vec2 target_position = vec2(0.0);
uniform float intensity = 0.4;
uniform float opacity = 0.0;
uniform vec3 sky_tint = vec3(1.0);

void fragment() {
	vec2 screen_size = vec2(1.0) / SCREEN_PIXEL_SIZE;
	vec2 pixels = SCREEN_UV * screen_size;
	// Vanilla noise.png is 256x256; image_scale maps it 1:1 to pixels.
	vec2 noise_uv = pixels / 256.0 * image_scale + target_position * 0.1;
	vec3 n = texture(noise_tex, noise_uv).rgb;
	float grain = dot(n, vec3(0.299, 0.587, 0.114));
	float streak = smoothstep(0.08, 0.55, grain);
	vec3 tint = mix(secondary_color, primary_color, 0.25 + 0.75 * streak) * sky_tint;
	// Screen-shader noise streaks stay a translucent foreground veil so the 3D world
	// and Dust particles remain readable, like vanilla Filters.Scene[Sandstorm/Blizzard].
	float alpha = clamp(opacity * intensity * (0.15 + 0.55 * streak), 0.0, 0.35);
	COLOR = vec4(tint, alpha);
}
