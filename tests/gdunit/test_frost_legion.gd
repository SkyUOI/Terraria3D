extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const FROST_INFO := {
	"SnowmanGangsta": {"npc": 143, "frames": 4, "hp": 200, "def": 20, "dmg": 50, "kb": 0.60, "sprite": "NPC_143"},
	"MisterStabby": {"npc": 144, "frames": 5, "hp": 240, "def": 26, "dmg": 65, "kb": 0.60, "sprite": "NPC_144"},
	"SnowBalla": {"npc": 145, "frames": 7, "hp": 220, "def": 22, "dmg": 55, "kb": 0.60, "sprite": "NPC_145"},
}

func _reset_world_state() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)

func _spawn_world(preserve_state := false, xmas_override := 0) -> Array:
	if not preserve_state:
		_reset_world_state()
	var world: Node = load("res://src/main.tscn").instantiate()
	world.XMasSeasonOverrideForTest = xmas_override
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	get_tree().root.add_child(world)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	world.XMasSeasonOverrideForTest = xmas_override
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _clear_groups(groups: Array) -> void:
	for group in groups:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _clear_combat() -> void:
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile", "dropped_item"])

func _count_dropped(item_id: String) -> int:
	var total := 0
	for d in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(d) and str(d.ItemId) == item_id:
			total += int(d.Amount)
	return total

func _count_group(group: String) -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			count += 1
	return count

func _find_santa() -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "SantaClaus":
			return npc
	return null

func test_frost_items_assets_localization_and_pool_selection() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents

	# Runtime assets imported from the vanilla references.
	for path in [
		"res://resources/images/Item_602.png",
		"res://resources/images/Extra_7.png",
		"res://resources/images/Projectile_109.png",
		"res://resources/images/NPC_143.png",
		"res://resources/images/NPC_144.png",
		"res://resources/images/NPC_145.png",
		"res://resources/sounds/NPC_Hit_11.wav",
		"res://resources/sounds/NPC_Killed_15.wav",
	]:
		assert_bool(ResourceLoader.exists(path)).override_failure_message("Missing asset " + path).is_true()
		assert_object(load(path)).override_failure_message("Could not load " + path).is_not_null()

	player.ClearMainInventory()
	player.GiveItem("SnowGlobe", 2)
	assert_int(player.CountInventoryItem("SnowGlobe")).is_equal(2)
	assert_bool(player.SelectItemById("SnowGlobe")).is_true()

	var keys := [
		"Items.ItemName.SnowGlobe",
		"Legacy.LegacyInterface.87",
		"Legacy.LegacyMisc.4",
		"Legacy.LegacyMisc.7",
		"Game.Bestiary_Invasions.FrostLegion",
	]
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in keys:
			var text := str(TranslationServer.translate(key))
			assert_bool(text != key and not text.is_empty()).override_failure_message(
				"Missing %s localization for %s" % [locale, key]).is_true()
	TranslationServer.set_locale("en-US")

	# Vanilla NPC.cs invasionType == 2 spawn weights:
	# rand.Next(7)==0 -> 145, else rand.Next(3)==0 -> 143, else 144.
	assert_int(int(events.SelectFrostInvasionSpawn(0, 1))).is_equal(145)
	assert_int(int(events.SelectFrostInvasionSpawn(1, 0))).is_equal(143)
	assert_int(int(events.SelectFrostInvasionSpawn(1, 1))).is_equal(144)
	var seen := {}
	var counts := {143: 0, 144: 0, 145: 0}
	for seed in range(900):
		var npc_id := int(events.RollFrostInvasionNpcForTest(seed))
		assert_bool(npc_id in [143, 144, 145]).override_failure_message(
			"Unexpected Frost Legion spawn NPC %d" % npc_id).is_true()
		seen[npc_id] = true
		counts[npc_id] = int(counts[npc_id]) + 1
	for npc_id in [143, 144, 145]:
		assert_bool(seen.has(npc_id)).override_failure_message(
			"Frost spawn pool never produced NPC %d" % npc_id).is_true()
	# 145 is 1/7 (~14%), 143 is 6/7 * 1/3 (~29%), 144 is ~57%.
	assert_int(int(counts[145])).is_greater_equal(80)
	assert_int(int(counts[145])).is_less_equal(180)
	assert_int(int(counts[143])).is_greater_equal(180)
	assert_int(int(counts[143])).is_less_equal(340)
	assert_int(int(counts[144])).is_greater_equal(400)
	await Helper.dispose_world(self, world)

