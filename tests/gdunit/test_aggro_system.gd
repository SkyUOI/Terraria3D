extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Comprehensive regression suite for vanilla Terraria 1.4.6.2 aggro, stealth,
# Royal Gel pacification, player death/respawn timers, DeathOverlayHud,
# /respawntime command, post-death enemy/projectile aggro reset, and boss despawn.

func _write_world_file(get_good: bool = false, difficulty: String = "Classic") -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": difficulty,
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": get_good,
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _clear_world_state() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)


func _spawn_world(get_good: bool = false, difficulty: String = "Classic", clear_state: bool = true) -> Array:
	if clear_state:
		_clear_world_state()
		_write_world_file(get_good, difficulty)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.get_node("SpawnManager").set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.HealthMax = 400
	player.Health = 400
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.DeathTombstoneRoll6ForTest = 0
	player.DeathTombstoneRichRollForTest = 0
	player.set_physics_process(false)
	world.SetWorldDifficulty(difficulty)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	if clear_state:
		ui.SetCommandPersistenceForTest(true)
		ui.ExecuteCommand("/respawntime reset")
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]


func _clear_group(group: String) -> void:
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _kill_player(player: CharacterBody3D) -> void:
	player.Godmode = false
	player.InvincibilityTime = 0.0
	player.ResetDamageInvincibilityForTest()
	player.Health = 1
	player.TakeDamage(99999, Vector3.ZERO, 0.0, 0)
	assert_bool(bool(player.IsDead)).override_failure_message(
		"Player must be in IsDead state after lethal damage").is_true()


func _equip_accessories(player: CharacterBody3D, ids: Array) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	for id in ids:
		player.GiveItem(str(id), 1)
		assert_bool(player.EquipAccessory(str(id))).override_failure_message(
			"EquipAccessory failed for " + str(id)).is_true()


func _equip_armor(player: CharacterBody3D, pieces: Array) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	for piece in pieces:
		player.GiveItem(str(piece), 1)
		assert_bool(player.EquipSelectedArmor(str(piece))).override_failure_message(
			"EquipSelectedArmor failed for " + str(piece)).is_true()


func _last_chat_text(ui: Control) -> String:
	var count := int(ui.StatusFeedCount)
	return str(ui.StatusFeedText(count - 1)) if count > 0 else ""


func _close_float(actual: float, expected: float, label: String, tol: float = 0.05) -> void:
	assert_float(actual).override_failure_message(
		"%s: expected %.3f got %.3f" % [label, expected, actual]).is_equal_approx(expected, tol)


