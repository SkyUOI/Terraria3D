extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ENEMIES := {
	"GiantTortoise": {"npc": 153, "frames": 8, "hp": 470, "def": 30, "dmg": 80, "kb": 0.70, "flying": false},
	"IceTortoise": {"npc": 154, "frames": 8, "hp": 400, "def": 28, "dmg": 55, "kb": 0.70, "flying": false},
	"IceGolem": {"npc": 243, "frames": 15, "hp": 4000, "def": 32, "dmg": 60, "kb": 0.95, "flying": false},
	"IceElemental": {"npc": 169, "frames": 4, "hp": 200, "def": 20, "dmg": 55, "kb": 0.40, "flying": true},
	"Pixie": {"npc": 75, "frames": 4, "hp": 150, "def": 20, "dmg": 55, "kb": 0.40, "flying": true},
	"ChaosElemental": {"npc": 120, "frames": 15, "hp": 370, "def": 30, "dmg": 40, "kb": 0.60, "flying": false},
	"EnchantedSword": {"npc": 84, "frames": 6, "hp": 200, "def": 18, "dmg": 80, "kb": 0.60, "flying": true},
	"IlluminantBat": {"npc": 137, "frames": 4, "hp": 200, "def": 30, "dmg": 75, "kb": 0.25, "flying": true},
	"IlluminantSlime": {"npc": 138, "frames": 2, "hp": 180, "def": 30, "dmg": 70, "kb": 0.00, "flying": false},
	"Gastropod": {"npc": 122, "frames": 11, "hp": 220, "def": 22, "dmg": 60, "kb": 0.20, "flying": true},
	"Moth": {"npc": 205, "frames": 3, "hp": 1000, "def": 28, "dmg": 70, "kb": 0.60, "flying": true},
	"MossHornet": {"npc": 176, "frames": 2, "hp": 220, "def": 22, "dmg": 70, "kb": 0.50, "flying": true},
	"Bee": {"npc": 210, "frames": 4, "hp": 20, "def": 5, "dmg": 20, "kb": 0.50, "flying": true},
	"Derpling": {"npc": 177, "frames": 3, "hp": 300, "def": 26, "dmg": 80, "kb": 0.50, "flying": false},
	"JungleCreeper": {"npc": 236, "frames": 5, "hp": 400, "def": 28, "dmg": 100, "kb": 0.75, "flying": false},
	"MushiLadybug": {"npc": 258, "frames": 6, "hp": 220, "def": 16, "dmg": 60, "kb": 0.70, "flying": false},
	"AnomuraFungus": {"npc": 257, "frames": 5, "hp": 230, "def": 24, "dmg": 38, "kb": 0.70, "flying": false},
	"FungiBulb": {"npc": 259, "frames": 4, "hp": 90, "def": 4, "dmg": 24, "kb": 1.00, "flying": false},
	"FungoFish": {"npc": 256, "frames": 4, "hp": 140, "def": 20, "dmg": 90, "kb": 0.00, "flying": true},
	"SporeBat": {"npc": 634, "frames": 5, "hp": 16, "def": 2, "dmg": 13, "kb": 0.20, "flying": true},
	"SporeSkeleton": {"npc": 635, "frames": 16, "hp": 60, "def": 8, "dmg": 20, "kb": 0.50, "flying": false},
	"IchorSticker": {"npc": 268, "frames": 4, "hp": 340, "def": 20, "dmg": 55, "kb": 0.40, "flying": true},
	"CrimsonAxe": {"npc": 179, "frames": 5, "hp": 200, "def": 18, "dmg": 80, "kb": 0.60, "flying": true},
	"CursedHammer": {"npc": 83, "frames": 6, "hp": 200, "def": 18, "dmg": 80, "kb": 0.60, "flying": true},
	"ShadowFlameApparition": {"npc": 472, "frames": 6, "hp": 180, "def": 18, "dmg": 50, "kb": 1.00, "flying": true},
	"ArmoredSkeleton": {"npc": 77, "frames": 15, "hp": 260, "def": 28, "dmg": 40, "kb": 0.60, "flying": false},
	"RuneWizard": {"npc": 172, "frames": 3, "hp": 600, "def": 30, "dmg": 200, "kb": 0.70, "flying": false},
	"Paladin": {"npc": 290, "frames": 12, "hp": 5000, "def": 50, "dmg": 100, "kb": 1.00, "flying": false},
	"SkeletonCommando": {"npc": 293, "frames": 20, "hp": 400, "def": 28, "dmg": 60, "kb": 0.60, "flying": false},
	"TacticalSkeleton": {"npc": 292, "frames": 21, "hp": 400, "def": 28, "dmg": 60, "kb": 0.60, "flying": false},
	"SkeletonSniper": {"npc": 291, "frames": 21, "hp": 400, "def": 28, "dmg": 60, "kb": 0.60, "flying": false},
	"Necromancer": {"npc": 283, "frames": 3, "hp": 300, "def": 18, "dmg": 50, "kb": 0.45, "flying": false},
	"RaggedCaster": {"npc": 281, "frames": 3, "hp": 400, "def": 20, "dmg": 40, "kb": 0.40, "flying": false},
	"GiantCursedSkull": {"npc": 289, "frames": 6, "hp": 400, "def": 20, "dmg": 60, "kb": 0.80, "flying": true},
	"IceMimic": {"npc": 629, "frames": 6, "hp": 500, "def": 30, "dmg": 80, "kb": 0.70, "flying": false},
	"Lihzahrd": {"npc": 198, "frames": 16, "hp": 400, "def": 20, "dmg": 38, "kb": 0.60, "flying": false},
	"FlyingSnake": {"npc": 226, "frames": 4, "hp": 260, "def": 28, "dmg": 85, "kb": 0.35, "flying": true},
	"GiantFlyingFox": {"npc": 152, "frames": 4, "hp": 220, "def": 24, "dmg": 80, "kb": 0.35, "flying": true},
	"Werewolf": {"npc": 104, "frames": 16, "hp": 350, "def": 38, "dmg": 70, "kb": 0.60, "flying": false},
	"WanderingEye": {"npc": 133, "frames": 4, "hp": 300, "def": 20, "dmg": 40, "kb": 0.20, "flying": true},
}

