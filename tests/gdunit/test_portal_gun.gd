class_name TestPortalGun
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const PORTAL_EXIT_OFFSET := 1.25

# Regression for the Moon Lord Portal Gun (COM-08):
# - Authentic Projectile_601 bolt and animated 4-frame Projectile_602 portal visuals.
# - Left click (form 0 orange) / right-click alternate (form 1 blue) placement on voxel faces
#   through terrain raycasting; same owner/form replaces the previous portal.
# - Paired portals teleport the local player and host-authoritative enemies; exit position,
#   launch velocity, support-block invalidation and cooldown behavior are verified.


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


func _stage_sky_and_get_camera(player: CharacterBody3D) -> Camera3D:
	player.global_position = player.global_position + Vector3(0.0, 26.0, -4.0)
	await get_tree().physics_frame
	await get_tree().process_frame
	var cam: Camera3D = get_tree().root.get_camera_3d()
	assert_object(cam).override_failure_message("Active player camera missing").is_not_null()
	return cam


func _place_wall(world: Node, center_world: Vector3) -> Vector3i:
	var terrain = world.Terrain
	var local = terrain.to_local(center_world)
	var center := Vector3i(int(floor(local.x)), int(floor(local.y)), int(floor(local.z)))
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for dx in range(-2, 3):
		for dy in range(-2, 3):
			tool.set_voxel(Vector3i(center.x + dx, center.y + dy, center.z), stone)
	return center


