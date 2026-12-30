// A mark on an enemy that is seen through everything: a ring, or a gem that is always 20 pixels large.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, skip_vertex_transform, fog_disabled;

uniform int kind = 0;
uniform vec4 color = vec4(1.0);
varying vec2 at;

void vertex() {
	at = VERTEX.xy * 2.0;
	vec3 middle = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz;
	// How large a pixel of a 1080 lines tall screen is there.
	float pixel = -middle.z / PROJECTION_MATRIX[1][1] * 2.0 / 1080.0;
	float size = kind == 0 ? 3.4 + 8.0 * abs(pixel) : 20.0 * abs(pixel);
	VERTEX = middle + vec3(VERTEX.xy * size, 0.0);
}

void fragment() {
	float far = kind == 0 ? length(at) / 0.7 : (abs(at.x) + abs(at.y)) / 0.88;
	float soft = fwidth(far);
	float inside = smoothstep(1.0 + soft, 1.0 - soft, far);
	float rim = smoothstep(0.8 - soft, 0.8 + soft, far);
	ALBEDO = kind == 0 ? color.rgb : color.rgb * (1.0 - 0.95 * rim);
	ALPHA = inside * (kind == 0 ? mix(0.35, 1.0, rim) : 1.0);
}
