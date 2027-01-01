extends "res://scripts/big_artillery.gd"

var uf_finish:Callable

# Already constructed by NDIV. Keep the existing actor's state.
func _init():
	pass

func hit(part:String,dmg:float,at:Vector3,dir:Vector3,mine:bool)->void:
	if dead: return
	super.hit(part,dmg,at,dir,mine)
	if dead: uf_finish.call(self,mine,0)