func test_snowglobe_gate_hud_progress_enemies_and_completion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var events = world.WorldEvents

	# Main.CanStartInvasion(2): requires a player with max life >= 200.
	player.ClearMainInventory()
	player.GiveItem("SnowGlobe", 2)
	player.SelectItemById("SnowGlobe")
	player.HealthMax = 199
	player.Health = 199
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(str(events.ActiveInvasion)).is_empty()
	assert_bool(bool(events.FrostLegionActive)).is_false()
	assert_int(player.CountInventoryItem("SnowGlobe")).is_equal(2)

	player.HealthMax = 200
	player.Health = 200
	player.SelectItemById("SnowGlobe")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_str(str(events.ActiveInvasion)).is_equal("FrostLegion")
	assert_bool(bool(events.FrostLegionActive)).is_true()
	assert_int(int(events.FrostLegionInvasionSizeStart)).is_equal(120)
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(120)
	assert_int(int(events.InvasionSizeStart)).is_equal(120)
	assert_int(int(events.InvasionSize)).is_equal(120)
	assert_int(int(events.InvasionProgress)).is_equal(0)
	assert_int(player.CountInventoryItem("SnowGlobe")).is_equal(1)
	assert_bool(float(player.UseCooldownRemaining) > 0.5).is_true()

	# A second Snow Globe is not consumed while another invasion is active.
	player.SelectItemById("SnowGlobe")
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(player.CountInventoryItem("SnowGlobe")).is_equal(1)
	assert_str(str(events.ActiveInvasion)).is_equal("FrostLegion")

	# HUD: Frost Legion title (LegacyInterface.87), Extra_7 icon, Cleared X% text.
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Frost Legion progress HUD should be visible").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Legacy.LegacyInterface.87")))
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_7.png")).override_failure_message(
		"Frost Legion HUD should use Extra_7 icon, got '%s'" % str(ui.InvasionProgressIconTexture)).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("0%")).is_true()
	assert_str(str(ui.StatusFeedText(int(ui.StatusFeedCount) - 1))).is_equal(
		str(TranslationServer.translate("Legacy.LegacyMisc.7")))

	# Event spawner helper emits one Frost Legion enemy from the vanilla pool.
	events.SpawnFrostWaveForTest()
	await get_tree().process_frame
	assert_int(_count_group("frost_enemy")).is_greater_equal(1)
	await _clear_combat()

	# Spawn all three vanilla NPC types and verify stats/sprites/AI registry values.
	var base: Vector3 = player.global_position + Vector3(4.0, 0.3, 2.0)
	for type_id in FROST_INFO:
		var info: Dictionary = FROST_INFO[type_id]
		var enemy = events.SpawnFrostEnemyForTest(int(info["npc"]), base)
		assert_object(enemy).override_failure_message("Failed to spawn " + str(type_id)).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		assert_str(str(enemy.TypeId)).is_equal(str(type_id))
		assert_bool(enemy.is_in_group("frost_enemy")).is_true()
		assert_bool(enemy.is_in_group("enemy")).is_true()
		var health = enemy.get_node("Health")
		assert_int(int(health.MaxHealth)).override_failure_message("%s MaxHealth" % type_id).is_equal(int(info["hp"]))
		assert_int(int(health.CurrentHealth)).is_equal(int(info["hp"]))
		assert_int(int(health.Defense)).override_failure_message("%s Defense" % type_id).is_equal(int(info["def"]))
		assert_int(int(enemy.ContactDamage)).override_failure_message("%s Damage" % type_id).is_equal(int(info["dmg"]))
		assert_float(float(health.KnockbackResistance)).override_failure_message("%s KB" % type_id).is_equal_approx(float(info["kb"]), 0.001)
		assert_bool(bool(enemy.IsFlying)).is_false()
		var sprite = enemy.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).is_equal(str(info["sprite"]))
		assert_int(int(sprite.TotalFrames)).is_equal(int(info["frames"]))
		assert_int(int(sprite.WalkFrameCount)).is_equal(int(info["frames"]) - 1)
		if int(info["npc"]) != 143:
			enemy.queue_free()
	await get_tree().process_frame

	# Real death (NPC 143) decrements invasion size by 1 and records the Bestiary kill.
	var snowman_143 = null
	for node in get_tree().get_nodes_in_group("frost_enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "SnowmanGangsta":
			snowman_143 = node
			break
	assert_object(snowman_143).is_not_null()
	if snowman_143 != null:
		snowman_143.Health.Kill()
		await get_tree().process_frame
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(119)
	assert_int(int(events.InvasionSize)).is_equal(119)
	assert_int(int(events.InvasionKills)).is_equal(1)
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("SnowmanGangsta"))).is_greater_equal(1)

	# Non-Frost enemies do not reduce Frost Legion size.
	events.RecordEnemyKill("GoblinPeon")
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(119)

	# Eleven more points => 12/120 = 10% cleared.
	for _i in range(11):
		events.NotifyFrostEnemyKilled(144)
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(108)
	assert_int(int(events.InvasionProgress)).is_equal(10)
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(str(ui.InvasionProgressWaveText).contains("10%")).override_failure_message(
		"Frost Legion HUD should show Cleared 10%%, got '%s'" % str(ui.InvasionProgressWaveText)).is_true()
	assert_bool(absf(float(ui.InvasionProgressFraction) - 0.10) < 0.02).is_true()

	# 50% cleared at 60/120.
	for _i in range(48):
		events.NotifyFrostEnemyKilled(143)
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(60)
	assert_int(int(events.InvasionProgress)).is_equal(50)
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(str(ui.InvasionProgressWaveText).contains("50%")).is_true()

	# Finish: remaining 60 points clear the invasion, set DownedFrost and clean hostiles.
	events.SpawnFrostEnemyForTest(143, base + Vector3(2, 0, 0))
	events.SpawnFrostEnemyForTest(144, base + Vector3(-2, 0, 0))
	events.SpawnFrostEnemyForTest(145, base + Vector3(0, 0, 2))
	await get_tree().process_frame
	for _i in range(60):
		events.NotifyFrostEnemyKilled(145)
	assert_bool(bool(events.FrostLegionActive)).is_false()
	assert_str(str(events.ActiveInvasion)).is_empty()
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(0)
	assert_int(int(events.InvasionProgress)).is_equal(100)
	assert_bool(bool(world.IsFrostLegionDefeated())).override_failure_message(
		"Completing Frost Legion should set NPC.downedFrost").is_true()
	assert_bool(bool(world.IsFrostLegionDefeated())).is_true()
	assert_bool(bool(events.CaptureFrostSaveIsNullForTest())).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(_count_group("frost_enemy")).is_equal(0)
	assert_int(_count_group("frost_projectile")).is_equal(0)
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Frost Legion HUD should hide after completion").is_false()
	assert_str(str(ui.StatusFeedText(int(ui.StatusFeedCount) - 1))).is_equal(
		str(TranslationServer.translate("Legacy.LegacyMisc.4")))
	await Helper.dispose_world(self, world)

