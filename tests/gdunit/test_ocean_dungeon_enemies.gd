extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ENEMIES := {
	"PinkJellyfish": {"npc": 64, "frames": 7, "hp": 70, "def": 6, "dmg": 30, "kb": 0.00, "flying": true},
	"AnglerFish": {"npc": 102, "frames": 6, "hp": 90, "def": 22, "dmg": 80, "kb": 0.00, "flying": true},
	"GreenJellyfish": {"npc": 103, "frames": 7, "hp": 120, "def": 30, "dmg": 80, "kb": 0.00, "flying": true},
	"SeaSnail": {"npc": 220, "frames": 2, "hp": 40, "def": 10, "dmg": 20, "kb": 0.00, "flying": false},
	"Squid": {"npc": 221, "frames": 8, "hp": 30, "def": 2, "dmg": 20, "kb": 0.00, "flying": true},
	"FlyingFish": {"npc": 224, "frames": 4, "hp": 20, "def": 4, "dmg": 9, "kb": 0.20, "flying": true},
	"DungeonSlime": {"npc": 71, "frames": 2, "hp": 150, "def": 7, "dmg": 30, "kb": 0.40, "flying": false},
	"RustyArmoredBonesAxe": {"npc": 269, "frames": 15, "hp": 550, "def": 34, "dmg": 70, "kb": 0.70, "flying": false},
	"RustyArmoredBonesFlail": {"npc": 270, "frames": 15, "hp": 400, "def": 50, "dmg": 55, "kb": 0.80, "flying": false},
	"RustyArmoredBonesSword": {"npc": 271, "frames": 15, "hp": 450, "def": 40, "dmg": 70, "kb": 0.75, "flying": false},
	"RustyArmoredBonesSwordNoArmor": {"npc": 272, "frames": 15, "hp": 400, "def": 28, "dmg": 75, "kb": 0.65, "flying": false},
	"BlueArmoredBones": {"npc": 273, "frames": 15, "hp": 500, "def": 50, "dmg": 45, "kb": 0.85, "flying": false},
	"BlueArmoredBonesMace": {"npc": 274, "frames": 15, "hp": 350, "def": 34, "dmg": 65, "kb": 0.60, "flying": false},
	"HellArmoredBones": {"npc": 277, "frames": 15, "hp": 400, "def": 32, "dmg": 70, "kb": 0.60, "flying": false},
	"HellArmoredBonesSpikeShield": {"npc": 278, "frames": 15, "hp": 450, "def": 48, "dmg": 65, "kb": 0.70, "flying": false},
	"DiabolistRed": {"npc": 285, "frames": 3, "hp": 200, "def": 12, "dmg": 50, "kb": 0.30, "flying": false},
	"DiabolistWhite": {"npc": 286, "frames": 3, "hp": 250, "def": 10, "dmg": 60, "kb": 0.35, "flying": false},
	"BoneLee": {"npc": 287, "frames": 16, "hp": 1000, "def": 42, "dmg": 90, "kb": 0.70, "flying": false},
	"DungeonSpirit": {"npc": 288, "frames": 3, "hp": 200, "def": 30, "dmg": 70, "kb": 0.80, "flying": true},
	"AngryBonesBig": {"npc": 294, "frames": 16, "hp": 70, "def": 6, "dmg": 34, "kb": 0.10, "flying": false},
	"AngryBonesBigMuscle": {"npc": 295, "frames": 15, "hp": 70, "def": 12, "dmg": 28, "kb": 0.30, "flying": false},
	"AngryBonesBigHelmet": {"npc": 296, "frames": 15, "hp": 120, "def": 14, "dmg": 24, "kb": 0.40, "flying": false},
	"Mummy": {"npc": 78, "frames": 16, "hp": 130, "def": 16, "dmg": 50, "kb": 0.40, "flying": false},
	"DarkMummy": {"npc": 79, "frames": 16, "hp": 180, "def": 18, "dmg": 60, "kb": 0.50, "flying": false},
	"LightMummy": {"npc": 80, "frames": 16, "hp": 200, "def": 18, "dmg": 55, "kb": 0.45, "flying": false},
	"UndeadMiner": {"npc": 44, "frames": 15, "hp": 70, "def": 9, "dmg": 22, "kb": 0.50, "flying": false},
	"DoctorBones": {"npc": 52, "frames": 3, "hp": 500, "def": 10, "dmg": 20, "kb": 0.50, "flying": false},
	"GiantBat": {"npc": 93, "frames": 4, "hp": 100, "def": 16, "dmg": 45, "kb": 0.25, "flying": true},
	"Lavabat": {"npc": 151, "frames": 4, "hp": 160, "def": 16, "dmg": 50, "kb": 0.40, "flying": true},
	"RedDevil": {"npc": 156, "frames": 5, "hp": 600, "def": 40, "dmg": 50, "kb": 0.50, "flying": true},
	"VampireBat": {"npc": 158, "frames": 4, "hp": 750, "def": 32, "dmg": 60, "kb": 0.25, "flying": true},
	"AngryTrapper": {"npc": 175, "frames": 3, "hp": 300, "def": 30, "dmg": 100, "kb": 0.75, "flying": false},
	"BlackRecluse": {"npc": 163, "frames": 8, "hp": 350, "def": 40, "dmg": 90, "kb": 0.75, "flying": false},
	"PossessedArmor": {"npc": 140, "frames": 15, "hp": 260, "def": 28, "dmg": 55, "kb": 0.60, "flying": false},
	"ZombieRaincoat": {"npc": 223, "frames": 3, "hp": 50, "def": 8, "dmg": 16, "kb": 0.55, "flying": false},
	"CorruptBunny": {"npc": 47, "frames": 7, "hp": 70, "def": 4, "dmg": 20, "kb": 0.00, "flying": false},
	"CorruptGoldfish": {"npc": 57, "frames": 6, "hp": 100, "def": 6, "dmg": 30, "kb": 0.00, "flying": false},
	"CorruptPenguin": {"npc": 168, "frames": 12, "hp": 70, "def": 4, "dmg": 20, "kb": 0.00, "flying": false},
	"CrimsonBunny": {"npc": 464, "frames": 7, "hp": 75, "def": 5, "dmg": 21, "kb": 0.00, "flying": false},
	"CrimsonGoldfish": {"npc": 465, "frames": 6, "hp": 110, "def": 7, "dmg": 31, "kb": 0.00, "flying": false},
	"CrimsonPenguin": {"npc": 470, "frames": 12, "hp": 75, "def": 5, "dmg": 21, "kb": 0.00, "flying": false},
}

