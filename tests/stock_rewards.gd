extends Node
# Isolated NDIV test autoload. Never use the player's account file.
class Fixture extends Node:
	const ACCOUNT_FILE="user://uf_reward_fixture.json"
	var account={"research":{"bal":{"xb_sl":31,"xb_ge":7}},"unlocks":{}}
	var me={}
	func grant_unlock(id):
		account.unlocks[id]=true
	func save_account():
		var f=FileAccess.open(ACCOUNT_FILE,FileAccess.WRITE)
		f.store_string(JSON.stringify(account))
		f.close()

func _ready():
	await get_tree().create_timer(1).timeout
	if not load("res://UnitedFront/UnitedFront.gd").can_instantiate(): return fail("client")
	var host=get_node("/root/Xinba/XinbaResearch")
	var fixture=Fixture.new()
	add_child(fixture)
	var original=host.account.get_script().new()
	for prop in host.account.get_script().get_script_property_list():
		var v=host.account.get(prop.name)
		original.set(prop.name,v.duplicate(true) if v is Array or v is Dictionary else v)
	if not original.bind_native(fixture,host.root_dir): return fail("bind")
	var stock=load("res://UnitedFront/SupplyAccount.gd").new()
	stock.assign(original,{"f4":1},{"type87v3":1},[])
	if stock.read_only or stock.native or stock._commit(stock.data): return fail("stock isolation")
	var unlocks=fixture.account.unlocks.duplicate(true)
	stock.begin_sortie()
	if original.before_sortie!=[31,7,0]: return fail("snapshot")
	var rows=[[1,"pilot",true,21,0,0,0,0,"",0,1]]
	var counts=[0,20,0,0,0,1,0]
	if not stock.settle(rows,1,"sortie",counts,true,false,true): return fail("settlement "+stock.issue)
	var paid=JSON.parse_string(FileAccess.get_file_as_string(fixture.ACCOUNT_FILE)).research.bal
	print("UFTEST paid ",paid," ",stock.data.last)
	var saved=fixture.account.research.bal.duplicate()
	if paid.xb_sl<=31 or paid.xb_ge<=7 or paid.xb_sl!=saved.xb_sl or paid.xb_ge!=saved.xb_ge: return fail("balance")
	if fixture.account.unlocks!=unlocks or stock.locked("f4") or not stock.locked("j8") or not stock.gun_locked("amws21") or stock.gun_locked("type87v3"): return fail("equipment")
	stock.begin_sortie()
	if stock.settle(rows,1,"sortie",counts,true,false,true): return fail("duplicate")
	if not stock.skip_range() or fixture.account.research.bal!=saved: return fail("range")
	var native=ResourceLoader.exists("res://scripts/xinba/research/Bounties.gd")
	if not native:
		if not await check_hits(stock): return fail("hit tracking")
	var rates=[20,25,20,0,5,30,2,10,10]
	for i in rates.size():
		if i==3: continue
		stock.begin_sortie()
		stock.final_hits[i]=1
		var report=stock.final_hits.duplicate() if native else []
		var token="special"+str(i)
		if not stock.settle(rows,1,token,counts,true,false,true,report): return fail(token)
		var sl=rates[i] if i in [0,2] else 0
		var ge=rates[i] if i not in [0,2] else 0
		var last=stock.data.last
		print("UFTEST ",token," ",last.specialSL," SL ",last.specialGE," GE")
		if last.specialSL!=sl or last.specialGE!=ge: return fail("bounty rates")
		var bal=fixture.account.research.bal
		if bal.xb_sl!=saved.xb_sl+220+sl or bal.xb_ge!=saved.xb_ge+1+ge: return fail("saved bounty")
		saved=bal.duplicate()
		if stock.settle(rows,1,token,counts,true,false,true,report): return fail("repeat bounty")
		if not original.before_sortie.is_empty() or fixture.account.unlocks!=unlocks: return fail("isolation")
	original.read_only=true
	stock.assign(original,{"f4":1},{},[])
	stock.begin_sortie()
	if not stock.read_only or stock.settle(rows,1,"blocked",counts,true,false,true): return fail("read-only")
	print("UFTEST PASS")
	get_tree().quit()

func fail(reason):
	print("UFTEST FAIL ",reason)
	get_tree().quit(1)

var supply_enabled=true
var stock_bridge
class TestPilot:
	var combat=true
	var attack_bonus={"shot_slot":0,"blade_slot":0}
class TestNet:
	var my_slot=1
	var host=true
	var sent=[]
	func online(): return true
	func is_host(): return host
	func is_human(slot): return slot in [1,2]
	func send_sortie_ev(kind,event,slot): sent.append([kind,event,slot])
class Bridge:
	var overlay
	func active(): return true

func check_hits(stock):
	stock_bridge=Bridge.new()
	stock_bridge.overlay=stock
	var tracker=load("res://UnitedFront/StockBounties.gd").new()
	tracker.setup(self)
	tracker.mission="fixture"
	tracker.net=TestNet.new()
	tracker.pilot=TestPilot.new()
	for kind in tracker.KINDS:
		var script=load("res://UnitedFront/Rewards/"+kind+".gd")
		if script==null or not script.can_instantiate(): return false
		if kind in ["big_artillery","big_tunneler","big_spitter"]:
			var big=script.get_base_script().new()
			big.hp=713
			big.pos=Vector3.ONE
			tracker.attach(big)
			print("UFTEST state ",kind," ",big.hp," ",big.pos)
			if big.hp!=713 or big.pos!=Vector3.ONE or big.get_script()!=script: return false
			big.free()
	var reaver=load("res://scripts/reaver.gd").new({"player":{"pos":Vector3.ZERO},"sfx":null},Vector3.ONE,0.5)
	reaver.hp=17
	tracker.attach(reaver)
	reaver.hit(10.0,Vector3.ONE,Vector3.UP,true)
	reaver.hit("body",10.0,Vector3.ONE,Vector3.UP,true)
	reaver.free()
	for kind in ["aberrant_alpha","aberrant_brute"]:
		var actor=load("res://scripts/alpha_tank.gd").new({"player":{"pos":Vector3.ZERO}},Vector3.ONE,0.5)
		actor.mod_id=kind
		actor.hp=17
		tracker.attach(actor)
		if actor.hp!=17 or actor.pos!=Vector3.ONE or actor.mod_id!=kind: return false
		for damage in [10,10,10]: actor.hit("body",damage,Vector3.ONE,Vector3.UP,true)
		print("UFTEST fatal ",actor.get_script().resource_path," ",actor.dead," ",actor.has_meta("uf_final_hit"))
		actor.free()
	await get_tree().process_frame
	print("UFTEST tracked ",stock.final_hits)
	if stock.final_hits!=[1,1,1,0,0,0,0,0,0]: return false
	tracker.credit(weakref(self),0,5,2,123)
	tracker.credit(weakref(self),0,5,3,124)
	if tracker.net.sent.size()!=1 or tracker.net.sent[0][2]!=2 or stock.final_hits[5]!=0: return false
	var event=tracker.net.sent[0]
	tracker.net.host=false
	tracker.mission="other"
	tracker.on_event(event[0],event[1],1)
	if stock.final_hits[5]!=0: return false
	tracker.mission="fixture"
	for repeat in 2: tracker.on_event(event[0],event[1],1)
	if stock.final_hits[5]!=1: return false
	supply_enabled=false
	tracker.record(6,125)
	supply_enabled=true
	return stock.final_hits[6]==0
