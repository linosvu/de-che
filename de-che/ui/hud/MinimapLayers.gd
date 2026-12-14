extends RefCounted
## Draw policy shared by the small and expanded maps. Positions stay unchanged.

static func player_order(players: Array, local_player: int) -> Array:
	var ordered := players.duplicate()
	ordered.sort_custom(func(a: int, b: int) -> bool:
		var rank_a := 0 if a <= 0 else 1 if a == local_player else 2
		var rank_b := 0 if b <= 0 else 1 if b == local_player else 2
		return rank_a < rank_b if rank_a != rank_b else a < b
	)
	return ordered

static func hostile(player: int, local_player: int) -> bool:
	return player > 0 and player != local_player

static func clip_view(corners: PackedVector3Array, half: float) -> PackedVector3Array:
	var polygon := corners
	for plane in range(4):
		if polygon.is_empty(): break
		var clipped := PackedVector3Array()
		var axis := 0 if plane < 2 else 2
		var sign_value := 1.0 if plane % 2 == 0 else -1.0
		var a: Vector3 = polygon[-1]
		var da: float = half - a[axis] * sign_value
		for b: Vector3 in polygon:
			var db: float = half - b[axis] * sign_value
			if (da >= 0) != (db >= 0): clipped.append(a.lerp(b, da / (da - db)))
			if db >= 0: clipped.append(b)
			a = b
			da = db
		polygon = clipped
	return polygon
