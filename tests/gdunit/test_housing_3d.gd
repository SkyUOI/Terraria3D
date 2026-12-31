extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const PYLON_ITEMS := {
	"Purity": "TeleportationPylonPurity",
	"Jungle": "TeleportationPylonJungle",
	"Hallow": "TeleportationPylonHallow",
	"Underground": "TeleportationPylonUnderground",
	"Ocean": "TeleportationPylonOcean",
	"Desert": "TeleportationPylonDesert",
	"Snow": "TeleportationPylonSnow",
	"Mushroom": "TeleportationPylonMushroom",
	"Victory": "TeleportationPylonVictory",
	"Underworld": "TeleportationPylonUnderworld",
	"Shimmer": "TeleportationPylonShimmer",
}
const PYLON_FAMILIES := [
	"Purity", "Jungle", "Hallow", "Underground", "Ocean", "Desert",
	"Snow", "Mushroom", "Victory", "Underworld", "Shimmer",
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
	Helper.populate_town_npcs_for_test(world)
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _find_npc(type_id: String) -> Node:
	return Helper.ensure_town_npc(get_tree(), type_id)

func _park_all_npcs(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(400.0, 0.0, 400.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.velocity = Vector3.ZERO
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _stage_npc(npc: Node, home: Vector3) -> void:
	if npc == null:
		return
	npc.velocity = Vector3.ZERO
	npc.global_position = home
	npc.HomePosition = home
	npc.HasMovedIn = true

func _cell_world(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func _build_room(world: Node, tool, origin: Vector3i, size: Vector3i, door_cell: Vector3i, door_hole: bool = true) -> void:
	var stone: int = world.GetBlockModel("Stone")
	for x in range(-1, size.x + 1):
		for y in range(-1, size.y + 1):
			for z in range(-1, size.z + 1):
				var c := origin + Vector3i(x, y, z)
				var inside: bool = x >= 0 and x < size.x and y >= 0 and y < size.y and z >= 0 and z < size.z
				var is_door: bool = door_hole and c == door_cell
				tool.set_voxel(c, 0 if inside or is_door else stone)

func _place_item(player: CharacterBody3D, item_id: String, cell: Vector3i) -> bool:
	if player.CountInventoryItem(item_id) < 1:
		player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))

func _place_walls(world: Node, origin: Vector3i, size: Vector3i, y_rel: int = 1) -> Array:
	var zc := size.z / 2
	var entries := [
		[origin + Vector3i(-1, y_rel, zc), Vector3i.RIGHT],
		[origin + Vector3i(size.x, y_rel, zc), Vector3i.LEFT],
		[origin + Vector3i(1, y_rel, -1), Vector3i.BACK],
		[origin + Vector3i(1, y_rel, size.z), Vector3i.FORWARD],
	]
	for entry in entries:
		assert_bool(world.Walls.PlaceWall(entry[0], entry[1], "WoodWall")).override_failure_message(
			"Failed to place wall at %s" % str(entry[0])).is_true()
	return entries

func _remove_walls(world: Node, entries: Array) -> void:
	for entry in entries:
		assert_bool(world.Walls.RemoveWall(entry[0], entry[1])).is_true()

func _free_furniture(world: Node, furniture_id: String) -> bool:
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and str(node.FurnitureId) == furniture_id and node.get_parent() == world:
			node.queue_free()
			await get_tree().process_frame
			await get_tree().process_frame
			return true
	return false

func _free_torch(world: Node) -> bool:
	var found := false
	for node in get_tree().get_nodes_in_group("placed_torch"):
		if is_instance_valid(node) and node.get_parent() == world:
			node.queue_free()
			found = true
	if found:
		await get_tree().process_frame
		await get_tree().process_frame
	return found

func _mood_has(mood: Dictionary, key: String) -> bool:
	for entry in mood.get("moods", []):
		if str(entry) == key:
			return true
	return false

func _mood_count_prefix(mood: Dictionary, prefix: String) -> int:
	var count := 0
	for entry in mood.get("moods", []):
		if str(entry).begins_with(prefix):
			count += 1
	return count

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and is_instance_valid(other) and other.global_position.distance_to(player.global_position) < 10.0:
			other.global_position = player.global_position + Vector3(400.0, 0.0, 400.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	npc.HomePosition = npc.global_position
	npc.HasMovedIn = true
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

func _emit_action(ui: Control, node_name: String) -> bool:
	var button = ui.find_child(node_name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _build_patch(world: Node, tool, center: Vector3i, block_id: String, radius: int = 2) -> void:
	var model: int = world.GetBlockModel(block_id)
	for dx in range(-radius, radius + 1):
		for dy in range(-radius, radius + 1):
			for dz in range(-radius, radius + 1):
				if dx == 0 and dy == 0 and dz == 0:
					continue
				tool.set_voxel(center + Vector3i(dx, dy, dz), model)
	await get_tree().process_frame
	await get_tree().process_frame

func _set_pylon_cell(world: Node, pylon: Node, cell: Vector3i) -> void:
	pylon.VoxelPos = cell
	pylon.global_position = world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func test_housing_validation_feedback_and_query_ui() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs(player)
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(14, 16, 14)
	var size := Vector3i(5, 4, 3)
	var door_cell := origin + Vector3i(size.x, 0, size.z / 2)
	var center_cell := origin + Vector3i(2, 2, 1)
	var center := _cell_world(world, center_cell)

	# Open air is not a room (flood fill runs past the 750-cell limit).
	var open_info: Dictionary = world.GetHousingInfo(_cell_world(world, base + Vector3i(0, 60, 0)), 8.0, "")
	assert_bool(bool(open_info.get("valid", true))).is_false()
	assert_str(str(open_info.get("failure", ""))).is_equal("TooBig")

	# 2x2x3 sealed interior (12 cells) fails the vanilla 60-tile minimum.
	var small_origin := base + Vector3i(-14, 16, 14)
	_build_room(world, tool, small_origin, Vector3i(2, 2, 3), Vector3i(9999, 9999, 9999), false)
	await get_tree().process_frame
	var small_info: Dictionary = world.GetHousingInfo(_cell_world(world, small_origin + Vector3i(1, 1, 1)), 8.0, "")
	assert_bool(bool(small_info.get("valid", true))).is_false()
	assert_str(str(small_info.get("failure", ""))).is_equal("TooSmall")

	# 5x4x3 = 60 interior cells: closed shell with a door opening.
	_build_room(world, tool, origin, size, door_cell)
	await get_tree().process_frame
	var empty_info: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_bool(bool(empty_info.get("valid", true))).is_false()

	# Place vanilla furniture + background walls.
	player.GiveItem("Torch", 10)
	player.GiveItem("WoodenTable", 10)
	player.GiveItem("WoodenChair", 10)
	player.GiveItem("WoodenDoor", 10)
	var torch_cell := origin + Vector3i(0, 0, 0)
	var table_cell := origin + Vector3i(0, 0, 2)
	var chair_cell := origin + Vector3i(4, 0, 2)
	assert_bool(_place_item(player, "WoodenDoor", door_cell)).is_true()
	assert_bool(_place_item(player, "Torch", torch_cell)).is_true()
	assert_bool(_place_item(player, "WoodenTable", table_cell)).is_true()
	assert_bool(_place_item(player, "WoodenChair", chair_cell)).is_true()
	await get_tree().process_frame
	var no_wall_info: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_bool(bool(no_wall_info.get("valid", true))).is_false()
	assert_str(str(no_wall_info.get("failure", ""))).is_equal("MissingWall")
	var wall_entries := _place_walls(world, origin, size)
	await get_tree().process_frame
	var valid_info: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_bool(bool(valid_info.get("valid", false))).override_failure_message(
		"Valid 60-cell room rejected: %s" % str(valid_info)).is_true()
	assert_int(int(valid_info.get("cells", 0))).is_equal(60)
	assert_str(str(valid_info.get("message", ""))).is_equal(
		str(TranslationServer.translate("Legacy.LegacyInterface.39")))

	# Each missing vanilla RoomNeeds item reports the original HouseMissing text.
	assert_bool(await _free_torch(world)).is_true()
	var no_light: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_str(str(no_light.get("failure", ""))).is_equal("MissingLight")
	assert_bool(str(no_light.get("message", "")).contains(
		str(TranslationServer.translate("Main.Game.HouseLightSource")))).is_true()
	assert_bool(_place_item(player, "Torch", torch_cell)).is_true()
	await get_tree().process_frame

	assert_bool(await _free_furniture(world, "WoodenTable")).is_true()
	var no_table: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_str(str(no_table.get("failure", ""))).is_equal("MissingTable")
	assert_bool(_place_item(player, "WoodenTable", table_cell)).is_true()
	await get_tree().process_frame

	assert_bool(await _free_furniture(world, "WoodenChair")).is_true()
	var no_chair: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_str(str(no_chair.get("failure", ""))).is_equal("MissingChair")
	assert_bool(_place_item(player, "WoodenChair", chair_cell)).is_true()
	await get_tree().process_frame

	# Removing the door opens the room to the outside (flood exceeds max size).
	assert_bool(await _free_furniture(world, "WoodenDoor")).is_true()
	var no_door_hole: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_bool(bool(no_door_hole.get("valid", true))).is_false()
	assert_bool(_place_item(player, "WoodenDoor", door_cell)).is_true()
	await get_tree().process_frame

	# Sealed room without any door reports the missing door requirement.
	var sealed_origin := base + Vector3i(-14, 16, -14)
	_build_room(world, tool, sealed_origin, size, Vector3i(9999, 9999, 9999), false)
	var sealed_center := _cell_world(world, sealed_origin + Vector3i(2, 2, 1))
	assert_bool(_place_item(player, "Torch", sealed_origin + Vector3i(0, 0, 0))).is_true()
	assert_bool(_place_item(player, "WoodenTable", sealed_origin + Vector3i(0, 0, 2))).is_true()
	assert_bool(_place_item(player, "WoodenChair", sealed_origin + Vector3i(4, 0, 2))).is_true()
	_place_walls(world, sealed_origin, size)
	await get_tree().process_frame
	var sealed_info: Dictionary = world.GetHousingInfo(sealed_center, 8.0, "")
	assert_str(str(sealed_info.get("failure", ""))).is_equal("MissingDoor")
	assert_bool(str(sealed_info.get("message", "")).contains(
		str(TranslationServer.translate("Main.Game.HouseDoor")))).is_true()

	# Removing background walls fails with the vanilla wall reason.
	_remove_walls(world, wall_entries)
	await get_tree().process_frame
	var wall_removed: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_str(str(wall_removed.get("failure", ""))).is_equal("MissingWall")
	_place_walls(world, origin, size)
	await get_tree().process_frame

	# Evil tiles (>= 50) corrupt the housing; restoring Stone makes it valid again.
	var ebon: int = world.GetBlockModel("Ebonstone")
	var stone: int = world.GetBlockModel("Stone")
	var evil_cells: Array = []
	for x in range(-1, size.x + 1):
		for z in range(-1, size.z + 1):
			if evil_cells.size() < 50:
				evil_cells.append(origin + Vector3i(x, size.y, z))
				evil_cells.append(origin + Vector3i(x, -1, z))
	for cell in evil_cells:
		tool.set_voxel(cell, ebon)
	await get_tree().process_frame
	var evil_info: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_bool(bool(evil_info.get("valid", true))).is_false()
	assert_str(str(evil_info.get("failure", ""))).is_equal("EvilBiome")
	for cell in evil_cells:
		tool.set_voxel(cell, stone)
	await get_tree().process_frame
	assert_bool(bool(world.GetHousingInfo(center, 8.0, "").get("valid", false))).is_true()

	# 10x1x6 = 60 cells but no 3-voxel standing height.
	var flat_origin := base + Vector3i(14, 16, -14)
	var flat_size := Vector3i(10, 1, 6)
	var flat_door := flat_origin + Vector3i(flat_size.x, 0, 1)
	_build_room(world, tool, flat_origin, flat_size, flat_door)
	assert_bool(_place_item(player, "WoodenDoor", flat_door)).is_true()
	assert_bool(_place_item(player, "Torch", flat_origin + Vector3i(0, 0, 0))).is_true()
	assert_bool(_place_item(player, "WoodenTable", flat_origin + Vector3i(0, 0, 2))).is_true()
	assert_bool(_place_item(player, "WoodenChair", flat_origin + Vector3i(1, 0, 2))).is_true()
	_place_walls(world, flat_origin, flat_size, 0)
	await get_tree().process_frame
	var flat_info: Dictionary = world.GetHousingInfo(_cell_world(world, flat_origin + Vector3i(5, 0, 3)), 8.0, "")
	assert_bool(bool(flat_info.get("valid", true))).is_false()
	assert_str(str(flat_info.get("failure", ""))).is_equal("NoStandingSpace")

	# Occupancy: one housed NPC per room; TryMoveNpcInByName and eviction.
	var guide := _find_npc("Guide")
	var merchant := _find_npc("Merchant")
	var moved: Dictionary = world.TryMoveNpcInByName("Guide", center, 8.0)
	assert_bool(bool(moved.get("valid", false))).override_failure_message(
		"Guide move-in failed: %s" % str(moved)).is_true()
	assert_bool(bool(guide.HasMovedIn)).is_true()
	var home_local: Vector3i = Vector3i(world.Terrain.to_local(guide.HomePosition).floor())
	assert_bool(home_local.x >= origin.x and home_local.x < origin.x + size.x and
		home_local.y >= origin.y and home_local.y < origin.y + size.y and
		home_local.z >= origin.z and home_local.z < origin.z + size.z).override_failure_message(
		"Guide HomePosition not inside assigned room: %s" % str(home_local)).is_true()
	var occupied: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_str(str(occupied.get("failure", ""))).is_equal("Occupied")
	assert_str(str(occupied.get("occupant", ""))).is_equal("Guide")
	var rejected: Dictionary = world.TryMoveNpcInByName("Merchant", center, 8.0)
	assert_bool(bool(rejected.get("valid", true))).is_false()
	assert_str(str(rejected.get("failure", ""))).is_equal("Occupied")
	assert_bool(world.EvictNpcByName("Guide")).is_true()
	assert_bool(bool(guide.HasMovedIn)).is_false()
	var moved2: Dictionary = world.TryMoveNpcInByName("Merchant", center, 8.0)
	assert_bool(bool(moved2.get("valid", false))).is_true()
	assert_bool(world.EvictNpcByName("Merchant")).is_true()

	# HomePosition + HasMovedIn persist to world_state.json.
	var moved3: Dictionary = world.TryMoveNpcInByName("Guide", center, 8.0)
	assert_bool(bool(moved3.get("valid", false))).is_true()
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
	if parsed is Dictionary:
		var guide_saved := false
		for entry in parsed.get("NpcStates", []):
			if entry is Dictionary and str(entry.get("NpcId", "")) == "Guide":
				guide_saved = bool(entry.get("HasMovedIn", false)) and bool(entry.get("HasHome", false)) \
					and absf(float(entry.get("HomeX", 0.0)) - guide.HomePosition.x) < 0.01
		assert_bool(guide_saved).override_failure_message(
			"Guide home position not persisted in world_state.json").is_true()
	assert_bool(world.EvictNpcByName("Guide")).is_true()

	# Vanilla-style Housing page: query head, NPC heads, query/assign feedback.
	ui.ShowHousingPage()
	await get_tree().process_frame
	assert_object(ui.find_child("HousingQueryBtn", true, false)).is_not_null()
	assert_object(ui.find_child("Housing_Guide", true, false)).is_not_null()
	assert_object(ui.find_child("Housing_Princess", true, false)).is_not_null()
	var query_btn = ui.find_child("HousingQueryBtn", true, false)
	query_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(bool(ui.HousingQueryMode)).is_true()
	assert_bool(not str(ui.HousingStatusText).is_empty()).is_true()
	assert_bool(not ui.HousingQueryAtWorld(_cell_world(world, base + Vector3i(0, 60, 0)))).is_true()
	assert_bool(not str(ui.LastHousingFailureId).is_empty()).is_true()
	assert_bool(not str(ui.LastHousingMessage).is_empty()).is_true()
	assert_bool(not str(ui.LastHousingMessage).begins_with("Town.") and
		not str(ui.LastHousingMessage).begins_with("Legacy.")).is_true()
	assert_bool(ui.HousingQueryAtWorld(center)).is_true()
	assert_str(str(ui.LastHousingFailureId)).is_equal("")
	assert_str(str(ui.HousingStatusText)).is_equal(
		str(TranslationServer.translate("Legacy.LegacyInterface.39")))
	assert_bool(ui.BeginHousingAssignment("Guide")).is_true()
	assert_str(str(ui.HousingSelectedNpcId)).is_equal("Guide")
	assert_bool(ui.AssignHousingAt("Guide", center)).override_failure_message(
		"UI assignment rejected valid room").is_true()
	assert_bool(bool(guide.HasMovedIn)).is_true()
	assert_bool(not str(ui.HousingStatusText).is_empty()).is_true()
	assert_bool(ui.EvictHousingNpc("Guide")).is_true()
	assert_bool(bool(guide.HasMovedIn)).is_false()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	assert_bool(bool(ui.HousingQueryMode)).is_false()

	await Helper.dispose_world(self, world)

func test_housing_unsafe_walls_and_stinkbug_blockers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_park_all_npcs(player)
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-14, 16, 14)
	var size := Vector3i(5, 4, 3)
	var door_cell := origin + Vector3i(size.x, 0, size.z / 2)
	var center := _cell_world(world, origin + Vector3i(2, 2, 1))
	_build_room(world, tool, origin, size, door_cell)
	await get_tree().process_frame
	player.GiveItem("Torch", 10)
	player.GiveItem("WoodenTable", 10)
	player.GiveItem("WoodenChair", 10)
	player.GiveItem("WoodenDoor", 10)
	player.GiveItem("StinkbugHousingBlocker", 10)
	player.GiveItem("StinkbugHousingBlockerEcho", 10)
	assert_bool(_place_item(player, "WoodenDoor", door_cell)).is_true()
	assert_bool(_place_item(player, "Torch", origin + Vector3i(0, 0, 0))).is_true()
	assert_bool(_place_item(player, "WoodenTable", origin + Vector3i(0, 0, 2))).is_true()
	assert_bool(_place_item(player, "WoodenChair", origin + Vector3i(4, 0, 2))).is_true()
	await get_tree().process_frame

	# Natural/unsafe wall faces trigger TownNPCHousingFailureReasons.RoomHasUnsafeWalls.
	var natural_cell := origin + Vector3i(-1, 1, 0)
	assert_bool(world.Walls.PlaceWall(natural_cell, Vector3i.RIGHT, "CaveWallUnsafe")).is_true()
	await get_tree().process_frame
	var unsafe_info: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_bool(bool(unsafe_info.get("valid", true))).is_false()
	assert_str(str(unsafe_info.get("failure", ""))).is_equal("TooManyUnsafeWalls")
	assert_str(str(unsafe_info.get("message", ""))).is_equal(
		str(TranslationServer.translate("Town.TownNPCHousingFailureReasons.RoomHasUnsafeWalls")))
	assert_bool(world.Walls.RemoveWall(natural_cell, Vector3i.RIGHT)).is_true()
	_place_walls(world, origin, size)
	await get_tree().process_frame
	assert_bool(bool(world.GetHousingInfo(center, 8.0, "").get("valid", false))).is_true()

	# Stinkbug Blocker / Ghostly Stinkbug Blocker fail non-pet NPC housing.
	var blocker_cell := origin + Vector3i(1, 0, 1)
	assert_bool(_place_item(player, "StinkbugHousingBlocker", blocker_cell)).override_failure_message(
		"StinkbugHousingBlocker should place inside the room").is_true()
	await get_tree().process_frame
	var stink_info: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_bool(bool(stink_info.get("valid", true))).is_false()
	assert_str(str(stink_info.get("failure", ""))).is_equal("RoomHasAStinkbug")
	assert_str(str(stink_info.get("message", ""))).is_equal(
		str(TranslationServer.translate("Town.TownNPCHousingFailureReasons.RoomHasAStinkbug")))
	assert_bool(await _free_furniture(world, "StinkbugHousingBlocker")).is_true()

	assert_bool(_place_item(player, "StinkbugHousingBlockerEcho", blocker_cell)).is_true()
	await get_tree().process_frame
	var echo_info: Dictionary = world.GetHousingInfo(center, 8.0, "")
	assert_bool(bool(echo_info.get("valid", true))).is_false()
	assert_str(str(echo_info.get("failure", ""))).is_equal("RoomHasAnEchoStinkbug")
	assert_str(str(echo_info.get("message", ""))).is_equal(
		str(TranslationServer.translate("Town.TownNPCHousingFailureReasons.RoomHasAnEchoStinkbug")))
	# Town pets are exempt from stinkbug blockers (vanilla NPCID.Sets.IsTownPet).
	var cat := Helper.ensure_town_npc(get_tree(), "TownCat", world)
	assert_object(cat).is_not_null()
	if cat != null:
		assert_bool(bool(world.GetHousingInfo(center, 8.0, "TownCat").get("valid", false))).is_true()
	assert_bool(await _free_furniture(world, "StinkbugHousingBlockerEcho")).is_true()
	assert_bool(bool(world.GetHousingInfo(center, 8.0, "").get("valid", false))).is_true()

	# Truffle special housing condition (vanilla WorldGen.CheckSpecialTownNPCSpawningConditions):
	# requires 100 mushroom blocks in the room and reports LegacyInterface.55 + TypeName.
	var truffle_info: Dictionary = world.GetHousingInfo(center, 8.0, "Truffle")
	assert_str(str(truffle_info.get("failure", ""))).is_equal("MissingSpecialRequirement")
	assert_str(str(truffle_info.get("message", ""))).is_equal(
		str(TranslationServer.translate("Legacy.LegacyInterface.55")) + " " +
		str(TranslationServer.translate("NPCs.NPCName.Truffle")))
	var mushroom_model := int(world.GetBlockModel("GlowingMushroomBlock"))
	for x in range(origin.x - 1, origin.x + size.x + 1):
		for y in range(origin.y - 1, origin.y + size.y + 1):
			for z in range(origin.z - 1, origin.z + size.z + 1):
				var inside: bool = x >= origin.x and x < origin.x + size.x \
					and y >= origin.y and y < origin.y + size.y \
					and z >= origin.z and z < origin.z + size.z
				if not inside:
					tool.set_voxel(Vector3i(x, y, z), mushroom_model)
	await get_tree().process_frame
	assert_bool(bool(world.GetHousingInfo(center, 8.0, "Truffle").get("valid", false))).override_failure_message(
		"Truffle housing with >=100 mushroom blocks should be valid").is_true()

	await Helper.dispose_world(self, world)

func test_happiness_princess_lovestruck_and_pricing() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs(player)
	await get_tree().process_frame
	assert_str(str(world.CurrentPlayerBiomeKey())).is_equal("Forest")

	var guide := _find_npc("Guide")
	var merchant := _find_npc("Merchant")
	var nurse := _find_npc("Nurse")
	var dryad := _find_npc("Dryad")
	var demolitionist := _find_npc("Demolitionist")
	var golfer := _find_npc("Golfer")
	var princess := _find_npc("Princess")
	var truffle := _find_npc("Truffle")
	var bestiary := _find_npc("BestiaryGirl")
	var witch := _find_npc("WitchDoctor")

	# Forest Guide alone: LoveSpace (0.95) + LikeBiome Forest (0.94) = 0.893 -> 0.89.
	_stage_npc(guide, player.global_position + Vector3(2.0, 0.0, 0.0))
	await get_tree().process_frame
	var mood: Dictionary = world.GetNpcHappinessInfo("Guide")
	assert_bool(_mood_has(mood, "LoveSpace")).is_true()
	assert_bool(_mood_has(mood, "LikeBiome")).is_true()
	assert_bool(absf(float(mood.get("price", 0.0)) - 0.89) < 0.005).override_failure_message(
		"Guide Forest alone price expected 0.89, got %s (%s)" % [str(mood.get("price")), str(mood)]).is_true()
	var report := str(mood.get("report", ""))
	assert_bool(not report.is_empty() and not report.contains("{") and not report.contains("TownNPCMood")).is_true()

	# NPC.loveStruck (buff Lovestruck / Love Potion) is a 0.9x multiplier.
	guide.ApplyEntityDebuff("Lovestruck", 30.0)
	var loved: Dictionary = world.GetNpcHappinessInfo("Guide")
	assert_bool(absf(float(loved.get("price", 0.0)) - 0.80) < 0.005).override_failure_message(
		"Lovestruck Guide expected 0.80, got %s" % str(loved.get("price"))).is_true()
	guide.ClearEntityDebuffsForTest()
	# Shop price linkage uses the same ProcessMood adjustment (Merchant, Love Potion active).
	_park_all_npcs(player)
	merchant.ApplyEntityDebuff("Lovestruck", 30.0)
	var talked := await _talk_to(ui, player, "Merchant")
	assert_object(talked).is_not_null()
	assert_bool(await _emit_action(ui, "Shop")).is_true()
	assert_bool(bool(ui.ShopOpen)).is_true()
	var shop_base := float(ui.CurrentShopPriceMultiplier)
	var shop_price_base := int(ui.ShopPriceAt(0))
	assert_bool(absf(shop_base - 0.80) < 0.01).override_failure_message(
		"Lovestruck Merchant shop expected 0.80, got %s" % str(shop_base)).is_true()
	assert_bool(shop_price_base > 0).is_true()
	await _close_ui(ui)
	# Clear Lovestruck and reopen: price rises back to the normal 0.89 mood.
	merchant.ClearEntityDebuffsForTest()
	_park_all_npcs(player)
	var talked2 := await _talk_to(ui, player, "Merchant")
	assert_object(talked2).is_not_null()
	assert_bool(await _emit_action(ui, "Shop")).is_true()
	var shop_normal := float(ui.CurrentShopPriceMultiplier)
	assert_bool(absf(shop_normal - 0.89) < 0.01).override_failure_message(
		"Merchant shop price multiplier expected 0.89, got %s" % str(shop_normal)).is_true()
	assert_bool(int(ui.ShopPriceAt(0)) >= shop_price_base).is_true()
	await _close_ui(ui)
	_park_all_npcs(player)

	# Princess alone: HateLonely (1000x -> clamp 1.5), no LoveSpace.
	_stage_npc(princess, player.global_position + Vector3(3.0, 0.0, 0.0))
	await get_tree().process_frame
	var lonely: Dictionary = world.GetNpcHappinessInfo("Princess")
	assert_bool(_mood_has(lonely, "HateLonely")).is_true()
	assert_bool(_mood_has(lonely, "LoveSpace")).is_false()
	assert_bool(absf(float(lonely.get("price", 0.0)) - 1.5) < 0.005).is_true()
	assert_str(str(lonely.get("report", ""))).is_equal(
		str(TranslationServer.translate("Town.TownNPCMood_Princess.HateLonely")))

	# Two nearby residents: no HateLonely, no LoveSpace, loves all 2 nearby types (0.88^2 -> 0.77).
	_stage_npc(guide, princess.HomePosition + Vector3(1.0, 0.0, 0.5))
	_stage_npc(merchant, princess.HomePosition + Vector3(-1.0, 0.0, 0.5))
	var two: Dictionary = world.GetNpcHappinessInfo("Princess")
	assert_bool(_mood_has(two, "HateLonely")).is_false()
	assert_bool(_mood_has(two, "LoveSpace")).is_false()
	assert_int(_mood_count_prefix(two, "LoveNPC_")).is_equal(2)
	assert_bool(_mood_has(two, "LoveNPC_Guide") and _mood_has(two, "LoveNPC_Merchant")).is_true()
	assert_bool(absf(float(two.get("price", 0.0)) - 0.77) < 0.005).override_failure_message(
		"Princess with 2 neighbors expected 0.77, got %s" % str(two.get("price"))).is_true()

	# 7 nearby residents: HateCrowded; Princess crowding factor is 1.0, so 3 loves clamp to 0.75
	# (a regular 1.05^4 crowd penalty would raise the product to 0.83).
	_stage_npc(nurse, princess.HomePosition + Vector3(0.0, 0.0, 1.0))
	_stage_npc(dryad, princess.HomePosition + Vector3(0.0, 0.0, -1.0))
	_stage_npc(demolitionist, princess.HomePosition + Vector3(1.0, 0.0, 1.0))
	_stage_npc(golfer, princess.HomePosition + Vector3(-1.0, 0.0, 1.0))
	_stage_npc(_find_npc("Angler"), princess.HomePosition + Vector3(1.0, 0.0, -1.0))
	var crowded: Dictionary = world.GetNpcHappinessInfo("Princess")
	assert_bool(_mood_has(crowded, "HateCrowded")).is_true()
	assert_bool(_mood_has(crowded, "LoveSpace")).is_false()
	assert_int(_mood_count_prefix(crowded, "LoveNPC_")).is_equal(3)
	assert_bool(absf(float(crowded.get("price", 0.0)) - 0.75) < 0.005).override_failure_message(
		"Princess crowding must use x1.0 and 3 loves: expected 0.75, got %s" % str(crowded.get("price"))).is_true()

	# Non-Princess within 25 tiles of Princess likes her (LikeNPC_Princess 0.94):
	# Forest Like 0.94 * LoveSpace 0.95 * LikePrincess 0.94 = 0.8394 -> 0.84.
	_park_all_npcs(player)
	_stage_npc(princess, player.global_position + Vector3(4.0, 0.0, 0.0))
	_stage_npc(guide, princess.HomePosition + Vector3(1.0, 0.0, 0.0))
	var guide_princess: Dictionary = world.GetNpcHappinessInfo("Guide")
	assert_bool(_mood_has(guide_princess, "LikeNPC_Princess")).is_true()
	assert_bool(absf(float(guide_princess.get("price", 0.0)) - 0.84) < 0.005).override_failure_message(
		"Guide near Princess expected 0.84, got %s" % str(guide_princess.get("price"))).is_true()

	# BestiaryGirl relationships (vanilla AllPersonalitiesModifier): loves WitchDoctor.
	_park_all_npcs(player)
	_stage_npc(bestiary, player.global_position + Vector3(2.0, 0.0, 0.0))
	_stage_npc(witch, bestiary.HomePosition + Vector3(1.0, 0.0, 0.0))
	var zoologist: Dictionary = world.GetNpcHappinessInfo("BestiaryGirl")
	assert_bool(_mood_has(zoologist, "LoveNPC")).is_true()
	assert_bool(absf(float(zoologist.get("price", 0.0)) - 0.79) < 0.005).override_failure_message(
		"BestiaryGirl with WitchDoctor expected 0.79, got %s (%s)" % [str(zoologist.get("price")), str(zoologist.get("moods"))]).is_true()

	# Vanilla Guide dislikes Desert (not Ocean): 0.95 * 1.06 = 1.007 -> 1.01.
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var patch_center := base + Vector3i(-44, 20, 0)
	await _build_patch(world, tool, patch_center, "Sand", 2)
	player.global_position = _cell_world(world, patch_center)
	await get_tree().process_frame
	assert_str(str(world.CurrentPlayerBiomeKey())).is_equal("Desert")
	_park_all_npcs(player)
	_stage_npc(guide, player.global_position + Vector3(1.0, 0.0, 0.0))
	var desert_guide: Dictionary = world.GetNpcHappinessInfo("Guide")
	assert_bool(_mood_has(desert_guide, "DislikeBiome")).is_true()
	assert_bool(_mood_has(desert_guide, "LikeBiome")).is_false()
	assert_bool(absf(float(desert_guide.get("price", 0.0)) - 1.01) < 0.005).override_failure_message(
		"Guide in Desert expected 1.01, got %s" % str(desert_guide.get("price"))).is_true()

	# Truffle likes Glowing Mushroom biome (project BiomeDetector name "Mushroom").
	await _build_patch(world, tool, patch_center, "MushroomGrass", 2)
	await get_tree().process_frame
	assert_str(str(world.CurrentPlayerBiomeKey())).is_equal("Mushroom")
	_park_all_npcs(player)
	_stage_npc(truffle, player.global_position + Vector3(1.0, 0.0, 0.0))
	var truffle_mood: Dictionary = world.GetNpcHappinessInfo("Truffle")
	assert_bool(_mood_has(truffle_mood, "LikeBiome")).is_true()
	assert_bool(absf(float(truffle_mood.get("price", 0.0)) - 0.89) < 0.005).override_failure_message(
		"Truffle in Mushroom biome expected 0.89, got %s" % str(truffle_mood.get("price"))).is_true()

	await Helper.dispose_world(self, world)

func test_pylon_families_biomes_and_teleport_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs(player)
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())

	# 1. All 11 items, icons, localized names, map styles and 3D models.
	var styles := {}
	for family in PYLON_FAMILIES:
		var item_id := str(PYLON_ITEMS[family])
		assert_bool(ResourceLoader.exists("res://resources/images/Item_%d.png" % [int(_item_number(item_id))])).is_true()
		var name_key := "Items.ItemName." + item_id
		assert_bool(str(TranslationServer.translate(name_key)) != name_key).override_failure_message(
			"Missing pylon item name for " + item_id).is_true()
		player.GiveItem(item_id, 1)
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(1)
		var style := int(world.PylonMapStyle(family))
		assert_bool(style >= 0 and style <= 10).is_true()
		styles[style] = true
		assert_bool(bool(world.PylonRequiresNpcs(family))).is_equal(family != "Victory")
	assert_int(styles.size()).is_equal(11)
	player.ClearMainInventory()

	var models := []
	for i in range(PYLON_FAMILIES.size()):
		var family := str(PYLON_FAMILIES[i])
		var pylon = load("res://src/PlacedPylon.cs").new()
		pylon.PylonType = family
		_set_pylon_cell_safe(world, pylon, base + Vector3i(i * 2 - 10, 30, 6))
		world.add_child(pylon)
		await get_tree().process_frame
		assert_object(pylon.get_node_or_null("PylonModel/PylonCrystalPivot")).override_failure_message(
			"Missing 3D crystal pivot for " + family).is_not_null()
		assert_bool(str(pylon.DisplayName) == str(TranslationServer.translate("Items.ItemName." + str(PYLON_ITEMS[family])))).is_true()
		models.append(pylon)
	assert_int(get_tree().get_nodes_in_group("placed_pylon").size()).is_equal(11)
	for pylon in models:
		pylon.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("placed_pylon").size()).is_equal(0)

	# 2. Biome detection and AcceptsBiome for all 11 families.
	var probe = load("res://src/PlacedPylon.cs").new()
	probe.PylonType = "Purity"
	_set_pylon_cell_safe(world, probe, base + Vector3i(0, 24, -60))
	world.add_child(probe)
	await get_tree().process_frame
	var forest_cell := base + Vector3i(0, 24, -60)
	await _build_patch(world, tool, base + Vector3i(-80, 24, 0), "JungleGrass", 2)
	await _build_patch(world, tool, base + Vector3i(-40, 24, 0), "Snow", 3)
	await _build_patch(world, tool, base + Vector3i(0, 24, 0), "Sand", 2)
	await _build_patch(world, tool, base + Vector3i(40, 24, 0), "Pearlstone", 2)
	await _build_patch(world, tool, base + Vector3i(80, 24, 0), "MushroomGrass", 2)
	await _build_patch(world, tool, base + Vector3i(-40, 24, 44), "ShimmerBlock", 2)
	var jungle_cell := base + Vector3i(-80, 24, 0)
	var snow_cell := base + Vector3i(-40, 24, 0)
	var desert_cell := base + Vector3i(0, 24, 0)
	var hallow_cell := base + Vector3i(40, 24, 0)
	var mushroom_cell := base + Vector3i(80, 24, 0)
	var shimmer_cell := base + Vector3i(-40, 24, 44)
	assert_str(str(world.PylonBiomeAt(forest_cell))).is_equal("Forest")
	assert_str(str(world.PylonBiomeAt(jungle_cell))).is_equal("Jungle")
	assert_str(str(world.PylonBiomeAt(snow_cell))).is_equal("Snow")
	assert_str(str(world.PylonBiomeAt(desert_cell))).is_equal("Desert")
	assert_str(str(world.PylonBiomeAt(hallow_cell))).is_equal("Hallow")
	assert_str(str(world.PylonBiomeAt(mushroom_cell))).is_equal("Mushroom")
	assert_str(str(world.PylonBiomeAt(shimmer_cell))).is_equal("Aether")

	var checks := [
		["Purity", forest_cell, true],
		["Purity", jungle_cell, false],
		["Purity", desert_cell, false],
		["Jungle", jungle_cell, true],
		["Jungle", forest_cell, false],
		["Snow", snow_cell, true],
		["Snow", forest_cell, false],
		["Desert", desert_cell, true],
		["Desert", forest_cell, false],
		["Hallow", hallow_cell, true],
		["Hallow", jungle_cell, false],
		["Mushroom", mushroom_cell, true],
		["Mushroom", forest_cell, false],
		["Shimmer", shimmer_cell, true],
		["Shimmer", forest_cell, false],
		["Victory", desert_cell, true],
		["Victory", Vector3i(160, 10, 0), true],
		["Underground", Vector3i(base.x, 45, base.z), true],
		["Underground", Vector3i(base.x, 60, base.z), false],
		["Ocean", Vector3i(160, 45, 0), true],
		["Ocean", Vector3i(-160, 45, 0), true],
		["Ocean", Vector3i(base.x, 45, base.z), false],
		["Ocean", Vector3i(160, 60, 0), false],
		["Ocean", Vector3i(160, 10, 0), false],
		["Underworld", Vector3i(base.x, int(world.HellFortFloorY) + 1, base.z), true],
		["Underworld", Vector3i(base.x, 0, base.z), false],
	]
	for entry in checks:
		probe.PylonType = str(entry[0])
		probe.VoxelPos = entry[1]
		var accepted: bool = bool(world.PylonAcceptsBiome(probe))
		assert_bool(accepted).override_failure_message(
			"Pylon %s at %s expected %s, got %s (biome %s)" % [
				str(entry[0]), str(entry[1]), str(entry[2]), str(accepted),
				str(world.PylonBiomeAt(entry[1]))]).is_equal(bool(entry[2]))
	# Purity also requires the surface level and rejects ocean band cells.
	probe.PylonType = "Purity"
	probe.VoxelPos = Vector3i(base.x, 45, base.z)
	assert_bool(bool(world.PylonAcceptsBiome(probe))).is_false()
	probe.VoxelPos = Vector3i(160, 45, 0)
	assert_bool(bool(world.PylonAcceptsBiome(probe))).is_false()
	probe.queue_free()
	await get_tree().process_frame

	# 3. Placing all 11 pylon families through the shared item action; duplicates rejected.
	var placed_cells := {}
	var pylon_floor := int(world.GetBlockModel("Stone"))
	for i in range(PYLON_FAMILIES.size()):
		var family := str(PYLON_FAMILIES[i])
		var cell := base + Vector3i(-24 + i * 3, 32, -12)
		var guard := 0
		while int(world.GetVoxelModel(cell)) != 0 and guard < 20:
			cell.y += 1
			guard += 1
		tool.set_voxel(cell + Vector3i.DOWN, pylon_floor)
		player.GiveItem(str(PYLON_ITEMS[family]), 1)
		assert_bool(player.SelectItemById(str(PYLON_ITEMS[family]))).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Could not place pylon " + family).is_true()
		placed_cells[family] = cell
	assert_int(get_tree().get_nodes_in_group("placed_pylon").size()).is_equal(11)
	player.GiveItem("TeleportationPylonPurity", 1)
	player.SelectItemById("TeleportationPylonPurity")
	for dup_cell in [base + Vector3i(30, 34, -12), base + Vector3i(-30, 34, 12)]:
		assert_bool(player.PlaceSelectedBlockAt(dup_cell)).is_false()
	for node in get_tree().get_nodes_in_group("placed_pylon"):
		node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("placed_pylon").size()).is_equal(0)
	player.ClearMainInventory()

	# 4. Vanilla teleport validation branches (kept near the loaded biome patches).
	var source_cell := base + Vector3i(-20, 24, -30)
	var victory_cell := base + Vector3i(20, 24, -20)
	var temple_cell := Vector3i(int(world.TempleCenterX), int(world.TempleTopY) - 25, int(world.TempleCenterZ))
	var source = load("res://src/PlacedPylon.cs").new()
	source.PylonType = "Purity"
	world.add_child(source)
	_set_pylon_cell(world, source, source_cell)
	var dest_victory = load("res://src/PlacedPylon.cs").new()
	dest_victory.PylonType = "Victory"
	world.add_child(dest_victory)
	_set_pylon_cell(world, dest_victory, victory_cell)
	var dest_hallow = load("res://src/PlacedPylon.cs").new()
	dest_hallow.PylonType = "Hallow"
	world.add_child(dest_hallow)
	_set_pylon_cell(world, dest_hallow, hallow_cell)
	var dest_temple = load("res://src/PlacedPylon.cs").new()
	dest_temple.PylonType = "Victory"
	world.add_child(dest_temple)
	_set_pylon_cell(world, dest_temple, temple_cell)
	await get_tree().process_frame
	assert_bool(bool(world.PylonAcceptsBiome(source))).override_failure_message(
		"Validation source Purity pylon rejected at %s (biome %s)" % [
			str(source_cell), str(world.PylonBiomeAt(source_cell))]).is_true()

	var guide := _find_npc("Guide")
	var merchant := _find_npc("Merchant")
	var nurse := _find_npc("Nurse")
	var dryad := _find_npc("Dryad")
	var far := player.global_position + Vector3(400.0, 0.0, 400.0)
	_stage_npc(guide, source.global_position + Vector3(1.0, 0.0, 0.0))
	_stage_npc(merchant, source.global_position + Vector3(-1.0, 0.0, 0.0))
	player.global_position = source.global_position + Vector3(0.0, 1.2, 0.0)
	await get_tree().process_frame

	# Victory needs no residents/biome; the nearby Purity source is valid.
	assert_bool(ui.TryTeleportToPylon(dest_victory)).override_failure_message(
		"Victory pylon teleport failed: %s" % str(ui.LastPylonErrorKey)).is_true()
	assert_str(str(ui.LastPylonErrorKey)).is_equal("")
	assert_bool(player.global_position.distance_to(dest_victory.global_position + Vector3.UP * 1.1) < 0.5).is_true()
	player.global_position = source.global_position + Vector3(0.0, 1.2, 0.0)
	await get_tree().process_frame

	# Destination NPC requirement: temporarily unhoused so the destination has 0 residents.
	guide.HasMovedIn = false
	merchant.HasMovedIn = false
	assert_bool(ui.TryTeleportToPylon(dest_hallow)).is_false()
	assert_str(str(ui.LastPylonErrorKey)).is_equal("Main.Net.CannotTeleportToPylonBecauseNotEnoughNPCs")
	_stage_npc(guide, source.global_position + Vector3(1.0, 0.0, 0.0))
	_stage_npc(merchant, source.global_position + Vector3(-1.0, 0.0, 0.0))
	_stage_npc(nurse, dest_hallow.global_position + Vector3(1.0, 0.0, 0.0))
	_stage_npc(dryad, dest_hallow.global_position + Vector3(-1.0, 0.0, 0.0))
	# Hallow pylon in Forest biome fails the destination biome check.
	var dest_hallow_saved_cell: Vector3i = dest_hallow.VoxelPos
	dest_hallow.VoxelPos = forest_cell
	assert_bool(ui.TryTeleportToPylon(dest_hallow)).is_false()
	assert_str(str(ui.LastPylonErrorKey)).is_equal(
		"Main.Net.CannotTeleportToPylonBecauseNotMeetingBiomeRequirements")
	dest_hallow.VoxelPos = dest_hallow_saved_cell
	# Rebuild the Hallow patch if chunk streaming dropped the test edit after teleporting.
	if str(world.PylonBiomeAt(hallow_cell)) != "Hallow":
		await _build_patch(world, tool, hallow_cell, "Pearlstone", 2)
	assert_bool(ui.TryTeleportToPylon(dest_hallow)).override_failure_message(
		"Hallow pylon destination rejected: %s (biome %s)" % [
			str(ui.LastPylonErrorKey), str(world.PylonBiomeAt(hallow_cell))]).is_true()
	assert_bool(player.global_position.distance_to(dest_hallow.global_position + Vector3.UP * 1.1) < 0.5).is_true()
	player.global_position = source.global_position + Vector3(0.0, 1.2, 0.0)
	await get_tree().process_frame

	# Current pylon NPC requirement and biome check.
	_park_all_npcs(player)
	await get_tree().process_frame
	assert_bool(ui.TryTeleportToPylon(dest_victory)).is_false()
	assert_str(str(ui.LastPylonErrorKey)).is_equal(
		"Main.Net.CannotTeleportToPylonBecauseNotEnoughNPCsAtCurrentPylon")
	_stage_npc(guide, source.global_position + Vector3(1.0, 0.0, 0.0))
	_stage_npc(merchant, source.global_position + Vector3(-1.0, 0.0, 0.0))
	var saved_source_cell: Vector3i = source.VoxelPos
	source.VoxelPos = desert_cell
	assert_bool(ui.TryTeleportToPylon(dest_victory)).is_false()
	assert_str(str(ui.LastPylonErrorKey)).is_equal(
		"Main.Net.CannotTeleportToPylonBecauseNotMeetingBiomeRequirements")
	source.VoxelPos = saved_source_cell

	# Not near any pylon.
	player.global_position = source.global_position + Vector3(500.0, 0.0, 500.0)
	await get_tree().process_frame
	assert_bool(ui.TryTeleportToPylon(dest_victory)).is_false()
	assert_str(str(ui.LastPylonErrorKey)).is_equal(
		"Main.Net.CannotTeleportToPylonBecausePlayerIsNotNearAPylon")

	# Lihzahrd Temple early-access restriction until Plantera is defeated.
	player.global_position = source.global_position + Vector3(0.0, 1.2, 0.0)
	await get_tree().process_frame
	assert_bool(ui.TryTeleportToPylon(dest_temple)).is_false()
	assert_str(str(ui.LastPylonErrorKey)).is_equal(
		"Main.Net.CannotTeleportToPylonBecauseAccessingLihzahrdTempleEarly")
	world.MarkBossDefeated("Plantera")
	assert_bool(ui.TryTeleportToPylon(dest_temple)).override_failure_message(
		"Temple pylon should work after Plantera: %s" % str(ui.LastPylonErrorKey)).is_true()
	assert_str(str(ui.LastPylonErrorKey)).is_equal("")

	await Helper.dispose_world(self, world)

func _item_number(item_id: String) -> int:
	match item_id:
		"TeleportationPylonPurity": return 4876
		"TeleportationPylonJungle": return 4875
		"TeleportationPylonHallow": return 4916
		"TeleportationPylonUnderground": return 4917
		"TeleportationPylonOcean": return 4918
		"TeleportationPylonDesert": return 4919
		"TeleportationPylonSnow": return 4920
		"TeleportationPylonMushroom": return 4921
		"TeleportationPylonVictory": return 4951
		"TeleportationPylonUnderworld": return 5652
		"TeleportationPylonShimmer": return 5653
	return 0

func _set_pylon_cell_safe(world: Node, pylon: Node, cell: Vector3i) -> void:
	pylon.VoxelPos = cell
	pylon.position = world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))
