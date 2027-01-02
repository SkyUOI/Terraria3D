extends SceneTree

# Rendered Vulkan showcase for CONSUMABLE-HONEY-ENCUMBERING-TOYS.
# 01 Bottled Honey inventory tooltip (heals 80 + Honey buff).
# 02 Encumbering Stone / Uncumbering Stone inventory tooltip.
# 03 Paper Airplane (761) + White Paper Airplane (762) in flight.
# 04 Release Doves (851) three-dove flock.
# 05 Football (861) in flight.
# Run: bash scripts/capture-game.sh honey-encumbering-toys tests/toys_honey_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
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

func _select(item_id: String, amount: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, amount)
	player.SelectItemById(item_id)
	player.ResetUseCooldownForTest()

func _focus(target: Vector3, offset: Vector3) -> void:
	cam.global_position = target + offset
	cam.look_at(target, Vector3.UP)
	await process_frame
	await process_frame

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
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
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.ClearEquippedGear()
	player.set_physics_process(false)
	player.set_process(false)
	player.SetThirdPersonView(true)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(720.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame
	# Stage high in clear sky so both UI and projectile shots have a clean background.
	player.global_position += Vector3(0.0, 160.0, -8.0)
	player.velocity = Vector3.ZERO
	await process_frame

	# 01 Bottled Honey tooltip (Restores 80 life + improves natural healing).
	var tip1: bool = await _ui_shot(["BottledHoney"], 0, "01_bottled_honey_tooltip")
	# 02 Encumbering / Uncumbering Stone tooltips.
	var tip2: bool = await _ui_shot(["EncumberingStone", "UncumberingStone"], 0, "02_encumbering_stone_tooltip")

	# Toy projectile close-ups reuse the high sky stage.
	cam = Camera3D.new()
	cam.fov = 40.0
	cam.near = 0.05
	world.add_child(cam)
	cam.current = true
	await process_frame

	# 03 Paper Airplane + White Paper Airplane in flight.
	_select("PaperAirplaneA")
	player.UseSelectedItem()
	var planes := get_nodes_in_group("paper_airplane_projectile")
	var plane_a = planes[-1]
	plane_a.set_physics_process(false)
	var base: Vector3 = plane_a.global_position
	plane_a.global_position = base + Vector3(-0.55, 0.1, 0.0)
	_select("PaperAirplaneB")
	player.UseSelectedItem()
	planes = get_nodes_in_group("paper_airplane_projectile")
	var plane_b = planes[-1]
	plane_b.set_physics_process(false)
	plane_b.global_position = base + Vector3(0.55, 0.85, 0.15)
	plane_a.AdvanceForTest(12)
	plane_b.AdvanceForTest(12)
	await _focus((plane_a.global_position + plane_b.global_position) * 0.5, Vector3(1.2, 0.7, 3.4))
	await shot("03_paper_airplanes_flight", 0.05)
	for node in get_nodes_in_group("paper_airplane_projectile"):
		if is_instance_valid(node):
			node.queue_free()

	# 04 Release Doves flock.
	_select("ReleaseDoves", 3)
	var dove_base: Vector3 = player.global_position + Vector3(0.0, 1.2, -1.2)
	for i in range(3):
		player.UseSelectedItem()
		await process_frame
		var doves := get_nodes_in_group("release_doves_projectile")
		var dove = doves[-1]
		dove.set_physics_process(false)
		dove.global_position = dove_base + Vector3((i - 1) * 0.95, i * 0.35, i * 0.15)
		dove.Velocity = Vector3((i - 1) * 0.6, 0.4 + i * 0.2, 0.0)
	for node in get_nodes_in_group("release_doves_projectile"):
		if is_instance_valid(node):
			node.AdvanceForTest(18)
	await _focus(dove_base + Vector3(0.0, -0.25, 0.0), Vector3(1.3, 0.9, 4.4))
	await shot("04_release_doves_flock", 0.05)
	for node in get_nodes_in_group("release_doves_projectile"):
		if is_instance_valid(node):
			node.queue_free()

	# 05 Football mid-flight.
	_select("Football")
	player.UseSelectedItem()
	var football := get_nodes_in_group("football_projectile")[-1]
	football.set_physics_process(false)
	football.global_position = player.global_position + Vector3(0.0, 1.2, -1.2)
	football.Configure(Vector3(0.4, 1.8, 0.0))
	football.AdvanceForTest(10)
	await _focus(football.global_position + Vector3(0.0, -0.25, 0.0), Vector3(-1.0, 0.8, -3.2))
	await shot("05_football_flight", 0.05)

	print("Honey / encumbering / toys showcase complete: tooltips=%s/%s" % [str(tip1), str(tip2)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
