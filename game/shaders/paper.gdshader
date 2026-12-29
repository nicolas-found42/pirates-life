shader_type canvas_item;

// Seamless pixel-space laid rag paper surface with organic hand-cut deckle,
// subtle edge patina, engraved double hairline folio rules, optional bound-book
// spine shadow, and soft cast drop shadow. Zero 9-patch tile seams at any size.

uniform sampler2D paper_tex : repeat_enable, filter_linear_mipmap;
uniform vec2 rect_size = vec2(600.0, 800.0);
// 0 = Ledger (full folio), 1 = Slip (compact HUD instrument card),
// 2 = Dispatch (sleek horizontal banner/notice strip), 3 = Slate (dark ink header)
uniform int variant = 0;
uniform float seed_offset = 0.0;

float rounded_box_sdf(vec2 p, vec2 b, float r) {
    vec2 q = abs(p) - b + vec2(r);
    return length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - r;
}

// Smooth organic hand-cut deckle displacement along the edge in pixels.
float deckle_wave(vec2 px, float seed) {
    float s = seed * 3.7;
    float w = 0.0;
    w += sin(px.x * 0.023 + s) * 0.55 + cos(px.y * 0.021 - s * 0.7) * 0.55;
    w += sin(px.x * 0.071 - px.y * 0.037 + s * 1.9) * 0.32;
    w += cos(px.x * 0.149 + px.y * 0.113 - s * 2.3) * 0.16;
    return w;
}

void fragment() {
    vec2 px = UV * rect_size;
    vec2 center = rect_size * 0.5;

    float pad = (variant == 0) ? 11.0 : (variant == 2) ? 7.0 : 8.5;
    float radius = (variant == 0) ? 6.0 : (variant == 2) ? 4.0 : 5.0;
    float deckle_amp = (variant == 0) ? 1.15 : (variant == 2) ? 0.65 : 0.85;

    vec2 half_ext = max(center - vec2(pad), vec2(4.0));
    float wave = deckle_wave(px, seed_offset) * deckle_amp;
    float d = rounded_box_sdf(px - center, half_ext, radius) + wave;

    // Anti-aliased cut paper edge
    float mask = clamp(0.5 - d, 0.0, 1.0);
    float inside = max(-d, 0.0);

    // Seamless pixel-space laid cotton rag sampling (1:1 at 512 px tile)
    vec2 paper_uv = (px + vec2(seed_offset * 173.0, seed_offset * 97.0)) / 512.0;
    vec3 paper = texture(paper_tex, paper_uv).rgb;

    // Gentle edge warmth (tea/handling patina near cut rim only, keeping middle luminous & archival)
    float burn_width = (variant == 0) ? 38.0 : 20.0;
    float edge_warm = 1.0 - smoothstep(0.0, burn_width, inside);
    float edge_tight = 1.0 - smoothstep(0.0, 7.0, inside);
    vec3 rgb = paper * (1.0 - edge_warm * vec3(0.030, 0.058, 0.095));
    rgb *= (1.0 - edge_tight * 0.055);

    // Subtle pale torn cotton-fibre deckle rim catchlight
    float deckle_rim = exp(-pow((inside - 1.25) / 0.95, 2.0));
    rgb = min(rgb + deckle_rim * vec3(0.075, 0.068, 0.045), vec3(1.0));

    vec3 ink = vec3(0.137, 0.102, 0.071);
    vec3 sepia = vec3(0.361, 0.278, 0.200);
    vec3 vermilion = vec3(0.620, 0.180, 0.118);
    vec3 brass = vec3(0.702, 0.522, 0.204);

    if (variant == 0) {
        // Ledger folio: subtle bound-spine crease along left edge + fine double engraved folio border
        float spine = exp(-max(px.x - pad, 0.0) / 18.0) * 0.075;
        float crease = exp(-pow((px.x - (pad + 13.0)) / 1.4, 2.0)) * 0.045;
        rgb *= (1.0 - spine - crease);

        // Outer & inner fine engraved folio rules (inset 7px & 11px from paper cut)
        float r_outer = abs(inside - 7.0);
        float r_inner = abs(inside - 11.0);
        float line_o = (1.0 - smoothstep(0.35, 1.05, r_outer)) * 0.34;
        float line_i = (1.0 - smoothstep(0.25, 0.85, r_inner)) * 0.16;
        rgb = mix(rgb, ink, line_o);
        rgb = mix(rgb, sepia, line_i);
    } else if (variant == 1) {
        // Sea HUD instrument slip: crisp fine ink border + subtle warm brass inner hairline
        float r_outer = abs(inside - 4.5);
        float r_inner = abs(inside - 7.5);
        float line_o = (1.0 - smoothstep(0.35, 1.05, r_outer)) * 0.42;
        float line_i = (1.0 - smoothstep(0.25, 0.85, r_inner)) * 0.24;
        rgb = mix(rgb, ink, line_o);
        rgb = mix(rgb, brass, line_i);

        // Subtle engraved corner pips (tiny brass dots at the four inner frame corners)
        vec2 c_dist = abs(px - center) - (half_ext - vec2(7.5));
        float pip = 1.0 - smoothstep(1.4, 2.4, length(c_dist));
        rgb = mix(rgb, vermilion, pip * 0.55);
    } else if (variant == 2) {
        // Sleek horizontal dispatch strip: vermilion top/bottom accent hairlines + crisp ink edge
        float r_outer = abs(inside - 3.5);
        float line_o = (1.0 - smoothstep(0.35, 1.0, r_outer)) * 0.36;
        rgb = mix(rgb, ink, line_o);

        float top_bar = (1.0 - smoothstep(0.3, 1.1, abs((px.y - pad) - 6.5))) * step(pad + 10.0, px.x) * step(px.x, rect_size.x - pad - 10.0);
        float bot_bar = (1.0 - smoothstep(0.3, 1.1, abs((rect_size.y - pad - px.y) - 6.5))) * step(pad + 10.0, px.x) * step(px.x, rect_size.x - pad - 10.0);
        rgb = mix(rgb, vermilion, (top_bar + bot_bar) * 0.45);
    } else {
        // Variant 3: deep iron-gall walnut header band with gilded hairline foot
        rgb = mix(vec3(0.145, 0.106, 0.075), paper * 0.22, 0.45);
        float gold_rule = (1.0 - smoothstep(0.3, 1.0, abs(inside - 3.5))) * 0.55;
        rgb = mix(rgb, brass, gold_rule);
    }

    // Soft cast shadow + tight contact shadow (offset gently down-right)
    vec2 sh_off = (variant == 0) ? vec2(1.5, 4.5) : vec2(1.0, 2.8);
    float d_sh = rounded_box_sdf(px - center - sh_off, half_ext, radius);
    float sh_blur = (variant == 0) ? 9.0 : 6.0;
    float sh_far = (1.0 - smoothstep(-1.0, sh_blur, d_sh)) * ((variant == 0) ? 0.38 : 0.42);
    float sh_near = (1.0 - smoothstep(-0.5, 2.4, d - 0.6)) * 0.30;
    float sh_a = clamp(sh_far + sh_near * (1.0 - sh_far), 0.0, 0.62);

    vec3 sh_col = vec3(0.11, 0.075, 0.045);
    float out_a = mask + sh_a * (1.0 - mask);
    vec3 out_rgb = (rgb * mask + sh_col * sh_a * (1.0 - mask)) / max(out_a, 1e-5);

    COLOR = vec4(out_rgb, out_a) * COLOR;
}
