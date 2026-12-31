extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla NPC.cs SetDefaults (health/defense/contact damage/knockBackResist)
# and Main.npcFrameCount for the 31-enemy Overworld/Underground batch.
# Knockback resistance is stored as 1 - vanilla knockBackResist.
const ENEMIES := {
	"GoblinScout": {"npc": 73, "frames": 16, "hp": 80, "def": 6, "dmg": 20, "kb": 0.3, "flying": false},
	"Antlion": {"npc": 69, "frames": 5, "hp": 45, "def": 6, "dmg": 10, "kb": 1.0, "flying": false},
	"Vulture": {"npc": 61, "frames": 6, "hp": 40, "def": 4, "dmg": 15, "kb": 0.2, "flying": true},
	"ManEater": {"npc": 43, "frames": 3, "hp": 110, "def": 10, "dmg": 34, "kb": 1.0, "flying": false},
	"Snatcher": {"npc": 56, "frames": 3, "hp": 60, "def": 10, "dmg": 25, "kb": 1.0, "flying": false},
	"JungleBat": {"npc": 51, "frames": 5, "hp": 34, "def": 4, "dmg": 20, "kb": 0.2, "flying": true},
	"SpikedJungleSlime": {"npc": 204, "frames": 2, "hp": 65, "def": 8, "dmg": 28, "kb": 0.0, "flying": false},
	"ToxicSludge": {"npc": 141, "frames": 3, "hp": 150, "def": 18, "dmg": 50, "kb": 0.0, "flying": false},
	"IceSlime": {"npc": 147, "frames": 2, "hp": 30, "def": 4, "dmg": 8, "kb": 0.0, "flying": false},
	"SpikedIceSlime": {"npc": 184, "frames": 2, "hp": 60, "def": 8, "dmg": 12, "kb": 0.0, "flying": false},
	"IceBat": {"npc": 150, "frames": 4, "hp": 30, "def": 6, "dmg": 18, "kb": 0.2, "flying": true},
	"SnowFlinx": {"npc": 185, "frames": 12, "hp": 70, "def": 12, "dmg": 26, "kb": 0.0, "flying": false},
	"Wolf": {"npc": 155, "frames": 13, "hp": 300, "def": 30, "dmg": 65, "kb": 0.7, "flying": false},
	"ArmoredViking": {"npc": 197, "frames": 15, "hp": 280, "def": 28, "dmg": 50, "kb": 0.55, "flying": false},
	"IcyMerman": {"npc": 206, "frames": 20, "hp": 280, "def": 30, "dmg": 60, "kb": 0.5, "flying": false},
	"Corruptor": {"npc": 94, "frames": 3, "hp": 230, "def": 32, "dmg": 60, "kb": 0.45, "flying": true},
	"Clinger": {"npc": 101, "frames": 5, "hp": 320, "def": 30, "dmg": 70, "kb": 0.8, "flying": true},
	"Herpling": {"npc": 174, "frames": 5, "hp": 220, "def": 26, "dmg": 65, "kb": 0.7, "flying": false},
	"FaceMonster": {"npc": 181, "frames": 16, "hp": 70, "def": 10, "dmg": 25, "kb": 0.6, "flying": false},
	"FloatyGross": {"npc": 182, "frames": 5, "hp": 240, "def": 18, "dmg": 65, "kb": 0.3, "flying": true},
	"Crimslime": {"npc": 183, "frames": 2, "hp": 200, "def": 26, "dmg": 60, "kb": 0.0, "flying": false},
	"BloodCrawler": {"npc": 239, "frames": 5, "hp": 60, "def": 8, "dmg": 30, "kb": 0.5, "flying": false},
	"RainbowSlime": {"npc": 244, "frames": 4, "hp": 400, "def": 26, "dmg": 85, "kb": 0.7, "flying": false},
	"MotherSlime": {"npc": 16, "frames": 2, "hp": 90, "def": 7, "dmg": 20, "kb": 0.4, "flying": false},
	"AngryBones": {"npc": 31, "frames": 15, "hp": 80, "def": 8, "dmg": 26, "kb": 0.2, "flying": false},
	"DarkCaster": {"npc": 32, "frames": 6, "hp": 50, "def": 2, "dmg": 20, "kb": 0.4, "flying": false},
	"CursedSkull": {"npc": 34, "frames": 3, "hp": 40, "def": 6, "dmg": 35, "kb": 0.8, "flying": true},
	"SkeletonArcher": {"npc": 110, "frames": 20, "hp": 210, "def": 14, "dmg": 45, "kb": 0.45, "flying": false},
	"LavaSlime": {"npc": 59, "frames": 2, "hp": 50, "def": 10, "dmg": 15, "kb": 0.0, "flying": false},
	"Hellbat": {"npc": 60, "frames": 5, "hp": 46, "def": 8, "dmg": 35, "kb": 0.2, "flying": true},
	"Demon": {"npc": 62, "frames": 5, "hp": 120, "def": 8, "dmg": 32, "kb": 0.2, "flying": true},
	"VoodooDemon": {"npc": 66, "frames": 5, "hp": 140, "def": 8, "dmg": 32, "kb": 0.2, "flying": true},
}

