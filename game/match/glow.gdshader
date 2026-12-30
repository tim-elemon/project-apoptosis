// An enemy one can see through walls: half its colour, brighter at its edge.
shader_type spatial;
render_mode unshaded, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;

uniform vec4 color = vec4(1.0);

void fragment() {
	float edge = pow(1.0 - abs(dot(normalize(NORMAL), VIEW)), 2.0);
	ALBEDO = color.rgb;
	ALPHA = mix(0.4, 0.95, edge);
}
