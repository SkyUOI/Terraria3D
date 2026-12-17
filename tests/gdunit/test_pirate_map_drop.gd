class_name TestPirateMapDrop
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-20G Ocean layer mapping + vanilla Conditions.PirateMap global drop:
# - Vanilla ItemDropDatabase.RegisterToGlobal(ByCondition(PirateMap, 1315, 100)):
#   npc.value > 0, Hardmode, npc Y < worldSurface + 10, npc X within 380 tiles of the
#   left/right world edge, not in simulation.
# - 3D macro mapping: ocean strips are the outer X bands within OceanBandWidthVoxels(33)
#   of ±WorldPlan.MacroHalfX(180), i.e. |voxelX| >= OceanStartX(147); surface tolerance
#   is 10 local blocks below BiomeDetector.GetSurfaceHeight(x,z); runtime GetBiome returns
#   "Ocean" in that band near/above surface.
# - Global drop hook runs from Entity.OnDeath base (all enemy subclasses call base), rolls
#   1/100, spawns one PirateMap DroppedItem with Item_1315 visuals; entity value filter
#   excludes town NPCs/bosses/parts/minions; forced-roll hooks keep tests deterministic.

func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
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

func _find_dropped(item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == item_id and not node.is_queued_for_deletion():
			return node
	return null

func _find_npc(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _ocean_world_position(world: Node, progress: Node, x_offset: int, z: int, y_offset: float) -> Vector3:
	var x: int = int(progress.OceanStartX) + x_offset
	var surface: int = int(progress.GetSurfaceHeightAt(x, z))
	return world.Terrain.to_global(Vector3(x + 0.5, surface + y_offset, z + 0.5))

func _spawn_roll_enemy(world: Node, npc_id: int, world_pos: Vector3, roll: int) -> Node:
	var enemy = world.WorldEvents.SpawnPirateEnemyForTest(npc_id, world_pos)
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = world_pos
		enemy.PirateMapRollOverride = roll
	return enemy

func test_ocean_layer_mapping_biome_and_conditions() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node("WorldProgress")
	assert_int(int(progress.OceanStartX)).override_failure_message(
		"3D ocean start should be 180 - 33 = 147").is_equal(147)
	assert_int(int(progress.OceanBandWidthVoxels)).is_equal(33)
	assert_int(int(world.PirateMapDropDenominator)).is_equal(100)
	# 33/360 = 380/4200 vanilla ocean strip scale check.
	assert_bool(absf(float(progress.OceanBandWidthVoxels) / 360.0 - 380.0 / 4200.0) < 0.004).is_true()

	for x in [-180, -147, 147, 160, 180]:
		assert_bool(bool(progress.IsInOceanBand(x))).override_failure_message(
			"x=%d should be inside the 3D ocean band" % x).is_true()
	for x in [-146, -1, 0, 1, 146]:
		assert_bool(bool(progress.IsInOceanBand(x))).override_failure_message(
			"x=%d should be outside the 3D ocean band" % x).is_false()

	# Vanilla PirateMap drop condition + item name/tooltip localization keys used by UI.
	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in ["Items.ItemName.PirateMap", "Items.ItemTooltip.PirateMap",
			"Game.Bestiary_ItemDropConditions.PirateMap"]:
			assert_bool(TranslationServer.translate(key) != key).override_failure_message(
				"Missing %s localization for %s" % [locale, key]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Runtime Ocean biome layer near/above surface inside ocean strip, not outside.
	var ocean_x: int = int(progress.OceanStartX) + 10
	var ocean_surface: int = int(progress.GetSurfaceHeightAt(ocean_x, 0))
	player.global_position = world.Terrain.to_global(Vector3(ocean_x + 0.5, ocean_surface + 3.0, 0.5))
	await get_tree().process_frame
	assert_str(str(player.GetPlayerBiome())).override_failure_message(
		"Player inside the ocean strip at surface should resolve to Ocean biome").is_equal("Ocean")
	var inland_x: int = int(progress.OceanStartX) - 5
	var inland_surface: int = int(progress.GetSurfaceHeightAt(inland_x, 0))
	player.global_position = world.Terrain.to_global(Vector3(inland_x + 0.5, inland_surface + 3.0, 0.5))
	await get_tree().process_frame
	assert_bool(str(player.GetPlayerBiome()) != "Ocean").override_failure_message(
		"Player inland should not resolve to Ocean biome").is_true()

	# Condition matrix: Hardmode, positive value, ocean X strip, surface tolerance, simulation.
	var enemy = _spawn_roll_enemy(world, 212, world.Terrain.to_global(Vector3(ocean_x + 0.5, ocean_surface + 3.0, 0.5)), 0)
	assert_object(enemy).is_not_null()
	if enemy != null:
		var ocean_surface_pos: Vector3 = world.Terrain.to_global(Vector3(ocean_x + 0.5, ocean_surface + 2.5, 0.5))
		var inland_surface_pos: Vector3 = world.Terrain.to_global(Vector3(inland_x + 0.5, inland_surface + 2.5, 0.5))
		var ocean_edge_pos: Vector3 = world.Terrain.to_global(Vector3(ocean_x + 0.5, ocean_surface - 9.5, 0.5))
		var ocean_deep_pos: Vector3 = world.Terrain.to_global(Vector3(ocean_x + 0.5, ocean_surface - 11.0, 0.5))
		assert_bool(world.CanDropPirateMapForTest(enemy, ocean_surface_pos, false)).override_failure_message(
			"Pre-Hardmode ocean surface kill must not satisfy Conditions.PirateMap").is_false()
		progress.ApplyHardmodeNow()
		assert_bool(world.IsHardmode).is_true()
		assert_bool(world.CanDropPirateMapForTest(enemy, ocean_surface_pos, false)).override_failure_message(
			"Hardmode ocean surface kill should satisfy Conditions.PirateMap").is_true()
		assert_bool(world.CanDropPirateMapForTest(enemy, inland_surface_pos, false)).override_failure_message(
			"Inland surface kill must not satisfy Conditions.PirateMap").is_false()
		assert_bool(world.CanDropPirateMapForTest(enemy, ocean_edge_pos, false)).override_failure_message(
			"Ocean kill within 10 blocks below surface should still qualify").is_true()
		assert_bool(world.CanDropPirateMapForTest(enemy, ocean_deep_pos, false)).override_failure_message(
			"Ocean kill 11+ blocks below surface should not qualify").is_false()
		assert_bool(world.CanDropPirateMapForTest(enemy, ocean_surface_pos, true)).override_failure_message(
			"Simulation worlds (!IsInSimulation) must not drop PirateMap").is_false()
		# Town NPCs have value 0 (no positive value) and never qualify.
		var guide = _find_npc("Guide")
		if guide != null:
			assert_bool(world.CanDropPirateMapForTest(guide, ocean_surface_pos, false)).override_failure_message(
				"Town NPC (value 0) must not satisfy Conditions.PirateMap").is_false()
		enemy.queue_free()
		await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_real_death_roll_spawns_pirate_map_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	await _clear_group("dropped_item")
	await _clear_group("enemy")

	var ocean_x: int = int(progress.OceanStartX) + 12
	var z := 4
	var surface: int = int(progress.GetSurfaceHeightAt(ocean_x, z))
	var ocean_pos: Vector3 = world.Terrain.to_global(Vector3(ocean_x + 0.5, surface + 2.0, z + 0.5))

	# Pre-Hardmode: a roll-0 kill at the ocean surface still drops nothing.
	var pre = _spawn_roll_enemy(world, 212, ocean_pos, 0)
	assert_object(pre).is_not_null()
	if pre != null:
		pre.Health.Kill()
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_int(_count_dropped("PirateMap")).override_failure_message(
		"Pre-Hardmode enemy death should not drop PirateMap").is_equal(0)

	progress.ApplyHardmodeNow()
	await _clear_group("dropped_item")
	await _clear_group("enemy")

	# Hardmode inland surface: roll 0 still no drop.
	var inland_x: int = int(progress.OceanStartX) - 12
	var inland_surface: int = int(progress.GetSurfaceHeightAt(inland_x, z))
	var inland_pos: Vector3 = world.Terrain.to_global(Vector3(inland_x + 0.5, inland_surface + 2.0, z + 0.5))
	var inland = _spawn_roll_enemy(world, 212, inland_pos, 0)
	assert_object(inland).is_not_null()
	if inland != null:
		inland.Health.Kill()
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_int(_count_dropped("PirateMap")).override_failure_message(
		"Hardmode inland kill should not drop PirateMap").is_equal(0)

	# Hardmode ocean surface: roll 1 (miss) no drop; roll 0 (vanilla 1/100 success) drops one.
	var miss = _spawn_roll_enemy(world, 212, ocean_pos, 1)
	assert_object(miss).is_not_null()
	if miss != null:
		miss.Health.Kill()
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_int(_count_dropped("PirateMap")).override_failure_message(
		"Roll 1/100 miss must not drop PirateMap").is_equal(0)

	var hit = _spawn_roll_enemy(world, 212, ocean_pos, 0)
	assert_object(hit).is_not_null()
	if hit != null:
		hit.Health.Kill()
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_int(_count_dropped("PirateMap")).override_failure_message(
		"Hardmode ocean surface roll 0 should spawn one PirateMap").is_equal(1)
	var dropped = _find_dropped("PirateMap")
	assert_object(dropped).is_not_null()
	if dropped != null:
		assert_int(int(dropped.Amount)).is_equal(1)
		assert_object(dropped.get_node_or_null("DropVisual")).override_failure_message(
			"Dropped PirateMap should render its item visual").is_not_null()

	# Base Entity.OnDeath path also covers ordinary Enemy subclasses (GreenSlime).
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	world.SpawnManager.SpawnMinion("GreenSlime", ocean_pos)
	await get_tree().process_frame
	var slime: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			slime = node
			break
	assert_object(slime).is_not_null()
	if slime != null:
		slime.set_physics_process(false)
		slime.global_position = ocean_pos
		slime.PirateMapRollOverride = 0
		slime.Health.Kill()
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_int(_count_dropped("PirateMap")).override_failure_message(
		"Ordinary Enemy death in ocean surface Hardmode should use the global PirateMap drop").is_equal(1)
	await Helper.dispose_world(self, world)

func test_ocean_pirate_map_pickup_and_invasion_start() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")
	var progress = world.get_node("WorldProgress")
	await _clear_group("dropped_item")
	await _clear_group("enemy")
	progress.ApplyHardmodeNow()
	player.ClearMainInventory()

	var ocean_x: int = int(progress.OceanStartX) + 10
	var surface: int = int(progress.GetSurfaceHeightAt(ocean_x, 0))
	var ocean_pos: Vector3 = world.Terrain.to_global(Vector3(ocean_x + 0.5, surface + 2.0, 0.5))
	var enemy = _spawn_roll_enemy(world, 212, ocean_pos, 0)
	assert_object(enemy).is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	enemy.Health.Kill()
	await get_tree().process_frame
	await get_tree().physics_frame
	var drop = _find_dropped("PirateMap")
	assert_object(drop).override_failure_message(
		"Ocean Hardmode surface kill should drop PirateMap").is_not_null()
	if drop == null:
		await Helper.dispose_world(self, world)
		return
	# Freeze the dropped entity near the player and let the real pickup process run.
	if "freeze" in drop:
		drop.freeze = true
	drop.global_position = player.global_position + Vector3(0.6, 0.2, 0.0)
	await get_tree().create_timer(1.1).timeout
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("PirateMap"))).override_failure_message(
		"Dropped PirateMap should be picked up into the inventory").is_equal(1)
	assert_int(_count_dropped("PirateMap")).is_equal(0)

	assert_bool(player.SelectItemById("PirateMap")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(player.CountInventoryItem("PirateMap"))).override_failure_message(
		"Using PirateMap should consume the map").is_equal(0)
	assert_bool(bool(world.WorldEvents.PirateInvasionActive)).override_failure_message(
		"Using the dropped PirateMap should start the Pirate Invasion").is_true()
	for _i in range(8):
		await get_tree().process_frame
	assert_bool(str(ui.InvasionProgressTitleText) != "").is_true()
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_11.png")).override_failure_message(
		"Pirate invasion HUD should use vanilla Extra_11 icon").is_true()
	await Helper.dispose_world(self, world)
