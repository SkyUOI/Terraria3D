class_name TestMartianMadness
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-20A Martian Madness:
# - Items 2749/2769/2771/2795-2808/2860/2880/2882/3358/4815/4939/6173 + ItemDropDatabase rules.
# - Event start (200 size), vanilla NPC spawn pool conditions (30% + no saucer, walker cap),
#   progress decrement (387 = 0, 395 = 10, others = 1), HUD title/icon/cleared percent,
#   localized start/defeat messages, Martian Probe (NPC 399) trigger and persistence flags.
# - Enemy stats/scaling/projectiles, engineer Tesla turret deployment, combined Scutlix gunner.
# - Martian Saucer boss stats/parts/forced attacks/Classic & Expert/Master phase transitions/drops.

const ITEM_ICON_IDS := [
	2749, 2769, 2771, 2795, 2796, 2797, 2798, 2800, 2803, 2804, 2805, 2806, 2807, 2808,
	2860, 2880, 2882, 3358, 4815, 4939, 6173,
]

const ITEM_IDS := [
	"XenoStaff", "CosmicCarKey", "BrainScrambler", "LaserMachinegun",
	"ElectrosphereLauncher", "Xenopopper", "LaserDrill", "AntiGravityHook",
	"ChargedBlasterCannon", "InfluxWaver", "ArcSurge", "MartianConduitPlating",
	"MartianSaucerTrophy", "UFOMasterTrophy", "MartianPetItem",
	"MartianCostumeMask", "MartianCostumeShirt", "MartianCostumePants",
	"MartianUniformHelmet", "MartianUniformTorso", "MartianUniformPants",
]

const SAUCER_WEAPONS := [
	"Xenopopper", "XenoStaff", "LaserMachinegun", "ElectrosphereLauncher",
	"InfluxWaver", "CosmicCarKey",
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
		"martian_projectile", "martian_enemy", "martian_boss", "martian_probe",
		"martian_saucer_part", "dropped_item"])

