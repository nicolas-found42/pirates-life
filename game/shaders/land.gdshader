shader_type spatial;
uniform sampler2D sand : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D grass : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D scrub : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D forest : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D earth : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D rock : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D mottling : repeat_enable, filter_linear_mipmap;
uniform sampler2D stone_normal : repeat_enable, filter_linear_mipmap;

varying vec3 place;
varying vec3 slope;

void vertex() {
	place = VERTEX;
	slope = NORMAL;
}

void fragment() {
	vec2 p = place.xz;
	float height = place.y;
	vec3 patch = texture(mottling, p / 65.0).rgb;
	float grain = texture(mottling, p / 16.0).b - 0.5;
	float edge = height + (patch.b - 0.5) * 1.2 + grain * 0.46;
	float wet = 1.0 - smoothstep(0.25, 1.15, edge);
	vec3 beach = texture(sand, p / 12.0).rgb * mix(vec3(1.0), vec3(0.58, 0.53, 0.47), wet);
	float grove = smoothstep(0.35, 0.77, UV.x + grain * 0.23);
	vec3 hill = mix(texture(grass, p / 13.0).rgb, texture(scrub, p / 21.0).rgb, (1.0 - grove) * smoothstep(0.21, 0.72, patch.b));
	hill = mix(hill, texture(forest, p / 14.0).rgb, grove * 0.87);
	// UV2 is the distance along the quay and up the hill from the nearest market.
	vec2 lanes = abs(mod(UV2 + vec2(0.0, 0.5) + grain * 1.4, vec2(36.0, 19.0)) - vec2(18.0, 9.5));
	float street = 1.0 - smoothstep(1.2, 3.7, min(lanes.x, lanes.y));
	float square = 1.0 - smoothstep(11.0, 17.0, length(UV2 - vec2(0.0, 9.0)));
	float town = (1.0 - smoothstep(74.0, 106.0, length(UV2))) * smoothstep(1.0, 2.3, edge);
	vec3 road = texture(earth, p / 9.0).rgb;
	hill = mix(hill, road, town * (0.28 + 0.72 * max(street, square)));
	vec3 colour = mix(beach, hill, smoothstep(1.48, 2.47, edge));
	// Project across the face of cliffs to keep the strata level.
	vec3 n = normalize(slope);
	vec2 face = vec2(mix(p.x, p.y, smoothstep(0.25, 0.75, abs(n.x))), -height);
	vec3 stone = mix(texture(rock, vec2(p.x, -height) / 23.0).rgb,
					 texture(rock, vec2(p.y, -height) / 23.0).rgb, smoothstep(0.25, 0.75, abs(n.x)));
	stone *= 0.76 + 0.34 * texture(mottling, p / 105.0).b;
	stone = mix(stone, hill * 1.56, 0.54 * smoothstep(0.46, 0.77, n.y) * smoothstep(0.39, 0.75, patch.b));
	float cliff = smoothstep(0.19, 0.41, 1.0 - n.y + 0.18 * grain + smoothstep(85.0, 155.0, height) * 0.38);
	ALBEDO = mix(colour, stone * vec3(0.53, 0.5, 0.46), cliff) * (0.86 + patch.b * 0.19);
	ROUGHNESS = 0.91 - wet * 0.48;
	vec2 chips = texture(stone_normal, face / 23.0).rg - 0.5;
	NORMAL = normalize(mat3(VIEW_MATRIX) * (n + vec3(chips.x, chips.y, chips.x) * cliff * 0.31));
}