const DROP_ITEMS := {
	"AntlionMandible": 323,
	"FlinxFur": 5070,
	"TatteredCloth": 362,
	"Compass": 393,
	"CursedFlame": 522,
}

const POOL_EXPECTATIONS := [
	["Forest", false, 0, false, ["GreenSlime", "BlueSlime", "GoblinScout"]],
	["Desert", false, 0, false, ["Antlion", "Vulture"]],
	["Desert", true, 0, false, ["Antlion", "Vulture"]],
	["Snow", false, 0, false, ["IceSlime", "SnowFlinx", "SpikedIceSlime"]],
	["Snow", true, 0, false, ["IceBat", "SpikedIceSlime", "IceSlime"]],
	["Snow", true, 0, true, ["Werewolf", "IceTortoise", "IceElemental", "Wolf"]],
	["Jungle", false, 0, false, ["ManEater", "Snatcher", "JungleBat"]],
	["Jungle", true, 0, false, ["ManEater", "Snatcher", "JungleBat"]],
	["Corruption", false, 0, false, ["EaterOfSouls", "DevourerHead"]],
	["Corruption", true, 0, false, ["EaterOfSouls", "DevourerHead"]],
	["Corruption", false, 0, true, ["Corruptor", "Clinger", "CursedHammer", "EaterOfSouls"]],
	["Corruption", true, 0, true, ["Corruptor", "Clinger", "CursedHammer"]],
	["Crimson", false, 0, false, ["Crimera", "FaceMonster", "BloodCrawler"]],
	["Crimson", true, 0, false, ["Crimera", "FaceMonster", "BloodCrawler"]],
	["Crimson", false, 0, true, ["Herpling", "Crimslime", "FaceMonster", "BloodCrawler"]],
	["Crimson", true, 0, true, ["FloatyGross", "BloodCrawler", "FaceMonster"]],
	["Hallow", false, 0, false, ["RainbowSlime"]],
	["Hallow", true, 0, false, ["RainbowSlime"]],
	["Dungeon", false, 2, false, ["AngryBones", "DarkCaster", "CursedSkull", "DungeonSlime"]],
	["Dungeon", true, 2, false, ["AngryBones", "DarkCaster", "CursedSkull", "DungeonSlime"]],
	["Forest", false, 1, false, ["GreenSlime", "BlueSlime", "MotherSlime", "GiantWormHead"]],
	["Forest", true, 1, false, ["GreenSlime", "BlueSlime", "MotherSlime", "GiantWormHead"]],
	["Forest", false, 2, false, ["MotherSlime", "LavaSlime", "Skeleton", "UndeadMiner"]],
	["Forest", true, 2, false, ["MotherSlime", "LavaSlime", "Skeleton", "UndeadMiner"]],
	["Forest", false, 2, true, ["ArmoredSkeleton", "SkeletonArcher", "RuneWizard", "GiantBat"]],
	["Forest", true, 2, true, ["ArmoredSkeleton", "SkeletonArcher", "RuneWizard", "GiantBat"]],
	["Snow", false, 2, false, ["IceSlime", "SpikedIceSlime", "IceBat", "SnowFlinx"]],
	["Snow", true, 2, false, ["IceBat", "SpikedIceSlime", "IceSlime", "SnowFlinx"]],
	["Snow", false, 2, true, ["IceTortoise", "IceElemental", "ArmoredViking", "IcyMerman"]],
	["Snow", true, 2, true, ["IceBat", "IceTortoise", "ArmoredViking", "IcyMerman"]],
	["Jungle", false, 2, false, ["SpikedJungleSlime", "ManEater", "Snatcher", "JungleBat"]],
	["Jungle", true, 2, false, ["SpikedJungleSlime", "ManEater", "JungleBat"]],
	["Jungle", false, 2, true, ["ToxicSludge", "MossHornet", "GiantTortoise", "AngryTrapper"]],
	["Jungle", true, 2, true, ["ToxicSludge", "MossHornet", "GiantTortoise", "AngryTrapper"]],
	["Forest", false, 3, false, ["Hellbat", "Demon", "VoodooDemon", "LavaSlime"]],
	["Forest", true, 3, false, ["Hellbat", "Demon", "VoodooDemon", "LavaSlime"]],
	["Corruption", false, 2, true, ["DarkMummy", "Corruptor", "Clinger", "CursedHammer"]],
	["Crimson", false, 2, true, ["Herpling", "Crimslime", "FloatyGross", "BloodCrawler"]],
]

