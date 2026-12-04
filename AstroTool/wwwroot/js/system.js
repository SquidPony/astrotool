// AstroTool solar-system view: heliocentric positions (AU, ecliptic and equinox J2000) seen from the north with an
// adjustable tilt. Scale is true (linear) by default; "compressed" maps distance r to sqrt(r) so the outer planets
// fit on screen. Everything drawn that is not to scale (body discs, the Moon's orbit at system zoom) is said so in
// the on-canvas legend; positions, orbits, apsides, nodes and the equinox directions all come from the ephemeris.
(function () {
    'use strict';
    const DEG = Math.PI / 180, AU_KM = 149597870.7;
    const MOON_A = 384400 / AU_KM, CALLISTO_A = 1882700 / AU_KM;
    const ARIES = '♈︎', NODE = '☊';
    const FONT = 'system-ui, sans-serif';
    // Minimum disc radius in px per body: symbols, used whenever the true disc would be smaller.
    const SYMBOL = { sun: 8, jupiter: 6, saturn: 5.5, uranus: 4.6, neptune: 4.6, earth: 3.8, venus: 3.7, mars: 3.1, mercury: 2.7, pluto: 2.3 };
    const PRIORITY = ['sun', 'earth', 'jupiter', 'saturn', 'venus', 'mars', 'mercury', 'uranus', 'neptune', 'pluto', 'moon'];
    // Saturn's north pole (IAU: RA 40.589, Dec 83.537, J2000) in the ecliptic frame, for the ring plane; the rings
    // span 92,000 km (inner B) to 136,780 km (outer A) against a mean planet radius of 58,232 km.
    const SATURN_POLE = (() => {
        const a = 40.589 * DEG, d = 83.537 * DEG, e = 23.4392911 * DEG;
        const x = Math.cos(d) * Math.cos(a), y = Math.cos(d) * Math.sin(a), z = Math.sin(d);
        return [x, y * Math.cos(e) + z * Math.sin(e), -y * Math.sin(e) + z * Math.cos(e)];
    })();
    const RING_IN = 92000 / 58232, RING_OUT = 136780 / 58232;
    const DIRS = [[1, 0], [0.7, -0.7], [0.7, 0.7], [-1, 0], [-0.7, -0.7], [-0.7, 0.7], [0, -1], [0, 1]];

    const S = {
        canvas: null, ctx: null, w: 0, h: 0, dpr: 1, dotnet: null,
        view: { yaw: 0, pitch: 60, scale: 120, cx: 0, cy: 0, cz: 0, follow: null, compressed: false },
        frame: null, orbits: null, selected: null, hits: [], labels: [], legend: [], dirty: true, raf: 0,
        pointers: new Map(), gesture: null, slots: new Map(), anim: null, pendingFit: null,
    };

    // ---- small helpers ----
    function rgb(hex) {
        let h = (hex || '#ffffff').replace('#', '');
        if (h.length === 3) h = h[0] + h[0] + h[1] + h[1] + h[2] + h[2];
        const n = parseInt(h, 16);
        return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
    }
    function rgba(hex, a) { const c = rgb(hex); return `rgba(${c[0]},${c[1]},${c[2]},${a})`; }
    function mix(hex, to, k) { const c = rgb(hex); return `rgb(${c.map(v => Math.round(v + (to - v) * k)).join(',')})`; }
    function nice(x) { const e = Math.pow(10, Math.floor(Math.log10(x))), m = x / e; return (m < 1.5 ? 1 : m < 3.5 ? 2 : m < 7.5 ? 5 : 10) * e; }
    function fmt(x, sig) { return String(Number(x.toPrecision(sig || 3))); }
    function cross(a, b) { return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]; }
    function unit(a) { const n = Math.hypot(a[0], a[1], a[2]) || 1; return [a[0] / n, a[1] / n, a[2] / n]; }
    function hit(a, b) { return a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h; }

    // ---- projection ----
    function radial(p) {
        if (!S.view.compressed) return p;
        const r = Math.hypot(p[0], p[1], p[2]);
        if (r < 1e-9) return p;
        const k = Math.sqrt(r) / r;
        return [p[0] * k, p[1] * k, p[2] * k];
    }
    function center() {
        const v = S.view;
        if (v.follow && S.frame) {
            const b = S.frame.bodies.find(x => x.id === v.follow);
            if (b) return radial(b.p);
        }
        return [v.cx, v.cy, v.cz];
    }
    function basis() {
        const v = S.view;
        return { cy: Math.cos(v.yaw * DEG), sy: Math.sin(v.yaw * DEG), cp: Math.cos((90 - v.pitch) * DEG), sp: Math.sin((90 - v.pitch) * DEG) };
    }
    // World (ecliptic) direction -> view: rotate about z by yaw, then tilt about x by pitch (90 = face-on from the
    // north). Result is [right, up, towards the viewer].
    function rot(B, d) {
        const xr = d[0] * B.cy - d[1] * B.sy, yr = d[0] * B.sy + d[1] * B.cy;
        return [xr, yr * B.cp - d[2] * B.sp, yr * B.sp + d[2] * B.cp];
    }
    // Screen-plane offset (view units, right/up) -> the ecliptic-plane vector that projects onto it.
    function planeVec(B, vx, vy) {
        const yr = vy / B.cp;
        return [vx * B.cy + yr * B.sy, -vx * B.sy + yr * B.cy];
    }
    function unfollow() {
        const v = S.view;
        if (!v.follow) return;
        const c = center(); v.cx = c[0]; v.cy = c[1]; v.cz = c[2]; v.follow = null;
    }
    function clampScale(s) { return Math.max(2, Math.min(2e6, s)); }
    function zoomAt(mx, my, factor) {
        const v = S.view, s0 = v.scale, s1 = clampScale(s0 * factor);
        if (s1 === s0) return;
        if (!v.follow) {
            // Keep the point of the ecliptic plane under the cursor where it is.
            const B = basis(), dx = mx - S.w / 2, dy = -(my - S.h / 2);
            const a = planeVec(B, dx / s0, dy / s0), b = planeVec(B, dx / s1, dy / s1);
            v.cx += a[0] - b[0]; v.cy += a[1] - b[1];
        }
        v.scale = s1; S.anim = null; S.dirty = true;
    }
    function panBy(dx, dy) {
        unfollow();
        const v = S.view, d = planeVec(basis(), -dx / v.scale, dy / v.scale);
        v.cx += d[0]; v.cy += d[1]; S.anim = null; S.dirty = true;
    }

    // ---- layout ----
    function uiRects() {
        const out = [], host = S.canvas.parentElement;
        if (!host) return out;
        const cr = S.canvas.getBoundingClientRect();
        for (const el of host.querySelectorAll('.sky-heading, .sky-fabs, .sky-bottom, .sheet')) {
            const r = el.getBoundingClientRect();
            if (r.width && r.height) out.push({ x: r.left - cr.left - 4, y: r.top - cr.top - 4, w: r.width + 8, h: r.height + 8 });
        }
        return out;
    }
    function clipRay(o, E, umax) {
        let u0 = 0, u1 = umax;
        for (const [p, e, max] of [[o[0], E[0], S.w], [o[1], E[1], S.h]]) {
            if (Math.abs(e) < 1e-9) { if (p < 0 || p > max) return null; continue; }
            let a = -p / e, b = (max - p) / e;
            if (a > b) { const t = a; a = b; b = t; }
            u0 = Math.max(u0, a); u1 = Math.min(u1, b);
        }
        return u0 < u1 ? [u0, u1] : null;
    }
    function text(ctx, s, x, y, color, font) {
        ctx.font = font; ctx.textBaseline = 'middle'; ctx.lineJoin = 'round';
        ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(2,4,11,0.85)'; ctx.strokeText(s, x, y);
        ctx.fillStyle = color; ctx.fillText(s, x, y);
        ctx.lineWidth = 1; ctx.textBaseline = 'alphabetic';
    }
    function free(r, occ) {
        if (r.x < 2 || r.y < 2 || r.x + r.w > S.w - 2 || r.y + r.h > S.h - 2) return false;
        for (const o of occ) if (hit(r, o)) return false;
        return true;
    }
    // Greedy label placement: eight positions hugging the body, then three wider rings joined to it by a leader
    // line. A label that fits nowhere is left out (the body stays tappable) rather than drawn over another.
    function placeLabels(ctx, items, occ) {
        const seen = new Set();
        for (const it of items) {
            ctx.font = it.font;
            const w = Math.ceil(ctx.measureText(it.text).width) + 6, h = 15;
            const cands = [];
            for (const extra of [0, 14, 30, 48]) {
                for (const [ux, uy] of DIRS) {
                    const g = it.r + 3 + extra, ax = it.x + ux * g, ay = it.y + uy * g;
                    cands.push({
                        x: ux > 0.3 ? ax : ux < -0.3 ? ax - w : ax - w / 2,
                        y: uy > 0.3 ? ay : uy < -0.3 ? ay - h : ay - h / 2,
                        w, h, ax, ay, ux, uy, leader: extra > 0,
                    });
                }
            }
            // Prefer the slot used last frame (only a snug one) so labels do not hop about during animation.
            const last = S.slots.get(it.id);
            const order = cands.map((_, i) => i);
            if (last != null && last < DIRS.length) { order.splice(order.indexOf(last), 1); order.unshift(last); }
            let chosen = -1;
            for (const i of order) if (free(cands[i], occ)) { chosen = i; break; }
            seen.add(it.id);
            if (chosen < 0) { S.slots.delete(it.id); continue; }
            S.slots.set(it.id, chosen);
            const c = cands[chosen];
            occ.push(c);
            if (c.leader) {
                ctx.strokeStyle = 'rgba(170,190,225,0.45)'; ctx.lineWidth = 1; ctx.setLineDash([]);
                ctx.beginPath(); ctx.moveTo(it.x + c.ux * (it.r + 2), it.y + c.uy * (it.r + 2)); ctx.lineTo(c.ax, c.ay); ctx.stroke();
            }
            text(ctx, it.text, c.x + 3, c.y + h / 2, it.color, it.font);
            S.labels.push({ id: it.id, text: it.text, x: Math.round(c.x), y: Math.round(c.y), w, h, leader: c.leader });
        }
        for (const id of [...S.slots.keys()]) if (!seen.has(id)) S.slots.delete(id);
    }

    function draw() {
        const ctx = S.ctx;
        if (!ctx || !S.w) return;
        const v = S.view, W = S.w, H = S.h, B = basis(), c = center();
        const proj = p0 => {
            const p = radial(p0), r = rot(B, [p[0] - c[0], p[1] - c[1], p[2] - c[2]]);
            return [W / 2 + r[0] * v.scale, H / 2 - r[1] * v.scale, r[2]];
        };
        const onScreen = (p, m) => p[0] > -m && p[0] < W + m && p[1] > -m && p[1] < H + m;
        ctx.setTransform(S.dpr, 0, 0, S.dpr, 0, 0);
        ctx.setLineDash([]); ctx.lineWidth = 1;
        ctx.fillStyle = '#02040b'; ctx.fillRect(0, 0, W, H);
        S.hits = []; S.labels = []; S.legend = [];
        const sun = proj([0, 0, 0]);

        // Soft sunlight falling off from the Sun: decoration only, deliberately faint.
        const haze = Math.max(160, Math.min(720, 2.4 * v.scale));
        if (onScreen(sun, haze)) {
            const g = ctx.createRadialGradient(sun[0], sun[1], 0, sun[0], sun[1], haze);
            g.addColorStop(0, 'rgba(255,214,150,0.13)'); g.addColorStop(0.4, 'rgba(255,190,120,0.04)'); g.addColorStop(1, 'rgba(255,190,120,0)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, W, H);
        }
        if (!S.frame) { S.dirty = false; return; }
        const byId = {};
        for (const b of S.frame.bodies) byId[b.id] = b;

        // ---- satellites: at what scale each planet's moons are drawn ----
        const satScale = {};
        let moonExag = 0;
        if (v.scale >= 70) {
            const truePx = v.compressed ? 0 : MOON_A * v.scale;
            if (truePx >= 16) satScale.earth = v.scale;
            else { satScale.earth = 16 / MOON_A; moonExag = v.compressed ? -1 : satScale.earth / v.scale; }
        }
        if (!v.compressed && CALLISTO_A * v.scale >= 24) satScale.jupiter = v.scale;

        // ---- body layout ----
        let enlarged = false;
        const bodies = [];
        for (const b of S.frame.bodies) {
            const isSat = !!b.parent;
            let p;
            if (isSat) {
                const k = satScale[b.parent], parent = byId[b.parent];
                if (!k || !parent) continue;
                const pp = proj(parent.p), d = rot(B, [b.p[0] - parent.p[0], b.p[1] - parent.p[1], b.p[2] - parent.p[2]]);
                p = [pp[0] + d[0] * k, pp[1] - d[1] * k, pp[2] + d[2] * 1e-3];
            } else p = proj(b.p);
            const truePx = v.compressed ? 0 : b.radiusKm / AU_KM * v.scale;
            const sym = isSat ? 2 : (SYMBOL[b.id] || 3);
            const r = Math.max(sym, truePx);
            bodies.push({ b, p, r, isSat, shown: onScreen(p, r + 40), symbol: truePx < sym });
        }
        // A moon hidden behind its planet's (enlarged) disc is not drawn.
        for (const o of bodies) {
            if (!o.isSat) continue;
            const par = bodies.find(x => x.b.id === o.b.parent);
            if (par && Math.hypot(o.p[0] - par.p[0], o.p[1] - par.p[1]) < par.r + o.r + 1 && par.symbol) o.shown = false;
        }
        for (const o of bodies) if (o.shown && o.symbol) enlarged = true;

        // ---- legend (bottom-left), built first so labels keep clear of it ----
        const ui = uiRects();
        let bottom = H;
        for (const r of ui) if (r.w > W * 0.6 && r.y > H * 0.4) bottom = Math.min(bottom, r.y);
        const lines = [];
        let bar = null;
        if (v.compressed) lines.push(`Distances compressed (r → √r): read AU from the ${ARIES} axis ticks`);
        else {
            const len = nice(110 / v.scale);
            bar = { px: len * v.scale, label: len < 0.05 ? `${fmt(len)} AU = ${Math.round(Number((len * AU_KM).toPrecision(3))).toLocaleString('en-US')} km` : `${fmt(len)} AU` };
            if (v.pitch < 89) lines.push(`Seen from ${Math.round(v.pitch)}° above the ecliptic: bar is for left–right`);
        }
        // Where precession has carried the equinox of date, measured in the J2000 ecliptic (east = with the planets).
        const eqd = S.frame.equinoxOfDate, eqdSep = eqd ? Math.acos(Math.max(-1, Math.min(1, eqd[0]))) / DEG : 0;
        if (eqdSep > 0.5) lines.push(`Equinox of date is ${fmt(eqdSep)}° ${eqd[1] > 0 ? 'east' : 'west'} of J2000's (precession)`);
        if (enlarged) lines.push('Discs are symbols, not to scale');
        if (moonExag > 0) lines.push(`Moon's orbit drawn ×${fmt(moonExag, 2)}, not to scale`);
        else if (moonExag < 0) lines.push("Moon's orbit enlarged, not to scale");
        lines.push('◆ perihelion · dashed: south of the J2000 ecliptic');
        // When the equinox axis is off screen (zoomed in away from the Sun) the legend shows its bearing instead.
        const umax = v.compressed ? Math.sqrt(60) : 60;
        const xDir = rot(B, [1, 0, 0]);
        let arrowLine = -1;
        if (!clipRay(sun, [xDir[0] * v.scale, -xDir[1] * v.scale], umax)) { arrowLine = lines.length; lines.push(`      towards the ${ARIES} J2000 equinox`); }
        const legendFont = '11px ' + FONT, lineH = 15;
        ctx.font = legendFont;
        const legendW = Math.max(bar ? Math.max(bar.px, ctx.measureText(bar.label).width + 4) : 0, ...lines.map(s => ctx.measureText(s).width));
        const legendH = lines.length * lineH + (bar ? 26 : 0);
        const legend = { x: 10, y: bottom - 8 - legendH, w: legendW + 8, h: legendH + 4 };
        const occ = ui.concat([legend]);
        const backing = () => { ctx.fillStyle = 'rgba(2,4,11,0.72)'; ctx.fillRect(legend.x - 6, legend.y - 6, legend.w + 12, legend.h + 12); };
        for (const o of bodies) if (o.shown) occ.push({ x: o.p[0] - o.r - 1, y: o.p[1] - o.r - 1, w: 2 * o.r + 2, h: 2 * o.r + 2 });

        // ---- reference directions: March equinox J2000 (+x) with AU ticks, and the equinox of date ----
        const axis = (d, color, dash) => {
            const e = rot(B, d), E = [e[0] * v.scale, -e[1] * v.scale], clip = clipRay(sun, E, umax);
            if (!clip) return null;
            ctx.strokeStyle = color; ctx.setLineDash(dash);
            ctx.beginPath(); ctx.moveTo(sun[0] + clip[0] * E[0], sun[1] + clip[0] * E[1]); ctx.lineTo(sun[0] + clip[1] * E[0], sun[1] + clip[1] * E[1]); ctx.stroke();
            ctx.setLineDash([]);
            return { E, clip, len: Math.hypot(E[0], E[1]) };
        };
        const axisLabel = (ax, s, color) => {
            if (!ax || ax.len < 1e-6) return;
            ctx.font = legendFont;
            const w = ctx.measureText(s).width + 6, nx = -ax.E[1] / ax.len, ny = ax.E[0] / ax.len;
            for (let px = 14; px < (ax.clip[1] - ax.clip[0]) * ax.len; px += 16) {
                const u = ax.clip[1] - px / ax.len;
                const x = sun[0] + u * ax.E[0] - nx * 11, y = sun[1] + u * ax.E[1] - ny * 11;
                const r = { x: x - w / 2, y: y - 8, w, h: 16 };
                if (!free(r, occ)) continue;
                occ.push(r); text(ctx, s, r.x + 3, y, color, legendFont);
                return;
            }
        };
        const j2000 = axis([1, 0, 0], 'rgba(130,160,220,0.34)', []);
        if (j2000) {
            const ticks = [];
            if (v.compressed) { for (const a of [1, 5, 10, 20, 30, 40, 50]) ticks.push([a, Math.sqrt(a)]); }
            else {
                const step = nice(90 / j2000.len);
                for (let k = Math.max(1, Math.ceil(j2000.clip[0] / step)); k * step <= j2000.clip[1] && ticks.length < 60; k++) ticks.push([k * step, k * step]);
            }
            const nx = -j2000.E[1] / j2000.len, ny = j2000.E[0] / j2000.len;
            let lastPx = -1e9;
            for (const [a, u] of ticks) {
                if (u < j2000.clip[0] || u > j2000.clip[1] || u * j2000.len - lastPx < 34) continue;
                lastPx = u * j2000.len;
                const x = sun[0] + u * j2000.E[0], y = sun[1] + u * j2000.E[1];
                if (occ.some(o => x > o.x && x < o.x + o.w && y > o.y && y < o.y + o.h)) continue;
                ctx.strokeStyle = 'rgba(150,180,235,0.6)';
                ctx.beginPath(); ctx.moveTo(x - nx * 4, y - ny * 4); ctx.lineTo(x + nx * 4, y + ny * 4); ctx.stroke();
                const s = fmt(a) + ' AU';
                ctx.font = '10px ' + FONT;
                const w = ctx.measureText(s).width + 4, off = 7 + Math.abs(nx) * w / 2 + Math.abs(ny) * 7;
                const r = { x: x + nx * off - w / 2, y: y + ny * off - 7, w, h: 14 };
                if (free(r, occ)) { occ.push(r); text(ctx, s, r.x + 2, r.y + 7, 'rgba(160,185,230,0.75)', '10px ' + FONT); }
            }
            axisLabel(j2000, `${ARIES} J2000 equinox`, 'rgba(165,190,240,0.9)');
        }
        if (eqd && eqdSep > 0.5) axisLabel(axis(eqd, 'rgba(255,179,92,0.45)', [5, 5]), `${ARIES} equinox of date`, 'rgba(255,190,120,0.95)');

        // ---- planet orbits ----
        const items = [];
        const pri = id => { const i = PRIORITY.indexOf(id); return i < 0 ? 50 : i; };
        if (S.orbits) {
            for (const orb of S.orbits) {
                const body = byId[orb.id], color = body ? body.color : '#8fa8d8', sel = orb.id === S.selected;
                const pts = orb.pts, n = pts.length / 3;
                const at = i => { i = Math.max(0, Math.min(n - 1, i)); return [pts[i * 3], pts[i * 3 + 1], pts[i * 3 + 2]]; };
                const north = new Path2D(), south = new Path2D();
                let prev = proj(at(0)), prevW = at(0);
                for (let i = 1; i < n; i++) {
                    const w = at(i), p = proj(w), path = (w[2] + prevW[2]) < -2e-4 ? south : north;
                    const len = Math.hypot(p[0] - prev[0], p[1] - prev[1]);
                    const near = Math.min(p[0], prev[0]) < W + 60 && Math.max(p[0], prev[0]) > -60 && Math.min(p[1], prev[1]) < H + 60 && Math.max(p[1], prev[1]) > -60;
                    path.moveTo(prev[0], prev[1]);
                    if (len > 30 && near) {
                        // Zoomed in: a chord would miss the planet, so follow the curve (Catmull-Rom through the samples).
                        const a = at(i - 2), d = at(i + 1), m = Math.min(96, Math.ceil(len / 16));
                        for (let k = 1; k <= m; k++) {
                            const t = k / m, t2 = t * t, t3 = t2 * t, q = [0, 0, 0];
                            for (let j = 0; j < 3; j++)
                                q[j] = 0.5 * (2 * prevW[j] + (w[j] - a[j]) * t + (2 * a[j] - 5 * prevW[j] + 4 * w[j] - d[j]) * t2 + (3 * prevW[j] - a[j] - 3 * w[j] + d[j]) * t3);
                            const s = proj(q); path.lineTo(s[0], s[1]);
                        }
                    } else path.lineTo(p[0], p[1]);
                    prev = p; prevW = w;
                }
                ctx.lineWidth = sel ? 1.8 : 1.1;
                ctx.strokeStyle = rgba(color, sel ? 0.95 : 0.5); ctx.setLineDash([]); ctx.stroke(north);
                ctx.strokeStyle = rgba(color, sel ? 0.7 : 0.34); ctx.setLineDash([3, 4]); ctx.stroke(south);
                ctx.setLineDash([]); ctx.lineWidth = 1;

                // Apsides and node, from the ephemeris. Unselected orbits get only a small perihelion diamond.
                const mark = (w, kind, label) => {
                    if (!w) return;
                    const p = proj(w);
                    if (!onScreen(p, 0)) return;
                    ctx.beginPath();
                    if (kind === 'node') ctx.arc(p[0], p[1], 3.2, 0, 2 * Math.PI);
                    else { ctx.moveTo(p[0], p[1] - 4); ctx.lineTo(p[0] + 4, p[1]); ctx.lineTo(p[0], p[1] + 4); ctx.lineTo(p[0] - 4, p[1]); ctx.closePath(); }
                    if (kind === 'peri') { ctx.fillStyle = rgba(color, sel ? 1 : 0.75); ctx.fill(); }
                    else { ctx.fillStyle = '#02040b'; ctx.fill(); ctx.strokeStyle = rgba(color, 1); ctx.stroke(); }
                    if (label) items.push({ id: kind + ':' + orb.id, text: label, x: p[0], y: p[1], r: 5, font: '11px ' + FONT, color: rgba(color, 0.95), prio: 0.5 });
                };
                const dist = w => fmt(Math.hypot(w[0], w[1], w[2]), 4) + ' AU';
                if (orb.peri && (sel || Math.hypot(...radial(orb.peri)) * v.scale > 28)) mark(orb.peri, 'peri', sel ? 'perihelion ' + dist(orb.peri) : null);
                if (sel) {
                    if (orb.apo) mark(orb.apo, 'apo', 'aphelion ' + dist(orb.apo));
                    if (orb.node) mark(orb.node, 'node', NODE + ' ascending node');
                }
            }
        }

        // ---- satellite orbits (offsets from the planet; dotted when enlarged) ----
        for (const orb of S.frame.moons || []) {
            const k = satScale[orb.parent], parent = byId[orb.parent], body = byId[orb.id];
            if (!k || !parent) continue;
            const pp = proj(parent.p);
            if (!onScreen(pp, 0.02 * k + 40)) continue;
            const sel = orb.id === S.selected, exag = orb.parent === 'earth' && moonExag !== 0;
            ctx.beginPath();
            for (let i = 0; i < orb.pts.length; i += 3) {
                const d = rot(B, [orb.pts[i], orb.pts[i + 1], orb.pts[i + 2]]);
                if (i) ctx.lineTo(pp[0] + d[0] * k, pp[1] - d[1] * k); else ctx.moveTo(pp[0] + d[0] * k, pp[1] - d[1] * k);
            }
            ctx.strokeStyle = rgba(body ? body.color : '#cccccc', sel ? 0.95 : 0.45);
            ctx.lineWidth = sel ? 1.6 : 1; ctx.setLineDash(exag ? [1.5, 3] : []); ctx.stroke();
            ctx.setLineDash([]); ctx.lineWidth = 1;
        }

        // ---- bodies, far to near ----
        bodies.sort((a, b) => a.p[2] - b.p[2]);
        for (const o of bodies) {
            if (!o.shown) continue;
            const { b, p, r } = o, x = p[0], y = p[1];
            let hitR = r;
            if (b.kind === 'sun') {
                const gr = o.symbol ? r * 4.5 : r * 1.6;
                const g = ctx.createRadialGradient(x, y, r * 0.6, x, y, gr);
                g.addColorStop(0, 'rgba(255,226,140,0.75)'); g.addColorStop(0.35, 'rgba(255,190,90,0.22)'); g.addColorStop(1, 'rgba(255,170,70,0)');
                ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, gr, 0, 2 * Math.PI); ctx.fill();
                const d = ctx.createRadialGradient(x, y, 0, x, y, r);
                d.addColorStop(0, '#fffdf2'); d.addColorStop(0.6, b.color); d.addColorStop(1, '#ffcf66');
                ctx.fillStyle = d; ctx.beginPath(); ctx.arc(x, y, r, 0, 2 * Math.PI); ctx.fill();
            } else {
                let ring = null;
                if (b.id === 'saturn') {
                    // Rings in Saturn's real equatorial plane, in true proportion to the disc as drawn.
                    const u = unit(cross(SATURN_POLE, [0, 0, 1])), w = cross(SATURN_POLE, u), ru = rot(B, u), rw = rot(B, w);
                    const front = Math.atan2(rw[2], ru[2]);
                    ring = (t0, t1) => {
                        ctx.beginPath();
                        for (const [R, a, z] of [[RING_OUT * r, t0, t1], [RING_IN * r, t1, t0]]) {
                            for (let i = 0; i <= 48; i++) {
                                const t = a + (z - a) * i / 48, cx = Math.cos(t), sx = Math.sin(t);
                                const px = x + (ru[0] * cx + rw[0] * sx) * R, py = y - (ru[1] * cx + rw[1] * sx) * R;
                                if (i === 0 && R === RING_OUT * r) ctx.moveTo(px, py); else ctx.lineTo(px, py);
                            }
                        }
                        ctx.closePath(); ctx.fillStyle = 'rgba(226,206,150,0.8)'; ctx.fill();
                    };
                    ring(front + Math.PI / 2, front + 1.5 * Math.PI);   // far half, behind the disc
                    ring.front = front; hitR = RING_OUT * r;
                }
                if (r >= 2.5) {
                    // Lit side faces the Sun (direction from the ephemeris; the shading itself is schematic).
                    const src = o.isSat && byId[b.parent] ? byId[b.parent].p : b.p;
                    const L = rot(B, unit([-src[0], -src[1], -src[2]]));
                    const g = ctx.createRadialGradient(x + L[0] * r * 0.5, y - L[1] * r * 0.5, 0, x + L[0] * r * 0.5, y - L[1] * r * 0.5, r * 1.6);
                    g.addColorStop(0, mix(b.color, 255, 0.35)); g.addColorStop(0.5, b.color); g.addColorStop(1, mix(b.color, 0, 0.6));
                    ctx.fillStyle = g;
                } else ctx.fillStyle = b.color;
                ctx.beginPath(); ctx.arc(x, y, r, 0, 2 * Math.PI); ctx.fill();
                if (ring) ring(ring.front - Math.PI / 2, ring.front + Math.PI / 2);
            }
            if (b.id === S.selected) {
                ctx.strokeStyle = '#7fd4ff'; ctx.lineWidth = 2; ctx.beginPath(); ctx.arc(x, y, hitR + 5, 0, 2 * Math.PI); ctx.stroke(); ctx.lineWidth = 1;
            }
            S.hits.push({ real: b.id, name: b.name, x, y, r: hitR + 8 });
            const major = b.kind === 'sun' || b.kind === 'planet';
            items.push({
                id: b.id, text: b.name, x, y, r: hitR, font: (major ? '600 12px ' : '11px ') + FONT,
                color: o.isSat ? 'rgba(210,215,230,0.85)' : major ? '#eaf0fa' : 'rgba(225,230,242,0.9)',
                prio: b.id === S.selected ? -1 : o.isSat && b.id !== 'moon' ? 60 : pri(b.id),
            });
        }

        // ---- Sun off screen: point to it from the edge ----
        if (!onScreen(sun, 0)) {
            const dx = sun[0] - W / 2, dy = sun[1] - H / 2, k = Math.min((W / 2 - 30) / Math.abs(dx || 1e-9), (H / 2 - 30) / Math.abs(dy || 1e-9));
            const x = W / 2 + dx * k, y = H / 2 + dy * k, a = Math.atan2(dy, dx);
            const r = { x: x - 26, y: y - 12, w: 52, h: 24 };
            if (free(r, occ.filter(o => o.w < 200))) {
                ctx.fillStyle = '#ffd98a'; ctx.beginPath();
                ctx.moveTo(x + Math.cos(a) * 12, y + Math.sin(a) * 12);
                ctx.lineTo(x + Math.cos(a + 2.5) * 7, y + Math.sin(a + 2.5) * 7); ctx.lineTo(x + Math.cos(a - 2.5) * 7, y + Math.sin(a - 2.5) * 7);
                ctx.closePath(); ctx.fill();
                ctx.font = legendFont; const w = ctx.measureText('Sun').width;
                text(ctx, 'Sun', x - Math.cos(a) * (14 + w / 2) - w / 2, y - Math.sin(a) * 18, '#ffd98a', legendFont);
                occ.push(r);
            }
        }

        // ---- labels ----
        items.sort((a, b) => a.prio - b.prio);
        placeLabels(ctx, items, occ);

        // ---- legend ----
        backing();
        let ly = legend.y + 2;
        const lc = 'rgba(190,205,232,0.8)';
        if (bar) {
            ctx.strokeStyle = 'rgba(215,228,250,0.9)'; ctx.lineWidth = 1.5;
            ctx.beginPath(); ctx.moveTo(legend.x + 0.5, ly + 2); ctx.lineTo(legend.x + 0.5, ly + 9); ctx.lineTo(legend.x + bar.px, ly + 9); ctx.lineTo(legend.x + bar.px, ly + 2); ctx.stroke();
            ctx.lineWidth = 1;
            text(ctx, bar.label, legend.x + 1, ly + 19, 'rgba(225,235,250,0.95)', legendFont);
            ly += 26;
        }
        lines.forEach((s, i) => {
            text(ctx, s, legend.x, ly + lineH / 2, lc, legendFont);
            if (i === arrowLine) {
                const a = Math.atan2(-xDir[1], xDir[0]), ax = legend.x + 8, ay = ly + lineH / 2, c = Math.cos(a), sn = Math.sin(a);
                ctx.strokeStyle = 'rgba(165,190,240,0.95)'; ctx.lineWidth = 1.5; ctx.beginPath();
                ctx.moveTo(ax - c * 7, ay - sn * 7); ctx.lineTo(ax + c * 7, ay + sn * 7);
                ctx.moveTo(ax + c * 7 - Math.cos(a - 0.6) * 5, ay + sn * 7 - Math.sin(a - 0.6) * 5); ctx.lineTo(ax + c * 7, ay + sn * 7);
                ctx.lineTo(ax + c * 7 - Math.cos(a + 0.6) * 5, ay + sn * 7 - Math.sin(a + 0.6) * 5); ctx.stroke(); ctx.lineWidth = 1;
            }
            ly += lineH;
        });
        S.legend = (bar ? [bar.label] : []).concat(lines);
        S.dirty = false;
    }

    // Redraw now and again once the details sheet has opened or closed, so labels move out from under it.
    function relayout() { S.dirty = true; for (const ms of [150, 500]) setTimeout(() => { S.dirty = true; }, ms); }

    function loop(now) {
        S.raf = requestAnimationFrame(loop);
        const a = S.anim;
        if (a) {
            const t = Math.min(1, (now - a.t0) / a.ms), e = t * t * (3 - 2 * t), v = S.view;
            v.scale = Math.exp(Math.log(a.from.scale) + (Math.log(a.to.scale) - Math.log(a.from.scale)) * e);
            for (const k of ['cx', 'cy', 'cz']) v[k] = a.from[k] + (a.to[k] - a.from[k]) * e;
            if (t >= 1) S.anim = null;
            S.dirty = true;
        }
        if (S.dirty) { try { draw(); } catch (e) { console.error('system draw', e); S.dirty = false; } }
    }

    // ---- input: drag turns/tilts; shift-, ctrl- or right-drag and two fingers pan; wheel/pinch zoom at the pointer ----
    function onDown(e) {
        S.canvas.setPointerCapture(e.pointerId);
        S.pointers.set(e.pointerId, { x: e.offsetX, y: e.offsetY });
        if (S.pointers.size === 1) {
            const pan = e.pointerType === 'mouse' && (e.button !== 0 || e.shiftKey || e.ctrlKey);
            S.gesture = { mode: pan ? 'pan' : 'turn', x0: e.offsetX, y0: e.offsetY, lx: e.offsetX, ly: e.offsetY, moved: false };
        } else if (S.pointers.size === 2) {
            const [a, b] = [...S.pointers.values()];
            S.gesture = { mode: 'pinch', d: Math.hypot(a.x - b.x, a.y - b.y), mx: (a.x + b.x) / 2, my: (a.y + b.y) / 2, acc: 0, moved: true };
        }
    }
    function onMove(e) {
        if (!S.pointers.has(e.pointerId)) return;
        S.pointers.set(e.pointerId, { x: e.offsetX, y: e.offsetY });
        const g = S.gesture; if (!g) return;
        if (g.mode === 'pinch') {
            if (S.pointers.size !== 2) return;
            const [a, b] = [...S.pointers.values()];
            const d = Math.hypot(a.x - b.x, a.y - b.y), mx = (a.x + b.x) / 2, my = (a.y + b.y) / 2;
            if (g.d > 0 && d > 0) zoomAt(mx, my, d / g.d);
            g.acc += Math.hypot(mx - g.mx, my - g.my);
            // While following a body a small drift of the fingers must not drop it; a deliberate drag does.
            if (!S.view.follow || g.acc > 24) panBy(mx - g.mx, my - g.my);
            g.d = d; g.mx = mx; g.my = my;
            return;
        }
        if (g.mode === 'done') return;
        if (Math.hypot(e.offsetX - g.x0, e.offsetY - g.y0) > 6) g.moved = true;
        if (!g.moved) return;
        const dx = e.offsetX - g.lx, dy = e.offsetY - g.ly; g.lx = e.offsetX; g.ly = e.offsetY;
        if (g.mode === 'pan') panBy(dx, dy);
        else { S.view.yaw += dx * 0.3; S.view.pitch = Math.max(5, Math.min(90, S.view.pitch + dy * 0.3)); S.dirty = true; }
    }
    function onUp(e) {
        const g = S.gesture; S.pointers.delete(e.pointerId);
        if (S.pointers.size) { if (g) g.mode = g.mode === 'pinch' ? 'done' : g.mode; return; }
        S.gesture = null;
        if (g && !g.moved && e.type === 'pointerup') {
            let best = null, bd = 1e9;
            for (const h of S.hits) { const d = Math.hypot(h.x - e.offsetX, h.y - e.offsetY); if (d < h.r + 14 && d < bd) { bd = d; best = h; } }
            S.selected = best ? best.real : null; relayout();
            if (S.dotnet) S.dotnet.invokeMethodAsync('OnSystemTap', best ? best.real : null).catch(() => { });
        }
    }
    function onWheel(e) { e.preventDefault(); zoomAt(e.offsetX, e.offsetY, Math.pow(0.998, e.deltaY)); }
    function onMenu(e) { e.preventDefault(); }
    function onResize() {
        const r = S.canvas.getBoundingClientRect();
        S.dpr = window.devicePixelRatio || 1; S.w = r.width; S.h = r.height;
        S.canvas.width = Math.round(r.width * S.dpr); S.canvas.height = Math.round(r.height * S.dpr); S.dirty = true;
        if (S.w && S.pendingFit != null) { const au = S.pendingFit; S.pendingFit = null; api.fitRadius(au, 0); }
    }

    const api = {
        init(id, dotnet) {
            api.dispose();
            S.canvas = document.getElementById(id); if (!S.canvas) return false;
            S.ctx = S.canvas.getContext('2d'); S.dotnet = dotnet;
            S.canvas.addEventListener('pointerdown', onDown); S.canvas.addEventListener('pointermove', onMove);
            S.canvas.addEventListener('pointerup', onUp); S.canvas.addEventListener('pointercancel', onUp);
            S.canvas.addEventListener('wheel', onWheel, { passive: false });
            S.canvas.addEventListener('contextmenu', onMenu);
            S._ro = new ResizeObserver(onResize); S._ro.observe(S.canvas); onResize();
            S.raf = requestAnimationFrame(loop);
            return true;
        },
        dispose() {
            if (S.raf) cancelAnimationFrame(S.raf); S.raf = 0;
            if (S._ro) { S._ro.disconnect(); S._ro = null; }
            if (S.canvas) {
                S.canvas.removeEventListener('pointerdown', onDown); S.canvas.removeEventListener('pointermove', onMove);
                S.canvas.removeEventListener('pointerup', onUp); S.canvas.removeEventListener('pointercancel', onUp);
                S.canvas.removeEventListener('wheel', onWheel); S.canvas.removeEventListener('contextmenu', onMenu);
            }
            S.canvas = null; S.ctx = null; S.dotnet = null; S.pointers.clear(); S.gesture = null; S.anim = null;
        },
        setFrame(f) { S.frame = f; if (f.orbits) S.orbits = f.orbits; S.dirty = true; },
        setView(v) { S.anim = null; Object.assign(S.view, v); S.dirty = true; },
        getView() { return Object.assign({}, S.view); },
        select(id) { S.selected = id || null; relayout(); },
        // Centre on the Sun and fit a circle of the given radius (AU), keeping the tilt. Glides there unless ms is 0.
        fitRadius(au, ms) {
            if (!S.w) { S.pendingFit = au; return; }
            unfollow();
            const r = S.view.compressed ? Math.sqrt(au) : au, v = S.view;
            const to = { scale: clampScale(Math.min(S.w, S.h) * 0.45 / r), cx: 0, cy: 0, cz: 0 };
            if (ms === 0) { Object.assign(v, to); S.anim = null; }
            else S.anim = { t0: performance.now(), ms: ms || 350, from: { scale: v.scale, cx: v.cx, cy: v.cy, cz: v.cz }, to };
            S.dirty = true;
        },
        getState() {
            return {
                view: api.getView(), selected: S.selected, size: [S.w, S.h], labels: S.labels, legend: S.legend,
                bodies: S.hits.map(h => ({ id: h.real, x: Math.round(h.x), y: Math.round(h.y) })),
            };
        },
    };
    window.AstroTool = window.AstroTool || {};
    window.AstroTool.system = api;
})();
