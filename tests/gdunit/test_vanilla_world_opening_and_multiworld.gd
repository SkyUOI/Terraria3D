extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for vanilla 1.4.6.2 normal world opening, secret-seed starter NPCs,
# seed-driven landmark variation, and multi-world save/reload isolation.

const TEST_WORLDS := ["Test", "VanillaOpenA", "VanillaOpenB"]

func _write_wld(
	world_name: String,
	seed_value: int,
	world_size: String = "Medium",
	evil: String = "Corruption",
	drunk: bool = false,
	get_good: bool = false,
	remix: bool = false,
	not_the_bees: bool = false,
	tenth_anniversary: bool = false,
) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": world_name,
		"Seed": seed_value,
		"WorldSize": world_size,
		"Difficulty": "Classic",
		"WorldEvil": evil,
		"DrunkWorld": drunk,
		"GetGoodWorld": get_good,
		"RemixWorld": remix,
		"NotTheBeesWorld": not_the_bees,
		"TenthAnniversaryWorld": tenth_anniversary,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _clear_world_state(world_name: String) -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % world_name)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)

func _cleanup_world(world_name: String) -> void:
	_clear_world_state(world_name)
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name)
	if FileAccess.file_exists(wld_path):
		DirAccess.remove_absolute(wld_path)

func _spawn_named_world(
	world_name: String,
	seed_value: int,
	clear_state: bool = true,
	world_size: String = "Medium",
	drunk: bool = false,
	get_good: bool = false,
	remix: bool = false,
	not_the_bees: bool = false,
	tenth_anniversary: bool = false,
) -> Array:
	if clear_state:
		_clear_world_state(world_name)
		_write_wld(world_name, seed_value, world_size, "Corruption", drunk, get_good, remix, not_the_bees, tenth_anniversary)
	var main_scene := load("res://src/main.tscn")
	var world: Node = main_scene.instantiate()
	world.WorldName = world_name
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	get_tree().root.add_child(world)
	# Starter Guide/OldMan spawn synchronously in Main._Ready; stop the natural
	# spawn timer immediately so slow player settling cannot add extras.
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle in %s" % world_name).is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _npc_types() -> Array[String]:
	var ids: Array[String] = []
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion():
			ids.append(str(npc.TypeId))
	ids.sort()
	return ids

func test_fresh_normal_world_has_vanilla_starter_npcs_and_no_dev_adventure_chest() -> void:
	var holder: Array = await _spawn_named_world("VanillaOpenA", 424242, true, "Medium")
	var world: Node = holder[0]
	var types := _npc_types()
	assert_array(types).override_failure_message(
		"Fresh normal world must spawn only Guide + OldMan, got %s" % str(types)
	).contains_exactly(["Guide", "OldMan"])

	var chests := {}
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node):
			chests[str(node.ChestKey)] = node
	assert_bool(chests.has("Adventure")).override_failure_message(
		"Fresh normal world must not spawn a dev-cheat Adventure chest").is_false()
	for key in ["Surface1", "Surface2", "Surface3"]:
		assert_bool(chests.has(key)).override_failure_message(
			"Fresh normal world must keep natural shallow chest " + key).is_true()

	var state_path := ProjectSettings.globalize_path("user://Worlds/VanillaOpenA/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).override_failure_message(
		"Fresh world entry must immediately persist initial world_state.json").is_true()

	await Helper.dispose_world(self, world)
	_cleanup_world("VanillaOpenA")

func test_secret_seed_starter_npcs_match_vanilla_1_4_5_8() -> void:
	# Drunk -> PartyGirl (+ OldMan)
	var drunk_h: Array = await _spawn_named_world("VanillaOpenA", 5162020, true, "Medium", true, false, false, false, false)
	var drunk_types := _npc_types()
	assert_array(drunk_types).override_failure_message(
		"Drunk world starter must be PartyGirl + OldMan, got %s" % str(drunk_types)
	).contains_exactly(["OldMan", "PartyGirl"])
	await Helper.dispose_world(self, drunk_h[0])

	# For the Worthy -> Demolitionist (+ OldMan)
	var ftw_h: Array = await _spawn_named_world("VanillaOpenA", 2026, true, "Medium", false, true, false, false, false)
	var ftw_types := _npc_types()
	assert_array(ftw_types).override_failure_message(
		"For the Worthy starter must be Demolitionist + OldMan, got %s" % str(ftw_types)
	).contains_exactly(["Demolitionist", "OldMan"])
	await Helper.dispose_world(self, ftw_h[0])

	# Not the Bees -> Merchant (+ OldMan)
	var bees_h: Array = await _spawn_named_world("VanillaOpenA", 2026, true, "Medium", false, false, false, true, false)
	var bees_types := _npc_types()
	assert_array(bees_types).override_failure_message(
		"Not the Bees starter must be Merchant + OldMan, got %s" % str(bees_types)
	).contains_exactly(["Merchant", "OldMan"])
	await Helper.dispose_world(self, bees_h[0])

	# Remix -> TaxCollector (+ OldMan)
	var remix_h: Array = await _spawn_named_world("VanillaOpenA", 2026, true, "Medium", false, false, true, false, false)
	var remix_types := _npc_types()
	assert_array(remix_types).override_failure_message(
		"Remix starter must be TaxCollector + OldMan, got %s" % str(remix_types)
	).contains_exactly(["OldMan", "TaxCollector"])
	await Helper.dispose_world(self, remix_h[0])

	# Celebrationmk10 (TenthAnniversary) -> Guide, Steampunker, Princess, PartyGirl, TownBunny (+ OldMan)
	var celeb_h: Array = await _spawn_named_world("VanillaOpenA", 5162021, true, "Medium", false, false, false, false, true)
	var celeb_types := _npc_types()
	for expected in ["Guide", "Steampunker", "Princess", "PartyGirl", "TownBunny", "OldMan"]:
		assert_bool(celeb_types.has(expected)).override_failure_message(
			"Celebrationmk10 missing starter %s, got %s" % [expected, str(celeb_types)]).is_true()
	await Helper.dispose_world(self, celeb_h[0])
	_cleanup_world("VanillaOpenA")

