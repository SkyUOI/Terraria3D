class_name TestPortalSurfaces
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-13 Portal Gun:
# - Portal placement on hammered half blocks and slopes via actual terrain raycast,
#   with exact local surface points and surface normals (including diagonal slope normals).
# - Portals sit flush on the shaped surface, orient their quad to the surface normal, and
#   stay paired for teleportation with exit velocity along the slope normal.
# - Portal support validation includes the hammer shape: re-hammering the support block
#   invalidates/removes the portal instead of leaving it floating.


func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	player.Health = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	return [world, player]


func _stage_sky(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 26.0, -4.0)
	await get_tree().physics_frame
	await get_tree().process_frame
	var cam: Camera3D = get_tree().root.get_camera_3d()
	assert_object(cam).override_failure_message("Active player camera missing").is_not_null()
	return cam


func _aim_camera(player: CharacterBody3D, cam: Camera3D, origin: Vector3, target: Vector3, up: Vector3) -> void:
	var offset: Vector3 = cam.global_position - player.global_position
	player.global_position = origin - offset
	await get_tree().process_frame
	if not cam.global_position.is_equal_approx(origin):
		# Account for any player local camera offset adjustments.
		player.global_position += origin - cam.global_position
		await get_tree().process_frame
	cam.look_at(target, up)
	await get_tree().process_frame
	await get_tree().physics_frame


func _place_hammered_block(world: Node, player: CharacterBody3D, cell: Vector3i, hammers: int) -> bool:
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	tool.set_voxel(cell, stone)
	if hammers <= 0:
		return true
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	for _i in range(hammers):
		if not player.HammerVoxelAt(cell):
			return false
	return int(world.GetVoxelShape(cell)) == hammers


func _wait_for_form(form: int, max_frames: int = 240):
	var deadline: int = Engine.get_physics_frames() + max_frames
	while Engine.get_physics_frames() < deadline:
		for gate in get_tree().get_nodes_in_group("portal_gate"):
			if is_instance_valid(gate) and not gate.is_queued_for_deletion() and int(gate.Form) == form:
				return gate
		await get_tree().physics_frame
	return null


