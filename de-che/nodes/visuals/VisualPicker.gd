extends RefCounted
## Cached native triangle BVHs shared by every instance of a mesh.
## Input and Camera3D projection both use viewport coordinates (no DPI scaling).
var _triangles: Dictionary = {}

func mesh_distance(mesh: Mesh, transform: Transform3D, origin: Vector3, direction: Vector3) -> float:
	if mesh == null or is_zero_approx(transform.basis.determinant()): return INF
	var inverse := transform.affine_inverse()
	var local_origin := inverse * origin
	var local_direction := inverse.basis * direction
	if mesh.get_aabb().intersects_ray(local_origin, local_direction) == null: return INF
	if not _triangles.has(mesh): _triangles[mesh] = mesh.generate_triangle_mesh()
	var triangles: TriangleMesh = _triangles[mesh]
	if triangles == null: return INF
	var hit := triangles.intersect_ray(local_origin, local_direction)
	if hit.is_empty(): return INF
	var point: Vector3 = transform * Vector3(hit.position)
	return origin.distance_to(point)
