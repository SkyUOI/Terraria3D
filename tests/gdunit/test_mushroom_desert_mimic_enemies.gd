extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ENEMIES := {
	"ZombieMushroom": {"npc": 254, "frames": 3, "hp": 180, "def": 10, "dmg": 40, "kb": 0.60, "flying": false},
	"ZombieMushroomHat": {"npc": 255, "frames": 3, "hp": 220, "def": 16, "dmg": 38, "kb": 0.70, "flying": false},
	"GiantFungiBulb": {"npc": 260, "frames": 2, "hp": 300, "def": 20, "dmg": 70, "kb": 1.00, "flying": false},
	"FungiSpore": {"npc": 261, "frames": 1, "hp": 1, "def": 0, "dmg": 80, "kb": 1.00, "flying": true},
	"Spore": {"npc": 265, "frames": 1, "hp": 1, "def": 0, "dmg": 70, "kb": 1.00, "flying": true},
	"WalkingAntlion": {"npc": 580, "frames": 6, "hp": 80, "def": 10, "dmg": 25, "kb": 0.50, "flying": false},
	"FlyingAntlion": {"npc": 581, "frames": 9, "hp": 60, "def": 8, "dmg": 29, "kb": 0.50, "flying": true},
	"LarvaeAntlion": {"npc": 582, "frames": 6, "hp": 30, "def": 2, "dmg": 10, "kb": 0.25, "flying": false},
	"GiantWalkingAntlion": {"npc": 508, "frames": 6, "hp": 110, "def": 16, "dmg": 38, "kb": 0.60, "flying": false},
	"GiantFlyingAntlion": {"npc": 509, "frames": 9, "hp": 90, "def": 12, "dmg": 34, "kb": 0.70, "flying": true},
	"DesertGhoul": {"npc": 524, "frames": 8, "hp": 180, "def": 26, "dmg": 50, "kb": 0.40, "flying": false},
	"DesertGhoulCorruption": {"npc": 525, "frames": 8, "hp": 250, "def": 30, "dmg": 60, "kb": 0.50, "flying": false},
	"DesertGhoulCrimson": {"npc": 526, "frames": 8, "hp": 220, "def": 32, "dmg": 64, "kb": 0.50, "flying": false},
	"DesertGhoulHallow": {"npc": 527, "frames": 8, "hp": 300, "def": 32, "dmg": 54, "kb": 0.60, "flying": false},
	"DesertLamiaLight": {"npc": 528, "frames": 9, "hp": 350, "def": 28, "dmg": 52, "kb": 0.65, "flying": false},
	"DesertLamiaDark": {"npc": 529, "frames": 9, "hp": 350, "def": 28, "dmg": 52, "kb": 0.65, "flying": false},
	"DesertScorpionWalk": {"npc": 530, "frames": 5, "hp": 320, "def": 24, "dmg": 66, "kb": 0.50, "flying": false},
	"DesertScorpionWall": {"npc": 531, "frames": 4, "hp": 320, "def": 24, "dmg": 66, "kb": 0.50, "flying": true},
	"BigMimicCorruption": {"npc": 473, "frames": 14, "hp": 3500, "def": 34, "dmg": 90, "kb": 0.90, "flying": false},
	"BigMimicCrimson": {"npc": 474, "frames": 14, "hp": 3500, "def": 34, "dmg": 90, "kb": 0.90, "flying": false},
	"BigMimicHallow": {"npc": 475, "frames": 14, "hp": 3500, "def": 34, "dmg": 90, "kb": 0.90, "flying": false},
	"BigMimicJungle": {"npc": 476, "frames": 14, "hp": 3500, "def": 34, "dmg": 90, "kb": 0.90, "flying": false},
	"Crawdad": {"npc": 494, "frames": 8, "hp": 50, "def": 6, "dmg": 28, "kb": 0.00, "flying": false},
	"Crawdad2": {"npc": 495, "frames": 8, "hp": 50, "def": 6, "dmg": 28, "kb": 0.00, "flying": false},
	"GiantShelly": {"npc": 496, "frames": 12, "hp": 50, "def": 12, "dmg": 16, "kb": 0.25, "flying": false},
	"GiantShelly2": {"npc": 497, "frames": 12, "hp": 50, "def": 12, "dmg": 16, "kb": 0.25, "flying": false},
	"Salamander": {"npc": 498, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Salamander2": {"npc": 499, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Salamander3": {"npc": 500, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Salamander4": {"npc": 501, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Salamander5": {"npc": 502, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Salamander6": {"npc": 503, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Salamander7": {"npc": 504, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Salamander8": {"npc": 505, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Salamander9": {"npc": 506, "frames": 11, "hp": 65, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
}

const DESERT_NORMAL := [
	"WalkingAntlion", "FlyingAntlion", "LarvaeAntlion", "Crawdad", "Crawdad2",
	"GiantShelly", "GiantShelly2", "Salamander", "Salamander2", "Salamander3",
	"Salamander4", "Salamander5", "Salamander6", "Salamander7", "Salamander8", "Salamander9",
]
const DESERT_HARDMODE := [
	"GiantWalkingAntlion", "GiantFlyingAntlion", "DesertGhoul", "DesertGhoulCorruption",
	"DesertGhoulCrimson", "DesertGhoulHallow", "DesertLamiaLight", "DesertLamiaDark",
	"DesertScorpionWalk", "DesertScorpionWall",
]
const MUSHROOM_NORMAL := ["ZombieMushroom", "ZombieMushroomHat"]
const MUSHROOM_ALL := ["ZombieMushroom", "ZombieMushroomHat", "GiantFungiBulb"]
const NON_NATURAL_POOL_TYPES := ["FungiSpore", "Spore"]

const POOL_EXPECTATIONS := [
	["Desert", false, 2, false, DESERT_NORMAL],
	["Desert", true, 2, false, DESERT_NORMAL],
	["Desert", false, 2, true, DESERT_HARDMODE],
	["Desert", true, 2, true, DESERT_HARDMODE],
	["Mushroom", false, 0, false, MUSHROOM_NORMAL],
	["Mushroom", true, 0, false, MUSHROOM_NORMAL],
	["Mushroom", false, 0, true, MUSHROOM_ALL],
	["Mushroom", true, 0, true, MUSHROOM_ALL],
	["Mushroom", false, 2, true, MUSHROOM_ALL],
	["Mushroom", true, 2, true, MUSHROOM_ALL],
	["Corruption", false, 2, true, ["BigMimicCorruption"]],
	["Corruption", true, 2, true, ["BigMimicCorruption"]],
	["Crimson", false, 2, true, ["BigMimicCrimson"]],
	["Crimson", true, 2, true, ["BigMimicCrimson"]],
	["Hallow", false, 2, true, ["BigMimicHallow"]],
	["Hallow", true, 2, true, ["BigMimicHallow"]],
	["Jungle", false, 2, true, ["BigMimicJungle"]],
	["Jungle", true, 2, true, ["BigMimicJungle"]],
]

const DROP_EXPECTATIONS := {
	"WalkingAntlion": ["AntlionMandible"],
	"FlyingAntlion": ["AntlionMandible"],
	"LarvaeAntlion": ["AntlionMandible"],
	"GiantWalkingAntlion": ["AntlionMandible"],
	"GiantFlyingAntlion": ["AntlionMandible"],
	"DesertGhoulCorruption": ["CursedFlame"],
	"DesertGhoulCrimson": ["Ichor"],
	"BigMimicJungle": ["GelBalloon"],
}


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
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(8.0, 1.0, 8.0))
	# Freeze immediately so wall forms with LocalAi1==0 in open air do not
	# reverse-transform to their ground form before we inspect stats/sprites.
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			if node.has_node("Ai"):
				node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			return node
	return null


func _pool_contains(ids: Array, expected: Array) -> void:
	for type_id in expected:
		assert_bool(ids.has(str(type_id))).override_failure_message(
			"Spawn pool missing %s (has %s)" % [str(type_id), str(ids)]).is_true()


func test_mushroom_desert_mimic_enemies_stats_sprites_pools_and_loot() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager

	# EntityRegistry stats, vanilla sprites/frame counts, localization and kill tracking.
	for type_id in ENEMIES:
		var expected: Dictionary = ENEMIES[type_id]
		var enemy: Node = await _spawn_enemy(world, player, type_id)
		assert_object(enemy).override_failure_message("Failed to spawn " + str(type_id)).is_not_null()
		if enemy == null:
			continue
		var health = enemy.get_node("Health")
		assert_int(int(health.MaxHealth)).override_failure_message(
			"%s MaxHealth" % type_id).is_equal(int(expected["hp"]))
		assert_int(int(health.CurrentHealth)).override_failure_message(
			"%s CurrentHealth" % type_id).is_equal(int(expected["hp"]))
		assert_int(int(health.Defense)).override_failure_message(
			"%s Defense" % type_id).is_equal(int(expected["def"]))
		assert_int(int(enemy.ContactDamage)).override_failure_message(
			"%s ContactDamage" % type_id).is_equal(int(expected["dmg"]))
		assert_bool(bool(enemy.IsFlying)).override_failure_message(
			"%s IsFlying" % type_id).is_equal(bool(expected["flying"]))
		assert_float(float(health.KnockbackResistance)).override_failure_message(
			"%s KnockbackResistance" % type_id).is_equal_approx(float(expected["kb"]), 0.001)
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message(
			"%s should use HD-2D goblin template" % type_id).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).override_failure_message(
				"%s SpriteName" % type_id).is_equal("NPC_%d" % int(expected["npc"]))
			assert_int(int(sprite.TotalFrames)).override_failure_message(
				"%s TotalFrames" % type_id).is_equal(int(expected["frames"]))
			assert_int(int(sprite.WalkFrameCount)).override_failure_message(
				"%s WalkFrameCount" % type_id).is_equal(int(expected["frames"]) - 1)
			assert_float(float(sprite.PixelWorldSize)).is_greater(0.0)
		var name_key := "NPCs.NPCName." + str(type_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty()).override_failure_message(
			"Missing vanilla NPC name key for " + str(type_id)).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/NPC_%d.png" % int(expected["npc"]))
			).override_failure_message("Missing NPC sprite " + str(type_id)).is_true()
		world.WorldEvents.RecordBestiaryKill(str(type_id))
		assert_int(int(world.WorldEvents.GetBestiaryKillCount(str(type_id)))).is_equal(1)
		enemy.queue_free()
		await get_tree().process_frame

	# Spawn pool coverage: each desert, mushroom and mimic route resolves correctly.
	var union: Dictionary = {}
	for entry in POOL_EXPECTATIONS:
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForMode(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3])))
		_pool_contains(ids, entry[4])
		for type_id in ids:
			union[str(type_id)] = true
	for type_id in ENEMIES:
		if str(type_id) in NON_NATURAL_POOL_TYPES:
			continue
		assert_bool(union.has(str(type_id))).override_failure_message(
			"Enemy is not present in any spawn pool: " + str(type_id)).is_true()
	# Desert Cavern pools must not leak into surface Desert day pools.
	assert_bool(Array(spawner.GetSpawnPoolEntityIds("Desert", false, 0)).has("WalkingAntlion")).is_false()

	# Bestiary entries and icons for all 35 enemies, plus unlocked drop rows.
	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	for type_id in ENEMIES:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message(
			"Bestiary missing entry " + str(type_id)).is_not_null()
		if entry == null:
			continue
		var icon: TextureRect = entry.get_node_or_null("Icon")
		assert_object(icon).is_not_null()
		var atlas := icon.texture as AtlasTexture
		assert_object(atlas).override_failure_message(
			"Bestiary icon is not an atlas for " + str(type_id)).is_not_null()
		if atlas != null:
			assert_str(atlas.atlas.resource_path.get_file()).override_failure_message(
				"Bestiary icon atlas mismatch for " + str(type_id)).is_equal(
					"NPC_%d.png" % int(ENEMIES[type_id]["npc"]))
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in DROP_EXPECTATIONS:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children():
				found[str(row.get_meta("item_id", ""))] = true
		for item_id in DROP_EXPECTATIONS[type_id]:
			assert_bool(found.has(str(item_id))).override_failure_message(
				"Bestiary drop row missing %s for %s (has %s)" % [
					str(item_id), str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
