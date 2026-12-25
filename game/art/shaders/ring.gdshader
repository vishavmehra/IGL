// A flat ring on the ground: full, dashed, or drained clockwise by "sweep".
shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, shadows_disabled;

uniform vec3 colour : source_color = vec3(1.0);
uniform float alpha = 1.0;
uniform float width = 0.12;
uniform float dashes = 0.0;
uniform float fill = 0.0;

void fragment() {
	vec2 q = UV * 2.0 - 1.0;
	float r = length(q);
	float edge = fwidth(r) * 1.5;
	float ring = smoothstep(1.0 - width - edge, 1.0 - width, r) * (1.0 - smoothstep(1.0 - edge, 1.0, r));
	if (dashes > 0.0) {
		ring *= step(fract(atan(q.y, q.x) / TAU * dashes), 0.6);
	}
	ALBEDO = colour * 1.3;
	ALPHA = clamp((ring + fill * (1.0 - step(1.0, r)) * r * r) * alpha, 0.0, 1.0);
}
