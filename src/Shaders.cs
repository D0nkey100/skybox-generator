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
";

    // ---------------------------------------------------------------- background + nebulae
    public const string SkyFragment = Noise + @"
in vec2 vNdc;
out vec4 oCol;
uniform vec4 uBgTop;      // rgb, w = sharpness
uniform vec4 uBgBottom;   // rgb, w = enabled
uniform int uNebCount;
uniform vec4 uNebA[3];    // scale, fluidity, density, softness
uniform vec4 uNebB[3];    // octaves, strength, band width (rad), -
uniform vec4 uNebOff[3];  // noise offset xyz (from the seed)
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
    float thr = mix(0.80, 0.25, A.z);
    float w = 0.02 + 0.30 * A.w;
    float a = smoothstep(thr - w, thr + w, n);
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
out vec2 vUV;
out vec3 vCol;
out float vSharp;
void main() {
    vec3 d = aDirRad.xyz;
    float r = aDirRad.w;
    float re = max(r, uPix);            // never smaller than about one pixel
    float keep = (r * r) / (re * re);   // same total light when enlarged
    // The dot is a small square that faces the centre of the sky; its axes depend on the star only.
    vec3 t1 = normalize(cross(abs(d.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0), d));
    vec3 t2 = cross(d, t1);
    vec3 P = d + (aCorner.x * t1 + aCorner.y * t2) * re;
    gl_Position = vec4(dot(P, uR) / uTan.x, dot(P, uU) / uTan.y, 0.0, dot(P, uF));
    vUV = aCorner;
    vCol = aCol * keep;
    vSharp = clamp((re / 0.001953125 - 1.0) / 2.0, 0.0, 1.0);
}
";

    public const string StarFragment = @"
in vec2 vUV;
in vec3 vCol;
in float vSharp;
out vec4 oCol;
void main() {
    float r2 = dot(vUV, vUV);
    float wide = exp(-3.0 * r2);
    float tight = exp(-14.0 * r2) + 0.16 * wide;
    float i = mix(wide, tight, vSharp) * (1.0 - smoothstep(0.6, 1.0, r2));
    oCol = vec4(vCol * i, 0.0);
}
";

    // ---------------------------------------------------------------- sun + planets
    public const string BodiesFragment = Noise + @"
in vec2 vNdc;
out vec4 oCol;
uniform vec4 uSunDir;    // xyz, w = enabled
uniform vec4 uSunCol;    // rgb, w = radius (rad)
uniform vec4 uSunGlow;   // glow size (rad), glow strength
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
    vec3 p = n + vec3(off, off * 1.7, off * 0.3);
    if (style == 1) {           // banded
        float lat = dot(n, uPAxis[i].xyz);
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
    return mix(A, B, 0.35 * fbm(p * 2.0, 3));   // plain
}

void main() {
    vec3 d = normalize(uF + vNdc.x * uTan.x * uR + vNdc.y * uTan.y * uU);
    vec3 S = uLight;
    vec3 rgb = vec3(0.0);
    float alpha = 0.0;
    float aa = uPix;

    if (uSunDir.w > 0.5) {
        float ang = ang2(d, uSunDir.xyz);
        float r = uSunCol.w;
        float disc = 1.0 - smoothstep(r - aa, r + aa, ang);
        float g = uSunGlow.y * exp(-3.0 * max(ang - r, 0.0) / max(uSunGlow.x, 1e-4));
        rgb += uSunCol.rgb * g;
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
            pc = alb * (0.025 + lit) + uPRim[i].rgb * uPRim[i].w * fres * day;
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
}