func _count_dropped(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			total += int(d.Amount)
	return total

func _max_dropped_damage_for_sprite(sprite_name: String) -> int:
	var best := 0
	for proj in get_tree().get_nodes_in_group("martian_projectile"):
		if is_instance_valid(proj) and str(proj.SpriteName) == sprite_name:
			best = maxi(best, int(proj.Damage))
	return best

func _count_sprite(sprite_name: String) -> int:
	var count := 0
	for proj in get_tree().get_nodes_in_group("martian_projectile"):
		if is_instance_valid(proj) and str(proj.SpriteName) == sprite_name:
			count += 1
	return count

func _has_any_drop(ids: Array) -> bool:
	for id in ids:
		if _count_dropped(str(id)) > 0:
			return true
	return false

func test_martian_items_icons_localization_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for id in ITEM_ICON_IDS:
		assert_object(load("res://resources/images/Item_%d.png" % int(id))).override_failure_message(
			"Missing Martian item icon Item_%d" % int(id)).is_not_null()
	for item_id in ITEM_IDS:
		player.ClearMainInventory()
		player.GiveItem(str(item_id), 1)
		assert_int(player.CountInventoryItem(str(item_id))).override_failure_message(
			"Martian item not registered: " + str(item_id)).is_equal(1)
		assert_bool(player.SelectItemById(str(item_id))).override_failure_message(
			"Could not select " + str(item_id)).is_true()
		for locale in ["en-US", "zh-Hans"]:
			TranslationServer.set_locale(locale)
			var key := "Items.ItemName." + str(item_id)
			var name_text := str(TranslationServer.translate(key))
			assert_bool(name_text != key and not name_text.is_empty()).override_failure_message(
				"Missing %s localization for %s" % [locale, item_id]).is_true()
	TranslationServer.set_locale("en-US")

	# Vanilla Item.cs weapon damage values.
	for pair in [
		["XenoStaff", 36], ["LaserMachinegun", 60], ["ElectrosphereLauncher", 40],
		["Xenopopper", 45], ["LaserDrill", 35], ["ChargedBlasterCannon", 100],
		["InfluxWaver", 100], ["ArcSurge", 180],
	]:
		player.ClearMainInventory()
		player.GiveItem(str(pair[0]), 1)
		player.SelectItemById(str(pair[0]))
		assert_int(int(player.SelectedItemBaseDamage)).override_failure_message(
			"Damage mismatch for " + str(pair[0])).is_equal(int(pair[1]))

	# Accessories and vanity armor sets occupy the matching slots.
	for accessory in ["CosmicCarKey", "BrainScrambler", "AntiGravityHook"]:
		player.ClearMainInventory()
		player.GiveItem(accessory, 1)
		assert_bool(player.EquipAccessory(accessory)).override_failure_message(
			"Could not equip " + accessory).is_true()
	for piece in [
		"MartianCostumeMask", "MartianCostumeShirt", "MartianCostumePants",
		"MartianUniformHelmet", "MartianUniformTorso", "MartianUniformPants",
	]:
		player.ClearMainInventory()
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).override_failure_message(
			"Could not equip vanity " + piece).is_true()

	# RegisterMartianDrops: Plating 1/8 for 8-20 on the 8 enemy IDs; costume/uniform
	# sets 1/200 on their halves; Scutlix Gunner drops Brain Scrambler 1/30.
	var seen_381 := {}
	var seen_383 := {}
	var seen_390 := {}
	var plating_amount := -1
	for seed in range(2500):
		var drops_381 := str(world.RollMartianEnemyDropsForTest(381, seed))
		for entry in drops_381.split(",", false):
			assert_bool(entry in [
				"MartianConduitPlating", "LaserDrill", "AntiGravityHook",
				"ChargedBlasterCannon", "MartianCostumeMask", "MartianCostumeShirt",
				"MartianCostumePants",
			]).override_failure_message("Unexpected Brain Scrambler drop: " + str(entry)).is_true()
			seen_381[entry] = true
		if drops_381.contains("MartianConduitPlating") and plating_amount < 0:
			plating_amount = drops_381.split("MartianConduitPlating").size() - 1
		var drops_383 := str(world.RollMartianEnemyDropsForTest(383, seed))
		for entry in drops_383.split(",", false):
			assert_bool(entry in [
				"MartianConduitPlating", "LaserDrill", "AntiGravityHook",
				"ChargedBlasterCannon", "MartianUniformHelmet", "MartianUniformTorso",
				"MartianUniformPants",
			]).override_failure_message("Unexpected Officer drop: " + str(entry)).is_true()
			seen_383[entry] = true
		var drops_390 := str(world.RollMartianEnemyDropsForTest(390, seed))
		for entry in drops_390.split(",", false):
			assert_bool(entry in [
				"MartianConduitPlating", "LaserDrill", "AntiGravityHook",
				"ChargedBlasterCannon", "MartianCostumeMask", "MartianCostumeShirt",
				"MartianCostumePants", "BrainScrambler",
			]).override_failure_message("Unexpected Gunner drop: " + str(entry)).is_true()
			seen_390[entry] = true
	assert_int(plating_amount).override_failure_message(
		"Conduit Plating amount should be 8-20").is_greater_equal(8)
	assert_int(plating_amount).is_less_equal(20)
	assert_bool(seen_381.has("MartianCostumeMask")).is_true()
	assert_bool(seen_381.has("MartianUniformHelmet")).is_false()
	assert_bool(seen_381.has("LaserDrill")).is_true()
	assert_bool(seen_383.has("MartianUniformHelmet")).is_true()
	assert_bool(seen_383.has("MartianCostumeMask")).is_false()
	assert_bool(seen_390.has("BrainScrambler")).is_true()
	assert_bool(seen_390.has("MartianUniformHelmet")).is_false()
	# Non-listed NPC 387 (Tesla Turret) never drops plating.
	assert_str(str(world.RollMartianEnemyDropsForTest(387, 1))).is_equal("")

	# Saucer drops: guaranteed one of six weapons; trophy 1/10; ArcSurge 1/50;
	# Master always drops UFOMasterTrophy and 1/4 Cosmic Skateboard (MartianPetItem).
	var master_seen_missing_relic := false
	var master_seen_pet := false
	var classic_seen_trophy := false
	var classic_seen_arc := false
	var classic_seen_relic := false
	for seed in range(1200):
		var classic_drops := str(world.RollMartianSaucerDropsForTest("Classic", seed))
		var parts := classic_drops.split(",", false)
		var weapon_count := 0
		for entry in parts:
			if entry in SAUCER_WEAPONS:
				weapon_count += 1
			else:
				assert_bool(entry in ["MartianSaucerTrophy", "ArcSurge"]).override_failure_message(
					"Unexpected Classic Saucer drop: " + str(entry)).is_true()
		assert_int(weapon_count).override_failure_message(
			"Classic Saucer should drop exactly one of six weapons").is_equal(1)
		if classic_drops.contains("MartianSaucerTrophy"):
			classic_seen_trophy = true
		if classic_drops.contains("ArcSurge"):
			classic_seen_arc = true
		if classic_drops.contains("UFOMasterTrophy"):
			classic_seen_relic = true
		var master_drops := str(world.RollMartianSaucerDropsForTest("Master", seed))
		if not master_drops.contains("UFOMasterTrophy"):
			master_seen_missing_relic = true
		if master_drops.contains("MartianPetItem"):
			master_seen_pet = true
	assert_bool(classic_seen_trophy).override_failure_message("Trophy should drop in 1/10 rolls").is_true()
	assert_bool(classic_seen_arc).override_failure_message("ArcSurge should drop in 1/50 rolls").is_true()
	assert_bool(classic_seen_relic).override_failure_message("Master relic must not drop in Classic").is_false()
	assert_bool(master_seen_missing_relic).override_failure_message(
		"Master Saucer must always drop UFOMasterTrophy").is_false()
	assert_bool(master_seen_pet).override_failure_message("MartianPetItem should drop in 1/4 Master rolls").is_true()
	await Helper.dispose_world(self, world)

