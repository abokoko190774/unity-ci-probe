shader_type sky;

uniform vec3 top_color : source_color = vec3(0.11, 0.28, 0.58);
uniform vec3 horizon_color : source_color = vec3(0.66, 0.72, 0.80);
uniform vec3 sun_tint : source_color = vec3(1.0, 0.86, 0.66);
uniform vec3 cloud_lit : source_color = vec3(1.0, 0.98, 0.95);
uniform vec3 cloud_mid : source_color = vec3(0.78, 0.80, 0.84);
uniform vec3 cloud_dark : source_color = vec3(0.46, 0.50, 0.58);
uniform float coverage : hint_range(0.0, 1.0) = 0.44;
uniform float sharpness : hint_range(0.01, 0.6) = 0.20;
uniform vec3 sun_dir = vec3(-0.42, 0.88, 0.0);

float hash21(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float fbm(vec2 p, int oct) {
    float v = 0.0;
    float a = 0.5;
    for (int i = 0; i < 6; i++) {
        if (i >= oct) { break; }
        v += a * vnoise(p);
        p = p * 2.07 + vec2(1.7, 9.2);
        a *= 0.5;
    }
    return v;
}

void sky() {
    vec3 d = normalize(EYEDIR);
    float h = clamp(d.y, 0.0, 1.0);
    vec3 col = mix(horizon_color, top_color, pow(h, 0.62));

    // sun disc and glow, matching the directional light
    float sd = max(dot(d, normalize(sun_dir)), 0.0);
    col += sun_tint * (pow(sd, 220.0) * 0.9 + pow(sd, 8.0) * 0.16);

    if (d.y > 0.005) {
        // project onto a high cloud deck, capped so the horizon does not turn to mush
        vec2 uv = d.xz / max(d.y, 0.30) * 0.42;
        float base = fbm(uv * 0.9, 5);
        float detail = fbm(uv * 2.6 + vec2(3.1, 7.7), 3);
        float n = base * 0.78 + detail * 0.22;
        float c = smoothstep(coverage, coverage + sharpness, n);

        // light the cloud from the sun side: sample slightly toward the sun
        vec2 uv2 = uv + normalize(sun_dir.xz + vec2(0.001)) * 0.16;
        float n2 = fbm(uv2 * 0.9, 5) * 0.78 + fbm(uv2 * 2.6 + vec2(3.1, 7.7), 3) * 0.22;
        float lit = clamp((n - n2) * 6.0 + 0.55, 0.0, 1.0);
        vec3 cloud = mix(cloud_dark, cloud_mid, smoothstep(0.0, 0.6, lit));
        cloud = mix(cloud, cloud_lit, smoothstep(0.55, 1.0, lit) * (0.35 + 0.65 * pow(sd, 2.0)));

        float horizon_fade = smoothstep(0.0, 0.22, d.y);
        col = mix(col, cloud, c * horizon_fade * 0.95);
    }
    COLOR = col;
}
