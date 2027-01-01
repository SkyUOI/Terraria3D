extends SceneTree

# Rendered Vulkan showcase for MOUNT-SHRIMPY-TRUFFLE-CUTE-FISHRON:
# 01: Shrimpy Truffle (Item 3367) in inventory.
# 02: Mounted Cute Fishron (Mount_CuteFishron1) normal state.
# 03: Cute Fishron MountFishronSpecial active (<= half health, +15% damage/light).
# Run: bash scripts/capture-game.sh shrimpy-truffle tests/shrimpy_truffle_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.3) -> void:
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
	player.SetThirdPersonView(true)
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.SetBodyFluidForTest(0)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await process_frame
	var cam := Camera3D.new()
	cam.fov = 42.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.6, -5.0)
	cam.look_at(stage + Vector3(0.0, 0.85, 0.0), Vector3.UP)
	await process_frame

	# 01: Shrimpy Truffle inventory.
	player.GiveItem("ShrimpyTruffle", 1)
	player.SelectItemById("ShrimpyTruffle")
	var ui: Control = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await shot("01_shrimpy_truffle_inventory", 0.2)
	ui.SetPlayerInventoryOpen(false)
	ui.RefreshAllHud()

	# 02: mounted normal.
	player.ToggleMount()
	await physics_frame
	await physics_frame
	await shot("02_cute_fishron_mounted", 0.3)

	# 03: special mode from half health; also show water wetness light.
	player.Health = player.EffectiveMaxHealth / 2
	player.SetBodyFluidForTest(1)
	player.SpecialEquip.AdvanceCuteFishronMountTicksForTest(1)
	await physics_frame
	await physics_frame
	await shot("03_cute_fishron_special", 0.3)

	print("Shrimpy Truffle showcase complete: kind=%s special=%s" % [
		str(player.SpecialEquip.ActiveMountKind), str(player.SpecialEquip.IsCuteFishronSpecial)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
