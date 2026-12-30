extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-BANNER-WORLD-SOURCES:
# All 23 remaining decorative banner items hang in world structures on valid supports
# with three clear cells below, and mining one with a pickaxe recovers its item.

const EXPECTED_BANNERS := [
	"AnkhBanner", "SnakeBanner", "OmegaBanner", "WorldBanner", "SunBanner", "GravityBanner",
	"MarchingBonesBanner", "NecromanticSign", "RustedCompanyStandard", "RaggedBrotherhoodSigil",
	"MoltenLegionFlag", "DiabolicSigil", "HellboundBanner", "HellHammerBanner", "HelltowerBanner",
	"LostHopesofManBanner", "ObsidianWatcherBanner", "LavaEruptsBanner", "BlueCultistFighterBanner",
	"WhiteCultistCasterBanner", "WhiteCultistFighterBanner", "SeveredHandBanner", "PoisonousSporeBanner",
]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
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
	return [world, player]

func _generator_cell(world: Node, origin: Vector3i, local: Vector3i) -> int:
	var buf := VoxelBuffer.new()
	buf.create(3, 5, 3)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return int(buf.get_voxel(local.x, local.y, local.z, 0))

func test_banner_world_sites_hang_on_supports_and_are_mineable() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	var found := {}
	for node in get_tree().get_nodes_in_group("hanging_banners"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			var id := str(node.FurnitureId)
			if EXPECTED_BANNERS.has(id):
				found[id] = node
	for id in EXPECTED_BANNERS:
		assert_bool(found.has(id)).override_failure_message(
			"Missing generated banner " + str(id)).is_true()
		if not found.has(id):
			continue
		var banner: Node3D = found[id]
		var pos: Vector3i = banner.VoxelPos
		var origin := pos + Vector3i(-1, -2, -1)
		assert_int(_generator_cell(world, origin, Vector3i(1, 2, 1))).override_failure_message(
			"%s top cell must be air at %s" % [str(id), str(pos)]).is_equal(0)
		assert_int(_generator_cell(world, origin, Vector3i(1, 1, 1))).override_failure_message(
			"%s middle cell must be air at %s" % [str(id), str(pos)]).is_equal(0)
		assert_int(_generator_cell(world, origin, Vector3i(1, 0, 1))).override_failure_message(
			"%s bottom cell must be air at %s" % [str(id), str(pos)]).is_equal(0)
		var support_model := _generator_cell(world, origin, Vector3i(1, 3, 1))
		assert_int(support_model).override_failure_message(
			"%s needs a support block above %s" % [str(id), str(pos)]).is_greater(0)
		var support_id := str(progress.GetBlockIdForModel(support_model))
		var gap: float = 0.75 if support_id.ends_with("Platform") else 0.0
		var expected: Vector3 = world.Terrain.to_global(Vector3(pos) + Vector3(0.5, 1.0 + gap, 0.5))
		assert_bool(banner.global_position.is_equal_approx(expected)).override_failure_message(
			"%s attachment %s != %s" % [str(id), str(banner.global_position), str(expected)]).is_true()

	var hell_banner: Node3D = found.get("HellboundBanner")
	assert_object(hell_banner).override_failure_message("Missing HellboundBanner").is_not_null()
	if hell_banner != null:
		player.ClearMainInventory()
		var before := 0
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == "HellboundBanner":
				before += int(drop.Amount)
		# Vanilla banner tile 91 needs 100 damage: CopperPickaxe 35 x 3 hits.
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(hell_banner.VoxelPos, "CopperPickaxe")).override_failure_message(
				"HellboundBanner should accumulate HitTile damage before breaking").is_false()
			assert_bool(not hell_banner.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(hell_banner.VoxelPos, "CopperPickaxe")).override_failure_message(
			"Mining HellboundBanner should succeed on the 3rd hit").is_true()
		await get_tree().process_frame
		var after := 0
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == "HellboundBanner":
				after += int(drop.Amount)
		assert_int(after - before).override_failure_message(
			"Mining HellboundBanner should drop its item").is_equal(1)
		assert_bool(not is_instance_valid(hell_banner) or hell_banner.is_queued_for_deletion()).override_failure_message(
			"Mined banner should be removed").is_true()
	await Helper.dispose_world(self, world)
