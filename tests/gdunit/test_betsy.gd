class_name TestBetsy
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-17 Old One's Army Tier 3 finale - Betsy (NPC 551, AI_110):
# - Classic 50,000 HP / 38 def / 80 contact; Expert x0.75 life, x0.65 contact
#   (75,000 HP / 104 contact); Master x0.75*x0.85 life, x0.65 contact
#   (95,625 HP / 156 contact); 11-frame NPC_551 sheet, head icon 34, Extra_81/82 wings.
# - Eternia Crystal (3828) is gated behind Golem and starts the OldOne's Army tier 3
#   finale, spawning Betsy and activating WorldEvents.ActiveInvasion "OldOnesArmy".
# - AI_110: hover/reposition attack cycle (Dash, FlameBreath, FireballVolley, Circle,
#   Summon), Projectile_686 six-fireball volley, Projectile_687 attached flame breath,
#   Etherian Wyvern (NPC 560) summons, and 60 Defender Medals victory reward.
# - Drops/bag 3860: Classic weapon + mask/wings/trophy; Expert bag; Master relic/pet;
#   bag grants 1 weapon, 30-50 Defender Medals, 1/7 mask, 1/4 wings and dev armor rolls.
# - Weapons: Flying Dragon (Projectile_684), Aerial Bane (6x Projectile_710 + split),
#   Betsy's Wrath (3x Projectile_711, 14 mana), Sky Dragon's Fury (Projectile_707).

const ITEM_ICON_IDS := {
	"DD2ElderCrystal": 3828, "BossBagBetsy": 3860, "BossTrophyBetsy": 3866,
	"BossMaskBetsy": 3863, "BetsyMasterTrophy": 4948, "DD2BetsyPetItem": 4817,
	"DefenderMedal": 3817, "BetsyWings": 3883, "DD2SquireBetsySword": 3827,
	"DD2BetsyBow": 3859, "ApprenticeStaffT3": 3870, "MonkStaffT3": 3858,
}

const BETSY_POOL := ["DD2BetsyBow", "DD2SquireBetsySword", "ApprenticeStaffT3", "MonkStaffT3"]


func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player]


