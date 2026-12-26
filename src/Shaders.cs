namespace SkyboxGenerator;

/// <summary>
/// GLSL sources. Every layer is computed from the 3D view direction only, never from face coordinates.
/// </summary>
internal static class Shaders
{
    public static string Header(bool es) => (es ? "#version 300 es\n" : "#version 330 core\n") + @"
precision highp float;
precision highp int;
uniform vec3 uF;     // forward
uniform vec3 uR;     // right (unit)
uniform vec3 uU;     // up (unit)
uniform vec2 uTan;   // tan(half fov) horizontal, vertical
uniform float uPix;  // angular size of one pixel at the view centre (radians)
";

    public const string FullscreenVertex = @"
out vec2 vNdc;
void main() {
    vec2 p = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2)) * 2.0 - 1.0;
    vNdc = p;
    gl_Position = vec4(p, 0.0, 1.0);
}
";

    const string Noise = @"
uvec3 pcg3(uvec3 v) {
    v = v * 1664525u + 1013904223u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    v ^= v >> 16u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    return v;
}
vec3 hash3(vec3 cell) { return vec3(pcg3(uvec3(ivec3(cell)))) * (1.0 / 4294967296.0); }

float gcorner(vec3 i, vec3 f, vec3 o) { return dot(hash3(i + o) * 2.0 - 1.0, f - o); }

// Gradient noise, roughly -0.6 .. 0.6
float gnoise(vec3 p) {
    vec3 i = floor(p); vec3 f = p - i;
    vec3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float a = gcorner(i, f, vec3(0.0, 0.0, 0.0)), b = gcorner(i, f, vec3(1.0, 0.0, 0.0));
    float c = gcorner(i, f, vec3(0.0, 1.0, 0.0)), d = gcorner(i, f, vec3(1.0, 1.0, 0.0));
    float e = gcorner(i, f, vec3(0.0, 0.0, 1.0)), g = gcorner(i, f, vec3(1.0, 0.0, 1.0));
    float h = gcorner(i, f, vec3(0.0, 1.0, 1.0)), k = gcorner(i, f, vec3(1.0, 1.0, 1.0));
    return mix(mix(mix(a, b, u.x), mix(c, d, u.x), u.y), mix(mix(e, g, u.x), mix(h, k, u.x), u.y), u.z);
}

// Value noise with three independent outputs, 0 .. 1 (used to bend the sample point)
vec3 vnoise3(vec3 p) {
    vec3 i = floor(p); vec3 f = p - i;
    vec3 u = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash3(i), hash3(i + vec3(1.0, 0.0, 0.0)), u.x),
                   mix(hash3(i + vec3(0.0, 1.0, 0.0)), hash3(i + vec3(1.0, 1.0, 0.0)), u.x), u.y),
               mix(mix(hash3(i + vec3(0.0, 0.0, 1.0)), hash3(i + vec3(1.0, 0.0, 1.0)), u.x),
                   mix(hash3(i + vec3(0.0, 1.0, 1.0)), hash3(i + vec3(1.0, 1.0, 1.0)), u.x), u.y), u.z);
}

// Warp field, centred: about -0.5 .. 0.5 per axis
vec3 wfbm(vec3 p) {
    vec3 s = vec3(0.0); float a = 0.5;
    for (int k = 0; k < 3; k++) { s += a * vnoise3(p); p = p * 2.03 + vec3(17.1, 3.7, 9.2); a *= 0.5; }
    return s / 0.875 - 0.5;
}

// Layered noise, 0 .. 1
float fbm(vec3 p, int octaves) {
    float s = 0.0, a = 0.5, n = 0.0;
    for (int k = 0; k < 8; k++) {
        if (k >= octaves) break;
        s += a * gnoise(p); n += a;
        p = p * 2.02 + vec3(31.4, -12.7, 5.3); a *= 0.5;
    }
    return clamp(0.5 + 1.1 * s / n, 0.0, 1.0);
}

// Distance to the nearest scattered point (cell pattern), about 0 .. 1
float voro(vec3 p) {
    vec3 ic = floor(p);
    float best = 10.0;
    for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) {
        vec3 cell = ic + vec3(float(x), float(y), float(z));
        best = min(best, length(p - (cell + hash3(cell))));
    }
    return best;
}

