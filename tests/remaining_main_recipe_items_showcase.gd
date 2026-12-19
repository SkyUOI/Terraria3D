extends SceneTree

# Rendered Vulkan showcase for COM-REMAINING-MAIN-RECIPE-ITEMS-BATCH:
# 01-03: Three inventory pages covering all items with visible tooltips.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"BlueWrench",
	"GreenWrench",
	"MarshmallowonaStick",
	"LifeFruit",
	"SpectrePaintbrush",
	"SpectrePaintRoller",
	"SpectrePaintScraper",
	"BugNet",
	"Minecart",
	"BottomlessBucket",
	"SuperAbsorbantSponge",
	"MagicWaterDropper",
	"MagicLavaDropper",
	"MagicHoneyDropper",
	"EmptyDropper",
	"BrownString",
	"RainbowString",
	"WireKite",
	"YellowWrench",
	"MulticolorWrench",
	"LogicSensor_Water",
	"LogicSensor_Lava",
	"LogicSensor_Honey",
	"LogicSensor_Liquid",
	"SillyBalloonTiedPink",
	"SillyBalloonTiedPurple",
	"SillyBalloonTiedGreen",
	"PartyBundleOfBalloonTile",
	"MagicSandDropper",
	"GolfBall",
	"MaidHead",
	"MaidShirt",
	"MaidPants",
	"VoidLens",
	"GolfBallDyedBlack",
	"GolfBallDyedBlue",
	"GolfBallDyedBrown",
	"GolfBallDyedCyan",
	"GolfBallDyedGreen",
	"GolfBallDyedLimeGreen",
	"GolfBallDyedOrange",
	"GolfBallDyedPink",
	"GolfBallDyedPurple",
	"GolfBallDyedRed",
	"GolfBallDyedSkyBlue",
	"GolfBallDyedTeal",
	"GolfBallDyedViolet",
	"GolfBallDyedYellow",
	"MagicConch",
	"GoldGoldfish",
	"GoldGoldfishBowl",
	"LavaMoss",
	"Pupfish",
	"KryptonMoss",
	"XenonMoss",
	"ArgonMoss",
	"PupfishBowl",
	"WhitePearl",
	"BlackPearl",
	"AmethystMinecart",
	"TopazMinecart",
	"SapphireMinecart",
	"EmeraldMinecart",
	"RubyMinecart",
	"DiamondMinecart",
	"AmberMinecart",
	"BeetleMinecart",
	"LuckPotionLesser",
	"LuckPotion",
	"LuckPotionGreater",
	"SuperHeroCostume",
	"SuperHeroTights",
	"CoffinMinecart",
	"DontHurtCrittersBook",
	"FireproofBugNet",
	"PotionOfReturn",
	"WilsonBeardShort",
	"WilsonBeardLong",
	"WilsonBeardMagnificent",
	"FartMinecart",
	"VioletMoss",
	"RainbowMoss",
	"Flymeal",
	"ResplendentDessert",
	"StinkbugHousingBlocker",
	"StinkbugHousingBlockerEcho",
	"FishingBobber",
	"FishingBobberGlowingStar",
	"FishingBobberGlowingLava",
	"FishingBobberGlowingKrypton",
	"FishingBobberGlowingXenon",
	"FishingBobberGlowingArgon",
	"FishingBobberGlowingViolet",
	"FishingBobberGlowingRainbow",
	"TerraFartMinecart",
	"HoneyAbsorbantSponge",
	"UltraAbsorbantSponge",
	"DontHurtNatureBook",
	"DontHurtComboBook",
	"MechdusaSummon",
	"BottomlessShimmerBucket",
	"ShellphoneDummy",
	"Fertilizer",
	"DeadCellsBeheadedHead",
	"LifeFruitHealingPotion",
	"PufferfishPet",
	"ChippysWings",
	"ScryingOrb",
	"HeroicisWings",
	"HeroicisWingsInactive",
	"PalworldMinionCattiva",
	"PalworldMinionFoxsparks",
	"PalworldPetChillet",
	"PalworldPetChilletIgnis",
	"PalworldDigtoise",
	"ChippysWingsInactive",
	"DamagingSpikeBlock",
	"PalworldMinionTrustyCattiva",
	"PalworldMinionTrustyFoxsparks",
	"PalworldMountTrustyChillet",
	"PalworldMountTrustyChilletIgnis",
	"PalworldTrustyDigtoise",
	"OldStyleParkourBook",
	"PalworldLittleKinshipPeach",
	"PalworldKinshipPeach",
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
	var tip1: bool = await _page(ALL_ITEMS.slice(0, min(50, total)), 0, "01_remaining_main_recipe_items_page1")
	var p2_start: int = 50 if total > 50 else 0
	var tip2: bool = await _page(ALL_ITEMS.slice(p2_start, min(100, total)), 0, "02_remaining_main_recipe_items_page2")
	var p3_start: int = 100 if total > 100 else max(0, total - 25)
	var tip3: bool = await _page(ALL_ITEMS.slice(p3_start, total), 0, "03_remaining_main_recipe_items_page3")
	print("Remaining main recipe items showcase complete: items=%d tooltips=%s/%s/%s" % [total, str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
