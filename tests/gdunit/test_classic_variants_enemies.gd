extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ENEMIES := {
	"BlueArmoredBonesNoPants": {"npc": 275, "frames": 16, "hp": 550, "def": 50, "dmg": 45, "kb": 0.85, "flying": false},
	"BlueArmoredBonesSword": {"npc": 276, "frames": 15, "hp": 500, "def": 54, "dmg": 85, "kb": 0.80, "flying": false},
	"HellArmoredBonesMace": {"npc": 279, "frames": 15, "hp": 500, "def": 54, "dmg": 40, "kb": 0.80, "flying": false},
	"HellArmoredBonesSword": {"npc": 280, "frames": 15, "hp": 500, "def": 34, "dmg": 75, "kb": 0.60, "flying": false},
	"RaggedCasterOpenCoat": {"npc": 282, "frames": 3, "hp": 450, "def": 28, "dmg": 35, "kb": 0.50, "flying": false},
	"NecromancerArmored": {"npc": 284, "frames": 3, "hp": 450, "def": 24, "dmg": 35, "kb": 0.50, "flying": false},
	"CorruptSlime": {"npc": 81, "frames": 2, "hp": 170, "def": 20, "dmg": 55, "kb": 0.00, "flying": false},
	"Arapaima": {"npc": 157, "frames": 6, "hp": 200, "def": 30, "dmg": 75, "kb": 0.00, "flying": true},
	"Tim": {"npc": 45, "frames": 3, "hp": 200, "def": 4, "dmg": 20, "kb": 0.40, "flying": false},
	"LostGirl": {"npc": 195, "frames": 7, "hp": 250, "def": 30, "dmg": 10, "kb": 0.50, "flying": false},
	"Nymph": {"npc": 196, "frames": 14, "hp": 300, "def": 16, "dmg": 35, "kb": 0.60, "flying": false},
	"AngryNimbus": {"npc": 250, "frames": 4, "hp": 300, "def": 24, "dmg": 50, "kb": 0.70, "flying": true},
	"CochinealBeetle": {"npc": 217, "frames": 2, "hp": 40, "def": 10, "dmg": 20, "kb": 0.00, "flying": false},
	"CyanBeetle": {"npc": 218, "frames": 2, "hp": 40, "def": 10, "dmg": 20, "kb": 0.00, "flying": false},
	"LacBeetle": {"npc": 219, "frames": 2, "hp": 40, "def": 10, "dmg": 20, "kb": 0.00, "flying": false},
	"HornetFatty": {"npc": 231, "frames": 3, "hp": 50, "def": 16, "dmg": 22, "kb": 0.70, "flying": true},
	"HornetHoney": {"npc": 232, "frames": 3, "hp": 42, "def": 12, "dmg": 28, "kb": 0.40, "flying": true},
	"HornetLeafy": {"npc": 233, "frames": 3, "hp": 38, "def": 14, "dmg": 30, "kb": 0.55, "flying": true},
	"HornetSpikey": {"npc": 234, "frames": 3, "hp": 42, "def": 6, "dmg": 32, "kb": 0.45, "flying": true},
	"HornetStingy": {"npc": 235, "frames": 3, "hp": 38, "def": 4, "dmg": 34, "kb": 0.40, "flying": true},
	"JungleCreeperWall": {"npc": 237, "frames": 4, "hp": 400, "def": 28, "dmg": 100, "kb": 0.75, "flying": true},
	"BlackRecluseWall": {"npc": 238, "frames": 4, "hp": 350, "def": 40, "dmg": 100, "kb": 0.75, "flying": true},
	"BloodFeeder": {"npc": 241, "frames": 6, "hp": 150, "def": 20, "dmg": 50, "kb": 0.00, "flying": true},
	"BloodJelly": {"npc": 242, "frames": 7, "hp": 150, "def": 20, "dmg": 75, "kb": 0.00, "flying": true},
	"LihzahrdCrawler": {"npc": 199, "frames": 8, "hp": 400, "def": 30, "dmg": 60, "kb": 1.00, "flying": false},
	"BeeSmall": {"npc": 211, "frames": 4, "hp": 10, "def": 2, "dmg": 15, "kb": 0.50, "flying": true},
	"BaldZombie": {"npc": 132, "frames": 3, "hp": 40, "def": 5, "dmg": 15, "kb": 0.50, "flying": false},
	"FemaleZombie": {"npc": 200, "frames": 3, "hp": 38, "def": 4, "dmg": 12, "kb": 0.40, "flying": false},
	"PincushionZombie": {"npc": 186, "frames": 3, "hp": 50, "def": 8, "dmg": 16, "kb": 0.55, "flying": false},
	"SlimedZombie": {"npc": 187, "frames": 3, "hp": 40, "def": 6, "dmg": 13, "kb": 0.45, "flying": false},
	"SwampZombie": {"npc": 188, "frames": 3, "hp": 45, "def": 8, "dmg": 13, "kb": 0.55, "flying": false},
	"TwiggyZombie": {"npc": 189, "frames": 3, "hp": 45, "def": 4, "dmg": 16, "kb": 0.45, "flying": false},
	"ZombieDoctor": {"npc": 319, "frames": 3, "hp": 40, "def": 6, "dmg": 20, "kb": 0.40, "flying": false},
	"ZombieSuperman": {"npc": 320, "frames": 3, "hp": 60, "def": 8, "dmg": 15, "kb": 0.50, "flying": false},
	"ZombiePixie": {"npc": 321, "frames": 3, "hp": 34, "def": 14, "dmg": 20, "kb": 0.70, "flying": false},
	"ZombieXmas": {"npc": 331, "frames": 3, "hp": 45, "def": 6, "dmg": 14, "kb": 0.50, "flying": false},
	"ZombieSweater": {"npc": 332, "frames": 3, "hp": 45, "def": 6, "dmg": 14, "kb": 0.50, "flying": false},
	"ZombieEskimo": {"npc": 161, "frames": 3, "hp": 50, "def": 8, "dmg": 16, "kb": 0.55, "flying": false},
	"ArmedZombieEskimo": {"npc": 431, "frames": 7, "hp": 50, "def": 8, "dmg": 16, "kb": 0.55, "flying": false},
	"HeadacheSkeleton": {"npc": 201, "frames": 15, "hp": 55, "def": 12, "dmg": 20, "kb": 0.50, "flying": false},
	"MisassembledSkeleton": {"npc": 202, "frames": 15, "hp": 65, "def": 8, "dmg": 18, "kb": 0.50, "flying": false},
	"PantlessSkeleton": {"npc": 203, "frames": 16, "hp": 60, "def": 8, "dmg": 22, "kb": 0.50, "flying": false},
	"SkeletonTopHat": {"npc": 322, "frames": 16, "hp": 115, "def": 0, "dmg": 23, "kb": 0.35, "flying": false},
	"SkeletonAstonaut": {"npc": 323, "frames": 15, "hp": 65, "def": 10, "dmg": 18, "kb": 0.50, "flying": false},
	"SkeletonAlien": {"npc": 324, "frames": 16, "hp": 70, "def": 10, "dmg": 22, "kb": 0.60, "flying": false},
	"BoneThrowingSkeleton2": {"npc": 450, "frames": 19, "hp": 55, "def": 12, "dmg": 20, "kb": 0.50, "flying": false},
	"BoneThrowingSkeleton3": {"npc": 451, "frames": 19, "hp": 65, "def": 8, "dmg": 18, "kb": 0.50, "flying": false},
	"BoneThrowingSkeleton4": {"npc": 452, "frames": 20, "hp": 60, "def": 8, "dmg": 22, "kb": 0.50, "flying": false},
	"CataractEye": {"npc": 190, "frames": 2, "hp": 65, "def": 4, "dmg": 18, "kb": 0.30, "flying": true},
	"SleepyEye": {"npc": 191, "frames": 2, "hp": 60, "def": 2, "dmg": 16, "kb": 0.15, "flying": true},
	"DialatedEye": {"npc": 192, "frames": 2, "hp": 50, "def": 2, "dmg": 18, "kb": 0.20, "flying": true},
	"GreenEye": {"npc": 193, "frames": 2, "hp": 60, "def": 0, "dmg": 20, "kb": 0.20, "flying": true},
	"PurpleEye": {"npc": 194, "frames": 2, "hp": 60, "def": 4, "dmg": 14, "kb": 0.20, "flying": true},
	"DemonEyeOwl": {"npc": 317, "frames": 2, "hp": 75, "def": 6, "dmg": 16, "kb": 0.30, "flying": true},
	"DemonEyeSpaceship": {"npc": 318, "frames": 2, "hp": 60, "def": 4, "dmg": 20, "kb": 0.35, "flying": true},
}

