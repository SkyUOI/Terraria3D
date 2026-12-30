extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ENEMY_SLIMES := [
	"MotherSlime",
	"LavaSlime",
	"DungeonSlime",
	"CorruptSlime",
	"Slimer",
	"IlluminantSlime",
	"ToxicSludge",
	"IceSlime",
	"Crimslime",
	"SpikedIceSlime",
	"SpikedJungleSlime",
	"UmbrellaSlime",
	"RainbowSlime",
	"SlimeMasked",
	"HoppinJack",
	"SlimeRibbonWhite",
	"SlimeRibbonYellow",
	"SlimeRibbonGreen",
	"SlimeRibbonRed",
	"SlimeSpiked",
	"SandSlime",
	"QueenSlimeMinionBlue",
	"QueenSlimeMinionPink",
	"QueenSlimeMinionPurple",
	"GoldenSlime",
	"ShimmerSlime",
	"BoundTownSlimePurple",
]

const TOWN_SLIMES := [
	"TownSlimeBlue",
	"TownSlimeGreen",
	"TownSlimeOld",
	"TownSlimePurple",
	"TownSlimeRainbow",
	"TownSlimeRed",
	"TownSlimeYellow",
	"TownSlimeCopper",
]

func _collect_meshes(node: Node) -> Array:
	var out := []
	if node is MeshInstance3D and node.mesh != null:
		out.append(node)
	for c in node.get_children():
		out.append_array(_collect_meshes(c))
	return out

func _measure_aabb(node: Node3D) -> AABB:
	var first := true
	var box := AABB()
	for mi in _collect_meshes(node):
		var a: AABB = mi.mesh.get_aabb()
		var pos: Vector3 = mi.position
		for i in 8:
			var pt: Vector3 = pos + a.get_endpoint(i)
			if first:
				box = AABB(pt, Vector3.ZERO)
				first = false
			else:
				box = box.expand(pt)
	return box

func _has_translucent_vertex_gel(node: Node) -> bool:
	for mi in _collect_meshes(node):
		for s in mi.mesh.get_surface_count():
			var mat = mi.mesh.surface_get_material(s)
			if mat is BaseMaterial3D and mat.vertex_color_use_as_albedo and mat.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
				return true
	return false

func test_unified_slime_assets_share_voxel_pipeline_and_proportions() -> void:
	# 1. Base NPC_1 slime.glb & King Slime king_slime.glb
	var base_ps: PackedScene = load("res://resources/model/slime.glb")
	assert_object(base_ps).is_not_null()
	var base_inst: Node3D = base_ps.instantiate()
	assert_bool(_has_translucent_vertex_gel(base_inst)).override_failure_message("slime.glb must use translucent vertex-colored gel").is_true()
	var base_bb := _measure_aabb(base_inst)
	assert_float(absf(base_bb.position.y - (-0.4))).is_less(0.02)
	base_inst.free()

	var ks_ps: PackedScene = load("res://resources/model/king_slime.glb")
	assert_object(ks_ps).is_not_null()
	var ks_inst: Node3D = ks_ps.instantiate()
	assert_bool(_has_translucent_vertex_gel(ks_inst)).override_failure_message("king_slime.glb must use translucent vertex-colored gel").is_true()
	assert_object(ks_inst.find_child("InnerNinja", true, false)).is_not_null()
	assert_object(ks_inst.find_child("KingCrown", true, false)).is_not_null()
	var ks_bb := _measure_aabb(ks_inst)
	assert_float(absf(ks_bb.position.y - (-1.3))).is_less(0.02)
	ks_inst.free()

	# 2. Queen Slime matches King Slime dome scale & floor alignment with CrystalCore + QueenCrown
	var qs_ps: PackedScene = load("res://src/entities/bosses/models/QueenSlime.scn")
	assert_object(qs_ps).is_not_null()
	var qs_inst: Node3D = qs_ps.instantiate()
	assert_bool(_has_translucent_vertex_gel(qs_inst)).override_failure_message("QueenSlime must use translucent vertex-colored gel").is_true()
	assert_object(qs_inst.find_child("CrystalCore", true, false)).is_not_null()
	assert_object(qs_inst.find_child("QueenCrown", true, false)).is_not_null()
	var qs_bb := _measure_aabb(qs_inst)
	assert_float(absf(qs_bb.position.y - (-1.3))).is_less(0.02)
	assert_float(absf(qs_bb.size.x - ks_bb.size.x)).is_less(0.15)
	qs_inst.free()

	# 3. All 27 Enemy Slimes
	var ice_width := 0.0
	for name in ENEMY_SLIMES:
		var path := "res://src/entities/enemies/models/%s.scn" % name
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing " + path).is_true()
		var ps: PackedScene = load(path)
		var inst: Node3D = ps.instantiate()
		if name != "HoppinJack":
			assert_bool(_has_translucent_vertex_gel(inst)).override_failure_message(name + " missing translucent gel").is_true()
		if name == "DungeonSlime":
			assert_object(inst.find_child("GoldenKey", true, false)).is_not_null()
		elif name == "UmbrellaSlime":
			assert_object(inst.find_child("UmbrellaShaft", true, false)).is_not_null()
			assert_object(inst.find_child("UmbrellaCanopy", true, false)).is_not_null()
		elif name.begins_with("SlimeRibbon"):
			assert_object(inst.find_child("GelBody", true, false)).override_failure_message(name + " missing GelBody").is_not_null()
			assert_object(inst.find_child("Ribbon", true, false)).override_failure_message(name + " missing Ribbon").is_not_null()
		elif name in ["Slimer", "QueenSlimeMinionPurple"]:
			assert_object(inst.get_node_or_null("WingL")).is_not_null()
			assert_object(inst.get_node_or_null("WingR")).is_not_null()
		if name == "IceSlime":
			ice_width = _measure_aabb(inst).size.x
		inst.free()

	assert_float(absf(ice_width - base_bb.size.x)).override_failure_message(
		"IceSlime width (%.3f) should match BaseSlime width (%.3f)" % [ice_width, base_bb.size.x]
	).is_less(0.05)

	# 4. All 8 Town Slimes share exact wild-slime scale
	for name in TOWN_SLIMES:
		var path := "res://src/entities/npcs/models/%s.scn" % name
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing " + path).is_true()
		var ps: PackedScene = load(path)
		var inst: Node3D = ps.instantiate()
		assert_bool(_has_translucent_vertex_gel(inst)).override_failure_message(name + " missing translucent gel").is_true()
		if name == "TownSlimeBlue":
			var town_w := _measure_aabb(inst).size.x
			assert_float(absf(town_w - base_bb.size.x)).override_failure_message(
				"TownSlimeBlue width (%.3f) should match wild BaseSlime width (%.3f)" % [town_w, base_bb.size.x]
			).is_less(0.05)
		inst.free()

	# 5. Critter BunnySlimed
	var bunny_ps: PackedScene = load("res://src/entities/critters/models/BunnySlimed.scn")
	assert_object(bunny_ps).is_not_null()
	var bunny_inst: Node3D = bunny_ps.instantiate()
	assert_bool(_has_translucent_vertex_gel(bunny_inst)).is_true()
	bunny_inst.free()

