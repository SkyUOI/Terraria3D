extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# health/defense/damage/knockBackResist and sprite frame counts follow vanilla
# NPC.SetDefaults and Main.npcFrameCount for 1.4.6.2.
const ENEMIES := {
	"ServantofCthulhu": {"npc": 5, "frames": 2, "hp": 8, "def": 0, "dmg": 12, "kb": 1.00, "flying": true, "name_key": "ServantofCthulhu"},
	"MeteorHead": {"npc": 23, "frames": 2, "hp": 26, "def": 6, "dmg": 40, "kb": 0.40, "flying": true, "name_key": "MeteorHead"},
	"BurningSphere": {"npc": 25, "frames": 1, "hp": 1, "def": 0, "dmg": 30, "kb": 0.00, "flying": true, "name_key": "BurningSphere"},
	"ChaosBall": {"npc": 30, "frames": 1, "hp": 1, "def": 0, "dmg": 20, "kb": 0.00, "flying": true, "name_key": "ChaosBall"},
	"WaterSphere": {"npc": 33, "frames": 1, "hp": 1, "def": 0, "dmg": 20, "kb": 0.00, "flying": true, "name_key": "WaterSphere"},
	"SpikeBall": {"npc": 70, "frames": 1, "hp": 100, "def": 100, "dmg": 32, "kb": 0.00, "flying": true, "name_key": "SpikeBall"},
	"BlazingWheel": {"npc": 72, "frames": 4, "hp": 100, "def": 100, "dmg": 24, "kb": 0.00, "flying": true, "name_key": "BlazingWheel"},
	"VileSpit": {"npc": 112, "frames": 1, "hp": 1, "def": 0, "dmg": 65, "kb": 0.00, "flying": true, "name_key": "VileSpit"},
	"TruffleWormDigger": {"npc": 375, "frames": 4, "hp": 5, "def": 0, "dmg": 0, "kb": 0.00, "flying": true, "name_key": "TruffleWormDigger"},
	"CultistTablet": {"npc": 437, "frames": 4, "hp": 400, "def": 0, "dmg": 0, "kb": 0.00, "flying": true, "name_key": "CultistTablet"},
	"SolarFlare": {"npc": 516, "frames": 4, "hp": 1, "def": 0, "dmg": 100, "kb": 0.00, "flying": true, "name_key": "SolarFlare"},
	"SolarGoop": {"npc": 519, "frames": 1, "hp": 1, "def": 0, "dmg": 120, "kb": 0.00, "flying": true, "name_key": "SolarGoop"},
	"DD2AttackerTest": {"npc": 547, "frames": 1, "hp": 10, "def": 10, "dmg": 0, "kb": 1.00, "flying": true, "name_key": "DD2AttackerTest"},
	"DD2SkeletonT3": {"npc": 567, "frames": 9, "hp": 480, "def": 22, "dmg": 70, "kb": 0.20, "flying": false, "name_key": "DD2SkeletonT1"},
	"WindyBalloon": {"npc": 594, "frames": 1, "sheet_frames": 8, "sheet_columns": 8, "walk_frames": 0, "hp": 1, "def": 0, "dmg": 0, "kb": 0.30, "flying": true, "name_key": "WindyBalloon"},
	"ExplosiveBunny": {"npc": 614, "frames": 7, "hp": 5, "def": 0, "dmg": 0, "kb": 1.00, "flying": false, "name_key": "ExplosiveBunny"},
	"ChaosBallTim": {"npc": 665, "frames": 1, "hp": 1, "def": 0, "dmg": 20, "kb": 0.00, "flying": true, "name_key": "ChaosBall"},
	"VileSpitEaterOfWorlds": {"npc": 666, "frames": 1, "hp": 1, "def": 0, "dmg": 65, "kb": 0.00, "flying": true, "name_key": "VileSpit"},
}

const NON_NATURAL_POOL_TYPES := [
	"ServantofCthulhu", "MeteorHead", "WaterSphere", "SpikeBall", "BlazingWheel",
	"VileSpit", "TruffleWormDigger", "CultistTablet", "SolarFlare", "SolarGoop",
	"DD2AttackerTest", "DD2SkeletonT3", "ChaosBall", "ChaosBallTim", "VileSpitEaterOfWorlds",
]

const POOL_EXPECTATIONS := [
	["Forest", false, 0, false, ["WindyBalloon", "ExplosiveBunny"]],
	["Forest", false, 3, false, ["BurningSphere"]],
]

