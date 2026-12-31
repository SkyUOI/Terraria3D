extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const TOMBSTONES := [
	"Tombstone", "GraveMarker", "CrossGraveMarker", "Headstone", "Gravestone",
	"Obelisk", "RichGravestone1", "RichGravestone2", "RichGravestone3",
]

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
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.Graveyard.AbigailGrowthEnabledForTest = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _build_graveyard_platform(world: Node, player: CharacterBody3D) -> Vector3i:
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-6, 5, -10)
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = world.GetBlockModel("Stone")
	for x in range(origin.x - 2, origin.x + 32):
		for z in range(origin.z - 1, origin.z + 2):
			tool.set_voxel(Vector3i(x, origin.y - 1, z), stone)
			for y in range(0, 8):
				tool.set_voxel(Vector3i(x, origin.y + y, z), 0)
	await get_tree().process_frame
	return origin

func _place_furniture(player: CharacterBody3D, item_id: String, anchor: Vector3i) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(
		"Could not place " + item_id + " at " + str(anchor)).is_true()

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _find_npc(type_id: String) -> Node:
	return Helper.ensure_town_npc(get_tree(), type_id)

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _open_shop(ui: Control, player: CharacterBody3D, npc_id: String) -> bool:
	await _close_ui(ui)
	_park_all_npcs_far(player)
	if await _talk_to(ui, player, npc_id) == null:
		return false
	var button = ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func _shop_has(ui: Control, item_id: String) -> bool:
	for i in range(40):
		if str(ui.ShopItemAt(i)) == item_id:
			return true
	return false

func _pool(ids: Array) -> Array:
	var out: Array = []
	for type_id in ids:
		out.append(str(type_id))
	return out

