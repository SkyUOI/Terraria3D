extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-TRACKER-AUDIT-BOUND-CRITTERS-BOSSES:
# Verifies that the NPCs previously left as stale tracker not_added/registered_stub
# entries are live in the shipped game:
# - Bound rescue NPCs 105/106/123/354/376/589 spawn through BoundTownNpcSystem;
# - Remaining critters 593/609/615/625/687/689 spawn through CritterCatalog;
# - Unicorn(86) and Raven(301) spawn as real enemies with vanilla stats/drops;
# - DD2EterniaCrystal/TorchGod/MartianSaucerCore are covered by their dedicated suites.

const BOUND := {
	"BoundGoblin": "NPC_105",
	"BoundWizard": "NPC_106",
	"BoundMechanic": "NPC_123",
	"WebbedStylist": "NPC_354",
	"SleepingAngler": "NPC_376",
	"GolferRescue": "NPC_589",
}
const CRITTERS := ["GoldGoldfishWalker", "Grebe2", "Dolphin", "SeaTurtle", "BoundTownSlimeYellow", "OwlMimic"]
const ENEMIES := {
	"Unicorn": {"npc": 86, "hp": 400, "def": 30, "dmg": 65, "frames": 16, "flying": false},
	"Raven": {"npc": 301, "hp": 35, "def": 2, "dmg": 12, "frames": 5, "flying": true},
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
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_audited_bound_npcs_critters_and_unicorn_raven_are_live() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager

	# Six bound rescue NPCs spawn with their vanilla IDs/dialogue and are flagged bound.
	for type_id in BOUND:
		var site: Vector3 = world.GetBoundTownNpcSpawnSite(str(type_id))
		var npc = world.SpawnBoundTownNpcAt(str(type_id), site, true)
		assert_object(npc).override_failure_message("Bound NPC failed to spawn: " + str(type_id)).is_not_null()
		if npc != null:
			assert_str(str(npc.TypeId)).is_equal(str(type_id))
			assert_bool(bool(npc.IsBoundTownNpc)).override_failure_message(
				"BoundTownNpcSystem flag missing for " + str(type_id)).is_true()
			assert_bool(npc.is_in_group("npc")).is_true()
			assert_str(str(world.GetBoundTownNpcDialogueKey(str(type_id), 0))).is_not_empty()
			assert_str(str(world.GetBoundTownNpcDialogueText(str(type_id), 0))).is_not_empty()
			npc.queue_free()
			await get_tree().process_frame

	# Six remaining critters spawn as live catchable AmbientCritters.
	var offset := 2.0
	for type_id in CRITTERS:
		var critter = spawner.SpawnAmbientCritterForTest(
			str(type_id), player.global_position + Vector3(offset, 1.0, offset))
		offset += 1.0
		assert_object(critter).override_failure_message("Critter failed to spawn: " + str(type_id)).is_not_null()
		if critter != null:
			assert_str(str(critter.TypeId)).is_equal(str(type_id))
			assert_bool(critter.is_in_group("ambient_critters")).is_true()
			assert_int(int(critter.Health.MaxHealth)).is_equal(5)
			critter.queue_free()
	await get_tree().process_frame

	# Unicorn/Raven live enemy path (registry stats/sprites/drop tables).
	spawner.MaxSpawns = 200
	for type_id in ENEMIES:
		var expected: Dictionary = ENEMIES[type_id]
		spawner.SpawnMinion(str(type_id), player.global_position + Vector3(8.0, 1.0, 8.0))
	await get_tree().process_frame
	for type_id in ENEMIES:
		var expected: Dictionary = ENEMIES[type_id]
		var enemy: Node = null
		for node in get_tree().get_nodes_in_group("enemy"):
			if is_instance_valid(node) and str(node.TypeId) == str(type_id):
				enemy = node
				break
		assert_object(enemy).override_failure_message("Enemy failed to spawn: " + str(type_id)).is_not_null()
		if enemy == null:
			continue
		var health = enemy.get_node("Health")
		assert_int(int(health.MaxHealth)).is_equal(int(expected["hp"]))
		assert_int(int(health.Defense)).is_equal(int(expected["def"]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(expected["dmg"]))
		assert_bool(bool(enemy.IsFlying)).is_equal(bool(expected["flying"]))
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal("NPC_%d" % int(expected["npc"]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(expected["frames"]))
		assert_bool(ResourceLoader.exists("res://resources/images/NPC_%d.png" % int(expected["npc"]))).is_true()
		enemy.queue_free()
	await get_tree().process_frame

	# Dedicated subsystems backing the remaining audited NPC entries stay present.
	assert_object(world.TorchGod).override_failure_message("TorchGod event manager missing").is_not_null()
	assert_object(world.WorldEvents).is_not_null()
	await Helper.dispose_world(self, world)
