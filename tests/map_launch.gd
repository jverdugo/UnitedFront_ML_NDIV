extends SceneTree
# Isolated test project. Pass a generated Black Marrow mission and its NDIV opening log.
func _initialize():
	var args=OS.get_cmdline_user_args()
	if not OS.is_debug_build() or args.size()!=2 or ProjectSettings.get_setting("application/config/name","")!="UFDispatchValidation":
		quit(2)
		return
	var game=load("res://UnitedFront/UnitedFront.gd").new()
	game.enabled=true
	var body=FileAccess.get_file_as_string(args[0])
	var op=game.decode_board(body.to_utf8_buffer())
	var stamp=op._uf
	var node=stamp.node
	var intel={"node":node,"priority":1,"rank":stamp.rank,"kind":"Attack","mission_id":stamp.mission,"confidence":2,"enemy":2000,"npc":0,"mbt":0,"guns":0,"tunnel_start":op.changes.tunnel_start}
	var p=intel.duplicate()
	p.merge({"body":body,"seed":op.seed,"file_hash":body.sha256_text(),"map_id":"marrow","turn":1,"title":op.title,"day":stamp.day,"deadline":stamp.expires_at,"beta":2000})
	var world={"nodes":{node:{},"dummy":{}},"campaign":stamp.campaign,"day":stamp.day,"turn":1,"stock":{},"front":{},"calendar":{},"player_node":node,"reports":[],"history":[],"held":0,"totals":{},"outcome":"","played":[],"discarded":[]}
	var spec={"extensions":[],"base":node,"beach":node,"chart":{},"hold":0,"days":1,"priorities":[]}
	var board={"server_id":stamp.server_id,"war_id":stamp.war_id,"offer_seconds":100,"offer_deadline":stamp.expires_at,"world":world,"plans":{node:p},"briefings":{node:intel},"spec":spec,"maps":{"marrow":{"zone":"hive_spire","base":"black_marrow","beat":"deploy"}},"rev":"test","remaining":100,"forecasts":[],"busy":[]}
	assert(game.valid_board(board))
	intel.rank="Z"
	assert(not game.valid_board(board))
	intel.rank=stamp.rank
	game.director=load("res://UnitedFront/ViewModel.gd").new()
	game.director.server_id=stamp.server_id
	game.director.campaign=stamp.campaign
	game.sync_files(board.plans)
	var trace=load("res://UnitedFront/Telemetry.gd").new()
	trace.auth=game.director
	for line in FileAccess.get_file_as_string(args[1]).split("\n"):
		if line.begins_with("OPERATION black_marrow ") or line.begins_with("ROLL ") or line.contains(" descent fires ("):
			trace.feed(line.strip_edges(),game.plans)
	assert(trace.started and trace.report.mission_id==stamp.mission)
	trace.read_rows([[1,"",true,2,0,0,0,0,0,0,0]],{"completed":true},1)
	assert(trace.authorized(p) and trace.report.win)
	game.sync_files({})
	game.free()
	print("PASS Black Marrow launch and simulated result ",intel.rank)
	quit()