func test_graveyard_metrics_ecto_mist_visual_filter_spawns_and_shops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var graveyard = world.Graveyard
	# Natural surface sunflowers (WORLDGEN-NATURAL-SUNFLOWERS) near the test site would
	# subtract half their cells from GraveyardTileCount; clear them for exact metrics.
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Sunflower":
			node.queue_free()
	await get_tree().process_frame
	var anchor_base := await _build_graveyard_platform(world, player)

	# 0 tombstones: no graveyard, no filter, Ecto Mist recipes reject and keep materials.
	graveyard.RefreshNow()
	graveyard.AdvanceVisualForTest(2.0)
	assert_int(int(graveyard.GraveyardTileCount)).is_equal(0)
	assert_bool(bool(graveyard.ZoneActive)).is_false()
	assert_bool(bool(graveyard.FilterVisible)).is_false()
	assert_float(float(graveyard.VisualIntensity)).is_equal_approx(0.0, 0.001)
	assert_str(player.GetPlayerBiome()).is_not_equal("Graveyard")
	var ecto := str(TranslationServer.translate("Legacy.LegacyInterface.124"))
	assert_bool(ecto != "Legacy.LegacyInterface.124" and not ecto.is_empty()).override_failure_message(
		"Missing vanilla Ecto Mist localization").is_true()
	var fence_req := str(player.RecipeRequirementText("WroughtIronFence"))
	assert_bool(fence_req.contains(ecto)).override_failure_message(
		"WroughtIronFence should list Ecto Mist requirement: " + fence_req).is_true()
	assert_bool(not str(player.RecipeRequirementText("Torch")).contains(ecto)).is_true()
	player.ClearMainInventory()
	player.GiveItem("IronBar", 1)
	assert_bool(player.CraftItem("WroughtIronFence")).override_failure_message(
		"Ecto Mist recipe must not craft outside a graveyard").is_false()
	assert_int(int(player.CountInventoryItem("IronBar"))).is_equal(1)
	assert_bool(player.CraftItemInGraveyardForTest("WroughtIronFence")).override_failure_message(
		"Graveyard-context test helper should bypass only the environment condition").is_true()
	assert_int(int(player.CountInventoryItem("WroughtIronFence"))).is_equal(4)
	player.ClearMainInventory()

	# Shop condition baseline: Mechanic does not stock Spectre Goggles outside a graveyard.
	assert_bool(await _open_shop(ui, player, "Mechanic")).override_failure_message(
		"Could not open Mechanic shop").is_true()
	assert_bool(not _shop_has(ui, "SpectreGoggles")).override_failure_message(
		"Mechanic must not sell SpectreGoggles outside a graveyard").is_true()
	await _close_ui(ui)

	# Seven 2x2 tombstones = 28 tombstone tiles -> ZoneGraveyard threshold met.
	for i in range(7):
		await _place_furniture(player, str(TOMBSTONES[i % TOMBSTONES.size()]),
			anchor_base + Vector3i(i * 2, 0, 0))
	graveyard.RefreshNow()
	graveyard.AdvanceVisualForTest(2.0)
	assert_int(int(graveyard.GraveyardTileCount)).is_equal(28)
	assert_bool(bool(graveyard.ZoneActive)).is_true()
	assert_bool(player.IsInGraveyardZone()).is_true()
	assert_str(player.GetPlayerBiome()).is_equal("Graveyard")
	# Vanilla SceneState: Lerp(16, 36, 28) = 0.6; progress = Lerp(0, 0.75, 0.6) = 0.45.
	assert_float(float(graveyard.VisualIntensity)).is_equal_approx(0.6, 0.001)
	assert_float(float(graveyard.FilterProgress)).is_equal_approx(0.45, 0.001)
	assert_bool(bool(graveyard.FilterVisible)).is_true()

	# Ecto Mist crafting works inside the active graveyard and consumes ingredients.
	player.ClearMainInventory()
	player.GiveItem("IronBar", 1)
	assert_bool(player.CraftItem("WroughtIronFence")).override_failure_message(
		"WroughtIronFence should craft inside graveyard").is_true()
	assert_int(int(player.CountInventoryItem("WroughtIronFence"))).is_equal(4)
	assert_int(int(player.CountInventoryItem("IronBar"))).is_equal(0)
	player.ClearMainInventory()
	player.GiveItem("IronBar", 12)
	player.GiveItem("Wood", 3)
	assert_bool(player.CraftItem("GravediggerShovel")).override_failure_message(
		"GravediggerShovel should craft inside graveyard").is_true()
	assert_int(int(player.CountInventoryItem("GravediggerShovel"))).is_equal(1)
	player.ClearMainInventory()

	# NPC graveyard shop stock turns on through the live biome key.
	assert_bool(await _open_shop(ui, player, "Mechanic")).override_failure_message(
		"Could not open Mechanic graveyard shop").is_true()
	assert_bool(_shop_has(ui, "SpectreGoggles")).override_failure_message(
		"Mechanic should sell SpectreGoggles in a graveyard").is_true()
	await _close_ui(ui)
	_park_all_npcs_far(player)
	if await _talk_to(ui, player, "Painter") != null:
		var painter_decor = ui.find_child("Decor", true, false)
		assert_object(painter_decor).override_failure_message(
			"Painter dialog should expose vanilla Decor shop action").is_not_null()
		if painter_decor != null:
			assert_bool(painter_decor.is_visible_in_tree()).is_true()
			painter_decor.emit_signal("pressed")
			await get_tree().process_frame
			await get_tree().process_frame
			assert_bool(bool(ui.ShopOpen)).is_true()
			assert_bool(_shop_has(ui, "Nevermore")).override_failure_message(
				"Painter Decor should stock Nevermore in a graveyard").is_true()
	await _close_ui(ui)

	# Background music/context helper sees Graveyard as the active biome key.
	var spawner = world.SpawnManager
	assert_str(str(spawner.ResolveCurrentSpawnBiome())).is_equal("Graveyard")
	var normal_pool := _pool(spawner.GetSpawnPoolEntityIdsForMode("Graveyard", true, 0, false))
	for id in ["Ghost", "MaggotZombie", "Raven", "MossZombie"]:
		assert_bool(normal_pool.has(id)).override_failure_message(
			"Graveyard pool missing " + id + " (has " + str(normal_pool) + ")").is_true()
	var hardmode_pool := _pool(spawner.GetSpawnPoolEntityIdsForMode("Graveyard", false, 0, true))
	for id in ["Ghost", "MaggotZombie", "Raven", "MossZombie", "HoppinJack"]:
		assert_bool(hardmode_pool.has(id)).override_failure_message(
			"Graveyard hardmode pool missing " + id + " (has " + str(hardmode_pool) + ")").is_true()

	# One Sunflower (2x4 = 8 cells) subtracts 8/2 = 4 tiles, disabling the zone at 24.
	# The isolated verification tree may predate the ART-F47 Sunflower 3D model; in that
	# case verify the vanilla AggregateTileCounts formula through the deterministic hook.
	var has_sunflower_model := ResourceLoader.exists("res://src/furniture/placed/Sunflower.res")
	if has_sunflower_model:
		var sunflower_anchor := anchor_base + Vector3i(20, 0, 0)
		await _place_furniture(player, "Sunflower", sunflower_anchor)
		graveyard.RefreshNow()
		graveyard.AdvanceVisualForTest(2.0)
		assert_int(int(graveyard.GraveyardTileCount)).is_equal(24)
		assert_bool(bool(graveyard.ZoneActive)).is_false()
		assert_str(player.GetPlayerBiome()).is_not_equal("Graveyard")
		# Below the activated threshold the filter still follows tiles 16..36: (24-16)/20 = 0.4.
		assert_float(float(graveyard.VisualIntensity)).is_equal_approx(0.4, 0.001)
		assert_float(float(graveyard.FilterProgress)).is_equal_approx(0.30, 0.001)
		assert_bool(bool(graveyard.FilterVisible)).is_true()
		player.GiveItem("IronBar", 1)
		assert_bool(player.CraftItem("WroughtIronFence")).override_failure_message(
			"Sunflower lowering tile count below 28 should disable Ecto Mist crafting").is_false()
		player.ClearMainInventory()

		# Remove the Sunflower so the zone returns before reaching 9 tombstones.
		var sunflower_node: Node = null
		for node in get_tree().get_nodes_in_group("floor_models"):
			if is_instance_valid(node) and str(node.FurnitureId) == "Sunflower" and node.VoxelPos == sunflower_anchor:
				sunflower_node = node
				break
		assert_object(sunflower_node).is_not_null()
		if sunflower_node != null:
			sunflower_node.queue_free()
			await get_tree().process_frame
	else:
		assert_int(int(graveyard.ComputeTileCountForTest(28, 8))).is_equal(24)
		assert_int(int(graveyard.ComputeTileCountForTest(28, 16))).is_equal(20)
		assert_int(int(graveyard.ComputeTileCountForTest(20, 8))).is_equal(16)
		graveyard.RefreshNow()

	# Reach 9 tombstones = 36 tiles (full intensity).
	await _place_furniture(player, str(TOMBSTONES[7]), anchor_base + Vector3i(14, 0, 0))
	await _place_furniture(player, str(TOMBSTONES[8]), anchor_base + Vector3i(16, 0, 0))
	graveyard.RefreshNow()
	graveyard.AdvanceVisualForTest(2.0)
	assert_int(int(graveyard.GraveyardTileCount)).is_equal(36)
	assert_bool(bool(graveyard.ZoneActive)).is_true()
	assert_float(float(graveyard.VisualIntensity)).is_equal_approx(1.0, 0.001)
	assert_float(float(graveyard.FilterProgress)).is_equal_approx(0.75, 0.001)
	assert_bool(bool(graveyard.FilterVisible)).is_true()

	# Moving the player beyond the 169x124 tile scan rectangle clears the zone and filter.
	var saved_position := player.global_position
	player.global_position = saved_position + Vector3(100.0, 0.0, 0.0)
	await get_tree().process_frame
	graveyard.RefreshNow()
	graveyard.AdvanceVisualForTest(2.0)
	assert_int(int(graveyard.GraveyardTileCount)).is_equal(0)
	assert_bool(bool(graveyard.ZoneActive)).is_false()
	assert_float(float(graveyard.VisualIntensity)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(graveyard.FilterVisible)).is_false()
	player.global_position = saved_position
	await get_tree().process_frame

	await Helper.dispose_world(self, world)

