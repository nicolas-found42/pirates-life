shader_type canvas_item;

// Seamless pixel-space laid cotton rag paper with hand-cut deckle silhouette,
// tea/handling edge patina, Willem Blaeu alternating latitude-longitude atlas
// border rules, Dutch paper-mill watermark, bound-spine crease, and cast shadow.

uniform sampler2D paper_tex : repeat_enable, filter_linear_mipmap;
uniform sampler2D watermark_tex : filter_linear_mipmap;
uniform vec2 rect_size = vec2(600.0, 800.0);
// 0 = Ledger (full folio), 1 = Slip (compact HUD instrument card),
// 2 = Dispatch (sleek horizontal banner/notice strip), 3 = Slate (dark ink header)
uniform int variant = 0;
uniform float seed_offset = 0.0;

float rounded_box_sdf(vec2 p, vec2 b, float r) {
    vec2 q = abs(p) - b + vec2(r);
    return length(max(q, vec2(0.0))) + min(max(q.x, q.y), 0.0) - r;
}

// Organic hand-cut deckle edge displacement in pixels.
float deckle_wave(vec2 px, float seed) {
    float s = seed * 3.7;
    float w = 0.0;
    w += sin(px.x * 0.023 + s) * 0.58 + cos(px.y * 0.021 - s * 0.7) * 0.58;
    w += sin(px.x * 0.071 - px.y * 0.037 + s * 1.9) * 0.36;
    w += cos(px.x * 0.149 + px.y * 0.113 - s * 2.3) * 0.18;
    w += sin((px.x + px.y) * 0.29 + s * 4.1) * 0.08;
    return w;
}

