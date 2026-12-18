extends SceneTree

# Rendered Vulkan showcase for COM-MOVEMENT-LUCK-SHIELD-ACCESSORIES (50 items):
# 01: All 50 movement/luck/shield accessory icons in the live inventory.
# 02: Five equipped accessories showing luck/shield/regen hooks (effective stats printed).
# 03: Crafted Silver Shield + Restoration Shield results with vanilla tooltip.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const ITEMS := [
	"LuckyHorseshoe",
	"LuckyClover",
	"WiltedClover",
	"RavenFeather",
	"BandofStarpower",
	"ManaRegenerationBand",
	"SilverBracer",
	"SilverShield",
	"RestorationShield",
	"EoCShield",
	"ObsidianHorseshoe",
	"Flipper",
	"TigerClimbingGear",
	"ShoeSpikes",
	"ClimbingClaws",
	"DivingGear",
	"LavaCharm",
	"ObsidianRose",
	"LavaWaders",
	"CelestialShell",
	"MoonShell",
	"MoonCharm",
	"NeptunesShell",
	"WaterWalkingBoots",
	"ObsidianWaterWalkingBoots",
	"HellfireTreads",
	"TerrasparkBoots",
	"AmphibianBoots",
	"FairyBoots",
	"FlowerBoots",
	"SailfishBoots",
	"FlurryBoots",
	"ShinyRedBalloon",
	"CloudinaBalloon",
	"BlizzardinaBalloon",
	"SandstorminaBalloon",
	"BundleofBalloons",
	"BlizzardinaBottle",
	"SandstorminaBottle",
	"FartinaJar",
	"HoneyBalloon",
	"FrogFlipper",
	"FrogGear",
	"FrogWebbing",
	"LavaSkull",
	"MoltenSkullRose",
	"ObsidianSkullRose",
	"FlameWakerBoots",
	"WhoopieCushion",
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

	# 01: all 50 accessory icons (inventory holds exactly 50 stacks).
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	for item_id in ITEMS: player.GiveItem(str(item_id), 1)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_5", true, false))
	await shot("01_all_movement_luck_shield_accessories")
	var tip = ui.find_child("Tooltip", true, false)
	var tip1: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: equip 5 accessories to exercise PlayerLuck / Equipment stat hooks.
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	for item_id in ["LuckyHorseshoe", "LuckyClover", "SilverShield", "RestorationShield", "ManaRegenerationBand"]:
		player.GiveItem(str(item_id), 1)
		player.EquipAccessory(str(item_id))
	for item_id in ["TerrasparkBoots", "FrogGear", "BundleofBalloons", "CelestialShell"]:
		player.GiveItem(str(item_id), 1)
	player.LuckOverrideForTest = NAN
	player.RecalculateLuck()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_0", true, false))
	await shot("02_luck_and_shield_accessories_equipped")
	var luck_bonus := float(player.EquipmentBasedLuckBonus)
	var defense := int(player.EffectiveDefense)
	var mana := int(player.EffectiveMaxMana)
	var regen := float(player.LifeRegenBonus)
	var shield_hook := bool(player.SpecialEquip.HasSentryBackpackShield)
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 03: craft Silver Shield and Restoration Shield through vanilla recipes.
	player.ClearMainInventory()
	player.SpecialEquip.ClearAccessoriesForTest()
	player.GiveItem("SilverBracer", 1)
	player.GiveItem("ObsidianShield", 1)
	var crafted_silver := bool(player.CraftItem("SilverShield"))
	player.GiveItem("ManaRegenerationBand", 1)
	player.GiveItem("CobaltShield", 1)
	var crafted_rest := bool(player.CraftItem("RestorationShield"))
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_1", true, false))
	await shot("03_crafted_silver_and_restoration_shields")
	print("Movement luck shield showcase complete: items=%d crafted_silver=%s crafted_rest=%s luck=%.2f defense=%d mana=%d regen=%.1f shield=%s tooltip=%s" % [
		ITEMS.size(), str(crafted_silver), str(crafted_rest), luck_bonus, defense, mana, regen, str(shield_hook), str(tip1)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)

