class_name TestMoonEvents
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-19 Pumpkin Moon / Frost Moon:
# - Summon items 1844 / 1958 (night-only, mutually exclusive; dawn ends event), 20-wave
#   vanilla point table (25/40/.../2000, final endless wave 20) and moon progress HUD.
# - Auxiliary enemies data table/scaling/wave-1 roster, event point notifications.
# - Five moon bosses: authentic Classic stats/heads/sprites, Expert/Master scaling,
#   Pumpking blades and forced attack hazards (Projectile 325/326-328/345/348/180).
# - RegisterBoss_PumpkinMoon / RegisterBoss_FrostMoon drops, Master relics, actual drops.

const BOSS_STATS := {
	"MourningWood": {"hp": 14000, "def": 34, "dmg": 120, "sprite": "NPC_325", "frames": 10},
	"Pumpking": {"hp": 26000, "def": 40, "dmg": 50, "sprite": "NPC_327", "frames": 12},
	"Everscream": {"hp": 13000, "def": 38, "dmg": 110, "sprite": "NPC_344", "frames": 10},
	"IceQueen": {"hp": 34000, "def": 38, "dmg": 120, "sprite": "NPC_345", "frames": 6},
	"SantaNK1": {"hp": 18000, "def": 56, "dmg": 120, "sprite": "NPC_346", "frames": 9},
}

const ITEM_ICON_IDS := [
	1844, 1958, 1725, 1508, 225, 1225, 547, 1729,
	1782, 1783, 1784, 1785, 1811, 1826, 1829, 1831, 1835, 1836, 1837, 1845, 4444, 4793,
	1855, 1856, 1857, 1788, 1789, 1790, 1798, 1801, 1802, 4680, 4941, 4942, 4812,
	1871, 1916, 1928, 1930, 1914, 1959, 1931, 1946, 1947, 1943, 1944, 1945,
	1960, 1961, 1962, 1910, 1929, 4943, 4944, 4945, 4813, 4814, 4794,
]

const ITEM_IDS := [
	"PumpkinMoonMedallion", "NaughtyPresent", "Pumpkin", "Ectoplasm", "Silk", "HallowedBar",
	"SoulofFright", "SpookyWood", "CandyCornRifle", "CandyCorn", "JackOLanternLauncher",
	"ExplosiveJackOLantern", "BlackFairyDust", "TheHorsemansBlade", "SpookyHook", "SpookyTwig",
	"StakeLauncher", "Stake", "CursedSapling", "NecromanticScroll", "WitchBroom", "SpiderEgg",
	"BatScepter", "RavenStaff", "ScytheWhip", "ScarecrowHat", "ScarecrowShirt", "ScarecrowPants",
	"MourningWoodTrophy", "PumpkingTrophy", "JackOLanternMask", "MourningWoodMasterTrophy",
	"PumpkingMasterTrophy", "PumpkingPetItem", "SpookyWoodMountItem",
	"EverscreamTrophy", "IceQueenTrophy", "SantaNK1Trophy", "EverscreamMasterTrophy",
	"IceQueenMasterTrophy", "SantankMasterTrophy", "EverscreamPetItem", "IceQueenPetItem",
	"SantankMountItem", "FestiveWings", "ChristmasHook", "ChristmasTreeSword", "Razorpine",
	"ReindeerBells", "BabyGrinchMischiefWhistle", "BlizzardStaff", "SnowmanCannon", "NorthPole",
	"ElfHat", "ElfShirt", "ElfPants", "ElfMelter", "ChainGun",
]

func _spawn_world(difficulty: String = "Classic") -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty(difficulty)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player, ui]

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _clear_combat() -> void:
	await _clear_groups(["boss", "boss_minion", "boss_part", "boss_projectile", "moon_projectile",
		"moon_event_enemy", "moon_event_boss", "dropped_item", "arrow_projectile", "magic_projectile"])

