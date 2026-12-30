extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-TREE-DROP-RULES runtime coverage:
# - per-trunk bonus wood roll (Next(35) <= axe || Next(3) == 0)
# - bottom-root 1/2 acorn drop for acorn-dropping tree types (not Jungle/Mushroom)
# - palm ground override: Sand->PalmWood, Ebonsand->Ebonwood, Crimsand->Shadewood,
#   Pearlsand->Pearlwood
# - SpecialSeedFeatures.ShouldDropExtraWood (TenthAnniversary+Drunk, not Remix/NotBees):
#   normal trunk x2, palm stack adds Next(2,5) then x3

func _configure_world(world: Node, player: CharacterBody3D) -> void:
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	await _configure_world(world, player)
	world.SetSpecialSeedFlagsForTest(false, false, false)
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	return [world, player]

func _spawn_seed_world() -> Array:
	var world_name := "TreeDropSeedTest"
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name)
	var state_path := ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % world_name)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var req := FileAccess.open(wld_path, FileAccess.WRITE)
	req.store_string(JSON.stringify({
		"WorldName": world_name,
		"Seed": 5162020,
		"WorldSize": "Small",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": true,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": false,
		"TenthAnniversaryWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	req.close()
	var world: Node = load("res://src/main.tscn").instantiate()
	world.WorldName = world_name
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	get_tree().root.add_child(world)
	get_tree().current_scene = world
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	await _configure_world(world, player)
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	return [world, player, world_name]

func _base(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _clear_volume(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _place_tree(world: Node, tool, base: Vector3i, trunk_id: String, ground_id: String, height: int = 1) -> void:
	tool.set_voxel(base + Vector3i(0, -2, 0), int(world.GetBlockModel("Stone")))
	tool.set_voxel(base + Vector3i.DOWN, int(world.GetBlockModel(ground_id)))
	for dy in range(height):
		tool.set_voxel(base + Vector3i(0, dy, 0), int(world.GetBlockModel(trunk_id)))
	tool.set_voxel(base + Vector3i(0, height, 0), int(world.GetBlockModel("Leaves")))

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _chop(player: CharacterBody3D, base: Vector3i, tool_id: String = "CopperAxe") -> bool:
	var hits := 13 if tool_id == "CopperAxe" else 4
	for _i in range(hits - 1):
		assert_bool(player.HitVoxelWithTool(base, tool_id)).is_false()
	return bool(player.HitVoxelWithTool(base, tool_id))

func _select_axe(player: CharacterBody3D) -> void:
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()

func test_tree_bonus_wood_acorn_and_palm_ground_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(-14, 18, 4)
	_clear_volume(tool, origin, 12, -4, 7, 4)
	_select_axe(player)
	player.TreeAcornRollForTest = 1

	# 1. Bonus wood: Next(35) <= axe (7) OR Next(3) == 0.
	await _clear_drops()
	_place_tree(world, tool, origin + Vector3i(0, 0, 0), "Trunk", "Grass")
	player.TreeBonusWoodRoll35ForTest = 7
	player.TreeBonusWoodRoll3ForTest = 1
	assert_bool(_chop(player, origin + Vector3i(0, 0, 0))).is_true()
	assert_int(_drop_total("Wood")).override_failure_message(
		"Next(35) <= axe power must add one bonus wood").is_equal(2)

	await _clear_drops()
	_place_tree(world, tool, origin + Vector3i(2, 0, 0), "Trunk", "Grass")
	player.TreeBonusWoodRoll35ForTest = 8
	player.TreeBonusWoodRoll3ForTest = 1
	assert_bool(_chop(player, origin + Vector3i(2, 0, 0))).is_true()
	assert_int(_drop_total("Wood")).override_failure_message(
		"Failed Next(35) and non-zero Next(3) give base wood only").is_equal(1)

	await _clear_drops()
	_place_tree(world, tool, origin + Vector3i(4, 0, 0), "Trunk", "Grass")
	player.TreeBonusWoodRoll35ForTest = 34
	player.TreeBonusWoodRoll3ForTest = 0
	assert_bool(_chop(player, origin + Vector3i(4, 0, 0))).is_true()
	assert_int(_drop_total("Wood")).override_failure_message(
		"Next(3)==0 fallback must add bonus wood").is_equal(2)

	# 2-high trunk rolls bonus per cell: both gain bonus -> 4 wood.
	await _clear_drops()
	_place_tree(world, tool, origin + Vector3i(6, 0, 0), "Trunk", "Grass", 2)
	player.TreeBonusWoodRoll35ForTest = 7
	player.TreeBonusWoodRoll3ForTest = 1
	assert_bool(_chop(player, origin + Vector3i(6, 0, 0))).is_true()
	assert_int(_drop_total("Wood")).override_failure_message(
		"Bonus wood is rolled per trunk cell").is_equal(4)

	# 2. Bottom-root 1/2 acorn drop for Forest; none when roll fails.
	await _clear_drops()
	_place_tree(world, tool, origin + Vector3i(8, 0, 0), "Trunk", "Grass")
	player.TreeBonusWoodRoll35ForTest = 34
	player.TreeBonusWoodRoll3ForTest = 1
	player.TreeAcornRollForTest = 0
	assert_bool(_chop(player, origin + Vector3i(8, 0, 0))).is_true()
	assert_int(_drop_total("Acorn")).override_failure_message(
		"Forest bottom root with Next(2)==0 drops Acorn").is_equal(1)
	assert_int(_drop_total("Wood")).is_equal(1)

	await _clear_drops()
	_place_tree(world, tool, origin + Vector3i(10, 0, 0), "Trunk", "Grass")
	player.TreeAcornRollForTest = 1
	assert_bool(_chop(player, origin + Vector3i(10, 0, 0))).is_true()
	assert_int(_drop_total("Acorn")).is_equal(0)

	# 3. Jungle tree (MahoganyTrunk) never drops an acorn even when the roll is 0.
	await _clear_drops()
	_place_tree(world, tool, origin + Vector3i(0, 0, 2), "MahoganyTrunk", "JungleGrass")
	player.TreeAcornRollForTest = 0
	assert_bool(_chop(player, origin + Vector3i(0, 0, 2))).is_true()
	assert_int(_drop_total("RichMahogany")).is_equal(1)
	assert_int(_drop_total("Acorn")).override_failure_message(
		"Jungle TreeTypeDropsAcorns=false").is_equal(0)

	# 4. Palm trunk wood depends on the ground block (case 323):
	#    Sand->PalmWood, Ebonsand->Ebonwood, Crimsand->Shadewood, Pearlsand->Pearlwood.
	#    Palm also skips the per-cell bonus wood roll.
	var palms := [
		["Sand", "PalmWood", -6],
		["EbonsandBlock", "Ebonwood", -4],
		["CrimsandBlock", "Shadewood", -2],
		["Pearlsand", "Pearlwood", 0],
	]
	player.TreeBonusWoodRoll35ForTest = 0
	player.TreeBonusWoodRoll3ForTest = 0
	player.TreeAcornRollForTest = 1
	for palm in palms:
		await _clear_drops()
		var cell := origin + Vector3i(int(palm[2]), 0, 2)
		_place_tree(world, tool, cell, "PalmTrunk", str(palm[0]))
		assert_bool(_chop(player, cell)).is_true()
		assert_int(_drop_total(str(palm[1]))).override_failure_message(
			"Palm on %s should drop %s" % [str(palm[0]), str(palm[1])]).is_equal(1)
		assert_int(_drop_total("PalmWood")).override_failure_message(
			"Palm bonus roll must not add extra wood on %s" % str(palm[0])).is_equal(1 if str(palm[1]) == "PalmWood" else 0)

	player.TreeBonusWoodRoll35ForTest = -1
	player.TreeBonusWoodRoll3ForTest = -1
	player.TreeAcornRollForTest = -1
	await Helper.dispose_world(self, world)

func test_extra_wood_seed_multiplier_and_palm_tenth_anniversary() -> void:
	var holder: Array = await _spawn_seed_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var world_name: String = holder[2]
	assert_bool(bool(world.DrunkWorldActiveForTest)).override_failure_message(
		"DrunkWorld metadata must activate WorldPlan.DrunkWorld").is_true()
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(-10, 18, 4)
	_clear_volume(tool, origin, 8, -4, 7, 4)
	_select_axe(player)
	player.TreeBonusWoodRoll35ForTest = 34
	player.TreeBonusWoodRoll3ForTest = 1
	player.TreeAcornRollForTest = 1

	# TenthAnniversary + Drunk (not Remix/NotBees): normal trunk with no bonus x2 = 2.
	await _clear_drops()
	_place_tree(world, tool, origin, "Trunk", "Grass")
	assert_bool(_chop(player, origin)).is_true()
	assert_int(_drop_total("Wood")).override_failure_message(
		"ShouldDropExtraWood doubles ordinary tree drop per cell").is_equal(2)

	# Palm: TenthAnniversary adds Next(2,5); forced roll 0 -> +2 => (1+2)*3 = 9.
	await _clear_drops()
	_place_tree(world, tool, origin + Vector3i(3, 0, 0), "PalmTrunk", "Sand")
	player.TreePalmTenthExtraRollForTest = 0
	assert_bool(_chop(player, origin + Vector3i(3, 0, 0))).is_true()
	assert_int(_drop_total("PalmWood")).override_failure_message(
		"Palm tenth-anniversary bonus + extra-wood x3 should total 9").is_equal(9)

	player.TreeBonusWoodRoll35ForTest = -1
	player.TreeBonusWoodRoll3ForTest = -1
	player.TreeAcornRollForTest = -1
	player.TreePalmTenthExtraRollForTest = -1
	await Helper.dispose_world(self, world)
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name)
	var state_path := ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % world_name)
	if FileAccess.file_exists(wld_path):
		DirAccess.remove_absolute(wld_path)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
