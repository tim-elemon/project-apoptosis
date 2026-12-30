// A thin skin: a fine line at its edge, almost nothing in the middle, nothing from inside. A weak spot at the camera would paint the whole screen.
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, shadows_disabled;

instance uniform vec4 color = vec4(1.0);

void fragment() {
	float edge = pow(1.0 - abs(dot(NORMAL, VIEW)), 6.0);
	ALBEDO = color.rgb;
	ALPHA = color.a * (0.03 + 0.8 * edge) * smoothstep(1.5, 5.0, length(VERTEX)); // or its rim is a sheet across the screen
}
