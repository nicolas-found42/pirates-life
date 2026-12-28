shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

// Bright, stylised sea. Waves are only for looks: the rules library knows nothing about them.
const int MAX_ISLANDS = 16;
const int MAX_GUSTS = 16;

uniform vec3 deep : source_color = vec3(0.035, 0.315, 0.46);
uniform vec3 shallow : source_color = vec3(0.11, 0.68, 0.64);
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
uniform sampler2D ripples : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D seabed : repeat_enable, filter_linear_mipmap;
uniform sampler2D froth : repeat_enable, filter_linear_mipmap;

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
	vec2 stream = vec2(dot(q, along), dot(q, across));
	float bend = 1.8 * noise(q * 0.023) + 0.35 * noise(q * 0.17);
	float streak = noise(vec2(stream.x * 0.035, (stream.y + bend) * 0.49));
	streak = smoothstep(0.8 - 0.08 * wind_strength - 0.12 * gust - 0.22 * rough, 0.92 - 0.1 * rough, streak);
	// Two trains of short waves. The long swell alone lifts the ship.
	vec2 run = vec2(dot(p, across), dot(p, along));
	vec3 waves = texture(ripples, (run - vec2(0.0, 3.4 * clock)) / 157.0).rgb;
	vec3 chop = texture(ripples, (run.yx + vec2(-2.4, 0.86) * clock) / 61.0).rgb;
	vec2 slope = (waves.rg - 0.5) * 0.42 + (chop.gr - 0.5) * 0.25;
	vec2 bent = (slope.x * across + slope.y * along) * (0.78 + 0.3 * gust + 0.94 * rough);
	vec3 lace = texture(froth, (p - wind_offset * 0.08 + bent * 4.0) / 42.0).rgb;
	float swell_light = 0.56 * waves.b + 0.44 * chop.b;
	vec3 colour = deep * (0.75 + 0.47 * swell_light + 0.23 * noise(p * 0.012));
	colour = mix(colour, vec3(0.017, 0.057, 0.094), rough * 0.88);
	// Refract a painted bottom. Its weed stays anchored even as the foam drifts.
	vec3 bed = texture(seabed, (p + bent * 3.8) / 74.0).rgb;
	float shoal_light = 0.8 + 0.34 * bed.r;
	vec3 lagoon = mix(shallow, vec3(0.42, 0.76, 0.58), 1.0 - smoothstep(0.0, 33.0, shore));
	lagoon = mix(lagoon * shoal_light, vec3(0.06, 0.22, 0.16), bed.b * 0.68);
	lagoon = mix(lagoon, vec3(0.21, 0.29, 0.18), bed.g * 0.72);
	colour = mix(colour, lagoon * (1.0 - 0.45 * rough), shoal * 0.83);
	colour *= 1.0 - 0.39 * gust;
	streak *= 0.14 + 0.86 * smoothstep(0.28, 0.67, lace.b + 0.2 * (waves.b - 0.5));
	float cap = smoothstep(0.69 - rough * 0.13, 0.95 - rough * 0.15, swell_light);
	colour = mix(colour, foam, min(0.84, streak * (0.071 + 0.12 * gust + 0.14 * rough) + cap * (0.23 + rough) * lace.r));
	float wash = shore + 2.2 * sin(clock * 1.55 + p.x * 0.045 + p.y * 0.05) + 5.0 * (lace.b - 0.5);
	float edge = 1.0 - smoothstep(0.0, 3.7, abs(wash - 3.5));
	float breaker = 1.0 - smoothstep(0.0, 2.5, abs(wash - 11.0 + sin(clock * 1.7) * 2.0));
	float frothiness = clamp(0.13 + lace.r * 0.82 + lace.g * 0.42, 0.0, 1.0);
	float white = max(reef * (0.32 + frothiness * 0.66), edge * 0.6 + breaker * frothiness * 0.51);
	white = max(white, (1.0 - smoothstep(0.0, 10.0, wash)) * frothiness);
	colour = mix(colour, foam, white);
	NORMAL = normalize(mat3(VIEW_MATRIX) * vec3(-bent.x, 1.0, -bent.y));
	ALBEDO = colour;
	ROUGHNESS = 0.21 + 0.22 * rough + 0.44 * white;
	SPECULAR = 0.38;
	EMISSION = vec3(0.006, 0.041, 0.037) * shoal + foam * white * 0.094;
}
