extends RefCounted

# Loaded only after the optional Tech Tree pack mounts.
var host
var ledger
var personal
var overlay
var emergency=false
var equipment
var tech_tree
var native_styles={}
var editor_script
var selected=""
var saved_model=""
var saved_last=""
var original_flags={}
var last_fit=[]
var last_update=0
var editor_snapshots={}
var last_check=0

func attach(pilot,account_script):
	if not is_instance_valid(pilot) or not pilot.get("started"): return false
	if not pilot.has_method("select_aircraft") or not pilot.has_method("refresh_gates"): return false
	if pilot.account==null or pilot.account.get_script().resource_path!=account_script.get_base_script().resource_path: return false
	host=pilot
	ledger=account_script
	equipment=pilot.weapon_gate.registry
	tech_tree=load("res://scripts/research.gd")
	editor_script=load("res://scripts/loadout_editor.gd")
	return true

func usable(model):
	return is_instance_valid(host) and host.account.allowed(model) and host.models.known(model)

func editor():
	for ref in host.editors:
		var ed=ref.get_ref()
		if is_instance_valid(ed) and ed.is_inside_tree() and ed.visible: return ed
	return null

func active():
	return is_instance_valid(host) and overlay!=null and host.account==overlay

func remember(row):
	original_flags[row.id]=[row,row.issued,row.requires_tech]

func style_filters():
	# Research.style_locked also runs underneath the companion's own picker.
	# Cache only the affected style lookup entries. Never add pilot unlocks.
	for id in overlay.entries:
		if not native_styles.has(id):
			tech_tree.style_tech(id)
			native_styles[id]=tech_tree._style_tech.get(id)
		if not overlay.locked(id):
			tech_tree._style_tech[id]=""
		elif native_styles[id]!=null:
			tech_tree._style_tech[id]=native_styles[id]
		else:
			tech_tree._style_tech.erase(id)

func limit_equipment():
	# Native NDIV pickers use the issued list and requires_tech, separately from the board.
	for id in overlay.gun_defs:
		if not overlay.gun_installed.has(id): continue
		var row=equipment.rack(id) if overlay.gun_defs[id].get("pod",false) else equipment.gun(id)
		if row.is_empty() or not row.has("issued") or not row.has("requires_tech"): continue
		if not original_flags.has(id): remember(row)
		row.issued=not overlay.gun_locked(id)
		if row.issued: row.requires_tech=""
		else: row.requires_tech=original_flags[id][2]

func refresh():
	host.refresh_gates()
	for ref in host.editors:
		var ed=ref.get_ref()
		if is_instance_valid(ed) and ed.is_inside_tree() and ed.is_node_ready():
			ed.refresh()

func uf_supply_set(model,available,upgrades,guns,loan=false):
	if not is_instance_valid(host) or host.combat: return
	if not usable(model) or int(available.get(model,0))<=0:
		uf_supply_clear()
		return
	if not active():
		personal=host.account
		saved_model=str(host.models.style_default)
		saved_last=host.last_machine
	if active() and emergency==loan and selected==model and overlay.aircraft_stock==available and overlay.upgrade_keys==upgrades and overlay.director_guns==guns:
		return
	emergency=loan
	var next=ledger.new()
	next.assign(personal,available,guns,upgrades)
	overlay=next
	# The loadout adapter is temporary. The companion owns its research panel and personal ledger.
	host.account=overlay
	host.attack_bonus.account=overlay
	overlay._gates(true)
	style_filters()
	limit_equipment()
	selected=model
	host.last_machine=model
	if host.models.style_default!=model: host.select_aircraft(model)
	refresh()
	check_editor()
	last_fit=uf_supply_guns()

