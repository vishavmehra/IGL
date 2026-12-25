// A line painted along the ground. UV.x is the distance along it, UV.y runs across.
shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, shadows_disabled;

uniform vec3 colour : source_color = vec3(0.23, 0.64, 1.0);
uniform float alpha = 1.0;
uniform float from_d = 0.0;
uniform float to_d = 10000.0;
uniform float dash = 0.0;
uniform float march = 0.0;
uniform float tip = 0.0;

void fragment() {
	float d = UV.x;
	float a = alpha * step(from_d, d) * step(d, to_d);
	float v = abs(UV.y * 2.0 - 1.0);
	a *= 1.0 - smoothstep(0.55, 1.0, v);
	if (dash > 0.0) {
		// Chevrons pointing the way.
		a *= step(fract((d + v * 0.09) / dash - TIME * march), 0.45);
	}
	float head = tip > 0.0 ? smoothstep(to_d - tip, to_d, d) : 0.0;
	ALBEDO = mix(colour, vec3(1.0), head * 0.75) * 1.25;
	ALPHA = clamp(a, 0.0, 1.0);
}
