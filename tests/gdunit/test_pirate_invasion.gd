class_name TestPirateInvasion
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-20B Pirate Invasion:
# - Pirate Map (1315) start item, 38 drops/vanity/golden furniture items, ItemDropDatabase
#   RegisterPirateDrops + RegisterBossTrophies (Flying Dutchman Trophy/Relic/Black Spot).
# - event start (180 size), vanilla NPC.cs invasionType==3 spawn pool (491 after 50%,
#   216 unique captain, 215/252/214/213/212), kill deductions (216=5, 491=10, others=1),
#   HUD title/Extra_11/Cleared %, localized messages, completion + DownedPirates.
# - Pirate enemies 212-216/252/662 stats, scaling, projectiles 180/82/240, Captain
#   heavy cannonball and Pirate's Curse spawn.
# - Flying Dutchman ship 491 (invulnerable 50/100/0, cannon-based boss bar), four NPC 492 cannons
#   (2000/20/30, Expert 0.85 tweak), Projectile 240 cannonballs, hull death + drops.
# - mid-event save roundtrip, network snapshot HUD sync and DownedPirates flag.

const GOLDEN_FURNITURE := [
	"GoldenChair", "GoldenToilet", "GoldenDoor", "GoldenTable", "GoldenBed",
	"GoldenPiano", "GoldenDresser", "GoldenSofa", "GoldenSink", "GoldenChest",
	"GoldenBathtub", "GoldenWorkbench", "GoldenClock", "GoldenLamp", "GoldenBookcase",
	"GoldenChandelier", "GoldenLantern", "GoldenCandelabra", "GoldenCandle",
]

const ITEM_ICON_IDS := [
	1315, 905, 855, 854, 2584, 3033, 672, 5460, 4471, 4792, 3359, 4940,
	1277, 1278, 1279, 1280, 3263, 3264, 3265,
	1704, 1705, 1710, 1716, 1720, 2379, 2389, 2405, 2843, 3885, 2663, 3910,
	2238, 2133, 2137, 2143, 2147, 2151, 2155, 3904,
]

