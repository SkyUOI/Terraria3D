class_name TestCelestialRoster
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for the complete Celestial Pillar faction rosters: every vanilla
# Solar/Vortex/Nebula/Stardust enemy variant uses authentic sprites + Classic
# NPC.SetDefaults stats, the vanilla weighted spawn selection caps/rosters are
# reproduced, faction kills deplete the matching pillar shield, and minion /
# transform variants behave as expected.

const ROSTER := [
	# Solar Pillar
	{"id": "SolarSolenian", "pillar": "SolarPillar", "sprite": "NPC_419", "frames": 17, "hp": 800, "def": 30, "dmg": 90},
	{"id": "SolarCorite", "pillar": "SolarPillar", "sprite": "NPC_418", "frames": 8, "hp": 600, "def": 26, "dmg": 70},
	{"id": "SolarDrakomire", "pillar": "SolarPillar", "sprite": "NPC_415", "frames": 10, "hp": 800, "def": 32, "dmg": 55},
	{"id": "SolarDrakomireRider", "pillar": "SolarPillar", "sprite": "NPC_416", "frames": 10, "hp": 800, "def": 28, "dmg": 80},
	{"id": "SolarSroller", "pillar": "SolarPillar", "sprite": "NPC_417", "frames": 15, "hp": 700, "def": 34, "dmg": 80},
	{"id": "SolarDrakanian", "pillar": "SolarPillar", "sprite": "NPC_518", "frames": 10, "hp": 1000, "def": 28, "dmg": 80},
	{"id": "SolarCrawltipede", "pillar": "SolarPillar", "sprite": "NPC_412", "frames": 1, "hp": 10000, "def": 1000, "dmg": 120},
	# Vortex Pillar
	{"id": "VortexRifleman", "pillar": "VortexPillar", "sprite": "NPC_425", "frames": 13, "hp": 800, "def": 40, "dmg": 100},
	{"id": "Vortexian", "pillar": "VortexPillar", "sprite": "NPC_429", "frames": 10, "hp": 700, "def": 34, "dmg": 90},
	{"id": "VortexHornet", "pillar": "VortexPillar", "sprite": "NPC_427", "frames": 9, "hp": 500, "def": 20, "dmg": 75},
	{"id": "VortexHornetQueen", "pillar": "VortexPillar", "sprite": "NPC_426", "frames": 15, "hp": 1000, "def": 44, "dmg": 100},
	{"id": "VortexLarva", "pillar": "VortexPillar", "sprite": "NPC_428", "frames": 5, "hp": 200, "def": 6, "dmg": 50},
	# Nebula Pillar
	{"id": "NebulaBrain", "pillar": "NebulaPillar", "sprite": "NPC_420", "frames": 6, "hp": 1300, "def": 20, "dmg": 75},
	{"id": "NebulaPredictor", "pillar": "NebulaPillar", "sprite": "NPC_424", "frames": 12, "hp": 700, "def": 30, "dmg": 80},
	{"id": "NebulaBeast", "pillar": "NebulaPillar", "sprite": "NPC_423", "frames": 12, "hp": 850, "def": 46, "dmg": 90},
	{"id": "NebulaHeadcrab", "pillar": "NebulaPillar", "sprite": "NPC_421", "frames": 6, "hp": 330, "def": 34, "dmg": 70},
	# Stardust Pillar
	{"id": "StardustCellBig", "pillar": "StardustPillar", "sprite": "NPC_405", "frames": 4, "hp": 300, "def": 50, "dmg": 120},
	{"id": "StardustCellSmall", "pillar": "StardustPillar", "sprite": "NPC_406", "frames": 2, "hp": 300, "def": 0, "dmg": 70},
	{"id": "StardustFlowInvader", "pillar": "StardustPillar", "sprite": "NPC_407", "frames": 5, "hp": 1500, "def": 38, "dmg": 70},
	{"id": "StardustTwinklePopper", "pillar": "StardustPillar", "sprite": "NPC_409", "frames": 11, "hp": 800, "def": 40, "dmg": 70},
	{"id": "StardustTwinkle", "pillar": "StardustPillar", "sprite": "NPC_410", "frames": 5, "hp": 200, "def": 10, "dmg": 80},
	{"id": "StardustStargazer", "pillar": "StardustPillar", "sprite": "NPC_411", "frames": 11, "hp": 700, "def": 34, "dmg": 80},
	{"id": "StardustMilkywayWeaver", "pillar": "StardustPillar", "sprite": "NPC_402", "frames": 1, "hp": 1200, "def": 10, "dmg": 80},
]