func _count_dropped(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			total += int(d.Amount)
	return total

func _split_drops(text: String) -> Array:
	var result: Array = []
	if text.is_empty():
		return result
	for part in text.split(","):
		result.append(str(part))
	return result

func _next_or_fail(events, wave: int) -> void:
	events.CompleteMoonEventWaveForTest()
	await get_tree().process_frame
	assert_int(int(events.MoonEventWave)).override_failure_message(
		"Moon event should advance to wave %d" % wave).is_equal(wave)

func test_summon_items_recipes_waves_hud_and_dawn_end() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var events = world.WorldEvents
	events.set_process(false)
	for id in ITEM_ICON_IDS:
		assert_object(load("res://resources/images/Item_%d.png" % int(id))).override_failure_message(
			"Missing moon event icon Item_%d" % int(id)).is_not_null()
	for item_id in ITEM_IDS:
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(player.CountInventoryItem(str(item_id))).override_failure_message(
			"Moon event item not registered: " + str(item_id)).is_equal(1)
		assert_bool(player.SelectItemById(str(item_id))).override_failure_message(
			"Could not select " + str(item_id)).is_true()
		for locale in ["en-US", "zh-Hans"]:
			TranslationServer.set_locale(locale)
			var key := "Items.ItemName." + str(item_id)
			var name_text := str(TranslationServer.translate(key))
			assert_bool(name_text != key and not name_text.is_empty()).override_failure_message(
				"Missing %s localization for %s" % [locale, item_id]).is_true()
	TranslationServer.set_locale("en-US")
	# Vanilla weapons/armor category and damage spot checks.
	for pair in [["CandyCornRifle", 60], ["StakeLauncher", 75], ["TheHorsemansBlade", 150],
			["BatScepter", 45], ["ScytheWhip", 110], ["ChristmasTreeSword", 86],
			["Razorpine", 48], ["BlizzardStaff", 58], ["NorthPole", 80], ["ChainGun", 38]]:
		player.ClearMainInventory()
		player.GiveItem(str(pair[0]), 1)
		player.SelectItemById(str(pair[0]))
		assert_int(player.SelectedItemBaseDamage).override_failure_message(
			"Damage mismatch for " + str(pair[0])).is_equal(int(pair[1]))
	# Accessories can be equipped and vanity armor fits its slot.
	for accessory in ["SpookyHook", "NecromanticScroll", "FestiveWings", "ChristmasHook", "WitchBroom", "ReindeerBells"]:
		player.ClearMainInventory()
		player.GiveItem(accessory, 1)
		assert_bool(player.EquipAccessory(accessory)).override_failure_message(
			"Could not equip " + accessory).is_true()
	for piece in ["ScarecrowHat", "ScarecrowShirt", "ScarecrowPants", "ElfHat", "ElfShirt", "ElfPants", "JackOLanternMask"]:
		player.ClearMainInventory()
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).override_failure_message(
			"Could not equip vanity " + piece).is_true()

	# Vanilla Recipe.cs 1844 / 1958: Mythril Anvil recipes with exact ingredients.
	player.ClearMainInventory()
	player.GiveItem("Pumpkin", 30)
	player.GiveItem("Ectoplasm", 5)
	player.GiveItem("HallowedBar", 10)
	assert_bool(player.CraftItem("PumpkinMoonMedallion")).override_failure_message(
		"Pumpkin Moon Medallion recipe should craft").is_true()
	assert_int(player.CountInventoryItem("PumpkinMoonMedallion")).is_equal(1)
	assert_int(player.CountInventoryItem("Pumpkin")).is_equal(0)
	assert_int(player.CountInventoryItem("Ectoplasm")).is_equal(0)
	assert_int(player.CountInventoryItem("HallowedBar")).is_equal(0)
	player.ClearMainInventory()
	player.GiveItem("Silk", 20)
	player.GiveItem("Ectoplasm", 5)
	player.GiveItem("SoulofFright", 5)
	assert_bool(player.CraftItem("NaughtyPresent")).override_failure_message(
		"Naughty Present recipe should craft").is_true()
	assert_int(player.CountInventoryItem("NaughtyPresent")).is_equal(1)
	player.ClearMainInventory()
	player.GiveItem("Silk", 19)
	player.GiveItem("Ectoplasm", 5)
	player.GiveItem("SoulofFright", 5)
	assert_bool(player.CraftItem("NaughtyPresent")).override_failure_message(
		"Naughty Present needs all 20 Silk").is_false()

	# Daytime refuses the medallion without consuming it.
	player.ClearMainInventory()
	player.GiveItem("PumpkinMoonMedallion", 2)
	assert_bool(player.SelectItemById("PumpkinMoonMedallion")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("PumpkinMoonMedallion")).is_equal(2)
	assert_bool(bool(events.PumpkinMoonActive)).is_false()

	# Night starts Pumpkin Moon at wave 1 with vanilla 25 point requirement.
	world.DayCycleNode.SetMinutes(1200.0)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("PumpkinMoonMedallion")).is_equal(1)
	assert_bool(bool(events.PumpkinMoonActive)).override_failure_message(
		"Pumpkin Moon should start at night").is_true()
	assert_str(str(events.ActiveMoonEvent)).is_equal("PumpkinMoon")
	assert_int(int(events.MoonEventWave)).is_equal(1)
	assert_int(int(events.MoonEventWaveRequired)).is_equal(25)
	assert_int(int(events.MoonEventWaveKills)).is_equal(0)
	# Vanilla spawn rosters: wave 1 only Scarecrows; wave 10 has no Pumpking/Mourning Wood;
	# wave 20 only bosses (Pumpking, Mourning Wood, Headless Horseman).
	assert_str(str(events.DescribeMoonEventPoolForTest(1))).is_equal("305:1")
	var pumpkin_wave10 := str(events.DescribeMoonEventPoolForTest(10))
	assert_bool(pumpkin_wave10.contains("327:")).is_true()
	assert_bool(pumpkin_wave10.contains("329:")).is_true()
	assert_bool(pumpkin_wave10.contains("305:")).is_true()
	assert_bool(pumpkin_wave10.contains("325:")).is_false()
	assert_bool(pumpkin_wave10.contains("326:")).is_false()
	var pumpkin_wave20 := str(events.DescribeMoonEventPoolForTest(20))
	assert_bool(pumpkin_wave20.contains("327:")).is_true()
	assert_bool(pumpkin_wave20.contains("325:")).is_true()
	assert_bool(pumpkin_wave20.contains("315:")).is_true()
	assert_bool(pumpkin_wave20.contains("330:")).is_false()
	assert_bool(pumpkin_wave20.contains("305:")).is_false()

	# Starting the other event while one is active does not consume the item.
	player.ClearMainInventory()
	player.GiveItem("NaughtyPresent", 1)
	player.SelectItemById("NaughtyPresent")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("NaughtyPresent")).is_equal(1)
	assert_bool(bool(events.FrostMoonActive)).is_false()
	assert_bool(bool(events.PumpkinMoonActive)).is_true()

	# Wave progression across vanilla point table up to endless wave 20.
	events.AddMoonEventPointsForTest(25)
	await get_tree().process_frame
	assert_int(int(events.MoonEventWave)).is_equal(2)
	assert_int(int(events.MoonEventWaveRequired)).is_equal(40)
	assert_int(int(events.MoonEventTotalPoints)).is_equal(25)
	for expected in [[3, 50], [4, 80], [5, 100], [6, 160], [7, 180], [8, 200], [9, 250], [10, 300]]:
		await _next_or_fail(events, int(expected[0]))
		assert_int(int(events.MoonEventWaveRequired)).is_equal(int(expected[1]))
	for wave in range(11, 21):
		await _next_or_fail(events, wave)
	assert_int(int(events.MoonEventWave)).is_equal(20)
	assert_int(int(events.MoonEventWaveRequired)).is_equal(0)
	events.CompleteMoonEventWaveForTest()
	await get_tree().process_frame
	assert_int(int(events.MoonEventWave)).override_failure_message(
		"Wave 20 should remain the endless boss wave").is_equal(20)

	# Wave HUD displays Pumpkin Moon title and wave percentage.
	events.set_process(true)
	for _i in range(16):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Moon event progress HUD should be visible").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(str(TranslationServer.translate("Game.Bestiary_Invasions.PumpkinMoon")))
	assert_bool(str(ui.InvasionProgressWaveText).contains("20")).is_true()
	events.ForceStopMoonEventForTest()
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"HUD should hide after moon event ends").is_false()

	# Naughty Present starts Frost Moon; dawn ends the event and cleans up enemies.
	player.ClearMainInventory()
	player.GiveItem("NaughtyPresent", 1)
	player.SelectItemById("NaughtyPresent")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(bool(events.FrostMoonActive)).is_true()
	assert_int(int(events.MoonEventWave)).is_equal(1)
	assert_int(int(events.MoonEventWaveRequired)).is_equal(25)
	# Frost Moon rosters: wave 10 has Everscream/Santa-NK1 but no Ice Queen; wave 15+
	# includes boss + fallback auxiliaries; wave 20 is the three-boss endless wave.
	var frost_wave10 := str(events.DescribeMoonEventPoolForTest(10))
	assert_bool(frost_wave10.contains("346:")).is_true()
	assert_bool(frost_wave10.contains("344:")).is_true()
	assert_bool(frost_wave10.contains("338:")).is_true()
	assert_bool(frost_wave10.contains("345:")).is_false()
	assert_bool(frost_wave10.contains("341:")).is_false()
	var frost_wave15 := str(events.DescribeMoonEventPoolForTest(15))
	for id in ["345:", "346:", "344:", "347:", "343:"]:
		assert_bool(frost_wave15.contains(str(id))).override_failure_message(
			"Frost wave 15 pool missing " + str(id)).is_true()
	assert_bool(frost_wave15.contains("338:")).is_false()
	var frost_wave20 := str(events.DescribeMoonEventPoolForTest(20))
	assert_bool(frost_wave20.contains("345:")).is_true()
	assert_bool(frost_wave20.contains("346:")).is_true()
	assert_bool(frost_wave20.contains("344:")).is_true()
	assert_bool(frost_wave20.contains("343:")).is_false()
	events.SpawnMoonEventWaveForTest()
	await get_tree().process_frame
	assert_int(events.MoonEventEnemyCount).override_failure_message(
		"Frost Moon should spawn an event enemy").is_greater_equal(1)
	world.DayCycleNode.TimeFrozen = false
	world.DayCycleNode.SetMinutes(300.0)
	for _i in range(4):
		await get_tree().process_frame
	assert_bool(bool(events.MoonEventActive)).override_failure_message(
		"Dawn should stop the moon event").is_false()
	assert_int(events.MoonEventEnemyCount).override_failure_message(
		"Dawn should clean up event enemies").is_equal(0)
	await Helper.dispose_world(self, world)

