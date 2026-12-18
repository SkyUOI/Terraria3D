extends SceneTree

# Rendered Vulkan showcase for COM-FISHING-LOOT-ITEMS (98 items):
# 01: 25 fish + 3 jellyfish bait + 4 dungeon/desert catches + 3 junk (35 items) with tooltip.
# 02: 41 Angler quest fish inventory grid with tooltip.
# 03: 22 fishing treasures (weapons, accessories/pets, furniture, special items) with tooltip.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const FISH := [
	"Trout", "Salmon", "AtlanticCod", "Tuna", "RedSnapper", "NeonTetra",
	"ArmoredCavefish", "Damselfish", "CrimsonTigerfish", "FrostMinnow",
	"PrincessFish", "GoldenCarp", "SpecularFish", "Prismite", "VariegatedLardfish",
	"FlarefinKoi", "DoubleCod", "Honeyfin", "Obsidifish", "Shrimp", "ChaosFish",
	"Ebonkoi", "Hemopiranha", "Rockfish", "Stinkfish",
]
const JELLY := ["BlueJellyfish", "GreenJellyfish", "PinkJellyfish"]
const CATCHES := ["Flounder", "RockLobster", "Oyster", "JojaCola"]
const JUNK := ["OldShoe", "FishingSeaweed", "TinCan"]
const QUEST := [
	"Batfish", "BumblebeeTuna", "Catfish", "Cloudfish", "Cursedfish", "Dirtfish",
	"DynamiteFish", "EaterofPlankton", "FallenStarfish", "TheFishofCthulu",
	"Fishotron", "Harpyfish", "Hungerfish", "Ichorfish", "Jewelfish",
	"MirageFish", "MutantFlinxfin", "Pengfish", "Pixiefish", "Spiderfish",
	"TundraTrout", "UnicornFish", "GuideVoodooFish", "Wyverntail", "ZombieFish",
	"AmanitaFungifin", "Angelfish", "BloodyManowar", "Bonefish", "Bunnyfish",
	"CapnTunabeard", "Clownfish", "DemonicHellfish", "Derpfish", "Fishron",
	"InfectedScabbardfish", "Mudfish", "Slimefish", "TropicalBarracuda",
	"ScarabFish", "ScorpioFish",
]
const TREASURE := [
	"PurpleClubberfish", "ObsidianSwordfish", "Swordfish", "ZephyrFish", "FrogLeg",
	"ScalyTruffle", "BewitchingTable", "AlchemyTable", "BombFish", "FrostDaggerfish",
	"CrystalSerpent", "Toxikarp", "Bladetongue", "BalloonPufferfish", "CombatBook",
	"DemonConch", "BottomlessLavaBucket", "LavaAbsorbantSponge", "DreadoftheRedSea",
	"LadyOfTheLake", "DeadCellsBarnacleSummonItem", "PaintingItsScragglinTime",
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

func _show_page(items: Array, select_id: String, hover_slot: int, file_name: String) -> bool:
	player.ClearMainInventory()
	for item_id in items:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById(select_id)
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

	var page1: Array = []
	page1.append_array(FISH)
	page1.append_array(JELLY)
	page1.append_array(CATCHES)
	page1.append_array(JUNK)
	var tip1: bool = await _show_page(page1, "GoldenCarp", 11, "01_fish_jellyfish_junk_inventory")
	var tip2: bool = await _show_page(QUEST, "Bunnyfish", 29, "02_quest_fish_inventory")
	var tip3: bool = await _show_page(TREASURE, "FrogLeg", 4, "03_treasure_inventory")

	print("Fishing loot items showcase complete: fish=%d jelly=%d catches=%d junk=%d quest=%d treasure=%d total=%d tooltips=%s/%s/%s" % [
		FISH.size(), JELLY.size(), CATCHES.size(), JUNK.size(), QUEST.size(), TREASURE.size(),
		page1.size() + QUEST.size() + TREASURE.size(), str(tip1), str(tip2), str(tip3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
