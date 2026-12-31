extends SceneTree

# Two-process client half of NET-BOSS-PROJECTILE-EVENT-SYNC:
# verifies boss phase/sub-state replication on NetworkEntityProxy, boss projectile
# hit/impact/remove packet sync, and event progress + DD2 wave HUD snapshots.

const PORT := 17799

var player: CharacterBody3D
var net
var world
var frames_on_floor := 0
var start_ms := 0
var finished := false

func _initialize():
	start_ms = Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":2111255746}')
	f.close()
	call_deferred("setup")

func setup():
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	net = world.Network

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for player to settle.")
	return false

func run_client():
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	var events = world.WorldEvents
	var ui = world.get_node("MainGameUI")

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.WorldInfoSynced):
		await create_timer(0.05).timeout
	if not net.IsHandshakeComplete or not net.WorldInfoSynced:
		return fail("Client handshake/world info did not complete.")

	# 1. Boss phase replication: TheDestroyer proxy transitions to phase 1 (phase 2)
	#    and the proxy raises its phase-change event + visual overlay.
	var boss_id: int = 0
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		boss_id = int(net.FindProxyByType("TheDestroyer"))
		if boss_id != 0 and int(net.GetProxyBossPhase(boss_id)) == 1 and \
				int(net.GetProxyBossPhaseChangeEvents(boss_id)) >= 1:
			break
		await create_timer(0.05).timeout
	if boss_id == 0:
		return fail("Client never received authoritative TheDestroyer proxy.")
	if int(net.GetProxyBossPhase(boss_id)) != 1:
		return fail("Client boss proxy phase mismatch (got %d expected 1)." % int(net.GetProxyBossPhase(boss_id)))
	if int(net.GetProxyBossPhaseChangeEvents(boss_id)) < 1:
		return fail("Client boss proxy did not emit a phase-change event.")
	if not bool(net.GetProxyBossPhaseVisualActive(boss_id)):
		return fail("Client boss proxy phase visual overlay is not active.")
	var phase_label: String = str(net.GetProxyBossPhaseLabel(boss_id))
	if not phase_label.contains("1"):
		return fail("Client boss proxy phase label invalid: '%s'" % phase_label)
	var proxy_ok := false
	for node in get_nodes_in_group("network_proxy"):
		if is_instance_valid(node) and str(node.TypeId) == "TheDestroyer" and \
				int(node.BossPhaseIndex) == 1 and int(node.BossPhaseChangeEvents) >= 1:
			proxy_ok = true
			break
	if not proxy_ok:
		return fail("Client network_proxy group missing the phase-synced TheDestroyer.")

	# 2. Boss projectile hit/impact/remove sync.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		if int(net.BossProjectileSpawnPacketsReceived) >= 1 and \
				int(net.BossProjectileHitPacketsReceived) >= 1 and \
				int(net.BossProjectileRemovePacketsReceived) >= 1 and \
				int(net.BossProjectileProxyCount) == 0 and \
				bool(net.LastBossProjectileHitPlayer):
			break
		await create_timer(0.05).timeout
	if int(net.BossProjectileSpawnPacketsReceived) < 1:
		return fail("Client did not receive projectile spawn packet.")
	if int(net.BossProjectileHitPacketsReceived) < 1:
		return fail("Client did not receive projectile hit packet.")
	if int(net.BossProjectileRemovePacketsReceived) < 1 or int(net.BossProjectileProxyCount) != 0:
		return fail("Client did not remove boss projectile proxy (remove=%d count=%d)." % [
			int(net.BossProjectileRemovePacketsReceived), int(net.BossProjectileProxyCount)])
	if not bool(net.LastBossProjectileHitPlayer):
		return fail("Client projectile hit packet should report hitPlayer=true.")
	if int(net.LastBossProjectileHitNetId) <= 0:
		return fail("Client projectile hit packet missing netId.")
	var impact_pos: Vector3 = net.LastBossProjectileHitPosition
	if impact_pos.distance_to(player.global_position) > 25.0:
		return fail("Client projectile impact position implausible: %s (player %s)." % [
			str(impact_pos), str(player.global_position)])
	if int(net.BossProjectileImpactVisualCount) < 1:
		return fail("Client did not spawn projectile impact visual.")
	if int(net.GetProxyBossState(boss_id)) < 0:
		return fail("Client boss proxy state code invalid.")

	# 3. Frost Moon progress bar snapshot (wave 6, >=150 points total).
	deadline = Time.get_ticks_msec() + 60000
	var moon_ok := false
	var moon_hud_ok := false
	while Time.get_ticks_msec() < deadline:
		if bool(events.FrostMoonActive) and str(events.ActiveMoonEvent) == "FrostMoon" and \
				int(events.MoonEventWave) == 6 and int(events.MoonEventTotalPoints) >= 150:
			moon_ok = true
			for _i in range(6):
				await process_frame
			var moon_title := str(TranslationServer.translate("Game.Bestiary_Invasions.FrostMoon"))
			if bool(ui.InvasionProgressHudVisible) and str(ui.InvasionProgressTitleText) == moon_title and \
					str(ui.InvasionProgressWaveText).contains("6") and float(ui.InvasionProgressFraction) > 0.01:
				moon_hud_ok = true
				break
		await create_timer(0.05).timeout
	if not moon_ok:
		return fail("Client never received Frost Moon wave 6 snapshot (active=%s wave=%d points=%d)." % [
			str(events.ActiveMoonEvent), int(events.MoonEventWave), int(events.MoonEventTotalPoints)])
	if not moon_hud_ok:
		return fail("Client Frost Moon progress HUD mismatch (visible=%s title='%s' wave='%s' frac=%.3f)." % [
			str(ui.InvasionProgressHudVisible), str(ui.InvasionProgressTitleText),
			str(ui.InvasionProgressWaveText), float(ui.InvasionProgressFraction)])

	# 4. Old One's Army wave snapshot: wave 1 completed -> between-wave wait + total kills.
	deadline = Time.get_ticks_msec() + 60000
	var dd2_ok := false
	var dd2_hud_ok := false
	while Time.get_ticks_msec() < deadline:
		if str(events.ActiveInvasion) == "OldOnesArmy" and int(events.OldOnesArmyTier) == 1 and \
				int(events.OldOnesArmyWave) == 1 and bool(events.OldOnesArmyBetweenWaves) and \
				int(events.OldOnesArmyRequiredKills) == 60 and int(events.OldOnesArmyWaveKills) == 60 and \
				int(events.OldOnesArmyTotalKills) >= 60 and float(events.OldOnesArmyWaveDelayLeft) > 1.0:
			dd2_ok = true
			for _i in range(6):
				await process_frame
			var dd2_title := str(TranslationServer.translate("Main.DungeonDefenders2.InvasionProgressTitle"))
			if bool(ui.InvasionProgressHudVisible) and str(ui.InvasionProgressTitleText) == dd2_title and \
					str(ui.InvasionProgressWaveText).contains("1") and float(ui.InvasionProgressFraction) >= 0.99:
				dd2_hud_ok = true
				break
		await create_timer(0.05).timeout
	if not dd2_ok:
		return fail("Client DD2 wave snapshot mismatch (active=%s tier=%d wave=%d between=%s kills=%d/%d total=%d delay=%.2f)." % [
			str(events.ActiveInvasion), int(events.OldOnesArmyTier), int(events.OldOnesArmyWave),
			str(events.OldOnesArmyBetweenWaves), int(events.OldOnesArmyWaveKills),
			int(events.OldOnesArmyRequiredKills), int(events.OldOnesArmyTotalKills),
			float(events.OldOnesArmyWaveDelayLeft)])
	if not dd2_hud_ok:
		return fail("Client DD2 progress HUD mismatch (visible=%s title='%s' wave='%s' frac=%.3f)." % [
			str(ui.InvasionProgressHudVisible), str(ui.InvasionProgressTitleText),
			str(ui.InvasionProgressWaveText), float(ui.InvasionProgressFraction)])
	if int(net.WorldSnapshotPacketsReceived) < 1 or int(net.EntitySnapshotPacketsReceived) < 1:
		return fail("Client missing snapshots (world=%d entity=%d)." % [
			int(net.WorldSnapshotPacketsReceived), int(net.EntitySnapshotPacketsReceived)])

	print("MP_NET_BOSS_CLIENT_OK boss_phase=%d phase_events=%d proj_hit=%d proj_remove=%d moon_wave=%d dd2_total=%d" % [
		int(net.GetProxyBossPhase(boss_id)), int(net.GetProxyBossPhaseChangeEvents(boss_id)),
		int(net.BossProjectileHitPacketsReceived), int(net.BossProjectileRemovePacketsReceived),
		int(events.MoonEventWave), int(events.OldOnesArmyTotalKills)])
	await create_timer(0.5).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_NET_BOSS_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
