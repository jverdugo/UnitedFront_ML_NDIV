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
	func active(): return true
	func check_editor(): return true
	func locked(_id): return false
	func uf_supply_wings(): return []
	func uf_supply_guns(): return ["type87v3"]
	func uf_supply_set(_id,_stock,_upgrades,_guns,_loan): pass
	func uf_supply_clear(): pass
	func tick(): return false
	func same_guns(a,b): return a==b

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
	g.lobby=load("res://UnitedFront/LobbySync.gd").new()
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
	g.supply_enabled=true
	g.online=true
	g.enabled=true
	g.paused_by_user=false
	g.stock_bridge=Hangar.new()
	g.draft_model="j8"
	assert(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(g.OPS))==OK)
	var board=g.decode_board(FileAccess.get_file_as_bytes(OS.get_cmdline_user_args()[0]))
	assert(g.valid_board(board) and board.team.leader)
	var initial=board.world.supply.global_stock.duplicate(true)
	g.apply_board(board)
	var plan=g.plans.values()[0]
	var op=plan.op
	var details=op.changes.duplicate(true)
	details.title=plan.title
	g.trace.feed("CUSTOM MISSION picked: user://operations/"+plan.title+".json",g.plans)
	g.trace.feed("OPERATION %s on %s, grade %s, seed %d: %s"%[op.base,op.zone,op.grade,plan.seed,JSON.stringify(details,"",true,true)],g.plans)
	var sortie=g.trace.report.sortie_id
	assert(not g.in_battle and not g.trace.started)
	g.submit_supply()
	assert(g.confirming)
	await g.http.request_completed
	assert(g.hold_status=="holdHeld")
	assert(not g.confirming and g.hold_id!="" and g.held_model=="j8")
	var id=g.hold_id
	assert(g.world.supply.global_stock.available.j8==initial.available.j8-1)
	assert(g.world.supply.global_stock.guns.type87v3==initial.guns.type87v3-1)
	g.renew_at=0
	g.hold_deadline=Time.get_ticks_msec()+5000
	var reply=await g.http.request_completed
	assert(reply[1]==204 and g.hold_deadline>Time.get_ticks_msec()+30000)
	assert(g.hold_id==id and g.trace.report.sortie_id==sortie and g.director.verify(plan))
	g.cancel_loadout()
	assert(g.hold_id=="")
	await create_timer(0.3).timeout
	assert(g.trace.report.sortie_id==sortie and g.pending=="")
	assert(g.primed_at_base())
	g.in_battle=true
	assert(not g.primed_at_base())
	g.in_battle=false
	g.trace.feed("EVENTS 1 contact fires (1)",g.plans)
	assert(not g.primed_at_base())
	print("PASS primed host confirmation, renewal and cancellation")
	quit()