func test_distinct_seeds_vary_landmarks_and_isolate_multiworld_saves() -> void:
	# 1. Create World A (seed 10101): record layout, modify a voxel, house Merchant, save.
	var a_h: Array = await _spawn_named_world("VanillaOpenA", 10101, true, "Small")
	var world_a: Node = a_h[0]
	var progress_a = world_a.get_node("WorldProgress")
	var dungeon_a: Vector2i = progress_a.DungeonSite
	var temple_a: Vector2i = progress_a.TempleSite
	var sky_a: Vector2i = progress_a.SkyIslandSite
	var tree_a: Vector2i = progress_a.LivingTreeSite
	var spawn_y_a: int = int(progress_a.PlanSpawnBaseY)

	var edit_cell := Vector3i(4, int(progress_a.GetPlayableSurfaceHeightAt(4, 4)) + 3, 4)
	var brick_model := int(world_a.GetBlockModel("GrayBrick"))
	assert_int(brick_model).is_greater(0)
	var tool_a = world_a.Terrain.get_voxel_tool()
	tool_a.set_voxel(edit_cell, brick_model)
	world_a.RecordVoxelEditForTest(edit_cell, brick_model)

	var merchant := Helper.ensure_town_npc(get_tree(), "Merchant", world_a)
	assert_object(merchant).is_not_null()
	var saved_home: Vector3 = world_a.Terrain.to_global(Vector3(6.5, float(spawn_y_a) + 2.0, -4.5))
	merchant.HomePosition = saved_home
	merchant.global_position = saved_home
	merchant.HasMovedIn = true
	world_a.SaveAllState()
	await Helper.dispose_world(self, world_a)

	# 2. Create World B (different seed 98765): must differ in layout and stay completely isolated.
	var b_h: Array = await _spawn_named_world("VanillaOpenB", 98765, true, "Small")
	var world_b: Node = b_h[0]
	var progress_b = world_b.get_node("WorldProgress")
	var dungeon_b: Vector2i = progress_b.DungeonSite
	var temple_b: Vector2i = progress_b.TempleSite
	var sky_b: Vector2i = progress_b.SkyIslandSite
	var tree_b: Vector2i = progress_b.LivingTreeSite
	var any_landmark_changed: bool = (
		dungeon_a != dungeon_b or temple_a != temple_b or sky_a != sky_b or tree_a != tree_b
	)
	assert_bool(any_landmark_changed).override_failure_message(
		"Distinct seeds must vary world landmarks (A=%s/%s vs B=%s/%s)" % [
			str(dungeon_a), str(sky_a), str(dungeon_b), str(sky_b)]).is_true()

	var types_b := _npc_types()
	assert_array(types_b).override_failure_message(
		"Fresh World B must not inherit Merchant from World A, got %s" % str(types_b)
	).contains_exactly(["Guide", "OldMan"])
	assert_bool(bool(world_b.HasRecordedVoxelEditForTest(edit_cell))).override_failure_message(
		"World B must not inherit World A's recorded voxel edits").is_false()
	await Helper.dispose_world(self, world_b)

	# 3. Reload World A: both the voxel edit and housed Merchant must restore cleanly.
	var a2_h: Array = await _spawn_named_world("VanillaOpenA", 10101, false, "Small")
	var world_a2: Node = a2_h[0]
	var types_a2 := _npc_types()
	assert_bool(types_a2.has("Merchant")).override_failure_message(
		"Reloaded World A must respawn persisted Merchant, got %s" % str(types_a2)).is_true()
	var merchant2: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Merchant":
			merchant2 = npc
			break
	assert_object(merchant2).is_not_null()
	if merchant2 != null:
		assert_bool(bool(merchant2.HasMovedIn)).is_true()
		assert_bool(merchant2.HomePosition.distance_to(saved_home) < 0.25).override_failure_message(
			"Reloaded Merchant HomePosition %s != %s" % [str(merchant2.HomePosition), str(saved_home)]).is_true()
	assert_bool(bool(world_a2.HasRecordedVoxelEditForTest(edit_cell))).override_failure_message(
		"Reloaded World A must retain recorded voxel edit").is_true()
	await Helper.dispose_world(self, world_a2)

	for wn in ["VanillaOpenA", "VanillaOpenB"]:
		_cleanup_world(wn)
