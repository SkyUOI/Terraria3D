# Run after scripts/sculpt_avatar.py with the project's capture-game.sh.
extends SceneTree

const DIR := "res://.godot/avatar-study/"
var parts := {}
var model: Node3D
var camera: Camera3D
var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize():
	run.call_deferred()

func run():
	if output.is_empty():
		output = ProjectSettings.globalize_path(DIR)
	var doc := GLTFDocument.new()
	var state := GLTFState.new()
	var variant := OS.get_environment("AVATAR_VARIANT")
	if variant.is_empty():
		variant = "study"
	if doc.append_from_file(DIR + variant + ".glb", state) != OK:
		quit(1)
		return
	model = doc.generate_scene(state)
	var viewport := SubViewport.new()
	viewport.size = root.size
	viewport.transparent_bg = true
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(viewport)
	viewport.add_child(model)
	for part in model.get_children():
		parts[part.name] = part
	var expected := ["Face", "Helmet" if variant == "wood" else "Hair", "Tunic",
		"ArmL", "ArmR", "LegL", "LegR"]
	if parts.size() != 7 or not parts.has_all(expected):
		push_error(str(parts.keys()))
		quit(1)
		return
	camera = Camera3D.new()
	viewport.add_child(camera)
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 2.65
	var env := Environment.new()
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color("ffffff")
	env.ambient_light_energy = 0.55
	camera.environment = env
	var sun := DirectionalLight3D.new()
	viewport.add_child(sun)
	sun.rotation_degrees = Vector3(-48,-32,0)
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 15
	sun.light_energy = 0.82
	var display := TextureRect.new()
	display.texture = viewport.get_texture()
	display.size = root.size
	var mat := ShaderMaterial.new()
	mat.shader = Shader.new()
	mat.shader.code = """
shader_type canvas_item;
void fragment(){
	vec2 p = UV - vec2(0.5,0.5);
	p.x *= TEXTURE_PIXEL_SIZE.y/TEXTURE_PIXEL_SIZE.x;
	vec3 bg = mix(vec3(.13,.19,.31),vec3(.43,.62,.68),max(0.,1.-length(p*1.24)));
	bg *= .54+.46*smoothstep(.2,1.,length((p-vec2(0.,.37))*vec2(3.6,17.)));
	vec4 c = texture(TEXTURE,UV);
	float edge = 0.;
	for(int i=0;i<8;i++){
		float a = float(i)*.785398;
		edge=max(edge,texture(TEXTURE,UV+vec2(cos(a),sin(a))*.005*vec2(TEXTURE_PIXEL_SIZE.x/TEXTURE_PIXEL_SIZE.y,1.)).a);
	}
	COLOR=vec4(mix(mix(bg,vec3(.073,.052,.111),edge),c.rgb,c.a),1.);
}"""
	display.material = mat
	root.add_child(display)
	for angle in [0,45,90,135,180,225,270,315]:
		await shot(angle, 0 if angle % 90 == 0 else 12, str(angle))
	# Pose sketches only. The runtime player and use timers are untouched.
	parts.ArmL.rotation.x = 0.85
	parts.ArmR.rotation.x = -0.85
	parts.LegL.rotation.x = -0.70
	parts.LegR.rotation.x = 0.5
	model.position.y = 0.21
	await shot(60, 8, "jump")
	model.position.y = 0
	parts.LegL.rotation.x = 0
	parts.LegR.rotation.x = 0
	parts.ArmR.rotation.x = 0.25
	for index in 3:
		parts.ArmL.basis = Basis(Vector3.BACK, [0.95, 0.0, 0.0][index]) * Basis(Vector3.RIGHT, [-2.55, -1.55, -0.6][index])
		await shot(85, 8, "swing%d" % index)
	if OS.get_environment("AVATAR_SPIN") == "1":
		for i in 120:
			var swing := sin(TAU * floori(i * 13.0 / 30) / 13)
			parts.ArmL.rotation.x = swing * .55
			parts.ArmR.rotation.x = -swing * .55
			parts.LegL.rotation.x = -swing * .58
			parts.LegR.rotation.x = swing * .58
			model.position.y = .036 * swing * swing
			await shot(i*3, 10, "spin%03d" % i)
	print("Avatar study passed")
	quit()

func shot(angle, elevation, file):
	model.rotation_degrees.y = angle
	var center := Vector3.UP
	camera.position = center + Vector3(0,0,6).rotated(Vector3.RIGHT,-deg_to_rad(elevation))
	camera.look_at(center)
	await process_frame
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(output.path_join(file+".png")) != OK:
		quit(1)