func test_portal_gun_places_on_half_slope_with_exact_normals_and_teleports() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage_sky(player)
	if cam == null:
		await Helper.dispose_world(self, world)
		return
	player.ClearMainInventory()
	player.GiveItem("PortalGun", 1)
	assert_bool(player.SelectItemById("PortalGun")).is_true()
	var terrain = world.Terrain
	var terrain_basis: Basis = terrain.global_transform.basis

	# Isolated stone half block high above terrain; portal on its top face.
	var half_cell: Vector3i = Vector3i((terrain.to_local(player.global_position + Vector3(-3.5, 1.0, -6.0))).floor())
	assert_bool(_place_hammered_block(world, player, half_cell, 1)).override_failure_message(
		"Could not create hammered half block").is_true()
	assert_int(world.GetVoxelShape(half_cell)).is_equal(1)
	var half_local := Vector3(0.5, 0.5, 0.5) # center of the half-block top face (y = 0.5 in cell space)
	var half_world: Vector3 = terrain.to_global(Vector3(half_cell) + half_local)
	var half_normal: Vector3 = (terrain_basis * Vector3.UP).normalized()
	await _aim_camera(player, cam, half_world + half_normal * 1.7, half_world, Vector3.FORWARD)
	assert_bool(player.SelectItemById("PortalGun")).is_true()
	player.UseSelectedItem()
	var orange = await _wait_for_form(0)
	assert_object(orange).override_failure_message(
		"Portal Gun did not place a portal on a hammered half block").is_not_null()
	if orange == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(orange.SupportCell.x).is_equal(half_cell.x)
	assert_int(orange.SupportCell.y).is_equal(half_cell.y)
	assert_int(orange.SupportCell.z).is_equal(half_cell.z)
	assert_int(orange.SupportShape).override_failure_message(
		"Half-block portal should record SupportShape 1").is_equal(1)
	assert_bool(orange.SurfaceNormal.is_equal_approx(half_normal)).override_failure_message(
		"Half-block top portal normal should be Up, got %s" % str(orange.SurfaceNormal)).is_true()
	var orange_local: Vector3 = orange.LocalSurfacePoint
	assert_bool(orange_local.distance_to(half_local) < 0.06).override_failure_message(
		"Half-block portal local surface point mismatch: %s vs %s" % [str(orange_local), str(half_local)]).is_true()
	var half_expected_pos: Vector3 = terrain.to_global(Vector3(half_cell) + half_local) + half_normal * 0.06
	assert_bool(orange.global_position.distance_to(half_expected_pos) < 0.08).override_failure_message(
		"Half-block portal not positioned on the half-block top surface (got %s expected %s)" % [
			str(orange.global_position), str(half_expected_pos)]).is_true()

	# Isolated stone slope1 block; portal on its diagonal top face (normal (1,1,0)/sqrt2).
	var slope_cell: Vector3i = Vector3i((terrain.to_local(player.global_position + Vector3(3.5, 1.0, -6.0))).floor())
	assert_bool(_place_hammered_block(world, player, slope_cell, 2)).override_failure_message(
		"Could not create hammered slope1 block").is_true()
	assert_int(world.GetVoxelShape(slope_cell)).is_equal(2)
	var slope_local := Vector3(0.25, 0.75, 0.5) # on the plane x + y = 1
	var slope_normal_local := Vector3(1.0, 1.0, 0.0).normalized()
	var slope_world: Vector3 = terrain.to_global(Vector3(slope_cell) + slope_local)
	var slope_normal: Vector3 = (terrain_basis * slope_normal_local).normalized()
	var cam_up: Vector3 = (terrain_basis * Vector3.UP).normalized()
	await _aim_camera(player, cam, slope_world + slope_normal * 2.0, slope_world, cam_up)
	assert_bool(player.SelectItemById("PortalGun")).is_true()
	assert_bool(player.UsePortalGunAlternate()).override_failure_message(
		"Alternate fire did not shoot at the slope block").is_true()
	var blue = await _wait_for_form(1)
	assert_object(blue).override_failure_message(
		"Portal Gun did not place a portal on a hammered slope").is_not_null()
	if blue == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(blue.SupportCell.x).is_equal(slope_cell.x)
	assert_int(blue.SupportCell.y).is_equal(slope_cell.y)
	assert_int(blue.SupportCell.z).is_equal(slope_cell.z)
	assert_int(blue.SupportShape).override_failure_message(
		"Slope portal should record SupportShape 2").is_equal(2)
	assert_bool(blue.SurfaceNormal.dot(slope_normal) > 0.995).override_failure_message(
		"Slope portal normal should match diagonal slope face %s, got %s" % [
			str(slope_normal), str(blue.SurfaceNormal)]).is_true()
	assert_bool(absf(blue.SurfaceNormal.x) > 0.4 and absf(blue.SurfaceNormal.y) > 0.4).override_failure_message(
		"Slope portal normal should be non-axis-aligned").is_true()
	var blue_local: Vector3 = blue.LocalSurfacePoint
	assert_bool(blue_local.distance_to(slope_local) < 0.09).override_failure_message(
		"Slope portal local surface point mismatch: %s vs %s" % [str(blue_local), str(slope_local)]).is_true()
	var slope_expected_pos: Vector3 = terrain.to_global(Vector3(slope_cell) + slope_local) + slope_normal * 0.06
	assert_bool(blue.global_position.distance_to(slope_expected_pos) < 0.12).override_failure_message(
		"Slope portal not positioned flush on the slope surface (got %s expected %s)" % [
			str(blue.global_position), str(slope_expected_pos)]).is_true()
	# Portal quad front (+Z basis) is oriented along the support surface normal.
	assert_bool(blue.global_basis.z.normalized().dot(slope_normal) > 0.95).override_failure_message(
		"Slope portal visual is not oriented along its diagonal surface normal").is_true()

	# Teleport from the half-block top portal to the slope portal, exiting along the slope normal.
	var orange_pos: Vector3 = orange.global_position
	var blue_pos: Vector3 = blue.global_position
	var blue_normal: Vector3 = blue.SurfaceNormal
	player.global_position = orange_pos - half_normal * 0.45
	player.velocity = Vector3.ZERO
	var expected_exit: Vector3 = blue_pos + blue_normal * 1.25 - Vector3.UP * 0.9
	var deadline: int = Engine.get_physics_frames() + 160
	while Engine.get_physics_frames() < deadline and player.global_position.distance_to(expected_exit) > 0.8:
		await get_tree().physics_frame
	assert_bool(player.global_position.distance_to(expected_exit) <= 1.0).override_failure_message(
		"Player did not teleport through the shaped-surface portal pair (at %s expected %s)" % [
			str(player.global_position), str(expected_exit)]).is_true()
	assert_bool(player.velocity.dot(blue_normal) > 1.0).override_failure_message(
		"Portal exit velocity should launch along the slope normal").is_true()
	assert_int(int(orange.TeleportsPerformed) + int(blue.TeleportsPerformed)).is_greater_equal(1)

	# Re-hammering the slope support changes its shape and invalidates only that portal.
	player.global_position = terrain.to_global(Vector3(half_cell) + half_local) + Vector3(0.0, 2.0, 0.0)
	await get_tree().physics_frame
	player.GiveItem("WoodenHammer", 1)
	player.SelectItemById("WoodenHammer")
	assert_bool(player.HammerVoxelAt(slope_cell)).override_failure_message(
		"Could not re-hammer slope block for invalidation test").is_true()
	assert_int(world.GetVoxelShape(slope_cell)).is_equal(3)
	deadline = Engine.get_physics_frames() + 140
	while Engine.get_physics_frames() < deadline and is_instance_valid(blue) and not blue.is_queued_for_deletion():
		await get_tree().physics_frame
	await get_tree().process_frame
	assert_bool(is_instance_valid(blue) and not blue.is_queued_for_deletion()).override_failure_message(
		"Portal should be removed when its support hammer shape changes").is_false()
	assert_bool(is_instance_valid(orange) and not orange.is_queued_for_deletion()).override_failure_message(
		"Half-block portal should remain after unrelated slope shape change").is_true()

	orange = null
	blue = null
	await Helper.dispose_world(self, world)
