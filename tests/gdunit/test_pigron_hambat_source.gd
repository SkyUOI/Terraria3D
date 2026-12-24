extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-PIGRON-HAMBAT-SOURCE:
# - Pigron variants (Corruption 170 / Hallow 171 / Crimson 180) exist in the
#   hardmode cavern spawn pools for their biomes with 14-frame vanilla sprites.
# - Drops: PigronMinecart 1/100, KitePigron 1/25 only while windy, HamBat 1/25.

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
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _count_dropped(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _spawn_and_kill(world: Node, type_id: String, pos: Vector3, roll: float) -> bool:
	await _clear_group("enemy")
	await _clear_group("dropped_item")
	world.SpawnManager.SpawnMinion(type_id, pos)
	await get_tree().process_frame
	var enemy := _find_enemy(type_id)
	if enemy == null:
		return false
	enemy.set_physics_process(false)
	enemy.set_process(false)
	enemy.set_process_unhandled_input(false)
	enemy.global_position = pos
	if enemy.Loot == null:
		return false
	enemy.Loot.RollOverrideForTest = roll
	enemy.Health.Kill()
	await get_tree().process_frame
	await get_tree().physics_frame
	return true

func test_pigron_spawn_pools_sprites_and_hambat_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var pos: Vector3 = player.global_position + Vector3(5.0, 1.0, 5.0)

	# Natural hardmode cavern spawn pools carry the matching biome variant; normal pools do not.
	for pair in [
		["Corruption", "PigronCorruption"], ["Hallow", "PigronHallow"], ["Crimson", "PigronCrimson"],
	]:
		var biome := str(pair[0])
		var type_id := str(pair[1])
		for night in [false, true]:
			var hard_ids: Array = Array(world.SpawnManager.GetSpawnPoolEntityIdsForMode(
				biome, night, 2, true))
			assert_bool(type_id in hard_ids).override_failure_message(
				"%s hardmode cavern pool (night=%s) must include %s" % [biome, str(night), type_id]).is_true()
			var normal_ids: Array = Array(world.SpawnManager.GetSpawnPoolEntityIdsForMode(
				biome, night, 2, false))
			assert_bool(type_id in normal_ids).override_failure_message(
				"%s normal cavern pool must not include %s" % [biome, type_id]).is_false()

	# Sprites and 14-frame sheets.
	for pair in [
		["PigronCorruption", "NPC_170"], ["PigronHallow", "NPC_171"], ["PigronCrimson", "NPC_180"],
	]:
		var type_id := str(pair[0])
		var sheet := str(pair[1])
		await _clear_group("enemy")
		world.SpawnManager.SpawnMinion(type_id, pos)
		await get_tree().process_frame
		var enemy := _find_enemy(type_id)
		assert_object(enemy).override_failure_message("Missing spawned " + type_id).is_not_null()
		if enemy != null:
			var sprite = enemy.get_node_or_null("Hd2dSprite")
			assert_object(sprite).override_failure_message(type_id + " missing Hd2dSprite").is_not_null()
			if sprite != null:
				assert_str(str(sprite.SpriteName)).override_failure_message(type_id + " sprite").is_equal(sheet)
				assert_int(int(sprite.TotalFrames)).override_failure_message(type_id + " frames").is_equal(14)
			assert_object(enemy.BodyMesh).override_failure_message(type_id + " missing BodyMesh").is_not_null()

	# Calm weather, roll 0.03: HamBat (1/25) drops, KitePigron (windy only) and
	# PigronMinecart (1/100) and rare 1/200 items do not.
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	assert_bool(await _spawn_and_kill(world, "PigronHallow", pos, 0.03)).override_failure_message(
		"PigronHallow spawn/kill failed").is_true()
	assert_int(_count_dropped("HamBat")).override_failure_message(
		"Calm-weather roll 0.03 must drop one HamBat").is_equal(1)
	assert_int(_count_dropped("KitePigron")).override_failure_message(
		"KitePigron must not drop on calm day").is_equal(0)
	assert_int(_count_dropped("PigronMinecart")).override_failure_message(
		"PigronMinecart 1/100 must not drop at roll 0.03").is_equal(0)
	assert_int(_count_dropped("Crystallize")).override_failure_message(
		"Crystallize 1/200 must not drop at roll 0.03").is_equal(0)

	# Windy day, roll 0.03: KitePigron (1/25) drops alongside HamBat.
	world.WorldEvents.SetWindForTest(0.5, 0.5)
	assert_bool(bool(world.WorldEvents.IsWindyDay)).override_failure_message(
		"SetWindForTest(0.5,0.5) at 10:00 should be a windy day").is_true()
	await _spawn_and_kill(world, "PigronCorruption", pos, 0.03)
	assert_int(_count_dropped("HamBat")).override_failure_message(
		"Windy roll 0.03 must still drop HamBat").is_equal(1)
	assert_int(_count_dropped("KitePigron")).override_failure_message(
		"Windy roll 0.03 must drop KitePigron").is_equal(1)
	assert_int(_count_dropped("PigronMinecart")).is_equal(0)

	# Roll 0: all four eligible drops.
	world.WorldEvents.SetWindForTest(0.5, 0.5)
	await _spawn_and_kill(world, "PigronCrimson", pos, 0.0)
	assert_int(_count_dropped("HamBat")).is_equal(1)
	assert_int(_count_dropped("KitePigron")).is_equal(1)
	assert_int(_count_dropped("PigronMinecart")).override_failure_message(
		"PigronMinecart must drop at roll 0").is_equal(1)
	assert_int(_count_dropped("EaterOfLife")).override_failure_message(
		"Crimson Pigron must drop Eater of Life at roll 0").is_equal(1)

	# HamBat is a real dropped item that enters the player's inventory.
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	await _spawn_and_kill(world, "PigronHallow", pos, 0.03)
	var ham := get_tree().get_nodes_in_group("dropped_item").back() as Node3D
	assert_object(ham).override_failure_message("Missing dropped HamBat entity").is_not_null()
	if ham != null:
		player.ClearMainInventory()
		ham.set("PickupDelay", 0.0)
		player.global_position = ham.global_position + Vector3(0, 0.5, 0)
		for _i in range(30):
			await get_tree().physics_frame
			if player.CountInventoryItem("HamBat") > 0:
				break
		assert_int(player.CountInventoryItem("HamBat")).override_failure_message(
			"HamBat drop should be pickup-able").is_equal(1)

	await _clear_group("dropped_item")
	await _clear_group("enemy")
	await Helper.dispose_world(self, world)