const DROP_EXPECTATIONS := {
	"Antlion": ["AntlionMandible"],
	"SnowFlinx": ["FlinxFur", "Compass"],
	"VoodooDemon": ["GuideVoodooDoll"],
	"Hellbat": ["MagmaStone"],
	"SkeletonArcher": ["MagicQuiver"],
	"Clinger": ["CursedFlame"],
	"GoblinScout": ["TatteredCloth"],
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


func test_overworld_enemy_stats_sprites_and_bestiary() -> void:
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
			"%s should use the HD-2D goblin template" % type_id).is_not_null()
		if sprite != null:
			var expected_sprite := "NPC_%d" % int(expected["npc"])
			assert_str(str(sprite.SpriteName)).override_failure_message(
				"%s SpriteName" % type_id).is_equal(expected_sprite)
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
		# Bestiary kill tracking resolves the registry key and persists.
		assert_int(int(world.WorldEvents.GetBestiaryKillCount(str(type_id)))).is_equal(0)
		world.WorldEvents.RecordBestiaryKill(str(type_id))
		assert_int(int(world.WorldEvents.GetBestiaryKillCount(str(type_id)))).is_equal(1)
		enemy.queue_free()
		await get_tree().process_frame

	# Spawn pools: biome/time/depth resolution and every new enemy is obtainable.
	var union: Dictionary = {}
	for entry in POOL_EXPECTATIONS:
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3])))
		_pool_contains(ids, entry[4])
		for type_id in ids:
			union[str(type_id)] = true
	# Every new enemy appears in at least one reachable progression pool.
	for type_id in ENEMIES:
		assert_bool(union.has(str(type_id))).override_failure_message(
			"New enemy is not present in any spawn pool: " + str(type_id)).is_true()
	# Pre-Hardmode pools must not leak Hardmode enemies.
	assert_bool(Array(spawner.GetSpawnPoolEntityIds("Corruption", false, 0)).has("Corruptor")).is_false()
	assert_bool(Array(spawner.GetSpawnPoolEntityIds("Crimson", false, 0)).has("Herpling")).is_false()
	assert_bool(Array(spawner.GetSpawnPoolEntityIds("Snow", true, 0)).has("Wolf")).is_false()
	assert_bool(Array(spawner.GetSpawnPoolEntityIds("Snow", false, 2)).has("ArmoredViking")).is_false()
	# Dungeon-only enemies must not appear in generic Underground/Cavern pools.
	for biome in ["Forest", "Snow", "Jungle", "Corruption", "Crimson", "Hallow"]:
		for depth in [1, 2]:
			for night in [false, true]:
				for hard in [false, true]:
					var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(biome, night, depth, hard))
					assert_bool(ids.has("CursedSkull")).override_failure_message(
						"CursedSkull leaked into %s depth %d night=%s hard=%s" % [biome, depth, night, hard]).is_false()
					assert_bool(ids.has("DarkCaster")).override_failure_message(
						"DarkCaster leaked into %s depth %d night=%s hard=%s" % [biome, depth, night, hard]).is_false()
					assert_bool(ids.has("AngryBones")).override_failure_message(
						"AngryBones leaked into %s depth %d night=%s hard=%s" % [biome, depth, night, hard]).is_false()
	# Legacy surface Forest pools remain unchanged; Ocean resolves its own pool.
	_pool_contains(Array(spawner.GetSpawnPoolEntityIds("Forest", false, 0)), ["GreenSlime", "BlueSlime"])
	_pool_contains(Array(spawner.GetSpawnPoolEntityIds("Ocean", false, 0)), ["PinkJellyfish", "SeaSnail"])

	# Drop items: registered, localized, iconed and obtainable in inventory.
	for item_id in DROP_ITEMS:
		var key := "Items.ItemName." + str(item_id)
		var translated := str(TranslationServer.translate(key))
		assert_bool(translated != key and not translated.is_empty()).override_failure_message(
			"Missing vanilla item name key for " + str(item_id)).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % int(DROP_ITEMS[item_id]))
			).override_failure_message("Missing item icon " + str(item_id)).is_true()
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(int(player.CountInventoryItem(str(item_id)))).override_failure_message(
			"Registered item missing from inventory: " + str(item_id)).is_equal(1)

	# Bestiary UI icons for all 31 entries, plus sample unlocked stats/drop rows.
	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50):
			world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book := ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	for type_id in ENEMIES:
		var entry := ui.find_child("Entry_" + str(type_id), true, false)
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
	var drop_list := ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in DROP_EXPECTATIONS:
		var entry := ui.find_child("Entry_" + str(type_id), true, false)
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
		var details: Label = ui.find_child("SelectedEntry", true, false)
		assert_str(details.text).is_equal(str(TranslationServer.translate(
			"NPCs.NPCName." + str(type_id))))
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
