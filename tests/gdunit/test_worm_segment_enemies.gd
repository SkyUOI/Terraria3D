extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ENEMIES := {
	"DevourerHead": {"npc": 7, "frames": 1, "hp": 100, "def": 2, "dmg": 31, "kb": 0.00, "flying": true},
	"DevourerBody": {"npc": 8, "frames": 1, "hp": 100, "def": 6, "dmg": 16, "kb": 0.00, "flying": true},
	"DevourerTail": {"npc": 9, "frames": 1, "hp": 100, "def": 10, "dmg": 13, "kb": 0.00, "flying": true},
	"GiantWormHead": {"npc": 10, "frames": 1, "hp": 30, "def": 0, "dmg": 8, "kb": 0.00, "flying": true},
	"GiantWormBody": {"npc": 11, "frames": 1, "hp": 30, "def": 4, "dmg": 4, "kb": 0.00, "flying": true},
	"GiantWormTail": {"npc": 12, "frames": 1, "hp": 30, "def": 6, "dmg": 4, "kb": 0.00, "flying": true},
	"BoneSerpentHead": {"npc": 39, "frames": 1, "hp": 300, "def": 12, "dmg": 36, "kb": 0.00, "flying": true},
	"BoneSerpentBody": {"npc": 40, "frames": 1, "hp": 300, "def": 18, "dmg": 20, "kb": 0.00, "flying": true},
	"BoneSerpentTail": {"npc": 41, "frames": 1, "hp": 300, "def": 18, "dmg": 16, "kb": 0.00, "flying": true},
	"WyvernHead": {"npc": 87, "frames": 1, "hp": 4000, "def": 10, "dmg": 80, "kb": 0.00, "flying": true},
	"WyvernLegs": {"npc": 88, "frames": 1, "hp": 4000, "def": 20, "dmg": 40, "kb": 0.00, "flying": true},
	"WyvernBody": {"npc": 89, "frames": 1, "hp": 4000, "def": 20, "dmg": 40, "kb": 0.00, "flying": true},
	"WyvernBody2": {"npc": 90, "frames": 1, "hp": 4000, "def": 20, "dmg": 40, "kb": 0.00, "flying": true},
	"WyvernBody3": {"npc": 91, "frames": 1, "hp": 4000, "def": 20, "dmg": 40, "kb": 0.00, "flying": true},
	"WyvernTail": {"npc": 92, "frames": 1, "hp": 4000, "def": 20, "dmg": 40, "kb": 0.00, "flying": true},
	"DiggerHead": {"npc": 95, "frames": 1, "hp": 200, "def": 10, "dmg": 45, "kb": 0.00, "flying": true},
	"DiggerBody": {"npc": 96, "frames": 1, "hp": 200, "def": 20, "dmg": 28, "kb": 0.00, "flying": true},
	"DiggerTail": {"npc": 97, "frames": 1, "hp": 200, "def": 30, "dmg": 26, "kb": 0.00, "flying": true},
	"SeekerHead": {"npc": 98, "frames": 1, "hp": 500, "def": 36, "dmg": 70, "kb": 0.00, "flying": true},
	"SeekerBody": {"npc": 99, "frames": 1, "hp": 500, "def": 40, "dmg": 55, "kb": 0.00, "flying": true},
	"SeekerTail": {"npc": 100, "frames": 1, "hp": 500, "def": 44, "dmg": 40, "kb": 0.00, "flying": true},
	"TheHungry": {"npc": 115, "frames": 3, "hp": 240, "def": 10, "dmg": 30, "kb": 1.10, "flying": true},
	"TheHungryII": {"npc": 116, "frames": 6, "hp": 80, "def": 6, "dmg": 30, "kb": 0.80, "flying": false},
	"LeechHead": {"npc": 117, "frames": 1, "hp": 60, "def": 2, "dmg": 26, "kb": 0.00, "flying": true},
	"LeechBody": {"npc": 118, "frames": 1, "hp": 60, "def": 6, "dmg": 22, "kb": 0.00, "flying": true},
	"LeechTail": {"npc": 119, "frames": 1, "hp": 60, "def": 10, "dmg": 18, "kb": 0.00, "flying": true},
	"CultistDragonBody1": {"npc": 455, "frames": 1, "hp": 10000, "def": 30, "dmg": 50, "kb": 0.00, "flying": true},
	"CultistDragonBody2": {"npc": 456, "frames": 1, "hp": 10000, "def": 30, "dmg": 50, "kb": 0.00, "flying": true},
	"CultistDragonBody3": {"npc": 457, "frames": 1, "hp": 10000, "def": 30, "dmg": 50, "kb": 0.00, "flying": true},
	"CultistDragonBody4": {"npc": 458, "frames": 1, "hp": 10000, "def": 30, "dmg": 50, "kb": 0.00, "flying": true},
	"TargetDummy": {"npc": 488, "frames": 11, "hp": 1000, "def": 0, "dmg": 0, "kb": 0.00, "flying": false},
	"DuneSplicerHead": {"npc": 510, "frames": 1, "hp": 500, "def": 18, "dmg": 58, "kb": 0.00, "flying": true},
	"DuneSplicerBody": {"npc": 511, "frames": 1, "hp": 500, "def": 28, "dmg": 54, "kb": 0.00, "flying": true},
	"DuneSplicerTail": {"npc": 512, "frames": 1, "hp": 500, "def": 34, "dmg": 50, "kb": 0.00, "flying": true},
	"TombCrawlerHead": {"npc": 513, "frames": 1, "hp": 60, "def": 0, "dmg": 18, "kb": 0.00, "flying": true},
	"TombCrawlerBody": {"npc": 514, "frames": 1, "hp": 60, "def": 12, "dmg": 7, "kb": 0.00, "flying": true},
	"TombCrawlerTail": {"npc": 515, "frames": 1, "hp": 60, "def": 14, "dmg": 7, "kb": 0.00, "flying": true},
}