func test_abigail_flower_growth_notifies_block_changes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var grass: int = int(world.GetBlockModel("Grass"))
	var dirt: int = int(world.GetBlockModel("Dirt"))
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(4, 4, 4)
	var edit_box := AABB(Vector3(origin.x - 3, origin.y - 3, origin.z - 3), Vector3(7, 8, 7))
	for _i in range(240):
		if tool.is_area_editable(edit_box):
			break
		await get_tree().physics_frame
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			for dy in range(0, 4):
				tool.set_voxel(origin + Vector3i(dx, dy, dz), 0)
			tool.set_voxel(origin + Vector3i(dx, -1, dz), grass)
			tool.set_voxel(origin + Vector3i(dx, -2, dz), dirt)
	await get_tree().process_frame
	world.Graveyard.ClearKnownAbigailFlowersForTest()
	var version_before: int = int(world.MossSystem.BlockChangeVersion)
	assert_bool(world.Graveyard.TryGrowAbigailsFlowerNearForTest(origin, 0, 0, 0)).override_failure_message(
		"Abigail flower should grow on graveyard grass").is_true()
	assert_str(str(world.GetVoxelBlockId(origin))).is_equal("AbigailsFlower")
	assert_int(int(world.MossSystem.BlockChangeVersion)).override_failure_message(
		"Abigail flower growth should notify MossSystem block changes").is_greater(version_before)
	await Helper.dispose_world(self, world)

