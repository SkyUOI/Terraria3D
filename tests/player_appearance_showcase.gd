extends SceneTree

# Rendered Vulkan showcase for ART-PLAYER-ARMOR-VANITY-3D:
# 01: Cobalt armor + visible shield/neck/boots/balloon accessories + Demon Wings
# 02: iron functional armor + vanity costume override
# 03: vanity accessory override + hidden functional accessory
# 04: red dye on armor/accessories/wings
# 05: prismatic (Empress) dye shader pass
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func equip_armor(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.EquipSelectedArmor(item_id):
		push_error("Equip armor failed: " + item_id)

func equip_accessory(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.EquipAccessory(item_id):
		push_error("Equip accessory failed: " + item_id)

func equip_vanity_armor(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.EquipVanityArmor(item_id):
		push_error("Equip vanity armor failed: " + item_id)

func equip_vanity_accessory(item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.EquipVanityAccessory(item_id, -1):
		push_error("Equip vanity accessory failed: " + item_id)

func give_and_apply_dye(dye_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(dye_id, 1)
	if not player.SelectItemById(dye_id):
		push_error("Dye select failed: " + dye_id)
	player.UseSelectedItem()
	if player.AppliedDyeId != dye_id:
		push_error("Dye apply failed: %s got %s" % [dye_id, player.AppliedDyeId])

func apply_scene(armor: Array, accessories: Array, vanity_armor: Array, vanity_accessories: Array, dye_id: String, hide_first_accessory: bool = false) -> void:
	player.ClearMainInventory()
	player.ClearEquippedGear()
	for piece in armor:
		equip_armor(piece)
	for accessory in accessories:
		equip_accessory(accessory)
	for piece in vanity_armor:
		equip_vanity_armor(piece)
	for accessory in vanity_accessories:
		equip_vanity_accessory(accessory)
	if hide_first_accessory:
		player.SetAccessoryHidden(0, true)
	if not dye_id.is_empty():
		give_and_apply_dye(dye_id)
	player.ClearMainInventory()
	player.RefreshAppearance()
	await process_frame

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Player appearance showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	player.SetThirdPersonView(true)
	player.RefreshAppearance()

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	for _i in range(30):
		await physics_frame
	await process_frame

	cam = Camera3D.new()
	cam.fov = 40.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 1.35, -6.2)
	cam.look_at(stage + Vector3(0.0, 0.75, 0.0), Vector3.UP)
	await process_frame

	await apply_scene(
		["CobaltHelmet", "CobaltBreastplate", "CobaltLeggings"],
		["CobaltShield", "HermesBoots", "DemonWings"],
		[], [], "")
	await shot("01_cobalt_shield_boots_wings")

	await apply_scene(
		["IronHelmet", "IronChainmail", "IronGreaves"],
		["FeralClaws", "AngelWings"],
		["PlumbersHat", "RainCoat", "SantaPants"], [], "")
	await shot("02_vanity_armor_override")

	await apply_scene(
		["SilverHelmet", "SilverChainmail", "SilverGreaves"],
		["ObsidianShield", "StarVeil", "CenxsWings"],
		[], ["AnkhShield"], "", true)
	await shot("03_vanity_accessory_override")

	await apply_scene(
		["GoldHelmet", "GoldChainmail", "GoldGreaves"],
		["CobaltShield", "HermesBoots", "AngelWings"],
		[], [], "RedDye")
	await shot("04_red_dye_shader")

	await apply_scene(
		["HallowedHelmet", "HallowedPlateMail", "HallowedGreaves"],
		["AnkhShield", "StarVeil", "RedsWings"],
		[], [], "HallowBossDye")
	await shot("05_prismatic_dye_shader")

	print("Player appearance showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