func _clear_boss_stuff() -> void:
	for group in ["boss", "boss_minion", "boss_projectile", "magic_projectile", "ranged_projectile",
			"dropped_item", "player_sentry"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _spawn_betsy(world: Node, player: CharacterBody3D, offset: Vector3 = Vector3(-4.0, 6.0, -10.0)) -> Node:
	var boss = world.SpawnManager.SpawnBossAt("Betsy", player.global_position + offset)
	if boss != null:
		await get_tree().physics_frame
	return boss


func _kill_boss(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	boss.set_physics_process(false)
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame


func _count_dropped(item_id: String) -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			count += 1
	return count


func _dropped_total(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			total += int(d.Amount)
	return total


func _count_dropped_pool() -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and BETSY_POOL.has(str(d.ItemId)):
			count += 1
	return count


func _place_crystal_stand(world: Node, player: CharacterBody3D) -> Node:
	var base := Vector3i((player.global_position / 0.5).floor())
	player.GiveItem("DD2ElderCrystalStand", 1)
	assert_bool(player.SelectItemById("DD2ElderCrystalStand")).is_true()
	for radius in range(1, 8):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(base.y + 4, base.y - 10, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(cell) == 0 and bool(world.WorldEvents.IsOldOnesArmyArenaValid(cell)) and player.PlaceSelectedBlockAt(cell):
							await get_tree().process_frame
							for node in get_tree().get_nodes_in_group("placed_eternia_stand"):
								if is_instance_valid(node) and node.VoxelPos == cell:
									return node
	return null


func _advance_old_ones_wave(world: Node) -> void:
	var events = world.WorldEvents
	var next_wave: int = int(events.OldOnesArmyWave) + 1
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	assert_bool(bool(events.OldOnesArmyBetweenWaves)).override_failure_message(
		"Wave should finish between waves").is_true()
	events.SkipOldOnesArmyWaveDelayForTest()
	for _i in range(12):
		await get_tree().process_frame
		if int(events.OldOnesArmyWave) == next_wave and not bool(events.OldOnesArmyBetweenWaves):
			break
	assert_int(int(events.OldOnesArmyWave)).override_failure_message(
		"Wave should advance to %d" % next_wave).is_equal(next_wave)

func _count_betsy_bosses() -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Betsy":
			count += 1
	return count


func _find_projectile(kind_or_sprite: String, group_name: String = "boss_projectile") -> Array:
	var found := []
	for p in get_tree().get_nodes_in_group(group_name):
		if not is_instance_valid(p):
			continue
		if str(p.get("Kind")) == kind_or_sprite or str(p.get("SpriteName")) == kind_or_sprite:
			found.append(p)
	return found


func test_betsy_stats_sprite_items_and_localization() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for asset in ["NPC_551", "NPC_560", "NPC_Head_Boss_34", "Extra_81", "Extra_82",
			"Projectile_684", "Projectile_686", "Projectile_687", "Projectile_710", "Projectile_711"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).override_failure_message(
			"Missing Betsy asset " + asset).is_true()
	for item_id in ITEM_ICON_IDS.keys():
		var icon_path := "res://resources/images/Item_%d.png" % int(ITEM_ICON_IDS[item_id])
		assert_bool(ResourceLoader.exists(icon_path)).override_failure_message(
			"Missing vanilla item icon " + icon_path).is_true()

	var classic = await _spawn_betsy(world, player)
	assert_object(classic).override_failure_message("Betsy did not spawn").is_not_null()
	if classic == null:
		await Helper.dispose_world(self, world)
		return
	classic.set_physics_process(false)
	assert_str(classic.TypeId).is_equal("Betsy")
	assert_int(classic.Health.MaxHealth).is_equal(50000)
	assert_int(classic.Health.Defense).is_equal(38)
	assert_int(classic.ContactDamage).is_equal(80)
	assert_int(classic.CurrentPhaseIndex).is_equal(0)
	assert_object(classic.MainSprite).is_not_null()
	if classic.MainSprite != null:
		assert_str(classic.MainSprite.SpriteName).is_equal("NPC_551")
		assert_int(classic.MainSprite.TotalFrames).is_equal(11)
		assert_int(classic.MainSprite.SheetRows).is_equal(11)
		assert_bool(classic.MainSprite.ColumnMajorFrames).is_false()

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_betsy(world, player)
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		assert_int(expert.Health.MaxHealth).is_equal(75000)
		assert_int(expert.Health.Defense).is_equal(38)
		assert_int(expert.ContactDamage).is_equal(104)

	await _clear_boss_stuff()
	world.SetWorldDifficulty("Master")
	var master = await _spawn_betsy(world, player)
	assert_object(master).is_not_null()
	if master != null:
		master.set_physics_process(false)
		assert_int(master.Health.MaxHealth).is_equal(95625)
		assert_int(master.Health.Defense).is_equal(38)
		assert_int(master.ContactDamage).is_equal(156)
	await _clear_boss_stuff()
	world.SetWorldDifficulty("Classic")

	var previous_locale := TranslationServer.get_locale()
	for item_id in ITEM_ICON_IDS.keys():
		for locale in ["en-US", "zh-Hans"]:
			TranslationServer.set_locale(locale)
			var name_key: String = "Items.ItemName." + str(item_id)
			assert_bool(TranslationServer.translate(name_key) != name_key).override_failure_message(
				"Missing %s name localization for %s" % [locale, item_id]).is_true()
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		assert_int(player.CountInventoryItem(item_id)).override_failure_message(
			"Betsy item not registered: " + item_id).is_equal(1)
		assert_bool(player.SelectItemById(item_id)).override_failure_message(
			"Could not select " + item_id).is_true()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		var boss_name := TranslationServer.translate("NPCs.NPCName.DD2Betsy")
		assert_bool(boss_name != "NPCs.NPCName.DD2Betsy").override_failure_message(
			"Missing %s Betsy NPC name localization" % locale).is_true()
		if locale == "en-US":
			assert_bool(boss_name.contains("Betsy")).is_true()
		else:
			assert_bool(boss_name.contains("双足翼龙")).is_true()
		var invasion_name := TranslationServer.translate("Main.Terraria3D.Status.Invasion.OldOnesArmy")
		assert_bool(invasion_name != "Main.Terraria3D.Status.Invasion.OldOnesArmy").override_failure_message(
			"Missing %s OldOne's Army status localization" % locale).is_true()
		if locale == "en-US":
			assert_bool(invasion_name.contains("Old One's Army")).is_true()
		else:
			assert_bool(invasion_name.contains("撒旦军队")).is_true()
	TranslationServer.set_locale(previous_locale)

	# Vanilla weapon stats and mana cost.
	player.ClearMainInventory()
	player.GiveItem("DD2SquireBetsySword", 1)
	player.GiveItem("DD2BetsyBow", 1)
	player.GiveItem("ApprenticeStaffT3", 1)
	player.GiveItem("MonkStaffT3", 1)
	for pair in [["DD2SquireBetsySword", 180], ["DD2BetsyBow", 38],
			["ApprenticeStaffT3", 100], ["MonkStaffT3", 140]]:
		assert_bool(player.SelectItemById(pair[0])).is_true()
		assert_int(player.SelectedItemBaseDamage).is_equal(pair[1])
	assert_bool(player.SelectItemById("DD2BetsyBow")).is_true()
	assert_int(player.SelectedItemCritBonus).is_equal(3)
	assert_int(player.GetMagicManaCost("ApprenticeStaffT3")).is_equal(14)

	# Betsy's Wings is an equippable accessory.
	player.GiveItem("BetsyWings", 1)
	assert_bool(player.EquipAccessory("BetsyWings")).override_failure_message(
		"Betsy's Wings could not be equipped").is_true()

	await Helper.dispose_world(self, world)


func test_eternia_crystal_requires_golem_and_starts_old_ones_army() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	# Without a placed Eternia Crystal Stand, using the crystal does nothing.
	player.GiveItem("DD2ElderCrystal", 2)
	assert_bool(player.SelectItemById("DD2ElderCrystal")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DD2ElderCrystal")).override_failure_message(
		"Eternia Crystal must not be consumed without an Eternia Crystal Stand").is_equal(2)
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_str(str(world.WorldEvents.ActiveInvasion)).is_equal("")

	# Place the stand, then use the crystal as a Tier 3 (Golem defeated) event.
	player.ClearMainInventory()
	var stand = await _place_crystal_stand(world, player)
	assert_object(stand).override_failure_message(
		"Eternia Crystal Stand should place as a placed_eternia_stand").is_not_null()
	player.ClearMainInventory()
	player.GiveItem("DD2ElderCrystal", 2)
	assert_bool(player.SelectItemById("DD2ElderCrystal")).is_true()
	world.MarkBossDefeated("Golem")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DD2ElderCrystal")).override_failure_message(
		"Eternia Crystal should be consumed when starting Old One's Army").is_equal(1)
	assert_str(str(world.WorldEvents.ActiveInvasion)).override_failure_message(
		"Old One's Army invasion should be active").is_equal("OldOnesArmy")
	var crystals = get_tree().get_nodes_in_group("eternia_crystal")
	assert_int(crystals.size()).override_failure_message(
		"Placing Eternia Crystal on the stand should spawn NPC 548").is_equal(1)
	if crystals.size() == 1:
		assert_int(crystals[0].Health.MaxHealth).is_equal(5000)
		assert_int(crystals[0].Health.Defense).is_equal(20)
	assert_int(int(world.WorldEvents.OldOnesArmyWave)).is_equal(1)
	assert_bool(_count_betsy_bosses() == 0).override_failure_message(
		"Tier 3 should now start at wave 1 instead of spawning Betsy immediately").is_true()
	for _i in range(6):
		await _advance_old_ones_wave(world)
	await get_tree().process_frame
	assert_int(int(world.WorldEvents.OldOnesArmyWave)).is_equal(7)
	var boss = null
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "Betsy":
			boss = node
	assert_object(boss).override_failure_message(
		"Betsy should spawn at Tier 3 wave 7").is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	# Using another crystal while the event is active must not consume it or duplicate Betsy.
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("DD2ElderCrystal")).is_equal(1)
	assert_int(_count_betsy_bosses()).is_equal(1)

	# Killing Betsy starts AI_105/106 victory scenes; after 600 ticks it awards
	# 25 wave-7 + 60 victory medals and clears the field.
	await _kill_boss(boss)
	world.WorldEvents.CompleteOldOnesArmyEndingForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(world.WorldEvents.ActiveInvasion)).override_failure_message(
		"Killing Betsy should finish the Old One's Army invasion").is_equal("")
	assert_int(_dropped_total("DefenderMedal") + int(player.CountInventoryItem("DefenderMedal"))).override_failure_message(
		"Old One's Army Tier 3 total Defender Medal rewards should be 100").is_equal(100)
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("boss").size()).is_equal(0)
	assert_bool(bool(world.IsDD2InvasionDefeated(3))).override_failure_message(
		"Tier 3 victory should be recorded in world persistence").is_true()
	assert_bool(player.IsAchievementUnlocked("DEFEAT_OLD_ONES_ARMY_TIER3")).override_failure_message(
		"Defeating Tier 3 Betsy should unlock DEFEAT_OLD_ONES_ARMY_TIER3").is_true()
	await Helper.dispose_world(self, world)


