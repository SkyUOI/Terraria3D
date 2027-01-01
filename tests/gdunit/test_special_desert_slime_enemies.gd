extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ENEMIES := {
	"SnowmanGangsta": {"npc": 143, "frames": 4, "hp": 200, "def": 20, "dmg": 50, "kb": 0.60, "flying": false},
	"MisterStabby": {"npc": 144, "frames": 5, "hp": 240, "def": 26, "dmg": 65, "kb": 0.60, "flying": false},
	"SnowBalla": {"npc": 145, "frames": 7, "hp": 220, "def": 22, "dmg": 55, "kb": 0.60, "flying": false},
	"UmbrellaSlime": {"npc": 225, "frames": 2, "hp": 35, "def": 5, "dmg": 10, "kb": 0.25, "flying": false},
	"BloodCrawlerWall": {"npc": 240, "frames": 4, "hp": 60, "def": 8, "dmg": 30, "kb": 0.50, "flying": true},
	"SlimeMasked": {"npc": 302, "frames": 2, "hp": 25, "def": 2, "dmg": 7, "kb": 0.00, "flying": false},
	"SlimeRibbonWhite": {"npc": 333, "frames": 2, "hp": 25, "def": 2, "dmg": 7, "kb": 0.00, "flying": false},
	"SlimeRibbonYellow": {"npc": 334, "frames": 2, "hp": 23, "def": 2, "dmg": 6, "kb": 0.00, "flying": false},
	"SlimeRibbonGreen": {"npc": 335, "frames": 2, "hp": 29, "def": 3, "dmg": 8, "kb": 0.00, "flying": false},
	"SlimeRibbonRed": {"npc": 336, "frames": 2, "hp": 22, "def": 1, "dmg": 5, "kb": 0.00, "flying": false},
	"ArmedZombiePincussion": {"npc": 432, "frames": 7, "hp": 50, "def": 8, "dmg": 16, "kb": 0.55, "flying": false},
	"ArmedZombieSlimed": {"npc": 433, "frames": 7, "hp": 40, "def": 6, "dmg": 13, "kb": 0.45, "flying": false},
	"ArmedZombieSwamp": {"npc": 434, "frames": 7, "hp": 45, "def": 8, "dmg": 13, "kb": 0.55, "flying": false},
	"ArmedZombieTwiggy": {"npc": 435, "frames": 7, "hp": 45, "def": 4, "dmg": 16, "kb": 0.45, "flying": false},
	"ArmedZombieCenx": {"npc": 436, "frames": 7, "hp": 38, "def": 4, "dmg": 12, "kb": 0.40, "flying": false},
	"DesertBeast": {"npc": 532, "frames": 8, "hp": 270, "def": 34, "dmg": 65, "kb": 0.70, "flying": false},
	"DesertDjinn": {"npc": 533, "frames": 16, "hp": 220, "def": 20, "dmg": 40, "kb": 1.00, "flying": false},
	"DemonTaxCollector": {"npc": 534, "frames": 8, "hp": 400, "def": 20, "dmg": 14, "kb": 0.70, "flying": false},
	"SlimeSpiked": {"npc": 535, "frames": 2, "hp": 50, "def": 5, "dmg": 14, "kb": 0.00, "flying": false},
	"SandSlime": {"npc": 537, "frames": 3, "hp": 50, "def": 5, "dmg": 15, "kb": 0.30, "flying": false},
	"SandElemental": {"npc": 541, "frames": 13, "hp": 5000, "def": 30, "dmg": 40, "kb": 0.95, "flying": true},
	"SandShark": {"npc": 542, "frames": 4, "hp": 360, "def": 20, "dmg": 50, "kb": 0.10, "flying": true},
	"SandsharkCorrupt": {"npc": 543, "frames": 4, "hp": 380, "def": 24, "dmg": 60, "kb": 0.20, "flying": true},
	"SandsharkCrimson": {"npc": 544, "frames": 4, "hp": 400, "def": 22, "dmg": 64, "kb": 0.20, "flying": true},
	"SandsharkHallow": {"npc": 545, "frames": 4, "hp": 450, "def": 26, "dmg": 54, "kb": 0.30, "flying": true},
	"Tumbleweed": {"npc": 546, "frames": 1, "hp": 50, "def": 6, "dmg": 30, "kb": 0.20, "flying": false},
	"TorchZombie": {"npc": 590, "frames": 3, "hp": 45, "def": 6, "dmg": 14, "kb": 0.50, "flying": false},
	"ArmedTorchZombie": {"npc": 591, "frames": 7, "hp": 45, "def": 6, "dmg": 14, "kb": 0.50, "flying": false},
	"Gnome": {"npc": 624, "frames": 11, "hp": 25, "def": 0, "dmg": 10, "kb": 0.00, "flying": false},
	"Dandelion": {"npc": 628, "frames": 17, "hp": 50, "def": 0, "dmg": 15, "kb": 1.00, "flying": false},
	"BloodMummy": {"npc": 630, "frames": 16, "hp": 180, "def": 18, "dmg": 60, "kb": 0.50, "flying": false},
	"RockGolem": {"npc": 631, "frames": 21, "hp": 1000, "def": 35, "dmg": 85, "kb": 0.90, "flying": false},
	"MaggotZombie": {"npc": 632, "frames": 16, "hp": 45, "def": 6, "dmg": 14, "kb": 0.50, "flying": false},
	"GoldenSlime": {"npc": 667, "frames": 2, "hp": 300, "def": 5, "dmg": 5, "kb": 0.00, "flying": false},
	"ShimmerSlime": {"npc": 676, "frames": 2, "hp": 80, "def": 5, "dmg": 20, "kb": 0.00, "flying": false},
	"MossZombie": {"npc": 691, "frames": 3, "hp": 60, "def": 10, "dmg": 18, "kb": 0.55, "flying": false},
	"Orca": {"npc": 692, "frames": 16, "hp": 400, "def": 20, "dmg": 50, "kb": 0.30, "flying": true},
	"LibrarianSkeleton": {"npc": 693, "frames": 3, "hp": 70, "def": 2, "dmg": 18, "kb": 0.40, "flying": false},
	"GraniteFlyer": {"npc": 483, "frames": 22, "hp": 40, "def": 8, "dmg": 24, "kb": 0.40, "flying": true},
}