func test_frost_enemy_real_physics_lands_and_hops_toward_player() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.StartFrostLegion()
	var start: Vector3 = player.global_position + Vector3(3.0, 0.6, 0.0)
	var enemy = events.SpawnFrostEnemyForTest(144, start)
	assert_object(enemy).is_not_null()
	if enemy == null:
		await Helper.dispose_world(self, world)
		return
	enemy.set_physics_process(true)
	var start_x: float = enemy.global_position.x
	for _i in range(30):
		await get_tree().physics_frame
	assert_bool(enemy.global_position.y > player.global_position.y - 1.5).override_failure_message(
		"Frost Legion enemy fell through the terrain (y=%.2f playerY=%.2f)" % [
			enemy.global_position.y, player.global_position.y]).is_true()
	# Vanilla AI_038 hops toward the player with 6/8.2 px/tick vertical jumps;
	# after three hops it can overshoot the player, so check the initial
	# approach direction instead of the final distance.
	assert_float(enemy.global_position.x).override_failure_message(
		"Frost Legion enemy should hop toward the player (startX=%.2f endX=%.2f)" % [
			start_x, enemy.global_position.x]).is_less(start_x - 0.05)
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_frost_enemy_ai_projectiles_sounds_drops_and_difficulty() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	events.StartFrostLegion()
	var base: Vector3 = player.global_position + Vector3(2.0, 0.3, 8.0)

	# NPC 143 Snowman Gangsta: 120-tick horizontal Projectile 109 (damage 25, speed 12, timeLeft 300).
	var gangsta = events.SpawnFrostEnemyForTest(143, base)
	assert_object(gangsta).is_not_null()
	if gangsta != null:
		gangsta.set_physics_process(false)
		gangsta.AdvanceForTest(2.2)
		assert_int(int(gangsta.AttackCount)).override_failure_message(
			"Snowman Gangsta should fire after 120 ticks").is_greater_equal(1)
		assert_str(str(gangsta.LastProjectileSprite)).is_equal("Projectile_109")
		var projectiles: Array = get_tree().get_nodes_in_group("frost_projectile")
		assert_int(projectiles.size()).is_greater_equal(1)
		if projectiles.size() > 0:
			var snowball = projectiles[0]
			assert_str(str(snowball.SpriteName)).is_equal("Projectile_109")
			assert_int(int(snowball.Damage)).is_equal(25)
			assert_float(float(snowball.Velocity.y)).is_equal_approx(0.0, 0.001)
			assert_float(float(snowball.Velocity.length())).is_equal_approx(12.0 * 0.03125 * 60.0, 0.15)
			assert_float(float(snowball.LifeSeconds)).is_equal_approx(5.0, 0.01)
		gangsta.queue_free()
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])

	# NPC 145 Snow Balla: pause windup fires aimed Projectile 109 at ai[2] == 8 (damage 35, speed 10).
	var balla = events.SpawnFrostEnemyForTest(145, base)
	assert_object(balla).is_not_null()
	if balla != null:
		balla.set_physics_process(false)
		balla.SetAiStateForTest(0, 3, 0)
		balla.AdvanceForTest(0.25)
		assert_int(int(balla.Ai1)).is_equal(3)
		assert_int(int(balla.AttackCount)).override_failure_message(
			"Snow Balla should fire at ai[2] == 8 during pause").is_greater_equal(1)
		var projectiles: Array = get_tree().get_nodes_in_group("frost_projectile")
		assert_int(projectiles.size()).is_greater_equal(1)
		if projectiles.size() > 0:
			var snowball = projectiles[0]
			assert_str(str(snowball.SpriteName)).is_equal("Projectile_109")
			assert_int(int(snowball.Damage)).is_equal(35)
			assert_float(float(snowball.Velocity.length())).is_equal_approx(10.0 * 0.03125 * 60.0, 0.15)
			var to_target: Vector3 = (player.global_position + Vector3.UP * 0.9) - snowball.global_position
			assert_bool(snowball.Velocity.normalized().dot(to_target.normalized()) > 0.9).override_failure_message(
				"Snow Balla snowball should be aimed at the player").is_true()
		# ai[2] reaches 16 -> pause resets.
		balla.AdvanceForTest(0.2)
		assert_bool(bool(balla.IsInPauseState)).override_failure_message(
			"Snow Balla pause should end after 16 ticks").is_false()
		balla.queue_free()
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])

	# NPC 144 Mister Stabby: post-hop pause lasts 200 ticks, then resumes hopping.
	var stabby = events.SpawnFrostEnemyForTest(144, base)
	assert_object(stabby).is_not_null()
	if stabby != null:
		stabby.set_physics_process(false)
		stabby.SetAiStateForTest(0, 3, 0)
		stabby.AdvanceForTest(0.5)
		assert_bool(bool(stabby.IsInPauseState)).override_failure_message(
			"Mister Stabby should remain paused during the skid").is_true()
		assert_int(int(stabby.Ai2)).is_greater_equal(1)
		stabby.AdvanceForTest(3.1)
		assert_bool(bool(stabby.IsInPauseState)).override_failure_message(
			"Mister Stabby pause should end after 200 ticks").is_false()
		stabby.queue_free()
	await _clear_groups(["frost_enemy", "frost_projectile", "boss_projectile"])

	# Hit/death audio and snow dust, Bestiary credit and vanilla coin drops 20-55.
	for npc_id in [143, 144, 145]:
		var enemy = events.SpawnFrostEnemyForTest(npc_id, base + Vector3(npc_id - 144, 0, 0))
		assert_object(enemy).is_not_null()
		if enemy == null:
			continue
		enemy.set_physics_process(false)
		enemy.Health.Kill()
		var death_sound_count := int(enemy.DeathSoundCount)
		var dust_count := int(enemy.DustBurstsSpawned)
		await get_tree().process_frame
		assert_int(death_sound_count).override_failure_message(
			"Frost enemy death sound missing for %d" % npc_id).is_greater_equal(1)
		assert_int(dust_count).override_failure_message(
			"Frost enemy death dust missing for %d" % npc_id).is_greater_equal(1)
	var copper: int = _count_dropped("CopperCoin")
	assert_int(copper).override_failure_message(
		"Frost Legion enemies should drop 20-55 copper coins each (got %d)" % copper).is_greater_equal(60)
	assert_int(copper).is_less_equal(165)
	assert_bool(ResourceLoader.exists("res://resources/sounds/NPC_Hit_11.wav")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/sounds/NPC_Killed_15.wav")).is_true()
	await _clear_combat()

	# Difficulty scaling: Expert doubles health/damage and hostile projectile damage.
	world.SetWorldDifficulty("Expert")
	var expert = events.SpawnFrostEnemyForTest(143, base)
	assert_object(expert).is_not_null()
	if expert != null:
		expert.set_physics_process(false)
		assert_int(int(expert.Health.MaxHealth)).is_equal(400)
		assert_int(int(expert.ContactDamage)).is_equal(100)
		assert_int(int(expert.Shot25Damage)).is_equal(50)
		expert.ForceAttackNowForTest()
		var projectiles: Array = get_tree().get_nodes_in_group("frost_projectile")
		assert_int(projectiles.size()).is_equal(1)
		if projectiles.size() > 0:
			assert_int(int(projectiles[0].Damage)).is_equal(50)
		expert.queue_free()
	world.SetWorldDifficulty("Classic")
	await _clear_combat()
	await Helper.dispose_world(self, world)

func test_frost_save_network_snapshot_and_downedfrost_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = holder[2]
	var events = world.WorldEvents

	assert_bool(bool(events.CaptureFrostSaveIsNullForTest())).override_failure_message(
		"Inactive Frost Legion should capture null save data").is_true()
	events.StartFrostLegion()
	for _i in range(30):
		events.NotifyFrostEnemyKilled(143)
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(90)
	assert_int(int(events.InvasionProgress)).is_equal(25)
	assert_bool(bool(events.FrostSaveRoundTripForTest())).override_failure_message(
		"FrostSaveRoundTripForTest should restore the active invasion").is_true()
	assert_bool(bool(events.FrostLegionActive)).is_true()
	assert_str(str(events.ActiveInvasion)).is_equal("FrostLegion")
	assert_int(int(events.FrostLegionInvasionSizeStart)).is_equal(120)
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(90)
	assert_int(int(events.InvasionProgress)).is_equal(25)

	# Cancel marks invasion lost without awarding victory.
	events.CancelInvasion()
	assert_bool(bool(events.FrostLegionActive)).is_false()
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(0)
	assert_bool(bool(events.LastInvasionLost)).is_true()
	assert_bool(bool(events.CaptureFrostSaveIsNullForTest())).is_true()

	# Host snapshot carries ActiveInvasion + percent; client syncs HUD/icon/progress.
	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "FrostLegion", 40, "", 0, 0, 0)
	assert_str(str(events.ActiveInvasion)).is_equal("FrostLegion")
	assert_int(int(events.InvasionProgress)).is_equal(40)
	assert_int(int(events.FrostLegionInvasionSizeStart)).is_equal(120)
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(72)
	for _i in range(14):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Legacy.LegacyInterface.87")))
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_7.png")).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("40%")).override_failure_message(
		"Frost Legion snapshot HUD should show Cleared 40%%, got '%s'" % str(ui.InvasionProgressWaveText)).is_true()
	assert_bool(absf(float(ui.InvasionProgressFraction) - 0.40) < 0.02).is_true()
	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "", 0, "", 0, 0, 0)
	assert_str(str(events.ActiveInvasion)).is_empty()
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(0)
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).is_false()

	# World flag and mid-event state persist in world_state.json and reload.
	world.MarkFrostLegionDefeated()
	assert_bool(bool(world.IsFrostLegionDefeated())).is_true()
	events.StartFrostLegion()
	for _i in range(20):
		events.NotifyFrostEnemyKilled(144)
	assert_int(int(events.FrostLegionInvasionSize)).is_equal(100)
	assert_int(int(events.InvasionProgress)).is_equal(16)
	world.WorldName = "Test"
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("\"DownedFrost\":true")).override_failure_message(
		"world_state.json missing DownedFrost flag").is_true()
	assert_bool(state_text.contains("\"FrostLegion\":")).override_failure_message(
		"world_state.json missing FrostLegion save block").is_true()
	await Helper.dispose_world(self, world)

	# Reload the same world in a fresh Main: flags and mid-event state restore.
	var reload: Array = await _spawn_world(true, 0)
	var world2: Node = reload[0]
	var events2 = world2.WorldEvents
	assert_str(str(events2.ActiveInvasion)).is_equal("FrostLegion")
	assert_bool(bool(events2.FrostLegionActive)).is_true()
	assert_int(int(events2.FrostLegionInvasionSizeStart)).is_equal(120)
	assert_int(int(events2.FrostLegionInvasionSize)).is_equal(100)
	assert_int(int(events2.InvasionProgress)).is_equal(16)
	assert_bool(bool(world2.IsFrostLegionDefeated())).is_true()
	await _clear_combat()
	await Helper.dispose_world(self, world2)

