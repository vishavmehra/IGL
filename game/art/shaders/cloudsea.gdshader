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

vec3 hex(int c) {
	return vec3(float((c >> 16) & 255), float((c >> 8) & 255), float(c & 255)) / 255.0;
}

// The camera looks down, so the sea is all there is to see: closed, soft, lit from the upper left.
void fragment() {
	vec2 p = wpos.xz * 0.085;
	float h = field(p);
	float lit = clamp((h - field(p + vec2(-0.20, -0.13))) * 2.6 + 0.45, 0.0, 1.0);
	// 1 in the sun's corner, falling smoothly to 0 at the lower right.
	float sun = clamp(0.5 - wpos.x / 30.0 - wpos.z / 20.0, 0.0, 1.0);
	vec3 gap = hex(0x1B2350);
	vec3 body = hex(0x4A4E86);
	vec3 violet = hex(0x2E2F63);
	vec3 top = mix(hex(0xC98F86), hex(0xF2B48C), smoothstep(0.55, 1.0, sun));
	vec3 col = mix(mix(gap, violet, 0.45), body, smoothstep(0.22, 0.48, h));
	col = mix(col, violet, (1.0 - lit) * smoothstep(0.40, 0.70, h) * 0.7);
	col = mix(col, top, smoothstep(0.36, 0.64, h) * lit * smoothstep(0.05, 0.95, sun));
	col = mix(col, top, sun * sun * 0.42);
	col *= mix(0.70, 1.0, sun);
	ALBEDO = pow(clamp(col, 0.0, 1.0), vec3(2.2));
}
