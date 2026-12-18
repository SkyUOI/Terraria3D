extends SceneTree

# Rendered Vulkan showcase for COM-CRAFTABLE-FURNITURE-BATCH (107 craftable furniture items + 107 recipes):
# 01-03: Three inventory pages covering all 107 furniture icons and tooltips.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"BorealWoodTable",
	"BoneChair",
	"LivingWoodTable",
	"BorealWoodSofa",
	"GlassChair",
	"HoneyChair",
	"SteampunkChair",
	"GlassTable",
	"BanquetTable",
	"HoneyTable",
	"SteampunkTable",
	"GlassBed",
	"HoneyBed",
	"SteampunkBed",
	"PumpkinChair",
	"PumpkinTable",
	"SpookyChair",
	"SpookyTable",
	"CactusBed",
	"FleshBed",
	"FrozenBed",
	"LihzahrdBed",
	"SkywareBed",
	"SpookyBed",
	"GlassBathtub",
	"LivingWoodBathtub",
	"BoneBathtub",
	"LivingWoodBed",
	"BoneBed",
	"HeavyWorkBench",
	"GlassClock",
	"FrozenTable",
	"FrozenChair",
	"PalmWoodBathtub",
	"PalmWoodBed",
	"PalmWoodChair",
	"PalmWoodSofa",
	"PalmWoodDresser",
	"PalmWoodTable",
	"MushroomBathtub",
	"MushroomBed",
	"MushroomDresser",
	"MushroomTable",
	"BorealWoodBathtub",
	"BorealWoodBed",
	"BorealWoodChair",
	"BorealWoodDresser",
	"SlimeBathtub",
	"SlimeBed",
	"SlimeChair",
	"SlimeDresser",
	"SlimeSofa",
	"SlimeTable",
	"EbonwoodClock",
	"FleshSofa",
	"FrozenSofa",
	"LivingWoodSofa",
	"PumpkinDresser",
	"SteampunkDresser",
	"GlassDresser",
	"FleshDresser",
	"PumpkinBathtub",
	"PumpkinBed",
	"CactusTable",
	"MartianBathtub",
	"MartianBed",
	"MartianHoverChair",
	"MartianDresser",
	"MartianSofa",
	"MartianTable",
	"GlassSink",
	"SteampunkSink",
	"GraniteClock",
	"MeteoriteDresser",
	"MarbleDresser",
	"GraniteDresser",
	"MeteoriteSofa",
	"MarbleSofa",
	"GraniteSofa",
	"MeteoriteTable",
	"MarbleTable",
	"GraniteTable",
	"MeteoriteBathtub",
	"MarbleBathtub",
	"GraniteBathtub",
	"MeteoriteBed",
	"MarbleBed",
	"GraniteBed",
	"MeteoriteChair",
	"MarbleChair",
	"GraniteChair",
	"CrystalBed",
	"FrozenDresser",
	"LivingWoodDresser",
	"SpiderBathtub",
	"SpiderBed",
	"SpiderDresser",
	"SpiderChair",
	"SpiderSofa",
	"SpiderTable",
	"PicnicTable",
	"AshWoodBathtub",
	"AshWoodBed",
	"AshWoodDresser",
	"AshWoodChair",
	"AshWoodSofa",
	"AshWoodTable",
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

func _chunk(start: int, count: int) -> Array:
	var result: Array = []
	for i in range(start, min(start + count, ALL_ITEMS.size())):
		result.append(ALL_ITEMS[i])
	return result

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
	var tip1: bool = await _page(_chunk(0, 36), 0, "01_furniture_page1_tables_chairs_beds")
	var tip2: bool = await _page(_chunk(36, 36), 0, "02_furniture_page2_sofas_dressers_bathtubs")
	var tip3: bool = await _page(_chunk(72, 35), 0, "03_furniture_page3_special_sets_stations")
	print("Craftable furniture showcase complete: items=%d tooltips=%s/%s/%s" % [ALL_ITEMS.size(), str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
