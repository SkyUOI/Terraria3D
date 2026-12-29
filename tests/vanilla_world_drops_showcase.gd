extends SceneTree

# Rendered showcase for vanilla 1.4.8.5 dropped-item parity:
# 1. Mines Stone/Dirt blocks and chops a tree -> captures visible 3D world drops on the terrain.
# 2. Throws an item with DropSelectedItem -> captures the thrown drop in front of the player.
# 3. Lets magnetic pull collect nearby drops into the player's hotbar -> captures updated HUD.

func _initialize() -> void:
	run.call_deferred()

func _count_drops(item_id: String = "") -> int:
	var n := 0
	for node in get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			if item_id.is_empty() or str(node.ItemId) == item_id:
				n += 1
	return n

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player = world.Player
	for _i in 900:
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(660.0)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	await create_timer(0.2).timeout

	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var stage := base + Vector3i(0, 0, -6)
	# Clear a small flat stone stage right in front of the player.
	for x in range(-4, 5):
		for z in range(-4, 3):
			tool.set_voxel(stage + Vector3i(x, -1, z), int(world.GetBlockModel("Grass")))
			for y in range(0, 7):
				tool.set_voxel(stage + Vector3i(x, y, z), 0)
	# Place a Stone block, CopperOre block, and small 4-high tree on the stage.
	var stone_cell := stage + Vector3i(-2, 0, 0)
	var ore_cell := stage + Vector3i(-1, 0, 0)
	var tree_cell := stage + Vector3i(1, 0, 0)
	tool.set_voxel(stone_cell, int(world.GetBlockModel("Stone")))
	tool.set_voxel(ore_cell, int(world.GetBlockModel("CopperOre")))
	for dy in range(4):
		tool.set_voxel(tree_cell + Vector3i(0, dy, 0), int(world.GetBlockModel("Trunk")))
	tool.set_voxel(tree_cell + Vector3i(1, 3, 0), int(world.GetBlockModel("Leaves")))
	tool.set_voxel(tree_cell + Vector3i(-1, 3, 0), int(world.GetBlockModel("Leaves")))
	tool = null
	await create_timer(0.2).timeout

	# Aim the player's camera toward the stage.
	var stage_world: Vector3 = world.Terrain.to_global(Vector3(stage) + Vector3(0.5, 0.5, 0.5))
	var cam: Camera3D = player.get_node("FollowPlayer")
	cam.look_at(stage_world, Vector3.UP)
	await create_timer(0.15).timeout

	# Mine Stone & CopperOre and chop the tree -> world drops pop onto the stage.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.GiveItem("CopperAxe", 1)
	player.GiveItem("Torch", 15)
	player.SelectItemById("Picksaw")
	player.HitVoxelWithTool(stone_cell, "Picksaw")
	player.HitVoxelWithTool(ore_cell, "Picksaw")
	player.MineVoxelAt(tree_cell, true)

	# Also throw the Torch stack with vanilla DropSelectedItem (T key behavior).
	player.SelectItemById("Torch")
	player.DropSelectedItem()

	await create_timer(0.65).timeout
	await RenderingServer.frame_post_draw
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	root.get_texture().get_image().save_png(out_dir.path_join("01_world_drops_after_mine_chop_throw.png"))

	var drops_before_walk := _count_drops()
	var inv_stone_before := int(player.CountInventoryItem("StoneBlock"))
	var inv_wood_before := int(player.CountInventoryItem("Wood"))

	# Walk player over to the stage so magnetic pull collects the mined/chopped drops.
	player.global_position = stage_world + Vector3(-0.4, 0.4, 0.2)
	await create_timer(0.6).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir.path_join("02_after_pickup_in_hotbar.png"))

	var inv_stone_after := int(player.CountInventoryItem("StoneBlock"))
	var inv_ore_after := int(player.CountInventoryItem("CopperOre"))
	var inv_wood_after := int(player.CountInventoryItem("Wood"))
	if drops_before_walk < 4 or inv_stone_before != 0 or inv_wood_before != 0 or inv_stone_after < 1 or inv_ore_after < 1 or inv_wood_after < 4:
		push_error("Vanilla world drop showcase check failed: drops=%d stone=%d->%d ore=%d wood=%d->%d" % [
			drops_before_walk, inv_stone_before, inv_stone_after, inv_ore_after, inv_wood_before, inv_wood_after])
		quit(1)
		return
	print("vanilla world drops showcase passed (drops=%d, picked stone=%d ore=%d wood=%d)" % [
		drops_before_walk, inv_stone_after, inv_ore_after, inv_wood_after])
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
