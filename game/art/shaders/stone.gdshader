// Everything built on the table: vertex colour, worn paving on flat tops, mottle, warm rim,
// and a fade into the dusk below the islands.
shader_type spatial;
render_mode cull_back;
#include "noise.gdshaderinc"

uniform float paving = 1.0;
uniform float rim = 0.22;
uniform float roughness = 0.88;
uniform float metal = 0.0;
uniform float glow = 0.0;
uniform float mottle = 1.0;
// Table only: the zones in play stay lit while the rest falls back, and lamps pool on the deck.
uniform vec3 focus_a = vec3(0.0);
uniform vec3 focus_b = vec3(0.0);
uniform float focus = 0.0;
uniform vec3 lamps[32];
uniform int lamp_count = 0;

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 base = pow(COLOR.rgb, vec3(2.2));
	float flat_top = smoothstep(0.8, 0.95, wnrm.y) * paving;
	// Big flagstones, some split into setts, each catching the sun on its near-west edge.
	vec2 cell = wpos.xz / vec2(0.62, 0.46);
	cell.x += hash21(vec2(floor(cell.y), 3.0));
	if (hash21(floor(cell)) > 0.66) {
		cell *= 2.0;
	}
	cell += (vec2(vnoise(wpos.xz * 3.1), vnoise(wpos.xz * 3.1 + 9.0)) - 0.5) * 0.07;
	vec2 edge = fract(cell) - 0.5;
	float seam = max(smoothstep(0.445, 0.49, abs(edge.x)), smoothstep(0.43, 0.49, abs(edge.y)));
	float lip = smoothstep(0.34, 0.44, -edge.x) * (1.0 - seam);
	float tile = hash21(floor(cell));
	vec3 hue = mix(vec3(0.90, 0.95, 1.08), vec3(1.10, 1.01, 0.90), hash21(floor(cell) + 7.0));
	base *= mix(vec3(1.0), hue * (0.82 + tile * 0.36) * (1.0 - seam * 0.55 + lip * 0.22), flat_top);
	float grime = fbm(wpos.xz * 1.3 + wpos.y * 2.3);
	float speck = vnoise(wpos.xz * 26.0 + wpos.y * 19.0);
	float crack = 1.0 - smoothstep(0.0, 0.018, abs(fbm(wpos.xz * 2.1 + 31.0) - 0.5));
	base *= 1.0 + mottle * (grime * 0.75 - 0.40 + (speck - 0.5) * 0.2 - crack * flat_top * 0.3);
	float moss = smoothstep(0.56, 0.72, fbm(wpos.xz * 0.9 + 77.0)) * mottle * flat_top;
	base = mix(base, base * vec3(0.55, 0.92, 0.62), moss * (0.35 + seam * 0.65));
	// Strata on the cliff faces.
	float strata = vnoise(vec2(wpos.y * 9.0, (wpos.x + wpos.z) * 0.8));
	base *= mix(1.0, 0.62 + strata * 0.7, (1.0 - step(0.5, abs(wnrm.y))) * step(wpos.y, -0.16));
	float depth = smoothstep(-0.8, -3.1, wpos.y);
	float away = smoothstep(1.3, 2.9, min(distance(wpos.xz, focus_a.xz), distance(wpos.xz, focus_b.xz)));
	float lit = 1.0 - focus * away * 0.375;
	vec3 pool = vec3(0.0);
	for (int i = 0; i < lamp_count; i++) {
		vec3 d = wpos - (lamps[i] - vec3(0.0, 0.3, 0.0));
		pool += vec3(1.0, 0.46, 0.12) * exp(-dot(d, d) * 3.6);
	}
	// The west end stands in the last sun, the east has already cooled.
	base *= mix(vec3(1.0), mix(vec3(1.20, 1.06, 0.90), vec3(0.74, 0.82, 1.04), smoothstep(-6.0, 7.0, wpos.x + wpos.z * 0.5)), mottle);
	// Sun-struck faces turned west catch a hard warm edge.
	vec3 edge_light = vec3(1.0, 0.56, 0.26) * smoothstep(0.55, 0.95, -wnrm.x) * (1.0 - depth) * 0.22 * mottle;
	// A thin bright line on the bevels that face the sun: left and far edges.
	float bevel = (1.0 - smoothstep(0.12, 0.24, abs(wnrm.y - 0.7))) * smoothstep(0.25, 0.6, dot(wnrm.xz, vec2(-0.82, -0.57))) * (1.0 - depth);
	ALBEDO = base * (1.0 - depth) * lit;
	ROUGHNESS = roughness;
	METALLIC = metal;
	SPECULAR = 0.3;
	float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = vec3(1.0, 0.55, 0.28) * fres * rim * (1.0 - depth) * lit + vec3(0.052, 0.050, 0.120) * depth + base * glow + vec3(1.0, 0.62, 0.32) * bevel * 0.4 * lit + (pool * 3.2 * base + edge_light * base * 3.0) * (1.0 - min(glow, 1.0)) * lit;
}
