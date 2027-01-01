extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-GLOBAL-DROPS-YOYOS:
# Vanilla ItemDropDatabase.RegisterYoyos global enemy drops:
# Cascade 1/400 (!hardmode, post-Skeletron, deep cavern), Amarok 1/300 (hardmode Snow),
# Yelets 1/200 (hardmode Jungle + any mech boss), HelFire 1/400 (hardmode deep non-Dungeon).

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


func _find_any_enemy() -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			return node
	return null


func _kill_spawn_at(world: Node, type_id: String, pos: Vector3, roll: int) -> bool:
	await _clear_group("enemy")
	world.SpawnManager.SpawnMinion(type_id, pos)
	await get_tree().process_frame
	var enemy := _find_enemy(type_id)
	if enemy == null:
		return false
	enemy.set_physics_process(false)
	enemy.set_process(false)
	enemy.global_position = pos
	enemy.YoyoDropRollOverride = roll
	enemy.Health.Kill()
	# The drop spawns synchronously at the victim; move the player out of pickup range
	# before awaiting frames so the surface Snow/Jungle kills are not auto-collected.
	if world.has_node("Player"):
		var player: Node3D = world.get_node("Player")
		player.global_position += Vector3.UP * 120.0
	await get_tree().process_frame
	await get_tree().physics_frame
	return true


func _surface_pos(world: Node, progress: Node, x: int, z: int, above: float = 2.5) -> Vector3:
	var surface: int = int(progress.GetSurfaceHeightAt(x, z))
	return world.Terrain.to_global(Vector3(x + 0.5, surface + above, z + 0.5))


func test_global_yoyo_drop_conditions_and_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	world.SetHardmodeForTest(false)

	# Cascade: pre-hardmode, deep cavern, Skeletron defeated required.
	var deep_pos: Vector3 = world.Terrain.to_global(Vector3(0.5, int(progress.GetSurfaceHeightAt(0, 0)) - 320.0, 0.5))
	assert_bool(await _kill_spawn_at(world, "GreenSlime", deep_pos, 0)).is_true()
	assert_int(_count_dropped("Cascade")).override_failure_message(
		"Cascade must not drop before Skeletron").is_equal(0)
	world.MarkBossDefeated("Skeletron")
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", deep_pos, 0)).is_true()
	assert_int(_count_dropped("Cascade")).override_failure_message(
		"Deep cavern post-Skeletron classic GreenSlime should drop Cascade on forced roll 0").is_equal(1)
	assert_int(_count_dropped("Amarok")).is_equal(0)
	assert_int(_count_dropped("Yelets")).is_equal(0)
	assert_int(_count_dropped("HelFire")).is_equal(0)

	# Forced failed roll must not drop.
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", deep_pos, 1)).is_true()
	assert_int(_count_dropped("Cascade")).is_equal(0)

	# Amarok: hardmode + player ZoneSnow at surface.
	world.SetHardmodeForTest(true)
	var snow_sector: Vector2i = progress.SnowSectorSite
	player.global_position = _surface_pos(world, progress, snow_sector.x, snow_sector.y, 3.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(player.GetPlayerBiome()).override_failure_message(
		"Snow test column should resolve Snow biome").is_equal("Snow")
	var snow_pos: Vector3 = _surface_pos(world, progress, snow_sector.x, snow_sector.y, 1.5)
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", snow_pos, 0)).is_true()
	assert_int(_count_dropped("Amarok")).override_failure_message(
		"Hardmode Snow GreenSlime should drop Amarok").is_equal(1)
	assert_int(_count_dropped("Cascade")).is_equal(0)
	assert_int(_count_dropped("Yelets")).is_equal(0)
	assert_int(_count_dropped("HelFire")).is_equal(0)

	# Yelets: hardmode + player ZoneJungle + any mechanical boss defeated.
	world.MarkBossDefeated("TheDestroyer")
	var jungle_sector: Vector2i = progress.JungleSectorSite
	player.global_position = _surface_pos(world, progress, jungle_sector.x, jungle_sector.y, 3.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(player.GetPlayerBiome()).override_failure_message(
		"Jungle test column should resolve Jungle biome").is_equal("Jungle")
	var jungle_pos: Vector3 = _surface_pos(world, progress, jungle_sector.x, jungle_sector.y, 1.5)
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", jungle_pos, 0)).is_true()
	assert_int(_count_dropped("Yelets")).override_failure_message(
		"Hardmode post-mech Jungle GreenSlime should drop Yelets").is_equal(1)
	assert_int(_count_dropped("Amarok")).is_equal(0)
	assert_int(_count_dropped("HelFire")).is_equal(0)

	# HelFire: hardmode + deep cavern + player not in Dungeon (Forest here).
	player.global_position = _surface_pos(world, progress, 0, 0, 3.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(player.GetPlayerBiome()).override_failure_message(
		"Spawn column should resolve Forest biome, not Dungeon").is_equal("Forest")
	await _clear_group("dropped_item")
	assert_bool(await _kill_spawn_at(world, "GreenSlime", deep_pos, 0)).is_true()
	assert_int(_count_dropped("HelFire")).override_failure_message(
		"Hardmode deep cavern non-Dungeon GreenSlime should drop HelFire").is_equal(1)
	assert_int(_count_dropped("Cascade")).is_equal(0)
	assert_int(_count_dropped("Amarok")).is_equal(0)
	assert_int(_count_dropped("Yelets")).is_equal(0)

	# Shallow hardmode kill must not drop HelFire.
	await _clear_group("dropped_item")
	var shallow_pos: Vector3 = _surface_pos(world, progress, 0, 0, 1.5)
	assert_bool(await _kill_spawn_at(world, "GreenSlime", shallow_pos, 0)).is_true()
	assert_int(_count_dropped("HelFire")).is_equal(0)
	await Helper.dispose_world(self, world)