func test_moon_enemy_roster_scaling_and_wave_points() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.set_process(false)
	player.ClearMainInventory()
	player.GiveItem("PumpkinMoonMedallion", 1)
	player.SelectItemById("PumpkinMoonMedallion")
	world.DayCycleNode.SetMinutes(1200.0)
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(bool(events.PumpkinMoonActive)).is_true()
	var base: Vector3 = player.global_position

	# Wave 1 deterministic roster = Scarecrow (NPC 305): 500 HP / 18 def / 60 dmg / 6 frames.
	events.SetMoonEventWaveForTest(1)
	events.SpawnMoonEventWaveForTest()
	await get_tree().process_frame
	var scarecrow: Node = null
	for node in get_tree().get_nodes_in_group("moon_event_enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "MoonEnemy_305":
			scarecrow = node
	assert_object(scarecrow).override_failure_message("Wave 1 should spawn Scarecrow").is_not_null()
	if scarecrow != null:
		scarecrow.set_physics_process(false)
		assert_int(scarecrow.Health.MaxHealth).is_equal(500)
		assert_int(scarecrow.Health.Defense).is_equal(18)
		assert_int(scarecrow.ContactDamage).is_equal(60)
		var sprite = scarecrow.get_node("Hd2dSprite")
		assert_str(sprite.SpriteName).is_equal("NPC_305")
		assert_int(sprite.TotalFrames).is_equal(6)
		scarecrow.queue_free()
	await _clear_groups(["moon_event_enemy"])

	# Representative auxiliary roster entries (Classic stats from NPC.SetDefaults).
	var expected := [
		[315, 5000, 40, 130, "NPC_315", 11],
		[326, 1200, 32, 100, "NPC_326", 14],
		[329, 1800, 38, 80, "NPC_329", 10],
		[330, 1250, 44, 90, "NPC_330", 8],
		[338, 600, 18, 65, "NPC_338", 15],
		[341, 900, 32, 100, "NPC_341", 6],
		[342, 750, 26, 90, "NPC_342", 3],
		[343, 3500, 50, 140, "NPC_343", 10],
		[347, 1200, 28, 60, "NPC_347", 8],
		[348, 1800, 26, 80, "NPC_348", 9],
		[350, 900, 30, 70, "NPC_350", 20],
		[351, 2500, 40, 100, "NPC_351", 10],
		[352, 450, 8, 75, "NPC_352", 6],
	]
	for row in expected:
		var enemy = events.SpawnMoonEventEnemyForTest(int(row[0]), base + Vector3(2.0, 0.0, 0.0))
		assert_object(enemy).override_failure_message("Failed to spawn moon enemy %d" % int(row[0])).is_not_null()
		if enemy != null:
			enemy.set_physics_process(false)
			assert_int(enemy.Health.MaxHealth).override_failure_message(
				"HP mismatch for %d" % int(row[0])).is_equal(int(row[1]))
			assert_int(enemy.Health.Defense).is_equal(int(row[2]))
			assert_int(enemy.ContactDamage).is_equal(int(row[3]))
			var sprite = enemy.get_node("Hd2dSprite")
			assert_str(sprite.SpriteName).is_equal(str(row[4]))
			assert_int(sprite.TotalFrames).is_equal(int(row[5]))
	await _clear_groups(["moon_event_enemy"])

	# Expert/Master auxiliary scaling: HP x1.5/x1.9125, damage x1.5/x2.25.
	world.SetWorldDifficulty("Expert")
	var expert_enemy = events.SpawnMoonEventEnemyForTest(305, base + Vector3(2.0, 0.0, 0.0))
	assert_object(expert_enemy).is_not_null()
	if expert_enemy != null:
		expert_enemy.set_physics_process(false)
		assert_int(expert_enemy.Health.MaxHealth).is_equal(750)
		assert_int(expert_enemy.ContactDamage).is_equal(90)
		assert_int(expert_enemy.AttackDamage).is_equal(90)
	var expert_copter = events.SpawnMoonEventEnemyForTest(347, base + Vector3(4.0, 2.0, 0.0))
	assert_object(expert_copter).is_not_null()
	if expert_copter != null:
		expert_copter.set_physics_process(false)
		assert_int(expert_copter.ContactDamage).is_equal(90)
		assert_int(expert_copter.AttackDamage).override_failure_message(
			"Ranged enemy projectile damage should scale with difficulty (60*1.5=90)").is_equal(90)
	world.SetWorldDifficulty("Master")
	var master_enemy = events.SpawnMoonEventEnemyForTest(305, base + Vector3(3.0, 0.0, 0.0))
	assert_object(master_enemy).is_not_null()
	if master_enemy != null:
		master_enemy.set_physics_process(false)
		assert_int(master_enemy.Health.MaxHealth).override_failure_message(
			"Master Scarecrow HP should be round(500*3*0.75*0.85)=956").is_equal(956)
		assert_int(master_enemy.ContactDamage).is_equal(135)
		assert_int(master_enemy.AttackDamage).is_equal(135)
	world.SetWorldDifficulty("Classic")
	events.SetMoonEventWaveForTest(20)

	# Non-boss vanilla moon drops: Scarecrow gated 1/10 one vanity piece; Headless Horseman
	# gated 1/20 mask only during Pumpkin Moon; Zombie Elf 1/200 elf pieces any time.
	var scarecrow_seen := {}
	for seed in range(1000):
		var drop_text := str(world.RollMoonEventEnemyDropsForTest(305, "Classic", 20, true, false, seed))
		if drop_text.is_empty():
			continue
		assert_bool(drop_text in ["ScarecrowHat", "ScarecrowShirt", "ScarecrowPants"]).override_failure_message(
			"Unexpected Scarecrow drop " + drop_text).is_true()
		scarecrow_seen[drop_text] = true
		assert_bool(str(world.RollMoonEventEnemyDropsForTest(305, "Classic", 20, false, true, seed)).is_empty()).is_true()
	assert_int(scarecrow_seen.size()).override_failure_message(
		"Scarecrow gated roll should cover all 3 pieces").is_equal(3)
	var mask_seen := false
	for seed in range(1000):
		var drop_text := str(world.RollMoonEventEnemyDropsForTest(315, "Classic", 20, true, false, seed))
		if drop_text == "JackOLanternMask":
			mask_seen = true
		else:
			assert_str(drop_text).is_equal("")
		assert_str(str(world.RollMoonEventEnemyDropsForTest(315, "Classic", 20, false, true, seed))).is_equal("")
	assert_bool(mask_seen).override_failure_message(
		"Headless Horseman should drop JackOLanternMask under Pumpkin Moon").is_true()
	var elf_seen := {}
	for seed in range(2000):
		var drop_text := str(world.RollMoonEventEnemyDropsForTest(338, "Classic", 20, false, true, seed))
		if drop_text.is_empty():
			continue
		assert_bool(drop_text in ["ElfHat", "ElfShirt", "ElfPants"]).override_failure_message(
			"Unexpected Zombie Elf drop " + drop_text).is_true()
		elf_seen[drop_text] = true
	assert_int(elf_seen.size()).override_failure_message(
		"Zombie Elf 1/200 roll should cover all 3 pieces").is_equal(3)
	events.SetMoonEventWaveForTest(1)

	# Killing a wave enemy awards its vanilla point value and advances the wave.
	var target = events.SpawnMoonEventEnemyForTest(305, base + Vector3(1.0, 0.0, 0.0))
	if target != null:
		target.set_physics_process(false)
		target.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.MoonEventWaveKills)).override_failure_message(
		"Scarecrow kill should award 1 point").is_equal(1)
	events.AddMoonEventPointsForTest(24)
	await get_tree().process_frame
	assert_int(int(events.MoonEventWave)).is_equal(2)
	await Helper.dispose_world(self, world)

