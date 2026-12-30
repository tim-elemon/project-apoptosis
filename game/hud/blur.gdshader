// What is behind a menu, out of focus and darker.
shader_type canvas_item;

uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap;

void fragment() {
	vec3 sum = vec3(0.0);
	for (int i = 0; i < 9; i++) {
		vec2 off = vec2(float(i % 3 - 1), float(i / 3 - 1)) * SCREEN_PIXEL_SIZE * 7.0;
		sum += textureLod(screen, SCREEN_UV + off, 3.0).rgb;
	}
	COLOR = vec4(sum / 9.0 * 0.5, 1.0);
}
