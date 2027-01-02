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
	var expected="uf_clear"
	var ss
	func _holds(loss,_since): return dead and loss.loss.of=="heavy:op_guard"
	func _go(event,_now):
		assert(event.id==expected and event["do"].back()==["win"])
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
class Target:
	extends Node3D
	var dead=true
	var puppet=false

func observed_kills():
	var game=load("res://UnitedFront/UnitedFront.gd").new()
	game.trace={"confirmed":false}
	var scene=Node.new()
	root.add_child(scene)
	current_scene=scene
	var report={"watch":false}
	for i in 6:
		var target=Target.new()
		scene.add_child(target)
		target.dead=i!=4
		target.puppet=i==5
		game.specialist_watch[target.get_instance_id()]=[weakref(target),"reaver"]
		target.tree_exiting.connect(game.reaver_exiting.bind(target),CONNECT_ONE_SHOT)
		if i!=0: target.free()
	game.observe_specialists(scene,report)
	game.observe_specialists(scene,report)
	assert(report.special.reaver==4,"ignore despawns, puppets and duplicate observations")
	current_scene=null
	scene.free()
	game.free()
	return report.special.reaver

func _initialize():
	run_checks.call_deferred()

func run_checks():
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
	var tunnel=load("res://tunneler/big_tunneler.gd").new()
	b.add_child(tunnel)
	var group=Node3D.new()
	b.add_child(group)
	var batch={"node":group,"creatures":[true]}
	b.swarm.blobs.append(batch)
	tunnel._res=[batch]
	assert(check.field_empty(b,b.story,ev.ss.director,add,ev.fired),"optional Tunneler with parked batch")
	tunnel._res.clear()
	assert(not check.field_empty(b,b.story,ev.ss.director,add,ev.fired),"released batch still fights")
	batch.creatures=[false]
	assert(check.check(b,op,4500),"live Tunneler cannot block field clearance")
	assert(not check.check(b,op,5100) and ev.calls==1)
	# Same four Reavers on a normal attack must never grant a cull win.
	b.story=Story.new()
	ev=b.story.events
	ev.ss=b.story.ss
	ev.expected="uf_cull"
	op._uf.early_clear=false
	for i in 4: add["elite"+str(i)]={"kind":"big","beta":"reaver"}
	var hunt=load("res://UnitedFront/FieldClear.gd").new()
	assert(not hunt.check(b,op,0,4))
	op.changes.events=[{"id":"intercepted"}]
	ev.fired.intercepted=1
	assert(not hunt.check(b,op,500,3),"visiting the sites alone is not a kill")
	ev.fired.clear()
	b.story.slave=true
	assert(not hunt.check(b,op,1000,4))
	b.story.slave=false
	ev.fired.fallback=1
	assert(not hunt.check(b,op,1500,4))
	ev.fired.clear()
	assert(hunt.check(b,op,2000,observed_kills()),"all four killed before sites or waves")
	assert(hunt.finish_event=="intercepted" and ev.ss.op_result==1)
	assert(not hunt.check(b,op,2600,4) and ev.calls==1)
	print("PASS host-only Reaver cull victory before final wave")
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