const DROP_EXPECTATIONS := {
	"MeteorHead": ["Meteorite", "CopperCoin"],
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
	# Spawn above the ground and freeze AI before the next physics tick so 1-HP
	# projectile NPCs (Vile Spit/Solar Goop/Windy Balloon) cannot pop/expire on
	# collision or ambient behavior before their stats are inspected.
	world.SpawnManager.SpawnMinion(type_id, player.global_position + Vector3(8.0, 6.0, 8.0))
	var spawned: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			if node.has_node("Ai"):
				node.get_node("Ai").set_physics_process(false)
			node.set_physics_process(false)
			spawned = node
			break
	await get_tree().process_frame
	return spawned if is_instance_valid(spawned) else null


func _pool_contains(ids: Array, expected: Array) -> void:
	for type_id in expected:
		assert_bool(ids.has(str(type_id))).override_failure_message(
			"Spawn pool missing %s (has %s)" % [str(type_id), str(ids)]).is_true()


func test_remaining_solo_enemies_stats_sprites_pools_and_drops() -> void:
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
			assert_int(int(sprite.TotalFrames)).override_failure_message("%s TotalFrames" % type_id).is_equal(int(expected.get("sheet_frames", expected["frames"])))
			assert_int(int(sprite.WalkFrameCount)).override_failure_message("%s WalkFrameCount" % type_id).is_equal(int(expected.get("walk_frames", int(expected["frames"]) - 1)))
			if expected.has("sheet_columns"):
				assert_int(int(sprite.SheetColumns)).override_failure_message("%s SheetColumns" % type_id).is_equal(int(expected["sheet_columns"]))
				assert_int(int(sprite.SheetRows)).override_failure_message("%s SheetRows" % type_id).is_equal(1)
				assert_bool(int(sprite.IdleFrame) >= 1 and int(sprite.IdleFrame) <= 7).override_failure_message("%s IdleFrame balloon color" % type_id).is_true()
		var name_key := "NPCs.NPCName." + str(expected["name_key"])
		var translated := str(TranslationServer.translate(name_key))
		assert_bool(translated != name_key and not translated.is_empty() and not translated.contains("{$")).override_failure_message("Missing resolved vanilla NPC name key for " + str(type_id)).is_true()
		assert_bool(ResourceLoader.exists("res://resources/images/NPC_%d.png" % int(expected["npc"]))).override_failure_message("Missing NPC sprite " + str(type_id)).is_true()
		world.WorldEvents.RecordBestiaryKill(str(type_id))
		assert_int(int(world.WorldEvents.GetBestiaryKillCount(str(type_id)))).is_equal(1)
		enemy.queue_free()
		await get_tree().process_frame
	var union: Dictionary = {}
	for entry in POOL_EXPECTATIONS:
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForMode(str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3])))
		_pool_contains(ids, entry[4])
		for type_id in ids: union[str(type_id)] = true
	for type_id in ENEMIES:
		if str(type_id) in NON_NATURAL_POOL_TYPES:
			continue
		assert_bool(union.has(str(type_id))).override_failure_message("Enemy is not present in any spawn pool: " + str(type_id)).is_true()
	# Helper/event/projectile-only NPCs must never leak into ambient spawn pools.
	for entry in [
		["Forest", true, 0, false], ["Forest", false, 2, false],
		["Corruption", false, 0, false], ["Crimson", false, 0, false],
		["Ocean", false, 0, false], ["Dungeon", false, 2, false],
		["Dungeon", false, 2, true], ["Jungle", false, 2, false],
	]:
		var ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3])))
		for type_id in NON_NATURAL_POOL_TYPES:
			assert_bool(ids.has(str(type_id))).override_failure_message(
				"%s must not be in ambient pool %s" % [str(type_id), str(entry)]).is_false()
	var ui = world.get_node("MainGameUI")
	for type_id in DROP_EXPECTATIONS:
		for _i in range(50): world.WorldEvents.RecordBestiaryKill(str(type_id))
	for _i in range(50): world.WorldEvents.RecordBestiaryKill("DD2SkeletonT3")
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
	# Selecting the aliased T3 skeleton verifies the bestiary suffix mapping resolves
	# the localized name and displays the correct vanilla HP.
	var t3_entry = ui.find_child("Entry_DD2SkeletonT3", true, false)
	assert_object(t3_entry).is_not_null()
	if t3_entry != null:
		t3_entry.emit_signal("pressed")
		await get_tree().process_frame
		var hp_label = ui.find_child("BestiaryStatHPValue", true, false)
		assert_object(hp_label).is_not_null()
		if hp_label != null: assert_str(str((hp_label as Label).text)).is_equal("480")
		var details = ui.find_child("SelectedEntry", true, false)
		assert_object(details).is_not_null()
		if details != null:
			var expected_name := str(TranslationServer.translate("NPCs.NPCName.DD2SkeletonT1"))
			assert_bool(expected_name != "NPCs.NPCName.DD2SkeletonT1" and not expected_name.contains("{$")).is_true()
			assert_str(str((details as Label).text)).is_equal(expected_name)
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
