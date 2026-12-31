extends SceneTree

# NPC-02 regression: expanded town NPCs (sprites, portraits, shops, goods),
# vanilla-based NPC happiness pricing, Pylon placement/network validation and
# host-authoritative chest mutex lock.

var scene: Node
var player: CharacterBody3D
var ui: Control
var failed := false
var frames_on_floor := 0
var finishing := false
var start_ms := 0

const NEW_NPCS := {
	"ArmsDealer": {"sprite": "NPC_19", "frames": 25, "item0": "MusketBall"},
	"Dryad": {"sprite": "NPC_20", "frames": 21, "item0": "PurificationPowder"},
	"Demolitionist": {"sprite": "NPC_38", "frames": 25, "item0": "Grenade"},
	"DyeTrader": {"sprite": "NPC_207", "frames": 25, "item0": "DyeVat"},
}

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func check(ok: bool, message: String) -> void:
	if not ok:
		failed = true
		push_error("NPC_TOWN_FAIL: " + message)

func fail(reason: String) -> void:
	push_error("NPC_TOWN_FAIL: " + reason)
	quit(1)

func find_npc(type_id: String) -> CharacterBody3D:
	for npc in get_nodes_in_group("npc"):
		if npc.TypeId == type_id:
			return npc
	return null

func freeze_all_npcs() -> void:
	for npc in get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO

func park_all_npcs_far() -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_nodes_in_group("npc"):
		npc.global_position = far
		npc.HomePosition = far
		npc.HasMovedIn = false

func close_everything() -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await process_frame

func talk_to(type_id: String) -> CharacterBody3D:
	var npc := find_npc(type_id)
	if npc == null:
		check(false, "Missing NPC " + type_id)
		return null
	for other in get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	var center := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		check(false, "Could not talk to " + type_id)
		return null
	return npc

