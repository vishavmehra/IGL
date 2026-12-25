// The fog of war over one zone. "part" opens it from the middle; "tint" glows at the torn edge.
shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, shadows_disabled;
#include "noise.gdshaderinc"

uniform float density = 0.5;
uniform float part : hint_range(0.0, 1.0) = 0.0;
uniform float seed = 0.0;
uniform float drift = 1.0;
uniform vec3 tint : source_color = vec3(1.0, 0.3, 0.35);
varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 q = UV * 2.0 - 1.0;
	float n = fbm(wpos.xz * 0.95 + vec2(TIME * 0.07 * drift + seed, seed * 1.7));
	float body = smoothstep(0.38, 0.80, n);
	float fade = 1.0 - smoothstep(0.45, 1.0, length(q) * 0.85 + (n - 0.5) * 0.7);
	// Nothing may reach the sheet's own border, or it shows as a straight line.
	fade *= 1.0 - smoothstep(0.7, 1.0, max(abs(q.x), abs(q.y)));
	float r = length(q) + (n - 0.5) * 0.45;
	float open = smoothstep(part * 1.9 - 0.45, part * 1.9, r);
	float torn = part * (1.0 - smoothstep(0.0, 0.35, abs(r - part * 1.55)));
	vec3 col = mix(vec3(0.40, 0.45, 0.63), vec3(0.80, 0.72, 0.72), smoothstep(0.45, 0.75, n));
	ALBEDO = pow(mix(col, tint, torn * 0.55), vec3(2.2));
	ALPHA = clamp(body * fade * density * open + torn * body * 0.25, 0.0, 1.0);
}