void fragment() {
    vec2 px = UV * rect_size;
    vec2 center = rect_size * 0.5;

    float pad = (variant == 0) ? 12.0 : (variant == 2) ? 7.5 : 9.0;
    float radius = (variant == 0) ? 5.0 : (variant == 2) ? 4.0 : 4.5;
    float deckle_amp = (variant == 0) ? 1.35 : (variant == 2) ? 0.70 : 0.95;

    vec2 half_ext = max(center - vec2(pad), vec2(4.0));
    float wave = deckle_wave(px, seed_offset) * deckle_amp;
    float d = rounded_box_sdf(px - center, half_ext, radius) + wave;

    float mask = clamp(0.5 - d, 0.0, 1.0);
    float inside = max(-d, 0.0);

    // Seamless pixel-space laid cotton rag sampling (1:1 at 512px tile + subtle cross-scale macro tint)
    vec2 paper_uv = (px + vec2(seed_offset * 173.0, seed_offset * 97.0)) / 512.0;
    vec3 paper = texture(paper_tex, paper_uv).rgb;
    vec3 paper_macro = texture(paper_tex, paper_uv * 0.31 + vec2(0.41, 0.17)).rgb;
    paper = mix(paper, paper * (0.94 + paper_macro * 0.12), 0.55);

    // Authentic tea/salt-air edge burnishing + luminous archival centre
    float burn_width = (variant == 0) ? 56.0 : 28.0;
    float edge_warm = 1.0 - smoothstep(0.0, burn_width, inside);
    float edge_tight = 1.0 - smoothstep(0.0, 10.0, inside);
    vec3 rgb = paper * (1.0 - edge_warm * vec3(0.045, 0.088, 0.145));
    rgb *= (1.0 - edge_tight * 0.075);

    // Subtle sunlit top-left bevel & bottom-right edge shadow on the cut deckle lip
    float deckle_rim = exp(-pow((inside - 1.35) / 0.95, 2.0));
    float top_left_lit = smoothstep(0.3, -0.5, (px.x - center.x) / max(half_ext.x, 1.0) + (px.y - center.y) / max(half_ext.y, 1.0));
    rgb = min(rgb + deckle_rim * mix(vec3(0.04, 0.035, 0.02), vec3(0.11, 0.10, 0.07), top_left_lit), vec3(1.0));

    vec3 ink = vec3(0.133, 0.086, 0.055);
    vec3 sepia = vec3(0.369, 0.275, 0.192);
    vec3 vermilion = vec3(0.620, 0.180, 0.114);
    vec3 brass = vec3(0.686, 0.494, 0.165);
    vec3 gold_pale = vec3(0.875, 0.722, 0.392);

    if (variant == 0) {
        // Ledger folio: bound-book spine shadow & crease along left edge
        float spine = exp(-max(px.x - pad, 0.0) / 22.0) * 0.115;
        float crease = exp(-pow((px.x - (pad + 14.0)) / 1.5, 2.0)) * 0.065;
        rgb *= (1.0 - spine - crease);

        // Subtle Dutch rag-paper mill compass-and-rhumb watermark embedded in the stock
        float wm_size = min(rect_size.x, rect_size.y) * 0.62;
        vec2 wm_center = vec2(center.x + 12.0, center.y + rect_size.y * 0.06);
        vec2 wm_uv = (px - wm_center) / max(wm_size, 1.0) + vec2(0.5);
        if (wm_uv.x >= 0.0 && wm_uv.x <= 1.0 && wm_uv.y >= 0.0 && wm_uv.y <= 1.0) {
            float wm_a = texture(watermark_tex, wm_uv).a;
            rgb = mix(rgb, sepia * 0.85, wm_a * 0.058);
        }

        // Genuine 17th-century Blaeu alternating latitude-longitude cartographic scale border
        float box_d = rounded_box_sdf(px - center, half_ext, 2.0);
        float b_in = max(-box_d, 0.0);
        float r_outer = abs(b_in - 6.5);
        float r_mid = abs(b_in - 11.2);
        float r_inner = abs(b_in - 14.8);
        float line_o = (1.0 - smoothstep(0.35, 1.05, r_outer)) * 0.56;
        float line_m = (1.0 - smoothstep(0.30, 0.95, r_mid)) * 0.44;
        float line_i = (1.0 - smoothstep(0.25, 0.85, r_inner)) * 0.28;

        // Alternating sepia & antique-gold degree blocks inside the 6.5..11.2px scale channel
        float in_band = step(6.8, b_in) * step(b_in, 10.9);
        vec2 q = abs(px - center);
        float along = (q.x - half_ext.x > q.y - half_ext.y) ? px.y : px.x;
        float seg = floor(along / 24.0);
        float alt = mod(seg, 2.0);
        // Fine cross-ticks every 12px along the scale channel
        float tick = 1.0 - smoothstep(0.3, 1.0, abs(mod(along + 6.0, 12.0) - 6.0));
        rgb = mix(rgb, mix(gold_pale, sepia, alt), in_band * mix(0.20, 0.26, alt));
        rgb = mix(rgb, ink, in_band * tick * 0.24);
        rgb = mix(rgb, ink, line_o);
        rgb = mix(rgb, ink, line_m);
        rgb = mix(rgb, brass, line_i);
    } else if (variant == 1) {
        // Sea HUD instrument slip: double engraved ink & chased brass scale border
        float box_d = rounded_box_sdf(px - center, half_ext, 2.0);
        float b_in = max(-box_d, 0.0);
        float r_outer = abs(b_in - 4.2);
        float r_inner = abs(b_in - 7.8);
        float in_band = step(4.5, b_in) * step(b_in, 7.5);
        vec2 q = abs(px - center);
        float along = (q.x - half_ext.x > q.y - half_ext.y) ? px.y : px.x;
        float tick = 1.0 - smoothstep(0.3, 0.95, abs(mod(along, 16.0) - 8.0));
        rgb = mix(rgb, gold_pale, in_band * 0.24);
        rgb = mix(rgb, sepia, in_band * tick * 0.30);
        rgb = mix(rgb, ink, (1.0 - smoothstep(0.35, 1.05, r_outer)) * 0.56);
        rgb = mix(rgb, brass, (1.0 - smoothstep(0.30, 0.95, r_inner)) * 0.48);
    } else if (variant == 2) {
        // Admiralty dispatch scroll strip: double ink rim + vermilion & gold horizontal filigree rules
        float box_d = rounded_box_sdf(px - center, half_ext, 2.0);
        float b_in = max(-box_d, 0.0);
        rgb = mix(rgb, ink, (1.0 - smoothstep(0.35, 1.0, abs(b_in - 3.5))) * 0.50);
        rgb = mix(rgb, brass, (1.0 - smoothstep(0.30, 0.95, abs(b_in - 6.0))) * 0.34);

        float x_in = step(pad + 14.0, px.x) * step(px.x, rect_size.x - pad - 14.0);
        float top_bar = (1.0 - smoothstep(0.3, 1.15, abs((px.y - pad) - 7.5))) * x_in;
        float bot_bar = (1.0 - smoothstep(0.3, 1.15, abs((rect_size.y - pad - px.y) - 7.5))) * x_in;
        rgb = mix(rgb, vermilion, (top_bar + bot_bar) * 0.52);
    } else {
        // Variant 3: deep iron-gall walnut header plate with gilded double hairline
        rgb = mix(vec3(0.135, 0.095, 0.065), paper * 0.22, 0.45);
        rgb = mix(rgb, brass, (1.0 - smoothstep(0.3, 1.0, abs(inside - 3.5))) * 0.65);
        rgb = mix(rgb, gold_pale, (1.0 - smoothstep(0.25, 0.85, abs(inside - 6.0))) * 0.30);
    }

    // Deep multi-layer physical cast shadow + tight contact shadow
    vec2 sh_off = (variant == 0) ? vec2(2.0, 5.5) : vec2(1.4, 3.4);
    float d_sh = rounded_box_sdf(px - center - sh_off, half_ext, radius);
    float sh_blur = (variant == 0) ? 10.5 : 7.0;
    float sh_far = (1.0 - smoothstep(-1.0, sh_blur, d_sh)) * ((variant == 0) ? 0.44 : 0.48);
    float sh_near = (1.0 - smoothstep(-0.5, 2.6, d - 0.6)) * 0.36;
    float sh_a = clamp(sh_far + sh_near * (1.0 - sh_far), 0.0, 0.68);

    vec3 sh_col = vec3(0.10, 0.065, 0.036);
    float out_a = mask + sh_a * (1.0 - mask);
    vec3 out_rgb = (rgb * mask + sh_col * sh_a * (1.0 - mask)) / max(out_a, 1e-5);

    COLOR = vec4(out_rgb, out_a) * COLOR;
}