const POOL_EXPECTATIONS := [
	["Ocean", false, 0, false, ["PinkJellyfish", "SeaSnail", "Squid", "FlyingFish", "Shark", "Crab"]],
	["Ocean", true, 0, false, ["PinkJellyfish", "SeaSnail", "Squid", "FlyingFish", "Shark", "Crab"]],
	["Ocean", false, 0, true, ["PinkJellyfish", "GreenJellyfish", "AnglerFish", "SeaSnail", "Squid", "FlyingFish", "Orca"]],
	["Ocean", true, 0, true, ["PinkJellyfish", "GreenJellyfish", "AnglerFish", "SeaSnail", "Squid", "FlyingFish", "Orca"]],
	["Dungeon", false, 2, false, ["DungeonSlime", "AngryBonesBig", "AngryBonesBigMuscle", "AngryBonesBigHelmet", "AngryBones", "DarkCaster", "CursedSkull"]],
	["Dungeon", true, 2, false, ["DungeonSlime", "AngryBonesBig", "AngryBonesBigMuscle", "AngryBonesBigHelmet", "AngryBones", "DarkCaster", "CursedSkull"]],
	["Dungeon", false, 2, true, ["RustyArmoredBonesAxe", "RustyArmoredBonesFlail", "RustyArmoredBonesSword", "RustyArmoredBonesSwordNoArmor", "BlueArmoredBones", "BlueArmoredBonesMace", "HellArmoredBones", "HellArmoredBonesSpikeShield", "DiabolistRed", "DiabolistWhite", "BoneLee", "DungeonSpirit", "AngryBonesBig"], true],
	["Dungeon", true, 2, true, ["RustyArmoredBonesAxe", "RustyArmoredBonesFlail", "RustyArmoredBonesSword", "RustyArmoredBonesSwordNoArmor", "BlueArmoredBones", "BlueArmoredBonesMace", "HellArmoredBones", "HellArmoredBonesSpikeShield", "DiabolistRed", "DiabolistWhite", "BoneLee", "DungeonSpirit", "AngryBonesBig"], true],
	["Forest", false, 2, false, ["UndeadMiner", "DoctorBones", "Skeleton", "CaveBat"]],
	["Forest", true, 2, false, ["UndeadMiner", "DoctorBones", "Skeleton", "CaveBat"]],
	["Forest", false, 2, true, ["PossessedArmor", "BlackRecluse", "VampireBat", "UndeadMiner", "GiantBat"]],
	["Forest", true, 2, true, ["PossessedArmor", "BlackRecluse", "VampireBat", "UndeadMiner", "GiantBat"]],
	["Desert", false, 2, true, ["Mummy", "DesertBeast", "DesertDjinn"], true],
	["Underworld", false, 3, false, ["Hellbat", "Demon", "LavaSlime"]],
	["Underworld", true, 3, false, ["Hellbat", "Demon", "LavaSlime"]],
	["Underworld", false, 3, true, ["Lavabat", "RedDevil"], false, true],
	["Underworld", true, 3, true, ["Lavabat", "RedDevil"], false, true],
	["Jungle", true, 0, false, ["DoctorBones"]],
	["Jungle", false, 2, true, ["AngryTrapper"]],
	["Jungle", true, 2, true, ["AngryTrapper", "DoctorBones"]],
	["Corruption", false, 0, false, ["CorruptBunny", "CorruptGoldfish", "CorruptPenguin"]],
	["Corruption", true, 0, false, ["CorruptBunny", "CorruptGoldfish", "CorruptPenguin"]],
	["Corruption", true, 2, true, ["DarkMummy", "CorruptBunny", "CorruptGoldfish", "CorruptPenguin"]],
	["Corruption", false, 2, true, ["DarkMummy", "CorruptBunny", "CorruptGoldfish", "CorruptPenguin"]],
	["Crimson", false, 0, false, ["CrimsonBunny", "CrimsonGoldfish", "CrimsonPenguin"]],
	["Crimson", true, 0, false, ["CrimsonBunny", "CrimsonGoldfish", "CrimsonPenguin"]],
	["Hallow", false, 2, true, ["LightMummy"]],
	["Hallow", true, 2, true, ["LightMummy"]],
	["Forest", true, 0, false, ["ZombieRaincoat"]],
]

