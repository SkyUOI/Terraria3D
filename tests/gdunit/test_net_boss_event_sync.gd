class_name TestNetBossEventSync
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NET-BOSS-PROJECTILE-EVENT-SYNC:
# 1. NetworkEntityProxy replicates host boss phase index + packed AI sub-state
#    (phase2/enraged flags), emits phase-change events and shows the phase overlay.
# 2. BossHazardProjectile records hit-player/terrain/lifetime impact metadata that
#    MultiplayerManager replicates as ClientBossProjectileHit + ClientRemoveBossProjectile.
# 3. Host world snapshots replicate event progress (invasion/moon/DD2 wave state,
#    solar eclipse/party flags, Old One's Army total kills) and drive the client HUD.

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
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.WorldEvents, world.get_node("MainGameUI")]

func _capture_impact_on_exit(proj: Node, captured: Array) -> void:
	captured.append([bool(proj.HasImpact), bool(proj.ImpactHitPlayer), proj.ImpactPosition])

func test_network_entity_proxy_boss_phase_and_substate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var proxy = load("res://src/net/NetworkEntityProxy.cs").new()
	proxy.name = "TestBossProxy"
	proxy.NetId = 77
	proxy.TypeId = "KingSlime"
	proxy.IsBoss = true
	world.add_child(proxy)
	await get_tree().process_frame

	proxy.ApplyNetworkState(Vector3(1, 2, 3), 0.5, 1800, 2000, 0, 0, true)
	assert_int(int(proxy.BossPhaseIndex)).is_equal(0)
	assert_int(int(proxy.BossStateCode)).is_equal(0)
	assert_int(int(proxy.BossPhaseChangeEvents)).is_equal(0)
	assert_bool(bool(proxy.BossPhaseVisualActive)).is_false()

	# Phase 1 + AI state (low byte 42) + phase2 flag bit 16.
	proxy.ApplyNetworkState(Vector3(4, 5, 6), 1.0, 900, 2000, 1, (1 << 16) | 42, true)
	await get_tree().process_frame
	assert_int(int(proxy.BossPhaseIndex)).is_equal(1)
	assert_int(int(proxy.BossStateCode)).is_equal((1 << 16) | 42)
	assert_bool(bool(proxy.BossPhase2Flag)).is_true()
	assert_bool(bool(proxy.BossEnragedFlag)).is_false()
	assert_int(int(proxy.BossPhaseChangeEvents)).is_equal(1)
	assert_bool(bool(proxy.BossPhaseVisualActive)).is_true()
	assert_str(str(proxy.BossPhaseLabel)).contains("phase2")
	var sprite = proxy.get_node_or_null("ProxySprite")
	assert_bool(sprite != null).is_true()
	if sprite != null:
		var quad = sprite.get_node_or_null("Hd2dQuad")
		assert_bool(quad != null and quad.material_overlay != null).override_failure_message(
			"Boss proxy phase overlay missing").is_true()

	# Same phase/state (health/position-only snapshot) does not emit another phase event.
	proxy.ApplyNetworkState(Vector3(4, 5.5, 6), 1.1, 850, 2000, 1, (1 << 16) | 42, true)
	assert_int(int(proxy.BossPhaseChangeEvents)).is_equal(1)

	# Enraged bit + phase index 2 emits a new phase event and switches to enraged label.
	proxy.ApplyNetworkState(Vector3(4, 5.5, 6), 1.1, 400, 2000, 2, (1 << 17) | 7, true)
	await get_tree().process_frame
	assert_int(int(proxy.BossPhaseIndex)).is_equal(2)
	assert_bool(bool(proxy.BossEnragedFlag)).is_true()
	assert_int(int(proxy.BossPhaseChangeEvents)).is_equal(2)
	assert_str(str(proxy.BossPhaseLabel)).contains("enraged")

	# Returning to idle phase clears overlay and emits a phase-change event.
	proxy.ApplyNetworkState(Vector3(0, 0, 0), 0.0, 2000, 2000, 0, 0, true)
	await get_tree().process_frame
	assert_int(int(proxy.BossPhaseChangeEvents)).is_equal(3)
	assert_bool(bool(proxy.BossPhaseVisualActive)).is_false()
	if sprite != null:
		var quad = sprite.get_node_or_null("Hd2dQuad")
		assert_bool(quad != null and quad.material_overlay == null).is_true()
	proxy.queue_free()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_boss_projectile_impact_metadata_and_hit_detection() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Spawn a host projectile overlapping the player: next physics tick must record hit-player.
	var proj = load("res://src/items/BossHazardProjectile.cs").new()
	proj.name = "TestHomingHit"
	proj.Velocity = Vector3.ZERO
	proj.Damage = 0
	proj.Radius = 0.35
	proj.LifeSeconds = 5.0
	proj.TargetPlayer = player
	world.add_child(proj)
	proj.global_position = player.global_position + Vector3.UP * 0.7
	var captured := []
	proj.tree_exiting.connect(_capture_impact_on_exit.bind(proj, captured))
	for _i in range(10):
		await get_tree().physics_frame
		if not captured.is_empty():
			break
	assert_bool(not captured.is_empty()).override_failure_message(
		"Projectile overlapping player did not expire/hit").is_true()
	if not captured.is_empty():
		assert_bool(bool(captured[0][0])).is_true()
		assert_bool(bool(captured[0][1])).override_failure_message(
			"Player hit projectile must record ImpactHitPlayer=true").is_true()
		var impact_pos: Vector3 = captured[0][2]
		assert_bool(impact_pos.distance_to(player.global_position) < 2.0).is_true()

	# Lifetime expiry records an environmental impact at the final position.
	var aged = load("res://src/items/BossHazardProjectile.cs").new()
	aged.name = "TestLifetimeImpact"
	aged.Velocity = Vector3.ZERO
	aged.Damage = 0
	aged.Radius = 0.25
	aged.LifeSeconds = 0.08
	aged.TargetPlayer = null
	world.add_child(aged)
	aged.global_position = player.global_position + Vector3(0.0, 4.0, 0.0)
	var aged_captured := []
	aged.tree_exiting.connect(_capture_impact_on_exit.bind(aged, aged_captured))
	await get_tree().create_timer(0.25).timeout
	assert_bool(not aged_captured.is_empty()).override_failure_message(
		"Lifetime-expired projectile did not exit tree").is_true()
	if not aged_captured.is_empty():
		assert_bool(bool(aged_captured[0][0])).is_true()
		assert_bool(bool(aged_captured[0][1])).is_false()
		assert_bool((aged_captured[0][2] as Vector3).distance_to(
			player.global_position + Vector3(0.0, 4.0, 0.0)) < 1.0).is_true()

	# Manual RecordImpact is first-write-wins (host authoritative hit point).
	var manual = load("res://src/items/BossHazardProjectile.cs").new()
	manual.RecordImpact(Vector3(10, 1, -4), true)
	manual.RecordImpact(Vector3(99, 99, 99), false)
	assert_bool(bool(manual.HasImpact)).is_true()
	assert_bool(bool(manual.ImpactHitPlayer)).is_true()
	assert_bool(manual.ImpactPosition.is_equal_approx(Vector3(10, 1, -4))).is_true()
	manual.free()

	await Helper.dispose_world(self, world)

