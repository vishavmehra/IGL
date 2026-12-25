// A soft ball of dust, always facing the camera.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled;
#include "noise.gdshaderinc"

uniform float alpha = 0.0;
uniform float seed = 0.0;

void vertex() {
	float size = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	VERTEX *= size;
}

void fragment() {
	vec2 q = UV * 2.0 - 1.0;
	float n = fbm(q * 2.3 + seed);
	float body = 1.0 - smoothstep(0.25, 1.0, length(q) + (n - 0.5) * 0.9);
	ALBEDO = pow(mix(vec3(0.55, 0.43, 0.42), vec3(0.95, 0.80, 0.66), n), vec3(2.2));
	ALPHA = body * alpha;
}