const DROP_EXPECTATIONS := {
	"AnglerFish": ["AdhesiveBandage"],
	"RustyArmoredBonesAxe": ["AdhesiveBandage"],
	"RustyArmoredBonesFlail": ["AdhesiveBandage"],
	"RustyArmoredBonesSword": ["AdhesiveBandage"],
	"RustyArmoredBonesSwordNoArmor": ["AdhesiveBandage"],
	"BlueArmoredBones": ["ArmorPolish"],
	"BlueArmoredBonesMace": ["ArmorPolish"],
	"Mummy": ["FastClock"],
	"DarkMummy": ["Blindfold", "Megaphone"],
	"LightMummy": ["TrifoldMap"],
	"GiantBat": ["TrifoldMap"],
	"GreenJellyfish": ["Megaphone"],
	"DungeonSpirit": ["Ectoplasm"],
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
	await get_tree().process_frame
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


func test_ocean_dungeon_enemies_stats_sprites_pools_and_loot() -> void:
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

	# Spawn pool coverage: every new enemy appears in at least one pool and each
	# biome/time/depth route resolves to the expected entries.
	var union: Dictionary = {}
	for entry in POOL_EXPECTATIONS:
		var post_plantera: bool = entry.size() > 5 and bool(entry[5])
		var any_mech: bool = entry.size() > 6 and bool(entry[6])
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3]), post_plantera, any_mech))
		_pool_contains(ids, entry[4])
		for type_id in ids:
			union[str(type_id)] = true
	for type_id in ENEMIES:
		assert_bool(union.has(str(type_id))).override_failure_message(
			"Enemy is not present in any spawn pool: " + str(type_id)).is_true()
	assert_bool(Array(spawner.GetSpawnPoolEntityIds("Ocean", false, 0)).has("GreenSlime")).is_false()
	# Hardmode Dungeon roster waits for Plantera; early Hardmode keeps the classic roster.
	var early_dungeon := Array(spawner.GetSpawnPoolEntityIdsForStage("Dungeon", false, 2, true, false))
	var post_dungeon := Array(spawner.GetSpawnPoolEntityIdsForStage("Dungeon", false, 2, true, true))
	assert_bool(early_dungeon.has("Paladin")).is_false()
	assert_bool(early_dungeon.has("CursedSkull")).is_true()
	assert_bool(post_dungeon.has("Paladin")).is_true()
	# Red Devil / Lava Bat wait for Hardmode + any mechanical boss in Underworld.
	var pre_mech := Array(spawner.GetSpawnPoolEntityIdsForStage("Underworld", false, 3, true, false, false))
	var post_mech := Array(spawner.GetSpawnPoolEntityIdsForStage("Underworld", false, 3, true, false, true))
	assert_bool(pre_mech.has("RedDevil")).is_false()
	assert_bool(pre_mech.has("Lavabat")).is_false()
	assert_bool(post_mech.has("RedDevil")).is_true()
	assert_bool(post_mech.has("Lavabat")).is_true()

	# Bestiary entries for all 41 enemies, plus unlocked drop rows for immunity/dungeon drops.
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
