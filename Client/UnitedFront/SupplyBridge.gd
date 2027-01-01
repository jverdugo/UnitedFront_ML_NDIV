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

# Personal snapshots are only for cleanup. This separate fit belongs to the
# active stock session and is never written to the personal research ledger.
var stock_fit={}
var fit_model=""
var fit_editor_id=0
var editor_snapshots={}
var last_check=0

func attach(pilot,account_script):
	if not is_instance_valid(pilot) or not pilot.get("started"): return false
	if not pilot.has_method("select_aircraft") or not pilot.has_method("refresh_gates"): return false
	if pilot.account==null or pilot.account.get_script().resource_path!=account_script.get_base_script().resource_path: return false
	host=pilot
	coat=load("res://scripts/livery.gd")
	aux=load("res://scripts/aux_pylons.gd")
	model_script=load("res://scripts/mech_model.gd")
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
		if is_instance_valid(ed) and ed.is_visible_in_tree(): return ed
	return null

func installed_gun(id):
	return host.account.gun_installed.has(id) and not equipment.gun(id).is_empty()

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
		remember_pilot()
		var current=editor()
		if current!=null: remember_fit(current)
		saved_model=str(host.models.style_default)
		saved_last=host.last_machine
	if active() and emergency==loan and selected==model and overlay.aircraft_stock==available and overlay.upgrade_keys==upgrades and overlay.director_guns==guns:
		return
	if emergency!=loan or selected!=model: forget_fit()
	emergency=loan
	if loan:
		guns={"type87v3":1}
		upgrades=[]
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

func forget_fit():
	stock_fit={}
	fit_model=""
	fit_editor_id=0

func uf_supply_clear():
	forget_fit()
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
					ed.set_liv(editor_snapshots[ref].duplicate(true))
			if host.models.style_default!=saved_model and not personal.locked(saved_model):
				host.select_aircraft(saved_model)
			refresh()
	for ref in editor_snapshots:
		var ed=ref.get_ref()
		if is_instance_valid(ed) and ed.changed.is_connected(on_fit_changed): ed.changed.disconnect(on_fit_changed)
	restore_pilots()
	corrected=false
	valid_fit=false
	editor_snapshots.clear()
	overlay=null
	emergency=false
	personal=null
	selected=""
	last_fit=[]

# Resolve all physical guns against one pool, in hand, main and auxiliary order.
# Built-in pylon names are not inventory IDs.
const PYLON_STOCK={"p87":"type87v3","t87":"type87v3","ac57":"mk57"}
var coat
var aux
var model_script
var saved_fits=[]
var checking=false
var corrected=false
var valid_fit=false

func take(free,used,id):
	if int(free.get(id,0))<=0: return false
	free[id]-=1
	used.append(id)
	return true

func resolve_fit(source,main_slots,extra_sides,stock):
	var liv=coat.normalize(source)
	var free=stock.duplicate()
	var used=[]
	var hands=[editor_script.hand_item(liv,0),editor_script.hand_item(liv,1)]
	if emergency:
		hands=["gun:type87v3","empty"]
		main_slots=true
	var both=""
	var meshes=load("res://scripts/weapon_meshes.gd")
	for side in 2:
		var item=str(hands[side])
		if not item.begins_with("gun:"): continue
		var id=item.substr(4)
		if id==both: continue
		var two=meshes.two_handed(id)
		if (two and hands[1-side]!=item) or not take(free,used,id):
			hands[side]="empty"
		elif two: both=id
	# Apply both hands together. Sequential picker calls can equip a fallback gun.
	liv.hands={"left":hands[0].get_slice(":",0),"right":hands[1].get_slice(":",0),"grip":"two" if liv.hand_sword=="two" and hands[0].begins_with("gun:") else "one"}
	for side in 2:
		if hands[side].begins_with("gun:"):
			liv["rifle_l" if side==0 else "rifle"]=hands[side].substr(4)
	if main_slots:
		var mounts=coat.pylon_sides(liv.pintle).duplicate()
		var ids=coat.pylon_guns(liv).duplicate()
		for side in 2:
			var item=str(editor_script.pylon_item(liv,side))
			var id=item.substr(3) if item.begins_with("pg:") else PYLON_STOCK.get(item,"")
			if emergency or (id!="" and not take(free,used,id)):
				mounts[side]="none"
				ids[side]=""
		liv.pintle=coat.pylon_load(mounts[0],mounts[1])
		if liv.pintle=="": liv.pintle="bare"
		liv.pylon_guns=ids
	var loads=[editor_script._aux_load(liv,0),editor_script._aux_load(liv,1)]
	for side in extra_sides:
		# "same" is a second weapon, even when the main slot is empty and
		# the game substitutes the default pylon gun.
		var resolved=aux.load_of(liv,side)
		var id=resolved[1] if resolved[1]!="" else PYLON_STOCK.get(resolved[0],"")
		if emergency or (id!="" and not take(free,used,id)): loads[side]="empty"
	liv.aux_pylons=["empty","empty"] if emergency else loads
	if emergency or overlay.gun_locked(str(liv.get("rack",""))): liv.erase("rack")
	return {"liv":coat.normalize(liv),"guns":used}

