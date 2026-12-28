extends GdUnitTestSuite

const MAIN_SCENE_PATH := "res://src/main.tscn"

var _world: Node = null
var _ui: Control = null


func before_test() -> void:
	_world = load(MAIN_SCENE_PATH).instantiate()
	get_tree().root.add_child(_world)
	await get_tree().process_frame
	await get_tree().process_frame
	_ui = _world.get_node("MainGameUI")
	if _world.has_node("SpawnManager/SpawnTimer"):
		_world.get_node("SpawnManager/SpawnTimer").stop()
	_ui.SetCommandPersistenceForTest(false)


func after_test() -> void:
	if _world != null and is_instance_valid(_world):
		_world.queue_free()
	_world = null
	_ui = null
	await get_tree().process_frame


func test_groups_users_accounts_and_auth() -> void:
	assert_bool(bool(_ui.ExecuteCommand("/group add builder tshock.world.modify"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/group parent builder default"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/group addperm builder tshock.tp.self"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/group list"))).is_true()

	assert_bool(bool(_ui.ExecuteCommand("/user add alice secret123 builder"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/login alice secret123"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/userinfo alice"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/password secret123 newpass456"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/logout"))).is_true()

	var auth_code := str(_ui.GetAuthCodeForTest())
	assert_str(auth_code).is_not_empty()
	assert_bool(bool(_ui.ExecuteCommand("/auth " + auth_code))).is_true()
	assert_str(str(_ui.GetAuthCodeForTest())).is_not_equal(auth_code)


func test_3d_region_moderation_bans_and_server_ops() -> void:
	assert_bool(bool(_ui.ExecuteCommand("/region set 1 0 10 0"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/region set 2 10 20 10"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/region define spawnbox"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/region allow alice spawnbox"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/region z spawnbox 5"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/region resize spawnbox y+ 4"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/region info spawnbox"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/region list"))).is_true()

	assert_bool(bool(_ui.ExecuteCommand("/ban add griefer99 griefing"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/ban list"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/ban del griefer99"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/tempban griefer88 10m spam"))).is_true()

	assert_bool(bool(_ui.ExecuteCommand("/whitelist on"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/whitelist add alice"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/whitelist list"))).is_true()

	assert_bool(bool(_ui.ExecuteCommand("/itemban add Dynamite"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/itemban list"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/tileban add TNT"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/projban add Bomb"))).is_true()

	assert_bool(bool(_ui.ExecuteCommand("/serverinfo"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/reload"))).is_true()
	assert_bool(bool(_ui.ExecuteCommand("/region delete spawnbox"))).is_true()