vec3 hue(float h) { return clamp(abs(fract(h + vec3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0, 0.0, 1.0); }
";

    // ---------------------------------------------------------------- background + nebulae
    public const string SkyFragment = Noise + @"
in vec2 vNdc;
out vec4 oCol;
uniform vec4 uBgTop;      // rgb, w = sharpness
uniform vec4 uBgBottom;   // rgb, w = enabled
uniform vec4 uBgMid;      // rgb, w = use middle colour
uniform vec4 uBgHorizon;  // rgb, w = horizon glow
uniform int uNebCount;
uniform vec4 uNebA[3];    // scale, fluidity, density, softness
uniform vec4 uNebB[3];    // octaves, strength, band width (rad), style
uniform vec4 uNebOff[3];  // noise offset xyz (from the seed), w = contrast
uniform vec4 uNebC1[3];
uniform vec4 uNebC2[3];
uniform vec4 uNebC3[3];   // rgb, w = use third colour
uniform vec4 uNebBand[3]; // band axis xyz, w = band on

vec4 nebula(int i, vec3 d) {
    vec4 A = uNebA[i]; vec4 B = uNebB[i];
    vec3 p = d * A.x + uNebOff[i].xyz;
    // Domain warping: the sample point is bent by a second noise. Fluidity = how far.
    float fl = A.y * 3.0;
    vec3 q = wfbm(p * 0.7 + vec3(11.3, 4.1, 7.9));
    vec3 r = wfbm(p * 0.7 + fl * q + vec3(27.1, 13.5, 2.2));
    vec3 pw = p + fl * r;
    float n = fbm(pw, int(B.x + 0.5));
    int style = int(B.w + 0.5);
    if (style == 1) { float rd = 1.0 - abs(2.0 * n - 1.0); n = 0.15 + 0.85 * rd * rd * rd * rd; }      // filaments
    else if (style == 2) { n = clamp(0.55 * n + 0.75 * (1.0 - voro(pw * 1.4)), 0.0, 1.0); }           // cells
    float thr = mix(0.80, 0.25, A.z);
    float w = 0.02 + 0.30 * A.w;
    float a = smoothstep(thr - w, thr + w, n);
    a = pow(a, 1.0 + 3.0 * uNebOff[i].w);
    float t = smoothstep(0.3, 0.7, fbm(pw * 0.6 + vec3(41.7, 8.8, 19.3), 3));
    vec3 col = mix(uNebC1[i].rgb, uNebC2[i].rgb, t);
    if (uNebC3[i].w > 0.5) col = mix(col, uNebC3[i].rgb, smoothstep(thr + w * 0.5, thr + w + 0.2, n));
    if (uNebBand[i].w > 0.5) {
        float lat = asin(clamp(dot(d, uNebBand[i].xyz), -1.0, 1.0));
        float x = lat / B.z;
        a *= exp(-x * x);
    }
    return vec4(col, a * B.y);
}

void main() {
    vec3 d = normalize(uF + vNdc.x * uTan.x * uR + vNdc.y * uTan.y * uU);
    vec3 col = vec3(0.0);
    if (uBgBottom.w > 0.5) {
        float t = clamp((d.y * 0.5) * uBgTop.w + 0.5, 0.0, 1.0);
        t = t * t * (3.0 - 2.0 * t);
        col = mix(uBgBottom.rgb, uBgTop.rgb, t);
        if (uBgMid.w > 0.5)
            col = t < 0.5 ? mix(uBgBottom.rgb, uBgMid.rgb, t * 2.0) : mix(uBgMid.rgb, uBgTop.rgb, t * 2.0 - 1.0);
        col += uBgHorizon.rgb * uBgHorizon.w * exp(-abs(d.y) * 7.0);
    }
    for (int i = 0; i < 3; i++) {
        if (i >= uNebCount) break;
        vec4 nb = nebula(i, d);
        col = 1.0 - (1.0 - col) * (1.0 - clamp(nb.rgb * nb.a, 0.0, 1.0));
    }
    // Tiny noise so smooth dark gradients do not show steps in 8-bit images.
    float dn = fract(sin(dot(d, vec3(12.9898, 78.233, 37.719))) * 43758.5453);
    col += (dn - 0.5) / 255.0;
    oCol = vec4(col, 1.0);
}
";

    // ---------------------------------------------------------------- stars
    public const string StarVertex = @"
layout(location = 0) in vec2 aCorner;
layout(location = 1) in vec4 aDirRad;   // direction xyz, radius (radians)
layout(location = 2) in vec3 aCol;
uniform float uSparkle;
out vec2 vUV;
out vec3 vCol;
out float vSharp;
out float vGrow;
void main() {
    vec3 d = aDirRad.xyz;
    float r = aDirRad.w;
    float re = max(r, uPix);            // never smaller than about one pixel
    float keep = (r * r) / (re * re);   // same total light when enlarged
    vSharp = clamp((re / 0.001953125 - 1.0) / 2.0, 0.0, 1.0);
    vGrow = 1.0 + 4.0 * uSparkle * vSharp;   // room for the glint arms
    // The dot is a small square that faces the centre of the sky; its axes depend on the star only.
    vec3 t1 = normalize(cross(abs(d.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0), d));
    vec3 t2 = cross(d, t1);
    vec3 P = d + (aCorner.x * t1 + aCorner.y * t2) * re * vGrow;
    gl_Position = vec4(dot(P, uR) / uTan.x, dot(P, uU) / uTan.y, 0.0, dot(P, uF));
    vUV = aCorner * vGrow;
    vCol = aCol * keep;
}
";

    public const string StarFragment = @"
in vec2 vUV;
in vec3 vCol;
in float vSharp;
in float vGrow;
uniform float uSparkle;
out vec4 oCol;
void main() {
    float r2 = dot(vUV, vUV);
    float wide = exp(-3.0 * r2);
    float tight = exp(-14.0 * r2) + 0.16 * wide;
    float i = mix(wide, tight, vSharp) * (1.0 - smoothstep(0.6, 1.0, r2));
    if (uSparkle > 0.0) {
        vec2 a = abs(vUV);
        float arms = exp(-a.x * 1.1) * exp(-a.y * a.y * 40.0) + exp(-a.y * 1.1) * exp(-a.x * a.x * 40.0);
        float edge = 1.0 - smoothstep(0.55, 1.0, max(a.x, a.y) / vGrow);
        i += uSparkle * vSharp * 0.7 * arms * edge;
    }
    oCol = vec4(vCol * i, 0.0);
}
";

    // ---------------------------------------------------------------- glowing 3D objects (light strands)
    public const string MeshVertex = @"
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aCol;
layout(location = 2) in vec2 aUV;
out vec3 vCol;
out vec2 vUV;
void main() {
    gl_Position = vec4(dot(aPos, uR) / uTan.x, dot(aPos, uU) / uTan.y, 0.0, dot(aPos, uF));
    vCol = aCol;
    vUV = aUV;
}
";

    public const string MeshFragment = @"
in vec3 vCol;
in vec2 vUV;
out vec4 oCol;
void main() {
    float f = max(1.0 - dot(vUV, vUV), 0.0);
    oCol = vec4(vCol * f * f, 0.0);
}
";

    // ---------------------------------------------------------------- sun + planets
    public const string BodiesFragment = Noise + @"
in vec2 vNdc;
out vec4 oCol;
uniform vec4 uSunDir;    // xyz, w = enabled
uniform vec4 uSunCol;    // rgb, w = radius (rad)
uniform vec4 uSunGlow;   // glow size (rad), glow strength, ray count, ray length
uniform vec3 uLight;     // direction toward the sun (lights the planets)
uniform int uPCount;
uniform vec4 uPDir[8];   // direction xyz, w = angular radius (rad)
uniform vec4 uPAxis[8];  // ring / band axis xyz, w = style
uniform vec4 uPColA[8];  // rgb, w = noise offset (from the seed)
uniform vec4 uPColB[8];
uniform vec4 uPRim[8];   // rgb, w = strength
uniform vec4 uPRing[8];  // rgb, w = ring on
uniform vec4 uPRingP[8]; // x = ring width in planet radii

const float RING_INNER = 1.35;
vec3 gEmis;              // light the surface gives off by itself (lava)

float ang2(vec3 a, vec3 b) { return atan(length(cross(a, b)), dot(a, b)); }

float craters(vec3 p) {
    vec3 ic = floor(p);
    float best = 10.0;
    for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) {
        vec3 cell = ic + vec3(float(x), float(y), float(z));
        vec3 h = hash3(cell);
        float rad = 0.16 + 0.30 * fract(h.x * 7.13 + h.y * 3.71);
        best = min(best, length(p - (cell + h)) / rad);
    }
    float bowl = mix(0.62, 1.0, smoothstep(0.55, 0.9, best));
    float rim = 0.22 * smoothstep(0.8, 0.97, best) * (1.0 - smoothstep(0.97, 1.15, best));
    return bowl + rim;
}

vec3 surface(int i, vec3 n) {
    vec3 A = uPColA[i].rgb; vec3 B = uPColB[i].rgb;
    float off = uPColA[i].w;
    int style = int(uPAxis[i].w + 0.5);
    vec3 axis = uPAxis[i].xyz;
    vec3 p = n + vec3(off, off * 1.7, off * 0.3);
    gEmis = vec3(0.0);
    if (style == 1) {           // banded
        float lat = dot(n, axis);
        float w = fbm(p * 3.0, 3) - 0.5;
        float v = fbm(vec3(lat * 5.0 + w * 0.5 + off, off, 0.5), 4);
        return mix(A, B, smoothstep(0.38, 0.62, v));
    }
    if (style == 2) {           // cratered
        vec3 alb = mix(A, B, 0.7 * fbm(p * 3.0, 4));
        return alb * craters(p * 4.0) * mix(1.0, craters(p * 9.0 + 3.3), 0.6);
    }
    if (style == 3) {           // cloudy
        vec3 base = A * (0.75 + 0.5 * fbm(p * 2.5, 3));
        vec3 w = wfbm(p * 2.0 + 3.1);
        float cl = smoothstep(0.48, 0.68, fbm(p * 3.0 + 2.0 * w, 5));
        return mix(base, B, cl);
    }
    if (style == 4) {           // lava: dark crust A, glowing cracks B
        float v = fbm(p * 3.0, 5);
        float ridge = 1.0 - abs(2.0 * v - 1.0);
        float crack = pow(ridge, 7.0);
        gEmis = B * (crack * 1.7 + 0.25 * smoothstep(0.55, 0.9, fbm(p * 1.5 + 7.0, 3)));
        return A * (0.35 + 0.65 * fbm(p * 6.0, 3));
    }
    if (style == 5) {           // ice: pale plains with dark cracks
        vec3 base = mix(A, B, fbm(p * 2.0, 4));
        float v = fbm(p * 4.0 + 9.1, 4);
        float crack = pow(1.0 - abs(2.0 * v - 1.0), 12.0);
        return mix(base, base * 0.35, crack);
    }
    if (style == 6) {           // earth-like: A land, B ocean, white clouds and ice caps
        float h = fbm(p * 2.2, 6);
        float land = smoothstep(0.50, 0.53, h);
        vec3 lc = A * (0.7 + 0.6 * fbm(p * 7.0, 3));
        lc = mix(lc, vec3(0.62, 0.56, 0.45), 0.6 * smoothstep(0.62, 0.76, h));
        vec3 col = mix(B * (0.55 + 0.6 * h), lc, land);
        col = mix(col, vec3(0.95), smoothstep(0.80, 0.90, abs(dot(n, axis)) + 0.25 * (h - 0.5)));
        vec3 w = wfbm(p * 2.0 + 5.0);
        float cl = smoothstep(0.52, 0.72, fbm(p * 3.5 + 2.0 * w, 5));
        return mix(col, vec3(1.0), cl * 0.85);
    }
    if (style == 7) {           // storm gas: bands torn into swirls
        float lat = dot(n, axis);
        vec3 w = wfbm(p * 2.5);
        float v = fbm(vec3(lat * 6.0 + w.x * 2.2 + off, w.y * 2.5, w.z * 2.5), 5);
        float eye = 1.0 - smoothstep(0.10, 0.28, voro(p * 1.6 + 1.7));
        return mix(mix(A, B, smoothstep(0.3, 0.7, v)), B * 1.2, eye * 0.6);
    }
    return mix(A, B, 0.35 * fbm(p * 2.0, 3));   // plain
}

void main() {
    vec3 d = normalize(uF + vNdc.x * uTan.x * uR + vNdc.y * uTan.y * uU);
    vec3 S = uLight;
    vec3 rgb = vec3(0.0);
    float alpha = 0.0;
    float aa = uPix;

    if (uSunDir.w > 0.5) {
        vec3 sd = uSunDir.xyz;
        float ang = ang2(d, sd);
        float r = uSunCol.w;
        float disc = 1.0 - smoothstep(r - aa, r + aa, ang);
        float g = uSunGlow.y * exp(-3.0 * max(ang - r, 0.0) / max(uSunGlow.x, 1e-4));
        rgb += uSunCol.rgb * g;
        if (uSunGlow.z > 0.5) {
            vec3 t1 = normalize(cross(abs(sd.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0), sd));
            vec3 t2 = cross(sd, t1);
            float phi = atan(dot(d, t2), dot(d, t1));
            float ray = pow(abs(cos(phi * uSunGlow.z * 0.5)), 24.0);
            float reach = max(uSunGlow.x * uSunGlow.w, 1e-4);
            rgb += uSunCol.rgb * uSunGlow.y * ray * exp(-2.5 * max(ang - r, 0.0) / reach) * smoothstep(0.0, r, ang);
        }
        float x = clamp(ang / r, 0.0, 1.0);
        vec3 dc = mix(vec3(1.0), uSunCol.rgb, 0.35 + 0.65 * x * x);
        rgb = mix(rgb, dc, disc);
        alpha = disc;
    }

    for (int i = 0; i < 8; i++) {
        if (i >= uPCount) break;
        vec3 c = uPDir[i].xyz;
        float al = uPDir[i].w;
        float R = sin(al);
        bool ringOn = uPRing[i].w > 0.5;
        float outer = RING_INNER + uPRingP[i].x;
        float ang = ang2(d, c);
        float reach = al * 1.8;
        if (ringOn) reach = (R * outer >= 0.99) ? 4.0 : max(reach, asin(R * outer) * 1.05);
        if (ang > reach + 2.0 * aa) continue;

        // Planet: exact ray / sphere. The planet sits at distance 1 along its direction.
        float b = dot(d, c);
        float disc = b * b - (1.0 - R * R);
        float cov = 1.0 - smoothstep(al - aa, al + aa, ang);
        float tP = b - sqrt(max(disc, 0.0));
        vec3 n = normalize(d * tP - c);
        float ndl = dot(n, S);
        float lit = clamp(ndl * 1.15 + 0.04, 0.0, 1.0);
        float day = smoothstep(-0.15, 0.35, ndl);
        vec3 pc = vec3(0.0);
        if (cov > 0.0) {
            vec3 alb = surface(i, n);
            float fres = pow(1.0 - max(dot(n, -d), 0.0), 3.0);
            pc = alb * (0.025 + lit) + gEmis + uPRim[i].rgb * uPRim[i].w * fres * day;
        }
        float halo = uPRim[i].w * 0.6 * exp(-max(ang - al, 0.0) / (0.10 * al)) * day * (1.0 - cov);

        // Ring: ray / plane through the planet centre.
        float ra = 0.0; vec3 rc = vec3(0.0); float tR = -1.0;
        if (ringOn) {
            vec3 ax = uPAxis[i].xyz;
            float dn = dot(d, ax);
            if (abs(dn) > 1e-5) {
                tR = dot(c, ax) / dn;
                if (tR > 0.0) {
                    vec3 q = d * tR - c;
                    float rho = length(q) / R;
                    float w = max(uPix * tR / (R * max(abs(dn), 0.03)), 1e-4);
                    float m = smoothstep(RING_INNER - w, RING_INNER + w, rho) * (1.0 - smoothstep(outer - w, outer + w, rho));
                    if (m > 0.0) {
                        float v = fbm(vec3(rho * 7.0 + uPColA[i].w, 1.5, 0.5), 3);
                        float pat = 0.35 + 0.65 * smoothstep(0.3, 0.7, v);
                        float bq = dot(q, S);
                        float sh = 1.0;
                        if (bq < 0.0) sh = mix(0.12, 1.0, smoothstep(R * R * 0.94, R * R * 1.06, dot(q, q) - bq * bq));
                        ra = m * pat * 0.9;
                        rc = uPRing[i].rgb * (0.35 + 0.65 * sqrt(abs(dot(ax, S)))) * sh;
                    }
                }
            }
        }

        bool ringFront = tR > 0.0 && (disc <= 0.0 || tR < tP);
        if (!ringFront) { rgb = rc * ra + rgb * (1.0 - ra); alpha = ra + alpha * (1.0 - ra); }
        rgb = pc * cov + rgb * (1.0 - cov); alpha = cov + alpha * (1.0 - cov);
        if (ringFront) { rgb = rc * ra + rgb * (1.0 - ra); alpha = ra + alpha * (1.0 - ra); }
        rgb += uPRim[i].rgb * halo;
    }

    oCol = vec4(rgb, alpha);   // premultiplied: glow adds, discs cover
}
";

    // ---------------------------------------------------------------- flat shapes with shader fills and borders
    public const string ShapeVertex = @"
layout(location = 0) in vec2 aCorner;
uniform vec3 uSF;      // shape centre direction
uniform vec3 uSR;      // shape right
uniform vec3 uSU;      // shape up
uniform float uExt;    // tan(half size)
out vec2 vL;
void main() {
    vec2 l = aCorner * 1.5;                                // extra room for glow and flames
    vec3 P = uSF + (l.x * uSR + l.y * uSU) * uExt;         // a square touching the sky sphere at the shape centre
    gl_Position = vec4(dot(P, uR) / uTan.x, dot(P, uU) / uTan.y, 0.0, dot(P, uF));
    vL = l;
}
";

    public const string ShapeFragment = Noise + @"
in vec2 vL;
out vec4 oCol;
uniform vec3 uSF;
uniform vec3 uSR;
uniform vec3 uSU;
uniform float uExt;
uniform int uN;
uniform vec4 uPts[16];   // two corners per entry
uniform vec4 uFillA;     // rgb, w = fill style
uniform vec4 uFillB;     // rgb, w = fill scale
uniform vec4 uBordA;     // rgb, w = border style
uniform vec4 uBordB;     // rgb, w = border width
uniform vec4 uParam;     // opacity, glow, wobble, time
uniform vec4 uParam2;    // additive, noise offset

float gU;      // position along the outline, 0 .. 1
float gLen;    // outline length

vec2 vtx(int i) { vec4 q = uPts[i / 2]; return (i - (i / 2) * 2 == 0) ? q.xy : q.zw; }

// Signed distance to the outline (negative inside).
float sdPoly(vec2 p) {
    float d = 1e9, s = 1.0, acc = 0.0, bestU = 0.0;
    for (int i = 0; i < 32; i++) {
        if (i >= uN) break;
        int j = (i == 0) ? uN - 1 : i - 1;
        vec2 a = vtx(i), b = vtx(j);
        vec2 e = b - a, w = p - a;
        float len2 = max(dot(e, e), 1e-12);
        float h = clamp(dot(w, e) / len2, 0.0, 1.0);
        vec2 bb = w - e * h;
        float dd = dot(bb, bb);
        float len = sqrt(len2);
        if (dd < d) { d = dd; bestU = acc + (1.0 - h) * len; }
        acc += len;
        bvec3 c = bvec3(p.y >= a.y, p.y < b.y, e.x * w.y > e.y * w.x);
        if (all(c) || all(not(c))) s = -s;
    }
    gLen = max(acc, 1e-6);
    gU = bestU / gLen;
    return s * sqrt(d);
}

float tri(float x) { return abs(fract(x) - 0.5) * 2.0; }
float sq(float x) { return x * x; }

void main() {
    vec2 p = vL;
    float t = uParam.w;
    float off = uParam2.y;
    vec3 d = normalize(uSF + (p.x * uSR + p.y * uSU) * uExt);
    float aa = max(uPix / uExt, 1e-4);

    vec2 pw = p;
    if (uParam.z > 0.0) pw += uParam.z * 0.3 * (vnoise3(vec3(p * 2.5 + off, t * 0.6)).xy - 0.5);
    float sd = sdPoly(pw);
    float u = gU;
    float inside = 1.0 - smoothstep(-aa, aa, sd);
    float depth = max(-sd, 0.0);
    float rr = length(pw);
    float th = atan(pw.y, pw.x);

    // ---- fill
    int fs = int(uFillA.w + 0.5);
    vec3 A = uFillA.rgb, B = uFillB.rgb;
    float sc = uFillB.w;
    vec3 fc = A;
    float fa = 1.0;
    if (fs == 0) fa = 0.0;
    else if (fs == 2) fc = mix(B, A, clamp(pw.y * 0.5 + 0.5, 0.0, 1.0));
    else if (fs == 3) fc = mix(A, B, smoothstep(0.0, 0.45 / sc, depth));
    else if (fs == 4) {
        vec3 q = wfbm(d * sc * 2.0 + off + t * 0.05);
        float n = fbm(d * sc * 4.0 + 2.5 * q + off, 5);
        fc = mix(A, B, smoothstep(0.3, 0.7, n)) * (0.35 + 1.1 * n);
    }
    else if (fs == 5) {
        float v = sin(pw.x * 6.0 * sc + t) + sin(pw.y * 7.0 * sc - t * 1.3) + sin((pw.x + pw.y) * 5.0 * sc + t * 0.7) + sin(rr * 9.0 * sc - t * 2.0);
        fc = mix(A, B, 0.5 + 0.5 * sin(v * 1.6));
    }
    else if (fs == 6) fc = mix(A, B, smoothstep(0.4, 0.6, tri((pw.x + pw.y) * 3.0 * sc + t * 0.3)));
    else if (fs == 7) fc = mix(A, B, smoothstep(0.35, 0.65, tri(depth * 6.0 * sc - t * 0.3)));
    else if (fs == 8) {
        float arms = 0.5 + 0.5 * cos(2.0 * th - 7.0 * sc * log(rr + 0.04) + t);
        float core = exp(-rr * rr * 16.0);
        float disk = exp(-rr * 3.2);
        float dust = fbm(d * 40.0 * sc + off, 4);
        float val = disk * (0.2 + 0.8 * arms * arms) * (0.5 + 0.9 * dust) + core;
        fc = mix(B, A, clamp(core * 1.4 + 0.5 * disk, 0.0, 1.0)) * (0.6 + val);
        fa = clamp(val * 1.7, 0.0, 1.0);
    }
    else if (fs == 9) {
        float a2 = th + 1.6 / (rr + 0.18) + t;
        float n = fbm(vec3(cos(a2) * rr * 3.0 * sc, sin(a2) * rr * 3.0 * sc, rr * 2.0 - t * 0.3) + off, 5);
        fc = mix(A, B, n) * (0.15 + 1.4 * smoothstep(0.0, 0.9, rr)) * (0.5 + n);
    }
    else if (fs == 10) {
        float shadow = 1.0 - smoothstep(0.36, 0.39, rr);
        float ring = exp(-sq((rr - 0.41) / 0.02));
        float lens = exp(-sq((rr - 0.50) / 0.06)) * (0.35 + 0.35 * clamp(pw.y * 2.0, 0.0, 1.0));
        vec2 q = vec2(pw.x, pw.y * 3.4);
        float rq = length(q);
        float band = smoothstep(0.42, 0.56, rq) * (1.0 - smoothstep(0.80, 1.0, rq));
        float streak = fbm(vec3(atan(q.y, q.x) * 2.0 + t * 0.5, rq * 9.0, off), 4);
        float discA = band * (0.45 + 0.75 * streak) * (pw.y < 0.0 ? 1.0 : 1.0 - shadow);
        fc = A * ring * 1.6 + mix(A, B, smoothstep(0.45, 0.95, rq)) * discA * 1.3 + A * lens;
        fa = max(shadow, clamp(discA + ring + lens, 0.0, 1.0));
        fc /= max(fa, 1e-3);
    }
    else if (fs == 11) fc = mix(A, B, smoothstep(0.1, 0.6, voro(vec3(pw * 4.0 * sc, t * 0.2) + off)));
    else if (fs == 12) {
        vec2 g = pw * 30.0 * sc;
        vec3 h = hash3(vec3(floor(g), 7.0 + floor(off)));
        vec2 f = fract(g) - 0.5;
        float tw = 0.5 + 0.5 * sin(t * 3.0 + h.y * 6.283);
        float sp = step(0.86, h.x) * exp(-dot(f, f) * 18.0) * tw;
        fc = A * 0.12 + mix(B, vec3(1.0), h.z * 0.6) * sp * 2.2;
    }
    else if (fs == 13) fc = mix(A, B, mod(floor(pw.x * 4.0 * sc + 100.0) + floor(pw.y * 4.0 * sc + 100.0), 2.0));
    else if (fs == 14) fc = hue(th / 6.2832 + rr * sc * 0.6 - t * 0.1);

    // ---- border
    int bs = int(uBordA.w + 0.5);
    vec3 C1 = uBordA.rgb, C2 = uBordB.rgb;
    float w = uBordB.w;
    float line = 1.0 - smoothstep(w * 0.5 - aa, w * 0.5 + aa, abs(sd));
    vec3 bc = C1;
    float ba = 0.0;
    vec3 add = vec3(0.0);
    if (bs == 1) ba = line;
    else if (bs == 2) {
        ba = 1.0 - smoothstep(w * 0.25 - aa, w * 0.25 + aa, abs(sd));
        bc = mix(C1, vec3(1.0), 0.65);
        add += C1 * 0.9 * exp(-abs(sd) / (w * 1.4));
    }
    else if (bs == 3) ba = line * smoothstep(0.35, 0.45, tri(u * 20.0 - t * 0.15));
    else if (bs == 4) {
        float n1 = (fbm(vec3(u * 40.0, t * 2.0, off), 4) - 0.5) * w * 5.0;
        float n2 = (fbm(vec3(u * 55.0, t * 2.6, off + 9.0), 4) - 0.5) * w * 7.0;
        float l1 = 1.0 - smoothstep(w * 0.15 - aa, w * 0.15 + aa, abs(sd + n1));
        float l2 = 1.0 - smoothstep(w * 0.10 - aa, w * 0.10 + aa, abs(sd + n2));
        ba = max(l1, l2 * 0.8);
        bc = mix(C2, mix(C1, vec3(1.0), 0.5), l1);
        add += C1 * 0.5 * exp(-abs(sd + n1) / (w * 1.2));
    }
    else if (bs == 5) { ba = line; bc = hue(u * 2.0 - t * 0.15); add += bc * 0.35 * exp(-abs(sd) / (w * 1.2)); }
    else if (bs == 6) {
        float la = 1.0 - smoothstep(w * 0.2 - aa, w * 0.2 + aa, abs(sd - w * 0.6));
        float lb = 1.0 - smoothstep(w * 0.2 - aa, w * 0.2 + aa, abs(sd + w * 0.6));
        ba = max(la, lb);
        bc = la > lb ? C1 : C2;
    }
    else if (bs == 7) {
        float cells = floor(gLen / max(w * 1.6, 1e-3)) + 1.0;
        float k = u * cells - t * 0.1;
        float along = (fract(k) - 0.5) * gLen / cells;
        float dd = sqrt(sd * sd + along * along);
        ba = 1.0 - smoothstep(w * 0.5 - aa, w * 0.5 + aa, dd);
        bc = mod(floor(k), 2.0) < 0.5 ? C1 : C2;
    }
    else if (bs == 8) {
        float h = max(sd, 0.0);
        float n = fbm(vec3(u * 30.0, h * 6.0 - t * 1.5, off), 4);
        ba = smoothstep(0.0, 0.6, n * 1.7 - h / (w * 4.0) - 0.25) * smoothstep(-w * 0.6, -w * 0.1, sd);
        bc = mix(mix(C1, vec3(1.0), 0.4), C2, clamp(h / (w * 3.0), 0.0, 1.0));
    }
    else if (bs == 9) { ba = line; bc = mix(C1, C2, 0.5 + 0.5 * sin(6.2832 * (u * 3.0 - t * 0.2))); }

    // ---- soft glow outside the outline
    vec3 gc = bs == 0 ? A : C1;
    add += gc * uParam.y * exp(-max(sd, 0.0) / 0.14) * (1.0 - inside);

    float op = uParam.x;
    vec3 rgb = fc * fa * inside;
    float al = fa * inside;
    rgb = bc * ba + rgb * (1.0 - ba);
    al = ba + al * (1.0 - ba);
    rgb = (rgb + add) * op;
    al *= op;
    float fade = 1.0 - smoothstep(1.3, 1.5, max(abs(vL.x), abs(vL.y)));
    rgb *= fade; al *= fade;
    if (uParam2.x > 0.5) al = 0.0;     // add light instead of covering
    oCol = vec4(rgb, al);
}
";
}
