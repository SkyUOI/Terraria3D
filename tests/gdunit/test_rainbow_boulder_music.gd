extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-RAINBOW-BOULDER-GAMEPLAY-TRIGGER:
# Breaking a placed RainbowBoulder spawns the vanilla Projectile 1047 equivalent
# (RainbowBoulder1047 / group rainbow_boulder), which drives Main.UpdateAudio's
# Rainbow Boulder music: Music_102 once, then Music_103 while still active.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.get_node("SpawnManager").set_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for boss in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(boss):
			boss.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	var cycle = world.DayCycleNode
	var events = world.WorldEvents
	world.SetWorldDifficulty("Classic")
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	cycle.BloodMoonActive = false
	cycle.RainActive = false
	cycle.BossActive = false
	cycle.CurrentDepth = 0
	cycle.set_process(false)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	if bool(events.IsBloodMoon):
		events.EndBloodMoon()
	if bool(events.IsSolarEclipse):
		events.StopEclipse()
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.AutoMusicRouting = false
	sm.AlternateMusicRollForTest = 0
	sm.ResetAlternateMusicStateForTest(1, 4)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, sm]

func _place(tool, world: Node, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func test_broken_rainbow_boulder_spawns_projectile_and_drives_music_102_103() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var sm = holder[2]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 14, -6)
	for x in range(-2, 4):
		for y in range(-1, 6):
			for z in range(-2, 3):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	var boulder := base
	for dx in range(0, 2):
		for dz in range(-1, 2):
			_place(tool, world, boulder + Vector3i(dx, -1, dz), "Stone")
		_place(tool, world, boulder + Vector3i(dx, 0, 0), "Air")
		_place(tool, world, boulder + Vector3i(dx, 1, 0), "Air")
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("RainbowBoulder", 1)
	assert_bool(player.SelectItemById("RainbowBoulder")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(boulder)).override_failure_message(
		"RainbowBoulder should place on its 2x2 support floor").is_true()
	await get_tree().process_frame
	var boulder_node: Node = null
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == "RainbowBoulder" and node.VoxelPos == boulder:
			boulder_node = node
			break
	assert_object(boulder_node).override_failure_message("Placed RainbowBoulder node missing").is_not_null()

	# Baseline daytime surface music before breaking the boulder.
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_bool(bool(sm.RainbowBoulderMusicActive)).is_false()
	assert_int(get_tree().get_nodes_in_group("rainbow_boulder").size()).is_equal(0)

	# Vanilla WorldGen.KillTile case 711: breaking tile spawns Projectile 1047.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(boulder, "Picksaw")).override_failure_message(
		"RainbowBoulder should break").is_true()
	var projectiles := get_tree().get_nodes_in_group("rainbow_boulder")
	assert_int(projectiles.size()).override_failure_message(
		"Breaking RainbowBoulder should spawn one projectile 1047 equivalent").is_equal(1)
	var projectile = projectiles[0]
	assert_int(int(projectile.Damage)).is_equal(100)
	assert_bool(bool(projectile.BounceOnTerrain)).is_true()
	assert_float(float(projectile.LifeSeconds)).is_equal_approx(60.0, 0.001)
	assert_str(str(projectile.SpriteName)).is_equal("Projectile_1047")
	assert_bool(bool(projectile.SpriteColumnMajor)).is_true()

	# Music_102 starts while the projectile exists; after its first play completes
	# the callback state routes to looping Music_103.
	sm.TickMusicForTest(0.01)
	assert_bool(bool(sm.RainbowBoulderMusicActive)).override_failure_message(
		"SoundManager should see rainbow_boulder group").is_true()
	assert_int(int(sm.ActiveMusicCue)).is_equal(102)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_102.ogg")
	assert_str(str(sm.ActiveMusicStreamPath)).is_equal("res://resources/music/Music_102.ogg")
	assert_bool(bool(sm.RainbowBoulderStartFinished)).is_false()
	var len_102: float = load("res://resources/music/Music_102.ogg").get_length()
	assert_bool(len_102 > 0.0).is_true()
	sm.TickMusicForTest(len_102 + 0.1)
	assert_bool(bool(sm.RainbowBoulderStartFinished)).override_failure_message(
		"Music_102 finish callback should set finished flag").is_true()
	sm.TickMusicForTest(0.01)
	assert_int(int(sm.ActiveMusicCue)).is_equal(103)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("Music_103.ogg")
	assert_str(str(sm.ActiveMusicStreamPath)).is_equal("res://resources/music/Music_103.ogg")

	# Once the projectile is gone, the route returns to normal music and resets
	# the 102->103 progression for the next Rainbow Boulder.
	projectile.FinishProjectile()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("rainbow_boulder").size()).is_equal(0)
	sm.TickMusicForTest(0.01)
	assert_bool(bool(sm.RainbowBoulderMusicActive)).is_false()
	assert_bool(bool(sm.RainbowBoulderStartFinished)).is_false()
	assert_int(int(sm.ActiveMusicCue)).is_equal(1)
	assert_str(str(sm.ActiveMusicTrack)).is_equal("03 Overworld Day.ogg")
	await Helper.dispose_world(self, world)