func test_betsy_ai_attacks_and_wyverns() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Natural intro: 10-tick hover, 30-tick reposition, then attack slot 0 = WindDash state 2.
	var boss = await _spawn_betsy(world, player)
	assert_object(boss).is_not_null()
	if boss == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(boss.BetsyState).is_equal(0)
	var deadline: int = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and int(boss.BetsyState) != 2:
		await get_tree().physics_frame
	assert_int(boss.BetsyState).override_failure_message(
		"Betsy did not naturally choose WindDash after idle/reposition").is_equal(2)
	assert_str(boss.LastBetsyAttack).is_equal("WindDash")
	assert_int(boss.BetsyAttackCycleIndex).is_equal(1)
	await _clear_boss_stuff()

	# FlameBreath (state 3): flank for 40 ticks, then spawn Projectile 687 and damage the player.
	boss = await _spawn_betsy(world, player, Vector3(-6.0, 5.0, -2.0))
	boss.ForceBetsyAttack("FlameBreath")
	assert_int(boss.BetsyState).is_equal(3)
	deadline = Engine.get_physics_frames() + 260
	while Engine.get_physics_frames() < deadline and int(boss.BetsyFlameBreathsSpawned) < 1:
		await get_tree().physics_frame
	assert_int(boss.BetsyFlameBreathsSpawned).override_failure_message(
		"FlameBreath did not spawn Projectile 687").is_equal(1)
	var flames := _find_projectile("FlameBreath")
	assert_int(flames.size()).is_equal(1)
	if flames.size() == 1:
		assert_int(flames[0].Damage).is_equal(35)
		assert_str(flames[0].SpriteName).is_equal("Projectile_687")
		assert_int(flames[0].OwnerBoss.get_instance_id()).is_equal(boss.get_instance_id())
	var health_before: int = int(player.Health)
	deadline = Engine.get_physics_frames() + 140
	while Engine.get_physics_frames() < deadline and int(player.Health) >= health_before:
		await get_tree().physics_frame
	assert_bool(int(player.Health) < health_before).override_failure_message(
		"Projectile 687 flame breath did not damage the player").is_true()
	await _clear_boss_stuff()

	# FireballVolley (state 4): flank, then six Projectile 686 shots.
	boss = await _spawn_betsy(world, player, Vector3(-5.0, 5.0, -6.0))
	boss.ForceBetsyAttack("FireballVolley")
	deadline = Engine.get_physics_frames() + 190
	while Engine.get_physics_frames() < deadline and int(boss.BetsyFireballsSpawned) < 6:
		await get_tree().physics_frame
	assert_int(boss.BetsyFireballsSpawned).override_failure_message(
		"FireballVolley should spawn 6 fireballs").is_equal(6)
	var fireballs := _find_projectile("Fireball")
	assert_bool(fireballs.size() >= 1).override_failure_message(
		"FireballVolley fireballs missing/expired too early").is_true()
	if fireballs.size() >= 1:
		assert_int(fireballs[0].Damage).is_equal(35)
		assert_str(fireballs[0].SpriteName).is_equal("Projectile_686")
		assert_bool(fireballs[0].Velocity.length() > 3.0).is_true()
	await _clear_boss_stuff()

	# FlyingCircle (state 5): 32 px/tick circular attack, 60 ticks, returns to reposition.
	player.global_position = player.global_position
	boss = await _spawn_betsy(world, player, Vector3(-4.0, 4.0, -8.0))
	boss.ForceBetsyAttack("Circle")
	assert_int(boss.BetsyState).is_equal(5)
	assert_int(boss.BetsyCircleAttacks).is_equal(1)
	var start_pos: Vector3 = boss.global_position
	for _i in range(34):
		await get_tree().physics_frame
	assert_bool(boss.global_position.distance_to(start_pos) > 1.0).override_failure_message(
		"FlyingCircle did not move Betsy in a loop").is_true()
	for _i in range(34):
		await get_tree().physics_frame
	assert_int(boss.BetsyState).is_equal(1)
	await _clear_boss_stuff()

	# Summon (state 6): descends above player and summons up to 3 Etherian Wyverns (NPC 560).
	boss = await _spawn_betsy(world, player, Vector3(0.0, 5.0, -8.0))
	boss.ForceBetsyAttack("Summon")
	deadline = Engine.get_physics_frames() + 260
	while Engine.get_physics_frames() < deadline and int(boss.BetsyWyvernsSpawned) < 3:
		await get_tree().physics_frame
	assert_int(boss.BetsyWyvernsSpawned).override_failure_message(
		"Summon should spawn 3 Etherian Wyverns at ticks 20/45/70").is_equal(3)
	var wyverns := []
	for node in get_tree().get_nodes_in_group("boss_minion"):
		if is_instance_valid(node) and str(node.TypeId) == "EtherianWyvern":
			wyverns.append(node)
	assert_int(wyverns.size()).is_equal(3)
	if wyverns.size() >= 1:
		var wyvern = wyverns[0]
		assert_int(wyvern.Health.MaxHealth).is_equal(600)
		assert_int(wyvern.Health.Defense).is_equal(30)
		assert_int(wyvern.ContactDamage).is_equal(100)
		assert_object(wyvern.get_node_or_null("Hd2dSprite")).is_not_null()
		if wyvern.get_node_or_null("Hd2dSprite") != null:
			assert_str(wyvern.get_node("Hd2dSprite").SpriteName).is_equal("NPC_560")
			assert_int(wyvern.get_node("Hd2dSprite").TotalFrames).is_equal(4)
	# Expert/Master Wyvern scaling: 2x life/damage and 3x*0.85 life / 3x damage.
	world.SetWorldDifficulty("Expert")
	var expert_wyvern = world.SpawnManager.SpawnBetsyWyvern(boss, player.global_position + Vector3(0, 4, -6))
	assert_object(expert_wyvern).is_not_null()
	if expert_wyvern != null:
		assert_int(expert_wyvern.Health.MaxHealth).is_equal(1200)
		assert_int(expert_wyvern.ContactDamage).is_equal(200)
	world.SetWorldDifficulty("Master")
	var master_wyvern = world.SpawnManager.SpawnBetsyWyvern(boss, player.global_position + Vector3(0, 4, -6))
	assert_object(master_wyvern).is_not_null()
	if master_wyvern != null:
		assert_int(master_wyvern.Health.MaxHealth).is_equal(1530)
		assert_int(master_wyvern.ContactDamage).is_equal(300)
	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()

	# Expert/Master projectile damage scaling: FlameBreath 70 and 105 damage.
	world.SetWorldDifficulty("Expert")
	boss = await _spawn_betsy(world, player, Vector3(-6.0, 5.0, -2.0))
	boss.ForceBetsyAttack("FlameBreath")
	deadline = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and int(boss.BetsyFlameBreathsSpawned) < 1:
		await get_tree().physics_frame
	var expert_flames := _find_projectile("FlameBreath")
	if expert_flames.size() >= 1:
		assert_int(expert_flames[0].Damage).is_equal(70)
	await _clear_boss_stuff()
	world.SetWorldDifficulty("Master")
	boss = await _spawn_betsy(world, player, Vector3(-6.0, 5.0, -2.0))
	boss.ForceBetsyAttack("FlameBreath")
	deadline = Engine.get_physics_frames() + 90
	while Engine.get_physics_frames() < deadline and int(boss.BetsyFlameBreathsSpawned) < 1:
		await get_tree().physics_frame
	var master_flames := _find_projectile("FlameBreath")
	if master_flames.size() >= 1:
		assert_int(master_flames[0].Damage).is_equal(105)
	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()
	await Helper.dispose_world(self, world)


