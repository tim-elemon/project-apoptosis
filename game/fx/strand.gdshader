// A twisted fibre along a curve. Its four bend points are the four columns of the instance's transform; INSTANCE_CUSTOM.x is its
// width, y how often the picture repeats along it. The picture is mostly ink, so it is drawn twice as bright.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform;
#include "film.gdshaderinc"

uniform sampler2D picture : source_color, repeat_enable, filter_linear_mipmap_anisotropic;

void vertex() {
	vec3 a = MODEL_MATRIX[0].xyz;
	vec3 b = MODEL_MATRIX[1].xyz;
	vec3 c = MODEL_MATRIX[2].xyz;
	vec3 d = MODEL_MATRIX[3].xyz;
	float t = VERTEX.x + 0.5;
	float s = 1.0 - t;
	vec3 at = a * s * s * s + b * 3.0 * s * s * t + c * 3.0 * s * t * t + d * t * t * t;
	vec3 way = (b - a) * s * s + (c - b) * 2.0 * s * t + (d - c) * t * t;
	if (dot(way, way) < 1e-8)
		way = d - a + vec3(0.0, 1e-4, 0.0);
	vec3 side = cross(way, CAMERA_POSITION_WORLD - at);
	at += side / max(length(side), 1e-5) * VERTEX.y * INSTANCE_CUSTOM.x;
	UV = vec2(t * INSTANCE_CUSTOM.y, UV.y);
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
}

void fragment() {
	vec4 p = texture(picture, UV);
	ALBEDO = unfilmed(p.rgb * COLOR.rgb * 2.0);
	ALPHA = p.a;
}
