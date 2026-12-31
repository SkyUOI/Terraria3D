extends SceneTree

# Client half of the two-process multiplayer social/HUD/progress regression.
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
	net.LocalDisplayName = "SocialClient"

func _physics_process(_delta):
	if settled or player == null:
		return false
	if player.is_on_floor():
		call_deferred("run_client")
		settled = true
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for client player to settle.")
	return false

func fail(reason: String):
	push_error("SOCIAL_CLIENT_FAIL: " + reason)
	quit(1)

func _wait_until(pred: Callable, timeout_s: float) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_s * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if bool(pred.call()):
			return true
		await create_timer(0.05).timeout
	return bool(pred.call())

func run_client():
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.Health = 100000
	player.HealthMax = 100000
	var err = net.JoinServerWithPassword("127.0.0.1", port, "secret")
	if err != OK:
		return fail("JoinServerWithPassword failed: %s" % str(err))

	var ready := await _wait_until(func(): return net.IsHandshakeComplete and net.RemotePlayerCount >= 1 and net.WorldInfoSynced and net.WorldProgressSynced, 60.0)
	if not ready:
		return fail("Client never synced world info/progress (handshake=%s world=%s progress=%s)." % [str(net.IsHandshakeComplete), str(net.WorldInfoSynced), str(net.WorldProgressSynced)])

	if not world.WorldHardmodeFlag:
		return fail("Hardmode flag from host did not sync.")
	if not world.HasDefeatedBossForTest("EyeOfCthulhu"):
		return fail("Defeated boss list did not sync.")
	if not world.DownedGoblinsFlag or not world.SavedGoblinFlag:
		return fail("Invasion/NPC unlock flags did not sync.")
	if not world.HasTownNpcWithMovedInForTest("Nurse"):
		return fail("Core town NPC (Nurse MovedIn) did not sync.")

	# Host team/PvP state reaches client.
	var host_state_ok := await _wait_until(func(): return int(net.GetPeerTeam(1)) == 2 and bool(net.GetPeerPvP(1)), 60.0)
	if not host_state_ok:
		return fail("Host team/PvP state did not sync to client.")

	# Client uses the inventory-sidebar DrawPVPIcons widget (5 s cooldown) to switch team + PvP.
	var pvp_widget = world.MainGameUi.PvpTeamIconsForTest
	if pvp_widget == null:
		return fail("PVP/team icons widget missing.")
	if not pvp_widget.TryClick(3):
		return fail("Team icon click failed.")
	if bool(pvp_widget.TryClick(0)):
		return fail("Team/PvP widget did not enforce the 5 second cooldown.")
	await create_timer(0.3).timeout
	if int(player.Team) != 2:
		return fail("Team icon click did not set Green team.")
	pvp_widget.ResetCooldownForTest()
	if not pvp_widget.TryClick(0):
		return fail("PvP toggle click failed after cooldown reset.")
	await create_timer(0.3).timeout
	if int(player.Team) != 2 or not bool(player.PvpEnabled):
		return fail("Local team/PvP state did not apply.")

	# Live progress update pushed after join/team sync.
	var live_ok := await _wait_until(func(): return world.DownedPiratesFlag and world.HasDefeatedBossForTest("KingSlime"), 60.0)
	if not live_ok:
		return fail("Live world progress update did not reach client.")

	# Same-team wormhole map teleport.
	player.ClearMainInventory()
	player.GiveItem("WormholePotion", 1)
	var before_pos: Vector3 = player.global_position
	var teleported: bool = player.TryWormholeTeleportToPeer(1)
	await create_timer(0.5).timeout
	if not teleported:
		return fail("Map wormhole teleport to same-team host failed.")
	if int(player.CountInventoryItem("WormholePotion")) != 0 or int(player.WormholePotionUses) != 1:
		return fail("Wormhole potion was not consumed exactly once.")
	if player.global_position.distance_to(before_pos) < 1.0:
		return fail("Wormhole teleport did not move player to host position.")

	# Held item / swing / projectile / mount / minion.
	player.ClearMainInventory()
	player.GiveItem("WandOfSparking", 1)
	player.SelectHotbarSlot(0)
	for i in range(8):
		player.UseSelectedItem()
		await create_timer(0.08).timeout
	player.GiveItem("SlimySaddle", 1)
	player.SelectHotbarSlot(1)
	player.ToggleMount()
	var imp = player.SpawnPlayerMinion("ImpStaff", 20)
	if imp == null:
		return fail("Client could not spawn a test minion.")
	# Deterministic action payload also verifies grapple chain + swing flags on the host avatar.
	for i in range(20):
		var payload := JSON.stringify({
			"held": "WandOfSparking", "swing": true, "phase": 0.4, "mount": "Slime",
			"hook": true, "ax": 1.5, "ay": 2.0, "az": 1.5, "minions": ["Imp"],
		})
		net.rpc_id(1, "ServerSubmitPlayerAction", payload)
		await create_timer(0.08).timeout

	await create_timer(2.0).timeout
	print("MP_SOCIAL_CLIENT_OK")
	net.Disconnect()
	quit(0)