func slots(source,stock):
	var model=str(host.models.style_default)
	var fixed=model in ["f15actv","bmpt","su30t4"]
	var main=not fixed and not model_script.is_a10(model) and not editor_script.no_pylons()
	# On the A-10 a nominal shield slot actually carries the underlying rifle.
	if model_script.is_a10(model) and source.get("shield",false):
		source=source.duplicate(true)
		source.shield=false
	return resolve_fit(source,main,[] if fixed else editor_script.aux_sides(),stock)

func pilot_fit():
	var pilots=host.account.pilots
	return [pilots.me,"tsf"] if pilots.has_pilot() else [pilots.account,"last_tsf"]

func remember_pilot():
	var target=pilot_fit()
	for saved in saved_fits:
		if is_same(saved[0],target[0]): return
	var original=target[0].get(target[1])
	saved_fits.append([target[0],target[1],original.duplicate(true) if original is Dictionary else null])

func restore_pilots():
	for saved in saved_fits:
		if saved[2]==null: saved[0].erase(saved[1])
		else: saved[0][saved[1]]=saved[2]
	saved_fits.clear()

func current_fit():
	var ed=editor()
	return ed.liv if ed!=null and ed.is_node_ready() else host.account.pilots.sortie_livery()

func uf_supply_guns():
	return slots(current_fit(),overlay.director_guns).guns

func uf_supply_wings():
	var result=[]
	if host.game.wing is Array:
		for wing in host.game.wing:
			if wing is Dictionary and wing.get("model") is String and not emergency and not overlay.locked(wing.model):
				result.append(wing.model)
				if result.size()==8: break
	return result

func check_editor(cap=null,edited=false):
	if not active() or checking: return false
	checking=true
	remember_pilot()
	var stock=overlay.director_guns if cap==null else cap
	var ed=editor()
	var original=current_fit()
	var model=str(host.models.style_default)
	var editor_id=ed.get_instance_id() if ed!=null and ed.is_node_ready() else 0
	var source=original
	# Newly built editors can start with the personal preset. Reapply the last
	# verified stock layout once, then let all subsequent picker edits win.
	if not edited and cap==null and editor_id!=fit_editor_id and fit_model==model and not stock_fit.is_empty():
		source=stock_fit.duplicate(true)
	fit_editor_id=editor_id
	var fit=slots(source,stock)
	if ed!=null and ed.is_node_ready():
		remember_fit(ed)
		if original!=fit.liv:
			# set_liv refreshes the editor without emitting a personal save.
			ed.set_liv(fit.liv)
	if source!=fit.liv: corrected=true
	var target=pilot_fit()
	if target[0].get(target[1])!=fit.liv: target[0][target[1]]=fit.liv.duplicate(true)
	# Re-read the game's normalized flight data before accepting the request.
	var actual=host.account.pilots.sortie_livery()
	var verified=slots(actual,stock)
	valid_fit=verified.liv==actual and verified.guns==fit.guns and (not emergency or fit.guns==["type87v3"])
	if valid_fit and cap==null and (fit_model!=model or stock_fit!=actual):
		stock_fit=actual.duplicate(true)
		fit_model=model
	checking=false
	return valid_fit

func check_launch(reserved):
	var cap=null
	if reserved is Array:
		cap={}
		for gun in reserved:
			cap[gun]=mini(int(overlay.director_guns.get(gun,0)),int(cap.get(gun,0))+1)
	if check_editor(cap): return true
	# The scene has already been added. Never let an unverified saved fit
	# through if the game substituted a weapon while normalizing the livery.
	var target=pilot_fit()
	var safe=coat.normalize(current_fit())
	safe.hands={"left":"gun" if emergency else "empty","right":"empty"}
	safe.rifle="type87v3"
	safe.erase("rifle_l")
	safe.erase("rack")
	safe.pintle="bare"
	safe.erase("pylon_guns")
	safe.aux_pylons=["empty","empty"]
	target[0][target[1]]=coat.normalize(safe)
	push_warning("UnitedFront stock check failed. Check L/R weapons and all pylons before the next sortie.")
	return false

func on_fit_changed(_liv):
	if active() and not host.combat: check_editor(null,true)

func remember_fit(ed):
	if not ed.changed.is_connected(on_fit_changed): ed.changed.connect(on_fit_changed)
	for ref in editor_snapshots:
		if ref.get_ref()==ed: return
	editor_snapshots[weakref(ed)]=ed.liv.duplicate(true)

# A hold counts copies, not slot order. Swapping left and right costs nothing.
func same_guns(a,b):
	if a==b: return true
	if a.size()!=b.size(): return false
	var left=a.duplicate()
	var right=b.duplicate()
	left.sort()
	right.sort()
	return left==right

func tick():
	if not active() or host.combat: return false
	if Time.get_ticks_msec()<last_check+80: return false
	last_check=Time.get_ticks_msec()
	var model=str(host.models.style_default)
	if overlay.locked(model):
		host.select_aircraft(selected)
		model=str(host.models.style_default)
	check_editor()
	var guns=uf_supply_guns()
	if model==selected and same_guns(guns,last_fit): return false
	last_fit=guns
	selected=model
	return true
