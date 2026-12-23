extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-DROPS-WEIRD-PAINTINGS-LIVINGTREE:
# - Crystallize 1/200 Classic / 1/150 Expert+ (ItemDropRule.NormalvsExpert) on Hallow/weird enemies.
# - Eater of Life 1/200 Classic / 1/150 Expert+ on Corruption/Crimson enemies.
# - The Sea of Silence 1/100 Meteor Head.
# - Dark Forebodings 1/150 Dark Caster.
# - Living Tree chest: 2/3 The Runic Pixie, 1/3 Acorn Slingshot, 1/12 each minecart.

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


func _count_dropped(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id and not node.is_queued_for_deletion():
			total += int(node.Amount)
	return total


func _find_enemy(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null


func _kill_spawn_at(world: Node, type_id: String, pos: Vector3, roll: float) -> bool:
	await _clear_group("enemy")
	await _clear_group("dropped_item")
	world.SpawnManager.SpawnMinion(type_id, pos)
	await get_tree().process_frame
	var enemy := _find_enemy(type_id)
	if enemy == null:
		return false
	enemy.set_physics_process(false)
	enemy.set_process(false)
	enemy.global_position = pos
	if enemy.Loot == null:
		return false
	enemy.Loot.RollOverrideForTest = roll
	enemy.Health.Kill()
	await get_tree().process_frame
	await get_tree().physics_frame
	return true


func test_weird_drops_and_normal_vs_expert_chance() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var pos: Vector3 = player.global_position + Vector3(5.0, 1.0, 5.0)
	world.SetWorldDifficulty("Classic")

	# Direct table drops at common/coin chance threshold 0 (always succeeds).
	for pair in [["MeteorHead", "TheSeaOfSilence"], ["DarkCaster", "PaintingDarkForebodings"],
			["ChaosElemental", "Crystallize"], ["Corruptor", "EaterOfLife"]]:
		await _clear_group("dropped_item")
		assert_bool(await _kill_spawn_at(world, str(pair[0]), pos, 0.0)).override_failure_message(
			"Failed to spawn/kill " + str(pair[0])).is_true()
		assert_int(_count_dropped(str(pair[1]))).override_failure_message(
			"%s must drop %s on forced roll 0" % [str(pair[0]), str(pair[1])]).is_equal(1)

	# NormalvsExpert(5488, 200, 150): roll 0.006 is above 1/200 (0.005) and below 1/150 (0.006667).
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "EnchantedSword", pos, 0.006)).is_true()
	assert_int(_count_dropped("Crystallize")).override_failure_message(
		"Classic EnchantedSword must not drop Crystallize at roll 0.006 (1/200 chance)").is_equal(0)
	world.SetWorldDifficulty("Expert")
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "EnchantedSword", pos, 0.006)).override_failure_message(
		"Failed to spawn Expert EnchantedSword").is_true()
	assert_int(_count_dropped("Crystallize")).override_failure_message(
		"Expert EnchantedSword must drop Crystallize at roll 0.006 (1/150 chance)").is_equal(1)
	world.SetWorldDifficulty("Classic")


func test_living_tree_chest_secondary_loot() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var chest: Node = null
	for node in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "LivingTree":
			chest = node
			break
	assert_object(chest).override_failure_message("Missing LivingTree chest").is_not_null()
	if chest == null:
		return
	var world_seed := int(world.WorldSeed)
	var acorn := bool(world.LivingTreeAcornSlingshotForTest(world_seed))
	var pixie := bool(world.LivingTreeRunicPixieForTest(world_seed))
	var cart := str(world.LivingTreeMinecartForTest(world_seed))
	assert_int(chest.CountItem("AcornSlingshot")).override_failure_message(
		"LivingTree AcornSlingshot count must match seeded 1/3 gate (%s)" % str(acorn)
	).is_equal(1 if acorn else 0)
	assert_int(chest.CountItem("TheRunicPixie")).override_failure_message(
		"LivingTree TheRunicPixie count must match seeded 2/3 gate (%s)" % str(pixie)
	).is_equal(1 if pixie else 0)
	assert_int(chest.CountItem("SunflowerMinecart")).override_failure_message(
		"LivingTree SunflowerMinecart count must match seeded 1/12 gate (%s)" % cart
	).is_equal(1 if cart == "SunflowerMinecart" else 0)
	assert_int(chest.CountItem("LadybugMinecart")).override_failure_message(
		"LivingTree LadybugMinecart count must match seeded 1/12 gate (%s)" % cart
	).is_equal(1 if cart == "LadybugMinecart" else 0)
	# Base Living Tree chest contents stay intact.
	assert_int(chest.CountItem("LivingWoodWand")).is_equal(1)
	assert_int(chest.CountItem("LeafWand")).is_equal(1)
	assert_int(chest.CountItem("Wood")).is_equal(40)
