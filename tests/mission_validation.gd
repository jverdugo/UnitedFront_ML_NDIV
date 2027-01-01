extends SceneTree
# Run only with a fresh, disposable Godot profile. Pass the accepted
# /v1/board JSON and the engine's --op-file log after "--".
func _initialize():
	var args=OS.get_cmdline_user_args()
	if not OS.is_debug_build() or args.size()!=2 or ProjectSettings.get_setting("application/config/name","")!="UFDispatchValidation":
		quit(2)
		return
	var game=load("res://UnitedFront/UnitedFront.gd").new()
	game.enabled=true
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
	var launch=""
	var roll=""
	while not log.eof_reached():
		var line=log.get_line().strip_edges()
		if line.begins_with("ROLL "): roll=line
		if not line.begins_with("OPERATION ") or not line.contains(", grade "): continue
		launch=line
	assert(launch!="" and roll!="")
	trace.feed(launch,game.plans)
	assert(trace.report.get("mission_id")==p.mission_id)
	var sortie=trace.report.sortie_id
	trace.feed(roll,game.plans)
	assert(trace.report.get("sortie_id")==sortie,"NDIV runtime roll lost the verified launch")
	trace.feed("EVENTS 0 contact fires (42)",game.plans)
	trace.read_rows([[1,"",true,2,0,0,0,0,0,0,0],[2,"",true,5,0,0,0,0,0,0,0]],{"completed":true},1,{2:42})
	assert(trace.authorized(p) and trace.report.pilot_rows.size()==2 and trace.report.flight_kills==7)
	game.trace=trace
	game.pending=sortie
	trace.feed("MISSION STATUS "+p.op.base+": VICTORY",game.plans)
	assert(trace.authorized(p),"Late status invalidated the host debrief")
	trace.feed('Research | debrief {"kills":3,"lasers":2}',game.plans)
	game.try_debrief(trace.report,100)
	assert(game.queue.is_empty())
	trace.read_rows([[1,"",true,3,0,0,0,0,0,0,0],[2,"",true,5,0,0,0,0,0,0,0]],{"completed":true},1,{2:42})
	game.try_debrief(trace.report,900)
	game.try_debrief(trace.report,1200)
	assert(game.queue.is_empty())
	game.try_debrief(trace.report,1900)
	game.try_debrief(trace.report,3000)
	assert(game.debrief_queued and game.queue.size()==1)
	var job=game.queue.pop_front()
	assert(job[0]=="result" and job[1]=="/v1/result")
	var body=JSON.parse_string(job[3])
	assert(body.special.laser==2)
	assert(body.sortie_id==sortie and body.pilot_rows[1].peer==42 and body.flight_kills==8)
	var other=JSON.parse_string(launch.substr(launch.find(": ")+2))
	other.title="Stale order"
	assert(not trace.matches_operation(other,p.op))
	assert(trace.authorized(p))
	assert(trace.report.operation_hash==p.file_hash)
	if roll.begins_with("ROLL "):
		for bad in [roll.replace("seed %d "%p.seed,"seed 0 "),roll.replace("zone "+p.op.zone+" ","zone wrong "),roll.replace("grade "+p.op.grade+" ","grade wrong "),roll.replace("ROLL "+roll.get_slice(" ",1)+" ","ROLL unrelated ")]:
			trace.feed(launch,game.plans)
			trace.feed(bad,game.plans)
			assert(trace.report.is_empty())
			game.queue_debrief(trace.report)
			assert(game.queue.pop_front()[0]=="cancel")
	# Also exercise the non-open maps used for Rank S Escort and Defense.
	for example in [["line_cull","sakaigawa",true],["seawall","seawall",false]]:
		trace.feed(launch,game.plans)
		trace.report.base=example[0]
		trace.report.zone=example[1]
		trace.report.grade="S"
		trace.report.escort=example[2]
		trace.feed("ROLL %s seed %d grade S | zone %s | start pad"%[example[0],p.seed,example[1]],game.plans)
		trace.feed("EVENTS 1.5 contact fires (1)",game.plans)
		if example[2]: trace.feed("EVENTS 400 arrived fires (1)",game.plans)
		trace.read_rows([[1,"",true,10,0,0,0,0,0,0,0]],{"completed":true},1)
		assert(trace.confirmed and trace.report.win)
	game.trace=null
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