func test_martian_event_pool_probe_hud_and_completion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var events = world.WorldEvents
	events.set_process(false)

	events.StartMartianMadness()
	assert_str(str(events.ActiveInvasion)).is_equal("MartianMadness")
	assert_bool(bool(events.MartianMadnessActive)).is_true()
	assert_int(int(events.MartianInvasionSizeStart)).is_equal(200)
	assert_int(int(events.MartianInvasionSize)).is_equal(200)
	assert_int(int(events.InvasionProgress)).is_equal(0)

	# Vanilla NPC.cs invasionType == 4 spawn pool via deterministic rolls.
	var seen := {}
	for seed in range(3000):
		var early_id := int(events.RollMartianInvasionNpcForTest(20, false, false, seed))
		assert_bool(early_id in [381, 382, 383, 385, 386, 388, 389, 390, 520]).override_failure_message(
			"Saucer must not spawn below 30%% invasion progress (got %d)" % early_id).is_true()
		var blocked_saucer := int(events.RollMartianInvasionNpcForTest(50, true, false, seed))
		assert_bool(blocked_saucer != 395).override_failure_message(
			"A second Saucer must not spawn while one is alive").is_true()
		var blocked_walker := int(events.RollMartianInvasionNpcForTest(15, true, true, seed))
		assert_bool(blocked_walker != 520).override_failure_message(
			"Martian Walker must not spawn while one is alive").is_true()
		var late_id := int(events.RollMartianInvasionNpcForTest(50, false, false, seed))
		assert_bool(late_id in [381, 382, 383, 385, 386, 388, 389, 390, 520, 395]).override_failure_message(
			"Unexpected Martian spawn pool NPC %d" % late_id).is_true()
		assert_bool(late_id in [387, 391, 384]).is_false()
		seen[late_id] = true
	for required_id in [381, 382, 383, 385, 386, 388, 389, 390, 520, 395]:
		assert_bool(seen.has(required_id)).override_failure_message(
			"Spawn pool never produced NPC %d" % required_id).is_true()

	# HUD switch: title "Martian Madness", Extra_10 icon, "Cleared X%" format.
	events.set_process(false)
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Martian Madness progress HUD should be visible").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Game.Bestiary_Invasions.Martian")))
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_10.png")).override_failure_message(
		"Martian HUD should use Extra_10 invasion icon, got '%s'" % str(ui.InvasionProgressIconTexture)).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("0%")).is_true()
	assert_str(str(ui.StatusFeedText(int(ui.StatusFeedCount) - 1))).is_equal(
		str(TranslationServer.translate("Legacy.LegacyMisc.41")))

	# Actual kill -> -1; Tesla turret 387 -> -0; Scutlix Gunner kill -> -1.
	var base: Vector3 = player.global_position + Vector3(2.0, 0.2, -2.0)
	var grunt = events.SpawnMartianEnemyForTest(385, base)
	assert_object(grunt).is_not_null()
	if grunt != null:
		grunt.set_physics_process(false)
		grunt.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.MartianInvasionSize)).is_equal(199)
	var turret = events.SpawnMartianEnemyForTest(387, base + Vector3(1.5, 0.0, 0.0))
	assert_object(turret).is_not_null()
	if turret != null:
		turret.set_physics_process(false)
		turret.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.MartianInvasionSize)).override_failure_message(
		"NPC 387 Tesla Turret must not reduce invasion size").is_equal(199)
	var gunner = events.SpawnMartianEnemyForTest(390, base + Vector3(-1.5, 0.0, 0.0))
	assert_object(gunner).is_not_null()
	if gunner != null:
		gunner.set_physics_process(false)
		gunner.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.MartianInvasionSize)).is_equal(198)

	# 60 total points = 30% progress, matching vanilla HUD cleared percent.
	var current_size := int(events.MartianInvasionSize)
	for _i in range(current_size - 140):
		events.NotifyMartianEnemyKilled(385)
	assert_int(int(events.MartianInvasionSize)).is_equal(140)
	assert_int(int(events.InvasionProgress)).is_equal(30)
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(str(ui.InvasionProgressWaveText).contains("30%")).override_failure_message(
		"Martian HUD should show Cleared 30%%, got '%s'" % str(ui.InvasionProgressWaveText)).is_true()
	assert_bool(absf(float(ui.InvasionProgressFraction) - 0.30) < 0.02).is_true()

	# Spawner helper can spawn at least one enemy/boss or respects the pool.
	events.SpawnMartianWaveForTest()
	await get_tree().process_frame
	var live = get_tree().get_nodes_in_group("martian_enemy").size() + get_tree().get_nodes_in_group("martian_boss").size()
	assert_int(live).override_failure_message("Martian wave helper should spawn an enemy or saucer").is_greater_equal(1)
	await _clear_combat()

	# Finishing at 0 points marks DownedMartians, cleans hostiles and hides the HUD.
	for _i in range(160):
		if not bool(events.MartianMadnessActive):
			break
		events.NotifyMartianEnemyKilled(385)
	assert_bool(bool(events.MartianMadnessActive)).is_false()
	assert_str(str(events.ActiveInvasion)).is_equal("")
	assert_int(int(events.MartianInvasionSize)).is_equal(0)
	assert_bool(bool(world.IsMartianMadnessDefeated())).override_failure_message(
		"Completing Martian Madness should set downedMartians").is_true()
	# Vanilla +/-0.05 per 60 Hz tick fade needs 20 UI updates; allow process_frame
	# ordering margin and stop as soon as the layer hides.
	for _i in range(40):
		if not bool(ui.InvasionProgressHudVisible):
			break
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Martian HUD should hide after completion").is_false()
	assert_str(str(ui.StatusFeedText(int(ui.StatusFeedCount) - 1))).is_equal(
		str(TranslationServer.translate("Legacy.LegacyMisc.42")))

	# Martian Probe (NPC 399): scan 60 ticks, ascend 3 seconds, trigger invasion.
	world.MarkBossDefeated("Golem")
	var natural_probe = events.TrySpawnMartianProbe(true)
	assert_object(natural_probe).override_failure_message(
		"Probe should spawn near the player after Golem").is_not_null()
	if natural_probe != null:
		natural_probe.queue_free()
	await get_tree().process_frame
	var probe = events.SpawnMartianProbeForTest(player.global_position + Vector3(1.5, 6.0, 0.0))
	assert_object(probe).is_not_null()
	if probe != null:
		probe.set_physics_process(false)
		probe.AdvanceProbeForTest(1.0 / 60.0)
		assert_int(int(probe.State)).override_failure_message(
			"Probe should enter scanning state when player is below within 352 px").is_equal(1)
		probe.AdvanceProbeForTest(0.5)
		assert_int(int(probe.State)).is_equal(1)
		assert_bool(bool(probe.HasTriggeredInvasion)).is_false()
		probe.AdvanceProbeForTest(0.6)
		assert_int(int(probe.State)).is_equal(2)
		probe.AdvanceProbeForTest(3.1)
		await get_tree().process_frame
		assert_bool(bool(events.MartianMadnessActive)).override_failure_message(
			"Probe ascent should start Martian Madness").is_true()
		assert_bool(is_instance_valid(probe)).is_false()
	await Helper.dispose_world(self, world)

