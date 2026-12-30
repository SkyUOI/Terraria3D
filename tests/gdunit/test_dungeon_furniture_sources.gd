extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const EXPECTED_FURNITURE := [
	"BlueDungeonBookcase", "BlueDungeonBed", "BlueDungeonPiano", "BlueDungeonDresser",
	"BlueDungeonSofa", "BlueDungeonTable", "BlueDungeonWorkBench", "BlueDungeonChair",
	"PinkDungeonBookcase", "PinkDungeonBed", "PinkDungeonPiano", "PinkDungeonDresser",
	"PinkDungeonSofa", "PinkDungeonTable", "PinkDungeonWorkBench", "PinkDungeonChair",
	"GreenDungeonBookcase", "GreenDungeonBed", "GreenDungeonPiano", "GreenDungeonDresser",
	"GreenDungeonSofa", "GreenDungeonTable", "GreenDungeonWorkBench", "GreenDungeonChair",
	"ObsidianBookcase", "ObsidianBed", "ObsidianPiano", "ObsidianDresser",
	"ObsidianSofa", "ObsidianTable", "ObsidianWorkBench", "ObsidianChair",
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

func test_dungeon_and_ruined_house_furniture_sets_are_placed_and_mineable() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var found := {}
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			found[str(node.FurnitureId)] = node
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			var key := str(node.ChestKey)
			if EXPECTED_FURNITURE.has(key):
				found[key] = node
	for id in EXPECTED_FURNITURE:
		assert_bool(found.has(id)).override_failure_message(
			"Missing generated furniture " + str(id)).is_true()
		if not found.has(id):
			continue
		var item: Node = found[id]
		if str(id).ends_with("Dresser"):
			assert_bool(item.is_in_group("storage_chests")).override_failure_message(
				"%s should be a storage dresser" % str(id)).is_true()
		else:
			assert_bool(item.is_in_group("floor_models")).is_true()
			assert_bool(item.is_in_group("placed_furniture")).is_true()

	var chair: Node3D = found.get("BlueDungeonChair")
	assert_object(chair).override_failure_message("Missing BlueDungeonChair model").is_not_null()
	if chair != null:
		player.ClearMainInventory()
		var before := 0
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == "BlueDungeonChair":
				before += int(drop.Amount)
		# Vanilla floor furniture needs 100 damage: CopperPickaxe 35 x 3 hits.
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(chair.VoxelPos, "CopperPickaxe")).override_failure_message(
				"BlueDungeonChair should accumulate HitTile damage before breaking").is_true()
			assert_bool(not chair.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(chair.VoxelPos, "CopperPickaxe")).override_failure_message(
			"Mining BlueDungeonChair should succeed on the 3rd hit").is_true()
		await get_tree().process_frame
		var after := 0
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == "BlueDungeonChair":
				after += int(drop.Amount)
		assert_int(after - before).override_failure_message(
			"Mining BlueDungeonChair should drop its furniture item").is_equal(1)
	await Helper.dispose_world(self, world)
