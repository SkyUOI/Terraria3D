extends SceneTree

# Rendered Vulkan showcase for COM-REMAINING-MISC-ITEMS-BATCH:
# 01-04: Inventory pages covering all items with visible tooltips.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ALL_ITEMS := [
	"ShadowKey",
	"BeachBall",
	"BoneKey",
	"ParrotCracker",
	"WispinaBottle",
	"AmberMosquito",
	"EyeSpring",
	"ToySled",
	"JungleKey",
	"CorruptionKey",
	"CrimsonKey",
	"HallowedKey",
	"FrozenKey",
	"MagicalPumpkinSeed",
	"JungleKeyMold",
	"CorruptionKeyMold",
	"CrimsonKeyMold",
	"HallowedKeyMold",
	"FrozenKeyMold",
	"UnluckyYarn",
	"DogWhistle",
	"TartarSauce",
	"NebulaPickup1",
	"NebulaPickup2",
	"NebulaPickup3",
	"CompanionCube",
	"BBQRibs",
	"IceCream",
	"GolfClubIron",
	"FlowerPacketBlue",
	"FlowerPacketMagenta",
	"FlowerPacketPink",
	"FlowerPacketRed",
	"FlowerPacketYellow",
	"FlowerPacketViolet",
	"FlowerPacketWhite",
	"FlowerPacketTallGrass",
	"LawnMower",
	"DrumSet",
	"PinWheel",
	"GolfClubPutter",
	"GolfClubWedge",
	"GolfClubDriver",
	"GolfWhistle",
	"FlowerPacketWild",
	"MysticCoilSnake",
	"PaperAirplaneA",
	"PaperAirplaneB",
	"CanOfWorms",
	"EncumberingStone",
	"KiteBlue",
	"KiteBlueAndYellow",
	"KiteRed",
	"KiteRedAndYellow",
	"KiteYellow",
	"IvyGuitar",
	"KiteWyvern",
	"GolfClubStoneIron",
	"GolfClubRustyPutter",
	"GolfClubBronzeWedge",
	"GolfClubWoodDriver",
	"GolfClubMythrilIron",
	"GolfClubLeadPutter",
	"GolfClubGoldWedge",
	"GolfClubPearlwoodDriver",
	"GolfClubTitaniumIron",
	"GolfClubShroomitePutter",
	"GolfClubDiamondWedge",
	"GolfClubChlorophyteDriver",
	"KiteBoneSerpent",
	"KiteWorldFeeder",
	"KiteBunny",
	"KitePigron",
	"KiteManEater",
	"KiteJellyfishBlue",
	"KiteJellyfishPink",
	"KiteShark",
	"KiteSandShark",
	"KiteBunnyCorrupt",
	"KiteBunnyCrimson",
	"DrumStick",
	"KiteGoldfish",
	"KiteAngryTrapper",
	"KiteKoi",
	"KiteCrawltipede",
	"KiteSpectrum",
	"ReleaseDoves",
	"KiteWanderingEye",
	"KiteUnicorn",
	"DungeonDesertKey",
	"Football",
	"TreeGlobe",
	"WorldGlobe",
	"FairyGlowstick",
	"JoustingLance",
	"ShadowJoustingLance",
	"LicenseCat",
	"LicenseDog",
	"LicenseBunny",
	"PrincessWeapon",
	"MoonGlobe",
	"ClosedVoidBag",
	"ArtisanLoaf",
	"CombatBookVolumeTwo",
	"AegisCrystal",
	"ArcaneCrystal",
	"GalaxyPearl",
	"Ambrosia",
	"PeddlersSatchel",
	"ShellphoneSpawn",
	"ShellphoneOcean",
	"ShellphoneHell",
	"UncumberingStone",
	"JimsDrone",
	"DontHurtCrittersBookInactive",
	"DontHurtNatureBookInactive",
	"DontHurtComboBookInactive",
	"PlayerVoiceCowbellItem",
	"PlayerVoiceChickenFeetItem",
	"PlayerVoiceFrogItem",
	"PlayerVoiceGoatItem",
	"PlayerVoiceRetroItem",
	"PlayerVoiceCatItem",
	"PlayerVoiceDogItem",
	"PlayerVoiceTurkeyItem",
	"PlayerVoiceGoblinItem",
	"PlayerVoiceCrowItem",
	"PlayerVoiceBalloonItem",
	"PlayerVoiceUndeadItem",
	"PlayerVoiceVampireItem",
	"SuperFertilizer",
	"PlayerVoiceFairyItem",
	"RainbowGlowstick",
	"SoundGun",
	"AmmoCyclerFullInv",
	"AmmoCyclerRandom",
	"OldStyleParkourBookInactive",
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
	var tip1: bool = await _page(ALL_ITEMS.slice(0, min(50, total)), 0, "01_remaining_misc_page1")
	var tip2: bool = await _page(ALL_ITEMS.slice(50, min(100, total)), 0, "02_remaining_misc_page2")
	var tip3: bool = await _page(ALL_ITEMS.slice(100, total), 0, "03_remaining_misc_page3")
	print("Remaining misc items showcase complete: items=%d tooltips=%s/%s/%s" % [total, str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
