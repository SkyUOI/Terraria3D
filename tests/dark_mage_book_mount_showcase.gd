extends SceneTree

# Rendered Vulkan showcase for MOUNT-DARK-MAGE-BOOK.
# 01_dark_mage_book_mount: DarkMageBookMountItem (Item 4796 / MountID 48) toggled
#    in third person on a clean sky platform, authentic Extra_170 6-frame sheet.
# 02_dark_mage_book_hover: player translated upward with hover active; mount
#    sprite tracks the player position.
# Run: bash scripts/capture-game.sh dark-mage-book tests/dark_mage_book_mount_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var spec

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.4) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	spec = player.SpecialEquip
	var floor_frames := 0
	for _i in range(1800):
		await physics_frame
		if player.Enable and player.is_on_floor():
			floor_frames += 1
			if floor_frames >= 15:
				break
		else:
			floor_frames = 0
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_physics_process(false)
	player.set_process(false)
	player.Godmode = true
	player.HealthMax = 1000
	player.Health = 1000
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.SetThirdPersonView(true)
	player.RefreshAppearance()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(720.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0

	# Clean sky platform so the mount sheet reads clearly.
	var terrain = world.Terrain
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 55, 0)
	var tool = terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(base.x - 16, base.x + 17):
		for z in range(base.z - 12, base.z + 13):
			for y in range(base.y, base.y + 11):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, base.y - 1, z), stone)
	tool = null
	await process_frame
	player.global_position = terrain.to_global(Vector3(
		base.x + 0.5, float(base.y) + float(player.FeetOffsetY) / 0.5 + 0.05, base.z + 0.5))
	player.velocity = Vector3.ZERO
	await process_frame

	var cam := Camera3D.new()
	cam.fov = 45.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = player.global_position + Vector3(2.4, 1.0, 6.0)
	cam.look_at(player.global_position + Vector3(0.0, 0.25, 0.0), Vector3.UP)
	cam.current = true
	cam.make_current()
	await process_frame
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("DarkMageBookMountItem", 1)
	var selected: bool = player.SelectItemById("DarkMageBookMountItem")
	var mounted: bool = selected and player.ToggleMount()
	for _i in range(10):
		await physics_frame
	var visible_now: bool = bool(spec.DarkMageBookMountVisible)
	await shot("01_dark_mage_book_mount", 0.5)

	# Hover pose: translate the player upward while keeping mount visuals tracking.
	spec.SetMountFlightTicksForTest(220.0)
	player.global_position += Vector3(0.0, 1.6, 0.0)
	for _i in range(6):
		await physics_frame
	await shot("02_dark_mage_book_hover", 0.45)

	print("Dark Mage Book mount showcase complete: mounted=%s kind=%s sprite=%s frames=%d visible=%s" % [
		str(mounted), str(spec.ActiveMountKind), str(spec.DarkMageBookMountSpriteName),
		int(spec.DarkMageBookMountFrameCount), str(visible_now)])
	var ok := mounted and str(spec.ActiveMountKind) == "DarkMageBook" \
		and str(spec.DarkMageBookMountSpriteName) == "Extra_170" \
		and int(spec.DarkMageBookMountFrameCount) == 6 and visible_now
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
