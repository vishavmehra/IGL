// Over the 3D, under the interface: a vignette, and the darkening behind text screens.
shader_type canvas_item;

uniform float shade = 0.0;

void fragment() {
	vec2 q = (UV - vec2(0.5, 0.46)) * vec2(1.0, 1.12);
	float edge = smoothstep(0.30, 0.78, length(q));
	COLOR = vec4(0.028, 0.045, 0.102, clamp(edge * 0.72 * smoothstep(0.02, 0.22, UV.y) + edge * 0.18 + shade, 0.0, 0.93));
}
