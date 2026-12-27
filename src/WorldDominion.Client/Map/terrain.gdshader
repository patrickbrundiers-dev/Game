shader_type canvas_item;

// Paints land and sea with the terrain textures. The colour of the mesh is the colour of a country on land,
// and a tint with its strength as alpha at sea. See build/art/bake_terrain.py for the textures.
uniform sampler2D world_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D europe_map : filter_linear_mipmap, repeat_disable;
// How close the next border is, from BorderGlow.
uniform sampler2D glow : filter_linear, repeat_disable;
// Left, top, width and height in map coordinates.
uniform vec4 world_area;
uniform vec4 europe_area;
uniform bool is_land = true;

varying vec2 place;

void vertex() {
	place = VERTEX;
}

float hash(vec2 cell) {
	return fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
}

float grain(vec2 at) {
	vec2 cell = floor(at);
	vec2 part = fract(at);
	part = part * part * (3.0 - 2.0 * part);
	return mix(mix(hash(cell), hash(cell + vec2(1.0, 0.0)), part.x),
		mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0, 1.0)), part.x), part.y);
}

void fragment() {
	vec2 on_world = (place - world_area.xy) / world_area.zw;
	vec2 on_europe = (place - europe_area.xy) / europe_area.zw;
	vec3 ground = texture(world_map, on_world).rgb;
	vec2 inside = smoothstep(vec2(0.0), vec2(0.03), on_europe) * smoothstep(vec2(0.0), vec2(0.03), 1.0 - on_europe);
	ground = mix(ground, texture(europe_map, clamp(on_europe, 0.0, 1.0)).rgb, inside.x * inside.y);

	// Close to the ground the textures get blurry. Fine grain keeps the surface alive.
	float detail = 1.0 - smoothstep(0.004, 0.012, fwidth(place.x));
	if (detail > 0.0) {
		ground *= 1.0 + detail * ((grain(place * 90.0) - 0.5) * 0.13 + (grain(place * 230.0) - 0.5) * 0.10);
	}

	if (is_land) {
		float strength = 0.25 + 0.47 * texture(glow, on_world).r;
		float light = clamp(dot(ground, vec3(0.3, 0.5, 0.2)) / 0.44, 0.35, 1.45);
		ground = mix(ground, COLOR.rgb * light, strength);
	} else {
		ground = mix(ground, COLOR.rgb, COLOR.a);
	}

	COLOR = vec4(ground, 1.0);
}
