extends SceneTree

# Verifies background wall crafting, placement on solid voxel faces, visual registration,
# hammering removal, and real item-use placement via camera raycast.

var player: CharacterBody3D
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
	player = world.get_node("Player")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 20000:
		fail("Timed out waiting for player to settle.")
	return false

func run_checks():
	# 1. Vanilla-style wall crafting recipes
	player.GiveItem("Wood", 1)
	if not player.CraftItem("WoodWall") or player.CountInventoryItem("WoodWall") != 4:
		return fail("Wood 1 -> WoodWall 4 recipe failed.")
	player.GiveItem("StoneBlock", 1)
	if not player.CraftItem("StoneWall") or player.CountInventoryItem("StoneWall") != 4:
		return fail("StoneBlock 1 -> StoneWall 4 recipe failed.")

	# 2. Locate the solid ground voxel below the player.
	var base := Vector3i((player.global_position / 0.5).floor())
	var ground := Vector3i(99999, 99999, 99999)
	for dy in range(1, 12):
		var c := Vector3i(base.x, base.y - dy, base.z)
		if current_scene.GetVoxelModel(c) != 0:
			ground = c
			break
	if ground.x > 9000:
		return fail("Could not find solid ground voxel below player.")
	var walls = current_scene.Walls
	var before: int = walls.WallCount
	if not walls.PlaceWall(ground, Vector3i.UP, "WoodWall"):
		return fail("WallSystem.PlaceWall failed on ground face.")
	if walls.WallCount != before + 1 or walls.GetWallId(ground, Vector3i.UP) != "WoodWall":
		return fail("Wall was not registered properly.")
	if not walls.HasWall(ground, Vector3i.UP):
		return fail("HasWall returned false after placement.")
	if walls.PlaceWall(ground, Vector3i.UP, "WoodWall"):
		return fail("Duplicate wall placement must be rejected.")
	if get_nodes_in_group("placed_wall").size() < 1:
		return fail("Wall visual node missing from placed_wall group.")

	# 3. Hammer removes the wall face.
	if not walls.RemoveWall(ground, Vector3i.UP) or walls.HasWall(ground, Vector3i.UP):
		return fail("WallSystem.RemoveWall failed.")
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	if not walls.PlaceWall(ground, Vector3i.UP, "StoneWall"):
		return fail("Could not replace wall with StoneWall.")
	if player.RemoveWallWithHammer(ground, Vector3i.UP):
		return fail("WoodenHammer should accumulate PickWall damage before breaking.")
	if player.RemoveWallWithHammer(ground, Vector3i.UP):
		return fail("WoodenHammer should need three hits (37 + 37 + 37 >= 100).")
	if not player.RemoveWallWithHammer(ground, Vector3i.UP):
		return fail("WoodenHammer failed to break the wall face on the third strike.")
	if walls.HasWall(ground, Vector3i.UP):
		return fail("Wall still exists after hammer removal.")

	# 4. Real item-use path: aim straight down and use a WoodWall item.
	var cam: Camera3D = root.get_camera_3d()
	var saved_rot := cam.rotation_degrees
	cam.rotation_degrees = Vector3(-88.0, 0.0, 0.0)
	await physics_frame
	var wall_count_before: int = walls.WallCount
	var walls_in_inv_before: int = player.CountInventoryItem("WoodWall")
	player.SelectItemById("WoodWall")
	player.UseSelectedItem()
	cam.rotation_degrees = saved_rot
	if walls.WallCount <= wall_count_before:
		return fail("Using WoodWall item did not place a background wall.")
	if player.CountInventoryItem("WoodWall") != walls_in_inv_before - 1:
		return fail("Using WoodWall did not consume one item.")

	print("Background wall placement, hammer removal, and crafting passed!")
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func fail(reason: String):
	push_error("WALL_FAIL: " + reason)
	quit(1)
