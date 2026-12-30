// A shaft of light: a strip from one place to another that turns to the camera, wider at the bottom. Streaks and dust are in its picture.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform, fog_disabled;

uniform sampler2D picture : source_color, repeat_enable;
uniform vec4 color : source_color = vec4(1.0);
uniform vec3 top;
uniform vec3 bottom;
uniform float wide_top;
uniform float wide_bottom;
uniform float strength; // at its brightest
uniform float light = 1.0;

varying float along;

void vertex() {
	along = UV.y;
	vec3 at = mix(top, bottom, along);
	vec3 side = normalize(cross(bottom - top, at - CAMERA_POSITION_WORLD));
	at += side * VERTEX.x * mix(wide_top, wide_bottom, along);
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
}

void fragment() {
	// Nothing at both ends, most of it near the lamp.
	float a = along < 0.18 ? along / 0.18 * strength
		: along < 0.75 ? mix(strength, strength - 0.14, (along - 0.18) / 0.57)
		: (strength - 0.14) * (1.0 - along) / 0.25;
	vec4 p = texture(picture, vec2(UV.x, along - TIME * 0.015));
	ALBEDO = p.rgb * color.rgb * vec3(1.15, 0.75, 0.8) * p.a * max(a, 0.0) * light;
}
