extends SceneTree

# Regression smoke for FURNITURE-GRID-ALIGNMENT:
# Statues, vases, candelabras, lamps, stations, chests and DefendersForge must
# occupy vanilla grid footprints with bottom support, reject overlapping or
# floating placement without consuming the item, and stay axis-aligned.

const SUPPORTED := [
	["ArmorStatue", Vector2i(2, 3)],
	["GreenDungeonVase", Vector2i(2, 3)],
	["AetheriumCandelabra", Vector2i(2, 2)],
	["AshWoodLamp", Vector2i(1, 3)],
]

var player: CharacterBody3D
var world: Node
var terrain: VoxelTerrain
var tool: VoxelTool
var stone_model := 0
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup() -> void:
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	terrain = world.get_node("Terrarin")
	player = world.get_node("Player")

func _physics_process(_delta: float) -> bool:
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 20000:
		return fail("Timed out waiting for player to settle.")
	return false

func fail(reason: String) -> bool:
	push_error("FURNITURE_PLACEMENT_ALIGNMENT_FAIL: " + reason)
	quit(1)
	return false

func _clear_box(center: Vector3i) -> void:
	for x in range(-2, 6):
		for y in range(-4, 7):
			for z in range(-2, 4):
				tool.set_voxel(center + Vector3i(x, y, z), 0)

func _stone(cell: Vector3i) -> void:
	tool.set_voxel(cell, stone_model)

func _select(item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return bool(player.SelectItemById(item_id))

func _place(item_id: String, cell: Vector3i) -> bool:
	if not _select(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))

func _count(item_id: String) -> int:
	return int(player.CountInventoryItem(item_id))

func _last_furniture(item_id: String, anchor: Vector3i) -> Node:
	for node in get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.FurnitureId) == item_id and node.VoxelPos == anchor:
			return node
	return null

func _assert_floor_item(item_id: String, anchor: Vector3i, cells: Vector2i, label: String) -> bool:
	var node = _last_furniture(item_id, anchor)
	if node == null:
		return fail("%s: node missing for %s" % [label, item_id])
	if node.ModelCells != cells:
		return fail("%s: %s ModelCells=%s expected=%s" % [label, item_id, str(node.ModelCells), str(cells)])
	if node.VoxelPos != anchor:
		return fail("%s: %s VoxelPos=%s expected=%s" % [label, item_id, str(node.VoxelPos), str(anchor)])
	var local: Vector3 = terrain.to_local(node.global_position)
	var expected_x: float = float(anchor.x) + (1.0 if cells.x % 2 == 0 else 0.5)
	if absf(local.x - expected_x) > 0.001 or absf(local.z - (float(anchor.z) + 0.5)) > 0.001:
		return fail("%s: %s visual not grid-aligned local=%s expectedX=%f" % [label, item_id, str(local), expected_x])
	if absf(node.rotation.y) > 0.001:
		return fail("%s: %s rotation.y=%f must be axis-aligned" % [label, item_id, node.rotation.y])
	return true

func _test_footprint_item(item_id: String, cells: Vector2i, lane: Vector3i, label: String) -> bool:
	_clear_box(lane)
	# 1) Floating placement must fail and keep the item.
	if _place(item_id, lane):
		return fail("%s: %s was allowed to float without support" % [label, item_id])
	if _count(item_id) != 1:
		return fail("%s: %s consumed item on floating reject" % [label, item_id])
	if _last_furniture(item_id, lane) != null:
		return fail("%s: %s spawned despite floating reject" % [label, item_id])

	# 2) Support under only part of the bottom row must fail.
	_stone(lane + Vector3i(0, -1, 0))
	if cells.x > 1 and _place(item_id, lane):
		return fail("%s: %s accepted partial footprint support" % [label, item_id])
	if cells.x > 1 and _count(item_id) != 1:
		return fail("%s: %s consumed item on partial-support reject" % [label, item_id])
	if cells.x > 1 and _last_furniture(item_id, lane) != null:
		return fail("%s: %s spawned despite partial-support reject" % [label, item_id])

	# Full support row.
	for x in range(cells.x):
		_stone(lane + Vector3i(x, -1, 0))

	# 3) A blocked cell inside the upper footprint must fail.
	_stone(lane + Vector3i(0, cells.y - 1, 0))
	if _place(item_id, lane):
		return fail("%s: %s accepted blocked footprint cell" % [label, item_id])
	if _count(item_id) != 1:
		return fail("%s: %s consumed item on blocked-footprint reject" % [label, item_id])
	tool.set_voxel(lane + Vector3i(0, cells.y - 1, 0), 0)

	# 4) Valid grid placement succeeds and aligns to the cell seam/center.
	if not _place(item_id, lane):
		return fail("%s: %s rejected valid supported grid placement" % [label, item_id])
	if _count(item_id) != 0:
		return fail("%s: %s did not consume item on successful placement" % [label, item_id])
	return _assert_floor_item(item_id, lane, cells, label)