func test_martian_save_roundtrip_and_network_snapshot() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = holder[2]
	var events = world.WorldEvents
	events.set_process(false)
	assert_bool(events.CaptureMartianSaveIsNullForTest()).override_failure_message(
		"Inactive Martian Madness should capture null save data").is_true()

	events.StartMartianMadness()
	for _i in range(40):
		events.NotifyMartianEnemyKilled(385)
	assert_int(int(events.MartianInvasionSize)).is_equal(160)
	assert_int(int(events.InvasionProgress)).is_equal(20)
	assert_bool(events.MartianSaveRoundTripForTest()).override_failure_message(
		"MartianSaveRoundTripForTest should restore the active invasion").is_true()
	assert_bool(bool(events.MartianMadnessActive)).is_true()
	assert_str(str(events.ActiveInvasion)).is_equal("MartianMadness")
	assert_int(int(events.MartianInvasionSizeStart)).is_equal(200)
	assert_int(int(events.MartianInvasionSize)).is_equal(160)
	assert_int(int(events.InvasionProgress)).is_equal(20)

	events.CancelInvasion()
	assert_bool(bool(events.MartianMadnessActive)).is_false()
	assert_int(int(events.MartianInvasionSize)).is_equal(0)
	assert_bool(events.CaptureMartianSaveIsNullForTest()).is_true()

	# Host snapshot carries ActiveInvasion + percent; client syncs HUD/icon and clears.
	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "MartianMadness", 35, "", 0, 0, 0)
	assert_str(str(events.ActiveInvasion)).is_equal("MartianMadness")
	assert_int(int(events.InvasionProgress)).is_equal(35)
	assert_int(int(events.MartianInvasionSizeStart)).is_equal(200)
	assert_int(int(events.MartianInvasionSize)).is_equal(130)
	for _i in range(14):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Client Martian snapshot should show progress HUD").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Game.Bestiary_Invasions.Martian")))
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_10.png")).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("35%")).override_failure_message(
		"Client Martian snapshot HUD should show Cleared 35%%, got '%s'" % str(ui.InvasionProgressWaveText)).is_true()
	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "", 0, "", 0, 0, 0)
	assert_str(str(events.ActiveInvasion)).is_equal("")
	assert_int(int(events.MartianInvasionSize)).is_equal(0)
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Client Martian HUD should hide after event clears").is_false()

	world.MarkMartianMadnessDefeated()
	assert_bool(bool(world.IsMartianMadnessDefeated())).is_true()
	await Helper.dispose_world(self, world)