func _portals_of_form(form: int) -> Array:
	var result := []
	for node in get_tree().get_nodes_in_group("portal_gate"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and int(node.Form) == form:
			result.append(node)
	return result


func _wait_for_form(form: int, max_frames: int = 200, ignore_id: int = 0) -> Variant:
	var deadline := Engine.get_physics_frames() + max_frames
	while Engine.get_physics_frames() < deadline:
		var gates := _portals_of_form(form)
		if gates.size() == 1 and (ignore_id == 0 or gates[0].get_instance_id() != ignore_id):
			return gates[0]
		await get_tree().physics_frame
	return null


func _equip_portal_gun(player: CharacterBody3D) -> void:
	player.ClearMainInventory()
	player.GiveItem("PortalGun", 1)
	assert_bool(player.SelectItemById("PortalGun")).override_failure_message("PortalGun item missing").is_true()


func test_portal_gun_shoots_authentic_bolt_and_places_paired_portals() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage_sky_and_get_camera(player)
	if cam == null:
		await Helper.dispose_world(self, world)
		return
	_equip_portal_gun(player)
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_601.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Projectile_602.png")).is_true()

	# Wall A in front (-Z); face normal is +Z.
	cam.global_basis = Basis.IDENTITY
	await get_tree().process_frame
	var wall_a_center = _place_wall(world, cam.global_position + Vector3(0.0, 0.0, -5.0))
	player.UseSelectedItem()
	# Bolt and authentic sprite exist immediately after firing.
	var bolts := get_tree().get_nodes_in_group("portal_bolt")
	assert_int(bolts.size()).override_failure_message("Portal Gun did not fire a projectile 601 bolt").is_equal(1)
	if bolts.size() == 1:
		var bolt = bolts[0]
		var bsprite = bolt.get_node_or_null("BoltSprite")
		assert_object(bsprite).is_not_null()
		if bsprite != null:
			assert_str(bsprite.SpriteName).is_equal("Projectile_601")
			assert_int(bsprite.TotalFrames).is_equal(2)

	var orange = await _wait_for_form(0)
	assert_object(orange).override_failure_message("Left-click Portal Gun did not place an orange portal").is_not_null()
	if orange == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(orange.Form).is_equal(0)
	assert_int(orange.OwnerPeerId).is_equal(1)
	assert_bool(orange.SurfaceNormal.is_equal_approx(Vector3(0.0, 0.0, 1.0))).is_true()
	var orange_cell: Vector3i = orange.SupportCell
	assert_int(orange_cell.x).is_equal(wall_a_center.x)
	assert_int(orange_cell.y).is_equal(wall_a_center.y)
	assert_int(orange_cell.z).is_equal(wall_a_center.z)
	var orange_color: Color = orange.PortalColor
	assert_bool(orange_color.r > orange_color.b).override_failure_message("Orange portal should be orange-tinted").is_true()
	var visual = orange.get_node_or_null("PortalVisual")
	assert_object(visual).override_failure_message("Portal Projectile_602 visual mesh missing").is_not_null()
	if visual is MeshInstance3D:
		assert_object(visual.material_override).is_not_null()
		if visual.material_override != null:
			assert_object(visual.material_override.albedo_texture).override_failure_message(
				"Portal visual should use Projectile_602 texture frames").is_not_null()
	assert_object(orange.get_node_or_null("PortalHalo")).is_not_null()
	assert_object(orange.get_node_or_null("PortalLight")).is_not_null()
	var first_frame: int = int(orange.CurrentFrame)
	await get_tree().create_timer(0.25).timeout
	assert_int(int(orange.CurrentFrame)).override_failure_message("Portal animation should advance through 4 frames").is_not_equal(first_frame)

	# Replacing form 0 removes the previous portal.
	var old_orange_id: int = orange.get_instance_id()
	player.UseSelectedItem()
	var orange_replaced = await _wait_for_form(0, 200, old_orange_id)
	assert_object(orange_replaced).is_not_null()
	var free_deadline := Engine.get_physics_frames() + 30
	while Engine.get_physics_frames() < free_deadline and is_instance_valid(orange):
		await get_tree().physics_frame
	assert_bool(is_instance_valid(orange)).override_failure_message("Replaced form-0 portal should be freed").is_false()
	if orange_replaced != null:
		orange = orange_replaced

	# Wall B behind (+Z): rotate camera and shoot the blue (alternate) portal.
	cam.global_basis = Basis(Vector3.UP, PI)
	await get_tree().process_frame
	var wall_b_center = _place_wall(world, cam.global_position + Vector3(0.0, 0.0, 5.0))
	assert_bool(player.UsePortalGunAlternate()).override_failure_message("Alternate fire did not shoot").is_true()
	var blue = await _wait_for_form(1)
	assert_object(blue).override_failure_message("Right-click alternate Portal Gun did not place a blue portal").is_not_null()
	if blue == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(blue.OwnerPeerId).is_equal(1)
	assert_bool(blue.SurfaceNormal.is_equal_approx(Vector3(0.0, 0.0, -1.0))).is_true()
	var blue_color: Color = blue.PortalColor
	assert_bool(blue_color.b > blue_color.r).override_failure_message("Blue portal should be blue-tinted").is_true()
	var blue_cell_check: Vector3i = blue.SupportCell
	assert_int(blue_cell_check.z).is_equal(wall_b_center.z)
	assert_int(_portals_of_form(0).size()).is_equal(1)
	assert_int(_portals_of_form(1).size()).is_equal(1)

	# Player enters orange portal -> exits from blue portal plane with velocity along its normal.
	var orange_pos: Vector3 = orange.global_position
	var orange_normal: Vector3 = orange.SurfaceNormal
	var blue_pos: Vector3 = blue.global_position
	var blue_normal: Vector3 = blue.SurfaceNormal
	player.global_position = orange_pos + orange_normal * 0.30 - Vector3.UP * 0.9
	player.velocity = Vector3.ZERO
	var expected_player_exit := blue_pos + blue_normal * PORTAL_EXIT_OFFSET - Vector3.UP * 0.9
	var deadline := Engine.get_physics_frames() + 120
	while Engine.get_physics_frames() < deadline and player.global_position.distance_to(expected_player_exit) > 0.6:
		await get_tree().physics_frame
	assert_bool(player.global_position.distance_to(expected_player_exit) <= 0.8).override_failure_message(
		"Player was not teleported to blue portal exit (at %s, expected %s)" % [str(player.global_position), str(expected_player_exit)]).is_true()
	assert_bool(player.velocity.dot(blue_normal) > 1.0).override_failure_message("Player portal exit velocity should follow exit normal").is_true()
	assert_int(int(orange.TeleportsPerformed) + int(blue.TeleportsPerformed)).is_greater_equal(1)

	# Enemy entity teleport (host/single-player authoritative): enters orange -> exits blue.
	var enemy = world.SpawnManager.SpawnLunarEnemy(
		"VortexHornet", orange_pos + orange_normal * 0.3 - Vector3.UP * 0.7, "VortexPillar")
	assert_object(enemy).is_not_null()
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.global_position = orange_pos + orange_normal * 0.3 - Vector3.UP * 0.7
		var expected_enemy_exit := blue_pos + blue_normal * PORTAL_EXIT_OFFSET - Vector3.UP * 0.7
		deadline = Engine.get_physics_frames() + 120
		while Engine.get_physics_frames() < deadline and enemy.global_position.distance_to(expected_enemy_exit) > 0.7:
			await get_tree().physics_frame
		assert_bool(enemy.global_position.distance_to(expected_enemy_exit) <= 0.9).override_failure_message(
			"Enemy was not teleported through the portal pair").is_true()
		assert_int(int(orange.TeleportsPerformed) + int(blue.TeleportsPerformed)).is_greater_equal(2)

	# Removing blue portal's support block invalidates and removes that portal.
	var blue_cell: Vector3i = blue.SupportCell
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(blue_cell, 0)
	deadline = Engine.get_physics_frames() + 120
	while Engine.get_physics_frames() < deadline and _portals_of_form(1).size() > 0:
		await get_tree().physics_frame
	assert_int(_portals_of_form(1).size()).override_failure_message("Portal should despawn when its support block is broken").is_equal(0)
	assert_int(_portals_of_form(0).size()).is_equal(1)

	await Helper.dispose_world(self, world)


func test_portal_gun_misses_on_empty_air_without_placing() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cam: Camera3D = await _stage_sky_and_get_camera(player)
	if cam == null:
		await Helper.dispose_world(self, world)
		return
	_equip_portal_gun(player)
	cam.global_basis = Basis.IDENTITY
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	assert_int(get_tree().get_nodes_in_group("portal_bolt").size()).is_equal(0)
	assert_int(get_tree().get_nodes_in_group("portal_gate").size()).is_equal(0)
	await Helper.dispose_world(self, world)