const ITEM_IDS := [
	"PirateMap", "CoinGun", "PirateStaff", "Cutlass", "DeadCellsBarrelLauncher",
	"LuckyCoin", "DiscountCard", "GoldRing", "PirateMinecart", "PirateShipMountItem",
	"FlyingDutchmanTrophy", "FlyingDutchmanMasterTrophy",
	"SailorHat", "EyePatch", "SailorShirt", "SailorPants",
	"BuccaneerBandana", "BuccaneerShirt", "BuccaneerPants",
	"GoldenChair", "GoldenToilet", "GoldenDoor", "GoldenTable", "GoldenBed",
	"GoldenPiano", "GoldenDresser", "GoldenSofa", "GoldenSink", "GoldenChest",
	"GoldenBathtub", "GoldenWorkbench", "GoldenClock", "GoldenLamp", "GoldenBookcase",
	"GoldenChandelier", "GoldenLantern", "GoldenCandelabra", "GoldenCandle",
	"GoldenPlatform",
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
	await _clear_groups(["boss", "boss_minion", "boss_part", "boss_projectile",
		"pirate_projectile", "pirate_enemy", "pirate_boss", "pirate_ship_cannon",
		"dropped_item"])
	# Part cleanup can trigger hull death during the following physics tick; clear
	# any drops/projectiles spawned by that death as well.
	await _clear_groups(["pirate_projectile", "dropped_item", "boss", "boss_part"])

func _count_dropped(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			total += int(d.Amount)
	return total

func _count_golden_dropped() -> int:
	var total := 0
	for id in GOLDEN_FURNITURE:
		total += _count_dropped(str(id))
	return total

func _golden_count_in_text(text: String) -> int:
	var total := 0
	for entry in text.split(",", false):
		if str(entry) in GOLDEN_FURNITURE:
			total += 1
	return total

func _max_pirate_projectile_damage(sprite_name: String) -> int:
	var best := 0
	for proj in get_tree().get_nodes_in_group("pirate_projectile"):
		if is_instance_valid(proj) and str(proj.SpriteName) == sprite_name:
			best = maxi(best, int(proj.Damage))
	return best

func _count_pirate_projectile(sprite_name: String) -> int:
	var count := 0
	for proj in get_tree().get_nodes_in_group("pirate_projectile"):
		if is_instance_valid(proj) and str(proj.SpriteName) == sprite_name:
			count += 1
	return count

func _has_any_drop(ids: Array) -> bool:
	for id in ids:
		if _count_dropped(str(id)) > 0:
			return true
	return false

func test_pirate_items_icons_localization_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for id in ITEM_ICON_IDS:
		assert_object(load("res://resources/images/Item_%d.png" % int(id))).override_failure_message(
			"Missing pirate item icon Item_%d" % int(id)).is_not_null()
	for item_id in ITEM_IDS:
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(player.CountInventoryItem(str(item_id))).override_failure_message(
			"Pirate item not registered: " + str(item_id)).is_equal(1)
		assert_bool(player.SelectItemById(str(item_id))).override_failure_message(
			"Could not select " + str(item_id)).is_true()
		for locale in ["en-US", "zh-Hans"]:
			TranslationServer.set_locale(locale)
			var key := "Items.ItemName." + str(item_id)
			var name_text := str(TranslationServer.translate(key))
			assert_bool(name_text != key and not name_text.is_empty()).override_failure_message(
				"Missing %s localization for %s" % [locale, item_id]).is_true()
	TranslationServer.set_locale("en-US")

	# Vanilla Item.cs combat values.
	for pair in [["Cutlass", 53], ["PirateStaff", 40], ["DeadCellsBarrelLauncher", 100], ["CoinGun", 0]]:
		player.ClearMainInventory()
		player.GiveItem(str(pair[0]), 1)
		player.SelectItemById(str(pair[0]))
		assert_int(int(player.SelectedItemBaseDamage)).override_failure_message(
			"Damage mismatch for " + str(pair[0])).is_equal(int(pair[1]))

	for accessory in ["LuckyCoin", "DiscountCard", "GoldRing", "PirateMinecart", "PirateShipMountItem"]:
		player.ClearMainInventory()
		player.GiveItem(accessory, 1)
		assert_bool(player.EquipAccessory(accessory)).override_failure_message(
			"Could not equip " + accessory).is_true()
	for piece in ["SailorHat", "EyePatch", "SailorShirt", "SailorPants",
			"BuccaneerBandana", "BuccaneerShirt", "BuccaneerPants"]:
		player.ClearMainInventory()
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).override_failure_message(
			"Could not equip vanity " + piece).is_true()

	var allowed_regular := [
		"CoinGun", "LuckyCoin", "DiscountCard", "PirateStaff", "GoldRing", "Cutlass",
		"DeadCellsBarrelLauncher", "SailorHat", "EyePatch", "SailorShirt", "SailorPants",
		"BuccaneerBandana", "BuccaneerShirt", "BuccaneerPants", "GoldenPlatform",
	]
	for id in GOLDEN_FURNITURE:
		allowed_regular.append(id)
	var seen_212 := {}
	var platform_amount := -1
	for seed in range(20000):
		var drop_text := str(world.RollPirateEnemyDropsForTest(212, seed))
		for entry in drop_text.split(",", false):
			assert_bool(entry in allowed_regular).override_failure_message(
				"Unexpected Deckhand/Corsair/Deadeye/Crossbower drop: " + str(entry)).is_true()
			seen_212[entry] = true
		if drop_text.contains("GoldenPlatform") and platform_amount < 0:
			platform_amount = drop_text.split("GoldenPlatform").size() - 1
	assert_int(platform_amount).override_failure_message(
		"Golden Platform amount should be 80-130").is_greater_equal(80)
	assert_int(platform_amount).is_less_equal(130)
	for required in ["CoinGun", "LuckyCoin", "DiscountCard", "PirateStaff", "GoldRing",
			"Cutlass", "DeadCellsBarrelLauncher", "SailorHat", "EyePatch", "SailorShirt",
			"SailorPants", "BuccaneerBandana", "BuccaneerShirt", "BuccaneerPants", "GoldenPlatform"]:
		assert_bool(seen_212.has(required)).override_failure_message(
			"Regular pirate drop table never produced " + str(required)).is_true()
	var missing_golden: Array = []
	for id in GOLDEN_FURNITURE:
		if not seen_212.has(str(id)):
			missing_golden.append(str(id))
	assert_int(seen_212.size()).override_failure_message(
		"Regular pirate drops should cover all 19 golden furniture pieces (seen=%d missing=%s)" % [
			seen_212.size(), str(missing_golden)]).is_greater_equal(34)

	var seen_216 := {}
	var captain_allowed := ["CoinGun", "LuckyCoin", "DiscountCard", "PirateStaff", "GoldRing",
		"Cutlass", "DeadCellsBarrelLauncher"]
	for seed in range(3000):
		var drop_text := str(world.RollPirateEnemyDropsForTest(216, seed))
		for entry in drop_text.split(",", false):
			assert_bool(entry in captain_allowed).override_failure_message(
				"Unexpected Captain drop: " + str(entry)).is_true()
			seen_216[entry] = true
	assert_bool(seen_216.has("Cutlass")).override_failure_message(
		"Captain 1/50 Cutlass drop should appear").is_true()
	assert_bool(seen_216.has("DeadCellsBarrelLauncher")).is_true()
	for npc_id in [252, 662, 492]:
		assert_str(str(world.RollPirateEnemyDropsForTest(npc_id, 1))).is_equal("")

	# Flying Dutchman (491): guaranteed one golden furniture piece, 1/10 trophy,
	# 1/15 accessory/weapon rates, Master relic always + 1/4 The Black Spot.
	var classic_seen := {}
	var classic_trophy := 0
	var classic_bad := false
	for seed in range(1500):
		var drop_text := str(world.RollPirateShipDropsForTest("Classic", seed))
		var golden := _golden_count_in_text(drop_text)
		assert_int(golden).override_failure_message(
			"Flying Dutchman must always drop exactly one golden furniture piece").is_equal(1)
		if drop_text.contains("FlyingDutchmanMasterTrophy") or drop_text.contains("PirateShipMountItem"):
			classic_bad = true
		if drop_text.contains("FlyingDutchmanTrophy"):
			classic_trophy += 1
		for entry in drop_text.split(",", false):
			if str(entry) in GOLDEN_FURNITURE:
				continue
			if entry == "FlyingDutchmanTrophy" or entry in [
				"CoinGun", "LuckyCoin", "DiscountCard", "PirateStaff", "GoldRing",
				"PirateMinecart", "Cutlass", "DeadCellsBarrelLauncher",
			]:
				classic_seen[entry] = true
			else:
				assert_bool(false).override_failure_message(
					"Unexpected Classic Dutchman drop: " + str(entry)).is_true()
	assert_bool(classic_bad).override_failure_message(
		"Master-only drops must not appear in Classic").is_false()
	assert_int(classic_trophy).is_greater_equal(100)
	for required in ["CoinGun", "LuckyCoin", "DiscountCard", "PirateStaff", "GoldRing",
			"PirateMinecart", "Cutlass", "DeadCellsBarrelLauncher", "FlyingDutchmanTrophy"]:
		assert_bool(classic_seen.has(required)).override_failure_message(
			"Flying Dutchman drop table never produced " + str(required)).is_true()

	var master_missing_relic := 0
	var master_pet := 0
	for seed in range(800):
		var drop_text := str(world.RollPirateShipDropsForTest("Master", seed))
		if not drop_text.contains("FlyingDutchmanMasterTrophy"):
			master_missing_relic += 1
		if drop_text.contains("PirateShipMountItem"):
			master_pet += 1
		assert_int(_golden_count_in_text(drop_text)).is_equal(1)
	assert_int(master_missing_relic).is_equal(0)
	assert_bool(master_pet >= 100).override_failure_message(
		"Master Dutchman should drop The Black Spot about 1/4 of the time (got %d/800)" % master_pet).is_true()
	await Helper.dispose_world(self, world)

func test_pirate_map_invasion_pool_hud_and_completion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var events = world.WorldEvents
	events.set_process(false)

	player.ClearMainInventory()
	player.GiveItem("PirateMap", 2)
	player.SelectItemById("PirateMap")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(str(events.ActiveInvasion)).is_equal("PirateInvasion")
	assert_bool(bool(events.PirateInvasionActive)).is_true()
	assert_int(int(events.PirateInvasionSizeStart)).is_equal(180)
	assert_int(int(events.PirateInvasionSize)).is_equal(180)
	assert_int(int(events.InvasionProgress)).is_equal(0)
	assert_int(player.CountInventoryItem("PirateMap")).is_equal(1)

	# A second map is not consumed while an invasion is active.
	player.SelectItemById("PirateMap")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("PirateMap")).is_equal(1)

	# HUD: title "Pirate Invasion", Extra_11 icon, "Cleared X%" text, arrival message.
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Pirate Invasion progress HUD should be visible").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Game.Bestiary_Invasions.Pirates")))
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_11.png")).override_failure_message(
		"Pirate HUD should use Extra_11 invasion icon, got '%s'" % str(ui.InvasionProgressIconTexture)).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("0%")).is_true()
	assert_str(str(ui.StatusFeedText(int(ui.StatusFeedCount) - 1))).is_equal(
		str(TranslationServer.translate("Legacy.LegacyMisc.27")))

	# Vanilla NPC.cs invasionType==3 spawn pool.
	var pool_seen := {}
	var ship_seen := false
	var captain_seen := false
	for seed in range(3000):
		var early := int(events.RollPirateInvasionNpcForTest(100, 180, false, false, seed))
		assert_bool(early != 491).override_failure_message(
			"Flying Dutchman must not spawn before the second half of the invasion").is_true()
		var blocked_ship := int(events.RollPirateInvasionNpcForTest(50, 180, true, false, seed))
		assert_bool(blocked_ship != 491).override_failure_message(
			"A second Flying Dutchman must not spawn while one is alive").is_true()
		var blocked_captain := int(events.RollPirateInvasionNpcForTest(50, 180, true, true, seed))
		assert_bool(blocked_captain != 216).override_failure_message(
			"A second Pirate Captain must not spawn while one is alive").is_true()
		var late := int(events.RollPirateInvasionNpcForTest(50, 180, false, false, seed))
		assert_bool(late in [212, 213, 214, 215, 216, 252, 491]).override_failure_message(
			"Unexpected Pirate pool NPC %d" % late).is_true()
		pool_seen[late] = true
		if late == 491:
			ship_seen = true
		if late == 216:
			captain_seen = true
	for required_id in [212, 213, 214, 215, 252]:
		assert_bool(pool_seen.has(required_id)).override_failure_message(
			"Pirate spawn pool never produced NPC %d" % required_id).is_true()
	assert_bool(ship_seen).override_failure_message(
		"Flying Dutchman (491) should spawn after 50% progress").is_true()
	assert_bool(captain_seen).override_failure_message(
		"Pirate Captain (216) should appear in the pool").is_true()

	# Vanilla checkDead deductions: 212=-1, 216=-5, 662=-1, 252=-1, 492=-1.
	events.SpawnPirateWaveForTest()
	await get_tree().process_frame
	var live = get_tree().get_nodes_in_group("pirate_enemy").size() + \
		get_tree().get_nodes_in_group("pirate_boss").size()
	assert_int(live).override_failure_message(
		"Pirate wave helper should spawn an enemy or the Flying Dutchman").is_greater_equal(1)
	await _clear_combat()

	var base: Vector3 = player.global_position + Vector3(2.0, 0.2, -2.0)
	var deckhand = events.SpawnPirateEnemyForTest(212, base)
	assert_object(deckhand).is_not_null()
	if deckhand != null:
		deckhand.set_physics_process(false)
		deckhand.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.PirateInvasionSize)).is_equal(179)
	var captain = events.SpawnPirateEnemyForTest(216, base + Vector3(1.5, 0.0, 0.0))
	assert_object(captain).is_not_null()
	if captain != null:
		captain.set_physics_process(false)
		captain.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.PirateInvasionSize)).override_failure_message(
		"NPC 216 Pirate Captain kill should deduct 5").is_equal(174)
	var ghost: Node = null
	for node in get_tree().get_nodes_in_group("pirate_enemy"):
		if is_instance_valid(node) and int(node.NpcId) == 662:
			ghost = node
	assert_object(ghost).override_failure_message(
		"Captain death should spawn Pirate's Curse (NPC 662)").is_not_null()
	if ghost != null:
		ghost.set_physics_process(false)
		ghost.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.PirateInvasionSize)).is_equal(173)
	var parrot = events.SpawnPirateEnemyForTest(252, base + Vector3(0.0, 2.0, 0.0))
	assert_object(parrot).is_not_null()
	if parrot != null:
		parrot.set_physics_process(false)
		parrot.Health.Kill()
		await get_tree().process_frame
	events.NotifyPirateEnemyKilled(492)
	assert_int(int(events.PirateInvasionSize)).override_failure_message(
		"NPC 492 Dutchman Cannon kill should deduct 1 to 171").is_equal(171)

	# Bring progress to 30% (54 points spent out of 180), check HUD cleared text.
	for _i in range(45):
		events.NotifyPirateEnemyKilled(212)
	assert_int(int(events.PirateInvasionSize)).is_equal(126)
	assert_int(int(events.InvasionProgress)).is_equal(30)
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(str(ui.InvasionProgressWaveText).contains("30%")).override_failure_message(
		"Pirate HUD should show Cleared 30%%, got '%s'" % str(ui.InvasionProgressWaveText)).is_true()
	assert_bool(absf(float(ui.InvasionProgressFraction) - 0.30) < 0.02).is_true()

	for _i in range(140):
		if not bool(events.PirateInvasionActive):
			break
		events.NotifyPirateEnemyKilled(212)
	assert_bool(bool(events.PirateInvasionActive)).is_false()
	assert_str(str(events.ActiveInvasion)).is_equal("")
	assert_int(int(events.PirateInvasionSize)).is_equal(0)
	assert_bool(bool(world.IsPirateInvasionDefeated())).override_failure_message(
		"Completing the Pirate Invasion should set downedPirates").is_true()
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Pirate HUD should hide after completion").is_false()
	assert_str(str(ui.StatusFeedText(int(ui.StatusFeedCount) - 1))).is_equal(
		str(TranslationServer.translate("Legacy.LegacyMisc.24")))
	await Helper.dispose_world(self, world)

