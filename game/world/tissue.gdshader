// Living tissue: a picture that covers 22 studs, laid on from three sides, so it needs no UVs and rides on moving flesh.
// The instance colour tints it; its alpha is a seed that shifts the picture.
shader_type spatial;

uniform sampler2D picture : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D picture_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D picture_rough : hint_default_white, repeat_enable, filter_linear_mipmap;
uniform sampler2D picture_glow : source_color, hint_default_black, repeat_enable, filter_linear_mipmap;
uniform vec3 glow_color : source_color = vec3(1.0);
uniform float glow = 0.0;
uniform float studs = 22.0;
uniform float relief = 0.15;
uniform float wrap = 1.3; // how far light reaches around a surface; Roblox is this soft

varying vec3 place;
varying vec3 facing;
varying flat vec3 tint;
varying flat float seed;
varying flat vec3 side_x;
varying flat vec3 side_y;
varying flat vec3 side_z;

void vertex() {
	vec3 size = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
	place = VERTEX * size / studs;
	facing = NORMAL / size;
	NORMAL = NORMAL / (size * size); // Godot does not undo uneven scale for batches
	mat3 turn = mat3(VIEW_MATRIX) * mat3(MODEL_MATRIX[0].xyz / size.x, MODEL_MATRIX[1].xyz / size.y, MODEL_MATRIX[2].xyz / size.z);
	side_x = turn[0];
	side_y = turn[1];
	side_z = turn[2];
	tint = pow(COLOR.rgb, vec3(2.2));
	seed = COLOR.a;
}

vec3 bump(vec2 uv) {
	vec3 n = texture(picture_normal, uv).xyz * 2.0 - 1.0;
	n.xy *= relief;
	n.z = sqrt(max(0.0, 1.0 - dot(n.xy, n.xy)));
	return n;
}

void fragment() {
	float blurred = clamp(0.12 + length(VERTEX) / 170.0, 0.0, 0.85); // Roblox's fine lines fade early
	vec3 n = normalize(facing);
	vec3 share = pow(abs(n), vec3(10.0));
	share /= share.x + share.y + share.z;
	vec2 shift = vec2(seed * 7.3, seed * 13.7);
	vec2 ux = place.zy + shift;
	vec2 uy = place.xz + shift;
	vec2 uz = place.xy + shift;
	vec3 sharp = texture(picture, ux).rgb * share.x + texture(picture, uy).rgb * share.y + texture(picture, uz).rgb * share.z;
	vec3 smooth_ = textureLod(picture, ux, 5.0).rgb * share.x + textureLod(picture, uy, 5.0).rgb * share.y + textureLod(picture, uz, 5.0).rgb * share.z;
	ALBEDO = tint * mix(sharp, smooth_, blurred);
	ROUGHNESS = texture(picture_rough, ux).r * share.x + texture(picture_rough, uy).r * share.y + texture(picture_rough, uz).r * share.z;
	vec3 bx = bump(ux);
	vec3 by = bump(uy);
	vec3 bz = bump(uz);
	vec3 local = normalize(
		vec3(bx.z * n.x, bx.y + n.y, bx.x + n.z) * share.x
		+ vec3(by.x + n.x, by.z * n.y, by.y + n.z) * share.y
		+ vec3(bz.x + n.x, bz.y + n.y, bz.z * n.z) * share.z);
	NORMAL = normalize(side_x * local.x + side_y * local.y + side_z * local.z);
	EMISSION = glow * glow_color
		* (texture(picture_glow, ux).rgb * share.x + texture(picture_glow, uy).rgb * share.y + texture(picture_glow, uz).rgb * share.z);
}

void light() {
	float d = (dot(NORMAL, LIGHT) + wrap) / (1.0 + wrap);
	DIFFUSE_LIGHT += max(d, 0.0) * ATTENUATION * LIGHT_COLOR / PI;
	float h = max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0);
	SPECULAR_LIGHT += pow(h, 24.0) * 0.04 * ATTENUATION * LIGHT_COLOR * SPECULAR_AMOUNT * step(0.0, dot(NORMAL, LIGHT));
}
