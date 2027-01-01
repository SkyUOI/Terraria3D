class_name TestOldOnesArmyWaves
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-18B Old One's Army T1/T2 events:
# - Arena validation (3x3 floor + headroom), two LanePortals (NPC 549), wave tracker.
# - Tier 1 waves 1-5 (60/80/100/120/140 kills), Dark Mage NPC 564 at wave 5 >50%,
#   victory marks DownedInvasionT1 and drops 5 Defender Medals total.
# - Tier 2 waves 1-7 (60/80/100/120/140/180/220 kills), Ogre NPC 576 at wave 7 >10%,
#   victory marks DownedInvasionT2 and drops 25 Defender Medals total.
# - Crystal destruction cancels and cleans up portals/enemies/crystal.

func _spawn_world(difficulty: String = "Classic") -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
	player.Health = 100000
	world.SetWorldDifficulty(difficulty)
	world.DayCycleNode.SetMinutes(600.0)
	return [world, player]

func _find_air_above_solid(world: Node, player: CharacterBody3D) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	for radius in range(1, 8):
		for dx in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if abs(dx) != radius and abs(dz) != radius:
					continue
				for y in range(base.y + 4, base.y - 10, -1):
					var solid_cell := Vector3i(base.x + dx, y, base.z + dz)
					if world.GetVoxelModel(solid_cell) != 0:
						var air_cell := Vector3i(solid_cell.x, y + 1, solid_cell.z)
						if world.GetVoxelModel(air_cell) == 0 and bool(world.WorldEvents.IsOldOnesArmyArenaValid(air_cell)):
							return air_cell
	return base + Vector3i(3, 4, -3)

func _place_stand_and_start(world: Node, player: CharacterBody3D) -> Array:
	var cell := _find_air_above_solid(world, player)
	player.GiveItem("DD2ElderCrystalStand", 1)
	player.SelectItemById("DD2ElderCrystalStand")
	if not player.PlaceSelectedBlockAt(cell):
		return [null, null]
	await get_tree().process_frame
	var stand: Node = null
	for node in get_tree().get_nodes_in_group("placed_eternia_stand"):
		if is_instance_valid(node) and node.VoxelPos == cell:
			stand = node
			break
	player.GiveItem("DD2ElderCrystal", 1)
	player.SelectItemById("DD2ElderCrystal")
	player.UseSelectedItem()
	await get_tree().process_frame
	world.WorldEvents.SkipOldOnesArmyInitialHoldForTest()
	await get_tree().physics_frame
	var crystal: Node = null
	var crystals := get_tree().get_nodes_in_group("eternia_crystal")
	if crystals.size() == 1:
		crystal = crystals[0]
	return [stand, crystal]

func _advance_wave(world: Node) -> void:
	var events = world.WorldEvents
	var next_wave: int = int(events.OldOnesArmyWave) + 1
	events.AddOldOnesArmyKillsForTest(int(events.OldOnesArmyRequiredKills))
	assert_bool(bool(events.OldOnesArmyBetweenWaves)).override_failure_message(
		"Wave complete should start the between-wave delay").is_true()
	events.SkipOldOnesArmyWaveDelayForTest()
	for _i in range(12):
		await get_tree().process_frame
		if int(events.OldOnesArmyWave) == next_wave and not bool(events.OldOnesArmyBetweenWaves):
			break
	assert_int(int(events.OldOnesArmyWave)).override_failure_message(
		"Wave should advance to %d" % next_wave).is_equal(next_wave)