func test_betsy_drops_and_treasure_bag() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Classic kill: one of four weapons, 60 Defender Medals, no bag.
	var classic = await _spawn_betsy(world, player)
	await _kill_boss(classic)
	assert_int(_count_dropped_pool()).override_failure_message(
		"Classic Betsy should drop exactly one of the four weapons").is_equal(1)
	assert_int(_dropped_total("DefenderMedal")).override_failure_message(
		"Betsy victory should award 60 Defender Medals").is_equal(60)
	assert_int(_count_dropped("BossBagBetsy")).is_equal(0)
	assert_bool(_count_dropped("BossTrophyBetsy") <= 1).is_true()
	await _clear_boss_stuff()

	# Expert kill: Treasure Bag replaces Classic direct weapon drop.
	world.SetWorldDifficulty("Expert")
	var expert = await _spawn_betsy(world, player)
	await _kill_boss(expert)
	assert_int(_count_dropped("BossBagBetsy")).override_failure_message(
		"Expert Betsy did not drop BossBagBetsy").is_equal(1)
	assert_int(_count_dropped_pool()).is_equal(0)
	assert_int(_dropped_total("DefenderMedal")).is_equal(60)
	await _clear_boss_stuff()

	# Master kill: bag + relic + 1/4 pet roll.
	world.SetWorldDifficulty("Master")
	var master = await _spawn_betsy(world, player)
	await _kill_boss(master)
	assert_int(_count_dropped("BossBagBetsy")).is_equal(1)
	assert_int(_count_dropped("BetsyMasterTrophy")).override_failure_message(
		"Master Betsy did not drop her Relic").is_equal(1)
	assert_bool(_count_dropped("DD2BetsyPetItem") <= 1).is_true()
	world.SetWorldDifficulty("Classic")
	await _clear_boss_stuff()

	# BossBagBetsy 3860: dev armor 1/16, 1/7 mask, one of four weapons, 1/4 wings,
	# 30-50 Defender Medals.
	var seen := {}
	for _i in range(96):
		player.ClearMainInventory()
		player.GiveItem("BossBagBetsy", 1)
		assert_bool(player.SelectItemById("BossBagBetsy")).is_true()
		player.UseSelectedItem()
		await get_tree().process_frame
		assert_int(player.CountInventoryItem("BossBagBetsy")).is_equal(0)
		var pool_found := 0
		for weapon in BETSY_POOL:
			pool_found += int(player.CountInventoryItem(weapon))
		assert_int(pool_found).override_failure_message(
			"BossBagBetsy must grant exactly one weapon").is_equal(1)
		var medals: int = int(player.CountInventoryItem("DefenderMedal"))
		assert_bool(medals >= 30 and medals <= 50).override_failure_message(
			"BossBagBetsy Defender Medal stack should be 30-50, got %d" % medals).is_true()
		for optional in ["BossMaskBetsy", "BetsyWings"]:
			var count: int = int(player.CountInventoryItem(optional))
			assert_bool(count <= 1).is_true()
			if count > 0:
				seen[optional] = true
	for optional in ["BossMaskBetsy", "BetsyWings"]:
		assert_bool(seen.has(optional)).override_failure_message(
			"96 BossBagBetsy bags never rolled " + optional).is_true()
	await Helper.dispose_world(self, world)


