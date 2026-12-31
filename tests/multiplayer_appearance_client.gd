extends SceneTree

# Multiplayer client half of the ART-PLAYER-ARMOR-VANITY-3D remote appearance sync test.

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
	net.LocalDisplayName = "Client"

func _physics_process(_delta):
	if finished or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finished = true
			call_deferred("run_client")
	elif Time.get_ticks_msec() - start_ms > 180000:
		fail("Timed out waiting for client player to settle.")
	return false

func equip_armor(item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipSelectedArmor(item_id)

func equip_vanity_armor(item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return player.EquipVanityArmor(item_id)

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


func _host_appearance_synced() -> bool:
	var avatar = current_scene.get_node_or_null("RemotePlayer_1")
	if avatar == null or not net.RemoteAvatarUsesHd2d(1):
		return false
	var payload := str(net.GetRemoteAppearancePayload(1))
	return payload.contains("GoldHelmet") and payload.contains("AngelWings") and \
		payload.contains("HallowBossDye") and str(avatar.AppliedDyeId) == "HallowBossDye" and \
		int(avatar.VisibleWingSlot) == 2 and _remote_quad_width(avatar) == 86

func run_client() -> void:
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
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)

	var err = net.JoinServer("127.0.0.1", PORT)
	if err != OK:
		return fail("JoinServer failed: %s" % str(err))
	if not await _wait_until(func(): return net.IsHandshakeComplete and net.WorldInfoSynced, 120.0,
			"Client handshake/world info did not complete."):
		return

	# Client appearance: Cobalt armor overridden by Plumber/Rain Coat/Santa cosmetic pieces,
	# Ankh Shield + Angel Wings + Red Dye.
	for piece in ["CobaltHelmet", "CobaltBreastplate", "CobaltLeggings"]:
		if not equip_armor(piece):
			return fail("Client failed to equip " + piece)
	for piece in ["PlumbersHat", "RainCoat", "SantaPants"]:
		if not equip_vanity_armor(piece):
			return fail("Client failed to equip vanity " + piece)
	for accessory in ["AnkhShield", "HermesBoots", "AngelWings"]:
		if not equip_accessory(accessory):
			return fail("Client failed to equip " + accessory)
	if not apply_dye("RedDye"):
		return fail("Client failed to apply RedDye.")
	player.ClearMainInventory()
	player.RefreshAppearance()

	# Host's late-join Gold armor + wings + Prismatic dye must reach the client remote avatar.
	if not await _wait_until(func(): return _host_appearance_synced(), 120.0,
			"Host layered appearance/wings/dye never synced to client remote avatar."):
		return

	print("MP_APPEARANCE_CLIENT_OK")
	await create_timer(1.2).timeout
	net.Disconnect()
	await create_timer(0.3).timeout
	current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String) -> bool:
	push_error("MP_APPEARANCE_CLIENT_FAIL: " + reason)
	if net != null:
		net.Disconnect()
	quit(1)
	return false
