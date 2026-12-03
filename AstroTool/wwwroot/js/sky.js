// AstroTool sky renderer.
// One camera model for every view: the observer faces azimuth `az`, looks up at elevation `alt`, and sees a
// stereographic projection `fov` degrees across the shorter screen side. All-sky = alt 90, fov 180; the phone
// "window" mode drives az/alt/roll from the device's attitude. Horizon frame axes are (north, east, zenith).
// C# (AstronomyService.BuildFrame) sends J2000->horizon matrices; this file applies them, adds refraction
// (Astronomy Engine's formula), projects and draws. Positions shown in the details sheet come from C#.
(function () {
    'use strict';
    const DEG = Math.PI / 180;
    const RAD = 180 / Math.PI;
    const OBLIQUITY_J2000 = 23.4392911 * DEG;

    const S = {
        canvas: null, ctx: null, w: 0, h: 0, dpr: 1,
        view: { az: 180, alt: 35, fov: 110, roll: 0 },
        anim: null,
        opts: {
            constellations: true, bounds: false, conNames: true, grid: 'none', ecliptic: true, equator: false,
            paths: true, track: true, labels: true, daylight: true, ground: true, deep: true, refraction: true,
            archaeo: false, crosshair: false,
            limitMag: 6.5, starScale: 1,
        },
        cat: null, cons: null, frame: null, recvReal: 0,
        dotnet: null, selected: null,
        dirty: true, lastDraw: 0, raf: 0,
        hits: [], starHit: null,
        pointers: new Map(), gesture: null,
        viewCb: 0, arMode: false,
    };

    // ---------- math ----------
    function vec(raDeg, decDeg) {
        const ra = raDeg * DEG, dec = decDeg * DEG, c = Math.cos(dec);
        return [c * Math.cos(ra), c * Math.sin(ra), Math.sin(dec)];
    }
    function horVec(azDeg, altDeg) {
        const az = azDeg * DEG, alt = altDeg * DEG, c = Math.cos(alt);
        return [c * Math.cos(az), c * Math.sin(az), Math.sin(alt)];
    }
    // Astronomy Engine RefractionAngle (Refraction.Normal), degrees.
    function refraction(altDeg) {
        if (altDeg < -90 || altDeg > 90) return 0;
        let hd = altDeg < -1 ? -1 : altDeg;
        let r = (1.02 / Math.tan((hd + 10.3 / (hd + 5.11)) * DEG)) / 60;
        if (altDeg < -1) r *= (altDeg + 90) / 89;
        return r;
    }
    function refract(h) {
        if (!S.opts.refraction) return h;
        const horiz = Math.hypot(h[0], h[1]);
        if (horiz < 1e-9) return h;
        const alt = Math.atan2(h[2], horiz) * RAD;
        const a2 = (alt + refraction(alt)) * DEG;
        const k = Math.cos(a2) / horiz;
        return [h[0] * k, h[1] * k, Math.sin(a2)];
    }

    // Current J2000 -> horizon matrix, interpolated between the two C# samples.
    let M = [1, 0, 0, 0, 1, 0, 0, 0, 1];
    function simNowMs() {
        const f = S.frame;
        if (!f) return Date.now();
        return f.t + (performance.now() - S.recvReal) * f.rate;
    }
    function updateMatrix() {
        const f = S.frame;
        if (!f) return;
        let frac = (simNowMs() - f.t) / (f.dt1 * 1000);
        if (!isFinite(frac)) frac = 0;
        frac = Math.max(-0.5, Math.min(3, frac));
        for (let i = 0; i < 9; i++) M[i] = f.m0[i] + frac * (f.m1[i] - f.m0[i]);
    }
    function toHor(v) {
        const x = M[0] * v[0] + M[1] * v[1] + M[2] * v[2];
        const y = M[3] * v[0] + M[4] * v[1] + M[5] * v[2];
        const z = M[6] * v[0] + M[7] * v[1] + M[8] * v[2];
        const n = Math.hypot(x, y, z) || 1;
        return [x / n, y / n, z / n];
    }

    // ---------- camera ----------
    let cam = null;
    function setupCamera() {
        const v = S.view;
        const az = v.az * DEG, alt = v.alt * DEG;
        const f = [Math.cos(alt) * Math.cos(az), Math.cos(alt) * Math.sin(az), Math.sin(alt)];
        const r = [-Math.sin(az), Math.cos(az), 0];
        const u = [f[1] * r[2] - f[2] * r[1], f[2] * r[0] - f[0] * r[2], f[0] * r[1] - f[1] * r[0]];
        const scale = (Math.min(S.w, S.h) / 2) / (2 * Math.tan(v.fov / 4 * DEG));
        cam = { f, r, u, scale, cx: S.w / 2, cy: S.h / 2, cosR: Math.cos(v.roll * DEG), sinR: Math.sin(v.roll * DEG) };
    }
    // Horizon vector -> [x, y, cz] screen (CSS px); null when behind the viewer.
    function project(h) {
        const cz = h[0] * cam.f[0] + h[1] * cam.f[1] + h[2] * cam.f[2];
        if (cz < -0.9) return null;
        const cx = h[0] * cam.r[0] + h[1] * cam.r[1];
        const cy = h[0] * cam.u[0] + h[1] * cam.u[1] + h[2] * cam.u[2];
        const k = 2 / (1 + cz) * cam.scale;
        const X = k * cx, Y = k * cy;
        return [cam.cx + X * cam.cosR - Y * cam.sinR, cam.cy - (X * cam.sinR + Y * cam.cosR), cz];
    }
    function unproject(sx, sy) {
        let X = (sx - cam.cx), Y = -(sy - cam.cy);
        const x = X * cam.cosR + Y * cam.sinR, y = -X * cam.sinR + Y * cam.cosR;
        X = x / cam.scale; Y = y / cam.scale;
        const rho2 = X * X + Y * Y;
        const cz = (4 - rho2) / (4 + rho2);
        const cx = X * (1 + cz) / 2, cy = Y * (1 + cz) / 2;
        return [
            cx * cam.r[0] + cy * cam.u[0] + cz * cam.f[0],
            cx * cam.r[1] + cy * cam.u[1] + cz * cam.f[1],
            cy * cam.u[2] + cz * cam.f[2],
        ];
    }
    function onScreen(p, m) { m = m || 0; return p && p[0] > -m && p[0] < S.w + m && p[1] > -m && p[1] < S.h + m; }
    function pxPerDeg() { return cam.scale * DEG; } // at the centre of the view

    // ---------- appearance ----------
    function skyState() {
        const sunAlt = S.frame ? S.frame.sunAlt : -30;
        // Sky colour and the faintest naked-eye star the sky allows.
        if (!S.opts.daylight) return { color: '#03050c', limit: 99, day: 0 };
        const stops = [
            [-18, [3, 5, 12], 6.5], [-12, [8, 14, 32], 4.6], [-6, [22, 40, 78], 2.2],
            [-0.8, [58, 94, 150], -0.6], [5, [74, 128, 196], -2.5], [90, [88, 150, 220], -3.5],
        ];
        if (sunAlt <= stops[0][0]) return { color: 'rgb(3,5,12)', limit: 6.5, day: 0 };
        for (let i = 1; i < stops.length; i++) {
            if (sunAlt <= stops[i][0]) {
                const a = stops[i - 1], b = stops[i], t = (sunAlt - a[0]) / (b[0] - a[0]);
                const c = a[1].map((x, j) => Math.round(x + t * (b[1][j] - x)));
                return { color: `rgb(${c[0]},${c[1]},${c[2]})`, limit: a[2] + t * (b[2] - a[2]), day: Math.max(0, Math.min(1, (sunAlt + 6) / 6)) };
            }
        }
        return { color: 'rgb(88,150,220)', limit: -3.5, day: 1 };
    }
    function fovLimit() { return Math.min(6.6, 4.8 + 1.7 * Math.log2(Math.max(1, 100 / S.view.fov))); }
    function starRadius(mag, limit) { return Math.max(0.55, (1.1 + (limit - mag) * 0.5) * S.opts.starScale); }

    function bvColor(bv) {
        const t = [[-0.4, 155, 178, 255], [0.0, 200, 214, 255], [0.4, 246, 245, 255], [0.6, 255, 243, 230],
            [1.0, 255, 222, 182], [1.5, 255, 199, 140], [2.0, 255, 175, 100]];
        if (bv <= t[0][0]) return `rgb(${t[0][1]},${t[0][2]},${t[0][3]})`;
        for (let i = 1; i < t.length; i++) if (bv <= t[i][0]) {
            const a = t[i - 1], b = t[i], k = (bv - a[0]) / (b[0] - a[0]);
            return `rgb(${Math.round(a[1] + k * (b[1] - a[1]))},${Math.round(a[2] + k * (b[2] - a[2]))},${Math.round(a[3] + k * (b[3] - a[3]))})`;
        }
        return 'rgb(255,175,100)';
    }

    // ---------- data ----------
    function setCatalog(c) {
        const n = c.ra.length;
        const xyz = new Float32Array(n * 3);
        const colors = new Array(n);
        for (let i = 0; i < n; i++) {
            const v = vec(c.ra[i], c.dec[i]);
            xyz[i * 3] = v[0]; xyz[i * 3 + 1] = v[1]; xyz[i * 3 + 2] = v[2];
            colors[i] = bvColor(c.bv[i]);
        }
        const names = new Map();
        for (const [i, name] of c.names) names.set(i, name);
        const hipIndex = new Map();
        for (let i = 0; i < n; i++) hipIndex.set(c.hip[i], i);
        const deep = c.deep.map(d => ({
            id: d[0], name: d[1], ra: d[2], dec: d[3], v: vec(d[2], d[3]), mag: d[4], type: d[5], size: d[6] || 1,
            minor: d[7] || d[6] || 1, pa: d[8], messier: /^M\d+$/.test(d[0]),
        }));
        S.cat = { n, xyz, mag: c.mag, hip: c.hip, colors, names, hipIndex, deep, epoch: c.epoch };
        S.starHit = new Float32Array(n * 3);
        resolveConstellations();
        S.dirty = true;
    }
    async function loadConstellations() {
        try {
            const res = await fetch('data/constellations.json');
            S.consRaw = (await res.json()).constellations;
            resolveConstellations();
        } catch (e) { console.error('constellations', e); }
    }
    // Figure vertices tied to a star (third element = HIP) follow that star's position at the catalogue epoch.
    function resolveConstellations() {
        if (!S.consRaw) return;
        const starVec = p => {
            if (p.length > 2 && S.cat) {
                const i = S.cat.hipIndex.get(p[2]);
                if (i !== undefined) return [S.cat.xyz[i * 3], S.cat.xyz[i * 3 + 1], S.cat.xyz[i * 3 + 2]];
            }
            return vec(p[0], p[1]);
        };
        S.cons = S.consRaw.map(c => ({
            id: c.id, name: c.name, rank: c.rank, label: vec(c.label[0], c.label[1]),
            lines: c.lines.map(l => l.map(starVec)),
            bounds: c.bounds.map(l => l.map(p => vec(p[0], p[1]))),
        }));
        S.dirty = true;
    }
    const ECLIPTIC = [], EQUATOR = [];
    for (let i = 0; i <= 360; i += 2) {
        const l = i * DEG;
        ECLIPTIC.push([Math.cos(l), Math.sin(l) * Math.cos(OBLIQUITY_J2000), Math.sin(l) * Math.sin(OBLIQUITY_J2000)]);
        EQUATOR.push([Math.cos(l), Math.sin(l), 0]);
    }

    // ---------- drawing helpers ----------
    // Draw a polyline of horizon vectors, breaking where points are behind or jump across the screen.
    function strokeHorLine(ctx, hs, closed) {
        let prev = null, started = false;
        const maxJump = Math.max(S.w, S.h) * 0.75;
        ctx.beginPath();
        const pts = closed ? hs.concat([hs[0]]) : hs;
        for (const h of pts) {
            const p = project(h);
            if (!p) { prev = null; continue; }
            if (prev && Math.hypot(p[0] - prev[0], p[1] - prev[1]) < maxJump) ctx.lineTo(p[0], p[1]);
            else ctx.moveTo(p[0], p[1]);
            started = true; prev = p;
        }
        if (started) ctx.stroke();
    }
    function eqLine(vs) { return vs.map(v => refract(toHor(v))); }

    const labelBoxes = [];
    function placeLabel(ctx, text, x, y, r, color, font, force) {
        ctx.font = font;
        const w = ctx.measureText(text).width, h = 12;
        const cands = [[x + r + 4, y + 4], [x - r - 4 - w, y + 4], [x - w / 2, y - r - 5], [x - w / 2, y + r + 13]];
        for (const [lx, ly] of cands) {
            const box = [lx - 2, ly - h, lx + w + 2, ly + 3];
            if (box[0] < 0 || box[2] > S.w || box[1] < 0 || box[3] > S.h) continue;
            if (!force && labelBoxes.some(b => b[0] < box[2] && box[0] < b[2] && b[1] < box[3] && box[1] < b[3])) continue;
            labelBoxes.push(box);
            ctx.fillStyle = color;
            ctx.fillText(text, lx, ly);
            return true;
        }
        return false;
    }

    // ---------- main render ----------
    function draw() {
        const ctx = S.ctx;
        if (!ctx || !S.w) return;
        updateMatrix();
        setupCamera();
        S.hits = [];
        labelBoxes.length = 0;
        const sky = skyState();
        const limit = Math.min(sky.limit, fovLimit(), S.opts.limitMag);
        const f = S.frame;

        ctx.setTransform(S.dpr, 0, 0, S.dpr, 0, 0);
        ctx.fillStyle = sky.color;
        ctx.fillRect(0, 0, S.w, S.h);
        const nightInk = sky.day > 0.5 ? 'rgba(235,242,255,0.28)' : null;

        drawGrid(ctx);
        if (S.cons && S.opts.bounds) {
            ctx.strokeStyle = 'rgba(120,140,200,0.25)'; ctx.lineWidth = 0.7; ctx.setLineDash([3, 4]);
            for (const c of S.cons) for (const ring of c.bounds) strokeHorLine(ctx, eqLine(ring), true);
            ctx.setLineDash([]);
        }
        if (S.cons && S.opts.constellations) {
            ctx.strokeStyle = nightInk || 'rgba(110,150,230,0.45)'; ctx.lineWidth = 1;
            for (const c of S.cons) for (const l of c.lines) strokeHorLine(ctx, eqLine(l), false);
        }
        if (S.opts.equator) {
            ctx.strokeStyle = 'rgba(120,200,255,0.45)'; ctx.lineWidth = 1; ctx.setLineDash([6, 5]);
            strokeHorLine(ctx, eqLine(EQUATOR), false); ctx.setLineDash([]);
        }
        if (S.opts.ecliptic) {
            ctx.strokeStyle = 'rgba(255,196,90,0.55)'; ctx.lineWidth = 1.1; ctx.setLineDash([8, 5]);
            strokeHorLine(ctx, eqLine(ECLIPTIC), false); ctx.setLineDash([]);
        }
        if (S.cons && S.opts.conNames && S.view.fov < 170) {
            ctx.font = '600 10px system-ui, sans-serif';
            ctx.fillStyle = 'rgba(140,170,230,0.6)';
            for (const c of S.cons) {
                if (S.view.fov > 120 && c.rank > 1) continue;
                const p = project(refract(toHor(c.label)));
                if (!onScreen(p) || p[2] < 0.05) continue;
                const t = c.name.toUpperCase();
                const w = ctx.measureText(t).width;
                ctx.fillText(t, p[0] - w / 2, p[1]);
                labelBoxes.push([p[0] - w / 2 - 2, p[1] - 10, p[0] + w / 2 + 2, p[1] + 3]);
            }
        }
        if (S.cat && S.opts.deep) drawDeepSky(ctx, limit);
        if (S.cat) drawStars(ctx, limit);
        if (f && S.opts.archaeo && f.archaeo) drawArchaeo(ctx, f.archaeo);
        if (f && S.opts.paths) drawDailyPaths(ctx, f);
        if (f && S.opts.track && f.track) drawTrack(ctx, f.track);
        if (f) drawBodies(ctx, f, sky);
        if (S.opts.ground) drawGround(ctx);
        if (S.opts.ground && f && f.horizon) drawTerrain(ctx, f.horizon);
        drawCardinals(ctx);
        drawSelection(ctx);
        if (S.opts.crosshair) drawCrosshair(ctx);
        S.lastDraw = performance.now();
        S.dirty = false;
    }

    function drawGrid(ctx) {
        const g = S.opts.grid;
        if (g === 'altaz') {
            ctx.strokeStyle = 'rgba(90,200,140,0.28)'; ctx.lineWidth = 0.8;
            for (let alt = -60; alt <= 80; alt += 10) {
                const pts = []; for (let az = 0; az <= 360; az += 3) pts.push(horVec(az, alt));
                strokeHorLine(ctx, pts, false);
            }
            for (let az = 0; az < 360; az += 15) {
                const pts = []; for (let alt = -88; alt <= 88; alt += 2) pts.push(horVec(az, alt));
                strokeHorLine(ctx, pts, false);
            }
        } else if (g === 'eq') {
            ctx.strokeStyle = 'rgba(90,160,255,0.28)'; ctx.lineWidth = 0.8;
            for (let dec = -80; dec <= 80; dec += 10) {
                const pts = []; for (let ra = 0; ra <= 360; ra += 3) pts.push(vec(ra, dec));
                strokeHorLine(ctx, eqLine(pts), false);
            }
            for (let ra = 0; ra < 360; ra += 15) {
                const pts = []; for (let dec = -88; dec <= 88; dec += 2) pts.push(vec(ra, dec));
                strokeHorLine(ctx, eqLine(pts), false);
            }
        }
    }

    function drawStars(ctx, limit) {
        const c = S.cat, xyz = c.xyz, hit = S.starHit;
        let shown = 0;
        const labelLimit = S.opts.labels ? Math.min(limit - 1.2, 1.0 + 1.6 * Math.log2(Math.max(1, 120 / S.view.fov))) : -99;
        const v = [0, 0, 0];
        for (let i = 0; i < c.n; i++) {
            const mag = c.mag[i];
            if (mag > limit) break; // brightest first
            v[0] = xyz[i * 3]; v[1] = xyz[i * 3 + 1]; v[2] = xyz[i * 3 + 2];
            const p = project(refract(toHor(v)));
            hit[i * 3 + 2] = 0;
            if (!onScreen(p, 4)) continue;
            const r = starRadius(mag, limit);
            const alpha = Math.max(0.25, Math.min(1, (limit - mag + 0.6) / 1.4));
            ctx.globalAlpha = alpha;
            ctx.fillStyle = c.colors[i];
            if (r < 1.1) ctx.fillRect(p[0] - r, p[1] - r, r * 2, r * 2);
            else { ctx.beginPath(); ctx.arc(p[0], p[1], r, 0, 2 * Math.PI); ctx.fill(); }
            hit[i * 3] = p[0]; hit[i * 3 + 1] = p[1]; hit[i * 3 + 2] = r + 1;
            shown = i + 1;
            if (mag < labelLimit) {
                const name = c.names.get(i);
                if (name) { ctx.globalAlpha = 1; placeLabel(ctx, name, p[0], p[1], r, 'rgba(225,230,245,0.78)', '11px system-ui, sans-serif'); }
            }
        }
        ctx.globalAlpha = 1;
        S.starShown = shown;
    }

    function drawDeepSky(ctx, limit) {
        const fov = S.view.fov, ppd = pxPerDeg();
        // Messier and naked-eye objects always; fainter NGC/IC objects as the view narrows.
        const ngcLimit = fov > 60 ? 6 : fov > 30 ? 8.5 : fov > 12 ? 10.5 : 13;
        for (const d of S.cat.deep) {
            if (!d.messier && d.mag > ngcLimit) continue;
            if (d.messier && fov > 70 && d.mag > 5.5) continue;
            if (d.mag > limit + 4) continue;
            const h = refract(toHor(d.v));
            const p = project(h);
            if (!onScreen(p, 30)) continue;
            const rMaj = Math.max(3.5, Math.min(300, d.size / 60 * ppd / 2));
            const rMin = Math.max(2.5, Math.min(300, d.minor / 60 * ppd / 2));
            ctx.strokeStyle = d.messier ? 'rgba(150,200,255,0.75)' : 'rgba(150,190,240,0.5)'; ctx.lineWidth = 1;
            ctx.beginPath();
            if (d.type === 'g' || d.type === 's' || d.type === 'e' || d.type === 'i') {
                // Orient by position angle: north through east, measured on screen from the local north direction.
                let rot = 0;
                if (d.pa >= 0) {
                    const pn = project(refract(toHor(vec(d.ra, Math.min(89.9, d.dec + 0.05)))));
                    const pe = project(refract(toHor(vec(d.ra + 0.05 / Math.max(0.05, Math.cos(d.dec * DEG)), d.dec))));
                    if (pn && pe) {
                        const an = Math.atan2(pn[1] - p[1], pn[0] - p[0]), ae = Math.atan2(pe[1] - p[1], pe[0] - p[0]);
                        const pa = d.pa * DEG;
                        rot = Math.atan2(Math.cos(pa) * Math.sin(an) + Math.sin(pa) * Math.sin(ae), Math.cos(pa) * Math.cos(an) + Math.sin(pa) * Math.cos(ae));
                    }
                }
                ctx.ellipse(p[0], p[1], rMaj, Math.min(rMaj, rMin), rot, 0, 2 * Math.PI);
            }
            else if (d.type === 'oc' || d.type === 'pos' || d.type === 'as') { ctx.setLineDash([2, 2]); ctx.arc(p[0], p[1], rMaj, 0, 2 * Math.PI); }
            else if (d.type === 'gc') { ctx.arc(p[0], p[1], rMaj, 0, 2 * Math.PI); ctx.moveTo(p[0] - rMaj, p[1]); ctx.lineTo(p[0] + rMaj, p[1]); ctx.moveTo(p[0], p[1] - rMaj); ctx.lineTo(p[0], p[1] + rMaj); }
            else if (d.type === 'pn') { ctx.arc(p[0], p[1], rMaj, 0, 2 * Math.PI); ctx.moveTo(p[0] + rMaj + 3, p[1]); ctx.arc(p[0], p[1], rMaj + 3, 0, 2 * Math.PI); }
            else ctx.rect(p[0] - rMaj, p[1] - rMin, rMaj * 2, rMin * 2);
            ctx.stroke(); ctx.setLineDash([]);
            const label = d.name ? `${d.id} ${d.name}` : d.id;
            S.hits.push({ id: d.id, name: label, x: p[0], y: p[1], r: rMaj + 2, pri: 4 });
            if (S.opts.labels && (fov < 45 || d.mag < 4.5))
                placeLabel(ctx, label, p[0], p[1], rMaj, d.messier ? 'rgba(160,205,255,0.85)' : 'rgba(150,185,230,0.7)', '10px system-ui, sans-serif');
        }
    }

    function drawDailyPaths(ctx, f) {
        for (const path of f.paths) {
            const isSun = path.id === 'sun';
            const pts = [];
            for (let i = 0; i < path.pts.length; i += 2) pts.push(refract(horVec(path.pts[i], path.pts[i + 1])));
            ctx.strokeStyle = isSun ? 'rgba(255,210,90,0.55)' : 'rgba(210,215,235,0.45)';
            ctx.lineWidth = 1.2; ctx.setLineDash(isSun ? [] : [4, 4]);
            strokeHorLine(ctx, pts, false);
            ctx.setLineDash([]);
            const every = S.view.fov > 120 ? 3 : S.view.fov > 60 ? 2 : 1;
            ctx.fillStyle = ctx.strokeStyle;
            for (let k = 0; k < path.ticks.length; k++) {
                const t = path.ticks[k];
                const p = project(pts[t.i]);
                if (!onScreen(p) || path.pts[t.i * 2 + 1] < -2) continue;
                ctx.beginPath(); ctx.arc(p[0], p[1], 2, 0, 2 * Math.PI); ctx.fill();
                if (S.opts.labels && k % every === 0) placeLabel(ctx, t.label, p[0], p[1], 2, isSun ? 'rgba(255,215,120,0.85)' : 'rgba(215,220,240,0.75)', '10px system-ui, sans-serif');
            }
        }
    }

    // Declination lines (ArchaeoLines style): solstices, equinox, cross-quarters (gold), lunar standstills (silver),
    // labelled with their azimuth where they meet the horizon.
    function drawArchaeo(ctx, lines) {
        for (const line of lines) {
            const moon = line.frame === 'hor-moon';
            const pts = [];
            for (let i = 0; i < line.pts.length; i += 2) pts.push(refract(horVec(line.pts[i], line.pts[i + 1])));
            ctx.strokeStyle = moon ? 'rgba(200,210,235,0.75)' : 'rgba(255,190,70,0.8)';
            ctx.lineWidth = 1.3; ctx.setLineDash(moon ? [2, 4] : [7, 4]);
            strokeHorLine(ctx, pts, false); ctx.setLineDash([]);
            for (const t of line.ticks) {
                const p = project(pts[t.i]);
                if (!onScreen(p)) continue;
                ctx.fillStyle = ctx.strokeStyle;
                ctx.beginPath(); ctx.arc(p[0], p[1], 2.5, 0, 2 * Math.PI); ctx.fill();
                if (S.opts.labels && S.view.fov < 150) placeLabel(ctx, t.label, p[0], p[1] - 10, 3, moon ? 'rgba(215,222,240,0.9)' : 'rgba(255,205,110,0.95)', '10px system-ui, sans-serif', false);
            }
        }
    }

    function drawCrosshair(ctx) {
        const x = cam.cx, y = cam.cy;
        ctx.strokeStyle = 'rgba(127,212,255,0.85)'; ctx.lineWidth = 1;
        ctx.beginPath();
        ctx.moveTo(x - 14, y); ctx.lineTo(x - 4, y); ctx.moveTo(x + 4, y); ctx.lineTo(x + 14, y);
        ctx.moveTo(x, y - 14); ctx.lineTo(x, y - 4); ctx.moveTo(x, y + 4); ctx.lineTo(x, y + 14);
        ctx.stroke();
    }

    function drawTrack(ctx, track) {
        const pts = [];
        for (let i = 0; i < track.pts.length; i += 2) pts.push(refract(toHor(vec(track.pts[i], track.pts[i + 1]))));
        ctx.strokeStyle = 'rgba(255,140,200,0.6)'; ctx.lineWidth = 1.2; ctx.setLineDash([2, 3]);
        strokeHorLine(ctx, pts, false); ctx.setLineDash([]);
        ctx.fillStyle = 'rgba(255,160,210,0.85)';
        for (const t of track.ticks) {
            const p = project(pts[t.i]);
            if (!onScreen(p)) continue;
            ctx.beginPath(); ctx.arc(p[0], p[1], 2.2, 0, 2 * Math.PI); ctx.fill();
            if (S.opts.labels) placeLabel(ctx, t.label, p[0], p[1], 2, 'rgba(255,170,215,0.85)', '10px system-ui, sans-serif');
        }
    }

    function drawPhased(ctx, x, y, r, illum, sunAngle, lit, dark) {
        ctx.fillStyle = dark; ctx.beginPath(); ctx.arc(x, y, r, 0, 2 * Math.PI); ctx.fill();
        ctx.save(); ctx.translate(x, y); ctx.rotate(sunAngle);
        const k = 2 * illum - 1;
        ctx.fillStyle = lit; ctx.beginPath();
        ctx.arc(0, 0, r, -Math.PI / 2, Math.PI / 2, false);
        ctx.ellipse(0, 0, Math.max(0.01, Math.abs(k) * r), r, 0, Math.PI / 2, 3 * Math.PI / 2, k < 0);
        ctx.fill(); ctx.restore();
    }

    function drawBodies(ctx, f, sky) {
        const ppd = pxPerDeg();
        const hor = {};
        for (const b of f.bodies) hor[b.id] = toHor(b.v);
        const sunH = hor.sun;
        const jup = f.bodies.find(b => b.id === 'jupiter');
        const jupP = jup ? project(refract(hor.jupiter)) : null;
        const jupR = jup ? Math.max(2, jup.diamDeg / 2 * ppd) : 0;
        // Draw far-to-near so the Moon covers planets behind it.
        const order = f.bodies.slice().sort((a, b) => (a.kind === 'moon') - (b.kind === 'moon') || (a.kind === 'sun') - (b.kind === 'sun'));
        for (const b of order) {
            const h = refract(hor[b.id]);
            const p = project(h);
            if (!onScreen(p, 30)) continue;
            const trueR = b.diamDeg / 2 * ppd;
            let r, pri = 2;
            if (b.kind === 'sun') { r = Math.max(7, trueR); pri = 1; }
            else if (b.kind === 'moon') { r = Math.max(6, trueR); pri = 1; }
            else if (b.kind === 'satellite') {
                if (!jupP || Math.hypot(p[0] - jupP[0], p[1] - jupP[1]) < jupR + 3) continue; // hidden in Jupiter's glare at this scale
                r = Math.max(1.2, trueR); pri = 3;
            } else {
                if (sky.day > 0.5 && b.mag > -3.5 && b.mag > sky.limit) continue;
                r = Math.max(starRadius(b.mag, 6) * 0.9, trueR);
            }
            if (b.kind === 'sun') {
                const g = ctx.createRadialGradient(p[0], p[1], r * 0.5, p[0], p[1], r * 4);
                g.addColorStop(0, 'rgba(255,240,180,0.6)'); g.addColorStop(1, 'rgba(255,240,180,0)');
                ctx.fillStyle = g; ctx.beginPath(); ctx.arc(p[0], p[1], r * 4, 0, 2 * Math.PI); ctx.fill();
                ctx.fillStyle = '#fff6cf'; ctx.beginPath(); ctx.arc(p[0], p[1], r, 0, 2 * Math.PI); ctx.fill();
            } else if (b.kind === 'moon' || (r > 5 && b.illum < 0.995)) {
                const h0 = hor[b.id];
                const q = [h0[0] + 0.02 * (sunH[0] - h0[0]), h0[1] + 0.02 * (sunH[1] - h0[1]), h0[2] + 0.02 * (sunH[2] - h0[2])];
                const pq = project(refract(q));
                const ang = pq ? Math.atan2(pq[1] - p[1], pq[0] - p[0]) : 0;
                drawPhased(ctx, p[0], p[1], r, b.illum, ang, b.kind === 'moon' ? '#efeee6' : b.color, b.kind === 'moon' ? '#30323a' : 'rgba(40,40,46,0.9)');
            } else {
                ctx.fillStyle = b.color; ctx.beginPath(); ctx.arc(p[0], p[1], r, 0, 2 * Math.PI); ctx.fill();
            }
            S.hits.push({ id: b.id, name: b.name, x: p[0], y: p[1], r: r + 2, pri });
            if (S.opts.labels) {
                const show = b.kind !== 'satellite' || S.view.fov < 4;
                if (show) placeLabel(ctx, b.name, p[0], p[1], r, b.kind === 'sun' ? '#ffe9a0' : '#f3f0e6', '600 12px system-ui, sans-serif', b.kind !== 'satellite');
            }
        }
    }

    function drawGround(ctx) {
        // The horizon is a great circle; its stereographic image is a circle (or a line when we look level).
        const alt = S.view.alt * DEG;
        const sinA = Math.sin(alt), cosA = Math.cos(alt);
        ctx.save();
        ctx.translate(cam.cx, cam.cy);
        ctx.rotate(-S.view.roll * DEG);
        const sc = cam.scale;
        const R = 2 / Math.abs(sinA || 1e-9) * sc;
        const cY = -(2 * cosA / (sinA || 1e-9)) * sc; // screen y grows downward
        const big = Math.hypot(S.w, S.h) * 2;
        const ground = 'rgba(16,20,14,0.94)';
        ctx.beginPath();
        if (R > 50000 || Math.abs(sinA) < 1e-6) {
            const y0 = sinA > 0 ? cY + R : sinA < 0 ? cY - R : 0;
            ctx.rect(-big, y0, 2 * big, big);
            ctx.fillStyle = ground; ctx.fill();
            ctx.beginPath(); ctx.moveTo(-big, y0); ctx.lineTo(big, y0);
        } else if (sinA > 0) {
            ctx.rect(-big, -big, 2 * big, 2 * big);
            ctx.arc(0, cY, R, 0, 2 * Math.PI, true);
            ctx.fillStyle = ground; ctx.fill('evenodd');
            ctx.beginPath(); ctx.arc(0, cY, R, 0, 2 * Math.PI);
        } else {
            ctx.arc(0, cY, R, 0, 2 * Math.PI);
            ctx.fillStyle = ground; ctx.fill();
            ctx.beginPath(); ctx.arc(0, cY, R, 0, 2 * Math.PI);
        }
        ctx.strokeStyle = 'rgba(140,170,120,0.8)'; ctx.lineWidth = 1.2; ctx.stroke();
        ctx.restore();
    }

    // Measured horizon (apparent altitudes): fill between the skyline and the astronomical horizon, then outline it.
    function drawTerrain(ctx, prof) {
        ctx.fillStyle = 'rgba(16,20,14,0.94)';
        const line = [];
        for (let i = 0; i + 3 < prof.length; i += 2) {
            const a1 = prof[i], h1 = prof[i + 1], a2 = prof[i + 2], h2 = prof[i + 3];
            line.push(horVec(a1, h1));
            if (h1 <= 0 && h2 <= 0) continue;
            const q = [horVec(a1, Math.max(h1, 0)), horVec(a2, Math.max(h2, 0)), horVec(a2, 0), horVec(a1, 0)].map(project);
            if (q.some(p => !p)) continue;
            ctx.beginPath(); ctx.moveTo(q[0][0], q[0][1]);
            for (let k = 1; k < 4; k++) ctx.lineTo(q[k][0], q[k][1]);
            ctx.closePath(); ctx.fill();
        }
        ctx.strokeStyle = 'rgba(190,210,150,0.9)'; ctx.lineWidth = 1.4;
        strokeHorLine(ctx, line, false);
    }

    function drawCardinals(ctx) {
        const names = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'];
        ctx.font = '700 13px system-ui, sans-serif';
        for (let i = 0; i < 8; i++) {
            const p = project(horVec(i * 45, 0));
            if (!onScreen(p, -2) || p[2] < -0.5) continue;
            const t = names[i];
            const w = ctx.measureText(t).width;
            ctx.fillStyle = i % 2 === 0 ? '#ffb35c' : 'rgba(255,190,120,0.7)';
            ctx.fillText(t, p[0] - w / 2, p[1] + 16);
        }
    }

    function selectedScreenPos() {
        const id = S.selected;
        if (!id) return null;
        const h = S.hits.find(x => x.id === id);
        if (h) return [h.x, h.y, h.r];
        if (id.startsWith('hip:') && S.cat) {
            const i = S.cat.hipIndex.get(+id.slice(4));
            if (i === undefined) return null;
            const v = [S.cat.xyz[i * 3], S.cat.xyz[i * 3 + 1], S.cat.xyz[i * 3 + 2]];
            const p = project(refract(toHor(v)));
            return p ? [p[0], p[1], 4] : null;
        }
        return null;
    }
    function drawSelection(ctx) {
        const s = selectedScreenPos();
        if (!s || !onScreen(s, 20)) return;
        const r = Math.max(10, s[2] + 6);
        ctx.strokeStyle = '#7fd4ff'; ctx.lineWidth = 2;
        for (let k = 0; k < 4; k++) {
            ctx.beginPath(); ctx.arc(s[0], s[1], r, k * Math.PI / 2 + 0.25, (k + 1) * Math.PI / 2 - 0.25); ctx.stroke();
        }
    }

    // ---------- hit testing ----------
    function hitTest(x, y) {
        let best = null, bestScore = 1e9;
        const tol = 22;
        for (const h of S.hits) {
            const d = Math.hypot(h.x - x, h.y - y) - h.r;
            if (d > tol) continue;
            const score = Math.max(d, 0) + h.pri * 3;
            if (score < bestScore) { bestScore = score; best = h.id; }
        }
        if (S.cat) {
            const hit = S.starHit;
            for (let i = 0; i < S.starShown; i++) {
                if (hit[i * 3 + 2] === 0) continue;
                const d = Math.hypot(hit[i * 3] - x, hit[i * 3 + 1] - y) - hit[i * 3 + 2];
                if (d > tol) continue;
                const score = Math.max(d, 0) + 6 + S.cat.mag[i] * 0.8;
                if (score < bestScore) { bestScore = score; best = 'hip:' + S.cat.hip[i]; }
            }
        }
        return best;
    }

    // ---------- interaction ----------
    function clampView() {
        const v = S.view;
        v.fov = Math.max(0.3, Math.min(200, v.fov));
        v.alt = Math.max(-90, Math.min(90, v.alt));
        v.az = ((v.az % 360) + 360) % 360;
    }
    function notifyView() {
        if (!S.dotnet) return;
        const now = performance.now();
        if (now - S.viewCb < 150) return;
        S.viewCb = now;
        S.dotnet.invokeMethodAsync('OnSkyView', S.view.az, S.view.alt, S.view.fov).catch(() => { });
    }
    function onPointerDown(e) {
        S.canvas.setPointerCapture(e.pointerId);
        S.pointers.set(e.pointerId, { x: e.offsetX, y: e.offsetY });
        S.anim = null;
        if (S.pointers.size === 1) S.gesture = { x0: e.offsetX, y0: e.offsetY, t0: performance.now(), moved: false, lastX: e.offsetX, lastY: e.offsetY };
        else if (S.pointers.size === 2) {
            const [a, b] = [...S.pointers.values()];
            S.gesture = { pinch: Math.hypot(a.x - b.x, a.y - b.y), fov0: S.view.fov, moved: true };
        }
    }
    function onPointerMove(e) {
        if (!S.pointers.has(e.pointerId)) return;
        S.pointers.set(e.pointerId, { x: e.offsetX, y: e.offsetY });
        const g = S.gesture;
        if (!g) return;
        if (g.pinch && S.pointers.size === 2) {
            const [a, b] = [...S.pointers.values()];
            const d = Math.hypot(a.x - b.x, a.y - b.y);
            if (d > 10) { S.view.fov = g.fov0 * g.pinch / d; clampView(); S.dirty = true; notifyView(); }
            return;
        }
        if (S.arMode) return;
        const dx = e.offsetX - g.lastX, dy = e.offsetY - g.lastY;
        if (Math.hypot(e.offsetX - g.x0, e.offsetY - g.y0) > 6) g.moved = true;
        if (!g.moved) return;
        g.lastX = e.offsetX; g.lastY = e.offsetY;
        const degPerPx = 1 / pxPerDeg();
        S.view.az -= dx * degPerPx / Math.max(Math.cos(S.view.alt * DEG), 0.25);
        S.view.alt += dy * degPerPx;
        clampView(); S.dirty = true; notifyView();
    }
    function onPointerUp(e) {
        const g = S.gesture;
        S.pointers.delete(e.pointerId);
        if (S.pointers.size > 0) { if (S.pointers.size === 1) { const p = [...S.pointers.values()][0]; S.gesture = { x0: p.x, y0: p.y, lastX: p.x, lastY: p.y, moved: true }; } return; }
        S.gesture = null;
        if (g && !g.moved && !g.pinch && performance.now() - g.t0 < 600) {
            const id = hitTest(e.offsetX, e.offsetY);
            tapped(id);
        }
    }
    function tapped(id) {
        S.selected = id;
        S.dirty = true;
        if (S.dotnet) S.dotnet.invokeMethodAsync('OnSkyTap', id).catch(err => console.error(err));
    }
    function onWheel(e) {
        e.preventDefault();
        S.anim = null;
        const factor = Math.pow(1.0015, e.deltaY);
        S.view.fov *= factor; clampView(); S.dirty = true; notifyView();
    }
    function onResize() {
        if (!S.canvas) return;
        const r = S.canvas.getBoundingClientRect();
        S.dpr = window.devicePixelRatio || 1;
        S.w = r.width; S.h = r.height;
        S.canvas.width = Math.round(r.width * S.dpr);
        S.canvas.height = Math.round(r.height * S.dpr);
        S.dirty = true;
    }

    function loop() {
        S.raf = requestAnimationFrame(loop);
        const now = performance.now();
        if (S.anim) {
            const a = S.anim, t = Math.min(1, (now - a.t0) / a.ms), e = t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2;
            let daz = ((a.to.az - a.from.az + 540) % 360) - 180;
            S.view.az = a.from.az + daz * e;
            S.view.alt = a.from.alt + (a.to.alt - a.from.alt) * e;
            S.view.fov = a.from.fov * Math.pow(a.to.fov / a.from.fov, e);
            clampView(); S.dirty = true;
            if (t >= 1) { S.anim = null; notifyView(); }
        }
        const rate = S.frame ? Math.abs(S.frame.rate) : 0;
        // Redraw when something changed, or as the sky turns: often when time runs fast or the view is zoomed in.
        const interval = rate === 0 ? 1e9 : rate > 30 || S.view.fov < 5 ? 33 : 500;
        if (S.dirty || now - S.lastDraw > interval) {
            try { draw(); } catch (err) { console.error('sky draw', err); S.dirty = false; }
        }
    }

    // ---------- public API ----------
    const api = {
        init(canvasId, dotnetRef, opts) {
            api.dispose();
            S.canvas = document.getElementById(canvasId);
            if (!S.canvas) return false;
            S.ctx = S.canvas.getContext('2d');
            S.dotnet = dotnetRef;
            if (opts) Object.assign(S.opts, opts);
            S.canvas.addEventListener('pointerdown', onPointerDown);
            S.canvas.addEventListener('pointermove', onPointerMove);
            S.canvas.addEventListener('pointerup', onPointerUp);
            S.canvas.addEventListener('pointercancel', onPointerUp);
            S.canvas.addEventListener('wheel', onWheel, { passive: false });
            S._ro = new ResizeObserver(onResize); S._ro.observe(S.canvas);
            onResize();
            if (!S.consRaw) loadConstellations();
            S.raf = requestAnimationFrame(loop);
            return true;
        },
        dispose() {
            if (S.raf) cancelAnimationFrame(S.raf);
            S.raf = 0;
            if (S._ro) { S._ro.disconnect(); S._ro = null; }
            if (S.canvas) {
                S.canvas.removeEventListener('pointerdown', onPointerDown);
                S.canvas.removeEventListener('pointermove', onPointerMove);
                S.canvas.removeEventListener('pointerup', onPointerUp);
                S.canvas.removeEventListener('pointercancel', onPointerUp);
                S.canvas.removeEventListener('wheel', onWheel);
            }
            S.canvas = null; S.ctx = null; S.dotnet = null; S.pointers.clear();
        },
        hasCatalog() { return !!S.cat; },
        catalogEpoch() { return S.cat ? S.cat.epoch : null; },
        setCatalog,
        setFrame(f) { S.frame = f; S.recvReal = performance.now(); S.dirty = true; },
        setOptions(o) { Object.assign(S.opts, o); S.dirty = true; },
        getOptions() { return Object.assign({}, S.opts); },
        setView(v, ms) {
            const to = Object.assign({}, S.view, v);
            if (ms) S.anim = { from: Object.assign({}, S.view), to, t0: performance.now(), ms };
            else { S.view = to; clampView(); notifyView(); }
            S.dirty = true;
        },
        getView() { return Object.assign({}, S.view); },
        setArMode(on) { S.arMode = !!on; if (!on) S.view.roll = 0; S.dirty = true; },
        // Device attitude for window mode: where the back camera points, and screen roll (degrees).
        setAttitude(az, alt, roll) { S.view.az = az; S.view.alt = alt; S.view.roll = roll || 0; clampView(); S.dirty = true; },
        select(id) { S.selected = id || null; S.dirty = true; },
        // Turn the view to an object (keeps the zoom unless fov is given). Returns false if unknown.
        centerOn(id, fov, ms) {
            const h = api.horizonOf(id);
            if (!h) return false;
            const az = Math.atan2(h[1], h[0]) * RAD, alt = Math.asin(h[2]) * RAD;
            api.setView({ az: (az + 360) % 360, alt, fov: fov || S.view.fov }, ms === undefined ? 600 : ms);
            return true;
        },
        horizonOf(id) {
            if (!id) return null;
            updateMatrix();
            if (S.frame) { const b = S.frame.bodies.find(x => x.id === id); if (b) return refract(toHor(b.v)); }
            if (S.cat && id.startsWith('hip:')) {
                const i = S.cat.hipIndex.get(+id.slice(4));
                if (i !== undefined) return refract(toHor([S.cat.xyz[i * 3], S.cat.xyz[i * 3 + 1], S.cat.xyz[i * 3 + 2]]));
            }
            if (S.cat) { const d = S.cat.deep.find(x => x.id === id); if (d) return refract(toHor(d.v)); }
            return null;
        },
        // Screen position (CSS px) of an object if drawn: for QA scripts and tutorials.
        screenOf(id) {
            const h = api.horizonOf(id);
            if (!h || !cam) return null;
            const p = project(h);
            return onScreen(p) ? { x: p[0], y: p[1] } : null;
        },
        tapAt(x, y) { const id = hitTest(x, y); tapped(id); return id; },
        getState() {
            return {
                view: api.getView(), opts: api.getOptions(), selected: S.selected, size: [S.w, S.h],
                hasCatalog: !!S.cat, hasConstellations: !!S.cons, frameT: S.frame ? S.frame.t : null,
                starsDrawn: S.starShown || 0,
                objects: S.hits.filter(h => h.pri <= 3).map(h => ({ id: h.id, name: h.name, x: Math.round(h.x), y: Math.round(h.y) })),
            };
        },
        redraw() { S.dirty = true; },
    };

    window.AstroTool = window.AstroTool || {};
    window.AstroTool.sky = api;

    // Goal-based UI actions (QA scripts, tutorials): see AstroTool/Services/UiActions.cs.
    window.AstroTool.actions = {
        _ref: null,
        register(ref) { this._ref = ref; },
        async run(name, args) {
            if (!this._ref) throw new Error('actions not ready');
            return JSON.parse(await this._ref.invokeMethodAsync('Run', name, args ? JSON.stringify(args) : null));
        },
    };
})();
