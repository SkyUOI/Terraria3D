extends SceneTree

# Rendered Vulkan showcase for UI-TEAM-HAIR-DYE-NAMEPLATE-AND-PREVIEW:
# 01: Two remote avatars with TeamHairDye colors + vanilla teamColor nameplates (Red/Blue).
# 02: Dresser preview showing the blue TeamHairDye hair color.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _apply_team_hair_dye(team: int) -> void:
	player.SetTeamForTest(team)
	player.ClearMainInventory()
	player.GiveItem("TeamHairDye", 1)
	player.SelectItemById("TeamHairDye")
	player.UseSelectedItem()
	await process_frame

func _spawn_avatar(peer_id: int, payload: String, pos: Vector3) -> Node:
	var avatar = load("res://src/net/RemotePlayerAvatar.cs").new()
	avatar.PeerId = peer_id
	world.add_child(avatar)
	avatar.ApplyAppearancePayload(payload)
	avatar.SetTarget(pos, 0.0, true)
	return avatar

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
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
	ui.visible = true
	await process_frame
	await process_frame
	await create_timer(0.4).timeout

	# Build red-team (2) and blue-team (3) payloads with TeamHairDye.
	await _apply_team_hair_dye(2)
	var red_payload: String = world.Network.BuildAppearancePayloadForTest(player)
	await _apply_team_hair_dye(3)
	var blue_payload: String = world.Network.BuildAppearancePayloadForTest(player)
	var base := player.global_position
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = base + Vector3(0.0, 1.9, 2.2)
	camera.look_at(base + Vector3(0.0, 1.25, -3.2))
	camera.fov = 55.0
	camera.make_current()
	var red = _spawn_avatar(101, red_payload, base + Vector3(-1.05, 0.0, -3.2))
	var blue = _spawn_avatar(102, blue_payload, base + Vector3(1.05, 0.0, -3.2))
	await process_frame
	await process_frame
	await create_timer(0.5).timeout
	var red_ok: bool = red.GetTeamForTest() == 2 and red.GetNameplateColorForTest().is_equal_approx(Color.html(str(player.TeamColorHexForTest(2))))
	var blue_ok: bool = blue.GetTeamForTest() == 3 and blue.GetNameplateColorForTest().is_equal_approx(Color.html(str(player.TeamColorHexForTest(3))))
	await shot("01_team_hair_dye_remote_avatars")

	# Open Dresser to show blue TeamHairDye on the preview composite.
	var anchor: Vector3i = Vector3i(world.Terrain.to_local(base).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 2):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		tool.set_voxel(anchor + Vector3i(x, -1, 0), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("GoldenDresser", 1)
	player.SelectItemById("GoldenDresser")
	var placed: bool = player.PlaceSelectedBlockAt(anchor)
	var opened := false
	if placed:
		var box: Node3D = get_nodes_in_group("storage_chests").back()
		player.global_position = box.global_position + Vector3(0, 0.5, 1.0)
		var dcam := Camera3D.new()
		world.add_child(dcam)
		dcam.global_position = box.global_position + Vector3(0.7, 0.7, 2.0)
		dcam.look_at(box.global_position + Vector3.UP * 0.22)
		dcam.make_current()
		await process_frame
		await process_frame
		var lower: Vector2 = dcam.unproject_position(box.global_position + Vector3.UP * 0.22)
		opened = player.TryToggleFixture(lower)
		await process_frame
		await process_frame
	await shot("02_team_hair_dye_dresser_preview")
	print("TeamHairDye UI showcase complete: red=%s blue=%s dresser=%s" % [
		str(red_ok), str(blue_ok), str(placed and opened)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if red_ok and blue_ok and placed and opened else 1)
