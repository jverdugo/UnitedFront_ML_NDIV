extends SceneTree
# No game files or active profiles. Only exercise the host decision and native event request.
class Swarm:
	extends RefCounted
	var authority=true
	var blobs=[{"creatures":[true]},{"creatures":[true]},{"creatures":[true]}]
	func balive(c): return c
class Director:
	extends RefCounted
	var pool=[{"bi":0,"state":"free"},{"bi":1,"state":"out"}]
	var op_sets={"sector0":{"n":2},"sector2":{"n":1}}
class Sortie:
	extends RefCounted
	var aborted=false
	var op_result=0
	var director=Director.new()
	func authority(): return true
class Events:
	extends RefCounted
	var fired={"contact":1,"retire1":1,"phase2":1}
	var _ended=false
	var dead=false
	var calls=0
	var ss
	func _holds(loss,_since): return dead and loss.loss.of=="heavy:op_guard"
	func _go(event,_now):
		assert(event.id=="uf_clear" and event["do"].back()==["win"])
		calls+=1
		ss.op_result=1
class Story:
	extends RefCounted
	var ending=""
	var slave=false
	var groups={"op_pursuit":2}
	var ss=Sortie.new()
	var events=Events.new()
class Battle:
	extends Node
	var mission_t=430
	var swarm=Swarm.new()
	var story=Story.new()
func _initialize():
	var b=Battle.new()
	var ev=b.story.events
	ev.ss=b.story.ss
	var sets={"sector0":{"waves":6},"sector2":{"waves":2}}
	var add={"pursuit":{"kind":"herd","reserve":true},"guard":{"kind":"heavy"}}
	var op={"_uf":{"early_clear":true},"base":"open_coast","changes":{"director":{"sets":sets},"place":{"add":add}}}
	var check=load("res://UnitedFront/FieldClear.gd").new()
	b.swarm.blobs[1].creatures=[false]
	ev.dead=true
	assert(not check.check(b,op,0),"wave gap")
	ev.ss.director.op_sets.sector2.n=2
	ev.dead=false
	assert(not check.check(b,op,500),"heavy still alive")
	ev.dead=true
	b.swarm.blobs[1].creatures=[false,true]
	assert(not check.check(b,op,1000),"one left")
	b.swarm.blobs[1].creatures=[false,false]
	ev.fired.regroup=1
	assert(not check.check(b,op,1500),"conditional reserve released")
	ev.fired.erase("regroup")
	b.story.slave=true
	assert(not check.check(b,op,2000),"guest")
	b.story.slave=false
	op.changes.endless=true
	assert(not check.check(b,op,2500),"endless")
	op.changes.erase("endless")
	op._uf.early_clear=false
	assert(not check.check(b,op,3000),"disabled")
	op._uf.early_clear=true
	op.base="hive_landing_horde"
	assert(not check.check(b,op,3500),"horde")
	op.base="open_coast"
	ev.fired.fallback=1
	assert(not check.check(b,op,4000),"failed objective")
	ev.fired.erase("fallback")
	assert(check.check(b,op,4500))
	assert(not check.check(b,op,5100) and ev.calls==1)
	var pads=[[9999,0],[15001,0],[10000,0],[0,12500]]
	assert(check.choose_pad(pads,Vector2.ZERO,[],[Vector2(0,11000)])==Vector2(10000,0))
	assert(check.choose_pad([[15000,0]],Vector2.ZERO,[],[])==Vector2(15000,0))
	assert(check.choose_pad(pads,Vector2.ZERO,[Vector2(10001,0)],[Vector2(0,12500)])==null)
	check.exfil_at=Vector2(12000,0)
	assert(not check.holding({3:Vector2(12000,0)},100))
	assert(not check.holding({3:Vector2(12351,0)},2900))
	assert(not check.holding({3:Vector2(12000,0)},3000))
	assert(not check.holding({4:Vector2(12000,0)},5500))
	assert(not check.holding({4:Vector2(12000,0)},8499))
	assert(check.holding({4:Vector2(12000,0)},8500))
	b.free()
	print("PASS finite clearance, 10–15 km safe exfil and continuous pilot hold")
	quit()