func _place_and_break_rainbow_boulder(world: Node, player: CharacterBody3D) -> Node:
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 14, -6)
	for x in range(-2, 4):
		for y in range(-1, 6):
			for z in range(-2, 3):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	for dx in range(0, 2):
		for dz in range(-1, 2):
			tool.set_voxel(base + Vector3i(dx, -1, dz), int(world.GetBlockModel("Stone")))
		tool.set_voxel(base + Vector3i(dx, 0, 0), 0)
		tool.set_voxel(base + Vector3i(dx, 1, 0), 0)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("RainbowBoulder", 1)
	assert_bool(player.SelectItemById("RainbowBoulder")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(base)).override_failure_message(
		"RainbowBoulder should place on tested support floor").is_true()
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	assert_bool(player.HitVoxelWithTool(base, "Picksaw")).override_failure_message(
		"RainbowBoulder should break").is_true()
	var projectiles := get_tree().get_nodes_in_group("rainbow_boulder")
	assert_int(projectiles.size()).is_equal(1)
	return projectiles[0]

func test_rainbow_boulder_smart_bounce_prefers_enemy_then_treasure_then_player() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var projectile: Node = await _place_and_break_rainbow_boulder(world, player)
	# Freeze the live physics step so smart-bounce target selection is deterministic.
	projectile.set_physics_process(false)
	projectile.Velocity = Vector3.ZERO
	assert_float(float(projectile.GravityScale)).is_equal_approx(67.5 / 9.8, 0.001)
	assert_bool(bool(projectile.RainbowBoulderSmartBounce)).is_true()
	assert_float(float(projectile.TerrainBounceSoundMinSpeedPx)).is_equal_approx(5.0, 0.001)
	assert_float(float(projectile.SmartBounceEnemyRange)).is_equal_approx(24.0, 0.001)
	assert_float(float(projectile.SmartBounceTreasureRange)).is_equal_approx(24.0, 0.001)
	assert_float(float(projectile.SmartBouncePlayerRange)).is_equal_approx(93.75, 0.001)
	assert_int(int(projectile.SmartBounceOreScanRadiusXZ)).is_equal(60)
	assert_int(int(projectile.SmartBounceOreScanRadiusY)).is_equal(34)
	assert_float(float(projectile.SmartBounceViewHalfWidth)).is_equal_approx(30.0, 0.001)
	assert_float(float(projectile.SmartBounceViewHalfHeight)).is_equal_approx(16.875, 0.001)
	assert_str(str(projectile.LastSmartBounceTarget)).is_empty()
	assert_int(int(projectile.SmartBounceCount)).is_equal(0)
	# Isolate enemy/chest/player target priority from naturally generated ore.
	projectile.SmartBounceOreScanRadiusXZ = 0
	projectile.SmartBounceOreScanRadiusY = 0

	# 1. Nearest hostile has priority: velocity redirects toward its center.
	var enemy_pos: Vector3 = projectile.global_position + Vector3(5.0, 0.0, 0.0)
	world.SpawnManager.SpawnMinion("GoblinPeon", enemy_pos)
	await get_tree().process_frame
	var enemy: Node3D = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GoblinPeon":
			enemy = node
			break
	assert_object(enemy).is_not_null()
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = enemy_pos
		projectile.PerformSmartBounceForTest(world)
		assert_str(str(projectile.LastSmartBounceTarget)).is_equal("enemy")
		assert_int(int(projectile.SmartBounceCount)).is_equal(1)
		var to_enemy: Vector3 = enemy.global_position + Vector3.UP * 0.7 - projectile.global_position
		var velocity: Vector3 = projectile.Velocity
		assert_bool(velocity.normalized().dot(to_enemy.normalized()) > 0.99).is_true()
		enemy.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	# 2. No hostile: nearest placed_chest treasure target is selected (Fairy lure).
	# Use a lightweight placed_chest proxy so the test controls its exact position.
	for existing in get_tree().get_nodes_in_group("placed_chest"):
		if is_instance_valid(existing):
			existing.free()
	var chest := Node3D.new()
	chest.name = "TestTreasureChestProxy"
	world.add_child(chest)
	chest.global_position = player.global_position + Vector3(4.0, 1.0, 0.0)
	chest.add_to_group("placed_chest")
	await get_tree().process_frame
	projectile.global_position = player.global_position + Vector3(0.0, 1.0, 0.0)
	projectile.PerformSmartBounceForTest(world)
	assert_str(str(projectile.LastSmartBounceTarget)).is_equal("treasure")
	assert_int(int(projectile.SmartBounceCount)).is_equal(2)
	var to_treasure: Vector3 = chest.global_position + Vector3.UP * 0.5 - projectile.global_position
	assert_bool(Vector3(projectile.Velocity).normalized().dot(to_treasure.normalized()) > 0.99).is_true()
	chest.free()
	await get_tree().process_frame

	# 3. No hostile or treasure: fallback jumps toward the player within 3000 px.
	projectile.global_position = player.global_position + Vector3(3.0, 1.0, 0.0)
	projectile.PerformSmartBounceForTest(world)
	assert_str(str(projectile.LastSmartBounceTarget)).is_equal("player")
	assert_int(int(projectile.SmartBounceCount)).is_equal(3)
	var to_player: Vector3 = player.global_position + Vector3.UP * 0.9 - projectile.global_position
	assert_bool(Vector3(projectile.Velocity).normalized().dot(to_player.normalized()) > 0.99).is_true()

	# Beyond 3000 px (93.75 world units) with no target, smart bounce does nothing.
	projectile.global_position = player.global_position + Vector3(110.0, 0.0, 0.0)
	projectile.PerformSmartBounceForTest(world)
	assert_str(str(projectile.LastSmartBounceTarget)).is_equal("player")
	assert_int(int(projectile.SmartBounceCount)).is_equal(3)

	# 4. Ore tiles outrank placed chests: closer CopperOre loses to GoldOre (priority 10 > 6).
	var tool = world.Terrain.get_voxel_tool()
	var ore_origin: Vector3i = Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 4, -2)
	for dx in range(-4, 7):
		for dy in range(-4, 5):
			for dz in range(-4, 5):
				tool.set_voxel(ore_origin + Vector3i(dx, dy, dz), 0)
	tool.set_voxel(ore_origin + Vector3i(1, 0, 0), int(world.GetBlockModel("CopperOre")))
	tool.set_voxel(ore_origin + Vector3i(3, 0, 0), int(world.GetBlockModel("GoldOre")))
	projectile.global_position = world.Terrain.to_global(Vector3(ore_origin) + Vector3(0.5, 0.5, 0.5))
	projectile.SmartBounceOreScanRadiusXZ = 6
	projectile.SmartBounceOreScanRadiusY = 5
	projectile.PerformSmartBounceForTest(world)
	assert_str(str(projectile.LastSmartBounceTarget)).is_equal("treasure")
	assert_str(str(projectile.LastTreasureOreBlockId)).override_failure_message(
		"Higher-priority GoldOre should beat closer CopperOre").is_equal("GoldOre")
	assert_int(int(projectile.SmartBounceCount)).is_equal(4)
	var gold_pos: Vector3 = world.Terrain.to_global(Vector3(ore_origin + Vector3i(3, 0, 0)) + Vector3(0.5, 0.5, 0.5))
	var to_gold: Vector3 = gold_pos - projectile.global_position
	assert_bool(Vector3(projectile.Velocity).normalized().dot(to_gold.normalized()) > 0.99).is_true()

	# Full vanilla playArea scan (120x67.5 tiles -> 60x34 voxel half extents around
	# the nearest player) finds a TitaniumOre 20 blocks away, beyond the old 12x10 box.
	var player_cell: Vector3i = Vector3i((player.global_position / 0.5).floor())
	tool.set_voxel(player_cell + Vector3i(20, 0, 0), int(world.GetBlockModel("TitaniumOre")))
	projectile.global_position = player.global_position
	projectile.SmartBounceOreScanRadiusXZ = 60
	projectile.SmartBounceOreScanRadiusY = 34
	projectile.PerformSmartBounceForTest(world)
	assert_str(str(projectile.LastTreasureOreBlockId)).override_failure_message(
		"Full playArea ore scan should find distant TitaniumOre").is_equal("TitaniumOre")
	assert_str(str(projectile.LastSmartBounceTarget)).is_equal("treasure")
	assert_int(int(projectile.SmartBounceCount)).is_equal(5)
	var titanium_pos: Vector3 = world.Terrain.to_global(
		Vector3(player_cell + Vector3i(20, 0, 0)) + Vector3(0.5, 0.5, 0.5))
	assert_bool(Vector3(projectile.Velocity).normalized().dot(
		(titanium_pos - projectile.global_position).normalized()) > 0.99).is_true()

	# Cached scan: repeated smart bounce with unchanged state reuses the cached ore result.
	var ore_scans_before: int = int(projectile.TreasureOreScanCount)
	var bounce_count_before: int = int(projectile.SmartBounceCount)
	projectile.PerformSmartBounceForTest(world)
	assert_int(int(projectile.TreasureOreScanCount)).override_failure_message(
		"Ore scan should be cached between smart bounces").is_equal(ore_scans_before)
	assert_int(int(projectile.SmartBounceCount)).is_equal(bounce_count_before + 1)
	assert_str(str(projectile.LastTreasureOreBlockId)).is_equal("TitaniumOre")

	# Resident ore index: a logged block edit immediately updates the cached ore
	# without waiting for the 0.5 s TTL or recopying the whole VoxelBuffer.
	projectile.TreasureOreScanCacheSeconds = 5.0
	var titanium_cell: Vector3i = player_cell + Vector3i(20, 0, 0)
	tool.set_voxel(titanium_cell, 0)
	world.MossSystem.NotifyBlockChanged(titanium_cell, 0)
	var adamantite_cell: Vector3i = player_cell + Vector3i(-2, 0, 0)
	var adamantite_model := int(world.GetBlockModel("AdamantiteOre"))
	tool.set_voxel(adamantite_cell, adamantite_model)
	world.MossSystem.NotifyBlockChanged(adamantite_cell, adamantite_model)
	var full_scans_before: int = int(projectile.TreasureOreScanCount)
	var incremental_before: int = int(projectile.TreasureOreIncrementalUpdateCount)
	projectile.global_position = player.global_position
	projectile.PerformSmartBounceForTest(world)
	assert_str(str(projectile.LastTreasureOreBlockId)).override_failure_message(
		"Terrain edit should immediately update resident ore index").is_equal("AdamantiteOre")
	assert_str(str(projectile.LastSmartBounceTarget)).is_equal("treasure")
	assert_int(int(projectile.TreasureOreScanCount)).override_failure_message(
		"Logged terrain edits should not force a full VoxelBuffer rescan").is_equal(full_scans_before)
	assert_int(int(projectile.TreasureOreIncrementalUpdateCount)).override_failure_message(
		"Incremental ore update count should advance").is_equal(incremental_before + 1)
	assert_int(int(projectile.TreasureOreResidentOreCount)).is_greater(0)
	# Projectile movement beyond the 3.5u cache radius re-selects from the resident
	# ore index without another full VoxelBuffer copy.
	var resident_select_before: int = int(projectile.TreasureOreResidentSelectionCount)
	projectile.global_position = player.global_position + Vector3(5.0, 0.0, 0.0)
	projectile.PerformSmartBounceForTest(world)
	assert_int(int(projectile.TreasureOreScanCount)).is_equal(full_scans_before)
	assert_int(int(projectile.TreasureOreResidentSelectionCount)).override_failure_message(
		"Moved projectile should re-select resident ore without full scan").is_equal(resident_select_before + 1)
	assert_str(str(projectile.LastTreasureOreBlockId)).is_equal("AdamantiteOre")
	projectile.global_position = player.global_position
	projectile.TreasureOreScanCacheSeconds = 0.5

	# Vanilla 40-tile world edge inset scaled to compressed 3D voxels:
	# Medium horizontal 40 * 360/4200 -> 3 voxels, vertical 40 * 852/1800 -> 19.
	# Medium bounds X/Z ±212/±174, Y [-512, 340] clamp to X ±209, Z ±171, Y [-493, 321].
	assert_int(int(projectile.OreScanWorldEdgeInsetXZ)).is_equal(3)
	assert_int(int(projectile.OreScanWorldEdgeInsetY)).is_equal(19)
	assert_bool(projectile.ComputeOreScanBoundsForTest(Vector3i(168, 20, 0), 60, 34)).is_true()
	assert_int(int(projectile.OreScanBoundsMin.x)).is_equal(108)
	assert_int(int(projectile.OreScanBoundsMax.x)).is_equal(209)
	assert_int(int(projectile.OreScanBoundsMin.y)).is_equal(-14)
	assert_int(int(projectile.OreScanBoundsMax.y)).is_equal(54)
	assert_int(int(projectile.OreScanBoundsMin.z)).is_equal(-60)
	assert_int(int(projectile.OreScanBoundsMax.z)).is_equal(60)
	assert_bool(projectile.ComputeOreScanBoundsForTest(Vector3i(-200, -500, 160), 60, 34)).is_true()
	assert_int(int(projectile.OreScanBoundsMin.x)).is_equal(-209)
	assert_int(int(projectile.OreScanBoundsMax.x)).is_equal(-140)
	assert_int(int(projectile.OreScanBoundsMin.y)).is_equal(-493)
	assert_int(int(projectile.OreScanBoundsMax.y)).is_equal(-466)
	assert_int(int(projectile.OreScanBoundsMin.z)).is_equal(100)
	assert_int(int(projectile.OreScanBoundsMax.z)).is_equal(171)
	# Completely outside the inset region yields an empty intersection.
	assert_bool(projectile.ComputeOreScanBoundsForTest(Vector3i(211, 0, 0), 1, 5)).is_false()
	assert_bool(projectile.ComputeOreScanBoundsForTest(Vector3i(0, 326, 0), 1, 1)).is_false()

	# 5. Outside the 1920x1080-px view area, the 4-tick periodic smart bounce triggers.
	projectile.SmartBounceOreScanRadiusXZ = 0
	projectile.SmartBounceOreScanRadiusY = 0
	projectile.GravityScale = 0.0
	projectile.Velocity = Vector3.ZERO
	var periodic_chest := Node3D.new()
	world.add_child(periodic_chest)
	periodic_chest.add_to_group("placed_chest")
	projectile.global_position = player.global_position + Vector3(40.0, 0.0, 0.0)
	periodic_chest.global_position = projectile.global_position + Vector3(2.0, 0.0, 0.0)
	projectile.Velocity = Vector3.ZERO
	var periodic_before: int = int(projectile.SmartBouncePeriodicCount)
	projectile.AdvancePeriodicSmartBounceForTest(0.1)
	assert_int(int(projectile.SmartBouncePeriodicCount)).override_failure_message(
		"Offscreen periodic smart bounce should trigger after 4 ticks").is_equal(periodic_before + 1)
	assert_str(str(projectile.LastSmartBounceTarget)).is_equal("treasure")

	# Inside the view area the periodic check does not retarget.
	projectile.global_position = player.global_position + Vector3(4.0, 0.0, 0.0)
	periodic_chest.global_position = projectile.global_position + Vector3(2.0, 0.0, 0.0)
	var periodic_inside: int = int(projectile.SmartBouncePeriodicCount)
	var count_inside: int = int(projectile.SmartBounceCount)
	projectile.AdvancePeriodicSmartBounceForTest(0.1)
	assert_int(int(projectile.SmartBouncePeriodicCount)).is_equal(periodic_inside)
	assert_int(int(projectile.SmartBounceCount)).is_equal(count_inside)

	# 6. Owner 1/180 per-tick random smart bounce (vanilla Main.rand.Next(180) == 0).
	projectile.global_position = player.global_position + Vector3(2.0, 0.0, 0.0)
	periodic_chest.global_position = projectile.global_position + Vector3(2.0, 0.0, 0.0)
	var random_before: int = int(projectile.SmartBounceRandomPeriodicCount)
	var random_count_before: int = int(projectile.SmartBounceCount)
	projectile.SmartBounceRandomRollForTest = 179
	projectile.AdvanceRandomSmartBounceForTest(50.0)
	assert_int(int(projectile.SmartBounceRandomPeriodicCount)).is_equal(random_before)
	assert_int(int(projectile.SmartBounceCount)).is_equal(random_count_before)
	projectile.SmartBounceRandomRollForTest = 0
	projectile.AdvanceRandomSmartBounceForTest(1.0)
	assert_int(int(projectile.SmartBounceRandomPeriodicCount)).override_failure_message(
		"Roll 0 should trigger the random smart bounce").is_equal(random_before + 1)
	assert_int(int(projectile.SmartBounceCount)).is_equal(random_count_before + 1)
	assert_str(str(projectile.LastSmartBounceTarget)).is_equal("treasure")
	periodic_chest.free()
	projectile.FinishProjectile()
	await Helper.dispose_world(self, world)

