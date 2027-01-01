extends SceneTree
# Disposable validation project only. Exercise the normal debrief queue without a game save.
func _initialize():
	var args=OS.get_cmdline_user_args()
	if not OS.is_debug_build() or args.size()!=2 or ProjectSettings.get_setting("application/config/name","")!="UFDispatchValidation":
		quit(2)
		return
	var game=load("res://UnitedFront/UnitedFront.gd").new()
	game.enabled=true
	game.director=load("res://UnitedFront/ViewModel.gd").new()
	var board=game.decode_board(FileAccess.get_file_as_bytes(args[0]))
	assert(game.valid_board(board) and board.plans.size()==1)
	game.director.campaign=board.war_id
	game.director.server_id=board.server_id
	var p=board.plans.values()[0]
	var intel=board.briefings[p.node]
	assert(intel.rank==p.op._uf.rank)
	assert(p.op.grade==("B" if board.maps[p.map_id].beat=="deploy" else intel.rank))
	check_template_ranks(game,board,p.node)
	var wrong_rank=board.duplicate(true)
	wrong_rank.briefings[p.node].rank="C" if intel.rank!="C" else "S"
	assert(not game.valid_board(wrong_rank))
	var wrong_support=board.duplicate(true)
	wrong_support.briefings[p.node].reserve_tanks+=1
	assert(not game.valid_board(wrong_support))
	assert(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(game.OPS))==OK)
	# Each member receives a separate board. Verify its own download before the next pilot.
	for seat in range(1,8):
		var path=args[0].get_base_dir().path_join("member-%d.json"%seat)
		var guest=game.decode_board(FileAccess.get_file_as_bytes(path))
		assert(game.valid_board(guest) and guest.plans.size()==1)
		var shared=guest.plans[p.node]
		assert(shared.mission_id==p.mission_id and shared.file_hash==p.file_hash and shared.seed==p.seed)
		assert(guest.server_id==board.server_id and guest.war_id==board.war_id)
		for field in ["rank","kind","priority","npc","mbt","guns","reserve_tanks","support","early_clear","exfiltration"]:
			assert(guest.briefings[p.node][field]==intel[field])
		game.sync_files(guest.plans)
		assert(game.director.verify(shared))
		assert(FileAccess.get_file_as_string(game.OPS+shared.title+".json")==p.body)
		game.sync_files({})
		assert(not FileAccess.file_exists(game.OPS+shared.title+".json"))
	game.sync_files(board.plans)
	assert(game.director.verify(p))
	var trace=load("res://UnitedFront/Telemetry.gd").new()
	game.trace=trace
	trace.auth=game.director
	var op=p.op
	var details=op.changes.duplicate(true)
	details.title=p.title
	trace.feed("CUSTOM MISSION picked: user://operations/"+p.title+".json",game.plans)
	trace.feed("OPERATION %s on %s, grade %s, seed %d: %s"%[op.base,op.zone,op.grade,p.seed,JSON.stringify(details,"",true,true)],game.plans)
	var base="open_map" if op.base=="open_"+op.zone else op.base
	trace.feed("ROLL %s seed %d grade %s | zone %s | start test"%[base,p.seed,op.grade,op.zone],game.plans)
	assert(trace.report.mission_id==p.mission_id)
	game.pending=trace.report.sortie_id
	trace.feed("EVENTS 1 contact fires (1)",game.plans)
	if p.op._uf.early_clear:
		trace.report.early_finish=true
		trace.feed("EVENTS 580 uf_clear fires (1)",game.plans)
	elif p.kind=="Escort":
		trace.feed("EVENTS 600 arrived fires (1)",game.plans)
	var rows=[]
	var peers={}
	for i in range(8):
		var slot=8-i
		rows.append([slot,"",true,100,0,0,0,0,0,0,0])
		if i>0: peers[slot]=10001+i
	trace.read_rows(rows,{"completed":true},8,peers)
	assert(trace.authorized(p) and trace.report.win)
	for tick in [100,500,1200,2200]: game.try_debrief(trace.report,tick)
	assert(game.queue.size()==1 and game.queue[0][0]=="result")
	var body=JSON.parse_string(game.queue[0][3])
	assert(body.flight_kills==800 and body.pilot_rows.size()==8 and body.win)
	assert(game.read_json(game.receipt_path()).sortie_id==body.sortie_id)
	game.queue.clear()
	game.own_flight="wrong"
	game.restore_receipt()
	assert(game.queue.is_empty())
	game.own_flight=body.sortie_id
	game.restore_receipt()
	assert(game.queue.size()==1 and JSON.parse_string(game.queue[0][3]).sortie_id==body.sortie_id)
	var output=FileAccess.open(args[1],FileAccess.WRITE)
	output.store_string(game.queue[0][3])
	output.close()
	game.sync_files({})
	game.free()
	print("PASS queued eight-pilot victory ",p.node)
	quit()

# Local board fixtures only. Never install or submit these modified operations.
func check_template_ranks(game,board,node):
	for grade in ["C","B","A","S"]:
		for rank in ["C","B","A","S"]:
			var fixture=board.duplicate(true)
			var plan=fixture.plans[node]
			var op=plan.op
			op.grade=grade
			op._uf.rank=rank
			fixture.briefings[node].rank=rank
			plan.body=JSON.stringify(op,"",true,true)
			plan.file_hash=plan.body.sha256_text()
			game.enabled=false
			assert(game.valid_board(fixture)==(grade==rank))
			game.enabled=true
			assert(game.valid_board(fixture))
			assert(plan.op.grade==grade and plan.op._uf.rank==rank)
			if grade!=rank:
				op._uf.erase("rank")
				plan.body=JSON.stringify(op,"",true,true)
				plan.file_hash=plan.body.sha256_text()
				assert(not game.valid_board(fixture))
	for field in ["grade","rank","issuer"]:
		var bad=board.duplicate(true)
		var plan=bad.plans[node]
		if field=="grade": plan.op.grade="Z"
		else: plan.op._uf[field]="Z"
		if field=="rank": bad.briefings[node].rank="Z"
		plan.body=JSON.stringify(plan.op,"",true,true)
		plan.file_hash=plan.body.sha256_text()
		assert(not game.valid_board(bad))
