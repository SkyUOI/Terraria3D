# First bake with blender -b --python-exit-code 1 -P scripts/sculpt_town.py.
# TOWN_TURN=1 adds 144 frames. Only this isolated showcase loads the GLBs.
extends "res://tests/avatar_study.gd"

const TOWN := "res://.godot/town-study/"
const CAST := ["Player","Guide","Merchant","Nurse"]
var actors: Array[Node3D] = []
var studio: SubViewport

func run():
	if output.is_empty():
		output = ProjectSettings.globalize_path(TOWN)
	studio = SubViewport.new()
	studio.size = root.size
	studio.transparent_bg = true
	studio.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(studio)
	for index in CAST.size():
		if not load_actor(index):
			quit(1)
			return
	camera = Camera3D.new()
	studio.add_child(camera)
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 7.25 * root.size.y / float(root.size.x)
	var env := Environment.new()
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color("f2f7ff")
	env.ambient_light_energy = .68
	camera.environment = env
	var sun := DirectionalLight3D.new()
	studio.add_child(sun)
	sun.rotation_degrees = Vector3(-52, -32, 0)
	sun.light_color = Color("fff1db")
	sun.light_energy = .84
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 16
	make_floor()
	backdrop()
	await render_pose([16, -12, 18, -18], 6, "party")
	for yaw in [0,45,90,135,180,225,270,315]:
		await render_pose([yaw,yaw,yaw,yaw], 0 if yaw%90==0 else 10, str(yaw))
	if OS.get_environment("TOWN_TURN")=="1":
		for i in 144:
			var a := 2.5*i
			await render_pose([a,a,a,a], 6*sin(TAU*i/72.0)**2,"turn%03d"%i)
	print("Town study passed")
	quit()

func load_actor(index: int) -> bool:
	var doc := GLTFDocument.new()
	var state := GLTFState.new()
	if doc.append_from_file(TOWN+CAST[index]+".glb",state)!=OK:
		return false
	var actor := doc.generate_scene(state) as Node3D
	studio.add_child(actor)
	actor.position.x = (index-1.5)*1.75
	var nodes := {}
	var bounds := AABB()
	for node in actor.get_children():
		nodes[node.name] = node
		var box: AABB = node.transform * node.get_aabb()
		bounds = box if nodes.size()==1 else bounds.merge(box)
	if not nodes.has_all(["ArmL","ArmR","LegL","LegR","Tunic","Face","Hair"]):
		push_error(str(nodes.keys()))
		return false
	if index==0:
		var data = JSON.parse_string(FileAccess.get_file_as_string(TOWN+"detail4.json"))
		for px in data:
			if px[0]==3 and px[1]==11:
				apply_profile_ink(nodes.Face,Color(px[2],px[3],px[4]).linear_to_srgb())
	if index==2 and not nodes.has_all(["Beard","Hat","Coattails"]):
		return false
	if index==3 and not nodes.has_all(["Cap","Ponytail"]):
		return false
	print(CAST[index], " bounds ",bounds)
	if absf(bounds.position.y)>.001 or absf(bounds.size.y-(24 if index==0 else 23)*.082)>.001:
		push_error("Scale or foot alignment error")
		return false
	for pair_name in ["Arm","Leg"]:
		if not check_mirror(nodes[pair_name+"L"],nodes[pair_name+"R"]):
			return false
	actors.append(actor)
	return true

func make_floor():
	var pieces: Array[Transform3D] = []
	var paint: Array[Color] = []
	var rng := RandomNumberGenerator.new()
	rng.seed = 420
	var greens := ["559633","679d35","438130","75ab39","638e32"]
	var soil := ["744532","61382c","523530","87513c","633b32","59332d"]
	for i in range(-32,33):
		for j in range(-7,8):
			var p := Vector3(i*.13,-.07,j*.13)
			pieces.append(Transform3D(Basis.from_scale(Vector3(.13,.14,.13)),p))
			paint.append(Color(greens[rng.randi_range(0,4)]))
			if j==7:
				for k in range(1,26):
					var tone: String = soil[rng.randi_range(0,5)]
					if k==1:
						tone = "315924" if rng.randf()>.23 else "40732a"
					if k==2 and rng.randf()<.3:
						tone = "304824"
					pieces.append(Transform3D(Basis.from_scale(Vector3(.13,.14,.13)),p-Vector3.UP*.14*k))
					paint.append(Color(tone).darkened(minf(.8,.08*k)))
			if j == -5 or (j == 5 and absf(wrapf(i*.13,-.875,.875))<.16):
				if rng.randf()<.48:
					var h := rng.randf_range(.045,.14)
					pieces.append(Transform3D(Basis.from_scale(Vector3(.044,h,.044)),Vector3(p.x,h*.5,p.z)))
					paint.append(Color("9ac840"))
	var field := MultiMeshInstance3D.new()
	field.multimesh = MultiMesh.new()
	field.multimesh.mesh = BoxMesh.new()
	field.multimesh.transform_format = MultiMesh.TRANSFORM_3D
	field.multimesh.use_colors = true
	field.multimesh.instance_count = pieces.size()
	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.vertex_color_is_srgb = true
	field.material_override = mat
	for i in pieces.size():
		field.multimesh.set_instance_transform(i,pieces[i])
		field.multimesh.set_instance_color(i,paint[i])
	studio.add_child(field)

func backdrop():
	var display := TextureRect.new()
	display.texture = studio.get_texture()
	display.size = root.size
	var mat := ShaderMaterial.new()
	mat.shader = Shader.new()
	mat.shader.code = """
shader_type canvas_item;
float pine(vec2 p,float scale,float row){
	float x=p.x*scale;
	float n=fract(sin(floor(x)*17.57+row)*4157.0);
	float h=(p.y-row+n*.054)*scale;
	float w=abs(fract(x)-.5);
	return step(0.,h)*step(w,min(.5,h*.28-.07*fract(h*2.2)));
}
void fragment(){
	vec2 p = floor(UV*vec2(360.,200.))/vec2(360.,200.);
	vec3 bg=mix(vec3(.12,.255,.43),vec3(.57,.81,.86),smoothstep(.02,.69,p.y));
	float ridge=.51+.035*sin(21.*p.x)+.022*cos(37.*p.x)+.012*cos(48.*p.x);
	bg=mix(bg,vec3(.39,.63,.73),step(ridge,p.y));
	bg=mix(bg,vec3(.27,.49,.61),pine(p,45.,.61));
	bg=mix(bg,vec3(.16,.365,.46),pine(p,26.,.67));
	vec4 c=texture(TEXTURE,UV);
	float edge=0.;
	for(int i=0;i<8;i++){
		float a=float(i)*.785398;
		edge=max(edge,texture(TEXTURE,UV+vec2(cos(a),sin(a))*.0023*vec2(1.,TEXTURE_PIXEL_SIZE.y/TEXTURE_PIXEL_SIZE.x)).a);
	}
	COLOR=vec4(mix(mix(bg,vec3(.064,.05,.095),edge),c.rgb,c.a),1.);
}"""
	display.material = mat
	root.add_child(display)

func render_pose(angles: Array, elevation: float, file: String):
	var center := Vector3.UP * .97
	camera.position = center + Vector3(0,0,8).rotated(Vector3.RIGHT,-deg_to_rad(elevation))
	camera.look_at(center)
	for i in actors.size():
		actors[i].rotation_degrees.y = angles[i]
	await process_frame
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(output.path_join(file+".png"))!=OK:
		quit(1)
