extends SceneTree

# Verifies block mining, block placement, and Terraria-style chained tree chopping.
var player: CharacterBody3D
var terrain: VoxelTerrain
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	terrain = world.get_node("Terrarin")
	player = world.get_node("Player")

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

func run_checks():
	var tool: VoxelTool = terrain.get_voxel_tool()
	var target := Vector3i(4, 50, 0)
	var before_id := tool.get_voxel(target)
	if before_id == 0:
		return fail("Expected solid ground voxel at %s before mining." % target)

	# 1. Mine block with pickaxe (isAxe = false)
	var mined: bool = player.MineVoxelAt(target, false)
	if not mined:
		return fail("MineVoxelAt returned false for solid ground.")
	if tool.get_voxel(target) != 0:
		return fail("Voxel was not cleared after mining.")

	# Vanilla Item.NewItem drops are physical DroppedItem nodes, not direct inventory adds.
	player.CollectAllWorldDropsForTest()
	if player.CountInventoryItem("DirtBlock") < 1:
		return fail("Expected DirtBlock in inventory after mining.")

	# 2. Select slot 3 (first empty slot after 3 starter tools) where DirtBlock was added, and place it back
	player.SelectHotbarSlot(3)
	var placed: bool = player.PlaceSelectedBlockAt(target)
	if not placed:
		return fail("PlaceSelectedBlockAt returned false.")
	if tool.get_voxel(target) == 0:
		return fail("Voxel remained empty after placement.")
	if player.CountInventoryItem("DirtBlock") != 0:
		return fail("Expected DirtBlock to be consumed after placement.")

	# 3. Build a 7-block test tree and chop it with axe (isAxe = true)
	var trunk_id: int = terrain.mesher.library.get_model_index_from_resource_name("trunk")
	var leaves_id: int = terrain.mesher.library.get_model_index_from_resource_name("leaves")
	var base := Vector3i(6, 51, 0)
	for dy in range(7):
		tool.set_voxel(base + Vector3i(0, dy, 0), trunk_id)
	tool.set_voxel(base + Vector3i(0, 7, 0), leaves_id)
	tool.set_voxel(base + Vector3i(1, 7, 0), leaves_id)

	var chopped: bool = player.MineVoxelAt(base, true)
	if not chopped:
		return fail("Chopping tree returned false.")
	if tool.get_voxel(base + Vector3i(0, 6, 0)) != 0 or tool.get_voxel(base + Vector3i(1, 7, 0)) != 0:
		return fail("Tree trunk or canopy was not cleared by chained chop.")
	player.CollectAllWorldDropsForTest()
	var wood_before: int = player.CountInventoryItem("Wood")
	if wood_before < 7:
		return fail("Expected at least 7 Wood after chopping 7-block trunk.")

	# 4. Craft a WoodenSword using the harvested Wood
	var crafted: bool = player.CraftItem("WoodenSword")
	if not crafted:
		return fail("Expected WoodenSword crafting to succeed with 7 Wood.")
	if player.CountInventoryItem("WoodenSword") < 1 or player.CountInventoryItem("Wood") != wood_before - 7:
		return fail("Unexpected inventory counts after crafting WoodenSword.")

	print("Mining, placing, chained tree chopping, and crafting smoke test passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("MINING_PLACING_FAIL: " + reason)
	quit(1)
