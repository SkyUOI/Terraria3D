class_name TestWall
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Verifies background wall crafting, placement on solid voxel faces, visual registration,
# hammering removal, and real item-use placement via camera raycast.


func test_wall_crafting_placement_and_hammer_removal() -> void:
	var world := Helper.spawn_world(self)
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player to settle.").is_true()

	# 1. Vanilla-style wall crafting recipes
	player.GiveItem("Wood", 1)
	assert_bool(player.CraftItem("WoodWall")).is_true()
	assert_int(player.CountInventoryItem("WoodWall")).is_equal(4)
	player.GiveItem("StoneBlock", 1)
	assert_bool(player.CraftItem("StoneWall")).is_true()
	assert_int(player.CountInventoryItem("StoneWall")).is_equal(4)

	# 2. Locate the solid ground voxel below the player.
	var base := Vector3i((player.global_position / 0.5).floor())
	var ground := Vector3i(99999, 99999, 99999)
	for dy in range(1, 12):
		var c := Vector3i(base.x, base.y - dy, base.z)
		if world.GetVoxelModel(c) != 0:
			ground = c
			break
	assert_int(ground.x).override_failure_message("Could not find solid ground voxel below player.").is_less(9000)

	var walls = world.Walls
	var before: int = walls.WallCount
	assert_bool(walls.PlaceWall(ground, Vector3i.UP, "WoodWall")).is_true()
	assert_int(walls.WallCount).is_equal(before + 1)
	assert_str(walls.GetWallId(ground, Vector3i.UP)).is_equal("WoodWall")
	assert_bool(walls.HasWall(ground, Vector3i.UP)).is_true()
	assert_bool(walls.PlaceWall(ground, Vector3i.UP, "WoodWall")).is_false()
	assert_int(get_tree().get_nodes_in_group("placed_wall").size()).is_greater_equal(1)

	# 3. Hammer removes the wall face.
	assert_bool(walls.RemoveWall(ground, Vector3i.UP)).is_true()
	assert_bool(walls.HasWall(ground, Vector3i.UP)).is_false()
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	assert_bool(walls.PlaceWall(ground, Vector3i.UP, "StoneWall")).is_true()
	# WoodenHammer deals int(25 * 1.5) = 37 PickWall damage per hit -> 3 hits to 100.
	assert_bool(player.RemoveWallWithHammer(ground, Vector3i.UP)).is_false()
	assert_bool(player.RemoveWallWithHammer(ground, Vector3i.UP)).is_false()
	assert_bool(player.RemoveWallWithHammer(ground, Vector3i.UP)).is_true()
	assert_bool(walls.HasWall(ground, Vector3i.UP)).is_false()

	# 4. Real item-use path: aim straight down and use a WoodWall item.
	var cam: Camera3D = get_tree().root.get_camera_3d()
	var saved_rot := cam.rotation_degrees
	cam.rotation_degrees = Vector3(-88.0, 0.0, 0.0)
	await get_tree().physics_frame
	var wall_count_before: int = walls.WallCount
	var walls_in_inv_before: int = player.CountInventoryItem("WoodWall")
	player.SelectItemById("WoodWall")
	player.UseSelectedItem()
	cam.rotation_degrees = saved_rot
	assert_int(walls.WallCount).is_greater(wall_count_before)
	assert_int(player.CountInventoryItem("WoodWall")).is_equal(walls_in_inv_before - 1)

	await Helper.dispose_world(self, world)
