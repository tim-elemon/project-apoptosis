// The red edge of a hit, only on the side it came from.
shader_type canvas_item;

uniform vec2 side = vec2(1.0, 0.0); // zero for all around

void fragment() {
	float along = 0.5 + dot(UV - 0.5, side);
	COLOR = texture(TEXTURE, UV) * COLOR;
	COLOR.a *= dot(side, side) > 0.0 ? smoothstep(0.55, 0.85, along) : 1.0;
}
