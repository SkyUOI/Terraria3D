extends SceneTree

# Rendered Vulkan showcase for the Ankh Charm / caster robe batch:
# 01: Inventory with all 33 new items (16 Ankh immunity accessories + Robe,
#     6 gems, 10 Wizard/Magic Hats and robes) plus Ankh Shield.
# 02: Wizard Hat + Diamond Robe + Ankh Shield equipped in the equipment panel.
# 03: Bestiary Pixie detail showing Fast Clock / Megaphone / Pixie Dust drops.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

const ALL_ITEMS := [
	"AdhesiveBandage", "ArmorPolish", "Bezoar", "Blindfold", "FastClock", "Megaphone",
	"Nazar", "Vitamins", "TrifoldMap", "PocketMirror", "ArmorBracing", "MedicatedBandage",
	"ThePlan", "CountercurseMantra", "ReflectiveShades", "AnkhCharm", "AnkhShield",
	"Robe", "Amethyst", "Topaz", "Sapphire", "Emerald", "Ruby", "Diamond", "Amber",
	"WizardHat", "MagicHat", "AmethystRobe", "TopazRobe", "SapphireRobe", "EmeraldRobe",
	"RubyRobe", "DiamondRobe", "AmberRobe", "GypsyRobe",
]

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

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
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
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await process_frame
	await process_frame
	await create_timer(2.5).timeout

	var ui = world.get_node("MainGameUI")
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	for item_id in ALL_ITEMS:
		player.GiveItem(str(item_id), 1)
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_all_ankh_and_mage_items")

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("CopperShortsword", 1)
	for piece in ["WizardHat", "DiamondRobe", "AnkhShield"]:
		player.GiveItem(str(piece), 1)
		if str(piece) == "AnkhShield":
			if not player.EquipAccessory("AnkhShield"):
				push_error("Equip accessory failed: AnkhShield")
		elif not player.EquipSelectedArmor(str(piece)):
			push_error("Equip armor failed: " + str(piece))
	player.SelectItemById("CopperShortsword")
	ui.SetPlayerInventoryOpen(true)
	ui.RefreshAllHud()
	await process_frame
	await create_timer(0.35).timeout
	await shot("02_wizard_robe_and_ankh_shield_equipped")
	var defense := int(player.EffectiveDefense)
	var mana := int(player.EffectiveMaxMana)
	var magic_crit := int(player.MagicCritChance)

	ui.SetPlayerInventoryOpen(false)
	await process_frame
	for node in ui.find_children("Entry_*", "", true, false):
		var key := str(node.get_meta("bestiary_key", ""))
		if key.is_empty():
			continue
		if int(node.get_meta("bestiary_category", 0)) == 1:
			world.WorldEvents.RecordTownNpcChat(key)
		else:
			for _i in range(50):
				world.WorldEvents.RecordBestiaryKill(key)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		search.text = "Pixie"
		search.emit_signal("text_changed", "Pixie")
	await process_frame
	await process_frame
	var entry = ui.find_child("Entry_Pixie", true, false)
	if entry != null:
		entry.emit_signal("pressed")
	await process_frame
	await process_frame
	await shot("03_bestiary_pixie_drops")

	print("Ankh mage showcase complete: items=%d defense=%d mana=%d magic_crit=%d drops=%d" % [
		ALL_ITEMS.size(), defense, mana, magic_crit,
		(ui.find_child("BestiaryDropList", true, false) as Node).get_child_count()])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
