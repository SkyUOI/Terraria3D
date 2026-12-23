extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-GLOBAL-DROPS-HALLOWEEN-MOTHRON:
# - ItemDropDatabase.RegisterGlobalRules: HalloweenWeapons -> BloodyMachete 1/2000,
#   OnFailedRoll -> BladedGlove 1/2000 (Main.halloween, weak enemy damage/defense).
# - ItemDropDatabase.RegisterEclipse: Mothron 477 -> The Eye of Cthulhu 1/3 after Plantera.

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


func _kill_spawn(world: Node, type_id: String, machete_roll: int, glove_roll: int) -> bool:
	await _clear_group("enemy")
	var pos: Vector3 = world.get_node("Player").global_position + Vector3(2.5, 0.5, 0.0)
	world.SpawnManager.SpawnMinion(type_id, pos)
	await get_tree().process_frame
	var enemy := _find_enemy(type_id)
	if enemy == null:
		return false
	enemy.set_physics_process(false)
	enemy.set_process(false)
	enemy.HalloweenMacheteRollOverride = machete_roll
	enemy.HalloweenGloveRollOverride = glove_roll
	enemy.Health.Kill()
	await get_tree().process_frame
	await get_tree().physics_frame
	return true


func test_halloween_global_weapon_drops_conditions_and_roll_chain() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	await _clear_group("dropped_item")
	await _clear_group("enemy")

	# Out of Halloween season: forced successful rolls must not drop.
	world.HalloweenSeasonOverrideForTest = 0
	assert_bool(await _kill_spawn(world, "GreenSlime", 0, 0)).is_true()
	assert_int(_count_dropped("BloodyMachete")).is_equal(0)
	assert_int(_count_dropped("BladedGlove")).is_equal(0)

	# Halloween on, weak slime, first roll succeeds: Machete only, Glove fallback not rolled.
	await _clear_group("dropped_item")
	world.HalloweenSeasonOverrideForTest = 1
	assert_bool(await _kill_spawn(world, "GreenSlime", 0, 0)).is_true()
	assert_int(_count_dropped("BloodyMachete")).override_failure_message(
		"BloodyMachete 1/2000 forced roll 0 should drop").is_equal(1)
	assert_int(_count_dropped("BladedGlove")).override_failure_message(
		"BladedGlove must not roll after Machete succeeds").is_equal(0)

	# Failed Machete roll 1, successful Glove roll 0.
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn(world, "GreenSlime", 1, 0)).is_true()
	assert_int(_count_dropped("BloodyMachete")).is_equal(0)
	assert_int(_count_dropped("BladedGlove")).override_failure_message(
		"BladedGlove 1/2000 OnFailedRoll should drop on second roll 0").is_equal(1)

	# Both rolls fail: no weapon.
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn(world, "GreenSlime", 1, 1)).is_true()
	assert_int(_count_dropped("BloodyMachete")).is_equal(0)
	assert_int(_count_dropped("BladedGlove")).is_equal(0)

	# Strong enemy filter: BlueArmoredBones base 65 damage / 34 defense fails both caps.
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn(world, "BlueArmoredBones", 0, 0)).is_true()
	assert_int(_count_dropped("BloodyMachete")).override_failure_message(
		"Enemy over damage/defense Halloween caps must not drop BloodyMachete").is_equal(0)
	assert_int(_count_dropped("BladedGlove")).is_equal(0)

	await Helper.dispose_world(self, world)


func _spawn_mothron(world: Node) -> Node:
	await _clear_group("enemy")
	var pos: Vector3 = world.get_node("Player").global_position + Vector3(4.0, 3.0, 0.0)
	world.SpawnManager.SpawnMinion("Mothron", pos)
	await get_tree().process_frame
	var mothron := _find_enemy("Mothron")
	if mothron != null:
		mothron.set_physics_process(false)
		mothron.set_process(false)
	return mothron


func test_mothron_the_eye_of_cthulhu_requires_plantera() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	world.WorldEvents.StartEclipse()
	await get_tree().process_frame

	# Before Plantera: Mothron still dies and drops its normal table, but never The Eye.
	var mothron = await _spawn_mothron(world)
	assert_object(mothron).is_not_null()
	if mothron != null:
		mothron.Health.Kill()
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_int(_count_dropped("TheEyeOfCthulhu")).override_failure_message(
		"Mothron must not drop The Eye of Cthulhu before Plantera").is_equal(0)

	# After Plantera: 1/3 drop; seeded loop makes the probabilistic roll deterministic.
	world.MarkBossDefeated("Plantera")
	assert_bool(world.IsBossDefeated("Plantera")).is_true()
	await _clear_group("dropped_item")
	seed(20261223)
	var acquired := false
	for _attempt in range(16):
		mothron = await _spawn_mothron(world)
		if mothron == null:
			break
		mothron.Health.Kill()
		await get_tree().process_frame
		await get_tree().physics_frame
		if _count_dropped("TheEyeOfCthulhu") > 0:
			acquired = true
			break
	assert_bool(acquired).override_failure_message(
		"Mothron never dropped The Eye of Cthulhu in 16 seeded Plantera-defeated kills (1/3)").is_true()
	assert_int(_count_dropped("TheEyeOfCthulhu")).is_equal(1)
	await Helper.dispose_world(self, world)
