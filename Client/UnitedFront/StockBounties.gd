extends RefCounted

# Only for the 4.1.7 tree. 4.2.0 already attributes special kills by seat.
const KINDS={"alpha_tank":0,"reaver":1,"big_artillery":4,"big_tunneler":5,"big_spitter":6,"big_fort_laser":7,"spire_boss":8}
const EVENT="uf_stock_kill"
var front
var net
var pilot
var pending=[]
var stage=0
var mission=""
var received={}

func setup(game):
	front=game
	net=game.get_node("/root/Net")
	net.sortie_ev.connect(on_event)

func watch(actor):
	var path=actor.get_script().resource_path
	if path.begins_with("res://scripts/") and path.get_file().get_basename() in KINDS:
		pending.append(weakref(actor))

func update(scene,report):
	if scene.get_instance_id()!=stage:
		stage=scene.get_instance_id()
		received.clear()
		mission=""
		pilot=front.get_node_or_null("/root/Xinba/XinbaResearch")
	if not is_instance_valid(pilot) or not pilot.started or report.is_empty() or report.get("watch",false):
		mission=""
		return
	mission=report.get("mission_id","")
	if mission=="" or pending.is_empty(): return
	if net.online() and not net.is_host():
		pending.clear()
		return
	var batch=pending
	pending=[]
	for ref in batch:
		var actor=ref.get_ref()
		if actor!=null and scene.is_ancestor_of(actor): attach(actor)

func attach(actor):
	var source=actor.get_script()
	var kind=source.resource_path.get_file().get_basename()
	if source.resource_path!="res://scripts/"+kind+".gd" or actor.get("dead")==true or actor.get("puppet")==true: return
	var index=KINDS[kind]
	if kind=="alpha_tank":
		if actor.mod_id=="aberrant_brute": index=2
		elif actor.mod_id!="aberrant_alpha": return
	var observer=load("res://UnitedFront/Rewards/"+kind+".gd")
	if observer==null or not observer.can_instantiate() or observer.get_base_script()!=source: return
	# Preserve the instantiated actor, including references used by AI and physics.
	# Register the original path before the companion's exact-path checks.
	if actor.has_meta("big_beta") and pilot.tally!=null:
		pilot.tally.variants.track(actor,source.resource_path)
	var state={}
	for prop in source.get_script_property_list():
		if prop.usage & PROPERTY_USAGE_SCRIPT_VARIABLE:
			state[prop.name]=actor.get(prop.name)
	actor.set_script(observer)
	for key in state: actor.set(key,state[key])
	actor.uf_finish=finish.bind(index,stage)

func finish(actor,mine,seat,index,scene_id):
	if scene_id!=stage or actor.has_meta("uf_final_hit"): return
	actor.set_meta("uf_final_hit",true)
	if seat==0:
		var bonus=pilot.attack_bonus
		if bonus.shot_slot>0: seat=bonus.shot_slot
		elif bonus.blade_slot>0: seat=bonus.blade_slot
		elif mine: seat=net.my_slot
		elif net.online() and net.is_host():
			var sender=net.get_multiplayer().get_remote_sender_id()
			if sender>1: seat=net.slot_of_peer(sender)
	# Some Xinba projectiles write _xb_owner immediately after hit returns.
	credit.call_deferred(weakref(actor),stage,index,seat,actor.get_instance_id())

func credit(ref,scene_id,index,seat,id):
	if stage!=scene_id or mission=="" or not is_instance_valid(pilot) or not pilot.combat: return
	var actor=ref.get_ref()
	if actor!=null and actor.get_meta("_xb_owner",0)>0: seat=actor.get_meta("_xb_owner")
	if seat<=0: return
	if seat==net.my_slot:
		record(index,id)
	elif net.online() and net.is_host() and net.is_human(seat):
		net.send_sortie_ev(EVENT,{"mission":mission,"index":index,"id":id},seat)

func on_event(kind,payload,_sender):
	# NDIV permits custom sortie events only from the server.
	if kind!=EVENT or not net.online() or net.is_host() or mission=="" or payload.get("mission")!=mission: return
	if not is_instance_valid(pilot) or not pilot.combat: return
	record(payload.get("index"),payload.get("id"))

func record(index,id):
	if not index is int or index not in [0,1,2,4,5,6,7,8] or not id is int or received.has(id): return
	if not front.supply_enabled or front.stock_bridge==null or not front.stock_bridge.active(): return
	received[id]=true
	front.stock_bridge.overlay.final_hits[index]+=1
