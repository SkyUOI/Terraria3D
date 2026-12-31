class_name TestPreHardmodeBossAI
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for BOSS-PREHARDMODE-AI (vanilla Terraria 1.4.6.2 NPC.cs aiStyle 4/6/11/12/15/
# 27/28/29/43/54/55): Eye of Cthulhu, Eater of Worlds, Brain of Cthulhu, Wall of Flesh,
# Skeletron, Queen Bee, King Slime and the previously missing Dungeon Guardian.
# Verifies Classic/Expert/Master stats, sprites/icons/localization, boss bars, phase and
# attack state machines, Creeper orbit/lunge, EoW 67/72 segments with splitting, WoF 3D
# advance with Eyes/Hungry, Brain Expert illusions, Skeletron hands/homing skulls and
# Dungeon Guardian dungeon spawns/Bone Key drops.


func _spawn_world(minutes: float = 60.0) -> Array:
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
	world.DayCycleNode.SetMinutes(minutes)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _clear_bosses() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "worm_segment", "enemy"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _spawn_boss(world: Node, player: CharacterBody3D, type_id: String, offset: Vector3 = Vector3(0.0, 4.0, -9.0)) -> Node:
	var boss = world.SpawnManager.SpawnBossAt(type_id, player.global_position + offset)
	if boss != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
	return boss


func _count_group(group: String, filter_type: String = "") -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group(group):
		if not is_instance_valid(node) or node.is_queued_for_deletion():
			continue
		if filter_type == "" or str(node.TypeId) == filter_type:
			count += 1
	return count


func _count_dropped(item_id: String) -> int:
	var count := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			count += int(d.Amount)
	return count


func test_prehardmode_boss_stats_assets_localization_and_parts() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Vanilla sheets/icons/tool icons/portrait assets used by the pre-Hardmode bosses.
	for asset in ["NPC_4", "NPC_13", "NPC_14", "NPC_15", "NPC_35", "NPC_36", "NPC_50",
			"NPC_68", "NPC_113", "NPC_114", "NPC_115", "NPC_222", "NPC_266", "NPC_267",
			"NPC_Head_Boss_0", "NPC_Head_Boss_2", "NPC_Head_Boss_19", "NPC_Head_Boss_22",
			"NPC_Head_Boss_23", "NPC_Head_Boss_14", "NPC_Head_Boss_7",
			"Projectile_83", "Projectile_270", "Projectile_719"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).override_failure_message(
			"Missing pre-Hardmode boss asset " + asset).is_true()

	# Localization: en-US + zh-Hans names resolve for every boss and Dungeon Guardian.
	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in ["NPCs.NPCName.DungeonGuardian", "NPCs.NPCName.EyeofCthulhu",
				"NPCs.NPCName.EaterofWorldsHead", "NPCs.NPCName.SkeletronHead",
				"NPCs.NPCName.WallofFlesh", "NPCs.NPCName.KingSlime",
				"Main.Terraria3D.NPCName.BrainOfCthulhu", "Main.Terraria3D.NPCName.QueenBee"]:
			var translated := str(TranslationServer.translate(key))
			assert_bool(translated != key and not translated.is_empty()).override_failure_message(
				"%s missing localization for %s" % [locale, key]).is_true()
	TranslationServer.set_locale(previous_locale)

	# Eye of Cthulhu (Classic 2800 / 12 / 15)
	var eye = await _spawn_boss(world, player, "EyeOfCthulhu")
	assert_object(eye).is_not_null()
	if eye != null:
		assert_int(eye.Health.MaxHealth).is_equal(2800)
		assert_int(eye.Health.Defense).is_equal(12)
		assert_int(eye.ContactDamage).is_equal(15)
		assert_str(eye.TypeId).is_equal("EyeOfCthulhu")
		assert_int(eye.EyeState).is_equal(0)
		assert_bool(eye.EyePhase2).is_false()
		await _clear_bosses()

	# King Slime (2000 / 10 / 40)
	var slime = await _spawn_boss(world, player, "KingSlime", Vector3(0.0, 3.0, -8.0))
	assert_object(slime).is_not_null()
	if slime != null:
		assert_int(slime.Health.MaxHealth).is_equal(2000)
		assert_int(slime.Health.Defense).is_equal(10)
		assert_int(slime.ContactDamage).is_equal(40)
		assert_bool(absf(float(slime.KingSlimeScale) - 1.25) < 0.02).is_true()
		await _clear_bosses()

	# Eater of Worlds: 67 total segments (65 bodies + head + tail), 10,050 HP.
	var eater = await _spawn_boss(world, player, "EaterOfWorlds")
	assert_object(eater).is_not_null()
	if eater != null:
		assert_str(eater.TypeId).is_equal("EaterOfWorlds")
		assert_int(eater.Health.MaxHealth).is_equal(10050)
		assert_int(eater.Health.Defense).is_equal(2)
		assert_int(eater.ContactDamage).is_equal(22)
		assert_int(eater.SegmentCount).is_equal(67)
		assert_int(eater.AliveSegments).is_equal(67)
		assert_int(eater.SegmentMaxHp).is_equal(150)
		assert_int(_count_group("worm_segment")).is_equal(67)
		assert_bool(eater.FirstSegmentIsHead).is_true()
		await _clear_bosses()

	# Brain of Cthulhu + 20 Creepers.
	var brain = await _spawn_boss(world, player, "BrainOfCthulhu")
	assert_object(brain).is_not_null()
	if brain != null:
		assert_int(brain.Health.MaxHealth).is_equal(1250)
		assert_int(brain.Health.Defense).is_equal(14)
		assert_int(brain.ContactDamage).is_equal(30)
		assert_int(brain.CreeperSpawnCount).is_equal(20)
		assert_int(brain.CreepersAlive).is_equal(20)
		assert_bool(brain.DamageImmune).is_true()
		assert_int(brain.BrainIllusionCount).is_equal(0)
		await _clear_bosses()

	# Skeletron + two NPC 36 hands (600 HP / 14 def / 20 contact).
	var skeletron = await _spawn_boss(world, player, "Skeletron")
	assert_object(skeletron).is_not_null()
	if skeletron != null:
		assert_int(skeletron.Health.MaxHealth).is_equal(4400)
		assert_int(skeletron.Health.Defense).is_equal(10)
		assert_int(skeletron.ContactDamage).is_equal(32)
		assert_int(skeletron.SkeletronHandsSpawned).is_equal(2)
		assert_int(skeletron.SkeletronHandsAlive).is_equal(2)
		for part in get_tree().get_nodes_in_group("boss_part"):
			if is_instance_valid(part) and str(part.PartKind) == "SkeletronHand":
				assert_int(part.Health.MaxHealth).is_equal(600)
				assert_int(part.Health.Defense).is_equal(14)
				assert_int(part.ContactDamage).is_equal(20)
				var spr = part.get_node_or_null("Hd2dSprite")
				assert_object(spr).is_not_null()
				if spr != null:
					assert_str(spr.SpriteName).is_equal("NPC_36")
					assert_int(spr.TotalFrames).is_equal(2)
		await _clear_bosses()

	# Wall of Flesh + 2 Eyes (NPC 114) + 11 Hungry (NPC 115).
	var wof = await _spawn_boss(world, player, "WallOfFlesh")
	assert_object(wof).is_not_null()
	if wof != null:
		assert_int(wof.Health.MaxHealth).is_equal(8000)
		assert_int(wof.Health.Defense).is_equal(12)
		assert_int(wof.ContactDamage).is_equal(50)
		assert_int(wof.WallOfFleshEyesSpawned).is_equal(2)
		assert_int(wof.WallOfFleshHungrySpawned).is_equal(11)
		assert_int(wof.WallOfFleshEyesAlive).is_equal(2)
		assert_int(wof.WallOfFleshHungryAlive).is_equal(11)
		assert_bool(wof.WallOfFleshDirection.length() > 0.9).is_true()
		var eye_parts := 0
		var hungry_parts := 0
		for part in get_tree().get_nodes_in_group("boss_part"):
			if not is_instance_valid(part):
				continue
			if str(part.PartKind) == "WallOfFleshEye":
				eye_parts += 1
				var spr = part.get_node_or_null("Hd2dSprite")
				if spr != null:
					assert_str(spr.SpriteName).is_equal("NPC_114")
					assert_int(spr.TotalFrames).is_equal(2)
			elif str(part.PartKind) == "WallOfFleshHungry":
				hungry_parts += 1
				var spr = part.get_node_or_null("Hd2dSprite")
				if spr != null:
					assert_str(spr.SpriteName).is_equal("NPC_115")
					assert_int(spr.TotalFrames).is_equal(3)
		assert_int(eye_parts).is_equal(2)
		assert_int(hungry_parts).is_equal(11)
		await _clear_bosses()

	# Queen Bee sprite sheet 12 frames; classic 3400 / 8 / 30.
	var bee = await _spawn_boss(world, player, "QueenBee")
	assert_object(bee).is_not_null()
	if bee != null:
		assert_int(bee.Health.MaxHealth).is_equal(3400)
		assert_int(bee.Health.Defense).is_equal(8)
		assert_int(bee.ContactDamage).is_equal(30)
		assert_object(bee.MainSprite).is_not_null()
		if bee.MainSprite != null:
			assert_str(bee.MainSprite.SpriteName).is_equal("NPC_222")
			assert_int(bee.MainSprite.TotalFrames).is_equal(12)
		assert_int(bee.QueenBeeState).is_equal(0)
		await _clear_bosses()

	# Dungeon Guardian: 9999 HP / defense / contact, no treasure bag, Bestiary + map/bar icon.
	var guardian = await _spawn_boss(world, player, "DungeonGuardian")
	assert_object(guardian).is_not_null()
	if guardian != null:
		assert_str(guardian.TypeId).is_equal("DungeonGuardian")
		assert_int(guardian.Health.MaxHealth).is_equal(9999)
		assert_int(guardian.Health.Defense).is_equal(9999)
		assert_int(guardian.ContactDamage).is_equal(9999)
		assert_int(guardian.DungeonGuardianState).is_equal(2)
		assert_object(guardian.MainSprite).is_not_null()
		if guardian.MainSprite != null:
			assert_str(guardian.MainSprite.SpriteName).is_equal("NPC_68")
			var quad = guardian.MainSprite.get_node_or_null("Hd2dQuad")
			assert_object(quad).is_not_null()
			if quad != null:
				assert_bool(quad.visible).override_failure_message(
					"Dungeon Guardian billboard must be hidden by the 3D model").is_false()
		assert_object(guardian.get_node_or_null("Model/Model3D")).override_failure_message(
			"Dungeon Guardian must attach its dedicated 3D skull model").is_not_null()
		word_world_events(world)
		await _clear_bosses()
	await Helper.dispose_world(self, world)


func word_world_events(world: Node) -> void:
	world.WorldEvents.RecordBestiaryKill("DungeonGuardian")
	assert_int(world.WorldEvents.GetBestiaryKillCount("DungeonGuardian")).is_equal(1)


func _place_slab(world: Node, player: CharacterBody3D, block_id: String, radius_xz: int, height: int, y_offset: int) -> void:
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var model := int(world.GetBlockModel(block_id))
	assert_int(model).override_failure_message("Unknown block model " + block_id).is_greater(0)
	var center := Vector3i(terrain.to_local(player.global_position).floor())
	for dx in range(-radius_xz, radius_xz + 1):
		for dz in range(-radius_xz, radius_xz + 1):
			for dy in range(0, height):
				tool.set_voxel(center + Vector3i(dx, y_offset + dy, dz), model)
	await get_tree().physics_frame
	await get_tree().physics_frame


func test_eye_of_cthulhu_servants_dash_and_expert_phase() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var eye = await _spawn_boss(world, player, "EyeOfCthulhu", Vector3(0.0, 7.0, -10.0))
	assert_object(eye).is_not_null()
	if eye == null:
		await Helper.dispose_world(self, world)
		return
	# Hover and Servant of Cthulhu spawn (110-tick cadence at Classic).
	for _i in range(130):
		await get_tree().physics_frame
	assert_int(eye.EyeServantsSpawned).override_failure_message(
		"Eye of Cthulhu did not spawn a Servant of Cthulhu during phase 1 hover").is_greater_equal(1)
	assert_int(_count_group("enemy", "ServantofCthulhu")).is_greater_equal(1)

	# Forced swoop dash sets the 6 px/tick dive state.
	eye.ForceEyeOfCthulhuAttack("Dash")
	var dashes_before: int = int(eye.EyeDashes)
	for _i in range(4):
		await get_tree().physics_frame
	assert_int(eye.EyeDashes).override_failure_message("Eye dash did not start").is_greater(dashes_before)
	assert_int(eye.EyeSubState).is_equal(2)

	# Classic 50% transition -> spin states -> phase 2 defense 0 / 23 contact.
	eye.Health.CurrentHealth = int(eye.Health.MaxHealth * 0.45)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(eye.EyePhase2).override_failure_message("Eye did not enter phase 2 below 50%").is_true()
	assert_int(eye.CurrentPhaseIndex).is_equal(1)
	assert_int(eye.EyeState).is_equal(1)
	eye.ForceEyeOfCthulhuAttack("Phase2Dash")
	for _i in range(3):
		await get_tree().physics_frame
	assert_int(eye.EyeState).is_equal(3)
	assert_int(eye.Health.Defense).override_failure_message(
		"Eye of Cthulhu phase 2 defense should be 0").is_equal(0)
	assert_int(eye.ContactDamage).override_failure_message(
		"Eye of Cthulhu phase 2 contact damage should be 23 in Classic").is_equal(23)
	await _clear_bosses()

	# Expert: 65% threshold, transition spin spawns servants, phase 2 contact 36, low-life defense.
	world.SetWorldDifficulty("Expert")
	eye = await _spawn_boss(world, player, "EyeOfCthulhu", Vector3(0.0, 7.0, -10.0))
	assert_object(eye).is_not_null()
	if eye != null:
		assert_int(eye.Health.MaxHealth).is_equal(3640)
		assert_int(eye.ContactDamage).is_equal(30)
		eye.Health.CurrentHealth = int(eye.Health.MaxHealth * 0.6)
		for _i in range(3):
			await get_tree().physics_frame
		assert_bool(eye.EyePhase2).override_failure_message(
			"Expert Eye should transition below 65% HP").is_true()
		var before_servants: int = int(eye.EyeServantsSpawned)
		for _i in range(65):
			await get_tree().physics_frame
		assert_int(eye.EyeServantsSpawned).override_failure_message(
			"Expert transition spin should spawn Servants every 20 ticks").is_greater_equal(before_servants + 2)
		eye.ForceEyeOfCthulhuAttack("Phase2Dash")
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(eye.ContactDamage).override_failure_message(
			"Expert Eye phase 2 contact damage should be 36").is_equal(36)
		assert_int(eye.Health.Defense).is_equal(0)
		eye.Health.CurrentHealth = int(eye.Health.MaxHealth * 0.1)
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(eye.Health.Defense).override_failure_message(
			"Expert Eye below 12% HP should have -15 defense").is_equal(-15)
		eye.Health.CurrentHealth = int(eye.Health.MaxHealth * 0.03)
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(eye.Health.Defense).override_failure_message(
			"Expert Eye below 4% HP should have -30 defense").is_equal(-30)
	world.SetWorldDifficulty("Classic")
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_king_slime_jump_teleport_shrink_and_minions() -> void:
	var holder: Array = await _spawn_world(600.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var slime = await _spawn_boss(world, player, "KingSlime", Vector3(0.0, 2.5, -7.0))
	assert_object(slime).is_not_null()
	if slime == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(absf(float(slime.KingSlimeScale) - 1.25) < 0.03).override_failure_message(
		"King Slime full-life scale should match vanilla 1.25 (got %.2f)" % float(slime.KingSlimeScale)).is_true()
	# Wait for landing, then force a jump and observe upward motion.
	for _i in range(160):
		await get_tree().physics_frame
		if slime.is_on_floor():
			break
	var start_y: float = slime.global_position.y
	slime.ForceKingSlimeAttack("Jump")
	var max_y := start_y
	for _i in range(30):
		await get_tree().physics_frame
		max_y = maxf(max_y, float(slime.global_position.y))
	assert_int(slime.KingSlimeJumps).override_failure_message("King Slime did not jump").is_greater_equal(1)
	assert_bool(max_y > start_y + 0.25).override_failure_message(
		"King Slime jump did not rise (%.2f -> %.2f)" % [start_y, max_y]).is_true()

	# Shrink formula: 50% life => 1.0 scale; 5% HP loss threshold spawns 1-3 slimes.
	slime.Health.CurrentHealth = int(slime.Health.MaxHealth * 0.5)
	for _i in range(2):
		await get_tree().physics_frame
	assert_bool(absf(float(slime.KingSlimeScale) - 1.0) < 0.03).override_failure_message(
		"King Slime 50%% life scale should be 1.0 (got %.2f)" % float(slime.KingSlimeScale)).is_true()
	assert_int(slime.KingSlimeSlimesSpawned).override_failure_message(
		"King Slime 5% health threshold did not spawn slimes").is_greater_equal(1)

	# Teleport shrink/vanish/grow cycle completes near the player.
	slime.ForceKingSlimeAttack("Teleport")
	for _i in range(100):
		await get_tree().physics_frame
		if int(slime.KingSlimeTeleports) >= 1 and int(slime.KingSlimeState) == 0:
			break
	assert_int(slime.KingSlimeTeleports).override_failure_message("King Slime did not teleport").is_greater_equal(1)
	assert_bool(slime.global_position.distance_to(player.global_position) < 14.0).override_failure_message(
		"King Slime teleport did not land near the player").is_true()
	await _clear_bosses()

	# Expert scaling: 2800 HP, 64 contact, 1/4 chance of Spiked Slime drops.
	world.SetWorldDifficulty("Expert")
	slime = await _spawn_boss(world, player, "KingSlime", Vector3(0.0, 2.5, -7.0))
	assert_object(slime).is_not_null()
	if slime != null:
		assert_int(slime.Health.MaxHealth).is_equal(2800)
		assert_int(slime.ContactDamage).is_equal(64)
		slime.Health.CurrentHealth = int(slime.Health.MaxHealth * 0.9)
		for _i in range(2):
			await get_tree().physics_frame
		assert_int(slime.KingSlimeSlimesSpawned).is_greater_equal(1)
	world.SetWorldDifficulty("Classic")
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_brain_creeper_orbit_lunge_phase2_teleport_and_expert_illusions() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _place_slab(world, player, "Crimstone", 5, 3, -6)
	assert_str(str(player.GetPlayerBiome())).override_failure_message(
		"Test Crimson slab should resolve to Crimson biome").is_equal("Crimson")

	var brain = await _spawn_boss(world, player, "BrainOfCthulhu", Vector3(0.0, 4.5, -8.0))
	assert_object(brain).is_not_null()
	if brain == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(brain.CreepersAlive).is_equal(20)
	assert_int(brain.DisplayHealthMax).override_failure_message(
		"Brain of Cthulhu boss bar should include all 20 Creepers (1250 + 2000)").is_equal(3250)
	assert_int(brain.DisplayHealthCurrent).is_equal(3250)
	assert_bool(brain.DamageImmune).is_true()
	var hp_before: int = int(brain.Health.CurrentHealth)
	brain.TakeDamage(500, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	assert_int(brain.Health.CurrentHealth).override_failure_message(
		"Brain of Cthulhu must be immune while Creepers live").is_equal(hp_before)

	for _i in range(40):
		await get_tree().physics_frame
	var living_creepers: Array = []
	for node in get_tree().get_nodes_in_group("boss_minion"):
		if is_instance_valid(node) and str(node.TypeId) == "Creeper":
			living_creepers.append(node)
	assert_int(living_creepers.size()).override_failure_message("Expected 20 Creeper minions").is_equal(20)
	var nearby_creepers := 0
	for creeper in living_creepers:
		if float(creeper.global_position.distance_to(brain.global_position)) < 6.0:
			nearby_creepers += 1
	assert_int(nearby_creepers).override_failure_message(
		"Most Creepers should orbit within ~90 px of the Brain (got %d/20)" % nearby_creepers).is_greater_equal(12)

	var test_creeper = living_creepers[0]
	test_creeper.ForceCreeperDashForTest()
	await get_tree().physics_frame
	assert_int(test_creeper.CreeperState).override_failure_message(
		"Expert/Classic Creeper lunge state did not activate").is_equal(1)
	assert_int(test_creeper.CreeperDashes).is_greater_equal(1)
	# Hitting the lunging Creeper cancels the lunge.
	test_creeper.TakeDamage(10, Vector3.ZERO, 10.0, 0)
	for _i in range(3):
		await get_tree().physics_frame
	assert_int(test_creeper.CreeperState).override_failure_message(
		"Hit Creeper should return to orbit state 0").is_equal(0)
	# Health i-frames last 0.66 s; wait them out then deal a lethal hit.
	for _i in range(45):
		await get_tree().physics_frame
	test_creeper.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_int(brain.CreepersAlive).override_failure_message(
		"Killing a Creeper should decrement CreepersAlive").is_equal(19)
	assert_int(brain.DisplayHealthCurrent).override_failure_message(
		"Brain of Cthulhu boss bar should drop when a Creeper dies").is_equal(3150)

	# Phase 2: exposes Brain, teleports with fade-in/out illusion states.
	brain.ForceBrainPhase2()
	for _i in range(5):
		await get_tree().physics_frame
	assert_bool(brain.BrainPhase2).is_true()
	assert_bool(brain.DamageImmune).is_false()
	assert_int(brain.CurrentPhaseIndex).is_equal(1)
	assert_int(brain.BrainAiState).is_equal(-1)
	brain.TakeDamage(100, Vector3.ZERO, 0.0, 0)
	for _i in range(3):
		await get_tree().physics_frame
	assert_bool(brain.Health.CurrentHealth < hp_before).override_failure_message(
		"Brain should be vulnerable after all Creepers die").is_true()
	var pos_before_tp: Vector3 = brain.global_position
	brain.ForceBrainTeleport(true)
	var saw_fade := false
	for _i in range(80):
		await get_tree().physics_frame
		if int(brain.BrainFadeAlpha) > 0:
			saw_fade = true
		if int(brain.BrainTeleports) >= 1 and int(brain.BrainAiState) == -1:
			break
	assert_bool(saw_fade).override_failure_message(
		"Brain phase-2 teleport should fade alpha out/in").is_true()
	assert_int(brain.BrainTeleports).override_failure_message(
		"Brain phase-2 teleport did not complete").is_greater_equal(1)
	assert_bool(brain.global_position.distance_to(pos_before_tp) > 1.0).override_failure_message(
		"Brain did not teleport to a new location").is_true()
	await _clear_bosses()

	# Expert: 2125 HP / 54 contact, 20 Creepers (170 HP / 36 dmg) and 4 mirror illusions.
	world.SetWorldDifficulty("Expert")
	brain = await _spawn_boss(world, player, "BrainOfCthulhu", Vector3(0.0, 4.5, -8.0))
	assert_object(brain).is_not_null()
	if brain != null:
		assert_int(brain.Health.MaxHealth).is_equal(2125)
		assert_int(brain.ContactDamage).is_equal(54)
		assert_int(brain.DisplayHealthMax).override_failure_message(
			"Expert Brain bar max should include 20 x 170 HP Creepers").is_equal(5525)
		assert_int(brain.BrainIllusionCount).override_failure_message(
			"Expert Brain should create 4 mirrored illusion copies").is_equal(4)
		assert_float(brain.BrainIllusionOpacity).is_equal_approx(0.0, 0.001)
		var expert_creepers: Array = []
		for node in get_tree().get_nodes_in_group("boss_minion"):
			if is_instance_valid(node) and str(node.TypeId) == "Creeper":
				expert_creepers.append(node)
		assert_int(expert_creepers.size()).is_equal(20)
		if expert_creepers.size() > 0:
			assert_int(expert_creepers[0].Health.MaxHealth).override_failure_message(
				"Expert Creeper HP should be 170 (100 x2 x0.85)").is_equal(170)
			assert_int(expert_creepers[0].ContactDamage).override_failure_message(
				"Expert Creeper damage should be 36 (20 x2 x0.9)").is_equal(36)
		brain.Health.CurrentHealth = int(brain.Health.MaxHealth * 0.5)
		for _i in range(3):
			await get_tree().physics_frame
		assert_float(brain.BrainIllusionOpacity).override_failure_message(
			"Expert Brain illusions should become visible as life drops").is_greater(0.5)
	world.SetWorldDifficulty("Classic")
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_dungeon_guardian_contact_damage_and_no_wall_push() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.set_physics_process(true)
	player.InvincibilityTime = 0.66
	player.ResetDamageInvincibilityForTest()
	player.Godmode = false
	player.Health = 100000
	player.HealthMax = 100000
	var floor_y := player.global_position.y

	# Build a thin stone wall just behind the player (toward +Z); the guardian rushes in from -Z.
	var tool = world.Terrain.get_voxel_tool()
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var stone: int = int(world.GetBlockModel("Stone"))
	var wall_local_z := center.z + 4
	for x in range(-3, 4):
		for y in range(-4, 4):
			tool.set_voxel(Vector3i(center.x + x, center.y + y, wall_local_z), stone)
	var wall_world_z: float = world.Terrain.to_global(Vector3(center.x + 0.5, center.y, wall_local_z + 0.5)).z
	for _i in range(4):
		await get_tree().physics_frame

	# Godmode isolates physical collision: the guardian must pass through the player
	# without shoving the player's CharacterBody3D into or through the wall/floor.
	player.Godmode = true
	var start_pos := player.global_position
	var guardian = await _spawn_boss(world, player, "DungeonGuardian", Vector3(0.0, 0.4, -6.0))
	assert_object(guardian).is_not_null()
	if guardian != null:
		var hit_shape := guardian.get_node("HitCollider").shape as SphereShape3D
		var contact_shape := guardian.get_node("ContactArea").get_child(0).shape as SphereShape3D
		assert_object(hit_shape).is_not_null()
		assert_object(contact_shape).is_not_null()
		assert_float(contact_shape.radius).override_failure_message(
			"Boss ContactArea must match the boss HitCollider radius").is_equal_approx(hit_shape.radius, 0.01)
		assert_bool(player.get_collision_exceptions().has(guardian)).override_failure_message(
			"Player must not physically collide with boss bodies (vanilla bosses fly through players)").is_true()
		for _i in range(45):
			await get_tree().physics_frame
		var dist_xz := Vector2(player.global_position.x - start_pos.x,
			player.global_position.z - start_pos.z).length()
		assert_float(dist_xz).override_failure_message(
			"Guardian collision must not shove the player (dxz=%f)" % dist_xz).is_less(0.25)
		assert_float(player.global_position.z).override_failure_message(
			"Player was pushed through the stone wall").is_less(wall_world_z - 0.05)
		assert_float(player.global_position.y).override_failure_message(
			"Player was pushed through the floor").is_greater(floor_y - 0.5)

		# Real contact now kills/damages even while overlapping; sustained overlap deals
		# another hit after the player's invincibility window expires.
		var serial_before: int = player.DamageTakenSerial
		player.Godmode = false
		player.ResetDamageInvincibilityForTest()
		for _i in range(75):
			await get_tree().physics_frame
		assert_int(player.DamageTakenSerial - serial_before).override_failure_message(
			"Dungeon Guardian must keep dealing contact damage while overlapping after i-frames").is_greater_equal(2)
		assert_float(player.global_position.y).override_failure_message(
			"Player fell through terrain after guardian contact").is_greater(floor_y - 0.5)
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_skeletron_hands_spin_homing_skulls_and_dungeon_guardian() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	var skel = await _spawn_boss(world, player, "Skeletron", Vector3(0.0, 6.0, -10.0))
	assert_object(skel).is_not_null()
	if skel == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(skel.SkeletronState).is_equal(0)
	assert_int(skel.SkeletronHandsAlive).is_equal(2)
	# Classic 800-tick hover triggers the 400-tick spin: defense 10 -> 0, damage 32 -> 42.
	skel.ForceSkeletronAttack("Spin")
	for _i in range(4):
		await get_tree().physics_frame
	assert_int(skel.SkeletronState).is_equal(1)
	assert_int(skel.SkeletronSpins).is_greater_equal(1)
	assert_int(skel.Health.Defense).override_failure_message(
		"Skeletron spin defense should be 10 - 10 = 0").is_equal(0)
	assert_int(skel.ContactDamage).override_failure_message(
		"Skeletron spin contact damage should be round(32 * 1.3) = 42").is_equal(42)
	var model = skel.get_node_or_null("Model")
	assert_object(model).is_not_null()
	if model != null:
		var z0: float = model.rotation.z
		for _i in range(6):
			await get_tree().physics_frame
		assert_bool(absf(float(model.rotation.z) - z0) > 0.05).override_failure_message(
			"Skeletron spin should rotate the skull model").is_true()

	# One hand's rise-then-dive cycle reaches state 2 and increments DiveCount.
	var hand = null
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and str(part.PartKind) == "SkeletronHand":
			hand = part
			break
	assert_object(hand).is_not_null()
	if hand != null:
		hand.ForceDive()
		for _i in range(180):
			await get_tree().physics_frame
			if int(hand.DiveCount) >= 1:
				break
		assert_int(hand.DiveCount).override_failure_message(
			"Skeletron hand did not rise and dive at the player").is_greater_equal(1)
	skel.ForceSkeletronAttack("Hover")
	await _clear_bosses()

	# Expert: 8800 HP, base defense +25 per hand, homing skull Projectile 270, enraged 9999 rush.
	world.SetWorldDifficulty("Expert")
	skel = await _spawn_boss(world, player, "Skeletron", Vector3(0.0, 6.0, -10.0))
	assert_object(skel).is_not_null()
	if skel != null:
		assert_int(skel.Health.MaxHealth).is_equal(8800)
		assert_int(skel.ContactDamage).is_equal(70)
		for _i in range(2):
			await get_tree().physics_frame
		assert_int(skel.Health.Defense).override_failure_message(
			"Expert Skeletron with two hands should have 10 + 50 = 60 defense").is_equal(60)
		skel.ForceSkeletronSkullVolley()
		await get_tree().physics_frame
		var skull = null
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and str(p.SpriteName) == "Projectile_270":
				skull = p
				break
		assert_object(skull).override_failure_message(
			"Expert Skeletron did not spawn Projectile_270 homing skull").is_not_null()
		if skull != null:
			assert_int(skull.SpriteFrames).is_equal(3)
			assert_int(skull.Damage).override_failure_message(
				"Expert Skeletron skull damage should be 34 (17 x2)").is_equal(34)
		# Killing one hand lowers the Expert defense aura.
		var victim_hand = null
		for part in get_tree().get_nodes_in_group("boss_part"):
			if is_instance_valid(part) and str(part.PartKind) == "SkeletronHand":
				victim_hand = part
				break
		if victim_hand != null:
			victim_hand.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
			for _i in range(3):
				await get_tree().process_frame
		skel.ForceSkeletronAttack("Hover")
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(skel.SkeletronHandsAlive).is_equal(1)
		assert_int(skel.Health.Defense).override_failure_message(
			"Expert Skeletron with one hand should have 10 + 25 = 35 defense").is_equal(35)
		skel.ForceSkeletronAttack("EnragedRush")
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(skel.ContactDamage).override_failure_message(
			"Skeletron daytime/enraged rush damage should be 9999").is_equal(9999)
		assert_int(skel.Health.Defense).is_equal(9999)
	world.SetWorldDifficulty("Classic")
	await _clear_bosses()

	# Dungeon Guardian: missing vanilla NPC 68, 9999 stats, lethal rush, Bone Key drop.
	var guardian = await _spawn_boss(world, player, "DungeonGuardian", Vector3(0.0, 5.0, -12.0))
	assert_object(guardian).is_not_null()
	if guardian != null:
		assert_int(guardian.Health.MaxHealth).is_equal(9999)
		assert_int(guardian.Health.Defense).is_equal(9999)
		assert_int(guardian.ContactDamage).is_equal(9999)
		assert_int(guardian.DungeonGuardianState).is_equal(2)
		assert_object(guardian.MainSprite).is_not_null()
		if guardian.MainSprite != null:
			assert_str(guardian.MainSprite.SpriteName).is_equal("NPC_68")
		assert_object(guardian.get_node_or_null("Model/Model3D")).override_failure_message(
			"Dungeon Guardian must attach its dedicated 3D skull model").is_not_null()
		var dist_before: float = guardian.global_position.distance_to(player.global_position)
		for _i in range(12):
			await get_tree().physics_frame
		var dist_after: float = guardian.global_position.distance_to(player.global_position)
		assert_bool(dist_after < dist_before - 0.5).override_failure_message(
			"Dungeon Guardian should rush straight at the player").is_true()
		guardian.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
		for _i in range(4):
			await get_tree().process_frame
		assert_int(_count_dropped("BoneKey")).override_failure_message(
			"Dungeon Guardian should always drop Bone Key (Item 1169)").is_equal(1)
		assert_bool(world.IsBossDefeated("DungeonGuardian")).override_failure_message(
			"Dungeon Guardian must not count as a progression boss defeat").is_false()
		assert_int(world.WorldEvents.GetBestiaryKillCount("DungeonGuardian")).is_equal(1)
	await _clear_bosses()

	# Vanilla dungeon spawn branch: pre-Skeletron Dungeon attempts spawn NPC 68, post-Skeletron does not.
	await _place_slab(world, player, "BlueDungeonBrick", 4, 3, -4)
	assert_str(str(world.SpawnManager.ResolveCurrentSpawnBiome())).override_failure_message(
		"Dungeon brick slab should resolve to Dungeon biome").is_equal("Dungeon")
	world.SpawnManager.AttemptSpawnForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	var dungeon_guardians := 0
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "DungeonGuardian":
			dungeon_guardians += 1
	assert_int(dungeon_guardians).override_failure_message(
		"Pre-Skeletron Dungeon spawn attempt should spawn Dungeon Guardian").is_equal(1)
	await _clear_bosses()
	world.MarkBossDefeated("Skeletron")
	world.SpawnManager.AttemptSpawnForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	dungeon_guardians = 0
	for node in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "DungeonGuardian":
			dungeon_guardians += 1
	assert_int(dungeon_guardians).override_failure_message(
		"Post-Skeletron Dungeon spawns must not spawn Dungeon Guardian").is_equal(0)
	await Helper.dispose_world(self, world)


func test_wall_of_flesh_advance_eyes_hungry_and_expert() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wof = await _spawn_boss(world, player, "WallOfFlesh", Vector3(0.0, 4.2, -12.0))
	assert_object(wof).is_not_null()
	if wof == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(wof.WallOfFleshEyesAlive).is_equal(2)
	assert_int(wof.WallOfFleshHungryAlive).is_equal(11)
	var dir: Vector3 = wof.WallOfFleshDirection
	var start_pos: Vector3 = wof.global_position
	var start_travel: float = float(wof.WallOfFleshTravelMeters)
	for _i in range(60):
		await get_tree().physics_frame
	var moved: Vector3 = wof.global_position - start_pos
	var advance: float = moved.dot(dir)
	var expected: float = 1.5 * 1.875 # Classic 1.5 px/tick at 60 ticks/s
	assert_bool(advance > expected * 0.75 and advance < expected * 1.35).override_failure_message(
		"Wall of Flesh 3D advance should be ~2.81 m/s along its fixed axis (got %.2f m)" % advance).is_true()
	assert_bool(absf((float(wof.WallOfFleshTravelMeters) - start_travel) - advance) < 0.5).is_true()

	# Eyes fire EyeLaser (Projectile 83) volleys; full-life classic damage 11.
	wof.ForceWallOfFleshEyeShot()
	for _i in range(3):
		await get_tree().physics_frame
	var laser_count := 0
	var laser_damage := 0
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.SpriteName) == "Projectile_83":
			laser_count += 1
			laser_damage = int(p.Damage)
	assert_int(laser_count).override_failure_message(
		"Both Wall of Flesh Eyes should each fire one EyeLaser").is_greater_equal(2)
	assert_int(laser_damage).override_failure_message(
		"Classic full-life EyeLaser damage should be 11").is_equal(11)

	# Hungry is anchored to the wall, steps up damage/defense with wall HP, and hit-stuns.
	var hungry = null
	for part in get_tree().get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and str(part.PartKind) == "WallOfFleshHungry":
			hungry = part
			break
	assert_object(hungry).is_not_null()
	if hungry != null:
		assert_int(hungry.ContactDamage).is_equal(30)
		assert_int(hungry.Health.Defense).is_equal(10)
		hungry.TakeDamage(5, Vector3.ZERO, 0.0, 0)
		await get_tree().physics_frame
		assert_bool(float(hungry.HitStunTicks) > 0.0).override_failure_message(
			"The Hungry should enter its 10-tick justHit stun").is_true()
	wof.Health.CurrentHealth = int(wof.Health.MaxHealth * 0.4)
	for _i in range(4):
		await get_tree().physics_frame
	assert_int(wof.CurrentPhaseIndex).override_failure_message(
		"Wall of Flesh should enter phase 2 at <=45% HP").is_equal(1)
	var speed_before: float = float(wof.WallOfFleshSpeedMeters)
	assert_bool(speed_before > 1.5 * 1.875).override_failure_message(
		"Wall of Flesh speed should increase as life drops").is_true()
	if hungry != null and is_instance_valid(hungry):
		assert_int(hungry.ContactDamage).override_failure_message(
			"The Hungry below 50% wall HP should deal 60 damage").is_equal(60)
		assert_int(hungry.Health.Defense).override_failure_message(
			"Classic The Hungry below 50% wall HP should have 30 defense").is_equal(30)
	await _clear_bosses()

	# Expert scaling: wall 11200/18/150, eyes 11200 HP & 150 contact, Hungry 336 HP / 16 def.
	world.SetWorldDifficulty("Expert")
	wof = await _spawn_boss(world, player, "WallOfFlesh", Vector3(0.0, 4.2, -12.0))
	assert_object(wof).is_not_null()
	if wof != null:
		assert_int(wof.Health.MaxHealth).is_equal(11200)
		assert_int(wof.Health.Defense).is_equal(18)
		assert_int(wof.ContactDamage).is_equal(150)
		var expert_eye = null
		var expert_hungry = null
		for part in get_tree().get_nodes_in_group("boss_part"):
			if not is_instance_valid(part):
				continue
			if str(part.PartKind) == "WallOfFleshEye" and expert_eye == null:
				expert_eye = part
			elif str(part.PartKind) == "WallOfFleshHungry" and expert_hungry == null:
				expert_hungry = part
		if expert_eye != null:
			assert_int(expert_eye.Health.MaxHealth).is_equal(11200)
			assert_int(expert_eye.Health.Defense).is_equal(6)
			assert_int(expert_eye.ContactDamage).is_equal(150)
		if expert_hungry != null:
			assert_int(expert_hungry.Health.MaxHealth).is_equal(336)
			assert_int(expert_hungry.Health.Defense).is_equal(16)
			assert_int(expert_hungry.ContactDamage).is_equal(60)
		for _i in range(3):
			await get_tree().physics_frame
		wof.ForceWallOfFleshEyeShot()
		for _i in range(3):
			await get_tree().physics_frame
		var expert_laser_damage := 0
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and str(p.SpriteName) == "Projectile_83":
				expert_laser_damage = maxi(expert_laser_damage, int(p.Damage))
		assert_int(expert_laser_damage).override_failure_message(
			"Expert Wall of Flesh EyeLaser damage should be 22 (11 x2)").is_equal(22)
		# Expert extra Hungry spawns only when a 0.1 wall slot is free (until then 11 fill all 10 slots).
		assert_int(wof.ForceWallOfFleshSpawnExtraHungry()).override_failure_message(
			"Expert extra Hungry should not duplicate occupied wall slots").is_equal(0)
		if expert_hungry != null:
			expert_hungry.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
			for _i in range(3):
				await get_tree().process_frame
		assert_int(wof.WallOfFleshHungryIISpawned).override_failure_message(
			"Killed The Hungry should spawn The Hungry II (NPC 116)").is_equal(1)
		assert_int(_count_group("enemy", "TheHungryII")).is_greater_equal(1)
		assert_int(wof.WallOfFleshHungryAlive).is_equal(10)
		assert_int(wof.ForceWallOfFleshSpawnExtraHungry()).override_failure_message(
			"Expert extra Hungry should spawn once a wall slot is free").is_equal(1)
		assert_int(wof.WallOfFleshHungryAlive).is_equal(11)
		assert_int(wof.WallOfFleshExtraHungrySpawned).is_equal(1)
	world.SetWorldDifficulty("Classic")
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_queen_bee_states_stingers_bees_enrage_and_expert_defense() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var bee = await _spawn_boss(world, player, "QueenBee", Vector3(0.0, 5.0, -10.0))
	assert_object(bee).is_not_null()
	if bee == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(bee.QueenBeeState).is_equal(0)
	assert_bool(bee.QueenBeeEnraged).override_failure_message(
		"Queen Bee above surface / outside Jungle should enrage (num658 >= 1)").is_true()
	assert_int(bee.Health.Defense).is_equal(8)

	# Stinger barrage fires QueenBeeStinger (Projectile 719) at the player.
	bee.ForceQueenBeeAttack("StingerBarrage")
	for _i in range(80):
		await get_tree().physics_frame
		if int(bee.QueenBeeStingersFired) >= 1:
			break
	assert_int(bee.QueenBeeStingersFired).override_failure_message(
		"Queen Bee state 3 did not fire a QueenBeeStinger").is_greater_equal(1)
	var stinger = null
	for p in get_tree().get_nodes_in_group("boss_projectile"):
		if is_instance_valid(p) and str(p.SpriteName) == "Projectile_719":
			stinger = p
			break
	assert_object(stinger).override_failure_message("Missing Projectile_719 stinger").is_not_null()
	if stinger != null:
		assert_int(stinger.Damage).override_failure_message(
			"Classic Queen Bee stinger damage should be 11").is_equal(11)

	# Chase/spit state generates bee groups; charge state dashes straight at the player.
	await _clear_bosses()
	bee = await _spawn_boss(world, player, "QueenBee", Vector3(0.0, 5.0, -10.0))
	if bee != null:
		var attacks_before: int = int(bee.QueenBeeAttacksStarted)
		bee.ForceQueenBeeAttack("ChaseSpit")
		for _i in range(90):
			await get_tree().physics_frame
			if int(bee.QueenBeeBeesSpawned) >= 1:
				break
		assert_int(bee.QueenBeeAttacksStarted).is_greater(attacks_before)
		assert_int(bee.QueenBeeBeesSpawned).override_failure_message(
			"Queen Bee state 1 did not spawn Bees/Hornets").is_greater_equal(1)
		await _clear_bosses()
		bee = await _spawn_boss(world, player, "QueenBee", Vector3(0.0, 0.5, -5.0))
		if bee != null:
			bee.global_position = player.global_position + Vector3(0.0, 1.2, -4.0)
			bee.ForceQueenBeeAttack("Charge")
			await get_tree().physics_frame
			assert_bool(float(bee.QueenBeeVelocityPixels) > 8.0).override_failure_message(
				"Queen Bee close-range charge should dash at >8 px/tick").is_true()
	await _clear_bosses()

	# Expert: 4760 HP / 54 contact, defense grows up to +20 with missing life, stinger x2.
	world.SetWorldDifficulty("Expert")
	bee = await _spawn_boss(world, player, "QueenBee", Vector3(0.0, 5.0, -10.0))
	assert_object(bee).is_not_null()
	if bee != null:
		assert_int(bee.Health.MaxHealth).is_equal(4760)
		assert_int(bee.ContactDamage).is_equal(54)
		assert_int(bee.QueenBeeDefense).is_equal(8)
		bee.Health.CurrentHealth = int(bee.Health.MaxHealth * 0.5)
		for _i in range(3):
			await get_tree().physics_frame
		assert_int(bee.QueenBeeDefense).override_failure_message(
			"Expert Queen Bee at 50%% life should have 18 defense").is_equal(18)
		bee.ForceQueenBeeStinger()
		await get_tree().physics_frame
		var expert_stinger_damage := 0
		for p in get_tree().get_nodes_in_group("boss_projectile"):
			if is_instance_valid(p) and str(p.SpriteName) == "Projectile_719":
				expert_stinger_damage = maxi(expert_stinger_damage, int(p.Damage))
		assert_int(expert_stinger_damage).override_failure_message(
			"Expert Queen Bee stinger damage should be 22").is_equal(22)
	world.SetWorldDifficulty("Classic")
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_eater_of_worlds_segments_movement_split_and_expert_vile_spit() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var eater = await _spawn_boss(world, player, "EaterOfWorlds", Vector3(-1.2, 2.0, -6.5))
	assert_object(eater).is_not_null()
	if eater == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(eater.SegmentCount).is_equal(67)
	assert_int(eater.AliveSegments).is_equal(67)
	assert_int(eater.Health.MaxHealth).is_equal(10050)
	assert_int(_count_group("worm_segment")).is_equal(67)
	var head0 = eater.get_node_or_null("WormSegment_0")
	var tail66 = eater.get_node_or_null("WormSegment_66")
	assert_object(head0).is_not_null()
	assert_object(tail66).is_not_null()
	if head0 != null and tail66 != null:
		assert_str(head0.get_node("Hd2dSprite").SpriteName).is_equal("NPC_13")
		assert_str(tail66.get_node("Hd2dSprite").SpriteName).is_equal("NPC_15")
		var dist_before: float = head0.global_position.distance_to(player.global_position)
		for _i in range(60):
			await get_tree().physics_frame
		var dist_after: float = head0.global_position.distance_to(player.global_position)
		assert_bool(dist_after < dist_before - 0.3).override_failure_message(
			"Eater of Worlds head should burrow toward the player").is_true()
		var seg1 = eater.get_node_or_null("WormSegment_1")
		if seg1 != null:
			var spacing: float = head0.global_position.distance_to(seg1.global_position)
			assert_bool(absf(spacing - 38.0 * 0.03125) < 0.35).override_failure_message(
				"Eater of Worlds body segments should follow at the 38 px vanilla spacing (got %.2f)" % spacing).is_true()

	# Destroy a middle segment: splits into two chains, exposed ends transform to head/tail.
	assert_bool(eater.ForceWormSegmentDamageForTest(33, 5000)).is_true()
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_int(eater.AliveSegments).override_failure_message(
		"Middle segment death should leave 66 living segments").is_equal(66)
	assert_int(eater.WormChainCount).override_failure_message(
		"Middle segment death should split into two independent worm chains").is_equal(2)
	assert_int(eater.SplitCount).is_equal(1)
	assert_int(eater.Health.CurrentHealth).override_failure_message(
		"Worm health bar should sum surviving segments (66 x 150)").is_equal(9900)
	var seg33 = eater.get_node_or_null("WormSegment_33")
	assert_bool(seg33 == null or not seg33.visible).is_true()
	var new_head = eater.get_node_or_null("WormSegment_34")
	var new_tail = eater.get_node_or_null("WormSegment_32")
	if new_head != null:
		assert_str(new_head.get_node("Hd2dSprite").SpriteName).override_failure_message(
			"Tail half's first living segment should transform into a head (NPC_13)").is_equal("NPC_13")
	if new_tail != null:
		assert_str(new_tail.get_node("Hd2dSprite").SpriteName).override_failure_message(
			"Head half's last living segment should transform into a tail (NPC_15)").is_equal("NPC_15")

	# Kill the original head: next segment becomes head, no extra split.
	assert_bool(eater.ForceWormSegmentDamageForTest(0, 5000)).is_true()
	await get_tree().process_frame
	await get_tree().physics_frame
	assert_int(eater.WormChainCount).is_equal(2)
	var seg1_node = eater.get_node_or_null("WormSegment_1")
	if seg1_node != null:
		assert_str(seg1_node.get_node("Hd2dSprite").SpriteName).is_equal("NPC_13")
	# Kill every remaining segment: worm dies.
	for i in range(67):
		if eater.IsSegmentAlive(i):
			eater.ForceWormSegmentDamageForTest(i, 5000)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(not is_instance_valid(eater) or eater.IsDead).override_failure_message(
		"Eater of Worlds should die when all segments are destroyed").is_true()
	await _clear_bosses()

	# Expert: 72 segments (70 bodies + head + tail) * 210 HP = 15,120; Vile Spit NPC 666.
	world.SetWorldDifficulty("Expert")
	eater = await _spawn_boss(world, player, "EaterOfWorlds", Vector3(-1.2, 2.0, -6.5))
	assert_object(eater).is_not_null()
	if eater != null:
		assert_int(eater.SegmentCount).is_equal(72)
		assert_int(eater.AliveSegments).is_equal(72)
		assert_int(eater.SegmentMaxHp).is_equal(210)
		assert_int(eater.Health.MaxHealth).is_equal(15120)
		assert_int(eater.Health.Defense).is_equal(4)
		assert_int(eater.ContactDamage).is_equal(48)
		assert_int(eater.SegmentContactDamage(0)).is_equal(48)
		assert_int(eater.SegmentContactDamage(1)).is_equal(21)
		assert_int(eater.SegmentContactDamage(71)).is_equal(18)
		assert_bool(eater.ForceWormVileSpit()).is_true()
		for _i in range(2):
			await get_tree().process_frame
		assert_int(eater.VileSpitsSpawned).is_equal(1)
		assert_int(_count_group("enemy", "VileSpitEaterOfWorlds")).is_greater_equal(1)
	world.SetWorldDifficulty("Classic")
	await _clear_bosses()
	await Helper.dispose_world(self, world)


func test_prehardmode_expert_master_scaling_and_journey() -> void:
	var holder: Array = await _spawn_world(60.0)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# (type, Expert HP, Expert contact, Master HP, Master contact, Journey HP)
	var expectations := [
		["EyeOfCthulhu", 3640, 30, 4641, 45, 1400],
		["KingSlime", 2800, 64, 3570, 96, 1000],
		["EaterOfWorlds", 15120, 48, 19296, 73, 5025],
		["BrainOfCthulhu", 2125, 54, 2709, 81, 625],
		["Skeletron", 8800, 70, 11220, 106, 2200],
		["WallOfFlesh", 11200, 150, 14280, 225, 4000],
		["QueenBee", 4760, 54, 6069, 81, 1700],
		["DungeonGuardian", 19998, 9999, 29997, 9999, 5000],
	]
	for entry in expectations:
		var type_id := str(entry[0])
		for mode in ["Expert", "Master", "Journey"]:
			await _clear_bosses()
			world.SetWorldDifficulty(mode)
			var boss = await _spawn_boss(world, player, type_id)
			assert_object(boss).override_failure_message("Failed to spawn %s (%s)" % [type_id, mode]).is_not_null()
			if boss == null:
				continue
			var expected_hp := int(entry[1]) if mode == "Expert" else int(entry[3]) if mode == "Master" else int(entry[5])
			var expected_contact := int(entry[2]) if mode == "Expert" else int(entry[4]) if mode == "Master" else -1
			assert_int(boss.Health.MaxHealth).override_failure_message(
				"%s %s HP mismatch" % [type_id, mode]).is_equal(expected_hp)
			if expected_contact >= 0:
				assert_int(boss.ContactDamage).override_failure_message(
					"%s %s contact damage mismatch" % [type_id, mode]).is_equal(expected_contact)
			if type_id == "DungeonGuardian" and mode != "Journey":
				assert_int(boss.Health.Defense).is_equal(9999)
			if type_id == "WallOfFlesh" and mode != "Journey":
				assert_int(boss.Health.Defense).is_equal(18)
			if type_id == "EaterOfWorlds" and mode == "Master":
				assert_int(boss.SegmentMaxHp).is_equal(268)
			if type_id == "Skeletron" and (mode == "Expert" or mode == "Master"):
				var hand_hp := 1560 if mode == "Expert" else 1989
				for part in get_tree().get_nodes_in_group("boss_part"):
					if is_instance_valid(part) and str(part.PartKind) == "SkeletronHand":
						assert_int(part.Health.MaxHealth).override_failure_message(
							"Skeletron hand %s HP mismatch" % mode).is_equal(hand_hp)
						break
			if type_id == "BrainOfCthulhu" and mode == "Master":
				for creeper in get_tree().get_nodes_in_group("boss_minion"):
					if is_instance_valid(creeper) and str(creeper.TypeId) == "Creeper":
						assert_int(creeper.Health.MaxHealth).override_failure_message(
							"Master Creeper HP should be 217").is_equal(217)
						assert_int(creeper.ContactDamage).is_equal(54)
						break
	world.SetWorldDifficulty("Classic")
	await _clear_bosses()
	await Helper.dispose_world(self, world)