func test_martian_enemy_stats_scaling_turrets_and_bolts() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.set_process(false)
	var base: Vector3 = player.global_position + Vector3(2.5, 0.1, -3.0)
	# Classic stats from NPC.SetDefaults; frame counts from Main.npcFrameCount.
	var expected := [
		[381, 350, 25, 50, 24, "NPC_381", 9, "Projectile_436"],
		[382, 350, 25, 50, 30, "NPC_382", 9, "Projectile_438"],
		[383, 300, 50, 75, 0, "NPC_383", 9, ""],
		[385, 750, 30, 80, 0, "NPC_385", 9, ""],
		[386, 400, 34, 40, 0, "NPC_386", 11, ""],
		[387, 200, 40, 10, 35, "NPC_387", 2, "Projectile_435"],
		[388, 300, 16, 60, 0, "NPC_388", 2, ""],
		[389, 600, 38, 75, 25, "NPC_389", 9, "Projectile_437"],
		[390, 350, 30, 65, 30, "NPC_391", 6, "Projectile_438"],
		[391, 600, 30, 85, 0, "NPC_391", 6, ""],
		[520, 2000, 40, 60, 35, "NPC_520", 8, "Projectile_592"],
	]
	for row in expected:
		var npc_id := int(row[0])
		assert_object(load("res://resources/images/NPC_%d.png" % npc_id)).is_not_null()
		var enemy = events.SpawnMartianEnemyForTest(npc_id, base + Vector3((npc_id % 7) * 0.4, 0.0, 0.0))
		assert_object(enemy).override_failure_message(
			"Failed to spawn Martian enemy %d" % npc_id).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_int(int(enemy.Health.MaxHealth)).override_failure_message(
			"HP mismatch for %d" % npc_id).is_equal(int(row[1]))
		assert_int(int(enemy.Health.Defense)).is_equal(int(row[2]))
		assert_int(int(enemy.ContactDamage)).is_equal(int(row[3]))
		assert_int(int(enemy.AttackDamage)).is_equal(int(row[3]))
		assert_int(int(enemy.ShotDamage)).override_failure_message(
			"Classic shot damage mismatch for %d" % npc_id).is_equal(int(row[4]))
		var sprite = enemy.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).is_equal(str(row[5]))
		assert_int(int(sprite.TotalFrames)).is_equal(int(row[6]))
		assert_str(str(enemy.ProjectileSprite)).is_equal(str(row[7]))
		if npc_id == 390:
			var rider = enemy.get_node("RiderSprite")
			assert_str(str(rider.SpriteName)).is_equal("NPC_390")
			assert_int(int(rider.TotalFrames)).is_equal(5)
			var mount_model = enemy.get_node_or_null("Enemy3dModel")
			assert_object(mount_model).override_failure_message(
				"Combined Scutlix Gunner missing Scutlix mount 3D model").is_not_null()
			if mount_model != null:
				assert_bool(mount_model.scene_file_path.ends_with("Scutlix.scn")).override_failure_message(
					"Combined Scutlix Gunner must attach the Scutlix mount model, got %s" % mount_model.scene_file_path).is_true()
				var rider_model = mount_model.get_node_or_null("RiderModel")
				assert_object(rider_model).override_failure_message(
					"Combined Scutlix Gunner missing ScutlixRider 3D model").is_not_null()
				if rider_model != null:
					assert_bool(rider_model.scene_file_path.ends_with("ScutlixRider.scn")).is_true()
			for sprite_name in ["Hd2dSprite", "RiderSprite"]:
				var hd = enemy.get_node(sprite_name)
				var quad = hd.get_node_or_null("Hd2dQuad")
				if quad != null:
					assert_bool(quad.visible).override_failure_message(
						sprite_name + " billboard must stay hidden behind 3D models").is_false()
		if npc_id == 391:
			var solo_model = enemy.get_node_or_null("Enemy3dModel")
			assert_object(solo_model).is_not_null()
			if solo_model != null:
				assert_bool(solo_model.scene_file_path.ends_with("Scutlix.scn")).is_true()
				assert_object(solo_model.get_node_or_null("RiderModel")).is_null()
		if npc_id == 387:
			assert_bool(bool(enemy.DamageImmune)).override_failure_message(
				"Tesla Turret is invulnerable while deploying").is_true()
		enemy.queue_free()
	await _clear_groups(["martian_enemy"])

	# Actual projectiles: Projectile 436/438/437/435/592 with classic damage values.
	for row in [[381, "Projectile_436", 24], [382, "Projectile_438", 30],
			[389, "Projectile_437", 25], [387, "Projectile_435", 35],
			[390, "Projectile_438", 30], [520, "Projectile_592", 35]]:
		var shooter = events.SpawnMartianEnemyForTest(int(row[0]), base)
		assert_object(shooter).is_not_null()
		if shooter == null:
			continue
		shooter.set_physics_process(false)
		shooter.ForceAttackNowForTest()
		await get_tree().process_frame
		assert_int(_max_dropped_damage_for_sprite(str(row[1]))).override_failure_message(
			"Projectile damage mismatch for NPC %d (%s)" % [int(row[0]), str(row[1])]).is_equal(int(row[2]))
		shooter.queue_free()
		await _clear_groups(["martian_projectile", "martian_enemy"])

	# Martian Engineer (386) deploys Tesla Turret (387) at 1.5x1.5 cells, capped 4x.
	var engineer = events.SpawnMartianEnemyForTest(386, base)
	assert_object(engineer).is_not_null()
	if engineer != null:
		engineer.set_physics_process(false)
		var deployed = engineer.ForceDeployTurretForTest()
		assert_object(deployed).override_failure_message("Engineer should deploy a Tesla Turret").is_not_null()
		if deployed != null:
			deployed.set_physics_process(false)
			assert_int(int(deployed.NpcId)).is_equal(387)
			assert_int(int(deployed.Health.MaxHealth)).is_equal(200)
			assert_bool(bool(deployed.DamageImmune)).is_true()
		assert_int(int(engineer.TurretsDeployed)).is_equal(1)
	await _clear_groups(["martian_projectile", "martian_enemy"])

	# Difficulty scaling: regular Martians x2/x3 life & contact damage, no life tweak;
	# projectile damage applies GetAttackDamage remap (x0.8 Expert values) then x2/x3.
	world.SetWorldDifficulty("Expert")
	var expert_grunt = events.SpawnMartianEnemyForTest(385, base)
	assert_object(expert_grunt).is_not_null()
	if expert_grunt != null:
		expert_grunt.set_physics_process(false)
		assert_int(int(expert_grunt.Health.MaxHealth)).is_equal(1500)
		assert_int(int(expert_grunt.ContactDamage)).is_equal(160)
	world.SetWorldDifficulty("Expert")
	var expert_gunner = events.SpawnMartianEnemyForTest(382, base + Vector3(1.0, 0.0, 0.0))
	assert_object(expert_gunner).is_not_null()
	if expert_gunner != null:
		expert_gunner.set_physics_process(false)
		assert_int(int(expert_gunner.Health.MaxHealth)).is_equal(700)
		assert_int(int(expert_gunner.ContactDamage)).is_equal(100)
		assert_int(int(expert_gunner.ShotDamage)).override_failure_message(
			"Expert Ray Gunner bolt should be 24*2=48").is_equal(48)
	var expert_walker = events.SpawnMartianEnemyForTest(520, base + Vector3(2.0, 0.0, 0.0))
	assert_object(expert_walker).is_not_null()
	if expert_walker != null:
		expert_walker.set_physics_process(false)
		assert_int(int(expert_walker.Health.MaxHealth)).is_equal(4000)
		# NPC 520 is outside the 381..392 x0.8 damage remap; raw 35 * Expert 2 = 70.
		assert_int(int(expert_walker.ShotDamage)).override_failure_message(
			"Expert Martian Walker bolt should be 35*2=70").is_equal(70)
	await _clear_groups(["martian_enemy"])

	world.SetWorldDifficulty("Master")
	var master_grunt = events.SpawnMartianEnemyForTest(385, base)
	assert_object(master_grunt).is_not_null()
	if master_grunt != null:
		master_grunt.set_physics_process(false)
		assert_int(int(master_grunt.Health.MaxHealth)).is_equal(2250)
		assert_int(int(master_grunt.ContactDamage)).is_equal(240)
	var master_scrambler = events.SpawnMartianEnemyForTest(381, base + Vector3(1.0, 0.0, 0.0))
	assert_object(master_scrambler).is_not_null()
	if master_scrambler != null:
		master_scrambler.set_physics_process(false)
		assert_int(int(master_scrambler.Health.MaxHealth)).is_equal(1050)
		assert_int(int(master_scrambler.ShotDamage)).override_failure_message(
			"Master Brain Scrambler bolt should be 19*3=57").is_equal(57)
	await _clear_groups(["martian_enemy"])
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)

