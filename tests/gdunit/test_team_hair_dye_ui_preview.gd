extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-TEAM-HAIR-DYE-NAMEPLATE-AND-PREVIEW:
# Remote avatars use vanilla Main.teamColor for nameplates and TeamHairDye hair color;
# Dresser and Stylist preview composites show the active TeamHairDye color.

func _spawn_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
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

func _apply_team_hair_dye(player: CharacterBody3D, team: int) -> void:
	player.SetTeamForTest(team)
	player.ClearMainInventory()
	player.GiveItem("TeamHairDye", 1)
	player.SelectItemById("TeamHairDye")
	player.UseSelectedItem()
	await get_tree().process_frame

func _color_pixels(texture: Texture2D, expected: Color, tolerance: float = 0.09) -> int:
	if texture == null:
		return 0
	var image := texture.get_image()
	if image == null or image.is_empty():
		return 0
	var count := 0
	for y in range(0, image.get_height(), 2):
		for x in range(0, image.get_width(), 2):
			var c := image.get_pixel(x, y)
			if c.a > 0.5 and absf(c.r - expected.r) <= tolerance \
				and absf(c.g - expected.g) <= tolerance and absf(c.b - expected.b) <= tolerance:
				count += 1
	return count

func _open_dresser(world: Node, player: CharacterBody3D, ui: Control) -> Array:
	var anchor: Vector3i = Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 2):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		tool.set_voxel(anchor + Vector3i(x, -1, 0), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("GoldenDresser", 1)
	player.SelectItemById("GoldenDresser")
	if not player.PlaceSelectedBlockAt(anchor):
		return [false, null]
	var box: Node3D = get_tree().get_nodes_in_group("storage_chests").back()
	player.global_position = box.global_position + Vector3(0, 0.5, 1.0)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = box.global_position + Vector3(0.7, 0.7, 2.0)
	camera.look_at(box.global_position + Vector3.UP * 0.22)
	camera.make_current()
	await get_tree().process_frame
	await get_tree().process_frame
	var lower: Vector2 = camera.unproject_position(box.global_position + Vector3.UP * 0.22)
	var opened: bool = player.TryToggleFixture(lower)
	await get_tree().process_frame
	await get_tree().process_frame
	return [opened, camera]

func _open_hair_window(world: Node, player: CharacterBody3D, ui: Control) -> bool:
	var stylist: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Stylist":
			stylist = npc
		elif is_instance_valid(npc):
			npc.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	if stylist == null:
		return false
	stylist.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	if stylist.has_node("Ai"):
		stylist.get_node("Ai").set_physics_process(false)
	stylist.set_physics_process(false)
	stylist.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(stylist.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	if not ui.TryTalkAt(get_tree().root.get_visible_rect().size * 0.5):
		return false
	await get_tree().process_frame
	var hair_btn := ui.find_child("HairStyle", true, false) as BaseButton
	if hair_btn == null:
		return false
	hair_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.HairWindowOpen)

func test_team_hair_dye_ui_remote_nameplate_dresser_and_stylist_preview() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _apply_team_hair_dye(player, 3)
	var team_hex := str(player.TeamColorHexForTest(3))
	var team_color := Color.html(team_hex)

	# Remote avatar receives team 3, TeamHairDye and vanilla teamColor nameplate.
	var payload: String = world.Network.BuildAppearancePayloadForTest(player)
	var avatar = load("res://src/net/RemotePlayerAvatar.cs").new()
	avatar.PeerId = 77
	world.add_child(avatar)
	await get_tree().process_frame
	avatar.ApplyAppearancePayload(payload)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(avatar.GetTeamForTest())).is_equal(3)
	assert_str(str(avatar.GetHairDyeIdForTest())).is_equal("TeamHairDye")
	assert_bool(avatar.GetNameplateColorForTest().is_equal_approx(team_color)).override_failure_message(
		"Remote nameplate color %s != %s" % [str(avatar.GetNameplateColorForTest()), str(team_color)]).is_true()
	avatar.queue_free()

	# Dresser preview composite contains TeamHairDye team color pixels.
	var main_camera := get_tree().root.get_camera_3d()
	var spawn_pos: Vector3 = player.global_position
	var dresser: Array = await _open_dresser(world, player, ui)
	assert_bool(bool(dresser[0])).override_failure_message("Dresser did not open").is_true()
	if bool(dresser[0]):
		var preview := ui.find_child("DresserPreview", true, false) as TextureRect
		assert_object(preview).override_failure_message("Missing DresserPreview").is_not_null()
		if preview != null:
			var pixels := _color_pixels(preview.texture, team_color)
			assert_int(pixels).override_failure_message(
				"DresserPreview should contain TeamHairDye color %s" % team_hex).is_greater(0)
		(ui.find_child("DresserCancel", true, false) as Button).emit_signal("pressed")
		await get_tree().process_frame
	var dresser_camera = dresser[1]
	if dresser_camera != null:
		dresser_camera.queue_free()
	if main_camera != null:
		main_camera.make_current()
	player.global_position = spawn_pos
	await get_tree().physics_frame
	await get_tree().process_frame

	# Stylist hair slot previews also keep TeamHairDye color instead of raw stored hair color.
	assert_bool(await _open_hair_window(world, player, ui)).override_failure_message(
		"Stylist hair window did not open").is_true()
	var slot := ui.find_child("HairSlot_3", true, false) as Button
	assert_object(slot).override_failure_message("Missing HairSlot_3").is_not_null()
	if slot != null:
		var slot_preview := slot.find_child("Preview", true, false) as TextureRect
		assert_object(slot_preview).override_failure_message("Missing HairSlot_3 Preview").is_not_null()
		if slot_preview != null:
			var pixels := _color_pixels(slot_preview.texture, team_color)
			assert_int(pixels).override_failure_message(
				"HairSlot_3 preview should contain TeamHairDye color %s" % team_hex).is_greater(0)
		(ui.find_child("HairCancel", true, false) as Button).emit_signal("pressed")
		await get_tree().process_frame

	player.SetTeamForTest(0)
	await Helper.dispose_world(self, world)