func test_altar_and_meteor_direct_edits_notify_ore_cache_block_changes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var projectile: Node = await _place_and_break_rainbow_boulder(world, player)
	projectile.set_physics_process(false)
	projectile.Velocity = Vector3.ZERO
	projectile.SmartBounceOreScanRadiusXZ = 60
	projectile.SmartBounceOreScanRadiusY = 34
	projectile.TreasureOreScanCacheSeconds = 5.0
	var moss = world.MossSystem
	assert_object(moss).is_not_null()
	# Baseline full scan populates the resident ore index and cache stamp.
	projectile.PerformSmartBounceForTest(world)
	var full_scans_before: int = int(projectile.TreasureOreScanCount)
	assert_int(full_scans_before).is_equal(1)

	# Vanilla SmashAltar hardmode ore vein placement writes VoxelTool directly;
	# each ore block must notify MossSystem so BlockChangeVersion / ring advance
	# and the Rainbow Boulder ore cache updates incrementally.
	var version_before_altar: int = int(moss.BlockChangeVersion)
	var veins: int = int(world.GenerateHardmodeOreVeins(
		"MythrilOre", player.global_position, 12, 3))
	assert_int(veins).is_greater(0)
	var altar_cells: int = int(world.LastAltarOreBlocks)
	assert_int(altar_cells).is_greater(0)
	assert_int(int(moss.BlockChangeVersion) - version_before_altar).override_failure_message(
		"Altar ore direct voxel edits should notify MossSystem block changes").is_greater(
		altar_cells - 1)
	var incremental_before_altar: int = int(projectile.TreasureOreIncrementalUpdateCount)
	projectile.PerformSmartBounceForTest(world)
	assert_int(int(projectile.TreasureOreScanCount)).override_failure_message(
		"Altar ore notification should not force a full ore rescan").is_equal(full_scans_before)
	assert_int(int(projectile.TreasureOreIncrementalUpdateCount)).override_failure_message(
		"Altar ore notification should apply incremental ore changes").is_equal(
		incremental_before_altar + 1)

	# Vanilla meteor crater carve/fill also writes VoxelTool directly; it must
	# advance BlockChangeVersion (and invalidate the ore cache).
	var version_before_meteor: int = int(moss.BlockChangeVersion)
	assert_bool(world.WorldEvents.DropMeteor()).override_failure_message(
		"DropMeteor should succeed").is_true()
	assert_int(int(world.WorldEvents.LastMeteorBlockCount)).is_greater(10)
	assert_int(int(moss.BlockChangeVersion)).override_failure_message(
		"Meteor direct voxel edits should notify MossSystem block changes").is_greater(
		version_before_meteor)
	var scans_after_meteor: int = int(projectile.TreasureOreScanCount)
	var incremental_after_meteor: int = int(projectile.TreasureOreIncrementalUpdateCount)
	projectile.PerformSmartBounceForTest(world)
	assert_bool(
		int(projectile.TreasureOreScanCount) > scans_after_meteor or
		int(projectile.TreasureOreIncrementalUpdateCount) > incremental_after_meteor
	).override_failure_message(
		"Meteor notification should invalidate the ore cache").is_true()
	projectile.FinishProjectile()
	await Helper.dispose_world(self, world)

