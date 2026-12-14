extends RefCounted
## Control tạo bằng code: fill kéo đầy cha; mount_centered đặt nội dung giữa bằng CenterContainer.


static func fill(node: Control) -> void:
	node.layout_mode = 1
	node.anchor_left = 0.0
	node.anchor_top = 0.0
	node.anchor_right = 1.0
	node.anchor_bottom = 1.0
	node.offset_left = 0.0
	node.offset_top = 0.0
	node.offset_right = 0.0
	node.offset_bottom = 0.0
	node.grow_horizontal = Control.GROW_DIRECTION_BOTH
	node.grow_vertical = Control.GROW_DIRECTION_BOTH


## Gắn content vào giữa parent. min_size là kích thước tối thiểu của khung nội dung.
static func mount_centered(parent: Control, content: Control, min_size: Vector2) -> CenterContainer:
	var host := CenterContainer.new()
	host.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(host)
	fill(host)
	content.custom_minimum_size = min_size
	host.add_child(content)
	return host