func _count_dropped(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			total += int(d.Amount)
	return total

func _find_boss(type_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			return node
	return null

func _kill_boss(boss: Node) -> void:
	if boss == null or not is_instance_valid(boss):
		return
	boss.set_physics_process(false)
	boss.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	var scene = get_tree().current_scene
	if scene != null and scene.WorldEvents != null:
		scene.WorldEvents.CompleteOldOnesArmyEndingForTest()
	await get_tree().process_frame
	await get_tree().process_frame


func test_old_ones_army_arena_validation_and_tier1_dark_mage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var high_cell := Vector3i((player.global_position / 0.5).floor()) + Vector3i(0, 20, 0)
	assert_bool(bool(events.IsOldOnesArmyArenaValid(high_cell))).override_failure_message(
		"Arena floating in air must be rejected").is_false()

	player.ClearMainInventory()
	var started: Array = await _place_stand_and_start(world, player)
	var stand = started[0]
	var crystal = started[1]
	assert_object(stand).is_not_null()
	assert_object(crystal).override_failure_message("T1 crystal did not spawn").is_not_null()
	assert_str(str(events.ActiveInvasion)).is_equal("OldOnesArmy")
	assert_int(int(events.OldOnesArmyTier)).is_equal(1)
	assert_int(int(events.OldOnesArmyWave)).is_equal(1)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(60)
	assert_str(str(world.WorldEvents.ActiveInvasion)).is_equal("OldOnesArmy")
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(1)
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).override_failure_message(
		"Old One's Army should spawn two lane portals").is_equal(2)
	assert_int(get_tree().get_nodes_in_group("boss").size()).override_failure_message(
		"Tier 1 must not spawn Betsy directly").is_equal(0)
	for portal in get_tree().get_nodes_in_group("dd2_lane_portal"):
		var portal_sprite = portal.get_node_or_null("PortalSprite")
		assert_object(portal_sprite).is_not_null()
		if portal_sprite != null:
			assert_str(str(portal_sprite.SpriteName)).is_equal("NPC_549")
			assert_int(int(portal_sprite.TotalFrames)).is_equal(8)

	# Wave 1 spawns a classic DD2 Goblin (NPC 552: 30 HP / 14 def / 18 contact).
	var enemy: Node = null
	for _i in range(200):
		await get_tree().physics_frame
		var enemies := get_tree().get_nodes_in_group("dd2_enemy")
		if enemies.size() > 0:
			enemy = enemies[0]
			break
	assert_object(enemy).override_failure_message("Wave 1 did not spawn a lane enemy").is_not_null()
	if enemy != null:
		assert_int(int(enemy.NpcId)).is_equal(552)
		assert_int(int(enemy.Health.MaxHealth)).is_equal(30)
		assert_int(int(enemy.Health.Defense)).is_equal(14)
		assert_int(int(enemy.ContactDamage)).is_equal(18)
		assert_str(str(enemy.get_node("Hd2dSprite").SpriteName)).is_equal("NPC_552")
		enemy.Health.Kill()
		await get_tree().process_frame
		assert_int(int(events.OldOnesArmyWaveKills)).is_greater_equal(1)

	# Complete waves 1-4, then wave 5 spawns Dark Mage after >50% (70 kills).
	for _i in range(4):
		await _advance_wave(world)
	assert_int(int(events.OldOnesArmyWave)).is_equal(5)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(140)
	events.AddOldOnesArmyKillsForTest(75)
	await get_tree().process_frame
	var dark_mage := _find_boss("DarkMage")
	assert_object(dark_mage).override_failure_message(
		"Dark Mage should spawn in wave 5 after >70 kills").is_not_null()
	if dark_mage != null:
		assert_int(int(dark_mage.Health.MaxHealth)).is_equal(800)
		assert_int(int(dark_mage.Health.Defense)).is_equal(18)
		assert_int(int(dark_mage.ContactDamage)).is_equal(40)
		var sprite = dark_mage.MainSprite
		assert_str(str(sprite.SpriteName)).is_equal("NPC_564")
		assert_int(int(sprite.TotalFrames)).is_equal(45)
		assert_int(int(sprite.SheetColumns)).is_equal(5)
		assert_int(int(sprite.SheetRows)).is_equal(9)
		var attacked := false
		for _i in range(220):
			await get_tree().physics_frame
			if int(dark_mage.Dd2BossAttacks) >= 1:
				attacked = true
				break
		assert_bool(attacked).override_failure_message("Dark Mage did not cast an attack").is_true()
		await _kill_boss(dark_mage)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(events.ActiveInvasion)).override_failure_message(
		"Killing Dark Mage should win Tier 1 Old One's Army").is_equal("")
	assert_bool(bool(world.IsDD2InvasionDefeated(1))).is_true()
	assert_bool(bool(world.IsDD2InvasionDefeated(2))).is_false()
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_enemy").size()).is_equal(0)
	assert_int(_count_dropped("DefenderMedal") + int(player.CountInventoryItem("DefenderMedal"))).override_failure_message(
		"Tier 1 total Defender Medal drops should be 5").is_equal(5)
	await Helper.dispose_world(self, world)


