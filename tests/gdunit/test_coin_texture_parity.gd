extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-COIN-TEXTURE-VANILLA-PARITY:
# Coin items use vanilla Coin_0..3 8-frame strips frame 0 instead of static Item_71..74:
# Copper Coin_0 12x14, Silver Coin_1 12x16, Gold Coin_2 12x18, Platinum Coin_3 14x18.
# Inventory coin slots use Coins[0..3]=Copper/Silver/Gold/Platinum; shop purse draws
# Coin_0..3 (index 3..0) centered at the vanilla DrawMoney positions.

const INVENTORY_FRAMES := [Vector2(12, 14), Vector2(12, 16), Vector2(12, 18), Vector2(14, 18)]
const SHOP_FRAMES := [Vector2(14, 18), Vector2(12, 18), Vector2(12, 16), Vector2(12, 14)]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _close_ui(ui: Control) -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _open_merchant_shop(ui: Control, player: CharacterBody3D) -> bool:
	await _close_ui(ui)
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var merchant: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == "Merchant":
				merchant = npc
			else:
				npc.global_position = far
				npc.HomePosition = far
				npc.HasMovedIn = false
	if merchant == null:
		return false
	merchant.velocity = Vector3.ZERO
	if merchant.has_node("Ai"):
		merchant.get_node("Ai").set_physics_process(false)
	merchant.set_physics_process(false)
	merchant.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(merchant.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button = ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func test_inventory_and_shop_coins_use_vanilla_coin_strip_frames() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.SetCoinPurseCopper(123456789)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame

	for i in 4:
		var slot := ui.find_child("CoinSlot_%d" % i, true, false)
		assert_object(slot).override_failure_message("Missing CoinSlot_%d" % i).is_not_null()
		if slot == null:
			continue
		var icon := slot.find_child("Icon", true, false) as TextureRect
		assert_object(icon).override_failure_message("Missing Icon in CoinSlot_%d" % i).is_not_null()
		if icon == null:
			continue
		assert_object(icon.texture).override_failure_message("CoinSlot_%d icon texture null" % i).is_not_null()
		if icon.texture != null:
			var expected: Vector2 = INVENTORY_FRAMES[i]
			assert_bool(icon.texture.get_size().distance_to(expected) < 0.01).override_failure_message(
				"CoinSlot_%d texture %s != %s" % [i, str(icon.texture.get_size()), str(expected)]).is_true()

	assert_bool(await _open_merchant_shop(ui, player)).override_failure_message("Could not open Merchant shop").is_true()
	for i in 4:
		var coin := ui.find_child("Coin_%d" % i, true, false) as TextureRect
		assert_object(coin).override_failure_message("Missing shop Coin_%d" % i).is_not_null()
		if coin == null:
			continue
		assert_object(coin.texture).override_failure_message("Shop Coin_%d texture null" % i).is_not_null()
		if coin.texture != null:
			var expected: Vector2 = SHOP_FRAMES[i]
			assert_bool(coin.texture.get_size().distance_to(expected) < 0.01).override_failure_message(
				"Shop Coin_%d texture %s != %s" % [i, str(coin.texture.get_size()), str(expected)]).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