func test_moon_bosses_stats_scaling_sprites_and_attacks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(false)
	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, -8.0)
	for boss_id in ["MourningWood", "Pumpking", "Everscream", "IceQueen", "SantaNK1"]:
		var meta: Dictionary = BOSS_STATS[boss_id]
		var boss = world.SpawnManager.SpawnBossAt(str(boss_id), base)
		assert_object(boss).override_failure_message(str(boss_id) + " did not spawn").is_not_null()
		if boss == null:
			continue
		await get_tree().physics_frame
		assert_int(boss.Health.MaxHealth).override_failure_message(
			"HP mismatch for " + str(boss_id)).is_equal(int(meta["hp"]))
		assert_int(boss.Health.Defense).is_equal(int(meta["def"]))
		assert_int(boss.ContactDamage).is_equal(int(meta["dmg"]))
		assert_bool(bool(boss.IsMoonEventBoss)).is_true()
		var sprite = boss.MainSprite
		assert_object(sprite).is_not_null()
		if sprite != null:
			assert_str(str(sprite.SpriteName)).is_equal(str(meta["sprite"]))
			assert_int(int(sprite.TotalFrames)).is_equal(int(meta["frames"]))
		assert_object(load("res://resources/images/%s.png" % str(meta["sprite"]))).is_not_null()
		if boss_id == "Pumpking":
			assert_int(int(boss.MoonEventArmCount)).override_failure_message(
				"Pumpking should attach two NPC_328 blade arms").is_equal(2)
			boss.ForceMoonEventAttack("Volley")
		elif boss_id == "MourningWood":
			boss.ForceMoonEventAttack("Volley")
		elif boss_id == "Everscream":
			boss.ForceMoonEventAttack("Volley")
		elif boss_id == "IceQueen":
			boss.ForceMoonEventAttack("Icicle")
		elif boss_id == "SantaNK1":
			boss.ForceMoonEventAttack("MachineGun")
		for _i in range(4):
			await get_tree().physics_frame
		assert_int(int(boss.MoonEventAttackCount)).override_failure_message(
			str(boss_id) + " attack count").is_greater_equal(1)
		assert_int(int(boss.MoonEventHazardsSpawned)).override_failure_message(
			str(boss_id) + " should spawn moon hazards").is_greater_equal(1)
		var hazard_sprite := ""
		var hazard_damage := 0
		for proj in get_tree().get_nodes_in_group("moon_projectile"):
			if is_instance_valid(proj):
				hazard_sprite = str(proj.SpriteName)
				hazard_damage = int(proj.Damage)
				break
		match boss_id:
			"MourningWood":
				assert_str(hazard_sprite).is_equal("Projectile_325")
				assert_int(hazard_damage).is_equal(50)
			"Pumpking":
				assert_bool(hazard_sprite.begins_with("Projectile_32")).is_true()
				assert_int(hazard_damage).is_equal(40)
			"Everscream":
				assert_str(hazard_sprite).is_equal("Projectile_345")
				assert_int(hazard_damage).is_equal(43)
			"IceQueen":
				assert_str(hazard_sprite).is_equal("Projectile_348")
				assert_int(hazard_damage).is_equal(42)
			"SantaNK1":
				assert_str(hazard_sprite).is_equal("Projectile_180")
				assert_int(hazard_damage).is_equal(36)
		await _clear_combat()

	# Expert/Master boss scaling: life x0.65, Master x0.85, damage x0.75.
	world.SetWorldDifficulty("Expert")
	var expert = world.SpawnManager.SpawnBossAt("MourningWood", base)
	assert_object(expert).is_not_null()
	if expert != null:
		await get_tree().physics_frame
		assert_int(expert.Health.MaxHealth).is_equal(18200)
		assert_int(expert.Health.Defense).is_equal(34)
		assert_int(expert.ContactDamage).is_equal(180)
	await _clear_combat()
	world.SetWorldDifficulty("Master")
	var master = world.SpawnManager.SpawnBossAt("MourningWood", base)
	assert_object(master).is_not_null()
	if master != null:
		await get_tree().physics_frame
		assert_int(master.Health.MaxHealth).override_failure_message(
			"Master Mourning Wood HP should be 14000*3*0.65*0.85=23205").is_equal(23205)
		assert_int(master.ContactDamage).is_equal(270)
	await _clear_combat()
	world.SetWorldDifficulty("Classic")
	# Verify boss head icons copied for boss bar/bestiary.
	for head in [3, 6, 10, 13, 17]:
		assert_object(load("res://resources/images/NPC_Head_Boss_%d.png" % int(head))).is_not_null()
	await Helper.dispose_world(self, world)

