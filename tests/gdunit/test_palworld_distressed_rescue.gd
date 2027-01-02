extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-PALWORLD-DISTRESSED-RESCUE-PARITY:
# Vanilla NPC 695 PalworldCattivaDistressed / 696 PalworldFoxsparksDistressed
# (NPC.cs AI_127_Pal):
# - friendly 250 HP / 0 DEF / 0 DMG / 0.5 KB resist, hidden from Bestiary;
# - spawn with two GoblinArcher guards that guard until hit or player within 200 px;
# - once both guards are gone, wait for player within 100 px, then joy sound and
#   120-tick reward drop of PalworldMinionCattiva(5663) / PalworldMinionFoxsparks(5664);
# - surface day spawn selector 1/160 with inventory bias and single active pal;
# - authentic NPC_695 3-frame sheet, NPC_696 24-frame baked layout and pain/joy sounds.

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
	world.SpawnManager.MaxSpawns = 200
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _find_pal(type_id: String) -> Node:
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and not enemy.is_queued_for_deletion() and str(enemy.TypeId) == type_id:
			return enemy
	return null

func _guards_for(pal: Node) -> Array:
	var guards: Array = []
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if not is_instance_valid(enemy) or enemy.is_queued_for_deletion():
			continue
		if str(enemy.TypeId) == "GoblinArcher" and bool(enemy.IsGuardingPal):
			guards.append(enemy)
	return guards

func _count_drops(item_id: String) -> int:
	var total := 0
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop) and not drop.is_queued_for_deletion() and str(drop.ItemId) == item_id:
			total += int(drop.Amount)
	return total

func _spawn_and_verify_pal(world: Node, player: CharacterBody3D, type_id: String, offset: Vector3) -> Node:
	var spawner = world.SpawnManager
	spawner.SpawnMinion(type_id, player.global_position + offset)
	await get_tree().process_frame
	await get_tree().process_frame
	for _i in range(20):
		await get_tree().physics_frame
	var pal = _find_pal(type_id)
	assert_object(pal).override_failure_message("Failed to spawn " + type_id).is_not_null()
	if pal == null:
		return null
	assert_bool(bool(pal.IsPalworldDistressed)).is_true()
	assert_bool(bool(pal.IsPalworldFoxparks)).is_equal(type_id == "PalworldFoxsparksDistressed")
	assert_int(int(pal.PalworldStage)).is_equal(0)
	assert_int(int(pal.Health.MaxHealth)).override_failure_message(type_id + " HP 250").is_equal(250)
	assert_int(int(pal.Health.Defense)).override_failure_message(type_id + " DEF 0").is_equal(0)
	assert_int(int(pal.ContactDamage)).is_equal(0)
	assert_float(float(pal.Health.KnockbackResistance)).is_equal_approx(0.5, 0.001)
	var sprite = pal.get_node("Hd2dSprite")
	assert_object(sprite).is_not_null()
	if type_id == "PalworldCattivaDistressed":
		assert_str(str(sprite.SpriteName)).is_equal("NPC_695")
		assert_int(int(sprite.TotalFrames)).is_equal(3)
		assert_object(pal.get_node_or_null("PalworldFoxparksLight")).is_null()
	else:
		assert_str(str(sprite.SpriteName)).is_equal("NPC_696_Distressed")
		assert_int(int(sprite.TotalFrames)).is_equal(24)
		assert_object(pal.get_node_or_null("PalworldFoxparksLight")).override_failure_message(
			"Foxparks 696 should carry the orange light").is_not_null()
	var model_path := "res://src/entities/enemies/models/%s.scn" % type_id
	if ResourceLoader.exists(model_path):
		assert_object(pal.get_node_or_null("Enemy3dModel")).override_failure_message(
			"Missing Enemy3dModel for " + type_id).is_not_null()
	assert_int(int(pal.PalworldGuardCount)).override_failure_message(
		"AI_127_Pal must spawn exactly 2 GoblinArcher guards").is_equal(2)
	var guards := _guards_for(pal)
	assert_int(guards.size()).override_failure_message("Expected 2 guarding GoblinArchers").is_equal(2)
	for guard in guards:
		assert_int(int(guard.Health.MaxHealth)).is_equal(80)
		assert_bool(bool(guard.get_node("Ai").is_physics_processing())).is_false()
	return pal

