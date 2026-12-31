extends SceneTree

# Verifies the Goblin Tinkerer town NPC and the interactive Reforge UI:
# talk -> Reforge -> drag item into slot -> pay 50 copper -> prefix applies + item returns safely.

var output := OS.get_environment("SCREENSHOT_DIR")
var player: CharacterBody3D
var ui: Control
var frames_on_floor := 0
var finishing := false
var start_ms := 0

func shot(file: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file + ".png"))

func _initialize():
	start_ms = Time.get_ticks_msec()
	call_deferred("setup")

func setup():
	if DisplayServer.get_name() == "headless":
		root.size = Vector2i(1536, 900)
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")

func _physics_process(_delta):
	if finishing or player == null:
		return false
	if player.is_on_floor():
		frames_on_floor += 1
		if frames_on_floor >= 15:
			finishing = true
			call_deferred("run_checks")
	elif Time.get_ticks_msec() - start_ms > 60000:
		fail("Timed out waiting for player to settle.")
	return false

func click(point: Vector2, button := MOUSE_BUTTON_LEFT) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = button
		event.pressed = down
		root.push_input(event, true)
		await process_frame
	await process_frame

func press(id: String) -> void:
	await process_frame
	var node := ui.find_child(id, true, false)
	if node == null or not node.is_visible_in_tree():
		return fail("Missing visible control: " + id)
	await click(node.get_global_rect().get_center())

func run_checks():
	var goblin = null
	for npc in get_nodes_in_group("npc"):
		if npc.TypeId == "GoblinTinkerer":
			goblin = npc
			break
	if goblin == null:
		# Vanilla starter NPCs are Guide + Old Man; Goblin Tinkerer is a bound
		# town NPC rescued in the cavern layer. Spawn one for this isolated UI check.
		current_scene.SpawnTownNpcInstanceForTest("GoblinTinkerer", player.global_position + Vector3(1.7, 0, -2.0))
		await process_frame
		for npc in get_nodes_in_group("npc"):
			if npc.TypeId == "GoblinTinkerer":
				goblin = npc
				break
	if goblin == null:
		return fail("Goblin Tinkerer NPC was not spawned.")
	if goblin.get_node("Hd2dSprite").SpriteName != "NPC_107":
		return fail("Goblin Tinkerer is not using the vanilla NPC_107 sprite.")

	goblin.get_node("Ai").set_physics_process(false)
	goblin.velocity = Vector3.ZERO
	goblin.global_position = player.global_position + Vector3(1.7, 0, -2.0)
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(goblin.global_position + Vector3.UP * 0.35)
	await physics_frame
	await physics_frame
	await process_frame

	var talk_point := root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(talk_point):
		return fail("Could not talk to Goblin Tinkerer.")
	if not ui.IsTalking or not ui.find_child("NpcChat", true, false).visible:
		return fail("Goblin Tinkerer dialog did not open.")
	var reforge_action := ui.find_child("Reforge", true, false)
	if reforge_action == null:
		return fail("Goblin Tinkerer has no Reforge action.")
	await shot("01_goblin_dialog")
	reforge_action.emit_signal("pressed")
	await process_frame
	await process_frame
	if not ui.ReforgeOpen or not ui.PlayerInventoryOpen:
		return fail("Reforge panel + inventory should open together.")
	if not ui.BlocksWorldInput or ui.find_child("Speech", true, false).is_visible_in_tree():
		return fail("Reforge panel must block world input and hide the speech bubble.")

	# Put a starter weapon and 10 silver coins into the player.
	player.GiveItem("SilverCoin", 10)
	var purse_before: int = player.TotalCopperCoins
	if player.CountInventoryItem("CopperShortsword") < 1:
		return fail("Expected starter CopperShortsword in inventory.")
	# Drag the sword (hotbar slot 0) into the single reforge slot through real slot clicks.
	await press("InvSlot_0")
	if ui.ReforgeHasItem:
		return fail("Reforge slot should be empty before placing an item.")
	await press("ReforgeSlot")
	if not ui.ReforgeHasItem or ui.ReforgeItemId != "CopperShortsword":
		return fail("Clicking the reforge slot did not place the sword (got '%s')." % ui.ReforgeItemId)
	await press("ReforgeButton")
	if not ui.ReforgeOpen:
		return fail("Reforge panel should remain open after reforging.")
	await shot("02_reforge_panel")
	if ui.ReforgeItemPrefixId <= 0:
		return fail("Reforge did not assign a prefix to the weapon.")
	if player.TotalCopperCoins != purse_before - 50:
		return fail("Reforge did not charge 50 copper (before=%d after=%d)." % [purse_before, player.TotalCopperCoins])
	if not ui.find_child("ReforgeName", true, false).text.contains(TerrariaPrefixName(ui.ReforgeItemPrefixId)):
		return fail("Reforge panel label did not show the new prefix name.")
	await shot("03_reforge_result")
	var forged_prefix: int = ui.ReforgeItemPrefixId

	await press("CloseReforgeButton")
	await process_frame
	await process_frame
	if ui.ReforgeOpen or ui.PlayerInventoryOpen or ui.IsTalking:
		return fail("Close reforge should close dialog and inventory.")
	if player.CountInventoryItem("CopperShortsword") != 1:
		return fail("Reforged sword disappeared when closing the panel.")
	if player.GetInventoryItemPrefix("CopperShortsword") != forged_prefix:
		return fail("Prefix was lost when returning the reforge item to inventory.")

	# Prefix stat effects: Warding accessory (+4 def), Arcane (+20 mana), Quick (+speed), Menacing (+damage).
	var base_def: int = player.EffectiveDefense
	player.GiveItem("HermesBoots", 1)
	if not player.EquipAccessoryWithPrefix("HermesBoots", 65):
		return fail("Could not equip Warding HermesBoots.")
	if player.EffectiveDefense != base_def + 4:
		return fail("Warding accessory prefix did not add +4 defense.")
	current_scene.SaveAllState()
	print("Reforge UI & Goblin Tinkerer passed! Prefix=", forged_prefix)
	if current_scene != null:
		current_scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)