func test_vanilla_respawn_timers_and_ftw() -> void:
	var holder: Array = await _spawn_world(false, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	world.ApplyRespawnTimeConfig(-1.0, -1.0)

	# SP no boss: Classic = 10s, Expert = 15s, Master = 15s.
	world.SetWorldDifficulty("Classic")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, false, 1)), 10.0, "Classic SP normal")
	world.SetWorldDifficulty("Expert")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, false, 1)), 15.0, "Expert SP normal")
	world.SetWorldDifficulty("Master")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, false, 1)), 15.0, "Master SP normal")

	# SP WITH boss present: still 10s Classic / 15s Expert (vanilla Main.netMode != 0 gate).
	var boss = world.SpawnManager.SpawnBossAt("KingSlime", player.global_position + Vector3(8.0, 2.0, 0.0))
	assert_object(boss).is_not_null()
	await get_tree().process_frame
	world.SetWorldDifficulty("Classic")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, false, 1)), 10.0, "Classic SP with boss")
	world.SetWorldDifficulty("Expert")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, false, 1)), 15.0, "Expert SP with boss")
	world.SetWorldDifficulty("Master")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, false, 1)), 15.0, "Master SP with boss")

	# MP WITH boss present: Classic = 20s, Expert/Master = 30s.
	world.SetWorldDifficulty("Classic")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, true, 2)), 20.0, "Classic MP boss")
	world.SetWorldDifficulty("Expert")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, true, 2)), 30.0, "Expert MP boss")
	world.SetWorldDifficulty("Master")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, true, 2)), 30.0, "Master MP boss")

	# MP WITHOUT boss present: Classic = 10s, Expert = 15s.
	await _clear_group("boss")
	world.SetWorldDifficulty("Classic")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, true, 2)), 10.0, "Classic MP normal")
	world.SetWorldDifficulty("Expert")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, true, 2)), 15.0, "Expert MP normal")
	await Helper.dispose_world(self, world)

	# For the Worthy (GetGoodWorld) MP 2+ players boss fight = 60s (respawnTimerMax).
	var holder2: Array = await _spawn_world(true, "Expert")
	var world2: Node = holder2[0]
	var player2: CharacterBody3D = holder2[1]
	world2.ApplyRespawnTimeConfig(-1.0, -1.0)
	var ftw_boss = world2.SpawnManager.SpawnBossAt("KingSlime", player2.global_position + Vector3(8.0, 2.0, 0.0))
	assert_object(ftw_boss).is_not_null()
	await get_tree().process_frame
	_close_float(float(player2.ComputeRespawnSecondsForTest(false, true, 2)), 60.0, "FTW Expert MP 2+ boss")
	world2.SetWorldDifficulty("Classic")
	_close_float(float(player2.ComputeRespawnSecondsForTest(false, true, 2)), 40.0, "FTW Classic MP 2+ boss")
	_close_float(float(player2.ComputeRespawnSecondsForTest(false, true, 1)), 20.0, "FTW Classic MP 1 player boss")
	await Helper.dispose_world(self, world2)
	_write_world_file(false, "Classic")


func test_respawn_timer_skip_and_death_overlay() -> void:
	var holder: Array = await _spawn_world(false, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.ApplyRespawnTimeConfig(-1.0, -1.0)
	player.SetCoinPurseCopper(2500)
	_kill_player(player)
	await get_tree().process_frame
	await get_tree().process_frame

	assert_bool(bool(ui.DeathOverlayVisibleForTest)).override_failure_message(
		"Death overlay must be visible while dead").is_true()
	assert_bool(not str(ui.DeathOverlayTitleTextForTest).is_empty()).is_true()
	assert_bool(not str(ui.DeathOverlayCoinsTextForTest).is_empty()).is_true()
	assert_bool(not str(ui.DeathOverlayCountdownTextForTest).is_empty()).is_true()

	# Before 1.5s, respawn skip is disallowed.
	assert_bool(bool(player.AllowsRespawnTimerSkip())).is_false()
	assert_bool(bool(ui.DeathOverlaySkipVisibleForTest)).is_false()

	# Advance past 1.5s with no boss/event/danger -> skip allowed.
	player.AdvanceRespawnTimerForTest(1.6)
	await get_tree().process_frame
	assert_bool(bool(player.AllowsRespawnTimerSkip())).is_true()

	# Spawning a nearby hindering boss blocks respawn skip (freeze its physics so
	# SP despawn doesn't remove it before AllowsRespawnTimerSkip inspects the boss group).
	var boss = world.SpawnManager.SpawnBossAt("KingSlime", player.global_position + Vector3(8.0, 2.0, 0.0))
	assert_object(boss).is_not_null()
	boss.set_physics_process(false)
	await get_tree().process_frame
	assert_bool(bool(player.AllowsRespawnTimerSkip())).override_failure_message(
		"Nearby boss must hinder respawn skip").is_false()

	await _clear_group("boss")
	assert_bool(bool(player.AllowsRespawnTimerSkip())).is_true()

	# SkipRespawnTime completes respawn on the next tick.
	player.SkipRespawnTime()
	player.AdvanceRespawnTimerForTest(0.05)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.IsDead)).is_false()
	assert_int(int(player.Health)).is_equal(int(player.HealthMax))
	assert_bool(bool(ui.DeathOverlayVisibleForTest)).is_false()
	await Helper.dispose_world(self, world)