func _test_overlap(lane: Vector3i) -> bool:
	# Existing 2x3 statue footprint blocks a second placement whose anchor
	# overlaps the right column, and blocks a different item's footprint.
	_clear_box(lane)
	for x in range(2):
		_stone(lane + Vector3i(x, -1, 0))
	if not _place("ArmorStatue", lane):
		return fail("overlap: baseline statue placement failed")
	# Same footprint shifted one cell right overlaps column 2.
	if _place("ArmorStatue", lane + Vector3i(1, 0, 0)):
		return fail("overlap: overlapping statue placement allowed")
	if _count("ArmorStatue") != 1:
		return fail("overlap: item consumed on overlapping reject")
	# A narrow item whose footprint lies inside the statue footprint must fail.
	if _place("AshWoodLamp", lane + Vector3i(0, 0, 0)):
		return fail("overlap: lamp placed inside statue cell")
	if _count("AshWoodLamp") != 1:
		return fail("overlap: lamp consumed on overlapping reject")
	# Adjacent non-overlapping placement succeeds.
	for x in range(2, 4):
		_stone(lane + Vector3i(x, -1, 0))
	if not _place("ArmorStatue", lane + Vector3i(2, 0, 0)):
		return fail("overlap: adjacent statue placement rejected")
	return true

func _test_station_placement(lane: Vector3i) -> bool:
	_clear_box(lane)
	# WorkBench (vanilla 2x1) must require support and reject cramped upper cells.
	if _place("WorkBench", lane):
		return fail("station: WorkBench allowed without floor support")
	if _count("WorkBench") != 1:
		return fail("station: WorkBench consumed on floating reject")
	var bench = _last_station("WorkBench", lane)
	if bench != null:
		return fail("station: WorkBench spawned without support")
	for x in range(2):
		_stone(lane + Vector3i(x, -1, 0))
	if not _place("WorkBench", lane):
		return fail("station: supported WorkBench placement rejected")
	if _count("WorkBench") != 0:
		return fail("station: WorkBench not consumed")
	bench = _last_station("WorkBench", lane)
	if bench == null:
		return fail("station: WorkBench missing after valid placement")
	var local: Vector3 = terrain.to_local(bench.global_position)
	if absf(local.x - (float(lane.x) + 1.0)) > 0.001:
		return fail("station: WorkBench center not aligned to 2-cell seam local=%s" % str(local))
	if absf(bench.rotation.y) > 0.001:
		return fail("station: WorkBench yaw=%f not grid-aligned" % bench.rotation.y)
	# Furnace (3x2) requires floor under all three bottom cells.
	var furnace_lane := lane + Vector3i(10, 0, 0)
	_clear_box(furnace_lane)
	_stone(furnace_lane + Vector3i(-1, -1, 0))
	_stone(furnace_lane + Vector3i(0, -1, 0))
	if _place("Furnace", furnace_lane):
		return fail("station: Furnace accepted partial 3-wide support")
	if _count("Furnace") != 1:
		return fail("station: Furnace consumed on partial-support reject")
	_stone(furnace_lane + Vector3i(1, -1, 0))
	if not _place("Furnace", furnace_lane):
		return fail("station: supported Furnace placement rejected")
	return true

