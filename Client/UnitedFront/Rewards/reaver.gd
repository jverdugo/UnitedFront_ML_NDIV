extends "res://scripts/reaver.gd"

var uf_finish:Callable

# Already constructed by NDIV. Keep the existing actor's state.
func _init():
	pass

# Xinba's older contact dispatcher calls subclasses in part-first order.
func hit(damage,point,direction,local,part="")->void:
	if damage is String:
		hit(point,direction,local,part,damage)
		return
	if dead: return
	super.hit(damage,point,direction,local,part)
	if dead: uf_finish.call(self,local,0)