const NON_NATURAL_POOL_TYPES := ["SnowmanGangsta", "MisterStabby", "SnowBalla"]

const POOL_EXPECTATIONS := [
	["Forest", false, 0, false, ["UmbrellaSlime", "Gnome", "Dandelion"]],
	["Forest", true, 0, false, ["UmbrellaSlime", "SlimeMasked", "SlimeRibbonWhite", "SlimeRibbonYellow", "SlimeRibbonGreen", "SlimeRibbonRed", "ArmedZombiePincussion", "ArmedZombieSlimed", "ArmedZombieSwamp", "ArmedZombieTwiggy", "ArmedZombieCenx", "TorchZombie", "ArmedTorchZombie"]],
	["Graveyard", false, 0, false, ["MaggotZombie", "MossZombie"]],
	["Graveyard", true, 0, false, ["MaggotZombie", "MossZombie"]],
	["Desert", false, 0, false, ["Tumbleweed"]],
	["Desert", true, 0, false, ["Tumbleweed"]],
	["Desert", false, 0, true, ["SandElemental", "Tumbleweed"]],
	["Desert", true, 0, true, ["SandElemental", "Tumbleweed"]],
	["Desert", false, 2, false, ["SlimeSpiked", "SandSlime", "Gnome"]],
	["Desert", true, 2, false, ["SlimeSpiked", "SandSlime", "Gnome"]],
	["Desert", false, 2, true, ["DesertBeast", "DesertDjinn", "SandShark", "SandsharkCorrupt", "SandsharkCrimson", "SandsharkHallow", "BloodMummy"]],
	["Desert", true, 2, true, ["DesertBeast", "DesertDjinn", "SandShark", "SandsharkCorrupt", "SandsharkCrimson", "SandsharkHallow", "BloodMummy"]],
	["Underworld", false, 3, true, ["DemonTaxCollector"]],
	["Underworld", true, 3, true, ["DemonTaxCollector"]],
	["Crimson", false, 0, false, ["BloodCrawlerWall"]],
	["Crimson", true, 0, false, ["BloodCrawlerWall"]],
	["Hallow", false, 0, false, ["GoldenSlime"]],
	["Hallow", true, 0, false, ["GoldenSlime"]],
	["Aether", false, 0, false, ["ShimmerSlime"]],
	["Aether", true, 0, false, ["ShimmerSlime"]],
	["Forest", false, 2, false, ["GraniteFlyer"]],
	["Forest", true, 2, false, ["GraniteFlyer"]],
	["Forest", false, 2, true, ["RockGolem", "GraniteFlyer"]],
	["Forest", true, 2, true, ["RockGolem", "GraniteFlyer"]],
	["Dungeon", false, 2, false, ["LibrarianSkeleton"]],
	["Dungeon", true, 2, false, ["LibrarianSkeleton"]],
	["Ocean", false, 0, true, ["Orca"]],
	["Ocean", true, 0, true, ["Orca"]],
]