const NON_NATURAL_POOL_TYPES := ["BeeSmall"]

const DUNGEON_VARIANTS := [
	"BlueArmoredBonesNoPants", "BlueArmoredBonesSword", "HellArmoredBonesMace",
	"HellArmoredBonesSword", "RaggedCasterOpenCoat", "NecromancerArmored",
]
const CAVERN_VARIANTS := [
	"Tim", "LostGirl", "Nymph", "CochinealBeetle", "CyanBeetle", "LacBeetle",
	"HeadacheSkeleton", "MisassembledSkeleton", "PantlessSkeleton",
	"SkeletonTopHat", "SkeletonAstonaut", "SkeletonAlien", "BoneThrowingSkeleton2",
	"BoneThrowingSkeleton3", "BoneThrowingSkeleton4",
]
const FOREST_NIGHT_VARIANTS := [
	"CataractEye", "SleepyEye", "DialatedEye", "GreenEye", "PurpleEye",
	"DemonEyeOwl", "DemonEyeSpaceship", "BaldZombie", "FemaleZombie", "PincushionZombie",
	"SlimedZombie", "SwampZombie", "TwiggyZombie", "ZombieDoctor", "ZombieSuperman",
	"ZombiePixie", "ZombieXmas", "ZombieSweater",
]
const JUNGLE_CAVERN_VARIANTS := [
	"HornetFatty", "HornetHoney", "HornetLeafy", "HornetSpikey", "HornetStingy",
]
const JUNGLE_CAVERN_HARD_VARIANTS := [
	"HornetFatty", "HornetHoney", "HornetLeafy", "HornetSpikey", "HornetStingy",
	"JungleCreeperWall",
]