func test_pirate_enemies_stats_scaling_and_projectiles() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.set_process(false)
	var base: Vector3 = player.global_position + Vector3(2.5, 0.1, -3.0)
	for nid in [212, 213, 214, 215, 216, 252, 491, 492, 662]:
		assert_object(load("res://resources/images/NPC_%d.png" % nid)).override_failure_message(
			"Missing pirate NPC sprite NPC_%d" % nid).is_not_null()
	for pid in [82, 180, 240]:
		assert_object(load("res://resources/images/Projectile_%d.png" % pid)).is_not_null()
	for extra in [11, 40, 41, 42, 43, 44, 45]:
		assert_object(load("res://resources/images/Extra_%d.png" % extra)).is_not_null()

	# [npcId, HP, defense, contact, shotDamage, heavyShot, sprite, frames, projectile]
	var expected := [
		[212, 300, 17, 35, 0, 0, "NPC_212", 16, ""],
		[213, 450, 22, 50, 0, 0, "NPC_213", 16, ""],
		[214, 225, 14, 30, 25, 0, "NPC_214", 20, "Projectile_180"],
		[215, 350, 20, 35, 35, 0, "NPC_215", 20, "Projectile_82"],
		[216, 3000, 30, 70, 30, 100, "NPC_216", 20, "Projectile_180"],
		[252, 100, 12, 80, 0, 0, "NPC_252", 5, ""],
		[662, 500, 22, 75, 0, 0, "NPC_662", 4, ""],
	]
	for row in expected:
		var npc_id := int(row[0])
		var enemy = events.SpawnPirateEnemyForTest(npc_id, base + Vector3((npc_id % 5) * 0.5, 0.0, 0.0))
		assert_object(enemy).override_failure_message(
			"Failed to spawn pirate enemy %d" % npc_id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			"HP mismatch for %d" % npc_id).is_equal(int(row[1]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[2]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[3]))
		assert_int(int(enemy.AttackDamage)).is_equal(int(row[3]))
		assert_int(int(enemy.ShotDamage)).override_failure_message(
			"Shot damage mismatch for %d" % npc_id).is_equal(int(row[4]))
		assert_int(int(enemy.HeavyShotDamage)).override_failure_message(
			"Heavy shot damage mismatch for %d" % npc_id).is_equal(int(row[5]))
		var sprite = enemy.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).is_equal(str(row[6]))
		assert_int(int(sprite.TotalFrames)).is_equal(int(row[7]))
		assert_str(str(enemy.ProjectileSprite)).is_equal(str(row[8]))
		if npc_id == 662:
			var quad = sprite.get_node("Hd2dQuad")
			var mat = quad.material_override
			assert_object(mat).is_not_null()
			if mat != null:
				assert_bool(float(mat.albedo_color.a) < 0.95).override_failure_message(
					"Pirate's Curse should render translucent cyan").is_true()
		enemy.queue_free()
	await _clear_groups(["pirate_enemy"])

	for row in [[214, "Projectile_180", 25], [215, "Projectile_82", 35]]:
		var shooter = events.SpawnPirateEnemyForTest(int(row[0]), base)
		assert_object(shooter).is_not_null()
		if shooter == null:
			continue
		shooter.set_physics_process(false)
		shooter.ForceAttackNowForTest()
		await get_tree().process_frame
		assert_int(_max_pirate_projectile_damage(str(row[1]))).override_failure_message(
			"Projectile damage mismatch for NPC %d" % int(row[0])).is_equal(int(row[2]))
		shooter.queue_free()
		await _clear_groups(["pirate_projectile", "pirate_enemy"])

	var cap = events.SpawnPirateEnemyForTest(216, base)
	assert_object(cap).is_not_null()
	if cap != null:
		cap.set_physics_process(false)
		cap.ForceAttackNowForTest()
		await get_tree().process_frame
		assert_int(_max_pirate_projectile_damage("Projectile_180")).is_equal(30)
		cap.ForceHeavyAttackNowForTest()
		await get_tree().process_frame
		assert_int(_max_pirate_projectile_damage("Projectile_240")).override_failure_message(
			"Captain heavy cannonball should deal 100").is_equal(100)
		assert_int(int(cap.AttackCount)).is_equal(2)
		cap.Health.Kill()
		await get_tree().process_frame
		var spawned_ghost := false
		for node in get_tree().get_nodes_in_group("pirate_enemy"):
			if is_instance_valid(node) and int(node.NpcId) == 662:
				spawned_ghost = true
				node.set_physics_process(false)
		assert_bool(spawned_ghost).override_failure_message(
			"Killing NPC 216 should spawn NPC 662 Pirate's Curse").is_true()
	await _clear_groups(["pirate_projectile", "pirate_enemy"])

	# Expert scaling: x2 life/contact and x2 hostile projectile damage.
	world.SetWorldDifficulty("Expert")
	var expert_deckhand = events.SpawnPirateEnemyForTest(212, base)
	assert_object(expert_deckhand).is_not_null()
	if expert_deckhand != null:
		expert_deckhand.set_physics_process(false)
		assert_int(int(expert_deckhand.Health.MaxHealth)).is_equal(600)
		assert_int(int(expert_deckhand.ContactDamage)).is_equal(70)
	var expert_deadeye = events.SpawnPirateEnemyForTest(214, base + Vector3(1.0, 0.0, 0.0))
	assert_object(expert_deadeye).is_not_null()
	if expert_deadeye != null:
		expert_deadeye.set_physics_process(false)
		assert_int(int(expert_deadeye.Health.MaxHealth)).is_equal(450)
		assert_int(int(expert_deadeye.ShotDamage)).override_failure_message(
			"Expert Deadeye bullet should be 25*2=50").is_equal(50)
	var expert_captain = events.SpawnPirateEnemyForTest(216, base + Vector3(2.0, 0.0, 0.0))
	assert_object(expert_captain).is_not_null()
	if expert_captain != null:
		expert_captain.set_physics_process(false)
		assert_int(int(expert_captain.Health.MaxHealth)).is_equal(6000)
		assert_int(int(expert_captain.ContactDamage)).is_equal(140)
		assert_int(int(expert_captain.ShotDamage)).is_equal(60)
		assert_int(int(expert_captain.HeavyShotDamage)).is_equal(200)
	var expert_ghost = events.SpawnPirateEnemyForTest(662, base + Vector3(3.0, 0.0, 0.0))
	assert_object(expert_ghost).is_not_null()
	if expert_ghost != null:
		expert_ghost.set_physics_process(false)
		assert_int(int(expert_ghost.Health.MaxHealth)).is_equal(1000)
		assert_int(int(expert_ghost.ContactDamage)).is_equal(150)
	await _clear_groups(["pirate_enemy"])

	# Master scaling: x3 life/contact and x3 hostile projectile damage.
	world.SetWorldDifficulty("Master")
	var master_deckhand = events.SpawnPirateEnemyForTest(212, base)
	assert_object(master_deckhand).is_not_null()
	if master_deckhand != null:
		master_deckhand.set_physics_process(false)
		assert_int(int(master_deckhand.Health.MaxHealth)).is_equal(900)
		assert_int(int(master_deckhand.ContactDamage)).is_equal(105)
	var master_crossbower = events.SpawnPirateEnemyForTest(215, base + Vector3(1.0, 0.0, 0.0))
	assert_object(master_crossbower).is_not_null()
	if master_crossbower != null:
		master_crossbower.set_physics_process(false)
		assert_int(int(master_crossbower.Health.MaxHealth)).is_equal(1050)
		assert_int(int(master_crossbower.ShotDamage)).override_failure_message(
			"Master Crossbower arrow should be 35*3=105").is_equal(105)
	var master_captain = events.SpawnPirateEnemyForTest(216, base + Vector3(2.0, 0.0, 0.0))
	assert_object(master_captain).is_not_null()
	if master_captain != null:
		master_captain.set_physics_process(false)
		assert_int(int(master_captain.Health.MaxHealth)).is_equal(9000)
		assert_int(int(master_captain.ContactDamage)).is_equal(210)
		assert_int(int(master_captain.ShotDamage)).is_equal(90)
		assert_int(int(master_captain.HeavyShotDamage)).override_failure_message(
			"Master Captain cannonball should be 100*3=300").is_equal(300)
	await _clear_groups(["pirate_enemy"])
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)

