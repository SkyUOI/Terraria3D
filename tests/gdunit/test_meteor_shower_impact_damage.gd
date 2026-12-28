extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for EVENT-METEOR-SHOWER-IMPACT-DAMAGE-ONFIRE:
# Vanilla WorldGen meteor spawns Projectile 1078 with 50/40/35 damage (Classic/Expert/Master)
# and Kill expands to 192*scale px hitbox then Damage(); OnHit/StatusPlayer applies OnFire
# for rand.Next(300,600) ticks (5..10s). Impact should hit enemies/bosses and the player in
# that radius, knock back, apply OnFire, while distant targets stay untouched.

func _write_world() -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world()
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
	player.Godmode = false
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.StopMeteorShower()
	world.WorldEvents.MeteorShowerDropRollOverrideForTest = 1.0
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_meteor_impact_damages_and_ignites_nearby_boss_and_player() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	assert_bool(events.StartMeteorShower()).is_true()

	# Enemy/boss path: King Slime placed 20 world units away so player is outside radius.
	var impact_pos: Vector3 = player.global_position + Vector3(20.0, 0.0, 0.0)
	var boss = world.SpawnManager.SpawnBossAt("KingSlime", impact_pos)
	assert_object(boss).override_failure_message("KingSlime boss spawn failed").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	boss.set_physics_process(false)
	var boss_hp_before := int(boss.Health.CurrentHealth)
	var player_hp_before := int(player.Health)
	events.ImpactMeteorShowerStarForTest(impact_pos + Vector3(1.0, 0.0, 0.0), 1.0)
	assert_int(int(boss.Health.CurrentHealth)).override_failure_message(
		"Meteor impact should damage nearby boss").is_less(boss_hp_before)
	assert_bool(boss.HasDebuff("OnFire")).override_failure_message(
		"Meteor impact should apply OnFire to nearby enemy").is_true()
	assert_int(int(events.MeteorShowerEnemyHits)).is_equal(1)
	assert_int(int(events.MeteorShowerPlayerHits)).override_failure_message(
		"Distant player must not be hit by meteor").is_equal(0)
	assert_int(int(player.Health)).is_equal(player_hp_before)

	# Player path: impact directly on player; boss far away must not be hit again.
	var boss_hp_after_first := int(boss.Health.CurrentHealth)
	var enemy_hits_before := int(events.MeteorShowerEnemyHits)
	events.ImpactMeteorShowerStarForTest(player.global_position, 1.0)
	assert_int(int(player.Health)).override_failure_message(
		"Meteor impact should damage nearby player").is_less(player_hp_before)
	assert_bool(player.HasBuff("OnFire")).override_failure_message(
		"Meteor impact should apply OnFire to nearby player").is_true()
	assert_int(int(events.MeteorShowerPlayerHits)).is_equal(1)
	assert_int(int(events.MeteorShowerEnemyHits)).is_equal(enemy_hits_before)
	assert_int(int(boss.Health.CurrentHealth)).is_equal(boss_hp_after_first)

	events.StopMeteorShower()
	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
