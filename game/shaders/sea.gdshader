shader_type spatial;
render_mode cull_disabled, diffuse_toon, specular_toon;

// Bright, stylised sea. Waves are only for looks: the rules library knows nothing about them.
const int MAX_ISLANDS = 16;
const int MAX_GUSTS = 16;

uniform vec3 deep : source_color = vec3(0.05, 0.36, 0.47);
uniform vec3 shallow : source_color = vec3(0.22, 0.72, 0.68);
uniform vec3 foam : source_color = vec3(0.93, 0.98, 0.94);
uniform vec4 islands[MAX_ISLANDS]; // x, z, radius, shoal width
uniform float island_roughness[MAX_ISLANDS];
uniform int island_count = 0;
// A real coast instead: metres to the shore in red and to the shallows in green, one texel for each grid point.
uniform bool charted = false;
uniform sampler2D chart : filter_linear, repeat_disable;
uniform vec2 chart_origin;
uniform float chart_cell = 8.0;
uniform vec4 storm; // x, z, radius, power
uniform vec3 gusts[MAX_GUSTS]; // x, z, radius
uniform int gust_count = 0;
uniform vec2 wind_to = vec2(-1.0, 0.0);
uniform float wind_strength = 1.0;
uniform vec2 wind_offset;
uniform float wave_height = 1.0;
uniform float clock;

varying vec3 world;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

// Keep in step with Swell.HeightAt in C#.
float swell(vec2 p) {
	return (sin(p.x * 0.031 + clock * 0.9) * 0.6 + sin(p.y * 0.043 - clock * 1.1 + p.x * 0.017) * 0.4) * wave_height;
}

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += swell(world.xz);
}

// Keep in step with IslandData.ShoreAt in C#. The angle runs clockwise from north.
float from_shore(int i, vec2 p) {
	vec2 d = p - islands[i].xy;
	float a = atan(d.x, -d.y);
	float phase = islands[i].x * 0.013 + islands[i].y * 0.007;
	float bay = 0.5 * sin(2.0 * a + phase) + 0.3 * sin(3.0 * a - 2.0 * phase) + 0.2 * sin(5.0 * a + 3.0 * phase);
	return length(d) - islands[i].z * (1.0 + island_roughness[i] * bay);
}

void fragment() {
	vec2 p = world.xz;
	float shore = 100000.0;
	float shoal = 0.0;
	for (int i = 0; i < island_count; i++) {
		float d = from_shore(i, p);
		shore = min(shore, d);
		shoal = max(shoal, 1.0 - smoothstep(islands[i].w * 0.75, islands[i].w, d));
	}
	float reef = 0.0;
	if (charted) {
		vec2 size = vec2(textureSize(chart, 0));
		vec2 at = (p - chart_origin) / chart_cell;
		vec2 far = texture(chart, (clamp(at, vec2(0.0), size - 1.0) + 0.5) / size).rg;
		shore = far.r;
		// Wobble the edge, so shallows look like sand and not like a drawn line.
		float edge = far.g + (noise(p * 0.045) - 0.5) * 14.0;
		shoal = 1.0 - smoothstep(-7.0, 7.0, edge);
		// Seas break along the edge of every bank, so it shows from a distance and at night.
		reef = (1.0 - smoothstep(0.0, 5.0, abs(edge + 3.0))) * smoothstep(0.42, 0.62, noise(p * 0.08 + vec2(clock * 0.12, 0.0)));
	}

	float gust = 0.0;
	for (int i = 0; i < gust_count; i++)
		gust = max(gust, 1.0 - smoothstep(0.35, 1.0, length(p - gusts[i].xy) / max(gusts[i].z, 1.0)));

	float rough = storm.w * (1.0 - smoothstep(0.62, 1.0, length(p - storm.xy) / max(storm.z, 1.0)));

	// Streaks lie along the wind and slide with it.
	vec2 along = wind_to;
	vec2 across = vec2(-along.y, along.x);
	vec2 q = p - wind_offset;
	float streak = noise(vec2(dot(q, along) * 0.014, dot(q, across) * 0.3));
	streak = smoothstep(0.8 - 0.08 * wind_strength - 0.12 * gust - 0.22 * rough, 0.92 - 0.1 * rough, streak);
	float ripple = noise(q * 0.09) * 0.6 + noise(q * 0.23 + clock * 0.3) * 0.4;

	vec3 colour = mix(deep, shallow, shoal * 0.8);
	colour = mix(colour, colour * 0.66, gust * 0.75);
	colour += (floor(ripple * 4.0) / 4.0 - 0.4) * 0.05;
	colour = mix(colour, vec3(0.09, 0.19, 0.24), rough * 0.72);
	colour = mix(colour, foam, streak * (0.12 + 0.16 * gust + 0.3 * rough));
	colour = mix(colour, foam, reef * 0.55);
	float surf = 1.0 - smoothstep(2.0, 12.0 + 4.0 * sin(clock * 1.3 + p.x * 0.02), shore);
	colour = mix(colour, foam, surf * 0.85);

	float e = 1.5;
	float nx = noise((q + vec2(e, 0.0)) * 0.11) - noise((q - vec2(e, 0.0)) * 0.11);
	float nz = noise((q + vec2(0.0, e)) * 0.11) - noise((q - vec2(0.0, e)) * 0.11);
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(-nx * 0.45, 1.0, -nz * 0.45)), 0.0)).xyz);
	ALBEDO = colour;
	ROUGHNESS = 0.35;
	SPECULAR = 0.15;
}