func test_flying_dutchman_boss_parts_attacks_scaling_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.set_process(false)
	player.set_physics_process(false)
	var base: Vector3 = player.global_position + Vector3(0.0, 10.0, -10.0)
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		assert_bool(str(TranslationServer.translate("NPCs.NPCName.PirateShip")) != "NPCs.NPCName.PirateShip").is_true()
		assert_bool(str(TranslationServer.translate("NPCs.NPCName.PirateShipCannon")) != "NPCs.NPCName.PirateShipCannon").is_true()
	TranslationServer.set_locale("en-US")

	# Classic Flying Dutchman: hull 50 HP / 100 defense / 0 contact, invulnerable, no boss bar.
	var boss = events.SpawnPirateShipForTest(base)
	assert_object(boss).override_failure_message("Flying Dutchman did not spawn").is_not_null()
	if boss == null:
		return
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(boss.IsPirateShipBoss)).is_true()
	assert_int(int(boss.Health.MaxHealth)).override_failure_message(
		"Flying Dutchman hull HP should be 50").is_equal(50)
	assert_int(int(boss.Health.Defense)).is_equal(100)
	assert_int(int(boss.ContactDamage)).is_equal(0)
	assert_bool(bool(boss.DamageImmune)).override_failure_message(
		"Flying Dutchman hull should be invulnerable until all cannons die").is_true()
	assert_bool(bool(boss.HideBossHealthBar)).override_failure_message(
		"Flying Dutchman uses vanilla PirateShipBigProgressBar").is_false()
	assert_int(int(boss.DisplayHealthMax)).override_failure_message(
		"Flying Dutchman bar max = 4 x 2000 cannon HP").is_equal(8000)
	assert_int(int(boss.DisplayHealthCurrent)).override_failure_message(
		"Flying Dutchman bar current = four living cannons").is_equal(8000)
	assert_str(str(boss.MainSprite.SpriteName)).is_equal("NPC_491")
	assert_int(int(boss.MainSprite.TotalFrames)).is_equal(1)
	assert_int(int(boss.PirateShipState)).is_equal(0)
	assert_int(int(boss.PirateShipCannonCount)).is_equal(4)
	assert_int(int(boss.PirateShipPartsAlive)).is_equal(4)
	var cannon_nodes = get_tree().get_nodes_in_group("pirate_ship_cannon")
	assert_int(cannon_nodes.size()).is_equal(4)
	# Vanilla AI_075 NPC 492 anchor: (-122 + 68*slot, -6) px screen-space,
	# rotated by ship rotation. Screen Y down maps to -Godot Y, so -6 px is +6 px up.
	var offsets := {
		0: Vector3(-122.0 * 0.03125, 6.0 * 0.03125, 0.35),
		1: Vector3(-54.0 * 0.03125, 6.0 * 0.03125, 0.35),
		2: Vector3(14.0 * 0.03125, 6.0 * 0.03125, 0.35),
		3: Vector3(82.0 * 0.03125, 6.0 * 0.03125, 0.35),
	}
	for part in cannon_nodes:
		assert_str(str(part.TypeId)).is_equal("PirateShipCannon")
		assert_int(int(part.Health.MaxHealth)).is_equal(2000)
		assert_int(int(part.Health.Defense)).is_equal(20)
		assert_int(int(part.ContactDamage)).is_equal(30)
		var ps = part.get_node("Hd2dSprite")
		assert_str(str(ps.SpriteName)).is_equal("NPC_492")
		assert_int(int(ps.TotalFrames)).is_equal(9)
		var expected_offset: Vector3 = offsets[int(part.CannonIndex)]
		var actual_offset: Vector3 = part.global_position - boss.global_position
		assert_bool(actual_offset.distance_to(expected_offset) < 0.2).override_failure_message(
			"Dutchman cannon %d offset mismatch: %s vs %s" % [
				int(part.CannonIndex), str(actual_offset), str(expected_offset)]).is_true()

	boss.ForcePirateShipAttack("Cannonball")
	await get_tree().physics_frame
	assert_int(_count_pirate_projectile("Projectile_240")).override_failure_message(
		"Flying Dutchman cannons should fire 4 cannonballs").is_equal(4)
	assert_int(_max_pirate_projectile_damage("Projectile_240")).is_equal(30)
	assert_int(int(boss.PirateShipAttackCount)).is_greater_equal(1)
	assert_int(int(boss.PirateShipCannonsFired)).is_equal(4)
	for proj in get_tree().get_nodes_in_group("pirate_projectile"):
		if is_instance_valid(proj):
			assert_bool(float(proj.ArcGravity) > 0.0).override_failure_message(
				"Dutchman cannonballs should use ballistic gravity").is_true()
	await _clear_groups(["pirate_projectile"])

	# Destroy one cannon -> remaining 3 fire; destroy the rest -> hull dies and drops.
	cannon_nodes[0].Health.Kill()
	await get_tree().physics_frame
	assert_int(int(boss.PirateShipPartsAlive)).is_equal(3)
	boss.ForcePirateShipAttack("Cannonball")
	await get_tree().physics_frame
	assert_int(_count_pirate_projectile("Projectile_240")).is_equal(3)
	await _clear_groups(["pirate_projectile"])
	for part in get_tree().get_nodes_in_group("pirate_ship_cannon"):
		if is_instance_valid(part) and not part.IsDead:
			part.Health.Kill()
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(boss) and not boss.IsDead).override_failure_message(
		"Flying Dutchman should die once all four cannons are destroyed").is_false()
	assert_bool(bool(world.IsBossDefeated("PirateShip"))).override_failure_message(
		"Defeating the Flying Dutchman should persist the boss flag").is_true()
	assert_int(_count_golden_dropped()).override_failure_message(
		"Flying Dutchman should always drop one golden furniture piece").is_equal(1)
	await _clear_combat()

	# Expert: hull stays 50/100/0; cannon HP 2000*2*0.85=3400, contact 60; shot 60.
	world.SetWorldDifficulty("Expert")
	var expert = events.SpawnPirateShipForTest(base)
	assert_object(expert).is_not_null()
	if expert != null:
		await get_tree().physics_frame
		assert_int(int(expert.Health.MaxHealth)).is_equal(50)
		assert_int(int(expert.Health.Defense)).is_equal(100)
		assert_int(int(expert.ContactDamage)).is_equal(0)
		assert_bool(bool(expert.HideBossHealthBar)).override_failure_message(
			"Expert Flying Dutchman keeps cannon-based boss bar").is_false()
		assert_int(int(expert.DisplayHealthMax)).override_failure_message(
			"Expert Dutchman bar max = 4 x 3400 cannon HP").is_equal(13600)
		for part in get_tree().get_nodes_in_group("pirate_ship_cannon"):
			if is_instance_valid(part):
				assert_int(int(part.Health.MaxHealth)).override_failure_message(
					"Expert Dutchman cannon HP should be 2000*2*0.85=3400").is_equal(3400)
				assert_int(int(part.ContactDamage)).is_equal(60)
		expert.ForcePirateShipAttack("Cannonball")
		await get_tree().physics_frame
		assert_int(_max_pirate_projectile_damage("Projectile_240")).override_failure_message(
			"Expert Dutchman cannonball should deal 30*2=60").is_equal(60)
		await _clear_combat()

	# Master: hull 50/100/0; cannon HP 2000*3*0.85=5100, contact 90; shot 90;
	# always drops FlyingDutchmanMasterTrophy + one golden furniture piece.
	world.SetWorldDifficulty("Master")
	var master = events.SpawnPirateShipForTest(base)
	assert_object(master).is_not_null()
	if master != null:
		await get_tree().physics_frame
		assert_int(int(master.Health.MaxHealth)).is_equal(50)
		assert_int(int(master.Health.Defense)).is_equal(100)
		assert_int(int(master.ContactDamage)).is_equal(0)
		for part in get_tree().get_nodes_in_group("pirate_ship_cannon"):
			if is_instance_valid(part):
				assert_int(int(part.Health.MaxHealth)).override_failure_message(
					"Master Dutchman cannon HP should be 2000*3*0.85=5100").is_equal(5100)
				assert_int(int(part.ContactDamage)).is_equal(90)
		master.ForcePirateShipAttack("Cannonball")
		await get_tree().physics_frame
		assert_int(_max_pirate_projectile_damage("Projectile_240")).override_failure_message(
			"Master Dutchman cannonball should deal 30*3=90").is_equal(90)
		await _clear_groups(["pirate_projectile"])
		for part in get_tree().get_nodes_in_group("pirate_ship_cannon"):
			if is_instance_valid(part) and not part.IsDead:
				part.Health.Kill()
		await get_tree().physics_frame
		await get_tree().physics_frame
		await get_tree().process_frame
		assert_int(_count_dropped("FlyingDutchmanMasterTrophy")).override_failure_message(
			"Master Flying Dutchman must always drop FlyingDutchmanMasterTrophy").is_greater_equal(1)
		assert_int(_count_golden_dropped()).is_equal(1)
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)

