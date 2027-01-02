extends SceneTree

class Desk:
	extends RefCounted
	func get_local_mouse_position(): return Vector2.ZERO
	func make_input_local(event): return event
	func queue_redraw(): pass

class TestNet:
	extends RefCounted
	var sortie_group=[4,3]
	func online(): return true

class TestSortie:
	extends RefCounted
	var aborted=false
	var op_result=0
	var host=true
	var cues=[]
	func authority(): return host
	func cue(c): cues.append(c)

class Story:
	extends RefCounted
	var slave=false
	var ending=""
	var ss=TestSortie.new()

class Pilot:
	extends RefCounted
	var alive=true
	var pos=Vector3(50,10,100)

class Battle:
	extends RefCounted
	var story=Story.new()
	var player=Pilot.new()
	var remotes={3:Pilot.new()}
	var mission_t=0.0
	var net=TestNet.new()
	func get_node_or_null(_path): return net

func click(desk,x):
	var event=InputEventMouseButton.new()
	event.button_index=MOUSE_BUTTON_LEFT
	event.pressed=true
	event.position=Vector2(x,625)
	assert(desk.handle(event))

func _initialize():
	var game=load("res://UnitedFront/UnitedFront.gd").new()
	var desk=load("res://UnitedFront/Atlas.gd").new()
	game.catalog=load("res://UnitedFront/Catalog.gd").new()
	game.catalog.languages.en=JSON.parse_string(FileAccess.get_file_as_string("res://UnitedFront/lang/en.json"))
	game.online=true
	game.board_limit=Time.get_ticks_msec()+60000
	game.briefings={"moji":{"mission_id":"one","priority":2,"metal_available":true}}
	game.world={"supply":{"global_stock":{"metal_cloud":1}}}
	desk.panel=Desk.new()
	desk.g=game
	desk.officer=0
	desk.dispatch_node="moji"
	click(desk,960)
	assert(game.queue.is_empty() and desk.metal_request=="one")
	click(desk,960)
	assert(desk.metal_request=="")
	click(desk,960)
	click(desk,540)
	var body=JSON.parse_string(game.queue.pop_front()[3])
	assert(body.metal_cloud and body.mission_id=="one" and body.request_id.length()==32)
	click(desk,540)
	assert(not JSON.parse_string(game.queue.pop_front()[3]).metal_cloud)
	game.team={"leader":false}
	assert(not desk.metal_option(game.briefings.moji))
	game.team={}
	game.world.supply.global_stock.metal_cloud=0
	assert(not desk.metal_option(game.briefings.moji))
	var battle=Battle.new()
	var report={"sortie_id":"wing"}
	var plan={"op":{"_uf":{}}}
	var ss=battle.story.ss
	battle.mission_t=89
	game.metal_tick(battle,plan,report)
	plan.op._uf.metal_cloud=true
	ss.host=false
	game.metal_tick(battle,plan,report)
	assert(ss.cues.is_empty())
	ss.host=true
	for second in [89,89.1,90,95]:
		battle.mission_t=second
		game.metal_tick(battle,plan,report)
	battle.player.alive=false
	battle.remotes[3].pos=Vector3(300,20,400)
	for second in [99,100,109,110,112]:
		battle.mission_t=second
		game.metal_tick(battle,plan,report)
	assert(ss.cues.size()==3 and ss.cues[0][2]==[50,100] and ss.cues[1][2]==[300,400] and ss.cues[2][2]==[300,400])
	game.free()
	print("PASS Rei Metal Cloud opt-in, stock gate, wing authority, fallback and three salvos")
	quit()
