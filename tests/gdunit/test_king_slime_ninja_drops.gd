extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-NINJA-SET-KINGSLIME-DROPS:
# Vanilla ItemDropDatabase.RegisterBoss_KingSlime: Normal/Classic NotExpert drops
# OneFromOptions(1, NinjaHood 256, NinjaShirt 257, NinjaPants 258) = exactly one piece;
# Expert+ omits that direct drop and KingSlimeBossBag (3318) grants two distinct pieces.

const NINJA_PIECES := ["NinjaHood", "NinjaShirt", "NinjaPants"]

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

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _ninja_drops() -> Dictionary:
	var counts := {}
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		var id := str(node.ItemId)
		if id in NINJA_PIECES:
			counts[id] = int(counts.get(id, 0)) + int(node.Amount)
	return counts

func _count_drop_total(counts: Dictionary) -> int:
	var total := 0
	for id in counts:
		total += int(counts[id])
	return total

func _kill_king_slime(world: Node, player: CharacterBody3D) -> void:
	await _clear_group("dropped_item")
	var boss = world.SpawnManager.SpawnBossAt("KingSlime", player.global_position + Vector3(0.0, 4.0, -9.0))
	assert_object(boss).override_failure_message("Could not spawn KingSlime").is_not_null()
	if boss == null:
		return
	await get_tree().physics_frame
	await get_tree().physics_frame
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().physics_frame

func test_king_slime_classic_ninja_drop_and_expert_bag_pieces() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Classic NotExpert: exactly one of NinjaHood/NinjaShirt/NinjaPants per kill.
	for _i in range(3):
		await _kill_king_slime(world, player)
		var drops := _ninja_drops()
		assert_int(_count_drop_total(drops)).override_failure_message(
			"Classic KingSlime should drop exactly one Ninja piece, got %s" % str(drops)).is_equal(1)
		for id in drops:
			assert_bool(str(id) in NINJA_PIECES).is_true()
		await _clear_group("boss")

	# Expert: direct NotExpert one-of-three drop is excluded (treasure bag handles it).
	world.SetWorldDifficulty("Expert")
	await _kill_king_slime(world, player)
	var expert_drops := _ninja_drops()
	assert_int(_count_drop_total(expert_drops)).override_failure_message(
		"Expert KingSlime direct drops must omit Ninja pieces, got %s" % str(expert_drops)).is_equal(0)
	await _clear_group("boss")
	world.SetWorldDifficulty("Classic")

	# Vanilla OpenBossBag case 3318: two distinct Ninja pieces per bag.
	for _i in range(4):
		player.ClearMainInventory()
		player.GiveItem("KingSlimeBossBag", 1)
		assert_bool(player.SelectItemById("KingSlimeBossBag")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		var found := 0
		for id in NINJA_PIECES:
			var count := int(player.CountInventoryItem(str(id)))
			assert_bool(count <= 1).override_failure_message(
				"Bag granted duplicate %s x%d" % [id, count]).is_true()
			if count > 0:
				found += 1
		assert_int(found).override_failure_message(
			"KingSlimeBossBag should grant exactly two distinct Ninja pieces").is_equal(2)

	await Helper.dispose_world(self, world)