func test_pirate_save_roundtrip_and_network_snapshot() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = holder[2]
	var events = world.WorldEvents
	events.set_process(false)
	assert_bool(events.CapturePirateSaveIsNullForTest()).override_failure_message(
		"Inactive Pirate Invasion should capture null save data").is_true()

	events.StartPirateInvasion()
	for _i in range(60):
		events.NotifyPirateEnemyKilled(212)
	assert_int(int(events.PirateInvasionSize)).is_equal(120)
	assert_int(int(events.InvasionProgress)).is_equal(33)
	assert_bool(events.PirateSaveRoundTripForTest()).override_failure_message(
		"PirateSaveRoundTripForTest should restore the active invasion").is_true()
	assert_bool(bool(events.PirateInvasionActive)).is_true()
	assert_str(str(events.ActiveInvasion)).is_equal("PirateInvasion")
	assert_int(int(events.PirateInvasionSizeStart)).is_equal(180)
	assert_int(int(events.PirateInvasionSize)).is_equal(120)
	assert_int(int(events.InvasionProgress)).is_equal(33)

	events.CancelInvasion()
	assert_bool(bool(events.PirateInvasionActive)).is_false()
	assert_int(int(events.PirateInvasionSize)).is_equal(0)
	assert_bool(events.CapturePirateSaveIsNullForTest()).is_true()

	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "PirateInvasion", 35, "", 0, 0, 0)
	assert_str(str(events.ActiveInvasion)).is_equal("PirateInvasion")
	assert_int(int(events.InvasionProgress)).is_equal(35)
	assert_int(int(events.PirateInvasionSizeStart)).is_equal(180)
	assert_int(int(events.PirateInvasionSize)).is_equal(117)
	for _i in range(14):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Client Pirate snapshot should show progress HUD").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Game.Bestiary_Invasions.Pirates")))
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_11.png")).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("35%")).override_failure_message(
		"Client Pirate snapshot HUD should show Cleared 35%%, got '%s'" % str(ui.InvasionProgressWaveText)).is_true()
	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "", 0, "", 0, 0, 0)
	assert_str(str(events.ActiveInvasion)).is_equal("")
	assert_int(int(events.PirateInvasionSize)).is_equal(0)
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Client Pirate HUD should hide after event clears").is_false()

	world.MarkPirateInvasionDefeated()
	assert_bool(bool(world.IsPirateInvasionDefeated())).is_true()
	await Helper.dispose_world(self, world)