func _stop_world_activity(world: Node, player: CharacterBody3D) -> void:
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)


func test_all_vanilla_pillar_enemy_variants_spawn_with_authentic_stats() -> void:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).is_true()
	_stop_world_activity(world, player)

	for entry in ROSTER:
		var type_id: String = entry["id"]
		var enemy = world.SpawnManager.SpawnLunarEnemy(type_id, player.global_position + Vector3(0, 4, -4), entry["pillar"])
		assert_object(enemy).override_failure_message("Failed to spawn lunar roster enemy " + type_id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_str(enemy.TypeId).is_equal(type_id)
		assert_str(enemy.PillarTypeId).is_equal(entry["pillar"])
		assert_int(enemy.Health.MaxHealth).override_failure_message(type_id + " HP mismatch").is_equal(entry["hp"])
		assert_int(enemy.Health.Defense).override_failure_message(type_id + " defense mismatch").is_equal(entry["def"])
		assert_int(enemy.ContactDamage).override_failure_message(type_id + " contact damage mismatch").is_equal(entry["dmg"])
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message(type_id + " missing Hd2dSprite").is_not_null()
		if sprite != null:
			assert_str(sprite.SpriteName).is_equal(entry["sprite"])
			assert_int(sprite.TotalFrames).is_equal(entry["frames"])
		if type_id == "SolarCrawltipede" or type_id == "StardustMilkywayWeaver":
			assert_object(enemy.get_node_or_null("Trail_0")).override_failure_message(type_id + " trail missing").is_not_null()
			assert_object(enemy.get_node_or_null("Trail_6")).override_failure_message(type_id + " tail trail missing").is_not_null()

	await Helper.dispose_world(self, world)


func test_vanilla_weighted_selection_tables_match_source() -> void:
	var world := Helper.spawn_world(self, true)
	get_tree().current_scene = world
	_stop_world_activity(world, world.get_node("Player"))
	var sm = world.SpawnManager
	var solar := ["SolarDrakanian", "SolarSolenian", "SolarCorite", "SolarCrawltipede", "SolarSroller", "SolarDrakomireRider", "SolarDrakomire"]
	for i in solar.size():
		assert_str(sm.SelectLunarEnemyTypeForPillar("SolarPillar", i, 1)).is_equal(solar[i])
	# Corite's vanilla 50% conversion to Drakomire/Rider/Selenian/Sroller.
	assert_str(sm.SelectLunarEnemyTypeForPillar("SolarPillar", 2, 1)).is_equal("SolarCorite")
	assert_str(sm.SelectLunarEnemyTypeForPillar("SolarPillar", 2, 0)).is_equal("SolarDrakomire")
	assert_str(sm.SelectLunarEnemyTypeForPillar("SolarPillar", 2, 2)).is_equal("SolarDrakomireRider")
	assert_str(sm.SelectLunarEnemyTypeForPillar("SolarPillar", 2, 4)).is_equal("SolarSolenian")
	assert_str(sm.SelectLunarEnemyTypeForPillar("SolarPillar", 2, 6)).is_equal("SolarSroller")

	var vortex := ["Vortexian", "Vortexian", "Vortexian", "Vortexian", "VortexHornet", "VortexHornet", "VortexRifleman", "VortexRifleman", "VortexHornetQueen"]
	for i in vortex.size():
		assert_str(sm.SelectLunarEnemyTypeForPillar("VortexPillar", i, 1)).is_equal(vortex[i])
	var nebula := ["NebulaPredictor", "NebulaPredictor", "NebulaPredictor", "NebulaBeast", "NebulaBeast", "NebulaBeast", "NebulaHeadcrab", "NebulaHeadcrab", "NebulaHeadcrab", "NebulaBrain", "NebulaBrain"]
	for i in nebula.size():
		assert_str(sm.SelectLunarEnemyTypeForPillar("NebulaPillar", i, 1)).is_equal(nebula[i])
	var stardust := ["StardustStargazer", "StardustStargazer", "StardustStargazer", "StardustTwinklePopper", "StardustTwinklePopper", "StardustFlowInvader", "StardustMilkywayWeaver", "StardustCellBig"]
	for i in stardust.size():
		assert_str(sm.SelectLunarEnemyTypeForPillar("StardustPillar", i, 1)).is_equal(stardust[i])

	# SpawnLunarEnemyForPillar only selects from the pillar's own roster.
	var pillar = world.SpawnManager.SpawnBossAt("VortexPillar", world.get_node("Player").global_position + Vector3(0, 5, -8))
	await get_tree().physics_frame
	for _i in range(16):
		var enemy = sm.SpawnLunarEnemyForPillar(pillar)
		if enemy != null:
			assert_str(enemy.PillarTypeId).is_equal("VortexPillar")
			assert_bool(enemy.TypeId in vortex).is_true()
			sm.CountActiveLunarEnemies("VortexPillar", enemy.TypeId)
			enemy.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
	await Helper.dispose_world(self, world)


func test_faction_kills_deplete_pillar_shield_and_spawn_minions() -> void:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).is_true()
	_stop_world_activity(world, player)

	var pillars := {}
	for pillar_type in ["SolarPillar", "VortexPillar", "NebulaPillar", "StardustPillar"]:
		var pillar = world.SpawnManager.SpawnBossAt(pillar_type, player.global_position + Vector3(0, 8, -10))
		await get_tree().process_frame
		pillars[pillar_type] = pillar
	# Spawn + kill one representative new variant per pillar; shield must drop 1 each.
	var reps := {
		"SolarCorite": "SolarPillar",
		"Vortexian": "VortexPillar",
		"NebulaPredictor": "NebulaPillar",
		"StardustStargazer": "StardustPillar",
	}
	for type_id in reps.keys():
		var pillar_type: String = reps[type_id]
		var pillar = pillars[pillar_type]
		var before: int = pillar.ShieldStrength
		var enemy = world.SpawnManager.SpawnLunarEnemy(type_id, player.global_position + Vector3(3, 3, -6), pillar_type)
		enemy.set_physics_process(false)
		enemy.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().physics_frame
		assert_int(pillar.ShieldStrength).override_failure_message(type_id + " kill did not deplete " + pillar_type + " shield").is_equal(before - 1)

	# Star Cell Big death spawns two Mini Star Cells; Twinkle Popper spawns two Twinkles.
	for case in [["StardustCellBig", "StardustCellSmall"], ["StardustTwinklePopper", "StardustTwinkle"]]:
		var big = world.SpawnManager.SpawnLunarEnemy(case[0], player.global_position + Vector3(0, 3, -6), "StardustPillar")
		big.set_physics_process(false)
		big.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
		assert_int(big.DeathSpawnCount).override_failure_message(case[0] + " death spawn count").is_equal(2)
		var spawned := 0
		for node in get_tree().get_nodes_in_group("lunar_enemy"):
			if is_instance_valid(node) and node.TypeId == case[1] and not node.is_queued_for_deletion():
				spawned += 1
		assert_int(spawned).override_failure_message(case[0] + " did not spawn " + str(case[1])).is_greater_equal(2)
		await get_tree().process_frame

	await Helper.dispose_world(self, world)


func test_vortex_larva_transforms_into_alien_hornet() -> void:
	var world := Helper.spawn_world(self, true)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	_stop_world_activity(world, player)
	var larva = world.SpawnManager.SpawnLunarEnemy("VortexLarva", player.global_position + Vector3(1.5, 2.0, -4), "VortexPillar")
	assert_object(larva).is_not_null()
	if larva != null:
		larva.set_physics_process(true)
	await get_tree().create_timer(5.4).timeout
	await get_tree().physics_frame
	await get_tree().process_frame
	var hornets := 0
	for node in get_tree().get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and node.TypeId == "VortexHornet" and not node.is_queued_for_deletion():
			hornets += 1
	assert_int(hornets).override_failure_message("Alien Larva did not transform into Alien Hornet after 5s").is_greater_equal(1)
	await Helper.dispose_world(self, world)
