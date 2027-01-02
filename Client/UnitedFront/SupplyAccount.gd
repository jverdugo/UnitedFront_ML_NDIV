extends "res://scripts/xinba/research/Account.gd"

# The compiled research board and flight scripts both expect an Account.
# Keep their type checks and calculations, but never save the temporary ledger.
var aircraft_stock={}
var gun_stock={}
var director_guns={}
var upgrade_keys=[]
var personal
var reward_policy=Callable()
var final_hits=[0,0,0,0,0,0,0,0,0]

func assign(original,available,arms,retrofits):
	for property in original.get_script().get_script_property_list():
		var value=original.get(property.name)
		if value is Array or value is Dictionary: value=value.duplicate(true)
		set(property.name,value)
	# Pilot checks read_only before calling settle. Preserve the real session
	# policy, but keep native sync and all equipment commits off this copy.
	personal=original
	native=false
	read_only=original.read_only
	aircraft_stock=available.duplicate()
	gun_stock=arms.duplicate()
	director_guns=arms.duplicate()
	upgrade_keys=retrofits.duplicate()
	data.owned={}
	data.weapons={}
	data.parts={}
	data.air_slots={}
	data.gun_parts={}
	data.gun_slots={}
	data.pylons={}
	for field in data:
		if data[field] is bool and field!="en": data[field]=false
	# Only the temporary Director account sees these special components.
	# Native traits (weight, avionics, etc.) remain part of each airframe.
	for flag in ["j20_blades","t50_foil","cocoon_su37ub","cocoon_su47e"]:
		data[flag]=retrofits.has(flag)
	data.carry_delta=0
	for id in entries:
		if not locked(id): data.owned[id]=true
	for id in gun_defs:
		if not gun_locked(id): data.weapons[id]=true
	for reward in retrofits:
		var tech=str(reward)
		for rack in tech_ids.racks:
			if tech==tech_ids.racks[rack]:
				data.weapons[rack]=true
				gun_stock[rack]=1
		for mod in OPTIONS:
			if tech!="gun_"+mod: continue
			for id in data.weapons:
				if gun_defs[id].get("pod",false) or id=="mk57": continue
				var picks=data.gun_parts.get(id,[])
				if picks.size()<int(gun_defs[id].get("slots",0)) and picks.count(mod)<upgrade_limit(id,mod):
					picks.append(mod)
					data.gun_parts[id]=picks
					data.gun_slots[id]=picks.size()
		for attr in ATTR:
			if tech!="tsf_"+attr: continue
			for id in data.owned:
				if not data.parts.has(id): data.parts[id]={}
				var n=mini(4,data.parts[id].get(attr,[0,0])[1]+1)
				data.parts[id][attr]=[n,n]
				data.air_slots[id]=slots(id)

func locked(id:String)->bool:
	return int(aircraft_stock.get(key_for(id),0))<=0

func gun_locked(id:String)->bool:
	return int(gun_stock.get(id,0))<=0

func rank_needed(_id:String)->int:
	return 0

func rank_ok(_id:String)->bool:
	return true

func _commit(_next:Dictionary)->bool:
	return false

func begin_sortie()->void:
	final_hits.fill(0)
	personal.begin_sortie()
	issue=personal.issue

func skip_range()->bool:
	var skipped=personal.skip_range()
	issue=personal.issue
	return skipped

func settle(rows:Array,slot:int,token:String,counts:Array=[],success:bool=false,rescued:bool=false,allow_extra:bool=false,special:Array=[])->bool:
	var args=[rows,slot,token,counts,success,rescued,allow_extra]
	var paid
	# Use exactly one source. Native 4.2.0 reports also include hostile TSFs.
	var hits=special if not special.is_empty() else final_hits
	# A reconnect can retire stock while the old ledger still has a debrief.
	# Forward native seat counts unchanged. Never convert legacy UF hits to Xinba kills.
	if not reward_policy.is_null() and (not reward_policy.is_valid() or not reward_policy.call()):
		if not special.is_empty(): args.append(special)
		paid=personal.callv("settle",args)
	elif allow_extra and hits.size()==9 and hits.any(func(n): return n is int and n>0):
		var settlement=load("res://UnitedFront/BountySettlement.gd").new()
		paid=settlement.pay(personal,args,hits,not special.is_empty())
	else:
		paid=personal.callv("settle",args)
	issue=personal.issue
	if paid:
		data.last=personal.data.last.duplicate(true)
		data.silver=personal.data.silver
		data.gold=personal.data.gold
		data.silverTenths=personal.data.get("silverTenths",0)
		_gates(true)
	return paid
