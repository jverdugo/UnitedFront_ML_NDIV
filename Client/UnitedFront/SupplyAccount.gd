extends "res://scripts/xinba/research/Account.gd"

# The compiled research board and flight scripts both expect an Account.
# Keep their type checks and calculations, but never save the temporary ledger.
var aircraft_stock={}
var gun_stock={}
var director_guns={}
var upgrade_keys=[]

func assign(original,available,arms,retrofits):
	for property in original.get_script().get_script_property_list():
		var value=original.get(property.name)
		if value is Array or value is Dictionary: value=value.duplicate(true)
		set(property.name,value)
	native=false
	read_only=true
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
	data.carry_delta=0
	data.silver=0
	data.gold=0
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
