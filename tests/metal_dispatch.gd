extends SceneTree
# Use a disposable UFDispatchValidation project. Pass accepted board JSON files
# for the same paid dispatch after --, starting with the wing leader.
func _initialize():
	var args=OS.get_cmdline_user_args()
	if not OS.is_debug_build() or args.is_empty() or ProjectSettings.get_setting("application/config/name","")!="UFDispatchValidation":
		quit(2)
		return
	var digest=""
	for path in args:
		var game=load("res://UnitedFront/UnitedFront.gd").new()
		game.enabled=true
		game.director=load("res://UnitedFront/ViewModel.gd").new()
		var data=game.decode_board(FileAccess.get_file_as_bytes(path))
		assert(game.valid_board(data) and data.plans.size()==1)
		var p=data.plans.values()[0]
		assert(p.op._uf.metal_cloud and data.briefings[p.node].metal_cloud)
		assert(digest=="" or digest==p.file_hash)
		digest=p.file_hash
		game.director.campaign=data.war_id
		game.director.server_id=data.server_id
		assert(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(game.OPS))==OK)
		game.sync_files(data.plans)
		assert(game.director.verify(p))
		data.briefings[p.node].metal_cloud=false
		assert(not game.valid_board(data))
		game.free()
	print("PASS paid Metal Cloud board, file, wing identity and mismatched briefing rejection for ",args.size()," seats")
	quit()