const POOL_EXPECTATIONS := [
	["Dungeon", false, 2, true, DUNGEON_VARIANTS, true],
	["Dungeon", true, 2, true, DUNGEON_VARIANTS, true],
	["Forest", false, 2, false, CAVERN_VARIANTS],
	["Forest", true, 2, false, CAVERN_VARIANTS],
	["Forest", false, 2, true, ["BlackRecluseWall"]],
	["Forest", true, 2, true, ["BlackRecluseWall"]],
	["Forest", true, 0, false, FOREST_NIGHT_VARIANTS],
	["Forest", true, 0, true, ["AngryNimbus", "Werewolf", "WanderingEye"]],
	["Snow", false, 0, false, ["ZombieEskimo", "ArmedZombieEskimo"]],
	["Snow", true, 0, false, ["ZombieEskimo", "ArmedZombieEskimo"]],
	["Jungle", false, 0, true, ["Arapaima"]],
	["Jungle", true, 0, true, ["Arapaima"]],
	["Jungle", false, 2, false, JUNGLE_CAVERN_VARIANTS],
	["Jungle", true, 2, false, JUNGLE_CAVERN_VARIANTS],
	["Jungle", false, 2, true, JUNGLE_CAVERN_HARD_VARIANTS],
	["Jungle", true, 2, true, JUNGLE_CAVERN_HARD_VARIANTS],
	["Corruption", false, 0, true, ["CorruptSlime"]],
	["Corruption", true, 0, true, ["CorruptSlime"]],
	["Crimson", false, 2, true, ["BloodFeeder", "BloodJelly"]],
	["Crimson", true, 2, true, ["BloodFeeder", "BloodJelly"]],
	["Temple", false, 2, true, ["LihzahrdCrawler"]],
	["Temple", true, 2, true, ["LihzahrdCrawler"]],
]

const DROP_EXPECTATIONS := {
	"CorruptSlime": ["Blindfold"],
	"HornetFatty": ["Stinger", "Bezoar"],
	"HornetHoney": ["Stinger", "Bezoar"],
	"HornetLeafy": ["Stinger", "Bezoar"],
	"HornetSpikey": ["Stinger", "Bezoar"],
	"HornetStingy": ["Stinger", "Bezoar"],
	"BlueArmoredBonesNoPants": ["ArmorPolish"],
	"BlueArmoredBonesSword": ["ArmorPolish"],
	"BlackRecluseWall": ["SpiderFang"],
	"Tim": ["WizardHat"],
	"PincushionZombie": ["WoodenArrow"],
	"ZombieEskimo": ["EskimoHood", "EskimoCoat", "EskimoPants"],
	"ArmedZombieEskimo": ["EskimoHood", "EskimoCoat", "EskimoPants"],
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


func test_classic_variants_stats_sprites_pools_and_immunity_drops() -> void:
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

	# Spawn pool coverage across all new variant routes.
	var union: Dictionary = {}
	for entry in POOL_EXPECTATIONS:
		var post_plantera: bool = entry.size() > 5 and bool(entry[5])
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3]), post_plantera))
		_pool_contains(ids, entry[4])
		for type_id in ids:
			union[str(type_id)] = true
	for type_id in ENEMIES:
		if str(type_id) in NON_NATURAL_POOL_TYPES:
			continue
		assert_bool(union.has(str(type_id))).override_failure_message(
			"Enemy is not present in any spawn pool: " + str(type_id)).is_true()

	# Bestiary entries/icons for all 55 and unlocked drop rows for immunity/rare drops.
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
