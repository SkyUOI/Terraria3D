extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const BLOOD_ENEMIES := {
	"TheGroom": [200, "NPC_53"],
	"TheBride": [200, "NPC_536"],
	"Clown": [800, "NPC_109"],
	"BloodZombie": [75, "NPC_489"],
	"Drippler": [50, "NPC_490"],
}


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
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(100.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	world.WorldEvents.BloodMoonSpawnTypeOverrideForTest = ""
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func test_blood_moon_spawn_limit_rare_roster_and_surface_spawn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var spawner = world.SpawnManager

	# Blood Moon multiplies maxSpawns by 1.8 (10 -> 18).
	spawner.MaxSpawns = 10
	assert_int(int(spawner.EffectiveMaxSpawns)).is_equal(10)
	events.StartBloodMoon()
	assert_bool(bool(events.IsBloodMoon)).is_true()
	assert_int(int(spawner.EffectiveMaxSpawns)).override_failure_message(
		"Blood Moon should raise effective max spawns to 18").is_equal(18)

	# Vanilla rare enemy stats and sprite sheets.
	spawner.MaxSpawns = 100
	for type_id in BLOOD_ENEMIES:
		spawner.SpawnMinion(type_id, player.global_position + Vector3(8.0, 1.0, 8.0))
		await get_tree().process_frame
		var enemy: Node = null
		for node in get_tree().get_nodes_in_group("enemy"):
			if is_instance_valid(node) and str(node.TypeId) == type_id:
				enemy = node
				break
		assert_object(enemy).override_failure_message("Failed to spawn " + type_id).is_not_null()
		assert_int(int(enemy.get_node("Health").MaxHealth)).override_failure_message(
			"Unexpected health for " + type_id).is_equal(int(BLOOD_ENEMIES[type_id][0]))
		assert_str(str(enemy.get_node("Hd2dSprite").SpriteName)).override_failure_message(
			"Unexpected sprite for " + type_id).is_equal(str(BLOOD_ENEMIES[type_id][1]))
		enemy.queue_free()
		await get_tree().process_frame

	# PickBloodMoonSpawnType returns only "" or roster entries, and honors override.
	events.BloodMoonSpawnTypeOverrideForTest = ""
	var first_pick := str(events.PickBloodMoonSpawnType())
	assert_bool(first_pick.is_empty() or BLOOD_ENEMIES.has(first_pick)).is_true()
	events.BloodMoonSpawnTypeOverrideForTest = "Clown"
	assert_str(str(events.PickBloodMoonSpawnType())).override_failure_message(
		"Override should return Clown").is_equal("Clown")
	events.BloodMoonSpawnTypeOverrideForTest = ""
	for _i in range(60):
		var picked := str(events.PickBloodMoonSpawnType())
		assert_bool(picked.is_empty() or BLOOD_ENEMIES.has(picked)).is_true()

	# Vanilla surface Blood Moon 2/5 branch selects BloodZombie / Drippler 50/50.
	var seen_blood := {}
	for _i in range(400):
		var picked := str(events.PickBloodMoonSpawnType())
		if not picked.is_empty():
			seen_blood[picked] = int(seen_blood.get(picked, 0)) + 1
	assert_bool(seen_blood.has("BloodZombie")).override_failure_message(
		"Blood Moon surface spawns should include Blood Zombie: " + str(seen_blood)).is_true()
	assert_bool(seen_blood.has("Drippler")).override_failure_message(
		"Blood Moon surface spawns should include Drippler: " + str(seen_blood)).is_true()

	# Real SpawnManager blood moon night branch spawns the forced rare enemy.
	spawner.MaxSpawns = 10
	events.BloodMoonSpawnTypeOverrideForTest = "TheBride"
	var spawn_timer := world.get_node("SpawnManager/SpawnTimer") as Timer
	spawn_timer.wait_time = 0.05
	spawn_timer.start(0.05)
	var bride: Node = null
	var deadline := Time.get_ticks_msec() + 4000
	while Time.get_ticks_msec() < deadline and bride == null:
		await get_tree().process_frame
		for node in get_tree().get_nodes_in_group("enemy"):
			if is_instance_valid(node) and str(node.TypeId) == "TheBride":
				bride = node
				break
	spawn_timer.stop()
	assert_object(bride).override_failure_message(
		"Blood Moon night spawner should spawn The Bride with override").is_not_null()
	if bride != null and is_instance_valid(bride):
		bride.queue_free()
	await get_tree().process_frame

	# Real spawner also accepts the vanilla Blood Moon surface variants.
	for forced in ["BloodZombie", "Drippler"]:
		events.BloodMoonSpawnTypeOverrideForTest = forced
		spawn_timer.wait_time = 0.05
		spawn_timer.start(0.05)
		var spawned: Node = null
		var forced_deadline := Time.get_ticks_msec() + 4000
		while Time.get_ticks_msec() < forced_deadline and spawned == null:
			await get_tree().process_frame
			for node in get_tree().get_nodes_in_group("enemy"):
				if is_instance_valid(node) and str(node.TypeId) == forced:
					spawned = node
					break
		spawn_timer.stop()
		assert_object(spawned).override_failure_message(
			"Blood Moon spawner should spawn " + forced).is_not_null()
		if spawned != null and is_instance_valid(spawned):
			spawned.queue_free()
		await get_tree().process_frame
	events.BloodMoonSpawnTypeOverrideForTest = ""

	# Ending Blood Moon restores the normal max spawn limit.
	events.EndBloodMoon()
	assert_int(int(spawner.EffectiveMaxSpawns)).is_equal(10)

	await Helper.dispose_world(self, world)