const VISIBLE_BESTIARY := ["DevourerHead", "GiantWormHead", "BoneSerpentHead", "WyvernHead", "DiggerHead", "SeekerHead", "TheHungry", "TheHungryII", "LeechHead", "TargetDummy", "DuneSplicerHead", "TombCrawlerHead"]
const HIDDEN_SEGMENTS := ["DevourerBody", "DevourerTail", "GiantWormBody", "GiantWormTail", "BoneSerpentBody", "BoneSerpentTail", "WyvernLegs", "WyvernBody", "WyvernBody2", "WyvernBody3", "WyvernTail", "DiggerBody", "DiggerTail", "SeekerBody", "SeekerTail", "LeechBody", "LeechTail", "CultistDragonBody1", "CultistDragonBody2", "CultistDragonBody3", "CultistDragonBody4", "DuneSplicerBody", "DuneSplicerTail", "TombCrawlerBody", "TombCrawlerTail"]


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path): DirAccess.remove_absolute(state_path)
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
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _spawn_enemy(world: Node, player: CharacterBody3D, type_id: String) -> Node:
	world.SpawnManager.MaxSpawns = 200
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(8.0, 1.0, 8.0))
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			if node.has_node("Ai"): node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			return node
	return null


func test_worm_segment_enemies_stats_sprites_and_bestiary_dedupe() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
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
		assert_object(sprite).override_failure_message("%s should use HD-2D goblin template" % type_id).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).override_failure_message("%s SpriteName" % type_id).is_equal("NPC_%d" % int(expected["npc"]))
			assert_int(int(sprite.TotalFrames)).override_failure_message("%s TotalFrames" % type_id).is_equal(int(expected["frames"]))
			assert_int(int(sprite.WalkFrameCount)).override_failure_message("%s WalkFrameCount" % type_id).is_equal(int(expected["frames"]) - 1)
		var name_key := "NPCs.NPCName." + str(type_id)
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message("Missing vanilla NPC name key for " + str(type_id)).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/NPC_%d.png" % int(expected["npc"]))).override_failure_message("Missing NPC sprite " + str(type_id)).is_true()
		enemy.queue_free()
		await get_tree().process_frame

	# Bestiary: 12 visible head/standalone entries, 25 segment parts hidden.
	var ui = world.get_node("MainGameUI")
	for type_id in VISIBLE_BESTIARY:
		for _i in range(50): world.WorldEvents.RecordBestiaryKill(str(type_id))
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null: book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var expected_atlas := {"WyvernHead": "NPC_87.png", "TheHungry": "NPC_115.png", "TheHungryII": "NPC_116.png", "TargetDummy": "NPC_488.png", "DuneSplicerHead": "NPC_510.png", "TombCrawlerHead": "NPC_513.png"}
	for type_id in VISIBLE_BESTIARY:
		var entry = ui.find_child("Entry_" + str(type_id), true, false)
		assert_object(entry).override_failure_message("Bestiary missing entry " + str(type_id)).is_not_null()
		if entry != null and expected_atlas.has(type_id):
			var icon: TextureRect = entry.get_node_or_null("Icon")
			assert_object(icon).is_not_null()
			var atlas := icon.texture as AtlasTexture
			assert_object(atlas).override_failure_message("Bestiary icon not atlas for " + str(type_id)).is_not_null()
			if atlas != null:
				assert_str(atlas.atlas.resource_path.get_file()).is_equal(str(expected_atlas[type_id]))
	for type_id in HIDDEN_SEGMENTS:
		assert_object(ui.find_child("Entry_" + str(type_id), true, false)).override_failure_message("Segment part should be hidden from Bestiary: " + str(type_id)).is_null()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
