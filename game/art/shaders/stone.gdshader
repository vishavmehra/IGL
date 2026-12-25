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

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 base = pow(COLOR.rgb, vec3(2.2));
	float flat_top = smoothstep(0.8, 0.95, wnrm.y) * paving;
	vec2 cell = wpos.xz / vec2(0.46, 0.34);
	cell.x += mod(floor(cell.y), 2.0) * 0.5;
	vec2 edge = abs(fract(cell) - 0.5);
	float seam = max(smoothstep(0.455, 0.49, edge.x), smoothstep(0.44, 0.49, edge.y));
	float tile = hash21(floor(cell));
	base *= 1.0 + flat_top * ((tile - 0.5) * 0.34 - seam * 0.42);
	float grime = fbm(wpos.xz * 1.7 + wpos.y * 2.3);
	float speck = vnoise(wpos.xz * 22.0 + wpos.y * 17.0);
	base *= 1.0 + mottle * (grime * 0.5 - 0.28 + (speck - 0.5) * 0.14);
	// Strata on the cliff faces.
	float strata = vnoise(vec2(wpos.y * 9.0, (wpos.x + wpos.z) * 0.8));
	base *= mix(1.0, 0.62 + strata * 0.7, (1.0 - step(0.5, abs(wnrm.y))) * step(wpos.y, -0.16));
	float depth = smoothstep(-0.3, -2.4, wpos.y);
	ALBEDO = base * (1.0 - depth);
	ROUGHNESS = roughness;
	METALLIC = metal;
	SPECULAR = 0.3;
	float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = vec3(1.0, 0.55, 0.28) * fres * rim * (1.0 - depth) + vec3(0.040, 0.066, 0.150) * depth + base * glow;
}
