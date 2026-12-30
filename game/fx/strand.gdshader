// A twisted fibre. Its picture is mostly ink, so it is drawn twice as bright.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
#include "film.gdshaderinc"

uniform sampler2D picture : source_color, repeat_enable, filter_linear_mipmap_anisotropic;

void fragment() {
	vec4 p = texture(picture, UV);
	ALBEDO = unfilmed(p.rgb * COLOR.rgb * 2.0);
	ALPHA = p.a;
}
