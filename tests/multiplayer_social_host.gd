extends SceneTree

# Host half of the two-process multiplayer social/HUD/progress regression.
const DEFAULT_PORT := 17951
const HOST_SEED := 2111255746

var port := DEFAULT_PORT
var world
var player
var net
var settled := false
var start_ms := 0

func _initialize():
	var port_text := OS.get_environment("MP_SOCIAL_PORT").strip_edges()
	if port_text.is_valid_int():
		port = int(port_text)
	start_ms = Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":%d}' % HOST_SEED)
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
	net.LocalDisplayName = "SocialHost"

func _physics_process(_delta):
	if settled or player == null:
		return false
	if player.is_on_floor():
		call_deferred("run_host")
		settled = true
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for host player to settle.")
	return false

func fail(reason: String):
	push_error("SOCIAL_HOST_FAIL: " + reason)
	quit(1)

func _wait_until(pred: Callable, timeout_s: float) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_s * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if bool(pred.call()):
			return true
		await create_timer(0.05).timeout
	return bool(pred.call())

func run_host():
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.Health = 100000
	player.HealthMax = 100000
	var spawn_pos: Vector3 = player.global_position
	player.set_physics_process(false)
	player.global_position = spawn_pos + Vector3(4.0, 0.0, 0.0)

	var ban_path := OS.get_environment("MP_BANLIST")
	net.SetPeerDisplayName(1, "SocialHost")
	net.ConfigureServer("secret", 2, "Welcome to social test!", ban_path, false)
	var err = net.HostServer(port, 2)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_SOCIAL_HOST_READY")

	# Late-join world progress + core town NPC state.
	world.WorldHardmodeFlag = true
	world.MarkBossDefeatedForTest("EyeOfCthulhu")
	world.DownedGoblinsFlag = true
	world.SavedGoblinFlag = true
	var nurse = world.SpawnTownNpcInstanceForTest("Nurse", spawn_pos + Vector3(-3.0, 0.0, 2.0))
	if nurse == null:
		return fail("Failed to spawn host Nurse NPC for progress sync.")
	nurse.HasMovedIn = true

	# Vanilla command integration on the host: /playing and /bossdamage run without permissions.
	world.MainGameUi.ExecuteCommand("/playing")
	world.MainGameUi.ExecuteCommand("/bossdamage")

	var joined := await _wait_until(func(): return net.RemotePlayerCount >= 1 and net.ServerHelloCount >= 1, 60.0)
	if not joined:
		return fail("Client never joined host.")

	var peer_id: int = 0
	while peer_id == 0:
		peer_id = int(net.GetFirstRemotePeerId())
		await create_timer(0.05).timeout
	net.RequestLocalTeamAndPvp(2, true)

	var saw_team := false
	var saw_held := false
	var saw_mount := false
	var saw_hook := false
	var saw_minion := false
	var saw_swing := false
	var saw_projectile := false
	var progress_live_set := false

	var deadline := Time.get_ticks_msec() + 60000
	while Time.get_ticks_msec() < deadline:
		var avatar = net.GetRemoteAvatarForTest(peer_id)
		if int(net.GetPeerTeam(peer_id)) == 2 and bool(net.GetPeerPvP(peer_id)):
			saw_team = true
			if not progress_live_set:
				progress_live_set = true
				world.DownedPiratesFlag = true
				world.MarkBossDefeatedForTest("KingSlime")
		if avatar != null:
			if str(avatar.SyncedHeldItemId) == "WandOfSparking":
				saw_held = true
			if str(avatar.SyncedMountKind) == "Slime" and avatar.MountVisualVisible:
				saw_mount = true
			if bool(avatar.SyncedHookActive):
				saw_hook = true
			if int(avatar.SyncedMinionCount) >= 1:
				saw_minion = true
			if bool(avatar.SyncedSwingActive):
				saw_swing = true
		if int(net.RemoteProjectilesSpawned) > 0 and str(net.LastRemoteProjectileSprite) == "Projectile_954":
			saw_projectile = true
		if saw_team and saw_held and saw_mount and saw_hook and saw_minion and saw_swing and saw_projectile:
			break
		await create_timer(0.05).timeout

	if not saw_team:
		return fail("Client team/PvP change did not reach host.")
	if not saw_held:
		return fail("Client held item sync did not reach host.")
	if not saw_mount:
		return fail("Client mount sync did not reach host.")
	if not saw_hook:
		return fail("Client grapple hook state did not reach host.")
	if not saw_minion:
		return fail("Client minion sync did not reach host.")
	if not saw_swing:
		return fail("Client swing state did not reach host.")
	if not saw_projectile:
		return fail("Client projectile visual did not reach host (count=%d sprite='%s')." % [int(net.RemoteProjectilesSpawned), str(net.LastRemoteProjectileSprite)])

	# Verify host command service legacy command bridge / no login barrier.
	if not _host_chat_contains("SocialHost"):
		return fail("Host /playing output missing host name.")
	print("MP_SOCIAL_HOST_OK")
	await create_timer(4.0).timeout
	net.Disconnect()
	quit(0)

func _host_chat_contains(text: String) -> bool:
	for i in range(world.MainGameUi.ChatHistoryCount):
		if text in str(world.MainGameUi.ChatHistoryText(i)):
			return true
	return false
