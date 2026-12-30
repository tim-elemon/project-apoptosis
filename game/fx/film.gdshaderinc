uniform float exposure = 1.0; // 2 to the power of the place's exposure

// The light that the film curve turns back into this colour. Same sum as SceneGrade.Unfilmed.
vec3 unfilmed(vec3 shown) {
	vec3 y = min(shown, vec3(0.95));
	vec3 a = 2.51 - 2.43 * y;
	vec3 b = 0.03 - 0.59 * y;
	return (-b + sqrt(b * b + 0.56 * a * y)) / (2.0 * a) / exposure;
}
