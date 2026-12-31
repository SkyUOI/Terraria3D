extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression: town NPCs must stay parked on the surface when the player is deep
# underground below them. Voxel collision streams in a box around the player, so
# horizontal proximity alone does not guarantee the NPC's floor is loaded.

func test_town_npc_does_not_fall_when_player_is_far_below() -> void:
	var holder: Dictionary = await Helper.spawn_clean_world(self, false)
	var world: Node = holder.get("world")
	var player: CharacterBody3D = holder.get("player")
	assert_object(world).is_not_null()
	if world == null:
		return
	var npc: Node3D = null
	for node in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(node) and str(node.TypeId) == "Guide":
			npc = node
			break
	assert_object(npc).override_failure_message("Missing Guide NPC").is_not_null()
	if npc == null:
		await Helper.dispose_world(self, world)
		return
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(true)
	npc.velocity = Vector3.ZERO
	for _i in range(30):
		await get_tree().physics_frame
	var start_y: float = npc.global_position.y
	# Town NPCs move through AI_007's MoveAndCollide controller, which tracks floor
	# contact in its own state (CharacterBody3D.is_on_floor stays false).
	assert_bool(bool(npc.Ai007OnFloor)).override_failure_message("Guide never settled on floor").is_true()

	# Move the player straight down at the same XZ so the Guide stays within the old
	# 32 m horizontal guard while its surface collision box is streamed out.
	player.set_physics_process(false)
	player.global_position = Vector3(player.global_position.x, start_y - 160.0, player.global_position.z)
	var floor_unloaded := false
	for _i in range(600):
		await get_tree().physics_frame
		if not npc.test_move(npc.global_transform, Vector3.DOWN * 4.0):
			floor_unloaded = true
			break
	assert_bool(floor_unloaded).override_failure_message(
		"Surface collision did not unload when player moved 160 m below").is_true()
	for _i in range(90):
		await get_tree().physics_frame
	assert_bool(absf(npc.global_position.y - start_y) < 0.5).override_failure_message(
		"Guide fell through unloaded terrain: y %.2f -> %.2f" % [start_y, npc.global_position.y]).is_true()
	await Helper.dispose_world(self, world)