func _last_station(id: String, anchor: Vector3i) -> Node:
	for node in get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.StationId) == id and node.VoxelPos == anchor:
			return node
	return null

func _test_chests(lane: Vector3i) -> bool:
	_clear_box(lane)
	# Storage chest already requires 2x2 floor support and stays axis-aligned.
	if _place("IceChest", lane):
		return fail("chest: IceChest allowed without support")
	if _count("IceChest") != 1:
		return fail("chest: IceChest consumed on floating reject")
	for x in range(2):
		for z in range(2):
			_stone(lane + Vector3i(x, -1, z))
	if not _place("IceChest", lane):
		return fail("chest: supported IceChest placement rejected")
	var chest = _last_chest("IceChest", lane)
	if chest == null:
		return fail("chest: IceChest missing after valid placement")
	var local: Vector3 = terrain.to_local(chest.global_position)
	if absf(local.x - (float(lane.x) + 1.0)) > 0.001 or absf(local.z - (float(lane.z) + 1.0)) > 0.001:
		return fail("chest: IceChest not aligned to 2x2 cell seam local=%s" % str(local))
	if absf(chest.rotation.y) > 0.001:
		return fail("chest: IceChest yaw=%f not grid-aligned" % chest.rotation.y)

	# DefendersForge (vanilla 3x4) must reject floating/blocked and align centered.
	var forge_lane := lane + Vector3i(12, 0, 0)
	_clear_box(forge_lane)
	if _place("DefendersForge", forge_lane):
		return fail("chest: DefendersForge allowed without support")
	if _count("DefendersForge") != 1:
		return fail("chest: DefendersForge consumed on floating reject")
	for x in range(-1, 2):
		_stone(forge_lane + Vector3i(x, -1, 0))
	# Block one upper footprint cell of the 3x4 area.
	_stone(forge_lane + Vector3i(1, 3, 0))
	if _place("DefendersForge", forge_lane):
		return fail("chest: DefendersForge accepted blocked footprint")
	if _count("DefendersForge") != 1:
		return fail("chest: DefendersForge consumed on blocked reject")
	tool.set_voxel(forge_lane + Vector3i(1, 3, 0), 0)
	if not _place("DefendersForge", forge_lane):
		return fail("chest: supported DefendersForge placement rejected")
	var forge = _last_chest("DefendersForge", forge_lane)
	if forge == null:
		return fail("chest: DefendersForge node missing")
	local = terrain.to_local(forge.global_position)
	if absf(local.x - (float(forge_lane.x) + 0.5)) > 0.001:
		return fail("chest: DefendersForge not centered/aligned local=%s" % str(local))
	if absf(forge.rotation.y) > 0.001:
		return fail("chest: DefendersForge yaw=%f not grid-aligned" % forge.rotation.y)
	return true

func _last_chest(key: String, anchor: Vector3i) -> Node:
	for node in get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ChestKey) == key and node.VoxelPos == anchor:
			return node
	return null

func run_checks() -> void:
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	current_scene = world
	await process_frame
	await process_frame
	tool = terrain.get_voxel_tool()
	stone_model = int(world.GetBlockModel("Stone"))
	if stone_model <= 0:
		fail("Stone block model missing")
		return
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(8, 12, 8)

	var index := 0
	for entry in SUPPORTED:
		if not _test_footprint_item(str(entry[0]), entry[1], base + Vector3i(index * 12, 0, 0), "footprint"):
			return
		index += 1
	if not _test_overlap(base + Vector3i(index * 12, 0, 0)):
		return
	index += 1
	if not _test_station_placement(base + Vector3i(index * 12, 0, 0)):
		return
	index += 1
	if not _test_chests(base + Vector3i(index * 12, 0, 0)):
		return

	print("Furniture placement alignment smoke test passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)
