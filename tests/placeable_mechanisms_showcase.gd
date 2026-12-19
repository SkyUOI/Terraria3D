extends SceneTree

# Rendered Vulkan showcase for COM-REMAINING-PLACEABLE-MECHANISM-BATCH:
# 01-03: Inventory pages covering all items with visible tooltips.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"Sunflower",
	"Spike",
	"CrystalBall",
	"DiscoBall",
	"BlueLight",
	"RedLight",
	"GreenLight",
	"BluePresent",
	"GreenPresent",
	"YellowPresent",
	"SnowGlobe",
	"RedRocket",
	"GreenRocket",
	"BlueRocket",
	"YellowRocket",
	"BlendOMatic",
	"MeatGrinder",
	"DyeVat",
	"WoodenSpike",
	"TikiTotem",
	"GraveMarker",
	"CrossGraveMarker",
	"Headstone",
	"Gravestone",
	"Obelisk",
	"LihzahrdAltar",
	"OilRagSconse",
	"ImbuingStation",
	"BubbleMachine",
	"Cauldron",
	"ChristmasTree",
	"StarTopper1",
	"StarTopper2",
	"StarTopper3",
	"BowTopper",
	"WhiteGarland",
	"WhiteAndRedGarland",
	"RedGardland",
	"RedAndGreenGardland",
	"GreenGardland",
	"GreenAndWhiteGarland",
	"MulticoloredBulb",
	"RedBulb",
	"YellowBulb",
	"GreenBulb",
	"RedAndGreenBulb",
	"YellowAndGreenBulb",
	"RedAndYellowBulb",
	"WhiteBulb",
	"WhiteAndRedBulb",
	"WhiteAndYellowBulb",
	"WhiteAndGreenBulb",
	"MulticoloredLights",
	"RedLights",
	"GreenLights",
	"BlueLights",
	"YellowLights",
	"RedAndYellowLights",
	"RedAndGreenLights",
	"YellowAndGreenLights",
	"BlueAndGreenLights",
	"RedAndBlueLights",
	"BlueAndYellowLights",
	"AmmoBox",
	"BoneWelder",
	"LihzahrdFurnace",
	"LivingLoom",
	"SkyMill",
	"IceMachine",
	"SteampunkBoiler",
	"HoneyDispenser",
	"FancyDishes",
	"RedDynastyShingles",
	"BlueDynastyShingles",
	"Sail",
	"SeaweedPlanter",
	"FireworksBox",
	"SmokeBlock",
	"PhasicWarpEjector",
	"CrimsonHeart",
	"Sundial",
	"SharpeningStation",
	"DayBloomPlanterBox",
	"MoonglowPlanterBox",
	"CorruptPlanterBox",
	"CrimsonPlanterBox",
	"BlinkrootPlanterBox",
	"WaterleafPlanterBox",
	"ShiverthornPlanterBox",
	"FireBlossomPlanterBox",
	"RichGravestone1",
	"RichGravestone2",
	"RichGravestone3",
	"RichGravestone4",
	"RichGravestone5",
	"LogicGateLamp_Off",
	"LogicGate_AND",
	"LogicGate_OR",
	"LogicGate_NAND",
	"LogicGate_NOR",
	"LogicGate_XOR",
	"LogicGate_NXOR",
	"LogicGateLamp_On",
	"TeamBlockGreen",
	"TeamBlockBlue",
	"TeamBlockYellow",
	"LogicGateLamp_Faulty",
	"PortalGunStation",
	"GeyserTrap",
	"PixelBox",
	"SillyStreamerBlue",
	"SillyStreamerGreen",
	"SillyStreamerPink",
	"SillyBalloonMachine",
	"Pigronata",
	"PartyPresent",
	"DungeonClockBlue",
	"DungeonClockGreen",
	"DungeonClockPink",
	"GolfCup",
	"GolfCupFlagWhite",
	"GolfCupFlagRed",
	"GolfCupFlagGreen",
	"GolfCupFlagBlue",
	"GolfCupFlagYellow",
	"GolfCupFlagPurple",
	"GolfTee",
	"AntiPortalBlock",
	"OrangePressurePlate",
	"CatBast",
	"LawnFlamingo",
	"PottedForestCedar",
	"PottedJungleCedar",
	"PottedHallowCedar",
	"PottedForestTree",
	"PottedJungleTree",
	"PottedHallowTree",
	"PottedForestPalm",
	"PottedJunglePalm",
	"PottedHallowPalm",
	"PottedForestBamboo",
	"PottedJungleBamboo",
	"PottedHallowBamboo",
	"SandcastleBucket",
	"TimerOneHalfSecond",
	"TimerOneFourthSecond",
	"FogMachine",
	"GolfTrophyBronze",
	"GolfTrophySilver",
	"GolfTrophyGold",
	"GardenGnome",
	"LavaFishbowl",
	"PottedLavaPlantPalm",
	"PottedLavaPlantBush",
	"PottedLavaPlantBramble",
	"PottedLavaPlantBulb",
	"PottedLavaPlantTendrils",
	"ChippysCouch",
	"PottedCrystalPlantFern",
	"PottedCrystalPlantSpiral",
	"PottedCrystalPlantTeardrop",
	"PottedCrystalPlantTree",
	"GasTrap",
	"UsedGasTrap",
	"Moondial",
	"MiteyTitey",
	"PortableKiln",
	"DeadCellsPotionStation",
	"MagicShimmerDropper",
	"CrimsonAltar",
	"TeamBlockRedVariant",
	"TeamBlockGreenVariant",
	"TeamBlockBlueVariant",
	"TeamBlockYellowVariant",
	"TeamBlockPinkVariant",
	"TeamBlockWhiteVariant",
	"ToyBreakerBlock",
	"GiantTiki",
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
	var total: int = ALL_ITEMS.size()
	var tip1: bool = await _page(ALL_ITEMS.slice(0, min(50, total)), 0, "01_placeable_mechanisms_page1")
	var p2_start: int = 50 if total > 50 else 0
	var tip2: bool = await _page(ALL_ITEMS.slice(p2_start, min(100, total)), 0, "02_placeable_mechanisms_page2")
	var tip3: bool = await _page(ALL_ITEMS.slice(100, min(150, total)), 0, "03_placeable_mechanisms_page3")
	var tip4: bool = await _page(ALL_ITEMS.slice(150, total), 0, "04_placeable_mechanisms_page4")
	print("Remaining placeable mechanisms showcase complete: items=%d tooltips=%s/%s/%s/%s" % [total, str(tip1), str(tip2), str(tip3), str(tip4)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