func emit_named(node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await process_frame
	await process_frame
	return true

func open_shop_for(type_id: String) -> bool:
	await close_everything()
	var npc := await talk_to(type_id)
	if npc == null:
		return false
	if not await emit_named("Shop"):
		check(false, type_id + " has no visible Shop action")
		return false
	if not ui.ShopOpen or not ui.PlayerInventoryOpen:
		check(false, type_id + " shop did not open with inventory")
		return false
	if ui.CurrentShopNpcId != type_id:
		check(false, type_id + " shop NPC id mismatch: " + ui.CurrentShopNpcId)
		return false
	return true

func find_air_offset(base: Vector3i, offset: Vector3i, sky := 30) -> Vector3i:
	for dy in range(0, sky):
		var cell := base + offset + Vector3i(0, dy, 0)
		if scene.GetVoxelModel(cell) == 0:
			return cell
	return base + offset + Vector3i(0, 8, 0)

func run_checks() -> void:
	scene.get_node("SpawnManager/SpawnTimer").stop()
	freeze_all_npcs()

	# 1. All eight town NPCs exist with their vanilla sprites / portraits / names.
	# Vanilla starter NPCs are only Guide (+ Dungeon Old Man); spawn the remaining
	# roster explicitly for this isolated dialogue/shop/happiness regression.
	var expected_ids := ["Guide", "Merchant", "Nurse", "GoblinTinkerer", "ArmsDealer", "Dryad", "Demolitionist", "DyeTrader"]
	var spawn_offset := 0
	for type_id in expected_ids:
		if find_npc(type_id) != null:
			continue
		scene.SpawnTownNpcInstanceForTest(type_id,
			player.global_position + Vector3(2.0 + 0.8 * spawn_offset, 0.0, -2.0))
		spawn_offset += 1
	freeze_all_npcs()
	for type_id in expected_ids:
		var npc := find_npc(type_id)
		check(npc != null, "Missing town NPC " + type_id)
		if npc != null:
			check(npc.GivenName != null and npc.GivenName != "" and npc.GivenName != type_id, "Missing given name for " + type_id)
	for type_id in NEW_NPCS:
		var npc := find_npc(type_id)
		if npc == null:
			continue
		var sprite = npc.get_node("Hd2dSprite")
		check(sprite.SpriteName == NEW_NPCS[type_id]["sprite"], "%s uses wrong sprite %s" % [type_id, sprite.SpriteName])
		check(sprite.TotalFrames == NEW_NPCS[type_id]["frames"], "%s uses wrong frame count %d" % [type_id, sprite.TotalFrames])

	park_all_npcs_far()
	# Give enough seed money for all shop purchases (2 platinum = 2,000,000 copper).
	player.GiveItem("PlatinumCoin", 2)
	var purse_start: int = player.TotalCopperCoins
	check(purse_start >= 2000000, "Test purse setup failed")

	# 2. Talk to every new NPC, verify portrait/dialog and buy from their shop.
	for type_id in NEW_NPCS:
		await close_everything()
		var npc := await talk_to(type_id)
		if npc == null:
			continue
		check(ui.IsTalking, "Not talking to " + type_id)
		check(ui.find_child("NpcChat", true, false).visible, type_id + " dialog not visible")
		var speaker = ui.find_child("NpcName", true, false)
		var portrait = ui.find_child("Portrait", true, false)
		check(speaker != null and speaker.text == npc.GivenName, type_id + " speaker label mismatch")
		check(portrait != null and portrait.texture != null, type_id + " portrait missing")
		check(not str(ui.find_child("Speech", true, false).text).is_empty(), type_id + " greeting is empty")
		var mood_btn = ui.find_child("Mood", true, false)
		check(mood_btn != null and mood_btn.visible, type_id + " missing Mood action")
		check(ui.find_child("Shop", true, false) != null and ui.find_child("Shop", true, false).visible, type_id + " missing Shop action")
		if not await emit_named("Shop"):
			continue
		check(ui.ShopOpen, type_id + " shop failed to open")
		check(ui.ShopStockCount > 0, type_id + " has empty shop stock")
		check(ui.ShopItemAt(0) == NEW_NPCS[type_id]["item0"], "%s shop item 0 mismatch: %s" % [type_id, ui.ShopItemAt(0)])
		var price: int = ui.ShopPriceAt(0)
		check(price > 0, type_id + " first shop price missing")
		var item_id: String = NEW_NPCS[type_id]["item0"]
		var before_count: int = player.CountInventoryItem(item_id)
		var coins_before: int = player.TotalCopperCoins
		var slot0 = ui.find_child("ShopSlot_0", true, false)
		# Shift-click buys straight into the inventory.
		var pos: Vector2 = slot0.get_global_rect().get_center()
		var motion := InputEventMouseMotion.new()
		motion.position = pos
		motion.global_position = pos
		root.push_input(motion, true)
		await process_frame
		for down in [true, false]:
			var ev := InputEventMouseButton.new()
			ev.position = pos
			ev.global_position = pos
			ev.button_index = MOUSE_BUTTON_LEFT
			ev.pressed = down
			ev.shift_pressed = true
			root.push_input(ev, true)
			await process_frame
		await process_frame
		check(player.CountInventoryItem(item_id) == before_count + 1, type_id + " purchase did not add " + item_id)
		check(player.TotalCopperCoins == coins_before - price, type_id + " purchase charged wrong price")
		await close_everything()

	# 3. Happiness pricing on Merchant (vanilla Forest Like 0.94, LoveSpace 0.95, NPC relations).
	park_all_npcs_far()
	await close_everything()
	var merchant := find_npc("Merchant")
	merchant.HasMovedIn = false
	if await open_shop_for("Merchant"):
		check(is_equal_approx(ui.CurrentShopPriceMultiplier, 1.5), "Homeless Merchant should charge 150%%, got %s" % str(ui.CurrentShopPriceMultiplier))
		check(ui.find_child("PriceRate", true, false).text == "150%", "PriceRate label should show 150%%")
		check(not ui.CurrentShopHappinessReport.is_empty(), "Happiness report should not be empty")
		check(ui.ShopPriceAt(6) == 75, "Homeless Merchant Torch price should be 75, got %d" % ui.ShopPriceAt(6))
		await close_everything()
	merchant.HomePosition = player.global_position + Vector3(1.7, 0.0, -2.0)
	merchant.HasMovedIn = true
	if await open_shop_for("Merchant"):
		check(abs(ui.CurrentShopPriceMultiplier - 0.89) < 0.001, "Housed Merchant in Forest alone should be 0.89, got %s" % str(ui.CurrentShopPriceMultiplier))
		check(ui.find_child("PriceRate", true, false).text == "89%", "PriceRate label should show 89%%")
		check(ui.ShopPriceAt(6) > 0 and ui.ShopPriceAt(6) < 50, "Housed Merchant Torch should cost less than base")
		await close_everything()
	# Merchant likes the Nurse (vanilla AllPersonalitiesModifier).
	var nurse := find_npc("Nurse")
	nurse.HomePosition = merchant.HomePosition + Vector3(1.5, 0.0, 0.0)
	nurse.global_position = nurse.HomePosition
	nurse.HasMovedIn = true
	if await open_shop_for("Merchant"):
		check(abs(ui.CurrentShopPriceMultiplier - 0.84) < 0.001, "Merchant + Nurse should be 0.84, got %s" % str(ui.CurrentShopPriceMultiplier))
		await close_everything()
	# Four or more neighbors causes crowding (1.05 per extra beyond three, no LoveSpace).
	for extra_id in ["Guide", "Dryad", "Demolitionist"]:
		var extra := find_npc(extra_id)
		extra.HomePosition = merchant.HomePosition + Vector3(1.0, 0.0, 0.5)
		extra.global_position = extra.HomePosition
		extra.HasMovedIn = true
	if await open_shop_for("Merchant"):
		check(abs(ui.CurrentShopPriceMultiplier - 0.93) < 0.001, "Crowded Merchant should be 0.93, got %s" % str(ui.CurrentShopPriceMultiplier))
		await close_everything()

	# 4. Pylon placement, 3D model, duplicate-family limit.
	park_all_npcs_far()
	await close_everything()
	player.set_physics_process(false)
	var base := Vector3i((player.global_position / 0.5).floor())
	var purity_cell := find_air_offset(base, Vector3i(5, 3, -5))
	# Vanilla TileObjectData Style3x4 requires valid floor support under the pylon anchor.
	var support_tool: VoxelTool = scene.Terrain.get_voxel_tool()
	var stone_model: int = scene.GetBlockModel("Stone")
	support_tool.set_voxel(purity_cell + Vector3i.DOWN, stone_model)
	await process_frame
	var before_pylons := get_nodes_in_group("placed_pylon").size()
	player.GiveItem("TeleportationPylonPurity", 1)
	player.SelectItemById("TeleportationPylonPurity")
	check(player.PlaceSelectedBlockAt(purity_cell), "Could not place Forest Pylon")
	check(get_nodes_in_group("placed_pylon").size() == before_pylons + 1, "Forest Pylon not added")
	var purity = null
	for pylon in get_nodes_in_group("placed_pylon"):
		if pylon.PylonType == "Purity":
			purity = pylon
	check(purity != null, "Forest Pylon missing from placed_pylon group")
	if purity != null:
		check(purity.get_node_or_null("PylonModel") != null, "Pylon is missing its 3D model")
		check(purity.get_node_or_null("PylonModel/PylonCrystalPivot") != null, "Pylon crystal missing")
		check(purity.get_node_or_null("PylonFallbackSprite") == null, "Pylon must not use a flat sprite")
	player.GiveItem("TeleportationPylonPurity", 1)
	player.SelectItemById("TeleportationPylonPurity")
	var dup_cell := find_air_offset(base, Vector3i(6, 3, -5))
	check(not player.PlaceSelectedBlockAt(dup_cell), "Second Pylon of the same type must be rejected")

	# Hallow Pylon placed far enough away, with a created Hallow biome patch around it.
	var hallow_cell := find_air_offset(base, Vector3i(120, 30, 0))
	support_tool.set_voxel(hallow_cell + Vector3i.DOWN, stone_model)
	await process_frame
	player.GiveItem("TeleportationPylonHallow", 1)
	player.SelectItemById("TeleportationPylonHallow")
	check(player.PlaceSelectedBlockAt(hallow_cell), "Could not place Hallow Pylon")
	var hallow = null
	for pylon in get_nodes_in_group("placed_pylon"):
		if pylon.PylonType == "Hallow":
			hallow = pylon
	check(hallow != null, "Hallow Pylon missing")
	if purity == null or hallow == null:
		await finish()
		return

	# 5. Pylon validation failures and success.
	var guide := find_npc("Guide")
	var merchant2 := find_npc("Merchant")
	guide.global_position = purity.global_position + Vector3(1.0, 0.0, 0.5)
	guide.HomePosition = guide.global_position
	guide.HasMovedIn = true
	merchant2.global_position = purity.global_position + Vector3(-1.0, 0.0, 0.5)
	merchant2.HomePosition = merchant2.global_position
	merchant2.HasMovedIn = true
	player.global_position = purity.global_position + Vector3(0.0, 1.2, 0.0)
	await physics_frame
	await physics_frame
	# Destination has no residents yet -> NotEnoughNPCs.
	check(not ui.TryTeleportToPylon(hallow), "Teleport to pylon without residents should fail")
	check(ui.LastPylonErrorKey == "Main.Net.CannotTeleportToPylonBecauseNotEnoughNPCs",
		"Expected NotEnoughNPCs, got " + ui.LastPylonErrorKey)
	var arms := find_npc("ArmsDealer")
	var dryad := find_npc("Dryad")
	arms.global_position = hallow.global_position + Vector3(1.0, 0.0, 0.5)
	arms.HomePosition = arms.global_position
	arms.HasMovedIn = true
	dryad.global_position = hallow.global_position + Vector3(-1.0, 0.0, 0.5)
	dryad.HomePosition = dryad.global_position
	dryad.HasMovedIn = true
	# Still Forest around the Hallow pylon -> biome requirement fails.
	check(not ui.TryTeleportToPylon(hallow), "Pylon teleport in wrong biome should fail")
	check(ui.LastPylonErrorKey == "Main.Net.CannotTeleportToPylonBecauseNotMeetingBiomeRequirements",
		"Expected biome error, got " + ui.LastPylonErrorKey)

	# Build a 5x5x5 Pearlstone patch next to the Hallow pylon (125 blocks > 90 threshold).
	var tool: VoxelTool = scene.Terrain.get_voxel_tool()
	var pearl: int = scene.GetBlockModel("Pearlstone")
	check(pearl > 0, "Pearlstone model missing")
	var patch_center := hallow_cell + Vector3i(4, 0, 0)
	for dx in range(-2, 3):
		for dy in range(-2, 3):
			for dz in range(-2, 3):
				tool.set_voxel(patch_center + Vector3i(dx, dy, dz), pearl)
	await process_frame
	await process_frame
	# Open the panel through the nearby pylon and teleport via its entry button.
	ui.OpenPylonPanel(purity)
	await process_frame
	check(ui.PylonMenuOpen, "Pylon panel did not open")
	var entry = ui.find_child("PylonEntry_Hallow", true, false)
	check(entry != null and entry.visible, "Hallow pylon entry not visible")
	check(ui.find_child("PylonClose", true, false) != null, "Pylon close button missing")
	if entry != null:
		entry.emit_signal("pressed")
		await process_frame
		await process_frame
	check(not ui.PylonMenuOpen, "Pylon panel should close after teleport")
	check(ui.LastPylonErrorKey == "", "Unexpected pylon error: " + ui.LastPylonErrorKey)
	check(Vector2(player.global_position.x - hallow.global_position.x, player.global_position.z - hallow.global_position.z).length() < 2.5,
		"Player did not teleport near Hallow Pylon")
	# Current pylon has no residents anymore -> NotEnoughNPCsAtCurrentPylon.
	player.global_position = purity.global_position + Vector3(0.0, 1.2, 0.0)
	guide.HasMovedIn = false
	merchant2.HasMovedIn = false
	await physics_frame
	await physics_frame
	check(not ui.TryTeleportToPylon(hallow), "Teleport from pylon without residents should fail")
	check(ui.LastPylonErrorKey == "Main.Net.CannotTeleportToPylonBecauseNotEnoughNPCsAtCurrentPylon",
		"Expected NotEnoughNPCsAtCurrentPylon, got " + ui.LastPylonErrorKey)
	# Not near a pylon -> NotNearAPylon error.
	player.global_position += Vector3(0.0, 0.0, 80.0)
	check(not ui.TryTeleportToPylon(hallow), "Teleport while far from any pylon should fail")
	check(ui.LastPylonErrorKey == "Main.Net.CannotTeleportToPylonBecausePlayerIsNotNearAPylon",
		"Expected NotNearAPylon, got " + ui.LastPylonErrorKey)
	ui.ClosePylonPanel()

	# 6. Dye and explosive consumable behavior.
	await close_everything()
	player.GiveItem("RedDye", 1)
	player.SelectItemById("RedDye")
	var red_before: int = player.CountInventoryItem("RedDye")
	player.UseSelectedItem()
	check(player.AppliedDyeId == "RedDye", "RedDye did not apply cosmetic dye")
	check(player.CountInventoryItem("RedDye") == red_before - 1, "RedDye was not consumed")
	player.GiveItem("Bomb", 1)
	player.SelectItemById("Bomb")
	var bombs_before: int = player.CountInventoryItem("Bomb")
	player.UseSelectedItem()
	check(player.CountInventoryItem("Bomb") == bombs_before - 1, "Bomb was not consumed on use")

	# 7. Host-authoritative chest mutex lock.
	await close_everything()
	var net = scene.Network
	var port := 17893
	var err: int = net.HostServer(port, 4)
	check(err == OK and net.IsHosting, "HostServer failed for chest lock test")
	# The server only keeps a chest window open while the player is within reach
	# (vanilla chest opening distance); use the nearest generated chest and stand by it.
	var chest = null
	var nearest_dist := INF
	for c in get_nodes_in_group("placed_chest"):
		var d: float = c.global_position.distance_to(player.global_position)
		if d < nearest_dist:
			nearest_dist = d
			chest = c
	check(chest != null, "Starter chest missing for chest lock test")
	if chest != null:
		player.global_position = chest.global_position + Vector3(0.0, 0.0, 1.0)
		await physics_frame
	if chest != null and net.IsHosting:
		ui.OpenChest(chest)
		await process_frame
		var key: String = ui.OpenChestKey
		check(not key.is_empty(), "Chest lock key was not assigned")
		check(net.ChestLockCount == 1 and net.GetChestLockHolder(key) == 1, "Host did not hold chest lock")
		check(not net.TryAcquireHostChestLock(key, 2, "PeerTwo"), "Second peer must not acquire a held chest lock")
		check(net.ChestLockDeniedCount >= 1, "Chest lock denial was not counted")
		check(not net.LastChestLockDeniedHolder.is_empty(), "Denied holder name missing")
		ui.SetPlayerInventoryOpen(false)
		await process_frame
		check(net.ChestLockCount == 0, "Closing chest did not release the lock")
		check(net.TryAcquireHostChestLock(key, 2, "PeerTwo"), "PeerTwo should acquire unlocked chest")
		check(net.GetChestLockHolder(key) == 2 and net.GetChestLockHolderName(key) == "PeerTwo", "PeerTwo lock metadata wrong")
		net.ReleaseHostChestLock(key, 1)
		check(net.GetChestLockHolder(key) == 2, "Non-holder release must not clear PeerTwo lock")
		var feed_before: int = ui.StatusFeedCount
		ui.OpenChest(chest)
		await process_frame
		check(not ui.PlayerInventoryOpen, "Host must not open a chest locked by a client")
		check(ui.StatusFeedCount == feed_before, "Vanilla has no locked-chest chat line")
		check(str(ui.LastChestLockDeniedMessage).contains("PeerTwo") and
			not str(ui.LastChestLockDeniedMessage).begins_with("Main."),
			"Locked-chest UI feedback was not localized with the holder name")
		net.ReleaseHostChestLock(key, 2)
		check(net.ChestLockCount == 0, "PeerTwo release did not clear lock")
		ui.OpenChest(chest)
		await process_frame
		check(ui.PlayerInventoryOpen and net.ChestLockCount == 1, "Host should open chest after release")
		ui.SetPlayerInventoryOpen(false)
		await process_frame
		check(net.ChestLockCount == 0, "Host close did not release lock")
	net.Disconnect()
	await process_frame

	await finish()

func finish() -> void:
	if not failed:
		print("NPC town, happiness, Pylon network and chest mutex passed.")
	if scene != null:
		scene.queue_free()
	await create_timer(0.3).timeout
	# Collect managed Godot wrappers while the engine is still alive so the
	# isolated process does not finalize C# bindings after shutdown.
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	quit(1 if failed else 0)