func test_moon_boss_drops_catalog_and_actual_deaths() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	player.set_physics_process(false)

	var allowed := {
		"MourningWood": ["SpookyWood", "SpookyHook", "SpookyTwig", "StakeLauncher", "Stake", "CursedSapling",
			"NecromanticScroll", "MourningWoodTrophy", "WitchBroom", "MourningWoodMasterTrophy", "SpookyWoodMountItem"],
		"Pumpking": ["CandyCornRifle", "CandyCorn", "JackOLanternLauncher", "ExplosiveJackOLantern",
			"BlackFairyDust", "TheHorsemansBlade", "BatScepter", "RavenStaff", "ScytheWhip", "SpiderEgg",
			"PumpkingTrophy", "PumpkingMasterTrophy", "PumpkingPetItem"],
		"Everscream": ["FestiveWings", "ChristmasHook", "ChristmasTreeSword", "Razorpine",
			"EverscreamTrophy", "EverscreamMasterTrophy", "EverscreamPetItem"],
		"IceQueen": ["ReindeerBells", "BabyGrinchMischiefWhistle", "BlizzardStaff", "SnowmanCannon",
			"NorthPole", "IceQueenTrophy", "IceQueenMasterTrophy", "IceQueenPetItem"],
		"SantaNK1": ["ElfMelter", "ChainGun", "SantaNTrophyPlaceholder", "SantaNK1Trophy",
			"SantankMasterTrophy", "SantankMountItem"],
	}
	# Correct Santa allowed list without placeholder.
	allowed["SantaNK1"] = ["ElfMelter", "ChainGun", "SantaNK1Trophy", "SantankMasterTrophy", "SantankMountItem"]

	# SpookyWood drops even outside the event; gated loot requires the matching event.
	var outside = _split_drops(str(world.RollMoonBossDropsForTest("MourningWood", "Classic", 0, false, 0)))
	assert_bool(outside.has("SpookyWood")).is_true()
	for id in outside:
		assert_str(str(id)).is_equal("SpookyWood")
	assert_bool(_split_drops(str(world.RollMoonBossDropsForTest("Pumpking", "Classic", 0, false, 0))).is_empty()).is_true()

	for boss_id in allowed.keys():
		var pool: Array = allowed[boss_id]
		var seen := {}
		for seed in range(200):
			for id in _split_drops(str(world.RollMoonBossDropsForTest(str(boss_id), "Classic", 20, true, seed))):
				assert_bool(pool.has(id)).override_failure_message(
					"%s classic dropped unexpected %s" % [boss_id, id]).is_true()
				seen[id] = true
		# Core expected items show up across 200 rolls at wave 20.
		if boss_id == "MourningWood":
			for id in ["SpookyWood", "MourningWoodTrophy"]:
				assert_bool(seen.has(id)).override_failure_message(
					"MourningWood drop coverage missing " + str(id)).is_true()
		elif boss_id == "Pumpking":
			assert_bool(seen.has("PumpkingTrophy")).is_true()
		elif boss_id == "Everscream":
			for id in ["EverscreamTrophy", "Razorpine", "ChristmasTreeSword", "ChristmasHook", "FestiveWings"]:
				assert_bool(seen.has(id)).override_failure_message(
					"Everscream drop coverage missing " + str(id)).is_true()
		elif boss_id == "IceQueen":
			for id in ["IceQueenTrophy", "ReindeerBells", "BabyGrinchMischiefWhistle", "BlizzardStaff"]:
				assert_bool(seen.has(id)).override_failure_message(
					"IceQueen drop coverage missing " + str(id)).is_true()
		elif boss_id == "SantaNK1":
			for id in ["SantaNK1Trophy", "ElfMelter", "ChainGun"]:
				assert_bool(seen.has(id)).override_failure_message(
					"SantaNK1 drop coverage missing " + str(id)).is_true()
		# Master relics are guaranteed by the gated Master drop rule at wave 20.
		var relic: String = {
			"MourningWood": "MourningWoodMasterTrophy", "Pumpking": "PumpkingMasterTrophy",
			"Everscream": "EverscreamMasterTrophy", "IceQueen": "IceQueenMasterTrophy",
			"SantaNK1": "SantankMasterTrophy",
		}[boss_id]
		var master_drops := _split_drops(str(world.RollMoonBossDropsForTest(str(boss_id), "Master", 20, true, 3)))
		assert_bool(master_drops.has(relic)).override_failure_message(
			"%s Master wave 20 should always drop %s" % [boss_id, relic]).is_true()

	# Actual event death: Master wave 20 Everscream drops relic, gated loot and awards points.
	events.set_process(false)
	world.DayCycleNode.SetMinutes(1200.0)
	player.ClearMainInventory()
	player.GiveItem("NaughtyPresent", 1)
	player.SelectItemById("NaughtyPresent")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_bool(bool(events.FrostMoonActive)).is_true()
	world.SetWorldDifficulty("Master")
	events.SetMoonEventWaveForTest(20)
	var boss = events.SpawnMoonEventBossForTest("Everscream", player.global_position + Vector3(0.0, 4.0, -8.0))
	assert_object(boss).is_not_null()
	if boss != null:
		boss.set_physics_process(false)
		boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().process_frame
	assert_int(_count_dropped("EverscreamMasterTrophy")).override_failure_message(
		"Master Everscream should drop relic").is_equal(1)
	var gated_drop := (_count_dropped("FestiveWings") + _count_dropped("ChristmasHook") +
		_count_dropped("ChristmasTreeSword") + _count_dropped("Razorpine"))
	assert_int(gated_drop).override_failure_message(
		"Everscream should drop one weapon or wings").is_equal(1)
	assert_int(int(events.MoonEventWaveKills)).override_failure_message(
		"Everscream should award 50*2.5=125 Master points").is_greater_equal(125)
	events.ForceStopMoonEventForTest()
	await _clear_combat()
	world.SetWorldDifficulty("Classic")

	# Non-event classic Mourning Wood drops only SpookyWood (30-50) and no relic/trophy.
	var before_wood := _count_dropped("SpookyWood")
	var before_trophy := _count_dropped("MourningWoodTrophy")
	var solo = world.SpawnManager.SpawnBossAt("MourningWood", player.global_position + Vector3(0.0, 3.0, -7.0))
	assert_object(solo).is_not_null()
	if solo != null:
		solo.set_physics_process(false)
		solo.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		await get_tree().process_frame
		await get_tree().process_frame
	var wood_drop := _count_dropped("SpookyWood") - before_wood
	assert_bool(wood_drop >= 30 and wood_drop <= 50).override_failure_message(
		"Classic Mourning Wood should drop 30-50 SpookyWood, got %d" % wood_drop).is_true()
	assert_int(_count_dropped("MourningWoodTrophy")).is_equal(before_trophy)
	assert_int(_count_dropped("MourningWoodMasterTrophy")).is_equal(0)
	await Helper.dispose_world(self, world)