func test_event_progress_and_old_ones_wave_snapshot_hud() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = holder[2]
	var ui: Control = holder[3]

	# Invasion progress bar + solar eclipse / party flags.
	events.ApplyNetworkSnapshot(720.0, true, false, false, false, 0,
		"MartianMadness", 42, "", 0, 0, 0)
	events.ApplyNetworkEventFlags(true, true)
	assert_str(str(events.ActiveInvasion)).is_equal("MartianMadness")
	assert_int(int(events.InvasionProgress)).is_equal(42)
	assert_bool(bool(events.IsSolarEclipse)).is_true()
	assert_bool(bool(events.IsPartyActive)).is_true()
	assert_bool(bool(events.AutoWeatherEnabled)).is_false()
	for _i in range(30):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Invasion progress HUD should be visible after snapshot").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Game.Bestiary_Invasions.Martian")))
	assert_bool(absf(float(ui.InvasionProgressFraction) - 0.42) < 0.04).override_failure_message(
		"Invasion progress bar fraction mismatch: %.3f" % float(ui.InvasionProgressFraction)).is_true()

	# Moon event wave progress bar snapshot.
	events.ApplyNetworkSnapshot(1800.0, true, false, false, false, 0, "", 0,
		"PumpkinMoon", 5, 100, 120)
	events.ApplyNetworkEventFlags(false, false)
	assert_bool(bool(events.PumpkinMoonActive)).is_true()
	assert_int(int(events.MoonEventWave)).is_equal(5)
	assert_int(int(events.MoonEventWaveKills)).is_equal(100)
	assert_int(int(events.MoonEventTotalPoints)).is_equal(120)
	var required: int = int(events.MoonEventWaveRequired)
	assert_int(required).is_greater_equal(100)
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Game.Bestiary_Invasions.PumpkinMoon")))
	assert_bool(str(ui.InvasionProgressWaveText).contains("5")).override_failure_message(
		"Moon wave text should show wave 5: %s" % str(ui.InvasionProgressWaveText)).is_true()
	assert_bool(absf(float(ui.InvasionProgressFraction) - 100.0 / float(required)) < 0.04).is_true()

	# Old One's Army wave snapshot: tier/wave/kills/required/total kills + between-wave timer.
	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "OldOnesArmy", 0,
		"", 0, 0, 0)
	events.ApplyNetworkEventFlags(false, false)
	events.ApplyOldOnesArmyNetworkState(1, 2, 3, 45, 100, true, 9.5, false, PackedByteArray())
	events.ApplyOldOnesArmyTotalKills(125)
	assert_int(int(events.OldOnesArmyTier)).is_equal(2)
	assert_int(int(events.OldOnesArmyWave)).is_equal(3)
	assert_int(int(events.OldOnesArmyWaveKills)).is_equal(45)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(100)
	assert_int(int(events.OldOnesArmyTotalKills)).is_equal(125)
	assert_bool(bool(events.OldOnesArmyBetweenWaves)).is_true()
	assert_bool(absf(float(events.OldOnesArmyWaveDelayLeft) - 9.5) < 0.01).is_true()
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Main.DungeonDefenders2.InvasionProgressTitle")))
	assert_bool(str(ui.InvasionProgressWaveText).contains("3")).override_failure_message(
		"Old One's Army wave text should show wave 3: %s" % str(ui.InvasionProgressWaveText)).is_true()
	assert_bool(absf(float(ui.InvasionProgressFraction) - 0.45) < 0.04).is_true()

	# Leaving the event clears DD2 wave metadata and resets invasion state.
	events.ApplyNetworkSnapshot(600.0, true, false, false, false, 0, "", 0,
		"", 0, 0, 0)
	events.ApplyOldOnesArmyNetworkState(0, 0, 0, 0, 0, false, 0.0, false, PackedByteArray())
	events.ApplyOldOnesArmyTotalKills(0)
	assert_int(int(events.OldOnesArmyWaveKills)).is_equal(0)
	assert_int(int(events.OldOnesArmyRequiredKills)).is_equal(0)
	assert_int(int(events.OldOnesArmyTotalKills)).is_equal(0)
	assert_bool(bool(events.OldOnesArmyBetweenWaves)).is_false()

	await Helper.dispose_world(self, world)