func test_betsy_weapons_behaviors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ManaMax = 200
	player.Mana = 200

	# Flying Dragon (3827): 180 damage Projectile 684 melee slash, pierce 5.
	player.ClearMainInventory()
	player.GiveItem("DD2SquireBetsySword", 1)
	assert_bool(player.SelectItemById("DD2SquireBetsySword")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var slash := _find_projectile("Projectile_684", "magic_projectile")
	assert_int(slash.size()).override_failure_message(
		"Flying Dragon did not fire Projectile 684").is_equal(1)
	if slash.size() == 1:
		assert_int(slash[0].Damage).is_equal(180)
		assert_int(slash[0].Kind).is_equal(0) # DamageType.Melee
		assert_int(slash[0].PierceRemaining).is_equal(5)
	await _clear_boss_stuff()

	# Aerial Bane (3859): one arrow -> 6 Projectile 710 arrows with split shrapnel.
	player.ClearMainInventory()
	player.GiveItem("WoodenArrow", 5)
	player.GiveItem("DD2BetsyBow", 1)
	assert_bool(player.SelectItemById("DD2BetsyBow")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("WoodenArrow")).override_failure_message(
		"Aerial Bane should consume one arrow").is_equal(4)
	var arrows := _find_projectile("Projectile_710", "magic_projectile")
	assert_int(arrows.size()).override_failure_message(
		"Aerial Bane should fire a fan of 6 Projectile 710 arrows").is_equal(6)
	if arrows.size() == 6:
		assert_int(arrows[0].Kind).is_equal(1) # DamageType.Ranged
		var arrow_damage: int = int(arrows[0].Damage)
		assert_bool(arrow_damage == 43 or arrow_damage == 86).override_failure_message(
			"Aerial Bane arrow should deal 43 (or 86 on crit), got %d" % arrow_damage).is_true()
		assert_int(arrows[0].SplitOnHitCount).is_equal(5)
		assert_bool(absf(float(arrows[0].AirborneDamageMultiplier) - 1.5) < 0.01).is_true()
	await _clear_boss_stuff()

	# Betsy's Wrath (3870): 14 mana, three Projectile 711 shots.
	player.Mana = 200
	player.ClearMainInventory()
	player.GiveItem("ApprenticeStaffT3", 1)
	assert_bool(player.SelectItemById("ApprenticeStaffT3")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.Mana).override_failure_message(
		"Betsy's Wrath should cost 14 mana").is_equal(186)
	var wrath := _find_projectile("Projectile_711", "magic_projectile")
	assert_int(wrath.size()).override_failure_message(
		"Betsy's Wrath should fire three Projectile 711 shots").is_equal(3)
	if wrath.size() >= 1:
		assert_int(wrath[0].Kind).is_equal(2) # DamageType.Magic
		assert_int(wrath[0].Damage).is_equal(100)
	await _clear_boss_stuff()

	# Sky Dragon's Fury (3858): 140 damage melee Projectile 707 sweep.
	player.ClearMainInventory()
	player.GiveItem("MonkStaffT3", 1)
	assert_bool(player.SelectItemById("MonkStaffT3")).is_true()
	player.UseSelectedItem()
	await get_tree().process_frame
	var fury := _find_projectile("Projectile_707", "magic_projectile")
	assert_int(fury.size()).override_failure_message(
		"Sky Dragon's Fury did not fire Projectile 707").is_equal(1)
	if fury.size() == 1:
		assert_int(fury[0].Damage).is_equal(140)
		assert_int(fury[0].Kind).is_equal(0) # DamageType.Melee
		assert_int(fury[0].PierceRemaining).is_equal(8)
	await Helper.dispose_world(self, world)
