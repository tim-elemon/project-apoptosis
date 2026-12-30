// A thin skin: seen at its edge, almost nothing in the middle.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

instance uniform vec4 color = vec4(1.0);

void fragment() {
	float edge = pow(1.0 - abs(dot(NORMAL, VIEW)), 2.0);
	ALBEDO = color.rgb;
	ALPHA = color.a * (0.08 + 0.75 * edge);
}
