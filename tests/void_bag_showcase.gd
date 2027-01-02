extends SceneTree

# Rendered Vulkan showcase for ACCESSORY-VOID-BAG-LENS.
# 01 Void Bag inventory tooltip (Item 4131).
# 02 Closed Void Bag inventory tooltip (Item 5325).
# 03 Projectile 734 Void Lens glowing in the night sky.
# 04 Void Lens right-click Void Vault container (-5) with stored items.
# Run: bash scripts/capture-game.sh void-bag-lens tests/void_bag_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var world: Node
var player: CharacterBody3D
var ui: Control
var spec
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.35) -> void:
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

func _hover_control(control: Control) -> void:
	if control == null:
		return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func _ui_shot(items: Array, hover_slot: int, file_name: String) -> bool:
	player.ClearMainInventory()
	for item_id in items:
		player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_%d" % hover_slot, true, false))
	await shot(file_name)
	var tip = ui.find_child("Tooltip", true, false)
	var visible_now: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	return visible_now

func run() -> void:
	var scene_node = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene_node.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene_node)
	current_scene = scene_node
	scene = scene_node
	world = scene_node
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	spec = player.SpecialEquip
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
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.SetThirdPersonView(true)
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.ClearSharedBanksForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(720.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame
	# High sky stage for clean UI and projectile backdrops.
	player.global_position += Vector3(0.0, 150.0, -8.0)
	player.velocity = Vector3.ZERO
	await process_frame

	var tip1: bool = await _ui_shot(["VoidLens", "ClosedVoidBag"], 0, "01_void_bag_tooltip")
	var tip2: bool = await _ui_shot(["VoidLens", "ClosedVoidBag"], 1, "02_closed_void_bag_tooltip")
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# Spawn Void Lens, advance animation, then freeze the controller for a clean night shot.
	world.DayCycleNode.SetMinutes(0.0)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("VoidLens", 1)
	player.SelectItemById("VoidLens")
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	spec.set_process(false)
	spec.AdvanceVoidLensTicksForTest(24)
	var center: Vector3 = spec.VoidLensWorldCenter
	player.global_position = center + Vector3(0.0, 0.0, 0.9)
	player.velocity = Vector3.ZERO
	cam = Camera3D.new()
	cam.fov = 42.0
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = center + Vector3(1.5, 0.8, 3.2)
	cam.look_at(center, Vector3.UP)
	cam.current = true
	await process_frame
	await process_frame
	await shot("03_void_lens_night_glow", 0.1)

	# Open Void Vault bank (-5) through the Void Lens interaction and populate it.
	player.SetBankSlotForTest(-5, 0, "Torch", 12, 0)
	player.SetBankSlotForTest(-5, 1, "IronPickaxe", 1, 0)
	player.SetBankSlotForTest(-5, 2, "HealingPotion", 3, 0)
	player.SetBankSlotForTest(-5, 3, "DirtBlock", 99, 0)
	player.ToggleVoidLensVault()
	await process_frame
	ui.RefreshAllHud()
	await shot("04_void_lens_open_vault", 0.35)

	print("Void bag / lens showcase complete: tooltips=%s/%s vault_index=%d lens_visible=%s" % [
		str(tip1), str(tip2), int(ui.OpenBankContainerIndex), str(bool(spec.VoidLensVisible))])
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	cam.queue_free()
	await process_frame
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
