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
	vec2 p = wpos.xz * 0.115;
	float h = field(p);
	// Light from the low sun: compare with the cloud a step towards it.
	float lit = clamp((h - field(p + vec2(-0.16, 0.03))) * 3.2 + 0.3, 0.0, 1.0);
	float body = smoothstep(0.40, 0.82, h);
	float west = clamp(0.62 - wpos.x / 22.0, 0.0, 1.0);
	vec3 ink = vec3(0.030, 0.048, 0.105);
	vec3 dusk = vec3(0.090, 0.135, 0.270);
	vec3 shade = vec3(0.170, 0.205, 0.365);
	vec3 warm = mix(vec3(0.360, 0.330, 0.500), vec3(0.760, 0.475, 0.400), west);
	vec3 col = mix(ink, dusk, smoothstep(0.24, 0.52, h));
	col = mix(col, mix(shade, warm, lit), body * 0.92);
	// Deeper towards the far edge and the corners, so the table stays the bright thing.
	float far = smoothstep(4.0, 17.0, length((wpos.xz + vec2(1.5, -0.5)) * vec2(0.66, 1.0)));
	col = mix(col, ink, far * 0.82);
	// The far edge of the sea: a warm band of haze, brightest towards the sun, then deep sky.
	float z = wpos.z + wpos.x * wpos.x * 0.004;
	float ridge = fbm(vec2(wpos.x * 0.30 + TIME * 0.01 * drift, 3.0)) * 2.6;
	float band = smoothstep(-8.6, -11.6, z + ridge * 0.5);
	float sky = smoothstep(-11.0, -12.6, z + ridge);
	vec3 haze = mix(vec3(0.200, 0.215, 0.400), vec3(0.820, 0.450, 0.340), west * west);
	col = mix(col, haze, band * 0.85);
	col = mix(col, mix(haze * 0.55, ink * 1.25, smoothstep(-12.2, -15.0, z)), sky);
	ALBEDO = pow(col, vec3(2.2));
}
