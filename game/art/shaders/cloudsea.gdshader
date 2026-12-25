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
	vec2 p = wpos.xz * 0.11;
	float h = field(p);
	// Light from the low sun: compare with the cloud a step towards it.
	float lit = clamp((h - field(p + vec2(-0.17, 0.03))) * 3.4 + 0.38, 0.0, 1.0);
	float body = smoothstep(0.24, 0.80, h);
	float west = clamp(0.60 - wpos.x / 20.0, 0.0, 1.0);
	// No black holes: the troughs are dusk blue, the sea never breaks.
	vec3 trough = mix(vec3(0.095, 0.135, 0.285), vec3(0.175, 0.155, 0.310), west);
	vec3 shade = mix(vec3(0.225, 0.230, 0.435), vec3(0.390, 0.285, 0.465), west);
	vec3 warm = mix(vec3(0.430, 0.400, 0.610), vec3(0.960, 0.610, 0.450), west);
	vec3 col = mix(trough, mix(shade, warm, lit), body);
	// A little quieter right under the table, so its edges stay crisp.
	col *= mix(0.78, 1.0, smoothstep(3.0, 10.0, length(wpos.xz * vec2(0.75, 1.2))));
	// Far out: haze warming to the horizon, banks of cloud against it, then deep sky.
	float z = wpos.z + wpos.x * wpos.x * 0.004;
	vec3 glow = mix(vec3(0.350, 0.310, 0.540), vec3(1.000, 0.600, 0.380), west * west);
	col = mix(col, glow, smoothstep(-6.0, -11.0, z) * 0.82);
	float bank = fbm(vec2(wpos.x * 0.42 + TIME * 0.012 * drift, 5.0));
	float top = -10.6 - bank * 2.6;
	float cloudbank = smoothstep(top - 0.25, top + 0.25, z) * smoothstep(-9.0, -10.4, z);
	col = mix(col, mix(shade, glow, 0.25) * (0.85 + bank * 0.35), cloudbank);
	float sky = smoothstep(top + 0.2, top - 0.5, z);
	vec3 above = mix(glow * 0.92, vec3(0.085, 0.130, 0.300), smoothstep(-11.0, -16.5, z));
	col = mix(col, above, sky);
	// The sun sits just out of sight to the upper left.
	float sun = exp(-length((wpos.xz - vec2(-15.0, -12.0)) * vec2(0.16, 0.30)));
	col += vec3(0.85, 0.46, 0.22) * sun;
	ALBEDO = pow(clamp(col, 0.0, 1.0), vec3(2.2));
}
