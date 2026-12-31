extends SceneTree
# Run only with a fresh, disposable Godot profile. Pass the accepted
# /v1/board JSON and the engine's --op-file log after "--".
func _initialize():
	var args=OS.get_cmdline_user_args()
	if not OS.is_debug_build() or args.size()!=2 or ProjectSettings.get_setting("application/config/name","")!="UFDispatchValidation":
		quit(2)
		return
	var game=load("res://UnitedFront/UnitedFront.gd").new()
	game.director=load("res://UnitedFront/ViewModel.gd").new()
	var data=game.decode_board(FileAccess.get_file_as_bytes(args[0]))
	assert(game.valid_board(data) and data.plans.size()==1)
	game.director.campaign=data.war_id
	game.director.server_id=data.server_id
	var p=data.plans.values()[0]
	assert(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(game.OPS))==OK)
	var path=game.OPS+p.title+".json"
	game.sync_files(data.plans)
	assert(game.director.verify(p))
	var trace=load("res://UnitedFront/Telemetry.gd").new()
	trace.auth=game.director
	trace.feed("CUSTOM MISSION picked: user://operations/"+p.title+".json",game.plans)
	var log=FileAccess.open(args[1],FileAccess.READ)
	assert(log!=null)
	while not log.eof_reached():
		var line=log.get_line().strip_edges()
		if not line.begins_with("OPERATION ") or not line.contains(", grade "): continue
		trace.feed(line,game.plans)
		assert(trace.report.get("mission_id")==p.mission_id)
		trace.feed("EVENTS 0 contact fires (42)",game.plans)
		trace.read_rows([[1,"",true,2,0,0,0,0,0,0,0]],{"completed":true},1)
		assert(trace.authorized(p))
		var other=JSON.parse_string(line.substr(line.find(": ")+2))
		other.title="Stale order"
		assert(not trace.matches_operation(other,p.op))
		break
	assert(trace.authorized(p))
	assert(trace.report.operation_hash==p.file_hash)
	for field in ["node","map_id","mission_id","seed","deadline","file_hash","body"]:
		var mismatch=data.duplicate(true)
		mismatch.plans[p.node][field]="invalid"
		assert(not game.valid_board(mismatch))
	var altered=data.duplicate(true)
	altered.plans[p.node].seed+=1
	assert(not game.valid_board(altered))
	var stale=p.duplicate(true)
	stale.op.seed+=1
	assert(not game.director.verify(stale))
	for edit in [p.body+" ","{"]:
		var f=FileAccess.open(path,FileAccess.WRITE)
		f.store_string(edit)
		f.close()
		assert(not game.director.verify(p))
		game.sync_files(data.plans)
		assert(game.plans.size()==1 and game.director.verify(p))
		assert(FileAccess.get_sha256("user://uf_review/"+edit.sha256_text()+".json")==edit.sha256_text())
	game.sync_files({})
	assert(not FileAccess.file_exists(path))
	game.free()
	print("PASS mission file, launch, telemetry, repair and rejection: ",p.title)
	quit()
