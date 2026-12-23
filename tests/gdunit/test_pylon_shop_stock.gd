extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-PYLON-SHOP-STOCK:
# Vanilla Chest.SetupShop universal TeleportationPylon tail:
# any shop except TravellingMerchant/SkeletonMerchant/Tavernkeep, with 2 housed town
# NPCs in the scan zone, no Corruption/Crimson, and biome/depth gating:
# Forest surface Purity; Snow; Desert; Underworld; normal Underground; Ocean surface;
# Jungle; Hallow; Glowing Mushroom.

var world: Node
var player: CharacterBody3D
var ui: Control
var base: Vector3i
var all_pylons := [
	"TeleportationPylonPurity", "TeleportationPylonSnow", "TeleportationPylonDesert",
	"TeleportationPylonUnderworld", "TeleportationPylonUnderground",
	"TeleportationPylonOcean", "TeleportationPylonJungle",
	"TeleportationPylonHallow", "TeleportationPylonMushroom",
]

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.SetMoonPhaseForTest(0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	await get_tree().process_frame
	await get_tree().process_frame
	base = Vector3i(world.Terrain.to_local(player.global_position).floor())

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == type_id:
			return npc
	return null

func _close_ui() -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking or ui.ShopOpen:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _cell_world(cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func _stage_residents(housed_count: int) -> void:
	var ids := ["Guide", "Nurse"]
	for i in range(2):
		var npc := _find_npc(str(ids[i]))
		if npc == null:
			continue
		var home: Vector3 = player.global_position + Vector3(1.0 + i * 0.7, 0.0, 1.8)
		npc.global_position = home
		npc.HomePosition = home
		npc.HasMovedIn = i < housed_count
		npc.velocity = Vector3.ZERO

func _teleport_to(cell: Vector3i, housed_count: int = 2) -> void:
	player.global_position = _cell_world(cell)
	await get_tree().physics_frame
	await get_tree().physics_frame
	_stage_residents(housed_count)
	await get_tree().process_frame

func _open_shop(type_id: String) -> bool:
	await _close_ui()
	var target := _find_npc(type_id)
	var keep := [type_id, "Guide", "Nurse"]
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not keep.has(str(npc.TypeId)):
			var far: Vector3 = player.global_position + Vector3(220.0, 0.0, 220.0)
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false
	if target == null:
		target = world.SpawnManager.SpawnNpcAtPosition(type_id, player.global_position + Vector3(4.0, 0.0, 0.0))
		await get_tree().physics_frame
		await get_tree().physics_frame
	if target == null:
		return false
	target.velocity = Vector3.ZERO
	if target.has_node("Ai"):
		target.get_node("Ai").set_physics_process(false)
	target.set_physics_process(false)
	target.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(target.global_position + Vector3.UP * 0.35)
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

func _stock() -> Array:
	var result: Array = []
	for i in range(int(ui.ShopStockCount)):
		result.append(str(ui.ShopItemAt(i)))
	return result

func _patch(tool, center: Vector3i, block_id: String, radius: int = 2) -> void:
	var model: int = world.GetBlockModel(block_id)
	for dx in range(-radius, radius + 1):
		for dy in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if dx == 0 and dy == 0 and dz == 0:
					continue
				tool.set_voxel(center + Vector3i(dx, dy, dz), model)
	await get_tree().process_frame
	await get_tree().process_frame

func _expect_at(cell: Vector3i, shop: String, present: String, label: String, housed: int = 2) -> void:
	await _teleport_to(cell, housed)
	assert_bool(await _open_shop(shop)).override_failure_message(
		"Could not open %s at %s" % [shop, label]).is_true()
	var stock := _stock()
	if not present.is_empty():
		assert_bool(stock.has(present)).override_failure_message(
			"%s missing %s: %s" % [label, present, str(stock)]).is_true()
	for pylon in all_pylons:
		if pylon == present:
			continue
		assert_bool(stock.has(pylon)).override_failure_message(
			"%s must not include %s: %s" % [label, pylon, str(stock)]).is_false()
	await _close_ui()

func test_pylon_stock_requires_two_residents_and_vanilla_biome_rules() -> void:
	await _spawn_world()
	# No housed residents -> no pylon in shop.
	await _teleport_to(base, 0)
	assert_bool(await _open_shop("Merchant")).is_true()
	for pylon in all_pylons:
		assert_bool(_stock().has(pylon)).override_failure_message(
			"No-resident Merchant must not stock %s" % pylon).is_false()
	await _close_ui()

	# One housed resident -> still none.
	await _expect_at(base, "Merchant", "", "Forest forest surface 1 resident", 1)
	# Two housed residents on Forest surface -> Purity pylon, at the vanilla tail.
	await _teleport_to(base, 2)
	assert_bool(await _open_shop("Merchant")).is_true()
	var forest_stock := _stock()
	assert_str(str(forest_stock[forest_stock.size() - 1])).is_equal("TeleportationPylonPurity")
	assert_bool(forest_stock.has("TeleportationPylonPurity")).is_true()
	await _close_ui()

	# Excluded shop types 19/20/21 (Travelling Merchant, Skeleton Merchant, Tavernkeep).
	await _expect_at(base, "SkeletonMerchant", "", "SkeletonMerchant excluded", 2)

	# Build each synthetic biome patch next to the player right before opening the shop
	# (VoxelTerrain streaming reloads distant unrecorded edits after teleporting).
	var tool = world.Terrain.get_voxel_tool()
	var biome_cases := [
		[base + Vector3i(-80, 24, 0), "JungleGrass", 2, "Jungle", "TeleportationPylonJungle", "Jungle surface"],
		[base + Vector3i(-40, 24, 0), "Snow", 3, "Snow", "TeleportationPylonSnow", "Snow surface"],
		[base + Vector3i(0, 24, 0), "Sand", 2, "Desert", "TeleportationPylonDesert", "Desert surface"],
		[base + Vector3i(40, 24, 0), "Pearlstone", 2, "Hallow", "TeleportationPylonHallow", "Hallow surface"],
		[base + Vector3i(80, 24, 0), "MushroomGrass", 2, "Mushroom", "TeleportationPylonMushroom", "Glowing Mushroom"],
	]
	for entry in biome_cases:
		var cell: Vector3i = entry[0]
		await _teleport_to(cell, 2)
		await _patch(tool, cell, str(entry[1]), int(entry[2]))
		assert_str(str(world.PylonBiomeAt(cell))).override_failure_message(
			"Patch failed for %s: got %s" % [str(entry[3]), str(world.PylonBiomeAt(cell))]).is_equal(str(entry[3]))
		await _expect_at(cell, "Merchant", str(entry[4]), str(entry[5]))

	# Normal underground (below surface, non-special biome).
	var underground_cell := base + Vector3i(0, -30, 0)
	await _expect_at(underground_cell, "Merchant", "TeleportationPylonUnderground", "normal underground")

	# Underworld (depth > 400 below surface).
	var underworld_cell := base + Vector3i(0, -450, 0)
	await _expect_at(underworld_cell, "Merchant", "TeleportationPylonUnderworld", "Underworld")

	# Surface ocean band cell: Ocean pylon; needs above-surface player position.
	var progress = world.get_node("WorldProgress")
	var ocean_x := 160
	var ocean_surface: int = int(progress.GetSurfaceHeightAt(ocean_x, 0))
	var ocean_cell := Vector3i(ocean_x, ocean_surface + 1, 0)
	assert_str(str(world.PylonBiomeAt(ocean_cell))).is_equal("Ocean")
	await _expect_at(ocean_cell, "Merchant", "TeleportationPylonOcean", "Ocean surface")

	# Purchase one of the newly sourced pylons through the actual shop UI.
	player.ClearMainInventory()
	player.SetCoinPurseCopper(1000000)
	var pylon_slot := -1
	assert_bool(await _open_shop("Merchant")).is_true()
	var ocean_stock := _stock()
	for i in range(ocean_stock.size()):
		if str(ocean_stock[i]) == "TeleportationPylonOcean":
			pylon_slot = i
			break
	assert_bool(pylon_slot >= 0).override_failure_message(
		"Ocean pylon slot missing before purchase").is_true()
	if pylon_slot >= 0:
		assert_bool(ui.TryBuyShopSlotIntoInventory(pylon_slot)).is_true()
		assert_int(int(player.CountInventoryItem("TeleportationPylonOcean"))).is_equal(1)
	await _close_ui()
	await Helper.dispose_world(self, world)