func test_palworld_distressed_spawn_guards_rescue_rewards_and_audit() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawner = world.SpawnManager
	var ui = world.get_node("MainGameUI")
	var ground_pos: Vector3 = player.global_position

	# Authentic assets and localization.
	for asset in ["NPC_695", "NPC_696", "NPC_696_Distressed"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % asset)).override_failure_message(
			"Missing sprite " + asset).is_true()
	for sound in ["pal_cattiva_pain", "pal_cattiva_joy", "pal_foxparks_pain", "pal_foxparks_joy"]:
		assert_bool(ResourceLoader.exists("res://resources/sounds/%s.wav" % sound)).override_failure_message(
			"Missing sound " + sound).is_true()
	for key in ["NPCs.NPCName.PalworldCattivaDistressed", "NPCs.NPCName.PalworldFoxsparksDistressed"]:
		var translated := str(TranslationServer.translate(key))
		assert_bool(translated != key and not translated.is_empty() and not translated.contains("{$")).override_failure_message(
			"Unresolved NPC name " + key).is_true()

	# Vanilla surface day spawn selector (1/160, biomes, distance from center, inventory bias).
	assert_str(str(spawner.PickPalworldDistressedSpawnForTest("Forest", 0, false, false, 100, 0, 10, false, false))).is_equal("PalworldFoxsparksDistressed")
	assert_str(str(spawner.PickPalworldDistressedSpawnForTest("Forest", 0, false, false, 100, 0, 40, false, false))).is_equal("PalworldCattivaDistressed")
	assert_str(str(spawner.PickPalworldDistressedSpawnForTest("Corruption", 0, false, false, 100, 0, 90, true, false))).is_equal("PalworldFoxsparksDistressed")
	assert_str(str(spawner.PickPalworldDistressedSpawnForTest("Jungle", 0, false, false, 100, 0, 0, false, true))).is_equal("PalworldCattivaDistressed")
	assert_str(str(spawner.PickPalworldDistressedSpawnForTest("Hallow", 0, false, false, 100, 0, 40, false, false))).is_equal("PalworldCattivaDistressed")
	assert_bool(str(spawner.PickPalworldDistressedSpawnForTest("Forest", 0, false, false, 100, 1, 10, false, false)).is_empty()).is_true()
	assert_bool(str(spawner.PickPalworldDistressedSpawnForTest("Snow", 0, false, false, 100, 0, 10, false, false)).is_empty()).is_true()
	assert_bool(str(spawner.PickPalworldDistressedSpawnForTest("Forest", 1, false, false, 100, 0, 10, false, false)).is_empty()).is_true()
	assert_bool(str(spawner.PickPalworldDistressedSpawnForTest("Forest", 0, true, false, 100, 0, 10, false, false)).is_empty()).is_true()
	assert_bool(str(spawner.PickPalworldDistressedSpawnForTest("Forest", 0, false, true, 100, 0, 10, false, false)).is_empty()).is_true()
	assert_bool(str(spawner.PickPalworldDistressedSpawnForTest("Forest", 0, false, false, 0, 0, 10, false, false)).is_empty()).is_true()

	# Cattiva rescue full flow.
	var pal = await _spawn_and_verify_pal(world, player, "PalworldCattivaDistressed", Vector3(12.0, 2.0, 0.0))
	if pal == null:
		await Helper.dispose_world(self, world)
		return
	# Single-active constraint blocks a second natural pal while this one lives.
	assert_bool(str(spawner.PickPalworldDistressedSpawnForTest("Forest", 0, false, false, 100, 0, 10, false, false)).is_empty()).is_true()
	var guards := _guards_for(pal)
	var guard_hit: Node = guards[0]
	var guard_other: Node = guards[1]
	# Hit releases a guard into normal chase AI.
	guard_hit.TakeDamage(1, Vector3.ZERO, 0.0, 0)
	await get_tree().physics_frame
	assert_bool(bool(guard_hit.IsGuardingPal)).override_failure_message(
		"Hit GoblinArcher should release its guard").is_false()
	assert_bool(bool(guard_hit.get_node("Ai").is_physics_processing())).is_true()
	# Player still far: stage stays 0 while any guard lives. Wait out the 0.66 s
	# hit invincibility from the release test before the lethal hits.
	for _i in range(45):
		await get_tree().physics_frame
	assert_int(int(pal.PalworldStage)).is_equal(0)
	# Kill both guards -> pal advances to stage 1 (await player approach).
	guard_hit.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	guard_other.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
	for _i in range(6):
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_bool(is_instance_valid(pal) and not pal.is_queued_for_deletion()).is_true()
	assert_int(int(pal.PalworldStage)).override_failure_message(
		"Both guards gone should advance pal to waiting stage 1").is_equal(1)
	assert_int(int(pal.PalworldGuardCount)).is_equal(0)
	# Player far -> no reward.
	for _i in range(10):
		await get_tree().physics_frame
	assert_int(_count_drops("PalworldMinionCattiva")).is_zero()
	assert_int(int(pal.PalworldStage)).is_equal(1)
	# Approach within 100 px (3.125 m) -> stage 2, 120 ticks (2 s), reward item 5663.
	player.global_position = pal.global_position + Vector3(2.0, 0.0, 0.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_int(int(pal.PalworldStage)).override_failure_message(
		"Approaching rescued pal should begin reward stage 2").is_equal(2)
	assert_str(str(world.SoundManagerNode.LastSpatialSound)).is_equal("pal_cattiva_joy")
	assert_float(float(world.SoundManagerNode.LastPlayedVolumeScale)).is_equal_approx(0.35, 0.0001)
	assert_float(float(world.SoundManagerNode.LastPlayedPitchJitter)).is_zero()
	assert_int(_count_drops("PalworldMinionCattiva")).is_zero()
	var stage2_frame := Engine.get_physics_frames()
	var rewarded := false
	for _i in range(180):
		await get_tree().physics_frame
		if _count_drops("PalworldMinionCattiva") > 0:
			rewarded = true
			break
	var reward_ticks := Engine.get_physics_frames() - stage2_frame
	assert_bool(rewarded).override_failure_message(
		"Rescued Cattiva should drop PalworldMinionCattiva after 120 ticks").is_true()
	assert_int(reward_ticks).override_failure_message(
		"Cattiva reward should take ~120 ticks, got %d" % reward_ticks).is_between(90, 150)
	for _i in range(3):
		await get_tree().process_frame
	assert_bool(not is_instance_valid(pal) or pal.is_queued_for_deletion()).override_failure_message(
		"Rewarded pal should disappear").is_true()
	for drop in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(drop):
			drop.queue_free()
	await get_tree().process_frame

	# Foxparks rescue full flow (NPC 696) at the verified CheckFloor2 spot.
	player.global_position = ground_pos
	var fox = await _spawn_and_verify_pal(world, player, "PalworldFoxsparksDistressed", Vector3(12.0, 2.0, 0.0))
	if fox != null:
		for guard in _guards_for(fox):
			guard.TakeDamage(999999, Vector3.ZERO, 0.0, 0)
		for _i in range(6):
			await get_tree().process_frame
			await get_tree().physics_frame
		assert_int(int(fox.PalworldStage)).is_equal(1)
		player.global_position = fox.global_position + Vector3(2.0, 0.0, 0.0)
		await get_tree().physics_frame
		await get_tree().physics_frame
		assert_int(int(fox.PalworldStage)).is_equal(2)
		assert_str(str(world.SoundManagerNode.LastSpatialSound)).is_equal("pal_foxparks_joy")
		assert_float(float(world.SoundManagerNode.LastPlayedVolumeScale)).is_equal_approx(0.35, 0.0001)
		assert_float(float(world.SoundManagerNode.LastPlayedPitchJitter)).is_zero()
		var fox_rewarded := false
		for _i in range(180):
			await get_tree().physics_frame
			if _count_drops("PalworldMinionFoxsparks") > 0:
				fox_rewarded = true
				break
		assert_bool(fox_rewarded).override_failure_message(
			"Rescued Foxparks should drop PalworldMinionFoxsparks").is_true()

	# Vanilla AI_127_Pal CheckFloor2 failure: no valid floor at center.X ±6 tiles
	# (high in the air) -> pal despawns immediately, no guards and no reward.
	for _i in range(4):
		await get_tree().process_frame
	player.global_position = ground_pos
	spawner.SpawnMinion("PalworldCattivaDistressed", ground_pos + Vector3(0.0, 40.0, 0.0))
	for _i in range(10):
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_object(_find_pal("PalworldCattivaDistressed")).override_failure_message(
		"Pal without CheckFloor2 floor must despawn").is_null()
	var guarding_after_fail := 0
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and not enemy.is_queued_for_deletion() and bool(enemy.IsGuardingPal):
			guarding_after_fail += 1
	assert_int(guarding_after_fail).is_equal(0)
	assert_int(_count_drops("PalworldMinionCattiva")).is_zero()

	# Vanilla NPCBestiaryDrawOffset Hide=true: excluded from Bestiary entries.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book := ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_object(ui.find_child("Entry_PalworldCattivaDistressed", true, false)).is_null()
	assert_object(ui.find_child("Entry_PalworldFoxsparksDistressed", true, false)).is_null()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
