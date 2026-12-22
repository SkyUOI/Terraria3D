extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# ART-WEAPONS-TOOLS-3D-BATCH: weapon/tool first-person held viewmodel uses the installed
# voxel ArrayMesh from src/items/models instead of the old 2D icon quad.
func test_weapon_and_tool_held_voxel_models():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	player.set_physics_process(false)
	var ids := [
		"CopperPickaxe", "CopperAxe", "IronHammer", "CopperShortsword",
		"CopperBow", "Minishark", "LastPrism", "TerraBlade", "Zenith", "NebulaArcanum",
	]
	for id in ids:
		player.ClearMainInventory()
		player.GiveItem(id,1)
		assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(player.HeldItemUsesVoxelModel).override_failure_message(id).is_true()
		assert_bool(player.HeldItemViewModelVisible).override_failure_message(id).is_true()
		var path := str(player.HeldItemViewModelMeshPath)
		assert_str(path).override_failure_message(id+" mesh path="+path).ends_with("/"+id+".res")
		var node = player.find_child("HeldItemViewModel",true,false) as MeshInstance3D
		assert_object(node).override_failure_message(id).is_not_null()
		if node != null:
			assert_bool(node.mesh is ArrayMesh).override_failure_message(id).is_true()
			assert_bool(node.scale.x > 0.001 and node.scale.x < 0.2).override_failure_message(id).is_true()
			assert_bool(node.get_aabb().size.length() * node.scale.x > 0.1).override_failure_message(id).is_true()

	# Non-weapon/tool items keep the legacy icon billboard fallback.
	player.ClearMainInventory()
	player.GiveItem("DirtBlock",1)
	assert_bool(player.SelectItemById("DirtBlock")).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HeldItemUsesVoxelModel).is_false()
	var fallback = player.find_child("HeldItemViewModel",true,false) as MeshInstance3D
	assert_object(fallback).is_not_null()
	if fallback != null:
		assert_bool(fallback.mesh is QuadMesh).is_true()
		assert_bool(fallback.scale.is_equal_approx(Vector3.ONE)).is_true()

	# Third-person hides the first-person viewmodel and restores it on return.
	player.ClearMainInventory()
	player.GiveItem("TerraBlade",1)
	assert_bool(player.SelectItemById("TerraBlade")).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HeldItemViewModelVisible).is_true()
	player.SetThirdPersonView(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HeldItemViewModelVisible).is_false()
	player.SetThirdPersonView(false)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HeldItemViewModelVisible).is_true()
	assert_bool(player.HeldItemUsesVoxelModel).is_true()
	player.ClearMainInventory()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HeldItemViewModelVisible).is_false()
	await Helper.dispose_world(self,world)