func uf_supply_clear():
	if overlay==null: return
	for id in native_styles:
		if native_styles[id]==null: tech_tree._style_tech.erase(id)
		else: tech_tree._style_tech[id]=native_styles[id]
	native_styles.clear()
	for record in original_flags.values():
		record[0].issued=record[1]
		record[0].requires_tech=record[2]
	original_flags.clear()
	if is_instance_valid(host) and host.account==overlay:
		host.account=personal
		host.attack_bonus.account=personal
		personal._gates(true)
		host.last_machine=saved_last
		if host.is_inside_tree() and not host.combat:
			for ref in editor_snapshots:
				var ed=ref.get_ref()
				if is_instance_valid(ed) and ed.is_inside_tree() and ed.is_node_ready():
					ed._apply(editor_snapshots[ref].duplicate(true),"UnitedFront: personal loadout restored.")
			if host.models.style_default!=saved_model and not personal.locked(saved_model):
				host.select_aircraft(saved_model)
			refresh()
	editor_snapshots.clear()
	overlay=null
	emergency=false
	personal=null
	selected=""
	last_fit=[]

func guns_in(liv):
	var result=[]
	var both=""
	for side in 2:
		var item=str(editor_script.hand_item(liv,side))
		if item.begins_with("gun:"):
			var id=item.substr(4)
			if id!=both:
				result.append(id)
				if host.account.gun_defs.get(id,{}).get("two",false): both=id
		var pylon=str(editor_script.pylon_item(liv,side))
		if pylon.begins_with("pg:"): result.append(pylon.substr(3))
	for side in editor_script.aux_sides():
		var extra=str(editor_script._aux_load(liv,side))
		if host.account.gun_defs.has(extra): result.append(extra)
	return result

func uf_supply_guns():
	var ed=editor()
	return guns_in(ed.liv if ed!=null else host.account.pilots.livery())

func request_guns(stock):
	# Refit saved personal equipment after the server acknowledges the stock selection.
	var free=stock.duplicate()
	var mounted=[]
	for id in uf_supply_guns():
		if free.get(id,0)>0:
			mounted.append(id)
			free[id]-=1
	return mounted

func uf_supply_wings():
	var result=[]
	if host.game.wing is Array:
		for wing in host.game.wing:
			if wing is Dictionary and wing.has("model"):
				result.append(wing.model)
	return result

func check_editor():
	var ed=editor()
	if ed==null or not ed.is_node_ready(): return
	var remain=overlay.gun_stock.duplicate()
	var both=""
	for side in 2:
		var hand=str(editor_script.hand_item(ed.liv,side))
		if not hand.begins_with("gun:"): continue
		var id=hand.substr(4)
		if id==both: continue
		if remain.get(id,0)>0:
			remain[id]-=1
			if overlay.gun_defs.get(id,{}).get("two",false): both=id
		else:
			remember_fit(ed)
			ed._pick_hand(side,"empty")
	for side in 2:
		var item=str(editor_script.pylon_item(ed.liv,side))
		if not item.begins_with("pg:"): continue
		var id=item.substr(3)
		if remain.get(id,0)>0: remain[id]-=1
		else:
			remember_fit(ed)
			ed._pick_pylon(side,"empty")
	for side in editor_script.aux_sides():
		var id=str(editor_script._aux_load(ed.liv,side))
		if not overlay.gun_defs.has(id): continue
		if remain.get(id,0)>0: remain[id]-=1
		else:
			remember_fit(ed)
			ed._pick_aux(side,"empty")
	if emergency and guns_in(ed.liv)!=["type87v3"]:
		remember_fit(ed)
		ed._pick_hand(0,"gun:type87v3")
	var rack=str(ed.liv.get("rack",""))
	if rack!="" and overlay.gun_defs.has(rack) and overlay.gun_locked(rack):
		remember_fit(ed)
		ed._pick_rack("")

func remember_fit(ed):
	for ref in editor_snapshots:
		if ref.get_ref()==ed: return
	editor_snapshots[weakref(ed)]=ed.liv.duplicate(true)

func tick():
	if not active() or host.combat: return false
	if Time.get_ticks_msec()<last_check+80: return false
	last_check=Time.get_ticks_msec()
	check_editor()
	var model=str(host.models.style_default)
	if overlay.locked(model):
		host.select_aircraft(selected)
		return false
	var guns=uf_supply_guns()
	if model==selected and guns==last_fit: return false
	if Time.get_ticks_msec()<last_update+400: return false
	last_update=Time.get_ticks_msec()
	last_fit=guns
	selected=model
	return true
