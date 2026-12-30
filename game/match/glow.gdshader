// An enemy one can see through walls: half its colour, brighter at its edge.
shader_type spatial;
render_mode unshaded, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;
stencil_mode read, write, compare_not_equal, 1; // each pixel once, however many parts lie behind each other

uniform vec4 color = vec4(1.0);

void fragment() {
	float edge = pow(1.0 - abs(dot(normalize(NORMAL), VIEW)), 3.0);
	ALBEDO = color.rgb;
	ALPHA = mix(0.15, 0.95, edge);
}
