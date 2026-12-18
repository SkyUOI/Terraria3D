extends SceneTree

# Rendered Vulkan showcase for COM-AMMO-RANGED-GEAR (50 items + 45 recipes):
# 01: Shortswords, phaseblades/phasesabers, repeaters, special melee and ingredients (22 + 5).
# 02: All arrow, bullet, dart and endless ammo item icons (23) with tooltip.
# 03: Bestiary Light Mummy drop row including the newly wired Light Shard.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control

const GEAR := [
	"IronShortsword", "SilverShortsword", "GoldShortsword",
	"BluePhasesaber", "RedPhasesaber", "GreenPhasesaber", "PurplePhasesaber",
	"WhitePhasesaber", "YellowPhasesaber", "OrangePhasesaber",
	"PinkPhaseblade", "RainbowPhaseblade",
	"CobaltRepeater", "MythrilRepeater", "AdamantiteRepeater", "PalladiumRepeater",
	"OrichalcumRepeater", "TitaniumRepeater", "HallowedRepeater",
	"MoltenFury", "DaoofPow", "CobaltNaginata",
]
const MATERIALS := ["CrystalShard", "LightShard", "UnicornHorn", "VialofVenom", "PinkPearl"]
const AMMO := [
	"FlamingArrow", "JestersArrow", "HellfireArrow", "HolyArrow", "CursedArrow",
	"FrostburnArrow", "ChlorophyteArrow", "IchorArrow", "VenomArrow", "MoonlordArrow",
	"MeteorShot", "SilverBullet", "CrystalBullet", "CursedBullet", "ChlorophyteBullet",
	"IchorBullet", "MoonlordBullet", "TungstenBullet",
	"PoisonDart", "CursedDart", "IchorDart", "EndlessQuiver", "EndlessMusketPouch",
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

	# 01: gear icons + materials.
	player.ClearMainInventory()
	for item_id in GEAR: player.GiveItem(str(item_id), 1)
	for item_id in MATERIALS: player.GiveItem(str(item_id), 64)
	player.SelectItemById("DaoofPow")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_20", true, false))
	await shot("01_shortswords_phasesabers_repeaters_and_materials")
	var tip = ui.find_child("Tooltip", true, false)
	var tip1: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: all ammo items.
	player.ClearMainInventory()
	for item_id in AMMO:
		player.GiveItem(str(item_id), 70 if item_id.begins_with("Endless") else 999)
	player.SelectItemById("ChlorophyteArrow")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	await _hover_control(ui.find_child("InvSlot_6", true, false))
	await shot("02_arrow_bullet_dart_endless_ammo")
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 03: Bestiary Light Mummy drop row includes LightShard + TrifoldMap.
	for _i in range(50):
		world.WorldEvents.RecordBestiaryKill("LightMummy")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null: book.emit_signal("pressed")
	await process_frame
	await process_frame
	var entry = ui.find_child("Entry_LightMummy", true, false)
	if entry != null: entry.emit_signal("pressed")
	await process_frame
	await process_frame
	var drops := []
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		for row in drop_list.get_children():
			drops.append(str(row.get_meta("item_id", "")))
	await shot("03_bestiary_light_mummy_light_shard_drop")
	print("Ammo ranged gear showcase complete: gear=%d materials=%d ammo=%d total=%d tooltip=%s drops=%s" % [
		GEAR.size(), MATERIALS.size(), AMMO.size(), GEAR.size() + MATERIALS.size() + AMMO.size(),
		str(tip1), str(drops)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