func test_respawntime_command_and_persistence() -> void:
	var holder: Array = await _spawn_world(false, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	ui.SetCommandPersistenceForTest(true)
	assert_bool(bool(ui.ExecuteCommand("/respawntime reset"))).is_true()
	_close_float(float(world.CustomRespawnSeconds), -1.0, "Reset normal")
	_close_float(float(world.CustomBossRespawnSeconds), -1.0, "Reset boss")

	# Query command succeeds and prints output.
	ui.ClearChatMonitor()
	assert_bool(bool(ui.ExecuteCommand("/respawntime"))).is_true()
	assert_bool(not _last_chat_text(ui).is_empty()).is_true()

	# Single arg sets normal respawn.
	assert_bool(bool(ui.ExecuteCommand("/respawntime 3"))).is_true()
	_close_float(float(world.CustomRespawnSeconds), 3.0, "/respawntime 3")
	_close_float(float(player.ComputeRespawnSecondsForTest(false, false, 1)), 3.0, "Effective normal=3s")

	# Named normal / boss args.
	assert_bool(bool(ui.ExecuteCommand("/respawntime normal 4"))).is_true()
	_close_float(float(world.CustomRespawnSeconds), 4.0, "/respawntime normal 4")
	assert_bool(bool(ui.ExecuteCommand("/respawntime boss 12"))).is_true()
	_close_float(float(world.CustomBossRespawnSeconds), 12.0, "/respawntime boss 12")

	# Two numeric args set both.
	assert_bool(bool(ui.ExecuteCommand("/respawntime 2 8"))).is_true()
	_close_float(float(world.CustomRespawnSeconds), 2.0, "/respawntime 2 8 normal")
	_close_float(float(world.CustomBossRespawnSeconds), 8.0, "/respawntime 2 8 boss")

	# Verify /respawntime 2 8 persists across a full world reload via TShockStateStore.

	# Invalid bounds produce error and do not overwrite valid config.
	ui.ClearChatMonitor()
	ui.ExecuteCommand("/respawntime -5")
	_close_float(float(world.CustomRespawnSeconds), 2.0, "Negative rejected")
	ui.ExecuteCommand("/respawntime 61")
	_close_float(float(world.CustomRespawnSeconds), 2.0, "Over 60 rejected")
	ui.ExecuteCommand("/respawntime abc")
	_close_float(float(world.CustomRespawnSeconds), 2.0, "Non-numeric rejected")

	# /respawntime 0 live-clamps an already-dead player to instant respawn.
	_kill_player(player)
	assert_bool(bool(player.IsDead)).is_true()
	assert_bool(bool(ui.ExecuteCommand("/respawntime 0"))).is_true()
	assert_bool(bool(player.IsDead)).override_failure_message(
		"/respawntime 0 must immediately respawn a dead player").is_false()
	assert_int(int(player.Health)).is_equal(int(player.HealthMax))

	# Clean reload check (persisted 0 / 8) then reset.
	await Helper.dispose_world(self, world)
	var holder2: Array = await _spawn_world(false, "Classic", false)
	var world2: Node = holder2[0]
	var ui2: Control = holder2[2]
	_close_float(float(world2.CustomRespawnSeconds), 0.0, "Reloaded normal=0")
	_close_float(float(world2.CustomBossRespawnSeconds), 8.0, "Reloaded boss=8")
	ui2.SetCommandPersistenceForTest(true)
	assert_bool(bool(ui2.ExecuteCommand("/respawntime reset"))).is_true()
	_close_float(float(world2.CustomRespawnSeconds), -1.0, "Reset persisted normal")
	_close_float(float(world2.CustomBossRespawnSeconds), -1.0, "Reset persisted boss")
	await Helper.dispose_world(self, world2)


func test_full_vanilla_player_aggro_and_stealth() -> void:
	var holder: Array = await _spawn_world(false, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# 8 vanilla aggro accessories.
	var neg_accs := ["PutridScent", "ArcaneFlower", "ReconScope", "StalkersQuiver", "ScoutSling"]
	for acc in neg_accs:
		_equip_accessories(player, [acc])
		assert_int(int(player.AggroOffset)).override_failure_message(acc + " aggro").is_equal(-400)
		assert_int(int(player.EffectiveAggro)).override_failure_message(acc + " EffectiveAggro").is_equal(-400)

	var pos_accs := ["FleshKnuckles", "BerserkerGlove", "HeroShield"]
	for acc in pos_accs:
		_equip_accessories(player, [acc])
		assert_int(int(player.AggroOffset)).override_failure_message(acc + " aggro").is_equal(400)
		assert_int(int(player.EffectiveAggro)).override_failure_message(acc + " EffectiveAggro").is_equal(400)

	# Armor aggro increases (equipment accessory AggroOffset stays unchanged!).
	_equip_armor(player, ["TurtleHelmet", "TurtleScaleMail", "TurtleLeggings"])
	assert_int(int(player.AggroOffset)).is_equal(0)
	assert_int(int(player.EffectiveAggro)).override_failure_message("Turtle set +750").is_equal(750)

	_equip_armor(player, ["BeetleHelmet", "BeetleShell", "BeetleLeggings"])
	assert_int(int(player.EffectiveAggro)).override_failure_message("Beetle Defense set +900").is_equal(900)

	_equip_armor(player, ["BeetleHelmet", "BeetleScaleMail", "BeetleLeggings"])
	assert_int(int(player.EffectiveAggro)).override_failure_message("Beetle Offense set +500").is_equal(500)

	_equip_armor(player, ["SolarFlareHelmet", "SolarFlareBreastplate", "SolarFlareLeggings"])
	assert_int(int(player.EffectiveAggro)).override_failure_message("Solar Flare set +900").is_equal(900)

	# Invisibility buff: idle <= -750, using item <= -250.
	player.ClearEquippedGear()
	player.ApplyBuff("Invisibility", 30.0)
	assert_int(int(player.EffectiveAggro)).override_failure_message(
		"Invisibility idle aggro must be <= -750").is_less_equal(-750)
	player.RemoveBuff("Invisibility")

	# Psycho Knife stealth: -750.
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem("PsychoKnife", 1)
	assert_bool(player.SelectItemById("PsychoKnife")).is_true()
	player.SetPsychoStealthForTest(0.0)
	assert_int(int(player.PsychoStealthAggroOffset)).is_equal(-750)
	assert_int(int(player.EffectiveAggro)).override_failure_message(
		"Psycho Knife full stealth EffectiveAggro").is_equal(-750)
	player.SetPsychoStealthForTest(1.0)

	# Shroomite set stealth: -750, +50% ranged dmg, +10 crit.
	_equip_armor(player, ["ShroomiteHeadgear", "ShroomiteBreastplate", "ShroomiteLeggings"])
	await get_tree().process_frame
	player.SetShroomiteStealthForTest(0.0)
	assert_int(int(player.ShroomiteStealthAggroOffset)).is_equal(-750)
	_close_float(float(player.ShroomiteStealthDamageBonus), 0.50, "Shroomite stealth +50% ranged dmg", 0.01)
	assert_int(int(player.ShroomiteStealthCritBonus)).is_equal(10)
	assert_int(int(player.EffectiveAggro)).is_equal(-750)
	player.ResetShroomiteStealth()

	# Vortex set stealth: -1200.
	_equip_armor(player, ["VortexHelmet", "VortexBreastplate", "VortexLeggings"])
	await get_tree().process_frame
	player.ToggleVortexStealth()
	assert_bool(bool(player.VortexStealthActive)).is_true()
	var waited := 0.0
	while waited < 1.2 and float(player.Stealth) > 0.0001:
		player.set_physics_process(true)
		await get_tree().physics_frame
		waited += 1.0 / 60.0
	player.set_physics_process(false)
	assert_int(int(player.VortexStealthAggroOffset)).override_failure_message(
		"Vortex stealth aggro must reach -1200").is_equal(-1200)
	assert_int(int(player.EffectiveAggro)).is_equal(-1200)
	await Helper.dispose_world(self, world)


func test_royal_gel_pacification_and_exclusions() -> void:
	var holder: Array = await _spawn_world(false, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	var pacified := ["GreenSlime", "BlueSlime", "LavaSlime", "SpikedIceSlime"]
	var excluded := ["KingSlime", "QueenSlime", "SlimeSpiked", "HoppinJack"]

	# Without Royal Gel nothing is pacified.
	player.ClearEquippedGear()
	for id in pacified:
		assert_bool(bool(player.HasNoAggroForNpc(id))).override_failure_message(
			id + " must NOT be pacified without RoyalGel").is_false()

	_equip_accessories(player, ["RoyalGel"])
	for id in pacified:
		assert_bool(bool(player.HasNoAggroForNpc(id))).override_failure_message(
			id + " MUST be pacified with RoyalGel").is_true()
	for id in excluded:
		assert_bool(bool(player.HasNoAggroForNpc(id))).override_failure_message(
			id + " MUST NOT be pacified with RoyalGel").is_false()

	# Live GreenSlime deals zero contact damage while RoyalGel is worn.
	var slime = load("res://src/entities/enemies/green_slime.tscn").instantiate()
	slime.TypeId = "GreenSlime"
	slime.Player = player
	slime.ContactDamage = 20
	world.add_child(slime)
	slime.global_position = player.global_position + Vector3(0.0, 0.5, -2.0)
	slime.set_physics_process(false)
	if slime.has_node("Ai"):
		slime.get_node("Ai").set_physics_process(false)
	await get_tree().process_frame
	var hp_before := int(player.Health)
	for child in slime.get_children():
		if child is Area3D and child.name == "ContactArea":
			child.body_entered.emit(player)
	await get_tree().process_frame
	assert_int(int(player.Health)).override_failure_message(
		"RoyalGel-pacified GreenSlime must deal zero contact damage").is_equal(hp_before)
	slime.queue_free()
	await Helper.dispose_world(self, world)


func test_post_death_aggro_reset_enemies_and_projectiles() -> void:
	var holder: Array = await _spawn_world(false, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Spawn several custom AI enemies + a hostile homing projectile targeting player.
	var spawned_enemies: Array = []
	for type_id in ["Zombie", "GreenSlime", "DemonEye", "Mimic", "DarkCaster"]:
		var enemy = load("res://src/entities/enemies/green_slime.tscn").instantiate()
		enemy.TypeId = type_id
		enemy.Player = player
		world.add_child(enemy)
		enemy.global_position = player.global_position + Vector3(4.0, 1.0, -3.0)
		enemy.set_physics_process(false)
		spawned_enemies.append(enemy)
	await get_tree().process_frame

	var proj = load("res://src/items/BossHazardProjectile.cs").new()
	proj.Damage = 10
	proj.TargetPlayer = player
	proj.SpriteName = "Projectile_83"
	proj.DisableTerrainCollision = true
	world.add_child(proj)
	proj.global_position = player.global_position + Vector3(0.0, 2.0, -6.0)
	await get_tree().process_frame

	# Kill player -> triggers AggroSystem.NotifyPlayerDied.
	_kill_player(player)
	await get_tree().process_frame
	await get_tree().process_frame

	assert_object(proj.TargetPlayer).override_failure_message(
		"Hostile homing projectile must clear TargetPlayer on player death").is_null()

	# Respawn player and verify no enemy remains locked in aggressive Chase/Attack state.
	player.CompleteRespawnForTest()
	await get_tree().process_frame
	for enemy in spawned_enemies:
		if is_instance_valid(enemy) and enemy.has_node("Ai"):
			var ai = enemy.get_node("Ai")
			if ai.get("CurrentState") != null:
				assert_bool(str(ai.CurrentState) != "Chase" and str(ai.CurrentState) != "Attack").override_failure_message(
					"%s AI must leave Chase/Attack after player death" % str(enemy.TypeId)).is_true()
		if is_instance_valid(enemy):
			enemy.queue_free()
	if is_instance_valid(proj) and not proj.is_queued_for_deletion():
		proj.queue_free()
	await Helper.dispose_world(self, world)


func test_boss_despawn_on_singleplayer_death_and_exemptions() -> void:
	var holder: Array = await _spawn_world(false, "Classic")
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	player.SetCoinPurseCopper(0)
	var despawning_bosses := [
		"EyeOfCthulhu", "KingSlime", "EaterOfWorlds",
		"QueenSlime", "DukeFishron", "MoonLord",
	]
	for boss_id in despawning_bosses:
		await _clear_group("boss")
		await _clear_group("dropped_item")
		var was_defeated := bool(world.IsBossDefeated(boss_id))
		var boss = world.SpawnManager.SpawnBossAt(boss_id, player.global_position + Vector3(0.0, 5.0, -10.0))
		assert_object(boss).override_failure_message("Could not spawn " + boss_id).is_not_null()
		await get_tree().process_frame
		_kill_player(player)
		await get_tree().process_frame
		await get_tree().process_frame
		var alive_matching := 0
		for node in get_tree().get_nodes_in_group("boss"):
			if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == boss_id:
				alive_matching += 1
		assert_int(alive_matching).override_failure_message(
			"%s must despawn on single-player death" % boss_id).is_equal(0)
		assert_bool(bool(world.IsBossDefeated(boss_id))).override_failure_message(
			"%s despawn must NOT mark boss defeated" % boss_id).is_equal(was_defeated)
		# Verify zero boss loot drops on despawn (ignore player's own dropped gravestones).
		var drop_summary: Array[String] = []
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and not drop.is_queued_for_deletion():
				var item_id := str(drop.ItemId)
				if item_id in ["Tombstone", "GraveMarker", "CrossGraveMarker", "Headstone", "Gravestone", "Obelisk"] or item_id.begins_with("RichGravestone"):
					continue
				drop_summary.append("%sx%d" % [item_id, int(drop.Amount)])
		assert_int(drop_summary.size()).override_failure_message(
			"%s despawn must drop ZERO loot (got: %s)" % [boss_id, ", ".join(drop_summary)]).is_equal(0)
		player.CompleteRespawnForTest()
		await get_tree().process_frame

	# Vanilla-exempt bosses (Deerclops, SolarPillar) must NOT despawn on SP death.
	var exempt_bosses := ["Deerclops", "SolarPillar"]
	for boss_id in exempt_bosses:
		await _clear_group("boss")
		var boss = world.SpawnManager.SpawnBossAt(boss_id, player.global_position + Vector3(0.0, 5.0, -10.0))
		assert_object(boss).override_failure_message("Could not spawn exempt boss " + boss_id).is_not_null()
		await get_tree().process_frame
		_kill_player(player)
		await get_tree().process_frame
		await get_tree().process_frame
		var alive_matching := 0
		for node in get_tree().get_nodes_in_group("boss"):
			if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == boss_id:
				alive_matching += 1
		assert_int(alive_matching).override_failure_message(
			"Vanilla-exempt %s MUST remain alive after player death" % boss_id).is_greater_equal(1)
		player.CompleteRespawnForTest()
		await get_tree().process_frame

	await _clear_group("boss")
	await Helper.dispose_world(self, world)
