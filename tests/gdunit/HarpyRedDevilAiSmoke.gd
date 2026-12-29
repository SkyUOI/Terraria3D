extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-HARPY-REDDEVIL-AI014-VOLLEYS:
# - Harpy NPC 48 registry/sprite/Desert pool
# - Harpy Feather (Projectile 38) volleys at ai[0] 30/60/90
# - Red Devil trident volleys at 20/40/60/80/100 with Projectile_115 growth fields

func _find_enemy(world: Node, type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _clear_entities() -> void:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for projectile in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(projectile):
			projectile.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_harpy_and_red_devil_ai014_volleys() -> void:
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
	await _clear_entities()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame

	# Spawn pool adaptation: Sky-layer Harpy present in Desert surface pools.
	var desert_day: Array = world.SpawnManager.GetSpawnPoolEntityIds("Desert", false, 0)
	var desert_night: Array = world.SpawnManager.GetSpawnPoolEntityIds("Desert", true, 0)
	assert_bool(desert_day.has("Harpy")).override_failure_message(
		"Desert day pool should include Harpy: " + str(desert_day)).is_true()
	assert_bool(desert_night.has("Harpy")).override_failure_message(
		"Desert night pool should include Harpy: " + str(desert_night)).is_true()

	world.SpawnManager.MaxSpawns = 200
	# Spawn high above world trees so the vanilla line-of-sight check is unobstructed.
	world.SpawnManager.SpawnMinion("Harpy", player.global_position + Vector3(6.0, 14.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var harpy: Node = _find_enemy(world, "Harpy")
	assert_object(harpy).is_not_null()
	if harpy == null:
		await Helper.dispose_world(self, world)
		return
	harpy.set_physics_process(false)
	assert_bool(bool(harpy.IsDemon)).is_true()
	assert_int(int(harpy.DemonVolleyKind)).is_equal(2)
	assert_bool(bool(harpy.Ai014UsesWater)).is_true()
	assert_int(int(harpy.Health.MaxHealth)).is_equal(100)
	assert_int(int(harpy.Health.Defense)).is_equal(8)
	assert_int(int(harpy.ContactDamage)).is_equal(25)
	var sprite = harpy.get_node_or_null("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_48")
		assert_int(int(sprite.TotalFrames)).is_equal(6)

	# Harpy Feather volleys at ai[0] 30 / 60 / 90.
	player.global_position = harpy.global_position + Vector3(6.0, -0.2, 0.0)
	harpy.ResetDemonStateForTest()
	harpy.SetDemonStateForTest(29, Vector3(0.0, 0.0, 0.0), 0.0, 0.0)
	harpy.AdvanceDemonForTest(1)
	assert_int(int(harpy.HarpyFeathersSpawned)).override_failure_message(
		"Harpy should fire Harpy Feather at ai[0] == 30").is_equal(1)
	var projectiles := get_tree().get_nodes_in_group("boss_projectile")
	assert_int(projectiles.size()).is_equal(1)
	if projectiles.size() > 0:
		assert_str(str(projectiles[0].SpriteName)).is_equal("Projectile_38")
	harpy.AdvanceDemonForTest(60)
	assert_int(int(harpy.HarpyFeathersSpawned)).override_failure_message(
		"Harpy should fire at 30, 60 and 90 ticks").is_equal(3)

	await _clear_entities()

	# Red Devil: 600 HP / 40 DEF / 50 DMG, trident volleys at 20/40/60/80/100.
	world.SpawnManager.SpawnMinion("RedDevil", player.global_position + Vector3(6.0, 14.0, 0.0))
	for _i in range(8):
		await get_tree().physics_frame
	var red: Node = _find_enemy(world, "RedDevil")
	assert_object(red).is_not_null()
	if red != null:
		red.set_physics_process(false)
		assert_bool(bool(red.IsDemon)).is_true()
		assert_int(int(red.DemonVolleyKind)).is_equal(3)
		assert_bool(bool(red.Ai014UsesWater)).override_failure_message(
			"Red Devil is not in vanilla AI_014 wet list").is_false()
		assert_int(int(red.Health.MaxHealth)).is_equal(600)
		assert_int(int(red.Health.Defense)).is_equal(40)
		assert_int(int(red.ContactDamage)).is_equal(50)
		player.global_position = red.global_position + Vector3(6.0, -0.2, 0.0)
		red.ResetDemonStateForTest()
		red.SetDemonStateForTest(19, Vector3(0.0, 0.0, 0.0), 0.0, 0.0)
		red.AdvanceDemonForTest(1)
		assert_int(int(red.RedDevilTridentsSpawned)).override_failure_message(
			"Red Devil should fire Unholy Trident at ai[0] == 20").is_equal(1)
		var trident_projectiles := get_tree().get_nodes_in_group("boss_projectile")
		assert_int(trident_projectiles.size()).is_equal(1)
		if trident_projectiles.size() > 0:
			var trident: Node = trident_projectiles[0]
			assert_str(str(trident.SpriteName)).is_equal("Projectile_115")
			assert_float(float(trident.SpeedGrowthFactorPerTick)).is_equal_approx(1.125, 0.0001)
			assert_float(float(trident.SpeedGrowthStartSeconds)).is_equal_approx(0.0, 0.0001)
			assert_float(float(trident.SpeedGrowthEndSeconds)).is_equal_approx(0.5, 0.0001)
		red.AdvanceDemonForTest(80)
		assert_int(int(red.RedDevilTridentsSpawned)).override_failure_message(
			"Red Devil should fire at 20/40/60/80/100 ticks").is_equal(5)

	await Helper.dispose_world(self, world)