func test_runtime_slime_tinting_and_rainbow_disco_cycling() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.SpawnManager.SpawnTimer.stop()

	var pos: Vector3 = player.global_position + Vector3(2.0, 0.5, -2.5)
	for sid in ["GreenSlime", "BlueSlime", "Pinky", "RainbowSlime"]:
		world.SpawnManager.SpawnMinion(sid, pos)
	await get_tree().process_frame
	await get_tree().physics_frame

	var found := {}
	for e in get_tree().get_nodes_in_group("enemy"):
		if not is_instance_valid(e) or e.is_queued_for_deletion():
			continue
		var tid := str(e.TypeId)
		if tid in ["GreenSlime", "BlueSlime", "Pinky"]:
			found[tid] = true
			var rogue_hd = e.get_node_or_null("Hd2dSprite")
			assert_object(rogue_hd).override_failure_message(tid + " must not spawn a rogue 2D Guide billboard").is_null()
			var body = e.BodyMesh
			assert_object(body).override_failure_message(tid + " missing BodyMesh").is_not_null()
			assert_bool(body.material_override is StandardMaterial3D).is_true()
			var mat := body.material_override as StandardMaterial3D
			assert_bool(mat.vertex_color_use_as_albedo).override_failure_message(tid + " must preserve vertex shading").is_true()
			if tid == "Pinky":
				var sm = e.get_node_or_null("SlimeModel")
				assert_object(sm).is_not_null()
				assert_float(absf(float(sm.scale.x) - 0.6)).is_less(0.01)
		elif tid == "RainbowSlime":
			found[tid] = true
			var m3d = e.get_node_or_null("Enemy3dModel")
			assert_object(m3d).is_not_null()
			assert_object(e.BodyMesh).is_not_null()
			assert_bool(e.BodyMesh.material_override is StandardMaterial3D).is_true()
			var rmat := e.BodyMesh.material_override as StandardMaterial3D
			assert_bool(rmat.vertex_color_use_as_albedo).is_true()
			var c0: Color = rmat.albedo_color
			await get_tree().create_timer(0.18).timeout
			await get_tree().process_frame
			var c1: Color = rmat.albedo_color
			assert_bool(c0.is_equal_approx(c1)).override_failure_message("RainbowSlime 3D gel should cycle color over time").is_false()

	for req in ["GreenSlime", "BlueSlime", "Pinky", "RainbowSlime"]:
		assert_bool(found.has(req)).override_failure_message("Did not spawn " + req).is_true()

	await Helper.dispose_world(self, world)
