extends Node
var failures=0
func verify(ok,label):
	if not ok:
		failures+=1
		print("UFTEST FAIL ",label)
func _ready():
	await get_tree().create_timer(1).timeout
	var uf=load("res://UnitedFront/UnitedFront.gd").new()
	var p=get_node("/root/Xinba/XinbaResearch")
	var e=load("res://scripts/loadout_editor.gd")
	var b=load("res://UnitedFront/SupplyBridge.gd").new()
	var s=load("res://UnitedFront/SupplyAccount.gd")
	verify(b.attach(p,s),"attach")
	var pilots=p.account.pilots
	var liv=pilots.sortie_livery().duplicate(true)
	var ui=e.new(liv,1)
	get_tree().root.add_child(ui)
	await get_tree().process_frame
	var before=pilots.sortie_livery().duplicate(true)
	uf.stock_bridge=b
	uf.online=true
	uf.supply_enabled=true
	var nina={"type87v3":49,"t87s":59,"amws21":11,"ws16c":20}
	uf.world={"supply":{"available":{"f4":1},"upgrades":[],"guns":nina}}
	var installed=b.installed_gun("ws16c")
	verify(uf.stock_gun_name("ws16c").contains("missing locally")!=installed,"local availability")
	ui._open="hand_r"
	ui._show_picker("hand_r")
	uf.update_stock_editor(true)
	await get_tree().process_frame
	uf.update_stock_editor(true)
	verify(b.active(),"menu draft survives")
	verify(ui._gear._rows.any(func(row):return row.e.id=="ws16c")==installed,"open picker")
	uf.fit_hangar()
	verify(not is_instance_valid(uf.hangar_controls) or not uf.hangar_controls.visible,"picker clear")
	print("UFTEST stock ",e.hand_items()," rows ",ui._gear._rows.map(func(r):return r.e.id))
	for slot in ["hand_r","hand_l"]:
		var ids=ui._entries(slot).map(func(row):return row.id)
		verify(("ws16c" in ids)==installed and "amws21" in ids and "gws9" not in ids,slot+" stock")
	uf.world.supply.guns={"type87v3":2}
	uf.refresh_supply()
	verify(not ui._gear._rows.any(func(row):return row.e.id in ["amws21","ws16c"]),"open picker depletion")
	ui.hide()
	uf.update_stock_editor(true)
	verify(b.active() and uf.draft_model=="f4","closing hangar retains menu draft")
	uf.cancel_loadout()
	verify(not b.active(),"explicit cancel restores personal gear")
	ui.show()
	ui._open=""
	ui._gear.hide()
	uf.world={"supply":{"available":{"f4":1},"upgrades":[],"guns":{"type87v3":2}}}
	uf.start_stock_draft()
	verify(uf.draft_model=="f4" and b.active(),"direct hangar")
	uf.fit_hangar()
	await get_tree().process_frame
	uf.fit_hangar()
	var dock=uf.hangar_controls
	verify(dock.visible and dock.get_node("Confirm").visible,"hangar confirmation visible")
	var box=dock.get_global_rect()
	verify(ui.get_global_rect().encloses(box) and not box.intersects(ui._right.get_global_rect()) and not box.intersects(ui._summary.get_global_rect()),"stock panel clears equipment and footer")
	print("UFTEST active ",b.active()," ",b.valid_fit," ",b.uf_supply_guns())
	verify(b.valid_fit and b.uf_supply_guns()==["type87v3","type87v3"] and ui.liv.pintle=="bare","built-in pylons")
	var x=liv.duplicate(true)
	x.pylon_guns=["type87v3","type87v3"]
	ui.liv=x.duplicate(true)
	verify(b.check_editor() and ui.liv.pintle=="bare","explicit pylons")
	b.uf_supply_set("f4",{"f4":1},[],{"type87v3":1,"amws21":1})
	x.rifle="amws21"
	x.rifle_l="type87v3"
	ui.liv=x.duplicate(true)
	verify(b.check_editor() and b.uf_supply_guns()==["type87v3","amws21"] and ui.liv.pintle=="bare","left right")
	verify(b.same_guns(["amws21","type87v3"],["type87v3","amws21"]),"slot swaps keep reservation")
	verify(not b.same_guns(["amws21","amws21"],["type87v3","amws21"]),"different quantities need confirmation")
	var chosen=ui.liv.duplicate(true)
	uf.update_stock_editor(true)
	ui.hide()
	uf.update_stock_editor(true)
	ui.set_liv(liv.duplicate(true))
	ui.show()
	uf.update_stock_editor(true)
	b.check_editor()
	verify(b.uf_supply_guns()==["type87v3","amws21"] and ui.liv==chosen,"same editor restores both hands")
	ui.hide()
	var reopened=e.new(liv.duplicate(true),1)
	get_tree().root.add_child(reopened)
	await get_tree().process_frame
	b.check_editor()
	verify(reopened.liv==chosen and b.uf_supply_guns()==["type87v3","amws21"],"new editor restores both hands")
	reopened.hide()
	reopened.queue_free()
	ui.show()
	b.check_editor()
	x.hand_empty="both"
	x.pylon_guns=["amws21","amws21"]
	ui.liv=x.duplicate(true)
	verify(b.check_editor() and b.uf_supply_guns()==["amws21"] and e.pylon_item(ui.liv,1)=="none","one pylon")
	var mounted=ui.liv.duplicate(true)
	ui.hide()
	uf.update_stock_editor(false)
	ui.set_liv(liv.duplicate(true))
	ui.show()
	uf.update_stock_editor(false)
	b.check_editor()
	verify(ui.liv==mounted and b.uf_supply_guns()==["amws21"],"main pylon survives reopen")
	var result=b.resolve_fit(x,true,[0,1],{"amws21":3})
	print("UFTEST aux ",result.guns)
	verify(result.guns.size()==3 and result.liv.aux_pylons==["same","empty"],"mirror")
	x.aux_pylons=["t87","ac57"]
	result=b.resolve_fit(x,true,[0,1],{"amws21":1,"mk57":1})
	verify(result.guns==["amws21","mk57"] and result.liv.aux_pylons==["empty","ac57"],"aux separate")
	var legacy=liv.duplicate(true)
	legacy.hand_empty="both"
	legacy.pintle="ac57"
	result=b.resolve_fit(legacy,true,[],{"mk57":1})
	verify(result.guns==["mk57"] and result.liv.pintle=="ac57one","legacy 57")
	var double=load("res://scripts/weapon_meshes.gd")
	for gun in p.account.gun_defs:
		if double.two_handed(gun):
			print("UFTEST heavy ",gun," ",p.account.gun_defs[gun].get("two",false))
			b.uf_supply_set("f4",{"f4":1},[],{gun:1})
			var heavy=e.with_hand(liv,0,"gun:"+gun)[0]
			heavy.pintle="bare"
			ui.liv=heavy
			verify(b.check_editor() and b.uf_supply_guns()==[gun],"two hand "+gun)
			break
	b.uf_supply_set("f4",{"f4":1},[],{"type87v3":1,"amws21":1})
	ui.hide()
	var target=b.pilot_fit()
	target[0][target[1]]=liv.duplicate(true)
	verify(b.check_editor() and b.uf_supply_guns()==["type87v3"] and pilots.sortie_livery().pintle=="bare","closed hangar")
	uf.stock_bridge=b
	uf.online=true
	uf.supply_enabled=true
	uf.draft_model="f4"
	uf.submit_supply()
	verify(uf.queue.size()==1 and JSON.parse_string(uf.queue[0][3]).supply.guns==["type87v3"],"closed submit")
	var spare=liv.duplicate(true)
	spare.rifle="amws21"
	spare.rifle_l="type87v3"
	target[0][target[1]]=spare
	verify(b.check_launch(["amws21"]) and b.uf_supply_guns()==["amws21"] and e.hand_item(pilots.sortie_livery(),0)=="empty","late preset and right hand")
	b.uf_supply_set("f4",{"f4":1},[],{})
	verify(b.valid_fit and b.uf_supply_guns().is_empty() and pilots.sortie_livery().hand_empty=="both","zero stock")
	uf.free()
	b.uf_supply_set("f4",{"f4":1},[],{"amws21":9},true)
	verify(b.valid_fit and b.uf_supply_guns()==["type87v3"],"loan")
	ui.show()
	x.rack="pod16"
	ui._apply(x.duplicate(true))
	verify(b.valid_fit and b.uf_supply_guns()==["type87v3"] and ui.liv.pintle=="bare" and not ui.liv.has("rack") and ui.liv.aux_pylons==["empty","empty"],"loan preset")
	b.uf_supply_clear()
	verify(pilots.sortie_livery()==before and ui.liv==liv,"restore")
	ui.queue_free()
	await get_tree().process_frame
	print("UFTEST inventory failures ",failures)
	get_tree().quit(failures)