const DROP_ITEMS := {
	"Ichor": 1332,
	"PixieDust": 501,
	"ButterflyDust": 1611,
	"FrozenTurtleShell": 1253,
	"PaladinsHammer": 1513,
	"BeamSword": 723,
}

const POOL_EXPECTATIONS := [
	["Forest", true, 0, true, ["Werewolf", "WanderingEye", "GiantFlyingFox"]],
	["Snow", false, 0, true, ["IceTortoise", "IceElemental", "SnowFlinx", "IceGolem"]],
	["Snow", true, 0, true, ["Werewolf", "IceTortoise", "IceElemental", "IceGolem"]],
	["Snow", false, 2, true, ["IceTortoise", "IceElemental", "IceMimic"]],
	["Snow", true, 2, true, ["IceTortoise", "IceElemental", "IceBat"]],
	["Jungle", false, 0, true, ["MossHornet", "Bee", "Derpling"]],
	["Jungle", true, 0, true, ["MossHornet", "Derpling", "Bee"]],
	["Jungle", false, 2, true, ["GiantTortoise", "JungleCreeper", "MossHornet", "Moth"]],
	["Jungle", true, 2, true, ["GiantTortoise", "JungleCreeper", "Moth", "JungleBat"]],
	["Corruption", false, 0, true, ["CursedHammer", "Corruptor"]],
	["Corruption", true, 0, true, ["CursedHammer"]],
	["Corruption", true, 2, true, ["CursedHammer", "ArmoredSkeleton"]],
	["Crimson", false, 0, true, ["CrimsonAxe", "Crimera"]],
	["Crimson", true, 0, true, ["IchorSticker", "CrimsonAxe"]],
	["Crimson", true, 2, true, ["IchorSticker", "CrimsonAxe"]],
	["Hallow", false, 0, true, ["Pixie"]],
	["Hallow", true, 0, true, ["Pixie", "WanderingEye"]],
	["Hallow", false, 2, true, ["ChaosElemental", "EnchantedSword", "IlluminantBat", "IlluminantSlime", "Gastropod"]],
	["Hallow", true, 2, true, ["ChaosElemental", "EnchantedSword", "IlluminantBat"]],
	["Forest", false, 2, true, ["ArmoredSkeleton", "RuneWizard", "SkeletonArcher", "GiantBat"]],
	["Forest", true, 2, true, ["ArmoredSkeleton", "RuneWizard", "SkeletonArcher", "GiantBat"]],
	["Mushroom", false, 2, true, ["SporeBat", "SporeSkeleton", "MushiLadybug", "AnomuraFungus", "GiantFungiBulb", "FungoFish"]],
	["Mushroom", true, 2, true, ["SporeBat", "SporeSkeleton", "MushiLadybug", "AnomuraFungus", "GiantFungiBulb", "FungoFish"]],
	["Dungeon", false, 2, true, ["Paladin", "SkeletonCommando", "TacticalSkeleton", "SkeletonSniper", "Necromancer", "RaggedCaster", "GiantCursedSkull", "ShadowFlameApparition"], true],
	["Dungeon", true, 2, true, ["Paladin", "SkeletonCommando", "TacticalSkeleton", "SkeletonSniper", "Necromancer", "RaggedCaster", "GiantCursedSkull", "ShadowFlameApparition"], true],
	["Temple", false, 2, true, ["Lihzahrd", "FlyingSnake"]],
	["Temple", true, 2, true, ["Lihzahrd", "FlyingSnake"]],
]

