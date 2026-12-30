// A flat picture that faces the camera. INSTANCE_CUSTOM.x turns it. Its size is half its width, as with Roblox's particles.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform;
#include "film.gdshaderinc"

uniform sampler2D picture : source_color, repeat_disable;

void vertex() {
	float s = sin(INSTANCE_CUSTOM.x);
	float c = cos(INSTANCE_CUSTOM.x);
	vec2 corner = mat2(vec2(c, s), vec2(-s, c)) * VERTEX.xy * 2.0 * length(MODEL_MATRIX[0].xyz);
	VERTEX = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz + vec3(corner, 0.0);
}

void fragment() {
	vec4 p = texture(picture, UV);
	ALBEDO = unfilmed(p.rgb * COLOR.rgb);
	ALPHA = p.a * COLOR.a;
}
