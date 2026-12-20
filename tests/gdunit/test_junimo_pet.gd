extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-PET-JUNIMO-BEHAVIOR-BATCH:
# - Item 5276 Stardrop (vanilla JunimoPetItem) activates Projectile 994 16-frame pet.
# - Idle frames cycle 0..3 at 6 ticks/frame (~10 fps); walking uses frames 5..12;
#   pet follows the player, then hides/resets when Stardrop is removed.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func test_junimo_pet_activation_idle_walk_follow_and_hide() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var spec = player.SpecialEquip
	assert_object(spec).override_failure_message("Missing SpecialEquipmentController").is_not_null()
	if spec == null:
		await Helper.dispose_world(self, world)
		return

	var item_name := str(TranslationServer.translate("Items.ItemName.JunimoPetItem"))
	var raw_tip := str(TranslationServer.translate("Items.ItemTooltip.JunimoPetItem"))
	assert_bool(item_name != "Items.ItemName.JunimoPetItem" and not item_name.is_empty()).is_true()
	assert_bool(raw_tip != "Items.ItemTooltip.JunimoPetItem" and raw_tip.contains("\n")).override_failure_message(
		"Stardrop tooltip should have summon line and quote: " + raw_tip).is_true()

	player.ClearMainInventory()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(spec.JunimoPetVisible)).override_failure_message(
		"Junimo pet should be hidden without Stardrop").is_false()

	player.GiveItem("JunimoPetItem", 1)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(spec.JunimoPetVisible)).override_failure_message(
		"Stardrop should activate Junimo pet").is_true()
	assert_str(str(spec.JunimoPetSpriteName)).is_equal("Projectile_994")
	assert_int(int(spec.JunimoPetFrameCount)).is_equal(16)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(player.HasBuff("JunimoPet")).override_failure_message(
		"Stardrop should apply permanent Buff 345 JunimoPet").is_true()
	assert_int(int(ui.VisibleBuffSlotCount)).is_greater_equal(1)
	var buff_icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(buff_icon).is_not_null()
	if buff_icon != null:
		var icon_tex := buff_icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with("Buff_345.png")
	var initial_frame := int(spec.JunimoPetFrame)
	assert_bool(initial_frame >= 0 and initial_frame <= 15).override_failure_message(
		"Junimo frame out of 16-frame sheet: %d" % initial_frame).is_true()
	var near_player := player.global_position.distance_to(spec.JunimoPetPosition)
	assert_bool(near_player < 3.5).override_failure_message(
		"Junimo pet should follow near player, distance %.2f" % near_player).is_true()

	# Idle loop: frames 0..3 advance every 6 ticks (~10 fps).
	var idle_frame_changed := false
	var idle_frames_valid := true
	for _i in range(30):
		await get_tree().physics_frame
		var f := int(spec.JunimoPetFrame)
		if f < 0 or f > 3:
			idle_frames_valid = false
		if f != initial_frame:
			idle_frame_changed = true
		if idle_frame_changed:
			break
	assert_bool(idle_frames_valid).override_failure_message(
		"Idle Junimo pet should only use frames 0..3").is_true()
	assert_bool(idle_frame_changed).override_failure_message(
		"Idle Junimo pet should animate across frames 0..3").is_true()

	# Move the player; pet chases using frames 5..12 walk cycle (frame 4 only when airborne).
	var old_pos: Vector3 = spec.JunimoPetPosition
	player.global_position += Vector3(4.0, 0.0, 0.0)
	var walk_frame := -1
	var moved := false
	for _i in range(45):
		await get_tree().physics_frame
		var f := int(spec.JunimoPetFrame)
		var v: Vector3 = spec.JunimoPetVelocity
		if f >= 5 and f <= 12 and Vector2(v.x, v.z).length() > 0.1:
			walk_frame = f
			break
		if spec.JunimoPetPosition.distance_to(old_pos) > 0.4:
			moved = true
	assert_bool(moved or walk_frame >= 0).override_failure_message(
		"Junimo pet should move toward the moved player").is_true()
	assert_bool(walk_frame >= 5 and walk_frame <= 12).override_failure_message(
		"Moving Junimo pet should use walk frames 5..12, got %d" % walk_frame).is_true()
	assert_bool(spec.JunimoPetPosition.distance_to(player.global_position) < 5.5).is_true()

	# Removing Stardrop hides pet and resets animation state.
	player.ClearMainInventory()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(spec.JunimoPetVisible)).override_failure_message(
		"Junimo pet should hide after Stardrop removed").is_false()
	assert_bool(player.HasBuff("JunimoPet")).override_failure_message(
		"Junimo buff should be removed after Stardrop removed").is_false()
	assert_int(int(spec.JunimoPetFrame)).is_equal(0)
	assert_bool(float(spec.JunimoPetVelocity.length()) < 0.001).is_true()

	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
