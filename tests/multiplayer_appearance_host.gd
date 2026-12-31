extends SceneTree

# Multiplayer host half of the ART-PLAYER-ARMOR-VANITY-3D remote appearance sync test.

const PORT := 17825

var world
var player: CharacterBody3D
var net
var frames_on_floor := 0
var start_ms := 0
var finished := false

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute("user://Worlds")
	var f := FileAccess.open("user://Worlds/Test.wld", FileAccess.WRITE)
	f.store_string('{"WorldName":"Test","Seed":2111255746}')
	f.close()
	call_deferred("setup")

func setup() -> void:
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	net = world.Network
	net.LocalDisplayName = "Host"

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_host")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for host player to settle.")
	return false

func equip_armor(item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipSelectedArmor(item_id)

func equip_accessory(item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipAccessory(item_id)

func apply_dye(dye_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(dye_id, 1)
	if not player.SelectItemById(dye_id):
		return false
	player.UseSelectedItem()
	return player.AppliedDyeId == dye_id

func _wait_until(cond: Callable, timeout_sec: float, reason: String) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		if cond.call():
			return true
		await create_timer(0.05).timeout
	return fail(reason)

func _remote_quad_width(avatar: Node) -> int:
	var quad = avatar.get_node_or_null("RemoteModel/PlayerHd2dQuad") as MeshInstance3D
	if quad == null or not (quad.material_override is StandardMaterial3D):
		return 0
	var tex: Texture2D = (quad.material_override as StandardMaterial3D).albedo_texture
	return tex.get_width() if tex != null else 0


func _client_appearance_synced(client_peer: int) -> bool:
	var avatar = current_scene.get_node_or_null("RemotePlayer_%d" % client_peer)
	if avatar == null or not net.RemoteAvatarUsesHd2d(client_peer):
		return false
	var payload := str(net.GetRemoteAppearancePayload(client_peer))
	return payload.contains("CobaltHelmet") and payload.contains("CobaltLeggings") and \
		payload.contains("PlumbersHat") and payload.contains("RainCoat") and \
		payload.contains("AnkhShield") and payload.contains("AngelWings") and \
		payload.contains("RedDye") and str(avatar.AppliedDyeId) == "RedDye" and \
		int(avatar.VisibleWingSlot) == 2 and _remote_quad_width(avatar) == 86

func run_host() -> void:
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	# Host late-join outfit: Gold armor, Obsidian Shield, Star Veil, Angel Wings + Prismatic dye.
	for piece in ["GoldHelmet", "GoldChainmail", "GoldGreaves"]:
		if not equip_armor(piece):
			return fail("Host failed to equip " + piece)
	for accessory in ["ObsidianShield", "StarVeil", "AngelWings"]:
		if not equip_accessory(accessory):
			return fail("Host failed to equip " + accessory)
	if not apply_dye("HallowBossDye"):
		return fail("Host failed to apply HallowBossDye.")
	player.ClearMainInventory()
	player.RefreshAppearance()

	var err = net.HostServer(PORT, 4)
	if err != OK or not net.IsHosting:
		return fail("HostServer failed: %s" % str(err))
	print("MP_APPEARANCE_HOST_READY")

	if not await _wait_until(func(): return net.RemotePlayerCount >= 1, 120.0, "Client never joined host."):
		return
	var client_peer: int = int(net.GetFirstRemotePeerId())
	if not await _wait_until(func(): return _client_appearance_synced(client_peer), 120.0,
			"Client layered appearance/wings/dye never synced to host remote avatar."):
		return
	var remote_avatar = current_scene.get_node("RemotePlayer_%d" % client_peer)
	if _remote_quad_width(remote_avatar) != 86:
		return fail("Host remote avatar wing composite width wrong: %d" % _remote_quad_width(remote_avatar))
	print("MP_APPEARANCE_HOST_OK")
	await create_timer(0.8).timeout
	net.Disconnect()
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_APPEARANCE_HOST_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