func test_martian_saucer_boss_parts_attacks_scaling_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(false)
	var events = world.WorldEvents
	events.set_process(false)
	var base: Vector3 = player.global_position + Vector3(0.0, 6.0, -8.0)
	assert_object(load("res://resources/images/NPC_Head_Boss_9.png")).is_not_null()
	for asset_name in ["NPC_392", "NPC_393", "NPC_394", "NPC_399", "NPC_395",
			"Projectile_447", "Projectile_448", "Projectile_449", "Projectile_450"]:
		assert_object(load("res://resources/images/%s.png" % asset_name)).override_failure_message(
			"Missing Martian asset " + asset_name).is_not_null()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		assert_bool(str(TranslationServer.translate("NPCs.NPCName.MartianSaucer")) != "NPCs.NPCName.MartianSaucer").is_true()
	TranslationServer.set_locale("en-US")

	# Classic Saucer: 10,000 HP / 0 defense / 80 contact damage, NPC 392 body, head 9.
	var boss = events.SpawnMartianSaucerForTest(base)
	assert_object(boss).override_failure_message("Martian Saucer did not spawn").is_not_null()
	if boss == null:
		return
	await get_tree().physics_frame
	assert_int(int(boss.Health.MaxHealth)).override_failure_message(
		"Classic Martian Saucer HP should be 10000").is_equal(10000)
	assert_int(int(boss.Health.Defense)).is_equal(0)
	assert_int(int(boss.ContactDamage)).is_equal(80)
	assert_bool(bool(boss.IsMartianSaucerBoss)).is_true()
	assert_bool(bool(boss.DamageImmune)).override_failure_message(
		"Core is invulnerable while the four parts are alive").is_true()
	assert_str(str(boss.MainSprite.SpriteName)).is_equal("NPC_392")
	assert_int(int(boss.MainSprite.TotalFrames)).is_equal(4)
	assert_int(int(boss.MartianSaucerPartsAlive)).is_equal(4)
	assert_int(int(boss.MartianSaucerTurretCount)).is_equal(2)
	assert_int(int(boss.MartianSaucerCannonCount)).is_equal(2)
	var turret_l := 0
	var cannon_l := 0
	for part in get_tree().get_nodes_in_group("martian_saucer_part"):
		if not is_instance_valid(part):
			continue
		if str(part.TypeId) == "MartianSaucerTurret":
			assert_int(int(part.Health.MaxHealth)).is_equal(5000)
			assert_int(int(part.Health.Defense)).is_equal(20)
			assert_int(int(part.ContactDamage)).is_equal(60)
			var ps = part.get_node("Hd2dSprite")
			assert_str(str(ps.SpriteName)).is_equal("NPC_393")
			assert_int(int(ps.TotalFrames)).is_equal(18)
			if float(part.global_position.x) < float(boss.global_position.x):
				turret_l += 1
		else:
			assert_int(int(part.Health.MaxHealth)).is_equal(3500)
			assert_int(int(part.Health.Defense)).is_equal(20)
			assert_int(int(part.ContactDamage)).is_equal(60)
			var cs = part.get_node("Hd2dSprite")
			assert_str(str(cs.SpriteName)).is_equal("NPC_394")
			assert_int(int(cs.TotalFrames)).is_equal(8)
			if float(part.global_position.x) < float(boss.global_position.x):
				cannon_l += 1
	assert_int(turret_l).is_equal(1)
	assert_int(cannon_l).is_equal(1)

	# Forced attacks: 447 deathray 50, 2x 449 turret lasers 35, 2x 448 missiles 50, 450 scrap 30.
	boss.ForceMartianSaucerAttack("Deathray")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(_max_dropped_damage_for_sprite("Projectile_447")).override_failure_message(
		"Classic deathray should deal 50").is_equal(50)
	assert_bool(str(boss.LastMartianSaucerAttack) == "Deathray").is_true()
	assert_int(int(boss.MartianSaucerAttackCount)).is_greater_equal(1)
	assert_int(int(boss.MartianSaucerHazardsSpawned)).is_greater_equal(1)
	await _clear_groups(["martian_projectile"])
	boss.ForceMartianSaucerAttack("Turret")
	await get_tree().physics_frame
	assert_int(_count_sprite("Projectile_449")).is_equal(2)
	assert_int(_max_dropped_damage_for_sprite("Projectile_449")).is_equal(35)
	await _clear_groups(["martian_projectile"])
	boss.ForceMartianSaucerAttack("Cannon")
	await get_tree().physics_frame
	assert_int(_count_sprite("Projectile_448")).is_equal(2)
	assert_int(_max_dropped_damage_for_sprite("Projectile_448")).is_equal(50)
	await _clear_groups(["martian_projectile"])
	boss.ForceMartianSaucerAttack("Scrap")
	await get_tree().physics_frame
	assert_int(_count_sprite("Projectile_450")).is_equal(1)
	assert_int(_max_dropped_damage_for_sprite("Projectile_450")).is_equal(30)
	assert_int(int(boss.MartianSaucerScrapSpawned)).is_greater_equal(1)
	await _clear_groups(["martian_projectile"])

	# Classic: destroying all four parts crashes the core and awards drops.
	for part in get_tree().get_nodes_in_group("martian_saucer_part"):
		if is_instance_valid(part) and not part.IsDead:
			part.Health.Kill()
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(boss) and not boss.IsDead).override_failure_message(
		"Classic Saucer should die once all four parts are destroyed").is_false()
	assert_bool(world.IsBossDefeated("MartianSaucer")).override_failure_message(
		"Defeating the Saucer should persist the boss flag").is_true()
	assert_bool(_has_any_drop(SAUCER_WEAPONS)).override_failure_message(
		"Saucer death should drop one of the six boss weapons").is_true()
	await _clear_combat()

	# Expert: 10,000*2*0.85 = 17,000 HP, contact 160; parts 8500/5950 HP contact 120;
	# part destruction spins 150 ticks then enters enraged phase (deathray 80*2=160).
	world.SetWorldDifficulty("Expert")
	var expert = events.SpawnMartianSaucerForTest(base)
	assert_object(expert).is_not_null()
	if expert != null:
		await get_tree().physics_frame
		assert_int(int(expert.Health.MaxHealth)).is_equal(17000)
		assert_int(int(expert.ContactDamage)).is_equal(160)
		assert_int(int(expert.Health.Defense)).is_equal(0)
		for part in get_tree().get_nodes_in_group("martian_saucer_part"):
			if is_instance_valid(part) and str(part.TypeId) == "MartianSaucerTurret":
				assert_int(int(part.Health.MaxHealth)).is_equal(8500)
				assert_int(int(part.ContactDamage)).is_equal(120)
			elif is_instance_valid(part) and str(part.TypeId) == "MartianSaucerCannon":
				assert_int(int(part.Health.MaxHealth)).is_equal(5950)
				assert_int(int(part.ContactDamage)).is_equal(120)
		expert.ForceMartianSaucerAttack("Turret")
		await get_tree().physics_frame
		assert_int(_max_dropped_damage_for_sprite("Projectile_449")).is_equal(60)
		await _clear_groups(["martian_projectile"])
		expert.ForceMartianSaucerAttack("Cannon")
		await get_tree().physics_frame
		assert_int(_max_dropped_damage_for_sprite("Projectile_448")).is_equal(74)
		await _clear_groups(["martian_projectile"])
		for part in get_tree().get_nodes_in_group("martian_saucer_part"):
			if is_instance_valid(part) and not part.IsDead:
				part.Health.Kill()
		await get_tree().physics_frame
		assert_int(int(expert.MartianSaucerState)).override_failure_message(
			"Expert Saucer should enter spin state after parts die").is_equal(1)
		assert_bool(bool(expert.DamageImmune)).override_failure_message(
			"Expert core becomes damageable during spin").is_false()
		expert.SkipMartianSaucerSpinForTest()
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(int(expert.MartianSaucerState)).is_equal(2)
		assert_bool(bool(expert.MartianSaucerEnraged)).is_true()
		expert.ForceMartianSaucerAttack("EnragedDeathray")
		await get_tree().physics_frame
		assert_int(_max_dropped_damage_for_sprite("Projectile_447")).override_failure_message(
			"Expert enraged deathray should be 80*2=160").is_equal(160)
		await _clear_combat()

	# Master: 10,000*3*0.85 = 25,500 HP, contact 240; turret 12,750 / cannon 8,925;
	# projectile damage x3; always drops UFOMasterTrophy on death.
	world.SetWorldDifficulty("Master")
	var master = events.SpawnMartianSaucerForTest(base)
	assert_object(master).is_not_null()
	if master != null:
		await get_tree().physics_frame
		assert_int(int(master.Health.MaxHealth)).override_failure_message(
			"Master Saucer HP should be 10000*3*0.85=25500").is_equal(25500)
		assert_int(int(master.ContactDamage)).is_equal(240)
		for part in get_tree().get_nodes_in_group("martian_saucer_part"):
			if is_instance_valid(part) and str(part.TypeId) == "MartianSaucerTurret":
				assert_int(int(part.Health.MaxHealth)).is_equal(12750)
			elif is_instance_valid(part) and str(part.TypeId) == "MartianSaucerCannon":
				assert_int(int(part.Health.MaxHealth)).is_equal(8925)
		master.ForceMartianSaucerEnragedForTest()
		await get_tree().physics_frame
		assert_int(int(master.MartianSaucerState)).is_equal(2)
		assert_int(int(master.MartianSaucerPartsAlive)).is_equal(0)
		master.ForceMartianSaucerAttack("EnragedDeathray")
		await get_tree().physics_frame
		assert_int(_max_dropped_damage_for_sprite("Projectile_447")).override_failure_message(
			"Master enraged deathray should be 80*3=240").is_equal(240)
		await _clear_groups(["martian_projectile"])
		master.Health.Kill()
		await get_tree().physics_frame
		await get_tree().process_frame
		assert_int(_count_dropped("UFOMasterTrophy")).override_failure_message(
			"Master Saucer must drop UFOMasterTrophy").is_greater_equal(1)
		assert_bool(_has_any_drop(SAUCER_WEAPONS)).is_true()
	world.SetWorldDifficulty("Classic")
	await Helper.dispose_world(self, world)