const DROP_EXPECTATIONS := {
	"BloodMummy": ["Blindfold"],
	"UmbrellaSlime": ["Gel"],
	"SlimeMasked": ["Gel"],
	"BloodCrawlerWall": ["Vertebrae"],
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


func test_special_desert_slime_enemies_stats_sprites_pools_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	for type_id in ENEMIES:
		var expected: Dictionary = ENEMIES[type_id]
		var enemy: Node = await _spawn_enemy(world, player, type_id)
		assert_object(enemy).override_failure_message("Failed to spawn " + str(type_id)).is_not_null()
		if enemy == null:
			continue
		var health = enemy.get_node("Health")
		assert_int(int(health.MaxHealth)).override_failure_message("%s MaxHealth" % type_id).is_equal(int(expected["hp"]))
		assert_int(int(health.CurrentHealth)).override_failure_message("%s CurrentHealth" % type_id).is_equal(int(expected["hp"]))
		assert_int(int(health.Defense)).override_failure_message("%s Defense" % type_id).is_equal(int(expected["def"]))
		assert_int(int(enemy.ContactDamage)).override_failure_message("%s ContactDamage" % type_id).is_equal(int(expected["dmg"]))
		assert_bool(bool(enemy.IsFlying)).override_failure_message("%s IsFlying" % type_id).is_equal(bool(expected["flying"]))
		assert_float(float(health.KnockbackResistance)).override_failure_message("%s KnockbackResistance" % type_id).is_equal_approx(float(expected["kb"]), 0.001)
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		assert_object(sprite).override_failure_message("%s should use HD-2D goblin template" % type_id).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).override_failure_message("%s SpriteName" % type_id).is_equal("NPC_%d" % int(expected["npc"]))
			assert_int(int(sprite.TotalFrames)).override_failure_message("%s TotalFrames" % type_id).is_equal(int(expected["frames"]))
			assert_int(int(sprite.WalkFrameCount)).override_failure_message("%s WalkFrameCount" % type_id).is_equal(int(expected["frames"]) - 1)
		var name_key := "NPCs.NPCName." + str(type_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty()).override_failure_message("Missing vanilla NPC name key for " + str(type_id)).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/NPC_%d.png" % int(expected["npc"]))).override_failure_message("Missing NPC sprite " + str(type_id)).is_true()
		world.WorldEvents.RecordBestiaryKill(str(type_id))
		assert_int(int(world.WorldEvents.GetBestiaryKillCount(str(type_id)))).is_equal(1)
		enemy.queue_free()
		await get_tree().process_frame
	var union: Dictionary = {}
	for entry in POOL_EXPECTATIONS:
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3])))
		_pool_contains(ids, entry[4])
		for type_id in ids: union[str(type_id)] = true
	for type_id in ENEMIES:
		if str(type_id) in NON_NATURAL_POOL_TYPES:
			continue
		assert_bool(union.has(str(type_id))).override_failure_message("Enemy is not present in any spawn pool: " + str(type_id)).is_true()
	# Frost Legion enemies are event-only, not ambient snow spawns.
	for night in [false, true]:
		var snow_ids := Array(spawner.GetSpawnPoolEntityIdsForStage("Snow", night, 0, true))
		for type_id in NON_NATURAL_POOL_TYPES:
			assert_bool(snow_ids.has(str(type_id))).override_failure_message(
				"Event-only %s leaked into SnowHardmode pool" % str(type_id)).is_false()
	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50): world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	for type_id in ENEMIES:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message("Bestiary missing entry " + str(type_id)).is_not_null()
		if entry == null: continue
		var icon: TextureRect = entry.get_node_or_null("Icon")
		assert_object(icon).is_not_null()
		var atlas := icon.texture as AtlasTexture
		assert_object(atlas).override_failure_message("Bestiary icon is not an atlas for " + str(type_id)).is_not_null()
		if atlas != null:
			assert_str(atlas.atlas.resource_path.get_file()).override_failure_message("Bestiary icon atlas mismatch for " + str(type_id)).is_equal("NPC_%d.png" % int(ENEMIES[type_id]["npc"]))
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	assert_object(drop_list).is_not_null()
	for type_id in DROP_EXPECTATIONS:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		entry.emit_signal("pressed")
		await get_tree().process_frame
		var found: Dictionary = {}
		if drop_list != null:
			for row in drop_list.get_children(): found[str(row.get_meta("item_id", ""))] = true
		for item_id in DROP_EXPECTATIONS[type_id]:
			assert_bool(found.has(str(item_id))).override_failure_message("Bestiary drop row missing %s for %s (has %s)" % [str(item_id), str(type_id), str(found.keys())]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
