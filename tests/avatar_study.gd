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
		variant = "detail4"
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
	var mirrored := variant.begins_with("detail4")
	var reference: Image
	if variant.begins_with("detail"):
		reference = Image.create(20, 28, false, Image.FORMAT_RGBA8)
		for px in JSON.parse_string(FileAccess.get_file_as_string(DIR+variant+".json")):
			reference.set_pixel(int(px[0])+10,int(px[1]),Color(px[2],px[3],px[4]).linear_to_srgb())
		if mirrored or variant.begins_with("detail3"):
			apply_profile_ink(parts.Face, reference.get_pixel(13, 11))
		var sprite := Sprite2D.new()
		sprite.texture = ImageTexture.create_from_image(reference)
		sprite.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		sprite.scale = Vector2.ONE * root.size.y * .082 / camera.size
		sprite.position = Vector2(root.size)*.5 + Vector2(-.5,1.0/.082-13)*sprite.scale
		model.visible = false
		root.add_child(sprite)
		await shot(90,0,"reference")
		sprite.queue_free()
		model.visible = true
	for angle in [0,45,90,135,180,225,270,315]:
		await shot(angle, 0 if angle % 90 == 0 else 12, str(angle))
		if angle == 0 and (mirrored or variant.begins_with("detail3")):
			if not check_front(viewport.get_texture().get_image()):
				quit(1)
				return
		if angle == 90 and reference != null:
			if not check_profile(reference, viewport.get_texture().get_image(), 12 if mirrored else 28):
				quit(1)
				return
	if mirrored:
		for limb in ["Arm", "Leg", "Tunic"]:
			var left = parts[limb + "L"] if limb != "Tunic" else parts.Tunic
			var right = parts[limb + "R"] if limb != "Tunic" else parts.Tunic
			if not check_mirror(left, right):
				quit(1)
				return
		await shot(0, 24, "above")
		# Hide the head only for joint inspection. It occludes both
		# shoulders from a steep camera angle.
		parts.Hair.visible = false
		parts.Face.visible = false
		await shot(0, 62, "shoulders")
		parts.Hair.visible = true
		parts.Face.visible = true
	if OS.get_environment("AVATAR_TURN") == "1":
		for i in 144:
			await shot(i * 2.5, 6 * sin(TAU * i / 72.0) ** 2, "turn%03d" % i)
	if reference != null and not mirrored:
		# The idle pose already has a stride. Recenter joints for movement.
		parts.ArmL.position.z += 3 * .082
		parts.ArmR.position.z -= 2 * .082
		parts.LegL.position.z += 1 * .082
		parts.LegR.position.z -= 1 * .082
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

# Sample the uncomposited 3D render, before the screen-space border.
# Compare coverage exactly. Allow for light and sRGB quantization on colors.
func check_profile(reference: Image, rendered: Image, rows: int) -> bool:
	var occupied := 0
	var error := 0.0
	for y in rows:
		for x in reference.get_width():
			var target := reference.get_pixel(x, y)
			var p := Vector2(x-10, 1.0/.082-26.5+y) * (.082 * root.size.y / camera.size)
			var pixel := Vector2i(Vector2(root.size)*.5 + p)
			var actual := rendered.get_pixelv(pixel)
			if (actual.a > .5) != (target.a > .5):
				push_error("Profile coverage changed at %s" % Vector2i(x,y))
				return false
			if target.a > .5:
				occupied += 1
				error = maxf(error, Vector3(target.r-actual.r, target.g-actual.g, target.b-actual.b).length())
	print("Profile cells matched: %d, max RGB distance %.4f" % [occupied,error])
	return occupied > 0 and error < .16

# Profile-only ink is baked as a mask in Blender. On an oblique view
# the same cheek surface lies inside the face, away from its outline.
func apply_profile_ink(face: MeshInstance3D, ink: Color):
	var skin := ShaderMaterial.new()
	skin.shader = Shader.new()
	skin.shader.code = """
shader_type spatial;
uniform vec4 ink : source_color;
void fragment() {
	float edge = UV.x * smoothstep(0.8, 0.98, dot(NORMAL, VIEW));
	ALBEDO = mix(COLOR.rgb, ink.rgb, edge);
	ROUGHNESS = 1.0;
}
"""
	skin.set_shader_parameter("ink", ink)
	face.material_override = skin

func front_sample(rendered: Image, x: int, y: int) -> Color:
	var p := Vector2(x, 1.0 / .082 - 26.5 + y) * (.082 * root.size.y / camera.size)
	return rendered.get_pixelv(Vector2i(Vector2(root.size) * .5 + p))

# The hairstyle is intentionally asymmetric. Below it the eyes, collar,
# buckle, cuffs and boots must align on the same centreline.
func check_front(rendered: Image) -> bool:
	for y in range(10,27):
		for x in range(1,8):
			var left := front_sample(rendered, -x, y)
			var right := front_sample(rendered, x, y)
			if absf(left.a-right.a) > .5:
				push_error("Front silhouette mismatch at %s" % Vector2i(x, y))
				return false
			if x <= 3 or y >= 12:
				var delta := Vector3(left.r-right.r, left.g-right.g, left.b-right.b)
				if delta.length() > .13:
					push_error("Front color mismatch at %s: %s" % [Vector2i(x, y), delta])
					return false
	for sign_x in [-1,1]:
		for y in [10,11]:
			var iris := front_sample(rendered, 2*sign_x, y)
			var white := front_sample(rendered, 3*sign_x, y)
			if minf(white.r, minf(white.g, white.b)) < .8 or iris.v > .6:
				push_error("Front eye displaced")
				return false
	print("Front alignment passed")
	return true

# Compare imported surface vertices in model space, not screen silhouettes.
# GLTF may reorder the vertices. Count each position/normal/color tuple.
func vertex_counts(part: MeshInstance3D, reflect: bool) -> Dictionary:
	var counts := {}
	var mirror := Vector3(-1, 1, 1) if reflect else Vector3.ONE
	for surface in part.mesh.get_surface_count():
		var arrays := part.mesh.surface_get_arrays(surface)
		var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
		var normals: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
		var colors: PackedColorArray = arrays[Mesh.ARRAY_COLOR]
		for i in vertices.size():
			var p := (part.transform * vertices[i]) * mirror
			var n := (part.transform.basis * normals[i]) * mirror
			# GLTF mesh import quantizes positions. A .0001-unit bin
			# is 1/820 of a cell and absorbs the measured .00001 drift.
			var key := [Vector3i((p * 10000).round()), Vector3i((n * 1000).round()), colors[i].to_rgba32()]
			counts[key] = counts.get(key, 0) + 1
	return counts

func check_mirror(left: MeshInstance3D, right: MeshInstance3D) -> bool:
	var reflected := Vector3(-1, 1, 1) * left.position
	var expected := vertex_counts(left, true)
	if not reflected.is_equal_approx(right.position) or expected.is_empty() or expected != vertex_counts(right, false):
		push_error("Mirror mismatch in %s / %s" % [left.name, right.name])
		return false
	print("%s / %s mirrored, including pivots and %d vertex keys" % [left.name, right.name, expected.size()])
	return true
