extends SceneTree

# Rendered Vulkan showcase for UI-HOTBAR-SLOT-VANILLA-PARITY:
# 01: closed hotbar resting: slot 0 selected (52px, Inventory_Back14 white,
#     lightColor alpha 225/255), unselected (39px, Inventory_Back 200/255,
#     icon/key/stack alpha 187/255).
# 02: selection moved to slot 2 after deterministic 0.05/tick steps.
# 03: one 60 Hz tick into selecting slot 1: mid-animation 0.80 / 0.95 sizes and
#     truncated x advance (49 + 4) from slot 0.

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

func _bg_path(slot: Control) -> String:
	var bg := slot.find_child("Bg", true, false) as TextureRect
	return str(bg.texture.resource_path) if bg != null and bg.texture != null else ""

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
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true
	ui.SetPlayerInventoryOpen(false)
	player.ClearMainInventory()
	player.SelectHotbarSlot(0)
	player.GiveItem("Wood", 250)
	player.GiveItem("Torch", 5)
	player.GiveItem("Acorn", 99)
	player.GiveItem("DirtBlock", 50)
	player.GiveItem("StoneBlock", 20)
	player.GiveItem("IronPickaxe", 1)
	ui.RefreshAllHud()
	for _i in range(45):
		await process_frame
	ui.RefreshAllHud()
	await process_frame

	var s0 := ui.find_child("InvSlot_0", true, false) as Control
	var s1 := ui.find_child("InvSlot_1", true, false) as Control
	var s2 := ui.find_child("InvSlot_2", true, false) as Control
	var bg0 := s0.find_child("Bg", true, false) as TextureRect
	var bg1 := s1.find_child("Bg", true, false) as TextureRect
	var rest_ok: bool = s0.size.is_equal_approx(Vector2(52, 52)) and s0.position.is_equal_approx(Vector2(20, 20)) \
		and s1.size.is_equal_approx(Vector2(39, 39)) and s1.position.is_equal_approx(Vector2(76, 25)) \
		and _bg_path(s0).ends_with("Inventory_Back14.png") and bg0.modulate.is_equal_approx(Color.WHITE) \
		and _bg_path(s1).ends_with("Inventory_Back.png") \
		and bg1.modulate.is_equal_approx(Color(200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0)) \
		and absf(s0.find_child("Icon", true, false).modulate.a - 225.0 / 255.0) < 0.002 \
		and absf(s1.find_child("Icon", true, false).modulate.a - 187.0 / 255.0) < 0.002
	await shot("01_hotbar_rest_selected_0")

	# Freeze automatic _Process animation and apply deterministic 60 Hz ticks.
	ui.set_process(false)
	player.SelectHotbarSlot(2)
	for _i in range(5):
		ui.StepHotbarAnimationForTest(1.0 / 60.0)
	ui.RefreshAllHud()
	await process_frame
	var moved_ok: bool = s2.size.is_equal_approx(Vector2(52, 52)) and s0.size.is_equal_approx(Vector2(39, 39)) \
		and _bg_path(s2).ends_with("Inventory_Back14.png") and _bg_path(s0).ends_with("Inventory_Back.png") \
		and absf(s2.find_child("Icon", true, false).modulate.a - 225.0 / 255.0) < 0.002 \
		and absf(s0.find_child("Icon", true, false).modulate.a - 187.0 / 255.0) < 0.002
	await shot("02_hotbar_selected_2")

	# Select slot 1 and advance one tick: slot 0/1/2 scales stay 0.75 / 0.80 / 0.95.
	player.SelectHotbarSlot(1)
	ui.StepHotbarAnimationForTest(1.0 / 60.0)
	ui.RefreshAllHud()
	await process_frame
	var mid_ok: bool = s0.size.is_equal_approx(Vector2(39, 39)) \
		and s1.size.is_equal_approx(Vector2(52.0 * 0.80, 52.0 * 0.80)) \
		and s2.size.is_equal_approx(Vector2(52.0 * 0.95, 52.0 * 0.95)) \
		and s1.position.is_equal_approx(Vector2(20 + 39 + 4, 24)) \
		and absf(s1.find_child("Icon", true, false).modulate.a - 195.0 / 255.0) < 0.002 \
		and absf(s2.find_child("Icon", true, false).modulate.a - 217.0 / 255.0) < 0.002
	await shot("03_hotbar_mid_animation_slot_1")

	print("Hotbar slot showcase complete: rest=%s moved=%s mid=%s" % [str(rest_ok), str(moved_ok), str(mid_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if rest_ok and moved_ok and mid_ok else 1)
