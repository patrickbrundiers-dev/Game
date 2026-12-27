shader_type canvas_item;

uniform vec4 line_color : source_color = vec4(0.0, 0.0, 0.0, 1.0);
// Half the line width in map units. Updated whenever the zoom changes.
uniform float half_width = 0.01;

void vertex() {
	VERTEX += UV * half_width;
}

void fragment() {
	COLOR = line_color;
}