const DROP_EXPECTATIONS := {
	"GiantTortoise": ["TurtleShell"],
	"IceGolem": ["FrostCore"],
	"IceTortoise": ["FrozenTurtleShell"],
	"Paladin": ["PaladinsHammer", "PaladinsShield"],
	"SkeletonSniper": ["RifleScope"],
	"IchorSticker": ["Ichor"],
	"Pixie": ["PixieDust"],
	"Moth": ["ButterflyDust"],
	"ArmoredSkeleton": ["BeamSword"],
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


func test_hardmode_enemies_stats_sprites_pools_biomes_and_loot() -> void:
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

	# Hardmode pools: explicit hardmode flag selects hardmode pools, normal mode unchanged.
	assert_bool(Array(spawner.GetSpawnPoolEntityIdsForMode("Snow", false, 0, false)).has("IceTortoise")).is_false()
	_pool_contains(Array(spawner.GetSpawnPoolEntityIds("Snow", false, 0)), ["IceSlime", "SnowFlinx"])
	var union: Dictionary = {}
	for entry in POOL_EXPECTATIONS:
		var post_plantera: bool = entry.size() > 5 and bool(entry[5])
		var hard_ids: Array = Array(spawner.GetSpawnPoolEntityIdsForStage(
			str(entry[0]), bool(entry[1]), int(entry[2]), bool(entry[3]), post_plantera))
		_pool_contains(hard_ids, entry[4])
		for type_id in hard_ids:
			union[str(type_id)] = true
	# Early Hardmode Dungeon keeps the pre-Plantera roster.
	var early_dungeon := Array(spawner.GetSpawnPoolEntityIdsForStage("Dungeon", false, 2, true, false))
	assert_bool(early_dungeon.has("Paladin")).is_false()
	assert_bool(early_dungeon.has("CursedSkull")).is_true()
	for type_id in ENEMIES:
		assert_bool(union.has(str(type_id))).override_failure_message(
			"Hardmode enemy is not present in any hardmode spawn pool: " + str(type_id)).is_true()

	# Dungeon / Temple structure biome detection from placed bricks.
	var tool = world.Terrain.get_voxel_tool()
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var cube_min := center + Vector3i(2, 2, 2)
	var cube_max := center + Vector3i(4, 4, 4)
	tool.value = int(world.GetBlockModel("BlueDungeonBrick"))
	tool.do_box(cube_min, cube_max)
	await get_tree().process_frame
	assert_str(str(player.GetPlayerBiome())).override_failure_message(
		"Blue Dungeon Bricks should resolve Dungeon biome").is_equal("Dungeon")
	tool.value = 0
	tool.do_box(cube_min, cube_max)
	await get_tree().process_frame
	tool.value = int(world.GetBlockModel("LihzahrdBrick"))
	tool.do_box(cube_min, cube_max)
	await get_tree().process_frame
	assert_str(str(player.GetPlayerBiome())).override_failure_message(
		"Lihzahrd Bricks should resolve Temple biome").is_equal("Temple")
	tool.value = 0
	tool.do_box(cube_min, cube_max)
	tool = null
	await get_tree().process_frame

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

	# Bestiary UI icons for all 40 entries, plus unlocked drop rows for key sources.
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
