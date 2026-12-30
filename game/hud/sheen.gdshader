// The wet sheen of a plate: brighter and denser at the top right, darker and clearer at the bottom left. Not on its rim.
shader_type canvas_item;

uniform vec2 size = vec2(100.0);
varying vec2 at;

void vertex() {
	at = VERTEX;
}

void fragment() {
	if (at.x >= 0.0 && at.y >= 0.0 && at.x <= size.x && at.y <= size.y) {
		vec2 way = vec2(-0.574, 0.819); // 125 degrees
		vec2 p = at / size - 0.5;
		float t = clamp(dot(p, way) / (abs(way.x) + abs(way.y)) + 0.5, 0.0, 1.0);
		vec3 shine = t < 0.35 ? mix(vec3(1.0, 0.894, 0.91), vec3(1.0), t / 0.35) : mix(vec3(1.0), vec3(0.659, 0.502, 0.541), (t - 0.35) / 0.65);
		COLOR.rgb *= shine;
		COLOR.a *= mix(0.94, 0.72, t);
	}
}
