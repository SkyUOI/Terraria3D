extends SceneTree

# Rendered Vulkan showcase for remaining ranged weapons:
# 01: Inventory with all 26 valid item icons (deprecated SkeletonBow omitted).
# 02: Bestiary Skeleton Sniper drop list showing Sniper Rifle.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
const ITEMS := [
	"FlintlockPistol", "Minishark", "Handgun", "StarCannon", "PhoenixBlaster",
	"Shotgun", "TacticalShotgun", "RocketLauncher", "ProximityMineLauncher", "FlareGun",
	"SniperRifle", "SnowballCannon", "DartPistol", "DartRifle", "NailGun",
	"SuperStarCannon", "QuadBarrelShotgun", "FireworksLauncher", "OnyxBlaster",
	"PainterPaintballGun", "ConfettiGun", "WaterGun", "ShimmerGun",
	"ThrowingKnife", "PoisonedKnife", "DarkShard",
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

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy): enemy.queue_free()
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
	for item_id in ITEMS: player.GiveItem(str(item_id), 1)
	player.SelectItemById("Minishark")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("01_remaining_ranged_weapon_icons")
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	for _i in range(50): world.WorldEvents.RecordBestiaryKill("SkeletonSniper")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null: book.emit_signal("pressed")
	await process_frame
	await process_frame
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		search.text = "Skeleton Sniper"
		search.emit_signal("text_changed", "Skeleton Sniper")
	await process_frame
	await process_frame
	var entry = ui.find_child("Entry_SkeletonSniper", true, false)
	if entry != null: entry.emit_signal("pressed")
	await process_frame
	await process_frame
	var drops_scroll = ui.find_child("BestiaryDrops", true, false) as ScrollContainer
	if drops_scroll != null:
		drops_scroll.scroll_vertical = 999
	await process_frame
	await process_frame
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	var drop_count: int = 0
	if drop_list != null: drop_count = drop_list.get_child_count()
	await shot("02_bestiary_skeleton_sniper_drops")
	print("Remaining ranged showcase complete: items=%d drops=%d" % [ITEMS.size(), drop_count])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
