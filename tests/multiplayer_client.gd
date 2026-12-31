extends SceneTree

# Multiplayer client half of the two-process ENet integration check.

const PORT := 17791
const HOST_SEED := 2111255746
const LOCAL_MISMATCH_SEED := 424242

var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false

func _initialize():
	start_ms = Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":%d}' % LOCAL_MISMATCH_SEED)
	f.close()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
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

func wait_for_settle(p) -> bool:
	var deadline := Time.get_ticks_msec() + 60000
	var frames_on_floor := 0
	while Time.get_ticks_msec() < deadline:
		if not is_instance_valid(p):
			return false
		if p.is_on_floor():
			frames_on_floor += 1
			if frames_on_floor >= 15:
				return true
		else:
			frames_on_floor = 0
		await physics_frame
	return false

func run_client():
	current_scene.get_node("SpawnManager/SpawnTimer").stop()
	if current_scene.VoxelSync == null or str(current_scene.VoxelSync.get_class()) != "VoxelTerrainMultiplayerSynchronizer":
		return fail("VoxelTerrainMultiplayerSynchronizer is not attached to the client terrain.")
	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))

	# The local Test.wld deliberately starts with a mismatched seed. Host world info must
	# reset the local replica and reload/rejoin automatically.
	var old_scene = current_scene
	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		if current_scene != null and current_scene != old_scene and is_instance_valid(current_scene) and current_scene.get_node_or_null("Player") != null:
			break
		await create_timer(0.05).timeout
	if current_scene == null or current_scene == old_scene or not is_instance_valid(current_scene):
		return fail("Client did not reset/reload the mismatched world after host world info.")
	player = current_scene.get_node("Player")
	net = current_scene.Network
	if int(current_scene.WorldSeed) != HOST_SEED:
		return fail("Client world seed after mismatch reset wrong: got %d expected %d" % [int(current_scene.WorldSeed), HOST_SEED])
	current_scene.get_node("SpawnManager/SpawnTimer").stop()

	# Appearance/equipment the host should receive after joining.
	for piece in ["IronHelmet", "IronChainmail", "IronGreaves"]:
		player.GiveItem(piece, 1)
		if not player.EquipSelectedArmor(piece):
			return fail("Client failed to equip appearance test piece %s." % piece)
	if not await wait_for_settle(player):
		return fail("Timed out waiting for player to settle after world reset.")

	# The reloaded scene auto-rejoined through MultiplayerManager's pending join.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not (net.IsHandshakeComplete and net.RemotePlayerCount >= 1 and net.WorldInfoSynced):
		await create_timer(0.1).timeout
	if not net.IsHandshakeComplete or net.RemotePlayerCount < 1:
		return fail("Client never reconnected/helloed after world reset (handshake=%s remotes=%d)." % [str(net.IsHandshakeComplete), net.RemotePlayerCount])
	if not net.WorldInfoSynced:
		return fail("Client world info was not re-validated after reset.")
	await run_client_checks()

