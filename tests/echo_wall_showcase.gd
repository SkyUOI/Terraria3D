extends SceneTree

# Rendered Vulkan showcase for COM-ECHO-WALLS-BATCH (42 echo/confetti wall items + 42 recipes):
# 01: All 42 wall icons in inventory with tooltip.
# 02: Echo cavern/corruption/crimson/hallow/jungle/lava/rocks walls with tooltip.
# 03: Remaining echo walls and Midnight Confetti Wall with tooltip.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"ConfettiWallBlack",
	"EbonstoneEcho",
	"MudWallEcho",
	"PearlstoneEcho",
	"SnowWallEcho",
	"Cave6Echo",
	"Cave7Echo",
	"SpiderEcho",
	"IceEcho",
	"ObsidianBackEcho",
	"CrimstoneEcho",
	"CaveWall1Echo",
	"CaveWall2Echo",
	"Cave8Echo",
	"Corruption1Echo",
	"Corruption2Echo",
	"Corruption3Echo",
	"Corruption4Echo",
	"Crimson1Echo",
	"Crimson2Echo",
	"Crimson3Echo",
	"Crimson4Echo",
	"Dirt1Echo",
	"Dirt2Echo",
	"Dirt3Echo",
	"Dirt4Echo",
	"Hallow1Echo",
	"Hallow2Echo",
	"Hallow3Echo",
	"Hallow4Echo",
	"Jungle1Echo",
	"Jungle2Echo",
	"Jungle3Echo",
	"Jungle4Echo",
	"Lava1Echo",
	"Lava2Echo",
	"Lava3Echo",
	"Lava4Echo",
	"Rocks1Echo",
	"Rocks2Echo",
	"Rocks3Echo",
	"Rocks4Echo",
]

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless": return
	for _i in range(4): await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _hover_control(control: Control) -> void:
	if control == null: return
	var pos := control.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await process_frame
	await process_frame

func _page(items: Array, hover_slot: int, file_name: String) -> bool:
	player.ClearMainInventory()
	for item_id in items: player.GiveItem(str(item_id), 1)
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
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy): enemy.queue_free()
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
	await create_timer(2.0).timeout
	await process_frame
	var tip1: bool = await _page(ALL_ITEMS, 0, "01_all_echo_walls")
	var page2 := ALL_ITEMS.slice(1, 22)
	var tip2: bool = await _page(page2, 0, "02_echo_cavern_corruption_crimson_hallow_jungle_lava_rocks")
	var page3 := ["ConfettiWallBlack"] + ALL_ITEMS.slice(22, 42)
	var tip3: bool = await _page(page3, 0, "03_remaining_echo_walls_and_confetti_wall")
	print("Echo wall showcase complete: items=%d tooltips=%s/%s/%s" % [ALL_ITEMS.size(), str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