func test_old_ones_army_tier2_waves_and_ogre() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress = world.get_node_or_null("WorldProgress")
	if progress != null:
		progress.ApplyHardmodeNow()
	world.MarkBossDefeated("TheDestroyer")
	var events = world.WorldEvents
	player.ClearMainInventory()
	var started: Array = await _place_stand_and_start(world, player)
	assert_object(started[1]).is_not_null()
	assert_int(int(events.OldOnesArmyTier)).override_failure_message(
		"Hardmode + mechanical boss should select Tier 2").is_equal(2)
	assert_int(int(events.OldOnesArmyWave)).is_equal(1)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(60)
	for _i in range(6):
		await _advance_wave(world)
	assert_int(int(events.OldOnesArmyWave)).is_equal(7)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(220)
	events.AddOldOnesArmyKillsForTest(25)
	await get_tree().process_frame
	var ogre := _find_boss("Ogre")
	assert_object(ogre).override_failure_message(
		"Ogre should spawn in wave 7 after >22 kills").is_not_null()
	if ogre != null:
		assert_int(int(ogre.Health.MaxHealth)).is_equal(5000)
		assert_int(int(ogre.Health.Defense)).is_equal(34)
		assert_int(int(ogre.ContactDamage)).is_equal(70)
		var sprite = ogre.MainSprite
		assert_str(str(sprite.SpriteName)).is_equal("NPC_576")
		assert_int(int(sprite.TotalFrames)).is_equal(50)
		assert_int(int(sprite.SheetColumns)).is_equal(5)
		assert_int(int(sprite.SheetRows)).is_equal(10)
		var attacked := false
		for _i in range(240):
			await get_tree().physics_frame
			if int(ogre.Dd2BossAttacks) >= 1:
				attacked = true
				break
		assert_bool(attacked).override_failure_message("Ogre did not attack").is_true()
		await _kill_boss(ogre)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(events.ActiveInvasion)).override_failure_message(
		"Killing Ogre should win Tier 2 Old One's Army").is_equal("")
	assert_bool(bool(world.IsDD2InvasionDefeated(1))).override_failure_message(
		"Tier 2 victory should also mark DownedInvasionT1 (vanilla difficulty >= 1)").is_true()
	assert_bool(bool(world.IsDD2InvasionDefeated(2))).is_true()
	assert_bool(bool(world.IsDD2InvasionDefeated(3))).is_false()
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).is_equal(0)
	assert_int(_count_dropped("DefenderMedal") + int(player.CountInventoryItem("DefenderMedal"))).override_failure_message(
		"Tier 2 total Defender Medal drops should be 25").is_equal(25)
	await Helper.dispose_world(self, world)


func test_crystal_destruction_cancels_wave_event_and_cleans_up() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	player.ClearMainInventory()
	var started: Array = await _place_stand_and_start(world, player)
	var crystal: Node = started[1]
	assert_object(crystal).is_not_null()
	if crystal == null:
		await Helper.dispose_world(self, world)
		return
	for _i in range(200):
		await get_tree().physics_frame
		if get_tree().get_nodes_in_group("dd2_enemy").size() > 0:
			break
	crystal.TakeDamage(999999, Vector3.ZERO)
	events.CompleteOldOnesArmyEndingForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(events.ActiveInvasion)).override_failure_message(
		"Crystal destruction should cancel Tier 1 Old One's Army").is_equal("")
	assert_bool(bool(events.LastInvasionLost)).is_true()
	assert_bool(bool(world.IsDD2InvasionDefeated(1))).is_false()
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_enemy").size()).is_equal(0)
	await Helper.dispose_world(self, world)


