extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ENEMIES := {
	"Slimer": {"npc": 121, "frames": 4, "hp": 60, "def": 20, "dmg": 45, "kb": 0.20, "flying": true},
	"HoppinJack": {"npc": 304, "frames": 2, "hp": 175, "def": 20, "dmg": 80, "kb": 0.50, "flying": false},
	"Ghost": {"npc": 316, "frames": 4, "hp": 50, "def": 4, "dmg": 15, "kb": 0.50, "flying": true},
	"Sharkron": {"npc": 372, "frames": 4, "hp": 100, "def": 100, "dmg": 100, "kb": 1.00, "flying": true},
	"Sharkron2": {"npc": 373, "frames": 4, "hp": 100, "def": 100, "dmg": 120, "kb": 1.00, "flying": true},
	"ChatteringTeethBomb": {"npc": 378, "frames": 4, "hp": 200, "def": 30, "dmg": 120, "kb": 0.50, "flying": false},
	"CultistArcherBlue": {"npc": 379, "frames": 12, "hp": 210, "def": 14, "dmg": 45, "kb": 0.45, "flying": false},
	"CultistArcherWhite": {"npc": 380, "frames": 12, "hp": 210, "def": 14, "dmg": 45, "kb": 0.45, "flying": false},
	"CultistDevote": {"npc": 438, "frames": 4, "hp": 400, "def": 0, "dmg": 0, "kb": 1.00, "flying": false},
	"MothronEgg": {"npc": 478, "frames": 1, "hp": 200, "def": 30, "dmg": 0, "kb": 0.30, "flying": false},
	"MothronSpawn": {"npc": 479, "frames": 3, "hp": 700, "def": 14, "dmg": 50, "kb": 0.70, "flying": true},
	"AncientCultistSquidhead": {"npc": 521, "frames": 4, "hp": 2000, "def": 30, "dmg": 90, "kb": 1.00, "flying": true},
	"BoundTownSlimeOld": {"npc": 685, "frames": 1, "hp": 250, "def": 10, "dmg": 0, "kb": 0.70, "flying": false},
	"BoundTownSlimePurple": {"npc": 686, "frames": 1, "hp": 1, "def": 0, "dmg": 0, "kb": 0.70, "flying": true},
	"StatueMimic": {"npc": 690, "frames": 1, "hp": 400, "def": 10, "dmg": 40, "kb": 1.00, "flying": false},
	"WaterBoltMimic": {"npc": 694, "frames": 30, "hp": 60, "def": 4, "dmg": 20, "kb": 0.80, "flying": true},
}

const NATURAL_POOL_EXPECTATIONS := [
	["Forest", false, 0, false, ["BoundTownSlimePurple"]],
	["Graveyard", true, 0, true, ["HoppinJack", "Ghost"]],
	["Corruption", false, 0, true, ["Slimer"]],
	["Corruption", true, 0, true, ["Slimer"]],
	["Dungeon", false, 2, false, ["WaterBoltMimic"]],
	["Dungeon", true, 2, false, ["WaterBoltMimic"]],
]

const NON_NATURAL_POOL_TYPES := [
	"ChatteringTeethBomb", "Sharkron", "Sharkron2", "CultistArcherBlue",
	"CultistArcherWhite", "CultistDevote", "MothronEgg", "MothronSpawn",
	"AncientCultistSquidhead", "BoundTownSlimeOld", "StatueMimic",
]

func _reset_test_world_state() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)

func _spawn_world() -> Array:
	_reset_test_world_state()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(8.0, 1.0, 8.0))
	# Freeze immediately: CultistDevote 438 has no bound Tablet when spawned
	# standalone and dies on its first AI_083 tick (vanilla master index -1).
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			if node.has_node("Ai"): node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			return node
	return null

func _pool_contains(ids: Array, expected: Array) -> void:
	for type_id in expected:
		assert_bool(ids.has(str(type_id))).override_failure_message("Spawn pool missing %s (has %s)" % [str(type_id), str(ids)]).is_true()

func test_event_special_enemies_stats_sprites_pools_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	for type_id in ENEMIES:
		var expected: Dictionary = ENEMIES[type_id]
		var enemy: Node = await _spawn_enemy(world, player, type_id)
		assert_object(enemy).override_failure_message("Failed to spawn " + str(type_id)).is_not_null()
		if enemy == null: continue
		var health = enemy.get_node("Health")
		assert_int(int(health.MaxHealth)).override_failure_message("%s MaxHealth" % type_id).is_equal(int(expected["hp"]))
		assert_int(int(health.Defense)).override_failure_message("%s Defense" % type_id).is_equal(int(expected["def"]))
		assert_int(int(enemy.ContactDamage)).override_failure_message("%s ContactDamage" % type_id).is_equal(int(expected["dmg"]))
		assert_bool(bool(enemy.IsFlying)).override_failure_message("%s IsFlying" % type_id).is_equal(bool(expected["flying"]))
		assert_float(float(health.KnockbackResistance)).override_failure_message("%s KnockbackResistance" % type_id).is_equal_approx(float(expected["kb"]), 0.001)
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message("%s sprite" % type_id).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).override_failure_message("%s SpriteName" % type_id).is_equal("NPC_%d" % int(expected["npc"]))
			assert_int(int(sprite.TotalFrames)).override_failure_message("%s frames" % type_id).is_equal(int(expected["frames"]))
		var key := "NPCs.NPCName." + str(type_id)
		assert_bool(str(TranslationServer.translate(key)) != key).override_failure_message("Name key " + str(type_id)).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/NPC_%d.png" % int(expected["npc"]))).is_true()
		world.WorldEvents.RecordBestiaryKill(str(type_id))
		assert_int(int(world.WorldEvents.GetBestiaryKillCount(str(type_id)))).is_equal(1)
		enemy.queue_free()
		await get_tree().process_frame
	var union: Dictionary = {}
	for entry in NATURAL_POOL_EXPECTATIONS:
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3])))
		_pool_contains(ids, entry[4])
		for t in ids: union[str(t)] = true
	# Event/ritual/graveyard-gated enemies must not leak into generic ambient pools.
	for entry in [
		["Forest", true, 0, false], ["Ocean", false, 0, true],
		["Dungeon", false, 2, false], ["Dungeon", false, 2, true],
		["Forest", false, 2, false], ["Forest", true, 2, false],
	]:
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3])))
		for type_id in NON_NATURAL_POOL_TYPES:
			assert_bool(ids.has(str(type_id))).override_failure_message(
				"%s must not be in ambient pool %s" % [str(type_id), str(entry)]).is_false()
	# BoundTownSlimePurple remains a rare natural surface spawn.
	assert_bool(union.has("BoundTownSlimePurple")).is_true()
	# Ghost/HoppinJack are valid graveyard hardmode spawns.
	var ui = world.get_node("MainGameUI")
	for _i in range(50): world.WorldEvents.RecordBestiaryKill("Slimer")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	for type_id in ENEMIES:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message("Bestiary missing " + str(type_id)).is_not_null()
		if entry == null: continue
		var icon: TextureRect = entry.get_node_or_null("Icon")
		var atlas := icon.texture as AtlasTexture if icon != null else null
		if atlas != null:
			assert_str(atlas.atlas.resource_path.get_file()).override_failure_message("Atlas mismatch " + str(type_id)).is_equal("NPC_%d.png" % int(ENEMIES[type_id]["npc"]))
	var entry = ui.find_child("Entry_Slimer", true, false)
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if entry != null:
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children(): found[str(row.get_meta("item_id", ""))] = true
		assert_bool(found.has("Gel")).override_failure_message("Slimer drop rows should include Gel").is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
