extends SceneTree

# Regression: non-Solar lunar armor sets (Vortex/Nebula/Stardust) vanilla defense stats,
# equipment slot handling, set flags, third-person armor composite textures and recipes.

var scene: Node
var player: CharacterBody3D
var failed := false
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 30000:
		fail("Timed out waiting for player settle.")
	return false

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("LUNAR_ARMOR_FAIL: " + message)

func fail(reason: String) -> void:
	push_error("LUNAR_ARMOR_FAIL: " + reason)
	quit(1)

func equip_set(set_name: String, pieces: Array) -> bool:
	player.ClearMainInventory()
	var ok := true
	for piece in pieces:
		player.GiveItem(piece, 1)
		if not player.EquipSelectedArmor(piece):
			check(false, "Could not equip " + piece)
			ok = false
	check(player.CountInventoryItem(pieces[0]) == 0, set_name + " helmet remained in inventory after equip")
	player.RefreshAppearance()
	return ok

func run_checks() -> void:
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.global_position = player.global_position + Vector3(180, 0, 0)
	player.Health = 100000
	player.set_physics_process(false)

	# Item registry / repair integrity.
	for item_id in ["VortexHelmet", "VortexBreastplate", "VortexLeggings",
			"NebulaHelmet", "NebulaBreastplate", "NebulaLeggings",
			"StardustHelmet", "StardustBreastplate", "StardustLeggings"]:
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		check(player.CountInventoryItem(item_id) == 1, "Armor item not registered: " + item_id)

	var sets := [
		["Vortex", ["VortexHelmet", "VortexBreastplate", "VortexLeggings"], 62],
		["Nebula", ["NebulaHelmet", "NebulaBreastplate", "NebulaLeggings"], 46],
		["Stardust", ["StardustHelmet", "StardustBreastplate", "StardustLeggings"], 38],
	]
	player.SetThirdPersonView(true)
	var last_texture_id := 0
	for s in sets:
		var set_name: String = s[0]
		var pieces: Array = s[1]
		var expected_def: int = s[2]
		var equip_ok: bool = equip_set(set_name, pieces)
		check(equip_ok, set_name + " armor could not be equipped")
		check(player.EffectiveDefense == expected_def,
			"%s full set defense should be %d, got %d" % [set_name, expected_def, player.EffectiveDefense])
		check(player.HasArmorSet(set_name), set_name + " set flag was not detected")
		check(player.GetEquippedArmorId(0) == pieces[0], set_name + " helmet slot mismatch")
		check(player.GetEquippedArmorId(1) == pieces[1], set_name + " breastplate slot mismatch")
		check(player.GetEquippedArmorId(2) == pieces[2], set_name + " leggings slot mismatch")
		await process_frame
		var quad: MeshInstance3D = player.get_node_or_null("PlayerModel/PlayerHd2dQuad")
		check(quad != null, set_name + " did not build third-person armor composite")
		if quad != null:
			var mat := quad.material_override as StandardMaterial3D
			check(mat != null and mat.albedo_texture != null, set_name + " armor composite texture missing")
			if mat != null and mat.albedo_texture != null:
				var tex_id := int(mat.albedo_texture.get_instance_id())
				check(tex_id != last_texture_id, set_name + " armor composite texture did not change from previous set")
				last_texture_id = tex_id

	# Known vanilla recipe ingredient assertions for all 9 pieces.
	player.ClearMainInventory()
	var recipe_cases := [
		["VortexHelmet", "FragmentVortex", 10, 8], ["VortexBreastplate", "FragmentVortex", 20, 16], ["VortexLeggings", "FragmentVortex", 15, 12],
		["NebulaHelmet", "FragmentNebula", 10, 8], ["NebulaBreastplate", "FragmentNebula", 20, 16], ["NebulaLeggings", "FragmentNebula", 15, 12],
		["StardustHelmet", "FragmentStardust", 10, 8], ["StardustBreastplate", "FragmentStardust", 20, 16], ["StardustLeggings", "FragmentStardust", 15, 12],
	]
	for case in recipe_cases:
		player.ClearMainInventory()
		player.GiveItem(case[1], int(case[2]))
		player.GiveItem("LunarBar", int(case[3]))
		check(player.CraftItem(case[0]), "Recipe failed: " + str(case[0]))
		check(player.CountInventoryItem(case[0]) == 1, "Recipe output missing: " + str(case[0]))

	await finish()

func finish() -> void:
	if not failed:
		print("Non-Solar lunar armor sets, recipes, defense and appearance passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(1 if failed else 0)