func test_old_ones_army_tier3_waves_midbosses_and_betsy() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	world.MarkBossDefeated("Golem")
	var events = world.WorldEvents
	player.ClearMainInventory()
	var started: Array = await _place_stand_and_start(world, player)
	assert_object(started[1]).override_failure_message("T3 crystal did not spawn").is_not_null()
	assert_int(int(events.OldOnesArmyTier)).override_failure_message(
		"Golem victory should select Tier 3").is_equal(3)
	assert_int(int(events.OldOnesArmyWave)).is_equal(1)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(60)
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).is_equal(2)
	assert_bool(_find_boss("Betsy") == null).override_failure_message(
		"Tier 3 wave 1 must not spawn Betsy yet").is_true()

	# Waves 1-3 advance, then wave 4 spawns Dark Mage T3 at >=60 kills.
	for _i in range(3):
		await _advance_wave(world)
	assert_int(int(events.OldOnesArmyWave)).is_equal(4)
	events.AddOldOnesArmyKillsForTest(60)
	await get_tree().process_frame
	await get_tree().process_frame
	var dark_mage := _find_boss("DarkMageT3")
	assert_object(dark_mage).override_failure_message(
		"Dark Mage T3 should spawn in wave 4").is_not_null()
	if dark_mage != null:
		assert_int(int(dark_mage.Health.MaxHealth)).is_equal(4000)
		assert_int(int(dark_mage.Health.Defense)).is_equal(38)
		assert_int(int(dark_mage.ContactDamage)).is_equal(90)
		assert_str(str(dark_mage.MainSprite.SpriteName)).is_equal("NPC_565")
		assert_int(int(dark_mage.MainSprite.TotalFrames)).is_equal(45)
		var attacked := false
		for _i in range(220):
			await get_tree().physics_frame
			if int(dark_mage.Dd2BossAttacks) >= 1:
				attacked = true
				break
		assert_bool(attacked).override_failure_message("Dark Mage T3 did not attack").is_true()
		await _kill_boss(dark_mage)
	await _advance_wave(world)
	assert_int(int(events.OldOnesArmyWave)).is_equal(5)

	# Wave 5 spawns Ogre T3 at >=20 kills.
	events.AddOldOnesArmyKillsForTest(20)
	await get_tree().process_frame
	await get_tree().process_frame
	var ogre := _find_boss("OgreT3")
	assert_object(ogre).override_failure_message("Ogre T3 should spawn in wave 5").is_not_null()
	if ogre != null:
		assert_int(int(ogre.Health.MaxHealth)).is_equal(13000)
		assert_int(int(ogre.Health.Defense)).is_equal(40)
		assert_int(int(ogre.ContactDamage)).is_equal(90)
		assert_str(str(ogre.MainSprite.SpriteName)).is_equal("NPC_577")
		assert_int(int(ogre.MainSprite.TotalFrames)).is_equal(50)
		var attacked := false
		for _i in range(240):
			await get_tree().physics_frame
			if int(ogre.Dd2BossAttacks) >= 1:
				attacked = true
				break
		assert_bool(attacked).override_failure_message("Ogre T3 did not attack").is_true()
		await _kill_boss(ogre)
	await _advance_wave(world)
	assert_int(int(events.OldOnesArmyWave)).is_equal(6)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(180)
	await _advance_wave(world)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(events.OldOnesArmyWave)).is_equal(7)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(100)
	var betsy := _find_boss("Betsy")
	assert_object(betsy).override_failure_message(
		"Tier 3 wave 7 should spawn Betsy").is_not_null()
	if betsy == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(int(betsy.Health.MaxHealth)).is_equal(50000)
	assert_int(int(betsy.Health.Defense)).is_equal(38)
	# Wave 7 progress mirrors Betsy's remaining health percentage.
	betsy.Health.CurrentHealth = 25000
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(events.OldOnesArmyWaveKills)).is_greater_equal(49)
	assert_int(int(events.OldOnesArmyWaveKills)).is_less_equal(51)
	await _kill_boss(betsy)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(events.ActiveInvasion)).override_failure_message(
		"Killing wave 7 Betsy should win Tier 3").is_equal("")
	assert_bool(bool(world.IsDD2InvasionDefeated(3))).is_true()
	assert_int(get_tree().get_nodes_in_group("eternia_crystal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_lane_portal").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("dd2_enemy").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("boss").size()).override_failure_message(
		"Tier 3 victory should clean up all event bosses").is_equal(0)
	assert_int(_count_dropped("DefenderMedal") + int(player.CountInventoryItem("DefenderMedal"))).override_failure_message(
		"Tier 3 total Defender Medal rewards should be 100").is_equal(100)
	await Helper.dispose_world(self, world)