func run_client_checks():
	var spawn_pos := player.global_position
	var base := Vector3i((spawn_pos / 0.5).floor())
	var pos_a := base + Vector3i(3, 2, 2)
	var pos_b := base + Vector3i(4, 2, 2)

	# Late-join world state/bootstrap: clock, frozen flag, rain, existing enemy + drops.
	var deadline := Time.get_ticks_msec() + 60000
	var late_join_ok := false
	while Time.get_ticks_msec() < deadline:
		var mins: float = current_scene.DayCycleNode.Minutes
		if abs(mins - 612.0) <= 25.0 and current_scene.DayCycleNode.TimeFrozen and \
			current_scene.WorldEvents.IsRaining and current_scene.DayCycleNode.RainActive and \
			not current_scene.WorldEvents.AutoWeatherEnabled and \
			net.FindProxyByType("GoblinPeon") != 0 and net.FindDropByItem("CopperCoin") != 0:
			late_join_ok = true
			break
		await create_timer(0.1).timeout
	if not late_join_ok:
		return fail("Late-join bootstrap missing state (minutes=%.1f frozen=%s rain=%s cycleRain=%s autoWeather=%s goblin=%d coinDrop=%d)." % [
			current_scene.DayCycleNode.Minutes, str(current_scene.DayCycleNode.TimeFrozen),
			str(current_scene.WorldEvents.IsRaining), str(current_scene.DayCycleNode.RainActive),
			str(current_scene.WorldEvents.AutoWeatherEnabled),
			net.FindProxyByType("GoblinPeon"), net.FindDropByItem("CopperCoin")])

	# Host-authoritative chest mutex lock RPC handshake.
	var lock_chests := get_nodes_in_group("placed_chest")
	if lock_chests.is_empty():
		return fail("Client missing starter chest for chest lock check.")
	var lock_key: String = net.ChestKeyFor(lock_chests[0])
	net.RequestChestLockRemote(lock_key)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.ChestLockDeniedCount < 1:
		await create_timer(0.05).timeout
	if net.ChestLockDeniedCount < 1:
		return fail("Client never received a chest lock denial from the host.")
	await create_timer(0.4).timeout
	net.RequestChestLockRemote(lock_key)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.ChestLockGrantedCount < 1:
		await create_timer(0.05).timeout
	if net.ChestLockGrantedCount < 1:
		return fail("Client never received a chest lock grant from the host.")
	net.ReleaseChestLockKey(lock_key)
	await create_timer(0.2).timeout

	# Far pickup request must be rejected by the host (anti-cheat/anti-dupe range check).
	var coin_drop_id: int = net.FindDropByItem("CopperCoin")
	var coin_drop_amount: int = net.GetDropAmount(coin_drop_id)
	var coins_before: int = player.TotalCopperCoins
	net.RequestDropPickup(coin_drop_id)
	await create_timer(0.5).timeout
	if not net.HasDropProxy(coin_drop_id):
		return fail("Host removed a drop for an out-of-range client pickup request.")
	if player.TotalCopperCoins != coins_before:
		return fail("Out-of-range pickup still granted coins to the client.")

	await create_timer(0.3).timeout

	# Move client so the host can observe transform sync.
	player.global_position = spawn_pos + Vector3(-3.0, 0, 0)

	# Wait for host's block, then place our own block for host verification.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and current_scene.GetVoxelModel(pos_a) == 0:
		await create_timer(0.1).timeout
	if current_scene.GetVoxelModel(pos_a) == 0:
		return fail("Client never received host voxel edit at %s." % str(pos_a))
	var host_model: int = current_scene.GetVoxelModel(pos_a)

	player.GiveItem("StoneBlock", 1)
	player.SelectItemById("StoneBlock")
	if not player.PlaceSelectedBlockAt(pos_b):
		return fail("Client failed to place StoneBlock at %s." % str(pos_b))
	if current_scene.GetVoxelModel(pos_b) != host_model:
		return fail("Client block placement did not write expected model id.")

	var wanted := spawn_pos + Vector3(2.5, 0, 0)
	var host_avatar_ok := false
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and not host_avatar_ok:
		if net.HasRemotePlayer(1):
			var p: Vector3 = net.GetRemotePosition(1)
			if Vector2(p.x - wanted.x, p.z - wanted.z).length() < 1.5:
				host_avatar_ok = true
				break
		await create_timer(0.1).timeout
	if not host_avatar_ok:
		return fail("Client remote host avatar did not track the host's position (wanted %s)." % str(wanted))

	# Host late-join appearance/equipment payload renders the same HD-2D paper-doll layers.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		var host_payload: String = str(net.GetRemoteAppearancePayload(1))
		if host_payload.contains("GoldHelmet") and net.RemoteAvatarUsesHd2d(1):
			break
		await create_timer(0.1).timeout
	var host_payload_final: String = str(net.GetRemoteAppearancePayload(1))
	if not host_payload_final.contains("GoldHelmet") or not net.RemoteAvatarUsesHd2d(1):
		return fail("Host equipment/appearance did not sync to client (payload=%s hd2d=%s)." % [host_payload_final, str(net.RemoteAvatarUsesHd2d(1))])

	# Host-authoritative moon event snapshots: night Frost Moon wave 14 -> Pumpkin Moon.
	deadline = Time.get_ticks_msec() + 60000
	var frost_snapshot_ok := false
	while Time.get_ticks_msec() < deadline:
		var ev = current_scene.WorldEvents
		if bool(ev.FrostMoonActive) and str(ev.ActiveMoonEvent) == "FrostMoon" and \
				int(ev.MoonEventWave) == 14 and int(ev.MoonEventWaveRequired) == 675 and \
				int(ev.MoonEventWaveKills) == 500 and int(ev.MoonEventTotalPoints) == 500 and \
				current_scene.DayCycleNode.IsNight and not bool(ev.AutoWeatherEnabled):
			frost_snapshot_ok = true
			break
		await create_timer(0.1).timeout
	if not frost_snapshot_ok:
		return fail("Client did not receive Frost Moon snapshot (active=%s wave=%d kills=%d total=%d req=%d night=%s)." % [
			str(current_scene.WorldEvents.ActiveMoonEvent), int(current_scene.WorldEvents.MoonEventWave),
			int(current_scene.WorldEvents.MoonEventWaveKills), int(current_scene.WorldEvents.MoonEventTotalPoints),
			int(current_scene.WorldEvents.MoonEventWaveRequired), str(current_scene.DayCycleNode.IsNight)])
	for _i in range(18):
		await process_frame
	var moon_ui = current_scene.get_node("MainGameUI")
	var frost_title := str(TranslationServer.translate("Game.Bestiary_Invasions.FrostMoon"))
	if not bool(moon_ui.InvasionProgressHudVisible) or str(moon_ui.InvasionProgressTitleText) != frost_title or \
			not str(moon_ui.InvasionProgressWaveText).contains("14"):
		return fail("Client Frost Moon HUD mismatch (visible=%s title='%s' wave='%s')." % [
			str(moon_ui.InvasionProgressHudVisible), str(moon_ui.InvasionProgressTitleText),
			str(moon_ui.InvasionProgressWaveText)])
	deadline = Time.get_ticks_msec() + 60000
	var pumpkin_snapshot_ok := false
	while Time.get_ticks_msec() < deadline:
		var ev2 = current_scene.WorldEvents
		if bool(ev2.PumpkinMoonActive) and str(ev2.ActiveMoonEvent) == "PumpkinMoon" and \
				int(ev2.MoonEventWave) == 10 and int(ev2.MoonEventWaveRequired) == 300 and \
				int(ev2.MoonEventWaveKills) == 120 and int(ev2.MoonEventTotalPoints) == 120:
			pumpkin_snapshot_ok = true
			break
		await create_timer(0.1).timeout
	if not pumpkin_snapshot_ok:
		return fail("Client did not receive updated Pumpkin Moon snapshot (active=%s wave=%d kills=%d total=%d)." % [
			str(current_scene.WorldEvents.ActiveMoonEvent), int(current_scene.WorldEvents.MoonEventWave),
			int(current_scene.WorldEvents.MoonEventWaveKills), int(current_scene.WorldEvents.MoonEventTotalPoints)])

	# Live host clock/weather snapshot update after join (also clears the moon event).
	deadline = Time.get_ticks_msec() + 60000
	var live_world_ok := false
	while Time.get_ticks_msec() < deadline:
		if abs(current_scene.DayCycleNode.Minutes - 900.0) <= 25.0 and not current_scene.WorldEvents.IsRaining and not current_scene.DayCycleNode.RainActive and not bool(current_scene.WorldEvents.MoonEventActive):
			live_world_ok = true
			break
		await create_timer(0.1).timeout
	if not live_world_ok:
		return fail("Live host clock/weather update did not arrive (minutes=%.1f raining=%s cycleRain=%s moon=%s)." % [
			current_scene.DayCycleNode.Minutes, str(current_scene.WorldEvents.IsRaining), str(current_scene.DayCycleNode.RainActive), str(current_scene.WorldEvents.MoonEventActive)])
	var hud_hide_deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < hud_hide_deadline and bool(current_scene.get_node("MainGameUI").InvasionProgressHudVisible):
		await process_frame
	if bool(current_scene.get_node("MainGameUI").InvasionProgressHudVisible):
		return fail("Moon event progress HUD stayed visible after host cleared the event.")

	# Valid pickup after moving next to the drop; duplicate requests must only grant once.
	var drop_pos: Vector3 = net.GetDropPosition(coin_drop_id)
	player.global_position = drop_pos + Vector3(0.0, 0.4, 0.0)
	await create_timer(0.6).timeout
	net.RequestDropPickup(coin_drop_id)
	net.RequestDropPickup(coin_drop_id)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.HasDropProxy(coin_drop_id):
		await create_timer(0.05).timeout
	if net.HasDropProxy(coin_drop_id):
		return fail("Drop proxy was not removed after a valid host-authoritative pickup.")
	var expected_coins: int = coins_before + coin_drop_amount
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and player.TotalCopperCoins != expected_coins:
		await create_timer(0.05).timeout
	if player.TotalCopperCoins != expected_coins:
		return fail("Host-authoritative pickup did not grant the expected coins (got %d, expected %d)." % [player.TotalCopperCoins, expected_coins])
	await create_timer(0.4).timeout
	net.RequestDropPickup(coin_drop_id)
	await create_timer(0.4).timeout
	if player.TotalCopperCoins != expected_coins:
		return fail("Duplicate pickup request granted the same drop twice (got %d, expected %d)." % [player.TotalCopperCoins, expected_coins])

	# Host-authoritative enemy/boss proxies: spawn state, HP, damage round-trip and death removal.
	var enemy_id: int = 0
	var boss_id: int = 0
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and (enemy_id == 0 or boss_id == 0):
		enemy_id = net.FindProxyByType("GoblinPeon")
		boss_id = net.FindProxyByType("KingSlime")
		if enemy_id == 0 or boss_id == 0:
			await create_timer(0.1).timeout
	if enemy_id == 0 or boss_id == 0:
		return fail("Client never received host enemy/boss spawns (enemy=%d boss=%d proxies=%d)." % [enemy_id, boss_id, net.ProxyCount])
	if net.GetProxyMaxHealth(enemy_id) != 60:
		return fail("GoblinPeon proxy max health mismatch: %d." % net.GetProxyMaxHealth(enemy_id))
	if net.GetProxyMaxHealth(boss_id) != 2000:
		return fail("KingSlime proxy max health mismatch: %d." % net.GetProxyMaxHealth(boss_id))
	if net.GetProxyPosition(enemy_id).distance_to(spawn_pos) > 30.0:
		return fail("Enemy proxy spawned at an unexpected position.")

	# Host-authoritative boss hazard projectile mirrors: spawn event, position and removal.
	deadline = Time.get_ticks_msec() + 60000
	var projectile_id: int = 0
	while Time.get_ticks_msec() < deadline:
		projectile_id = net.FirstBossProjectileProxyNetId()
		if projectile_id != 0 and net.BossProjectileSpawnPacketsReceived >= 1:
			break
		await create_timer(0.05).timeout
	if projectile_id == 0 or net.BossProjectileSpawnPacketsReceived < 1:
		return fail("Client never received the host boss hazard projectile (count=%d received=%d)." % [net.BossProjectileProxyCount, net.BossProjectileSpawnPacketsReceived])
	if net.GetBossProjectileProxyPosition(projectile_id).distance_to(spawn_pos) > 40.0:
		return fail("Boss hazard projectile proxy spawned at an unexpected position: %s" % str(net.GetBossProjectileProxyPosition(projectile_id)))

	# Client-side hit routes to host; host applies damage (after defense) and syncs HP back.
	net.RequestEntityDamage(enemy_id, 10, 0, false)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.HasProxy(enemy_id) and net.GetProxyHealth(enemy_id) >= 60:
		await create_timer(0.1).timeout
	if not net.HasProxy(enemy_id) or net.GetProxyHealth(enemy_id) >= 60 or net.GetProxyHealth(enemy_id) <= 0:
		return fail("Host-authoritative damage did not sync reduced HP to client (hp=%d)." % net.GetProxyHealth(enemy_id))

	# Respect the host entity's invincibility frames, then send lethal damage.
	await create_timer(0.8).timeout
	net.RequestEntityDamage(enemy_id, 500, 0, false)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.HasProxy(enemy_id):
		await create_timer(0.1).timeout
	if net.HasProxy(enemy_id):
		return fail("Enemy proxy remained after host-authoritative death.")

	# Kill the boss from the client and wait for host-authoritative death + unique Solidifier loot mirror.
	var drops_before_boss: int = net.DropProxyCount
	net.RequestEntityDamage(boss_id, 9999, 0, false)
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.HasProxy(boss_id):
		await create_timer(0.1).timeout
	if net.HasProxy(boss_id):
		return fail("Boss proxy remained after host-authoritative death.")
	deadline = Time.get_ticks_msec() + 60000
	var boss_gold_id: int = 0
	while Time.get_ticks_msec() < deadline and boss_gold_id == 0:
		boss_gold_id = net.FindDropByItem("Solidifier")
		if boss_gold_id == 0:
			await create_timer(0.1).timeout
	if boss_gold_id == 0:
		return fail("Boss Solidifier loot drop was not synchronized to the client (before=%d now=%d)." % [drops_before_boss, net.DropProxyCount])
	if net.GetDropAmount(boss_gold_id) <= 0:
		return fail("Synchronized boss Solidifier drop has an invalid amount.")
	if net.EntitySnapshotPacketsReceived <= 0:
		return fail("Client never received any batched entity/drop snapshots.")

	# The host removes its projectile after the client observed the mirror.
	deadline = Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline and net.BossProjectileProxyCount > 0:
		await create_timer(0.05).timeout
	if net.BossProjectileProxyCount != 0:
		return fail("Client boss hazard projectile mirror was not removed after host removal (count=%d)." % net.BossProjectileProxyCount)

	print("MP_CLIENT_OK")
	# Let reliable packets (voxel edit) flush before disconnecting.
	await create_timer(2.0).timeout
	if current_scene != null:
		net.Disconnect()
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MP_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
