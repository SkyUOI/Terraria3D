extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-WINGS-DUST-TRAIL-VFX.
# 01 Jetpack (Dust 6 exhaust + Item_13 cadence)
# 02 WingsVortex (Dust 229 radial wing-tip ring)
# 03 WingsNebula (Dust 86/240 inner/outer nebula puffs)
# 04 LongRainbowTrailWings (Dust 43 rainbow trail + Item_24 cadence)
# Run: bash scripts/capture-game.sh wings-dust-trail-vfx tests/wings_dust_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.08) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func equip_wing(item_id: String) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.EquipAccessory(item_id)
	player.ClearMainInventory()
	player.ResetWingStateForTest()
	player.RefreshAppearance()

func run() -> void:
	var scene = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene)
	current_scene = scene
	world = scene
	player = world.get_node("Player")
	for _i in range(600):
		await physics_frame
		if player.is_on_floor():
			break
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
	player.Health = 1000
	player.HealthMax = 1000
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.SetThirdPersonView(true)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(720.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	# Stage in clear sky above the world spawn so only the player, wings and dust read.
	player.global_position = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.velocity = Vector3.ZERO
	await process_frame
	var cam := Camera3D.new()
	cam.fov = 42.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = player.global_position + Vector3(2.4, 1.0, 4.2)
	cam.look_at(player.global_position + Vector3(0.0, 0.35, 0.0), Vector3.UP)
	cam.current = true
	await process_frame
	await process_frame

	equip_wing("Jetpack")
	player.SetWingVisualFlightForTest(true, true, false, true)
	player.AdvanceWingVisualsForTest(12)
	await shot("01_jetpack_dust_flame", 0.08)

	equip_wing("WingsVortex")
	player.SetWingVisualFlightForTest(true, false, false, true)
	player.AdvanceWingVisualsForTest(20)
	await shot("02_vortex_radial_dust", 0.08)

	equip_wing("WingsNebula")
	player.SetWingVisualFlightForTest(true, false, false, true)
	player.AdvanceWingVisualsForTest(30)
	await shot("03_nebula_dual_dust", 0.08)

	equip_wing("LongRainbowTrailWings")
	player.SetWingVisualFlightForTest(true, false, false, true)
	player.AdvanceWingVisualsForTest(40)
	await shot("04_long_rainbow_trail", 0.08)

	print("Wings dust showcase complete: spawns=%d last=%d" % [
		int(player.WingDustSpawnCount), int(player.LastWingDustId)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