func TerrariaPrefixName(id: int) -> String:
	# Vanilla 1.4.6.2 PrefixID keys (Items.Prefix.*).
	var keys := {
		1: "Large", 2: "Massive", 3: "Dangerous", 4: "Savage", 5: "Sharp", 6: "Pointy",
		7: "Tiny", 8: "Terrible", 9: "Small", 10: "Dull", 11: "Unhappy", 12: "Bulky",
		13: "Shameful", 14: "Heavy", 15: "Light", 16: "Sighted", 17: "Rapid", 18: "Hasty",
		19: "Intimidating", 20: "Deadly", 21: "Staunch", 22: "Awful", 23: "Lethargic",
		24: "Awkward", 25: "Powerful", 26: "Mystic", 27: "Adept", 28: "Masterful",
		29: "Inept", 30: "Ignorant", 31: "Deranged", 32: "Intense", 33: "Taboo",
		34: "Celestial", 35: "Furious", 36: "Keen", 37: "Superior", 38: "Forceful",
		39: "Broken", 40: "Damaged", 41: "Shoddy", 42: "Quick", 43: "Deadly2", 44: "Agile",
		45: "Nimble", 46: "Murderous", 47: "Slow", 48: "Sluggish", 49: "Lazy", 50: "Annoying",
		51: "Nasty", 52: "Manic", 53: "Hurtful", 54: "Strong", 55: "Unpleasant", 56: "Weak",
		57: "Ruthless", 58: "Frenzying", 59: "Godly", 60: "Demonic", 61: "Zealous",
		62: "Hard", 63: "Guarding", 64: "Armored", 65: "Warding", 66: "Arcane", 67: "Precise",
		68: "Lucky", 69: "Jagged", 70: "Spiked", 71: "Angry", 72: "Menacing", 73: "Brisk",
		74: "Fleeting", 75: "Hasty2", 76: "Quick2", 77: "Wild", 78: "Rash", 79: "Intrepid",
		80: "Violent", 81: "Legendary", 82: "Unreal", 83: "Mythical", 84: "Legendary2",
		85: "Fabled", 86: "Loyal", 87: "Worthy", 88: "Focused", 89: "Patient", 90: "Rabid",
		91: "IllTempered", 92: "Petty", 93: "Feeble", 94: "Skittish", 95: "Eager",
		96: "Ballistic", 97: "Scraggling"
	}
	return TranslationServer.translate("Items.Prefix." + keys.get(id, ""))

func fail(reason: String):
	if finishing:
		pass
	push_error("REFORGE_FAIL: " + reason)
	quit(1)
