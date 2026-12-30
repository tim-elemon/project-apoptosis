// The plate behind an enemy's name and the bar under it, 7.6 x 1.85 studs, facing the camera.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform, fog_disabled;

instance uniform float share = 1.0;
instance uniform vec4 fill = vec4(1.0);
instance uniform vec4 dark = vec4(1.0);
instance uniform vec4 rim = vec4(1.0);
varying vec2 at;

void vertex() {
	at = VERTEX.xy;
	VERTEX = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz + VERTEX;
}

// Distance to a box with round corners.
float plate(vec2 p, vec2 half_size, float corner) {
	vec2 q = abs(p) - half_size + corner;
	return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - corner;
}

void fragment() {
	float soft = fwidth(at.y);
	float title = plate(at - vec2(0.0, 0.481), vec2(3.8, 0.444), 0.25);
	vec2 p = at - vec2(0.0, -0.518);
	float bar = plate(p, vec2(3.192, 0.296), 0.296);
	ALBEDO = dark.rgb;
	ALPHA = 0.72 * smoothstep(soft, -soft, title);
	if (bar < 0.06) {
		float full = 3.192 * share;
		float inside = plate(p + vec2(3.192 - full, 0.0), vec2(max(full, 0.001), 0.296), min(0.296, full));
		ALBEDO = bar > 0.0 ? rim.rgb : inside < 0.0 ? fill.rgb : dark.rgb;
		ALPHA = bar > 0.0 || inside < 0.0 ? 1.0 : 0.9;
	}
}
