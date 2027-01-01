extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Money Trough (Item 3213) and shared personal banks:
# - Item 3213 shoots Projectile 525 (Money Trough, aiStyle 97): 4 px/tick initial
#   velocity, 0.94 decay until <0.1, 0.005 Y bob with ai1 flipping at 90, 10800-tick
#   lifetime, 5-frame Projectile_525 sheet cycling 0,1,2,3,4,3,2,1 every 4 ticks.
# - Right-clicking Projectile 525 opens Piggy Bank bank (-2). Placed Piggy Bank,
#   Safe, Defender's Forge and Void Vault open the same four shared 40-slot banks.
# - Banks live on the player save (.plr), not on world chests.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearMainInventory()
	player.ClearSharedBanksForTest()
	player.SetCoinPurseCopper(0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _shift_click(ui: Control, slot_name: String) -> void:
	var event := InputEventMouseButton.new()
	event.pressed = true
	event.button_index = MOUSE_BUTTON_LEFT
	event.shift_pressed = true
	ui.find_child(slot_name, true, false).gui_input.emit(event)

func _prepare_bank_spot(world: Node, anchor: Vector3i, height: int = 4) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(-2, 3):
		for z in range(-1, 2):
			for y in range(-1, height + 1):
				tool.set_voxel(anchor + Vector3i(x, y, z), stone if y == -1 else 0)

func _place_bank_item(world: Node, player: CharacterBody3D, item_id: String, anchor: Vector3i):
	_prepare_bank_spot(world, anchor)
	player.ClearMainInventory()
	player.GiveItem(item_id, 2)
	assert_bool(player.SelectItemById(item_id)).override_failure_message("Select " + item_id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message("Place " + item_id).is_true()
	assert_int(player.CountInventoryItem(item_id)).is_equal(1)
	if item_id == "DefendersForge":
		for node in get_tree().get_nodes_in_group("placed_chest"):
			if is_instance_valid(node) and str(node.ChestKey) == item_id and node.VoxelPos == anchor:
				return node
	else:
		for node in get_tree().get_nodes_in_group("placed_furniture"):
			if is_instance_valid(node) and str(node.FurnitureId) == item_id and node.VoxelPos == anchor:
				return node
	return null

func test_money_trough_projectile_animation_timeout_and_right_click_bank() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var spec = player.SpecialEquip
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	var played_before := int(sm.PlayedCount)

	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_525.png")).is_true()
	player.GiveItem("MoneyTrough", 1)
	assert_bool(player.SelectItemById("MoneyTrough")).is_true()
	assert_bool(player.UseMoneyTrough()).override_failure_message(
		"Money Trough should launch Projectile 525").is_true()
	assert_bool(bool(spec.MoneyTroughVisible)).is_true()
	assert_str(str(spec.MoneyTroughSpriteNameForTest)).is_equal("Projectile_525")
	assert_int(int(spec.MoneyTroughFrameCount)).is_equal(5)
	assert_int(int(spec.MoneyTroughTicksLeft)).is_equal(10800)
	assert_float(float(spec.MoneyTroughVelocityPx.length())).is_equal_approx(4.0, 0.001)
	assert_float(float(spec.MoneyTroughAi0)).is_equal_approx(0.0, 0.001)
	assert_int(int(sm.PlayedCount)).override_failure_message(
		"Money Trough use should play Item_59").is_greater(played_before)
	assert_str(str(sm.LastSpatialSound)).is_equal("Item_59")
	assert_int(player.CountInventoryItem("MoneyTrough")).is_equal(1)

	var sprite = spec.MoneyTroughSpriteNode
	assert_object(sprite).override_failure_message("Missing Money Trough sprite node").is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Projectile_525")
		assert_int(int(sprite.TotalFrames)).is_equal(5)
		assert_int(int(sprite.SheetRows)).is_equal(5)

	# AI97 frameCounter: 4 ticks per step through 0,1,2,3,4,3,2,1.
	spec.AdvanceMoneyTroughTicksForTest(3)
	assert_int(int(spec.MoneyTroughFrame)).is_equal(0)
	spec.AdvanceMoneyTroughTicksForTest(1)
	assert_int(int(spec.MoneyTroughFrame)).is_equal(1)
	spec.AdvanceMoneyTroughTicksForTest(4)
	assert_int(int(spec.MoneyTroughFrame)).is_equal(2)
	spec.AdvanceMoneyTroughTicksForTest(4)
	assert_int(int(spec.MoneyTroughFrame)).is_equal(3)
	spec.AdvanceMoneyTroughTicksForTest(4)
	assert_int(int(spec.MoneyTroughFrame)).is_equal(4)

	# Velocity decays until <0.1 px/tick, then ai0 flips to 1, ai1=45 and Y bobs.
	spec.AdvanceMoneyTroughTicksForTest(70)
	assert_float(float(spec.MoneyTroughAi0)).is_equal_approx(1.0, 0.001)
	assert_bool(float(spec.MoneyTroughAi1) > 45.0).is_true()
	assert_bool(absf(float(spec.MoneyTroughVelocityPx.x)) < 0.001).is_true()

	# Right-click the visible projectile opens Piggy Bank (-2).
	var center: Vector3 = spec.MoneyTroughWorldCenter
	player.global_position = center + Vector3(0.0, 0.0, 0.5)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.fov = 60.0
	camera.global_position = center + Vector3(0.0, 0.35, 2.8)
	camera.look_at(center, Vector3.UP)
	camera.make_current()
	await get_tree().process_frame
	await get_tree().process_frame
	var click_point: Vector2 = camera.unproject_position(center)
	assert_bool(player.TryToggleFixture(click_point)).override_failure_message(
		"Right-clicking Money Trough should open the shared Piggy Bank").is_true()
	await get_tree().process_frame
	assert_bool(ui.PlayerInventoryOpen).is_true()
	assert_int(int(ui.OpenBankContainerIndex)).is_equal(-2)
	var title := ui.find_child("ChestTitle", true, false) as Label
	assert_object(title).is_not_null()
	if title != null:
		assert_str(str(title.text)).is_equal(str(TranslationServer.translate("Items.ItemName.PiggyBank")))
	var layer := ui.find_child("VanillaChestLayer", true, false) as Control
	assert_object(layer).is_not_null()
	if layer != null:
		assert_bool(layer.visible).is_true()
	ui.SetPlayerInventoryOpen(false)
	camera.queue_free()
	await get_tree().process_frame

	# Expiry and duplicate replacement match Projectile.timeLeft = 10800 (180 s).
	var test_pos := center + Vector3(0.0, 0.5, 0.0)
	assert_bool(spec.SpawnMoneyTroughForTest(test_pos, Vector3.ZERO, 3)).is_true()
	assert_bool(bool(spec.MoneyTroughVisible)).is_true()
	spec.AdvanceMoneyTroughTicksForTest(2)
	assert_int(int(spec.MoneyTroughTicksLeft)).is_equal(1)
	assert_bool(bool(spec.MoneyTroughVisible)).is_true()
	spec.AdvanceMoneyTroughTicksForTest(1)
	assert_bool(bool(spec.MoneyTroughVisible)).is_false()
	assert_int(int(spec.MoneyTroughTicksLeft)).is_equal(0)
	await Helper.dispose_world(self, world)

func test_shared_banks_ui_deposit_loot_quickstack_coins_and_favorites() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	player.SetMainSlotForTest(10, "Torch", 5, 0)
	player.SetMainSlotForTest(11, "IronBar", 7, 0)
	player.SetMainSlotForTest(12, "Torch", 4, 0)
	player.SetCoinPurseCopper(1234)
	# Vanilla MoveCoins only consolidates coins when the target already holds coin items.
	player.SetBankSlotForTest(-2, 39, "CopperCoin", 1, 0)
	assert_bool(ui.OpenBank(-2)).override_failure_message("OpenBank(-2) failed").is_true()
	assert_bool(ui.PlayerInventoryOpen).is_true()
	assert_int(int(ui.OpenBankContainerIndex)).is_equal(-2)
	var title := ui.find_child("ChestTitle", true, false) as Label
	if title != null:
		assert_str(str(title.text)).is_equal(str(TranslationServer.translate("Items.ItemName.PiggyBank")))

	# Deposit All moves storage slots; MoveCoins merges 1 existing bank copper + 1234 purse = 1235.
	(ui.find_child("ChestAction1", true, false) as Button).pressed.emit()
	assert_int(player.CountBankItemForTest(-2, "Torch")).is_equal(9)
	assert_int(player.CountBankItemForTest(-2, "IronBar")).is_equal(7)
	assert_int(player.CountInventoryItem("Torch")).is_equal(0)
	assert_int(player.CountInventoryItem("IronBar")).is_equal(0)
	assert_int(int(player.TotalCopperCoins)).is_equal(0)
	assert_int(player.CountBankItemForTest(-2, "CopperCoin")).is_equal(35)
	assert_int(player.CountBankItemForTest(-2, "SilverCoin")).is_equal(12)

	# Loot All returns bank contents and converts coin items back into the purse.
	(ui.find_child("ChestAction0", true, false) as Button).pressed.emit()
	assert_int(player.CountBankItemForTest(-2, "Torch")).is_equal(0)
	assert_int(player.CountBankItemForTest(-2, "IronBar")).is_equal(0)
	assert_int(player.CountInventoryItem("Torch")).is_equal(9)
	assert_int(player.CountInventoryItem("IronBar")).is_equal(7)
	assert_int(int(player.TotalCopperCoins)).is_equal(1235)

	# Quick Stack merges matching stacks, consolidates coins, and skips favorited stacks.
	player.ClearMainInventory()
	player.ClearSharedBanksForTest()
	player.SetBankSlotForTest(-2, 0, "Torch", 5, 0)
	player.SetBankSlotForTest(-2, 5, "CopperCoin", 50, 0)
	player.SetMainSlotForTest(10, "Torch", 10, 0)
	player.SetMainSlotForTest(11, "DirtBlock", 5, 0)
	player.SetMainSlotForTest(12, "Torch", 3, 0)
	player.SetMainSlotFavoriteForTest(12, true)
	player.SetCoinPurseCopper(250)
	(ui.find_child("ChestAction2", true, false) as Button).pressed.emit()
	assert_int(player.CountBankItemForTest(-2, "Torch")).is_equal(15)
	assert_int(player.CountInventoryItem("DirtBlock")).is_equal(5)
	assert_int(player.CountInventoryItem("Torch")).is_equal(3)
	assert_bool(bool(player.MainSlotFavoriteForTest(12))).is_true()
	assert_int(int(player.TotalCopperCoins)).is_equal(0)
	assert_int(player.CountBankItemForTest(-2, "CopperCoin")).is_equal(0)
	assert_int(player.CountBankItemForTest(-2, "SilverCoin")).is_equal(3)

	# Vanilla IsBlockedFromTransferIntoChest: favorited Money Trough cannot enter Piggy Bank.
	player.ClearMainInventory()
	player.ClearSharedBanksForTest()
	player.SetMainSlotForTest(0, "MoneyTrough", 1, 0)
	player.SetMainSlotFavoriteForTest(0, true)
	_shift_click(ui, "InvSlot_0")
	assert_int(player.CountInventoryItem("MoneyTrough")).is_equal(1)
	assert_int(player.CountBankItemForTest(-2, "MoneyTrough")).is_equal(0)
	player.SetMainSlotFavoriteForTest(0, false)
	_shift_click(ui, "InvSlot_0")
	assert_int(player.CountInventoryItem("MoneyTrough")).is_equal(0)
	assert_int(player.CountBankItemForTest(-2, "MoneyTrough")).is_equal(1)

	# Shared banks are separate containers with their own vanilla titles.
	for pair in [[-3, "Safe"], [-4, "DefendersForge"], [-5, "VoidVault"]]:
		player.ClearSharedBanksForTest()
		player.SetBankSlotForTest(int(pair[0]), 0, "Torch", 2, 0)
		assert_bool(ui.OpenBank(int(pair[0]))).is_true()
		assert_int(int(ui.OpenBankContainerIndex)).is_equal(int(pair[0]))
		var bank_title := ui.find_child("ChestTitle", true, false) as Label
		if bank_title != null:
			assert_str(str(bank_title.text)).is_equal(str(TranslationServer.translate("Items.ItemName." + str(pair[1]))))
		assert_int(player.CountBankItemForTest(int(pair[0]), "Torch")).is_equal(2)
		if int(pair[0]) != -2:
			assert_int(player.CountBankItemForTest(-2, "Torch")).is_equal(0)
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)

func test_placed_bank_furniture_opens_shared_banks_and_persists_roundtrip() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 2, 0)

	var piggy = _place_bank_item(world, player, "PiggyBank", base + Vector3i(0, 0, 0))
	var safe = _place_bank_item(world, player, "Safe", base + Vector3i(8, 0, 0))
	var forge = _place_bank_item(world, player, "DefendersForge", base + Vector3i(16, 0, 0))
	var vault = _place_bank_item(world, player, "VoidVault", base + Vector3i(24, 0, 0))
	assert_object(piggy).is_not_null()
	assert_object(safe).is_not_null()
	assert_object(forge).is_not_null()
	assert_object(vault).is_not_null()
	if piggy == null or safe == null or forge == null or vault == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(piggy.FurnitureId)).is_equal("PiggyBank")
	assert_str(str(safe.FurnitureId)).is_equal("Safe")
	assert_str(str(forge.ChestKey)).is_equal("DefendersForge")
	assert_str(str(vault.FurnitureId)).is_equal("VoidVault")

	# Right-clicking placed Piggy Bank opens bank -2 through the furniture path.
	player.global_position = piggy.global_position + Vector3(0.0, 0.4, 1.5)
	var piggy_visual = piggy.InteractionVisual
	assert_object(piggy_visual).override_failure_message("Piggy Bank interaction visual missing").is_not_null()
	if piggy_visual != null:
		var center: Vector3 = piggy_visual.to_global(piggy_visual.get_aabb().get_center())
		var camera := Camera3D.new()
		world.add_child(camera)
		camera.fov = 60.0
		camera.global_position = center + Vector3(0.0, 0.25, 3.0)
		camera.look_at(center, Vector3.UP)
		camera.make_current()
		await get_tree().process_frame
		await get_tree().process_frame
		var point: Vector2 = camera.unproject_position(center)
		assert_bool(player.TryToggleFixture(point)).override_failure_message(
			"Right-click Piggy Bank should open shared bank -2").is_true()
		await get_tree().process_frame
		assert_int(int(ui.OpenBankContainerIndex)).is_equal(-2)
		ui.SetPlayerInventoryOpen(false)
		camera.queue_free()
		await get_tree().process_frame

	# Defender's Forge placed as a special PlacedChest redirects to shared bank -4,
	# migrating any legacy world-stored contents into the player's bank.
	forge.AddItem("Torch", 3, 0)
	player.global_position = forge.global_position + Vector3(0.0, 0.4, 1.5)
	assert_bool(ui.OpenChest(forge)).is_true()
	assert_int(int(ui.OpenBankContainerIndex)).is_equal(-4)
	var forge_title := ui.find_child("ChestTitle", true, false) as Label
	if forge_title != null:
		assert_str(str(forge_title.text)).is_equal(str(TranslationServer.translate("Items.ItemName.DefendersForge")))
	assert_int(player.CountBankItemForTest(-4, "Torch")).is_equal(3)
	assert_int(forge.CountItem("Torch")).is_equal(0)
	ui.SetPlayerInventoryOpen(false)

	# All four banks round-trip through the player .plr JSON save.
	player.SetBankSlotForTest(-2, 0, "Torch", 7, 0)
	player.SetBankSlotForTest(-3, 3, "IronBar", 2, 5)
	player.SetBankSlotForTest(-4, 39, "GoldCoin", 40, 0)
	player.SetBankSlotForTest(-5, 10, "DirtBlock", 99, 0)
	assert_bool(player.VerifySharedBanksSaveRoundTripForTest("BankRoundTripTest")).override_failure_message(
		"Player shared banks did not persist through PlrFile save/load").is_true()
	assert_int(player.CountBankItemForTest(-2, "Torch")).is_equal(7)
	assert_int(player.CountBankItemForTest(-3, "IronBar")).is_equal(2)
	assert_int(player.CountBankItemForTest(-4, "GoldCoin")).is_equal(40)
	assert_int(player.CountBankItemForTest(-5, "DirtBlock")).is_equal(99)
	await Helper.dispose_world(self, world)
