extends SceneTree

func _initialize():
	if ProjectSettings.get_setting("application/config/name","")!="UFDispatchValidation":
		quit(2)
		return
	var g=load("res://UnitedFront/UnitedFront.gd").new()
	g.enabled=true
	g.director=load("res://UnitedFront/ViewModel.gd").new()
	g.rules=g.director
	var data=g.decode_board(FileAccess.get_file_as_bytes(OS.get_cmdline_user_args()[0]))
	assert(g.valid_board(data))
	for change in ["hq","depot","capacity","column","news","action"]:
		var corrupt=data.duplicate(true)
		var cmd=corrupt.world.command
		match change:
			"hq": cmd.hq="unmapped"
			"depot": cmd.sectors.erase(cmd.hq)
			"capacity": cmd.sectors[cmd.hq].ammo_day=0
			"column": cmd.orders=[{"role":"Defense","due":9,"column":{"from":cmd.hq,"to":"unknown"}}]
			"news": cmd.news=[{"day":"oops"}]
			"action": corrupt.world.reports=[{"action":{"map":"bad"}}]
		assert(not g.valid_board(corrupt),change)
	g.world=data.world
	g.world.mode=data.mode
	if g.world.front==null: g.world.front={}
	g.director.spec=data.spec
	g.director.KEYS=g.world.nodes.keys()
	g.director.forecasts=data.forecasts
	g.catalog=load("res://UnitedFront/Catalog.gd").new()
	g.catalog.setup(g)
	g.catalog.update_calendar(g)
	g.briefings=data.briefings
	g.maps=data.maps
	g.panel=Control.new()
	for k in g.director.KEYS:
		g.director.LINKS[k]=g.world.nodes[k].links
		g.sectors[k]={"letter":"A"}
	var a=load("res://UnitedFront/Atlas.gd").new()
	a.setup(g)
	for key in g.catalog.languages.en:
		if key.begins_with("cmd_"): assert(g.catalog.languages.es.has(key),key)
	g.catalog.lang="es"
	for tab in [0,1,3,4,5]:
		a.view=tab
		for k in g.director.KEYS:
			a.selected=k
			a.build_rows()
			assert(a.rows.size()>0)
			if tab==1:
				assert(a.rows.any(func(r):return r[0]==g.catalog.text("cmd_readiness")))
				assert(a.rows.any(func(r):return r[0].begins_with(g.catalog.text("cmd_fuel")+"  ")))
				a.tactical_note(k)
			else: break
	assert(g.world.command.hq==data.spec.base)
	print("PASS strategic Atlas ",g.director.KEYS.size()," nodes and ",g.world.reports.size()," reports")
	g.panel.free()
	g.free()
	quit()
