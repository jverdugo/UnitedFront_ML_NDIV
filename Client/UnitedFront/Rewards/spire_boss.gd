extends "res://scripts/spire_boss.gd"

var uf_finish:Callable

# Already constructed by NDIV. Keep the existing actor's state.
func _init():
	pass

var uf_fatal=false

func _damage(n:int,each:int=SHOT)->void:
	var alive=not dead
	super._damage(n,each)
	uf_fatal=alive and dead and not ai_round and each==SHOT

func _assist(slot:int,hits:int)->void:
	super._assist(slot,hits)
	if uf_fatal:
		uf_fatal=false
		uf_finish.call(self,false,slot)