func test_santaclaus_arrival_conditions_and_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Fresh world: no Santa Claus before Frost Legion is defeated.
	assert_object(_find_santa()).override_failure_message(
		"Santa Claus must not spawn at world start").is_null()
	world.XMasSeasonOverrideForTest = 1
	assert_object(world.TrySpawnSantaClausIfEligible()).override_failure_message(
		"Santa must not arrive before Frost Legion defeat").is_null()
	assert_object(_find_santa()).is_null()

	# Defeated Frost Legion outside Christmas season: still no Santa.
	world.XMasSeasonOverrideForTest = 0
	world.MarkFrostLegionDefeated()
	assert_object(world.TrySpawnSantaClausIfEligible()).override_failure_message(
		"Santa must not arrive outside Christmas season").is_null()
	assert_object(_find_santa()).is_null()

	# DownedFrost + xMas -> Santa Claus arrives exactly once with vanilla sprite.
	world.XMasSeasonOverrideForTest = 1
	var santa = world.TrySpawnSantaClausIfEligible()
	assert_object(santa).override_failure_message(
		"Santa Claus should arrive after Frost Legion defeat during Christmas").is_not_null()
	if santa == null:
		await Helper.dispose_world(self, world)
		return
	if santa.has_node("Ai"):
		santa.get_node("Ai").set_physics_process(false)
	santa.set_physics_process(false)
	assert_str(str(santa.TypeId)).is_equal("SantaClaus")
	assert_bool(santa.is_in_group("npc")).is_true()
	var sprite = santa.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).is_equal("NPC_142")
	assert_int(int(sprite.TotalFrames)).is_equal(25)
	assert_int(_count_santa_group()).is_equal(1)
	var again = world.TrySpawnSantaClausIfEligible()
	assert_object(again).is_not_null()
	assert_int(again.get_instance_id()).is_equal(santa.get_instance_id())
	await get_tree().process_frame
	assert_int(_count_santa_group()).is_equal(1)

	# Leaving Christmas season removes Santa; next season he can arrive again.
	world.XMasSeasonOverrideForTest = 0
	world.TrySpawnSantaClausIfEligible()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_object(_find_santa()).override_failure_message(
		"Santa Claus should leave outside the Christmas season").is_null()
	world.XMasSeasonOverrideForTest = 1
	var santa2 = world.TrySpawnSantaClausIfEligible()
	assert_object(santa2).is_not_null()
	if santa2 != null:
		if santa2.has_node("Ai"):
			santa2.get_node("Ai").set_physics_process(false)
		santa2.set_physics_process(false)
		var home := player.global_position + Vector3(-4.0, 0.0, -5.0)
		santa2.HasMovedIn = true
		santa2.HomePosition = home
		world.WorldName = "Test"
		world.SaveAllState()
		await get_tree().process_frame
		var state_text := FileAccess.get_file_as_string(
			ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"))
		assert_bool(state_text.contains("\"DownedFrost\":true")).is_true()
		assert_bool(state_text.contains("\"NpcId\":\"SantaClaus\"")).override_failure_message(
			"world_state.json should persist Santa Claus NPC state").is_true()
		await Helper.dispose_world(self, world)
		# Reload in a fresh Main during Christmas: Santa respawns with saved home/housing.
		var reload: Array = await _spawn_world(true, 1)
		var world2: Node = reload[0]
		assert_bool(bool(world2.IsFrostLegionDefeated())).is_true()
		var reloaded = _find_santa()
		assert_object(reloaded).override_failure_message(
			"Santa should respawn after reload when DownedFrost and xMas are restored").is_not_null()
		if reloaded != null:
			assert_bool(bool(reloaded.HasMovedIn)).override_failure_message(
				"Santa Claus moved-in flag should restore").is_true()
			assert_float(float(reloaded.HomePosition.distance_to(home))).is_less_equal(0.01)
		await Helper.dispose_world(self, world2)
		return
	await Helper.dispose_world(self, world)

func _count_santa_group() -> int:
	var count := 0
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == "SantaClaus":
			count += 1
	return count
