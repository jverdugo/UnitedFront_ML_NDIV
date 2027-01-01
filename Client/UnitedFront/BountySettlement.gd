extends "res://scripts/xinba/research/Account.gd"

# Xinba seat order. Index 3 is a hostile TSF, still priced by Xinba.
const RATES=[20,25,20,0,5,30,2,10,10]
var ledger
var credited=[]

func pay(original,args,hits,has_native_bounties):
	# Run the original settlement against personal state only. Its _commit
	# callback below combines both rewards in the same token-protected save.
	ledger=original
	for prop in original.get_script().get_script_property_list():
		set(prop.name,original.get(prop.name))
	for n in hits:
		if not n is int or n<0 or n>65535: return original.callv("settle",args)
	credited=hits.duplicate()
	if has_native_bounties:
		args.append([0,0,0,hits[3],0,0,0,0,0])
	return callv("settle",args)

func _commit(next:Dictionary)->bool:
	var sl=0
	var ge=0
	for i in RATES.size():
		if i in [0,2]: sl+=credited[i]*RATES[i]
		else: ge+=credited[i]*RATES[i]
	next.silver=mini(CAP,next.silver+sl)
	next.gold=mini(CAP,next.gold+ge)
	next.last.silver+=sl
	next.last.gold+=ge
	next.last.killTenths+=10*sl
	next.last.special=credited.duplicate()
	next.last.specialSL=next.last.get("specialSL",0)+sl
	next.last.specialGE=next.last.get("specialGE",0)+ge
	ledger.sync_native()
	return ledger._commit(next)
