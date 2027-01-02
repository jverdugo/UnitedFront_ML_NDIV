extends SceneTree
# Exercise real host HTTP, queue and telemetry with a minimal lobby and hangar.
class Hangar:
	var host:
		get: return self
	var combat=false
	var models={"style_default":"j8"}
	var overlay:
		get: return self
	var selected="j8"
	var corrected=false
	var emergency=false
	var valid_fit=true
	var last_fit=[]
	func editor(): return null
	func usable(_id): return true
	func active(): return true
	func check_editor(): return true
	func locked(_id): return false
	func uf_supply_guns(): return ["type87v3"]
	func uf_supply_set(_id,_stock,_upgrades,_guns,_loan): pass
	var cleared=false
	func uf_supply_clear(): cleared=true
	func tick(): return false
	func same_guns(a,b): return a==b

# The HTTP test has no NDIV Net singleton. Keep the simulated host connected.
class HostLobby extends "res://UnitedFront/LobbySync.gd":
	func connected():
		return true

func _initialize():
	if not OS.is_debug_build() or ProjectSettings.get_setting("application/config/name","")!="UFDispatchValidation":
		quit(2)
		return
	run.call_deferred()

func run():
	var scene=Node.new()
	scene.scene_file_path="res://scenes/chibi_lobby.tscn"
	root.add_child(scene)
	current_scene=scene
	var g=load("res://UnitedFront/UnitedFront.gd").new()
	scene.add_child(g)
	g.director=load("res://UnitedFront/ViewModel.gd").new()
	g.rules=g.director
	g.catalog=load("res://UnitedFront/Catalog.gd").new()
	g.catalog.setup(g)
	g.probe=load("res://UnitedFront/UI.gd").new()
	g.add_child(g.probe)
	g.connections=load("res://UnitedFront/Connections.gd").new()
	g.add_child(g.connections)
	g.lobby=HostLobby.new()
	g.add_child(g.lobby)
	g.lobby.setup(g)
	g.trace=load("res://UnitedFront/Telemetry.gd").new()
	g.trace.auth=g.director
	OS.add_logger(g.trace)
	g.connections.setup(g)
	g.http=HTTPRequest.new()
	g.add_child(g.http)
	g.http.timeout=5
	g.http.request_completed.connect(g.response)
	g.config={"url":OS.get_environment("UF_TEST_URL")}
	assert(g.config.url.begins_with("http://127.0.0.1:"))
	g.token=OS.get_environment("UF_TEST_PILOT")
	assert(g.token.length()==64 and g.token.is_valid_hex_number(false))
	OS.unset_environment("UF_TEST_PILOT")
	OS.unset_environment("UF_TEST_URL")
	g.online=true
	g.enabled=true
	g.paused_by_user=false
	g.stock_bridge=Hangar.new()
	g.draft_model="j8"
	assert(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(g.OPS))==OK)
	var board=g.decode_board(OS.read_string_from_stdin(4194304).to_utf8_buffer())
	assert(g.valid_board(board) and board.team.leader)
	var initial=board.world.supply.global_stock.duplicate(true)
	g.lobby.peer=OfflineMultiplayerPeer.new()
	g.lobby.leader=true
	g.lobby.proof="test"
	g.apply_board(board)
	assert(g.supply_enabled and not g.connections.stock_option is BaseButton)
	var plan=g.plans.values()[0]
	var op=plan.op
	var details=op.changes.duplicate(true)
	details.title=plan.title
	g.trace.feed("CUSTOM MISSION picked: user://operations/"+plan.title+".json",g.plans)
	g.trace.feed("OPERATION %s on %s, grade %s, seed %d: %s"%[op.base,op.zone,op.grade,plan.seed,JSON.stringify(details)],g.plans)
	var sortie=g.trace.report.sortie_id
	assert(not g.in_battle and not g.trace.started)
	await g.http.request_completed
	assert(g.world.supply.loadout.model=="j8" and g.world.supply.loadout.guns==["type87v3"])
	assert(g.world.supply.global_stock==initial and not g.world.supply.has("hold"))
	assert(g.trace.report.sortie_id==sortie and g.director.verify(plan))
	await create_timer(0.3).timeout
	assert(g.trace.report.sortie_id==sortie and g.pending=="")
	assert(g.primed_at_base())
	g.in_battle=true
	assert(not g.primed_at_base())
	g.in_battle=false
	g.trace.feed("EVENTS 1 contact fires (1)",g.plans)
	assert(not g.primed_at_base())
	g.stock_bridge.cleared=false
	g.disconnected()
	assert(not g.supply_enabled and g.stock_bridge.cleared)
	print("PASS primed host automatic loadout sync without reservations")
	quit()
