// The sea of clouds far below: two drifting layers, lit warm from the low sun on the left.
shader_type spatial;
render_mode unshaded, cull_disabled, fog_disabled;
#include "noise.gdshaderinc"

uniform float drift = 1.0;
varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float field(vec2 p) {
	vec2 warp = vec2(fbm(p * 0.7 + TIME * 0.012 * drift), fbm(p * 0.7 + 17.0));
	return fbm(p + warp * 1.6 + vec2(TIME * 0.02 * drift, 0.0));
}

void fragment() {
	vec2 p = wpos.xz * 0.19;
	float h = field(p);
	float lit = clamp((h - field(p + vec2(-0.14, 0.02))) * 3.6 + 0.35, 0.0, 1.0);
	float body = smoothstep(0.36, 0.78, h);
	vec3 ink = vec3(0.039, 0.063, 0.133);
	vec3 dusk = vec3(0.110, 0.165, 0.310);
	vec3 shade = vec3(0.245, 0.275, 0.420);
	vec3 warm = vec3(0.760, 0.560, 0.500);
	vec3 col = mix(ink, dusk, smoothstep(0.22, 0.46, h));
	col = mix(col, mix(shade, warm, lit * clamp(1.0 - (wpos.x + 9.0) / 26.0, 0.15, 1.0)), body);
	// Deeper towards the far edge and the corners, so the table stays the bright thing.
	float far = smoothstep(2.0, 18.0, length(wpos.xz * vec2(0.62, 1.0)));
	col = mix(col, ink, far * 0.75);
	ALBEDO = pow(col, vec3(2.2));
}
