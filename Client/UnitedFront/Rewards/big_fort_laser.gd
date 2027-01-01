extends "res://scripts/big_fort_laser.gd"

var uf_finish:Callable

# Already constructed by NDIV. Keep the existing actor's state.
func _init():
	pass

func hit(part:Dictionary,dmg:float,at:Vector3,dir:Vector3,mine:bool=true)->void:
	if dead: return
	super.hit(part,dmg,at,dir,mine)
	if dead: uf_finish.call(self,mine,0)
