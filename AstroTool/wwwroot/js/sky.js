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
            constellations: false, bounds: false, conNames: false, grid: 'none', ecliptic: true, equator: false,
            paths: true, track: true, labels: true, daylight: false, ground: true, deep: true, milkyWay: true,
            refraction: true,
            archaeo: false, crosshair: false,
            limitMag: 6.5, starScale: 1,
            // Settings › Display: labels' size (1, 1.15, 1.3) and the colour-blind-safe line colours (INKS below).
            textScale: 1, colorSafe: false,
            // "Your sky": show only what an eye under this sky would see (nelm = faintest star at the zenith), plus
            // `reach` magnitudes more for binoculars or a telescope, marked as rings. inkAlpha and terrainAlpha fade
            // labels and lines, and the skyline, without touching the stars.
            skyMatch: false, nelm: 6.0, reach: 0, inkAlpha: 1, terrainAlpha: 1,
            perf: false, // Settings › Record performance: time each draw; the page collects a summary every 10 s
            // Moonlight: the Moon, when up, brightens the sky and hides the faint stars and the Milky Way.
            moonlight: true,
            // Field of view of an instrument (Settings › Instruments): a circle fovW degrees across, or a camera
            // frame fovW x fovH degrees turned fovRot degrees from level; at the view centre, or on the selected
            // object when fovOnSelected is set. fovName is the text written beside it.
            fov: false, fovW: 0, fovH: 0, fovRot: 0, fovName: '', fovOnSelected: false,
            // Famous deep looks (optional, off by default): where the famous deep pictures were taken (setDeepLooks).
            deepLooks: false,
            // ΔT uncertainty (Layers): draw frame.smear, the Moon's, Sun's and planets' places for ΔT ± σ before 1000 CE.
            deltaTArcs: true,
        },
        cat: null, cons: null, frame: null, recvReal: 0,
        dotnet: null, selected: null,
        dirty: true, lastDraw: 0, raf: 0,
        hits: [], starHit: null,
        pointers: new Map(), gesture: null,
        viewCb: 0, arMode: false, sizeK: 1,
        // Live sky: `mirror` = phone flat on a table (chart seen from above, so each object lies in its real compass
        // direction from the centre); `camMode` = camera picture behind a transparent sky drawn at the lens's scale.
        mirror: false, chart: false, tableFov: 0, camMode: false, camFovLong: 0, camScale: 1, video: null, stream: null,
        matching: false,
        trace: null,        // skyline trace (W35): runs of horizontal vectors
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
    // Same as the engine's RefractionAngle (Refraction.Normal): Saemundsson above -1 deg true altitude; below it the
    // inverse of Bennett's apparent-altitude formula (as Archaeo.RefractionForTrue), joined at -1 deg, tapered to 0 at
    // the nadir. Keeps lines and bodies over a low skyline where the Sightline panel puts them.
    function bennettInverse(t) {
        let r = 0;
        for (let i = 0; i < 12; i++) {
            const h = Math.max(t + r, -1.5);
            r = 1 / Math.tan((h + 7.31 / (h + 4.4)) * DEG) / 60;
        }
        return r;
    }
    const BENNETT_JOIN = bennettInverse(-1) - (1.02 / Math.tan((-1 + 10.3 / (-1 + 5.11)) * DEG)) / 60;
    function refraction(altDeg) {
        if (altDeg < -90 || altDeg > 90) return 0;
        if (altDeg >= -1) return (1.02 / Math.tan((altDeg + 10.3 / (altDeg + 5.11)) * DEG)) / 60;
        if (altDeg < -6) return (bennettInverse(-6) - BENNETT_JOIN) * (altDeg + 90) / 89; // flat below the clamp: skip the loop
        return (bennettInverse(altDeg) - BENNETT_JOIN) * (altDeg + 90) / 89;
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
    // Camera mode: the lens's focal length in CSS px, from its field of view across the long side of the picture and
    // how the <video> (object-fit: cover, same box as the canvas) scales the picture. 0 until the video has a size.
    function cameraFocalPx() {
        const vid = S.video;
        if (!vid || !vid.videoWidth || !vid.videoHeight || !S.camFovLong) return 0;
        const vw = vid.videoWidth, vh = vid.videoHeight;
        const s = Math.max(S.w / vw, S.h / vh);
        return Math.max(vw, vh) * s / 2 / Math.tan(S.camFovLong / 2 * DEG) * S.camScale;
    }
    function setupCamera() {
        const v = S.view;
        // Camera mode uses the lens's own (gnomonic) projection so the skyline overlays the picture edge to edge.
        const fp = S.camMode ? cameraFocalPx() : 0;
        if (fp) v.fov = 2 * Math.atan(Math.min(S.w, S.h) / 2 / fp) * RAD;
        const az = v.az * DEG, alt = v.alt * DEG;
        const f = [Math.cos(alt) * Math.cos(az), Math.cos(alt) * Math.sin(az), Math.sin(alt)];
        const r = [-Math.sin(az), Math.cos(az), 0];
        const u = [f[1] * r[2] - f[2] * r[1], f[2] * r[0] - f[0] * r[2], f[0] * r[1] - f[1] * r[0]];
        // Table mode: mirror left-right (a chart looked down on, not up at); screen up stays the same.
        if (S.mirror) { r[0] = -r[0]; r[1] = -r[1]; }
        const scale = fp || (Math.min(S.w, S.h) / 2) / (2 * Math.tan(v.fov / 4 * DEG));
        // Marks grow a little on large windows so a big monitor does not look sparse.
        S.sizeK = Math.max(1, Math.min(1.4, Math.sqrt(Math.min(S.w, S.h) / 800)));
        // "Cheated" down (owner, 2026-12-16): when the view is not following the phone, the view direction (the
        // crosshair, and what the readout and centring refer to) sits below the middle of the screen, so the horizon
        // sits towards the bottom and more of the screen is sky. Live sky keeps it centred: the screen is a window.
        const cheat = S.arMode || S.chart ? 0 : VIEW_CHEAT;
        cam = { f, r, u, scale, gn: !!fp, cx: S.w / 2, cy: S.h * (0.5 + cheat), cosR: Math.cos(v.roll * DEG), sinR: Math.sin(v.roll * DEG) };
    }
    // How far below the middle of the canvas the view direction is drawn, as a fraction of its height (see setupCamera).
    const VIEW_CHEAT = 0.2;
    // Projection radius factor: stereographic normally, gnomonic (a real lens) in camera mode.
    const GN_MIN = 0.1; // gnomonic: nothing more than ~84 degrees off the axis
    function radial(cz) { return cam.gn ? cam.scale / cz : 2 / (1 + cz) * cam.scale; }
    // Horizon vector -> [x, y, cz] screen (CSS px); null when behind the viewer.
    function project(h) {
        const cz = h[0] * cam.f[0] + h[1] * cam.f[1] + h[2] * cam.f[2];
        if (cz < (cam.gn ? GN_MIN : -0.9)) return null;
        const cx = h[0] * cam.r[0] + h[1] * cam.r[1];
        const cy = h[0] * cam.u[0] + h[1] * cam.u[1] + h[2] * cam.u[2];
        const k = radial(cz);
        const X = k * cx, Y = k * cy;
        return [cam.cx + X * cam.cosR - Y * cam.sinR, cam.cy - (X * cam.sinR + Y * cam.cosR), cz];
    }
    function unproject(sx, sy) {
        let X = (sx - cam.cx), Y = -(sy - cam.cy);
        const x = X * cam.cosR + Y * cam.sinR, y = -X * cam.sinR + Y * cam.cosR;
        X = x / cam.scale; Y = y / cam.scale;
        let cx, cy, cz;
        if (cam.gn) { const n = Math.hypot(X, Y, 1); cx = X / n; cy = Y / n; cz = 1 / n; }
        else {
            const rho2 = X * X + Y * Y;
            cz = (4 - rho2) / (4 + rho2);
            cx = X * (1 + cz) / 2; cy = Y * (1 + cz) / 2;
        }
        return [
            cx * cam.r[0] + cy * cam.u[0] + cz * cam.f[0],
            cx * cam.r[1] + cy * cam.u[1] + cz * cam.f[1],
            cy * cam.u[2] + cz * cam.f[2],
        ];
    }
    function onScreen(p, m) { m = m || 0; return p && p[0] > -m && p[0] < S.w + m && p[1] > -m && p[1] < S.h + m; }
    function pxPerDeg() { return cam.scale * DEG; } // at the centre of the view

    // The view as a cone in the J2000 frame (set each frame by viewCone): axis, half-angle R with slack, its cosine.
    // Stars outside it cannot be on screen, so the star loops skip them before the costly projection. `on` is false
    // (and R is pi) when that cannot be relied on: the matrix between two samples of a fast-running clock is not a
    // pure rotation, and a very wide view holds nearly the whole sphere anyway.
    // `horCos`: the same cone about cam.f in the horizon frame (no matrix, no refraction, so always usable): the
    // cosine of the angle from the view's centre to its farthest corner plus 4 px and half a degree.
    const CONE = { on: false, x: 0, y: 0, z: 1, cos: -1, R: Math.PI, horCos: -1 };
    function viewCone() {
        CONE.on = false; CONE.R = Math.PI; CONE.cos = -1;
        const f = cam.f;
        let R = 0;
        for (let i = 0; i < 4; i++) {
            const c = unproject(i & 1 ? S.w : 0, i & 2 ? S.h : 0);
            R = Math.max(R, Math.acos(Math.max(-1, Math.min(1, c[0] * f[0] + c[1] * f[1] + c[2] * f[2]))));
        }
        CONE.horCos = Math.cos(Math.min(Math.PI, R + (0.5 + 4 / pxPerDeg()) * DEG));
        // How far M is from a rotation: the largest entry of M-transpose times M, less the identity.
        let e = 0;
        for (let i = 0; i < 3; i++) for (let j = i; j < 3; j++)
            e = Math.max(e, Math.abs(M[i] * M[j] + M[3 + i] * M[3 + j] + M[6 + i] * M[6 + j] - (i === j ? 1 : 0)));
        if (e > 0.004) return;
        // Slack: refraction moves a star by up to 1 degree; marks reach 4 px past the edge; M's small error.
        R += (2.5 + 4 / pxPerDeg()) * DEG + 2 * e;
        if (!(R < 2.6)) return;
        CONE.x = M[0] * f[0] + M[3] * f[1] + M[6] * f[2];
        CONE.y = M[1] * f[0] + M[4] * f[1] + M[7] * f[2];
        CONE.z = M[2] * f[0] + M[5] * f[1] + M[8] * f[2];
        const n = Math.hypot(CONE.x, CONE.y, CONE.z) || 1;
        CONE.x /= n; CONE.y /= n; CONE.z /= n;
        CONE.R = R; CONE.cos = Math.cos(R); CONE.on = true;
    }

    // Allocation-free projection for the hot loops. Same maths as toHor + refract + project; results in P.
    const P = { x: 0, y: 0, cz: 0, hx: 0, hy: 0, hz: 0 };
    function projHor(x, y, z) {
        const f = cam.f, r = cam.r, u = cam.u;
        const cz = x * f[0] + y * f[1] + z * f[2];
        if (cz < (cam.gn ? GN_MIN : -0.9)) return false;
        const cx = x * r[0] + y * r[1];
        const cy = x * u[0] + y * u[1] + z * u[2];
        const k = radial(cz);
        const X = k * cx, Y = k * cy;
        P.x = cam.cx + X * cam.cosR - Y * cam.sinR;
        P.y = cam.cy - (X * cam.sinR + Y * cam.cosR);
        P.cz = cz; P.hx = x; P.hy = y; P.hz = z;
        return true;
    }
    function projEq(v0, v1, v2) {
        let x = M[0] * v0 + M[1] * v1 + M[2] * v2;
        let y = M[3] * v0 + M[4] * v1 + M[5] * v2;
        let z = M[6] * v0 + M[7] * v1 + M[8] * v2;
        const n = Math.hypot(x, y, z) || 1;
        x /= n; y /= n; z /= n;
        if (S.opts.refraction) {
            const horiz = Math.hypot(x, y);
            if (horiz >= 1e-9) {
                const alt = Math.atan2(z, horiz) * RAD;
                const a2 = (alt + refraction(alt)) * DEG;
                const k = Math.cos(a2) / horiz;
                x *= k; y *= k; z = Math.sin(a2);
            }
        }
        return projHor(x, y, z);
    }
    function projAzAlt(azDeg, altDeg) {
        const az = azDeg * DEG, alt = altDeg * DEG, c = Math.cos(alt);
        return projHor(c * Math.cos(az), c * Math.sin(az), Math.sin(alt));
    }

    // ---------- appearance ----------
    const FONT = "system-ui, 'Segoe UI', Roboto, sans-serif";
    // Label size (Settings › Display › Text size; set by draw from opts.textScale): fnt('600', 10) is a 10 px label at
    // the normal size. queueLabel scales the label's height to match.
    let TS = 1;
    const fnt = (weight, px) => (weight ? weight + ' ' : '') + Math.round(px * TS * 10) / 10 + 'px ' + FONT;

    // Colours that carry a meaning, in one place: the usual set, and a colour-blind-safe set (Settings › Display,
    // opts.colorSafe) built on Okabe and Ito's palette (Color Universal Design, 2008: orange #E69F00, sky blue #56B4E9,
    // bluish green #009E73, yellow #F0E442, blue #0072B2, vermillion #D55E00, reddish purple #CC79A7), which stays
    // apart for red-green colour blindness: Sun lines orange and yellow, Moon lines sky blue, the ecliptic reddish
    // purple, a body's track vermillion, the equator bluish green, the skyline a neutral blue-grey against the orange
    // astronomical horizon. Some are lifted a little for the dark sky. Night vision (app.css's filter over the whole
    // app) still turns either set red. Each line keeps its dash pattern, which tells them apart in night red.
    // line: the line itself; mark: its tick or ring; label: its text. day/night: over a daylit or a dark sky.
    const INKS = {
        usual: {
            solar: { line: 'rgba(255,186,64,0.9)', mark: 'rgba(255,200,90,1)', label: 'rgba(255,212,120,0.98)' },
            lunar: { line: 'rgba(206,216,240,0.85)', mark: 'rgba(222,230,248,1)', label: 'rgba(226,232,248,0.96)' },
            sunPath: { line: 'rgba(255,214,110,0.6)', mark: 'rgba(255,220,130,0.9)', label: 'rgba(255,222,140,0.9)' },
            moonPath: { line: 'rgba(214,220,238,0.5)', mark: 'rgba(222,226,242,0.8)', label: 'rgba(220,225,242,0.8)' },
            ecliptic: { day: 'rgba(255,236,170,0.6)', night: 'rgba(214,178,104,0.55)' },
            equator: 'rgba(120,200,255,0.5)',
            track: { line: 'rgba(255,140,200,0.6)', mark: 'rgba(255,160,210,0.85)', label: 'rgba(255,176,218,0.9)' },
            skyline: { day: 'rgba(214,226,190,0.95)', night: 'rgba(168,192,140,0.9)' },
            horizon0: 'rgba(255,196,128,0.45)',
            deep: { gal: '236,150,164', clu: '238,214,128', pn: '120,214,222', neb: '128,216,170' },
        },
        safe: {
            solar: { line: 'rgba(230,159,0,0.95)', mark: 'rgba(240,172,30,1)', label: 'rgba(246,190,80,0.98)' },
            lunar: { line: 'rgba(86,180,233,0.9)', mark: 'rgba(120,196,240,1)', label: 'rgba(150,210,245,0.98)' },
            sunPath: { line: 'rgba(240,228,66,0.6)', mark: 'rgba(240,228,66,0.9)', label: 'rgba(244,234,110,0.9)' },
            moonPath: { line: 'rgba(150,200,236,0.5)', mark: 'rgba(170,210,240,0.8)', label: 'rgba(180,215,242,0.8)' },
            ecliptic: { day: 'rgba(224,150,192,0.7)', night: 'rgba(204,121,167,0.65)' },
            equator: 'rgba(40,180,140,0.6)',
            track: { line: 'rgba(213,94,0,0.75)', mark: 'rgba(226,110,24,0.9)', label: 'rgba(236,132,56,0.95)' },
            skyline: { day: 'rgba(214,224,238,0.95)', night: 'rgba(176,192,214,0.9)' },
            horizon0: 'rgba(230,159,0,0.5)',
            deep: { gal: '204,121,167', clu: '240,228,66', pn: '86,180,233', neb: '40,180,140' },
        },
    };
    let INK = INKS.usual;
    const clamp01 = x => x < 0 ? 0 : x > 1 ? 1 : x;

    // Sky colour at the zenith and at the horizon, and the faintest naked-eye star the sky allows, by Sun altitude.
    // The colours are a depiction (not photometry); the star limits are the ones the view has always used.
    const SKY_STOPS = [
        // sunAlt, zenith r g b, horizon r g b, limiting magnitude
        [-18, 2, 4, 10, 8, 11, 22, 6.5],
        [-12, 5, 9, 24, 17, 25, 50, 4.6],
        [-6, 13, 25, 58, 60, 76, 114, 2.2],
        [-0.8, 36, 68, 128, 152, 160, 176, -0.6],
        [5, 58, 110, 188, 160, 194, 226, -2.5],
        [90, 60, 122, 208, 152, 198, 238, -3.5],
    ];
    const SKY = { z: [2, 4, 10], h: [8, 11, 22], limit: 6.5, day: 0, sunAlt: -30, glow: 0, warm: [255, 170, 90], sun: [0, 0, -1], ground: '' };
    function skyState() {
        let sunAlt = S.frame ? S.frame.sunAlt : -30;
        const lit = S.opts.daylight;
        if (!lit) sunAlt = -30;
        const st = SKY_STOPS;
        let a = st[0], b = st[0], t = 0;
        if (sunAlt >= st[st.length - 1][0]) { a = b = st[st.length - 1]; }
        else if (sunAlt > st[0][0]) {
            for (let i = 1; i < st.length; i++) if (sunAlt <= st[i][0]) { a = st[i - 1]; b = st[i]; t = (sunAlt - a[0]) / (b[0] - a[0]); break; }
        }
        for (let j = 0; j < 3; j++) {
            SKY.z[j] = a[1 + j] + t * (b[1 + j] - a[1 + j]);
            SKY.h[j] = a[4 + j] + t * (b[4 + j] - a[4 + j]);
        }
        SKY.limit = lit ? a[7] + t * (b[7] - a[7]) : 99;
        SKY.day = lit ? clamp01((sunAlt + 6) / 6) : 0;
        SKY.sunAlt = sunAlt;
        // Twilight arch: strongest with the Sun a few degrees down, gone by the end of astronomical twilight.
        SKY.glow = sunAlt <= -16 || sunAlt >= 12 ? 0 : sunAlt < -3 ? (sunAlt + 16) / 13 : 1 - 0.8 * (sunAlt + 3) / 15;
        const k = clamp01((sunAlt + 8) / 12);
        SKY.warm[0] = 214 + 41 * k; SKY.warm[1] = 96 + 116 * k; SKY.warm[2] = 52 + 110 * k;
        const sun = S.frame && lit ? S.frame.bodies.find(x => x.kind === 'sun') : null;
        if (sun) { const h = refract(toHor(sun.v)); SKY.sun[0] = h[0]; SKY.sun[1] = h[1]; SKY.sun[2] = h[2]; }
        else { SKY.sun[0] = 0; SKY.sun[1] = 0; SKY.sun[2] = -1; SKY.glow = 0; }
        const g = SKY.day;
        SKY.ground = `rgba(${Math.round(9 + 9 * g)},${Math.round(12 + 12 * g)},${Math.round(10 + 8 * g)},0.96)`;
        return SKY;
    }

    // The sky is painted into a small texture (one texel per ~8 px, each unprojected to a direction) and scaled up:
    // a zenith-to-horizon gradient that follows the true horizon in any projection, plus the twilight arch and
    // the daytime aureole around the Sun. Repainted only when the view or the Sun has moved.
    const TEX = { cv: null, ctx: null, img: null, w: 0, h: 0, key: [] };
    function paintSky(ctx, sky) {
        const cell = Math.max(8, Math.sqrt(S.w * S.h / 14000));
        const tw = Math.max(8, Math.round(S.w / cell)), th = Math.max(8, Math.round(S.h / cell));
        if (!TEX.cv || TEX.w !== tw || TEX.h !== th) {
            TEX.cv = document.createElement('canvas'); TEX.cv.width = tw; TEX.cv.height = th;
            TEX.ctx = TEX.cv.getContext('2d'); TEX.img = TEX.ctx.createImageData(tw, th);
            TEX.w = tw; TEX.h = th; TEX.key.length = 0;
        }
        const v = S.view, key = TEX.key;
        const moon = ML.on, mx = ML.x, my = ML.y, mz = ML.z, dMu = ML.dMu;
        const sig = [v.az, v.alt, v.fov, v.roll, S.w, S.h, sky.sunAlt, sky.sun[0], sky.sun[1], sky.sun[2],
            moon ? ML.ver : 0, moon ? mx : 0, moon ? my : 0, moon ? mz : 0];
        let same = key.length === sig.length;
        for (let i = 0; same && i < sig.length; i++) if (Math.abs(key[i] - sig[i]) > 1e-4) same = false;
        if (!same) {
            for (let i = 0; i < sig.length; i++) key[i] = sig[i];
            const d = TEX.img.data, f = cam.f, r = cam.r, u = cam.u, sc = cam.scale;
            const zr = sky.z[0], zg = sky.z[1], zb = sky.z[2], hr = sky.h[0], hg = sky.h[1], hb = sky.h[2];
            const wr = sky.warm[0], wg = sky.warm[1], wb = sky.warm[2];
            const sx = sky.sun[0], sy = sky.sun[1], sz = sky.sun[2], glow = sky.glow, day = sky.day;
            let o = 0;
            for (let j = 0; j < th; j++) {
                const py = -((j + 0.5) * S.h / th - cam.cy);
                for (let i = 0; i < tw; i++) {
                    const px = (i + 0.5) * S.w / tw - cam.cx;
                    const X = (px * cam.cosR + py * cam.sinR) / sc, Y = (-px * cam.sinR + py * cam.cosR) / sc;
                    const rho2 = X * X + Y * Y;
                    const cz = (4 - rho2) / (4 + rho2);
                    const cx = X * (1 + cz) / 2, cy = Y * (1 + cz) / 2;
                    const x = cx * r[0] + cy * u[0] + cz * f[0];
                    const y = cx * r[1] + cy * u[1] + cz * f[1];
                    const z = cy * u[2] + cz * f[2];
                    const up = 1 - Math.abs(z);              // 0 at the zenith, 1 on the horizon
                    let t = up * up; t *= t;                 // haze hugs the horizon
                    t = 0.25 * up + 0.75 * t;
                    let R = zr + (hr - zr) * t, G = zg + (hg - zg) * t, B = zb + (hb - zb) * t;
                    if (glow > 0 || day > 0) {
                        const a = 0.5 + 0.5 * (x * sx + y * sy + z * sz); // 1 towards the Sun, 0 opposite
                        if (glow > 0) {
                            const u2 = up * up * up;
                            const a2 = a * a, a4 = a2 * a2;
                            const w = Math.min(0.9, glow * (0.3 * a2 + 0.7 * a4 * a4) * u2 * u2 * 1.2);
                            R += (wr - R) * w; G += (wg - G) * w; B += (wb - B) * w;
                        }
                        if (day > 0 && a > 0.8) {
                            const w = day * 0.5 * Math.pow(a, 60);
                            R += (255 - R) * w; G += (250 - G) * w; B += (238 - B) * w;
                        }
                    }
                    if (moon) {
                        // Moonlit air: towards a deep blue, by how many magnitudes the Moon brightens this spot.
                        let w = MOON_TINT * moonLoss(dMu, z, x * mx + y * my + z * mz);
                        if (w > MOON_TINT_MAX) w = MOON_TINT_MAX;
                        R += (MOON_RGB[0] - R) * w; G += (MOON_RGB[1] - G) * w; B += (MOON_RGB[2] - B) * w;
                    }
                    d[o] = R; d[o + 1] = G; d[o + 2] = B; d[o + 3] = 255; o += 4;
                }
            }
            TEX.ctx.putImageData(TEX.img, 0, 0);
        }
        ctx.imageSmoothingEnabled = true;
        ctx.imageSmoothingQuality = 'high';
        ctx.drawImage(TEX.cv, 0, 0, tw, th, 0, 0, S.w, S.h);
    }

    // ---------- Milky Way ----------
    // data/milkyway.bin (adapted from ESA/Gaia/DPAC's Gaia EDR3 all-sky picture, CC BY-SA 3.0 IGO; see the file's
    // header and scripts/data/build_milkyway.py): brightness on a cube map in the J2000 frame, 6 faces of n x n
    // bytes with a 1-texel border. It is painted like the sky: into a small texture (one texel per ~5 px, each
    // unprojected to a direction, turned back to J2000 and looked up), repainted only when the view, the sky's
    // turning or the sky's darkness has changed enough to see, and scaled up under the stars. Only the alpha of
    // the texture changes. A byte of the map is brightness on a scale that is roughly linear in magnitudes,
    // MW_RANGE magnitudes from 0 to 255. What the eye sees is what stands above the "floor" the sky sets: zero
    // under a pristine sky (faintest star 6.6 or better), rising with skyglow or twilight (Schaefer's relation
    // between the faintest star and the sky's surface brightness) and with extinction towards the horizon, so the
    // faint parts go first and the Sagittarius clouds last (gone by a limit of about 4.6). Refraction is ignored
    // (half a degree at the horizon, under the map's resolution).
    const MW_RANGE = 3.2, MW_PEAK = 0.42 * 255, MW_RGB = [206, 216, 236], MW_TEXELS = 12000;
    const MW = {
        state: 0, data: null, n: 0, stride: 0, cv: null, ctx: null, img: null, w: 0, h: 0,
        key: new Float64Array(30), sig: new Float64Array(30), ext: new Float32Array(257), extSrc: undefined, lit: false,
    };
    async function loadMilkyWay() {
        if (MW.state) return;
        MW.state = 1;
        try {
            await afterNextPaint(); // never in the way of the first picture of the sky
            const buf = new Uint8Array(await (await fetch('data/milkyway.bin')).arrayBuffer());
            const z = buf.indexOf(0);
            const m = /^ASTROTOOL-MILKYWAY 1 N=(\d+) border=1 /.exec(new TextDecoder().decode(buf.subarray(0, Math.max(0, z))));
            const stride = m ? +m[1] + 2 : 0;
            if (!m || buf.length - z - 1 !== 6 * stride * stride) throw new Error('unexpected file');
            MW.data = buf.subarray(z + 1); MW.n = +m[1]; MW.stride = stride; MW.state = 2;
            S.dirty = true;
        } catch (e) { console.error('milkyway', e); MW.state = 3; }
    }
    // Sky surface brightness (mag per square arcsecond) under which the faintest star at the zenith is `nelm`.
    function skyBrightness(nelm) {
        return 5 * (4.316 - Math.log10(Math.max(0.05, Math.pow(10, (7.93 - nelm) / 5) - 1)));
    }
    const MW_DARK = skyBrightness(6.6);
    function drawMilkyWay(ctx, sky, match) {
        if (!S.opts.milkyWay) return;
        // How far the sky's own light lifts the floor; nothing is left once it passes the brightest clouds.
        const nelm = match ? SEE.nelm : Math.min(7, sky.limit);
        const floor0 = nelm >= 6.6 ? 0 : (MW_DARK - skyBrightness(nelm)) / MW_RANGE;
        if (floor0 >= 1) return;
        if (MW.state !== 2) { if (!MW.state && S.cat) loadMilkyWay(); return; }
        // With the ground drawn (or the eye's sky, or the camera) the horizon is real: extinction, nothing below.
        // The bare atlas without ground shows the whole sphere, as it does for the stars. The atlas (not matching
        // the eye) leaves its stars undimmed, so there the Milky Way takes half the extinction: a gentler fade.
        const horizon = match || S.opts.ground || S.camMode;
        const cell = Math.max(4, Math.sqrt(S.w * S.h / MW_TEXELS));
        const tw = Math.max(8, Math.round(S.w / cell)), th = Math.max(8, Math.round(S.h / cell));
        if (!MW.cv || MW.w !== tw || MW.h !== th) {
            MW.cv = document.createElement('canvas'); MW.cv.width = tw; MW.cv.height = th;
            MW.ctx = MW.cv.getContext('2d'); MW.img = MW.ctx.createImageData(tw, th);
            MW.w = tw; MW.h = th; MW.key.fill(NaN);
            const px = MW.img.data;
            for (let o = 0; o < px.length; o += 4) { px[o] = MW_RGB[0]; px[o + 1] = MW_RGB[1]; px[o + 2] = MW_RGB[2]; }
        }
        const f = cam.f, r = cam.r, u = cam.u, sc = cam.scale, gn = cam.gn, sig = MW.sig, key = MW.key;
        for (let i = 0; i < 3; i++) { sig[i] = f[i]; sig[3 + i] = r[i]; sig[6 + i] = u[i]; }
        for (let i = 0; i < 9; i++) sig[9 + i] = M[i];
        sig[18] = cam.cosR; sig[19] = cam.sinR; sig[20] = floor0; sig[21] = Math.log(sc);
        sig[22] = gn ? 1 : 0; sig[23] = horizon ? (match ? 2 : 1) : 0; sig[24] = S.w; sig[25] = S.h;
        // Moonlight lifts the floor further, by direction (see the moonlight section): its table and the Moon's place.
        const moon = ML.on, mx = ML.x, my = ML.y, mz = ML.z, dMu = ML.dMu, kMoon = 1 / MW_RANGE;
        sig[26] = moon ? ML.ver : 0; sig[27] = moon ? mx : 0; sig[28] = moon ? my : 0; sig[29] = moon ? mz : 0;
        // Repaint when something has moved by a quarter of a screen pixel or so (0.05 degrees at most).
        const tol = Math.min(8e-4, 0.25 / sc);
        let same = MW.extSrc === SEE.ext;
        for (let i = 0; same && i < 30; i++) if (!(Math.abs(key[i] - sig[i]) <= (i < 22 || i > 26 ? tol : 0))) same = false;
        if (!same) {
            key.set(sig); MW.extSrc = SEE.ext;
            const ext = MW.ext;
            const kExt = horizon ? (match ? 1 : 0.5) / MW_RANGE : 0;
            for (let i = 0; i <= 256; i++) ext[i] = floor0 + (kExt ? Math.min(99, extinctionAt(i / 256)) * kExt : 0);
            const d = MW.img.data, data = MW.data, n = MW.n, stride = MW.stride, face2 = stride * stride, half = n / 2;
            const cosR = cam.cosR, sinR = cam.sinR, ccx = cam.cx, ccy = cam.cy;
            const r0 = r[0], r1 = r[1], u0 = u[0], u1 = u[1], u2 = u[2], f0 = f[0], f1 = f[1], f2 = f[2];
            const m0 = M[0], m1 = M[1], m2 = M[2], m3 = M[3], m4 = M[4], m5 = M[5], m6 = M[6], m7 = M[7], m8 = M[8];
            const kx = S.w / tw, ky = S.h / th, isc = 1 / sc;
            let o = 3, lit = false;
            for (let j = 0; j < th; j++) {
                const py = -((j + 0.5) * ky - ccy);
                for (let i = 0; i < tw; i++, o += 4) {
                    const px = (i + 0.5) * kx - ccx;
                    const X = (px * cosR + py * sinR) * isc, Y = (-px * sinR + py * cosR) * isc;
                    let cx, cy, cz;
                    if (gn) { cz = 1 / Math.sqrt(X * X + Y * Y + 1); cx = X * cz; cy = Y * cz; }
                    else { const rho2 = X * X + Y * Y; cz = (4 - rho2) / (4 + rho2); const k = 0.5 + 0.5 * cz; cx = X * k; cy = Y * k; }
                    const z = cy * u2 + cz * f2;
                    let floor = floor0;
                    if (horizon) {
                        if (z < -0.02) { d[o] = 0; continue; }
                        floor = ext[z > 0 ? (z * 256) | 0 : 0];
                        if (floor >= 1) { d[o] = 0; continue; }
                    }
                    const x = cx * r0 + cy * u0 + cz * f0, y = cx * r1 + cy * u1 + cz * f1;
                    if (moon) {
                        floor += kMoon * moonLoss(dMu, z, x * mx + y * my + z * mz);
                        if (floor >= 1) { d[o] = 0; continue; }
                    }
                    // Horizon -> J2000: the transpose of the (rotation) matrix; the cube lookup needs no unit length.
                    const ex = m0 * x + m3 * y + m6 * z, ey = m1 * x + m4 * y + m7 * z, ez = m2 * x + m5 * y + m8 * z;
                    const ax = ex < 0 ? -ex : ex, ay = ey < 0 ? -ey : ey, az = ez < 0 ? -ez : ez;
                    let fu, fv, base;
                    if (ax >= ay && ax >= az) { const k = half / ax; fu = ey * k; fv = ez * k; base = ex < 0 ? face2 : 0; }
                    else if (ay >= az) { const k = half / ay; fu = ez * k; fv = ex * k; base = (ey < 0 ? 3 : 2) * face2; }
                    else { const k = half / az; fu = ex * k; fv = ey * k; base = (ez < 0 ? 5 : 4) * face2; }
                    fu += half + 0.5; fv += half + 0.5;
                    let iu = fu | 0, iv = fv | 0;
                    if (iu > n) iu = n;
                    if (iv > n) iv = n;
                    const q = base + iv * stride + iu;
                    const a = data[q], b = data[q + 1], c = data[q + stride], e = data[q + stride + 1];
                    if ((a | b | c | e) === 0) { d[o] = 0; continue; }
                    const tu = fu - iu, tv = fv - iv;
                    const val = ((a + (b - a) * tu) * (1 - tv) + (c + (e - c) * tu) * tv) / 255 - floor;
                    if (val > 0) { d[o] = (val * MW_PEAK + 0.5) | 0; lit = true; } else d[o] = 0;
                }
            }
            MW.lit = lit;
            if (lit) MW.ctx.putImageData(MW.img, 0, 0);
        }
        if (!MW.lit) return;
        ctx.imageSmoothingEnabled = true;
        ctx.imageSmoothingQuality = 'high';
        const a0 = ctx.globalAlpha;
        if (DOC_ROOT.classList.contains('night')) ctx.globalAlpha = a0 * MW_NIGHT;
        ctx.drawImage(MW.cv, 0, 0, tw, th, 0, 0, S.w, S.h);
        ctx.globalAlpha = a0;
    }
    // Night red (app.css: grayscale, sepia, hue-rotate(-50deg), saturate(6), brightness(0.75) over the whole app)
    // turns a dark grey of luminance L into a red of about 2.27 L (up to L ~ 84, where the red channel tops out at
    // ~191), so the dark sky and the faint Milky Way are lifted while bright stars are capped: the Milky Way looked
    // brighter in night red than in colour (QA 2026-12-18). Under night red it is laid on at 1/2.27 of its strength,
    // so its red is no brighter than its grey was in colour. Stars and the sky's own gradient are unchanged.
    const MW_NIGHT = 1 / 2.27, DOC_ROOT = document.documentElement;

    // ---------- moonlight ----------
    // Krisciunas and Schaefer 1991 (PASP 103, 1033), as in AstroTool.Core's SchaeferVisibility: the Moon's V magnitude
    // from its phase angle, m = -12.73 + 0.026 |a| + 4e-9 a^4; its light outside the air I* = 10^(-0.4 (m + 16.57));
    // the scattering function f(rho) (Rayleigh, the Mie aureole, and the glare within 10 degrees); and the sky's added
    // brightness in nanolamberts B = f(rho) I* 10^(-0.4 k X(Moon)) (1 - 10^(-0.4 k X(Z))), with their
    // X(Z) = (1 - 0.96 sin^2 Z)^-1/2 along the line of sight. The Moon's own dimming uses the frame's extinction
    // table (true air mass), so its light fades out smoothly as it sets. B is the product of a part that depends on
    // the altitude looked at and a part that depends on the distance from the Moon, so one small table over
    // (sine of altitude, sin(rho / 2)) holds, for every direction, how many magnitudes the faintest visible star is
    // lost (dMag, by Schaefer's relation between that limit and the sky's brightness, the one skyBrightness uses)
    // and how many magnitudes per square arcsecond the sky is brighter (dMu: the Milky Way's floor and the sky's
    // tint). The table is rebuilt only when the Moon's altitude or phase, or the sky's own darkness, has changed.
    const ML_A = 33, ML_R = 65, ML_K = 0.1121; // K: (10^((7.93 - limit) / 5) - 1) = K sqrt(B in nL)
    const MOON_RGB = [34, 48, 82], MOON_TINT = 0.09, MOON_TINT_MAX = 0.45;
    const ML = {
        on: false, x: 0, y: 0, z: -1, ver: 0, alt: 0, phase: 0, k: 0, b0: 0, spare: 0,
        dMag: new Float32Array(ML_A * ML_R), dMu: new Float32Array(ML_A * ML_R), key: [NaN, NaN, NaN, NaN],
    };
    // nelm0: the faintest star overhead without the Moon (the eye's own limit, or twilight's).
    function updateMoonlight(nelm0) {
        ML.on = false;
        const f = S.frame;
        if (!S.opts.moonlight || !f) return;
        const moon = f.bodies.find(b => b.kind === 'moon');
        if (!moon) return;
        const h = refract(toHor(moon.v));
        const alt = Math.asin(Math.max(-1, Math.min(1, h[2]))) * RAD;
        if (alt < -1) return;
        const illum = clamp01(moon.illum);
        // Zenith extinction (V magnitudes): the last entry of the frame's table; 0.2 with the fallback air mass.
        const k = SEE.ext && SEE.ext.length > 91 ? SEE.ext[91] : 0.2;
        const n0 = Math.min(6.6, nelm0);
        const key = ML.key;
        if (!(Math.abs(key[0] - alt) < 0.1 && Math.abs(key[1] - illum) < 0.003 && key[2] === n0 && key[3] === k)) {
            key[0] = alt; key[1] = illum; key[2] = n0; key[3] = k;
            const phase = Math.acos(2 * illum - 1) * RAD; // phase angle from the lit fraction
            const mag = -12.73 + 0.026 * phase + 4e-9 * Math.pow(phase, 4);
            const direct = Math.pow(10, -0.4 * (mag + 16.57)) * Math.pow(10, -0.4 * (k + extinctionAt(h[2])));
            const s0 = (Math.pow(10, (7.93 - n0) / 5) - 1) / ML_K, b0 = s0 * s0; // the sky without the Moon, nL
            const dMag = ML.dMag, dMu = ML.dMu;
            for (let a = 0, o = 0; a < ML_A; a++) {
                const sinAlt = a / (ML_A - 1);
                const through = 1 - Math.pow(10, -0.4 * k / Math.sqrt(0.04 + 0.96 * sinAlt * sinAlt));
                for (let r = 0; r < ML_R; r++, o++) {
                    const rho = Math.max(1, 2 * Math.asin(r / (ML_R - 1)) * RAD), c = Math.cos(rho * DEG);
                    const scatter = (rho < 10 ? 6.2e7 / (rho * rho) : 0) + Math.pow(10, 6.15 - rho / 40) + 229087 * (1.06 + c * c);
                    const b = direct * scatter * through;
                    dMag[o] = 5 * Math.log10((1 + ML_K * Math.sqrt(b0 + b)) / (1 + ML_K * s0));
                    dMu[o] = 2.5 * Math.log10(1 + b / b0);
                }
            }
            ML.ver++; ML.alt = alt; ML.phase = phase; ML.k = k; ML.b0 = b0;
        }
        // Nothing worth a per-star lookup from the thinnest crescent or a Moon in the horizon's murk: under 0.03
        // magnitudes even low in the sky 7 degrees from it.
        if (ML.dMag[4] < 0.03) return;
        ML.x = h[0]; ML.y = h[1]; ML.z = h[2]; ML.on = true;
    }
    // Look a table up for a direction: hz = sine of its altitude (the mirror image below the horizon, where the
    // bare atlas still draws), dot = cosine of its distance from the Moon.
    function moonLoss(tbl, hz, dot) {
        const fa = (hz < 0 ? -hz : hz) * (ML_A - 1), fr = Math.sqrt(dot < 1 ? (1 - dot) * 0.5 : 0) * (ML_R - 1);
        let ia = fa | 0, ir = fr | 0;
        if (ia > ML_A - 2) ia = ML_A - 2;
        if (ir > ML_R - 2) ir = ML_R - 2;
        const ta = fa - ia, tr = fr - ir, o = ia * ML_R + ir;
        return (tbl[o] + (tbl[o + 1] - tbl[o]) * tr) * (1 - ta) + (tbl[o + ML_R] + (tbl[o + ML_R + 1] - tbl[o + ML_R]) * tr) * ta;
    }
    // Magnitudes of limit the Moon takes at the point last projected (P); 0 without moonlight.
    function moonLossHere() {
        return ML.on ? moonLoss(ML.dMag, P.hz, P.hx * ML.x + P.hy * ML.y + P.hz * ML.z) : 0;
    }

    // The atlas limit deepens as the view narrows: 8 at a 27 degree field, 10 (the faintest stars listed) at 12.
    function fovLimit() { return Math.min(10, 4.8 + 1.7 * Math.log2(Math.max(1, 100 / S.view.fov))); }
    // Disc radius (CSS px) for a point source `limit - mag` magnitudes above the faintest shown: grows gently so
    // first-magnitude stars stand out without swallowing their neighbours at any field of view.
    function starRadius(mag, limit) {
        const d = Math.max(0, limit - mag);
        return Math.min(7, (0.62 + 0.42 * d + 0.032 * d * d) * S.opts.starScale * S.sizeK);
    }

    // Star colour from the catalogue's B-V index, in a small palette so glow sprites can be shared.
    const BV_TABLE = [[-0.4, 150, 176, 255], [0.0, 196, 212, 255], [0.3, 236, 238, 255], [0.6, 255, 244, 228],
        [1.0, 255, 220, 176], [1.5, 255, 192, 128], [2.0, 255, 166, 92]];
    const PALETTE_N = 24;
    const PALETTE = { css: [], rgb: [], sprite: [] };
    function bvRgb(bv) {
        const t = BV_TABLE;
        if (bv <= t[0][0]) return [t[0][1], t[0][2], t[0][3]];
        for (let i = 1; i < t.length; i++) if (bv <= t[i][0]) {
            const a = t[i - 1], b = t[i], k = (bv - a[0]) / (b[0] - a[0]);
            return [Math.round(a[1] + k * (b[1] - a[1])), Math.round(a[2] + k * (b[2] - a[2])), Math.round(a[3] + k * (b[3] - a[3]))];
        }
        const l = t[t.length - 1];
        return [l[1], l[2], l[3]];
    }
    function bvIndex(bv) { return Math.max(0, Math.min(PALETTE_N - 1, Math.round((bv + 0.4) / 2.4 * (PALETTE_N - 1)))); }
    function glowSprite(rgb) {
        const n = 64, cv = document.createElement('canvas');
        cv.width = cv.height = n;
        const g = cv.getContext('2d');
        const c = `${rgb[0]},${rgb[1]},${rgb[2]}`;
        const gr = g.createRadialGradient(n / 2, n / 2, 0, n / 2, n / 2, n / 2);
        gr.addColorStop(0, `rgba(${c},0.85)`); gr.addColorStop(0.12, `rgba(${c},0.42)`);
        gr.addColorStop(0.35, `rgba(${c},0.12)`); gr.addColorStop(0.7, `rgba(${c},0.025)`); gr.addColorStop(1, `rgba(${c},0)`);
        g.fillStyle = gr; g.fillRect(0, 0, n, n);
        return cv;
    }
    for (let i = 0; i < PALETTE_N; i++) {
        const rgb = bvRgb(-0.4 + 2.4 * i / (PALETTE_N - 1));
        PALETTE.rgb.push(rgb); PALETTE.css.push(`rgb(${rgb[0]},${rgb[1]},${rgb[2]})`); PALETTE.sprite.push(null);
    }
    function spriteFor(ci) { return PALETTE.sprite[ci] || (PALETTE.sprite[ci] = glowSprite(PALETTE.rgb[ci])); }
    const MAX_GLOWS = 160; // brightest stars only: keeps the per-frame sprite work bounded on phones

    // ---------- data ----------
    // The catalogue comes in parts (SceneCatalogPart in SkyScene.cs) so the first frame waits only for the naked-eye
    // stars: stars 0 … n-1 first, the deep-sky list and the fainter stars after that frame. Stars are brightest first
    // and a part only ever extends the list or overwrites a run of it, so S.cat is complete and drawable for the
    // stars it has at every step (drawStars stops at the magnitude limit or at S.cat.n). When the epoch changes, the
    // bright part is replaced first and the fainter stars keep their previous positions until their part follows.
    function setCatalog(c) {
        const t0 = performance.now();
        const start = c.start, count = c.count, end = start + count;
        let cat = S.cat;
        if (!cat) {
            if (start !== 0) return; // a later part without its beginning (the view was reset in between)
            cat = { n: 0, xyz: new Float32Array(0), mag: new Float64Array(0), hip: new Int32Array(0), color: new Uint8Array(0),
                names: new Map(), hipIndex: new Map(), deep: [], hasDeep: false, restEpoch: null, epoch: c.epoch };
        }
        if (start > cat.n) return; // would leave a gap
        if (count > 0) {
            // A .NET byte[] arrives as a Uint8Array: five columns of `count` 4-byte values (RA, Dec, V, B-V as float32,
            // HIP as int32), read in place through typed-array views. Those need a 4-byte-aligned offset: copy if not.
            let bytes = c.stars;
            if (!bytes || bytes.length !== count * 20) { console.error('catalogue part: wrong size'); return; }
            if (bytes.byteOffset & 3) bytes = bytes.slice();
            const f = new Float32Array(bytes.buffer, bytes.byteOffset, count * 4);
            const hips = new Int32Array(bytes.buffer, bytes.byteOffset + count * 16, count);
            if (end > cat.mag.length) {
                const grow = (a, len) => { const b = new a.constructor(len); b.set(a); return b; };
                cat.xyz = grow(cat.xyz, end * 3); cat.mag = grow(cat.mag, end); cat.hip = grow(cat.hip, end);
                cat.color = grow(cat.color, end);
                S.starHit = grow(S.starHit || new Float32Array(0), end * 3);
            }
            const xyz = cat.xyz, mag = cat.mag, hip = cat.hip, color = cat.color, hipIndex = cat.hipIndex;
            for (let i = 0, j = start; i < count; i++, j++) {
                const v = vec(f[i], f[count + i]);
                xyz[j * 3] = v[0]; xyz[j * 3 + 1] = v[1]; xyz[j * 3 + 2] = v[2];
                // Back to the catalogue's decimals (V to 0.01, B-V to 0.001): a float32 read as a double is a hair
                // off them, which would move a star sitting exactly on a magnitude limit to the other side of it.
                mag[j] = Math.round(f[2 * count + i] * 100) / 100;
                color[j] = bvIndex(Math.round(f[3 * count + i] * 1000) / 1000);
                hip[j] = hips[i];
                hipIndex.set(hips[i], j);
            }
            if (end > cat.n) cat.n = end;
        }
        for (const [i, name] of c.names) cat.names.set(i, name);
        if (c.deep) {
            cat.deep = c.deep.map(d => ({
                id: d[0], name: d[1], ra: d[2], dec: d[3], v: vec(d[2], d[3]), mag: d[4], type: d[5], size: d[6] || 1,
                minor: d[7] || d[6] || 1, pa: d[8], messier: /^M\d+$/.test(d[0]),
                label: d[1] ? `${d[0]} ${d[1]}` : d[0],
            }));
            cat.hasDeep = true;
        }
        if (start === 0) cat.epoch = c.epoch; // the epoch .NET watches is that of the bright part
        if (c.last) cat.restEpoch = c.epoch;
        S.cat = cat;
        if (count > 0) {
            resolveConstellations();
            for (const key in CULT) if (CULT[key].raw) resolveCulture(CULT[key]);
        }
        S.dirty = true;
        // catalogMs: the part the first frame waited for; later parts are in catalogStars only.
        if (start === 0 && count > 0) PERF.catalogMs = performance.now() - t0;
        PERF.catalogStars = cat.n;
    }
    // For .NET when the page opens: null if there is no catalogue, else the epoch of the bright part, whether the
    // deep-sky list is here, and the epoch of the fainter stars (null: still to come).
    function catalogState() {
        return S.cat ? { epoch: S.cat.epoch, deep: S.cat.hasDeep, rest: S.cat.restEpoch } : null;
    }
    // Resolves once the frame now pending has been drawn and handed to the compositor (this callback runs after the
    // render loop's in that frame; the timeout then lets it paint), so the parts that follow do not delay it. The
    // second timeout is for a hidden page, where animation frames do not run.
    function afterNextPaint() {
        return new Promise(resolve => {
            requestAnimationFrame(() => setTimeout(resolve, 0));
            setTimeout(resolve, 500);
        });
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
            id: c.id, name: c.name, upper: c.name.toUpperCase(), rank: c.rank, label: vec(c.label[0], c.label[1]),
            lines: c.lines.map(l => l.map(starVec)),
            bounds: c.bounds.map(l => l.map(p => vec(p[0], p[1]))),
        }));
        S.dirty = true;
    }
    // ---------- cultural star lists (optional layers, off by default) ----------
    // A list of named star groups with published identifications (data/<name>.json, entries with HIP chains `lines`,
    // marked stars `points`, a label star `label`, the source's certainty `cert`, and optionally other authors'
    // identifications `alts` [{who, lines, points, label}], drawn finer and dotted as "other views"). Nothing is
    // fetched, resolved or drawn until its layer is switched on; with it off the draw loop only tests one option.
    // nameOnly: label with the name alone (the decans' glosses are long; the Tools card has them).
    const CULT = {
        mulApin: { url: 'data/mulapin.json', raw: null, loading: false, items: null, rgb: '236,170,112' },
        decans: { url: 'data/decans.json', raw: null, loading: false, items: null, rgb: '120,214,196', nameOnly: true },
    };
    async function loadCulture(C) {
        C.loading = true;
        try {
            const res = await fetch(C.url);
            if (!res.ok) throw new Error('HTTP ' + res.status);
            C.raw = (await res.json()).entries;
            resolveCulture(C);
        } catch (e) { C.failed = true; console.error('culture layer', C.url, e); }
        C.loading = false;
    }
    function resolveCulture(C) {
        if (!C.raw || !S.cat) return;
        const cat = S.cat;
        const v = h => {
            const i = cat.hipIndex.get(h);
            return i === undefined ? null : [cat.xyz[i * 3], cat.xyz[i * 3 + 1], cat.xyz[i * 3 + 2]];
        };
        const figure = e => {
            const lines = (e.lines || []).map(l => l.map(v).filter(Boolean)).filter(l => l.length > 1);
            const points = (e.points || []).map(v).filter(Boolean);
            let label = e.label ? v(e.label) : null;
            if (!label) {
                // Mean direction of the figure's stars.
                let x = 0, y = 0, z = 0;
                for (const l of lines) for (const p of l) { x += p[0]; y += p[1]; z += p[2]; }
                for (const p of points) { x += p[0]; y += p[1]; z += p[2]; }
                const n = Math.hypot(x, y, z);
                label = n > 0 ? [x / n, y / n, z / n] : null;
            }
            return { lines, points, label };
        };
        C.items = [];
        for (const e of C.raw) {
            const short = C.nameOnly ? '' : ' ' + (e.gloss || '').split(/[,(:]/)[0].trim();
            const cert = e.cert === 'firm' ? 0 : e.cert === 'probable' ? 1 : 2;
            const f = figure(e);
            if (f.lines.length || f.points.length || f.label)
                C.items.push(Object.assign(f, { cert, text: `${e.name}${short}${cert === 2 ? ' ?' : ''}` }));
            // Other views: cert 3, labelled with the author.
            for (const a of e.alts || []) C.items.push(Object.assign(figure(a), { cert: 3, text: `${e.name} (${a.who}) ?` }));
        }
        S.dirty = true;
    }
    // Firm identifications solid, probable ones fainter, uncertain ones dashed, fainter still and labelled "?"; other
    // authors' views (cert 3) dotted and faintest.
    const CULT_ALPHA = [0.72, 0.5, 0.36, 0.3], CULT_DASH = [[], [], [4, 4], [1.5, 3.5]];
    function drawCulture(ctx, C, dayInk) {
        if (!C.items) {
            if (!C.raw) { if (!C.loading && !C.failed) loadCulture(C); }   // one try per session, not one per frame
            else resolveCulture(C);
            return;
        }
        const k = dayInk ? 1.15 : 1;
        for (let cert = 0; cert < 4; cert++) {
            const a = Math.min(1, CULT_ALPHA[cert] * k);
            ctx.strokeStyle = `rgba(${C.rgb},${a})`; ctx.lineWidth = cert === 0 ? 1.1 : cert === 3 ? 0.9 : 1; ctx.setLineDash(CULT_DASH[cert]);
            ctx.beginPath();
            for (const it of C.items) {
                if (it.cert !== cert) continue;
                for (const l of it.lines) traceEqLine(ctx, l, false);
                for (const p of it.points) {
                    if (!projEq(p[0], p[1], p[2]) || P.x < -10 || P.x > S.w + 10 || P.y < -10 || P.y > S.h + 10) continue;
                    const r = it.cert === 3 ? 4 : 5;
                    ctx.moveTo(P.x + r, P.y); ctx.arc(P.x, P.y, r, 0, 2 * Math.PI);
                }
            }
            ctx.stroke();
        }
        ctx.setLineDash([]);
        if (!S.opts.labels || S.view.fov >= 170) return;
        const font = fnt('italic 600', 10);
        for (const it of C.items) {
            const p = it.label;
            if (!p || !projEq(p[0], p[1], p[2]) || P.cz < 0.05) continue;
            if (P.x < 0 || P.x > S.w || P.y < 0 || P.y > S.h || hidden(P.hx, P.hy, P.hz)) continue;
            const a = Math.min(1, (CULT_ALPHA[it.cert] + 0.25) * k);
            queueLabel(PRI.cult + it.cert * 0.1, it.text, P.x, P.y, it.cert === 3 ? 5 : 6, `rgba(${C.rgb},${a})`, font, 10, 0);
        }
    }
    const HORIZON0 = [];
    for (let i = 0; i <= 360; i += 2) HORIZON0.push([Math.cos(i * DEG), Math.sin(i * DEG), 0]);
    // Great circle (J2000 or horizon vectors, 2° steps) whose pole is the unit vector p.
    function circleAbout(p) {
        const a = Math.abs(p[2]) < 0.9 ? [0, 0, 1] : [1, 0, 0];
        let u = [a[1] * p[2] - a[2] * p[1], a[2] * p[0] - a[0] * p[2], a[0] * p[1] - a[1] * p[0]];
        const n = Math.hypot(u[0], u[1], u[2]); u = u.map(x => x / n);
        const w = [p[1] * u[2] - p[2] * u[1], p[2] * u[0] - p[0] * u[2], p[0] * u[1] - p[1] * u[0]];
        const pts = [];
        for (let i = 0; i <= 360; i += 2) {
            const c = Math.cos(i * DEG), s = Math.sin(i * DEG);
            pts.push([c * u[0] + s * w[0], c * u[1] + s * w[1], c * u[2] + s * w[2]]);
        }
        return pts;
    }
    // Ecliptic of date: C# sends its pole (J2000 vector, Vondrák et al. 2011); J2000's until the first frame.
    const ECL = { key: '', pts: null };
    function eclipticOfDate() {
        const p = S.frame && S.frame.eclipticPole ? S.frame.eclipticPole : [0, -Math.sin(OBLIQUITY_J2000), Math.cos(OBLIQUITY_J2000)];
        const key = p.join(',');
        if (key !== ECL.key) { ECL.key = key; ECL.pts = circleAbout(p); }
        return ECL.pts;
    }
    // Celestial equator of date, drawn in the horizon frame: the circle 90° from the rotation pole that the
    // horizon matrices turn the sky about (north, altitude = latitude), so it always matches the diurnal motion.
    const EQU = { lat: NaN, pts: null };
    function equatorOfDate() {
        const lat = (S.frame ? S.frame.lat : 0) * DEG;
        if (lat !== EQU.lat) { EQU.lat = lat; EQU.pts = circleAbout([Math.cos(lat), 0, Math.sin(lat)]); }
        return EQU.pts.map(refract);
    }

    // The visible horizon as apparent altitude at each whole degree of azimuth: zero, or the site's measured profile.
    const HZ = { alt: new Float32Array(361), src: undefined, profile: false, max: 0 };
    function updateHorizon() {
        const prof = S.frame && S.frame.horizon ? S.frame.horizon : null;
        if (prof === HZ.src) return;
        HZ.src = prof; HZ.profile = !!prof; HZ.max = 0;
        if (!prof) { HZ.alt.fill(0); return; }
        const n = prof.length >> 1;
        for (let a = 0, k = 0; a <= 360; a++) {
            while (k < n - 2 && prof[(k + 1) * 2] < a) k++;
            const a1 = prof[k * 2], h1 = prof[k * 2 + 1], a2 = prof[k * 2 + 2], h2 = prof[k * 2 + 3];
            const t = a2 > a1 ? clamp01((a - a1) / (a2 - a1)) : 0;
            HZ.alt[a] = h1 + t * (h2 - h1);
            if (HZ.alt[a] > HZ.max) HZ.max = HZ.alt[a];
        }
    }
    function horizonAltAt(azDeg) {
        const a = ((azDeg % 360) + 360) % 360, i = Math.floor(a), t = a - i;
        return HZ.alt[i] + t * (HZ.alt[i + 1 > 360 ? 0 : i + 1] - HZ.alt[i]);
    }
    // True when a (refracted) horizon-frame direction is hidden by the ground that is being drawn.
    function hidden(hx, hy, hz) {
        if (!S.opts.ground) return false;
        const alt = Math.asin(Math.max(-1, Math.min(1, hz))) * RAD;
        if (alt > HZ.max) return false;
        if (alt < 0 && !HZ.profile) return true;
        return alt < horizonAltAt(Math.atan2(hy, hx) * RAD);
    }

    // ---------- drawing helpers ----------
    // Draw a polyline of horizon vectors, breaking where points are behind or jump across the screen.
    function strokeHorLine(ctx, hs, closed) {
        let px = 0, py = 0, prev = false, started = false;
        const maxJump = Math.max(S.w, S.h) * 0.75;
        ctx.beginPath();
        const n = hs.length + (closed ? 1 : 0);
        for (let i = 0; i < n; i++) {
            const h = hs[i % hs.length];
            if (!projHor(h[0], h[1], h[2])) { prev = false; continue; }
            if (prev && Math.hypot(P.x - px, P.y - py) < maxJump) ctx.lineTo(P.x, P.y);
            else ctx.moveTo(P.x, P.y);
            started = true; prev = true; px = P.x; py = P.y;
        }
        if (started) ctx.stroke();
    }
    function eqLine(vs) { return vs.map(v => refract(toHor(v))); }
    // Add a polyline of J2000 vectors to the current path (no allocation; many lines can share one stroke).
    function traceEqLine(ctx, vs, closed) {
        let px = 0, py = 0, prev = false;
        const maxJump = Math.max(S.w, S.h) * 0.75;
        const n = vs.length + (closed ? 1 : 0);
        for (let i = 0; i < n; i++) {
            const v = vs[i % vs.length];
            if (!projEq(v[0], v[1], v[2])) { prev = false; continue; }
            if (prev && Math.hypot(P.x - px, P.y - py) < maxJump) ctx.lineTo(P.x, P.y);
            else ctx.moveTo(P.x, P.y);
            prev = true; px = P.x; py = P.y;
        }
    }
    // A line with a faint dark casing so it stays readable over a bright sky as well as a dark one.
    function strokeCased(ctx, hs, color, width, dash, sky) {
        if (sky.day > 0.15) {
            ctx.setLineDash([]); ctx.strokeStyle = `rgba(10,20,40,${(0.28 * sky.day).toFixed(3)})`; ctx.lineWidth = width + 2;
            strokeHorLine(ctx, hs, false);
        }
        ctx.strokeStyle = color; ctx.lineWidth = width; ctx.setLineDash(dash);
        strokeHorLine(ctx, hs, false);
        ctx.setLineDash([]);
    }

    // ---------- labels ----------
    // Marks are drawn first; labels are queued with a priority and placed afterwards, most important first
    // (Sun, Moon and planets > alignment lines > bright stars > tracks > other stars > hours > constellations > deep
    // sky), so a planet's name is never dropped in favour of a faint cluster's.
    const PRI = { body: 0, archaeo: 1, mine: 1.5, star1: 2, track: 3, star: 4, moonlet: 4, hour: 5, con: 6, cult: 6.5, look: 6.8, messier: 7, deep: 8 };
    const labelPool = [], labelQ = [];
    const boxes = new Float32Array(4 * 1024);
    let boxN = 0;
    const widths = new Map();
    function textWidth(ctx, text, font) {
        const key = font + '|' + text;
        let w = widths.get(key);
        if (w === undefined) {
            if (widths.size > 4000) widths.clear();
            w = ctx.measureText(text).width; widths.set(key, w);
        }
        return w;
    }
    function addBox(x0, y0, x1, y1) {
        if (boxN >= 1024) return;
        const o = boxN * 4; boxes[o] = x0; boxes[o + 1] = y0; boxes[o + 2] = x1; boxes[o + 3] = y1; boxN++;
    }
    function boxFree(x0, y0, x1, y1, count) {
        const n = count === undefined ? boxN : count;
        for (let i = 0, o = 0; i < n; i++, o += 4)
            if (boxes[o] < x1 && x0 < boxes[o + 2] && boxes[o + 1] < y1 && y0 < boxes[o + 3]) return false;
        return true;
    }
    // The page's own overlays (header line, round-button column, time bar, open panel or sheet) cover parts of the canvas. Their
    // rectangles, read from the DOM in canvas coordinates, go into the box list first each frame, so no label is
    // placed under them. Re-read on resize and a couple of times a second (the header text changes with the view).
    const uiRects = [];
    let uiAt = -1e9, uiN = 0;
    function refreshUiRects() {
        uiRects.length = 0;
        uiAt = performance.now();
        const page = S.canvas && S.canvas.parentElement;
        if (!page) return;
        const c = S.canvas.getBoundingClientRect();
        for (const el of page.querySelectorAll('.sky-heading, .sky-loc, .sky-fabs, .sky-bottom, .sheet, .panel, .toast, .clean-mode')) {
            const r = el.getBoundingClientRect();
            if (r.width > 0 && r.height > 0) uiRects.push(r.left - c.left - 5, r.top - c.top - 3, r.right - c.left + 5, r.bottom - c.top + 3);
        }
        // Full screen, edge to edge: the canvas reaches past the page's box under the camera cutout (app.css --edge-*).
        // No names there.
        const p = page.getBoundingClientRect();
        if (p.left > c.left + 0.5) uiRects.push(-5, -5, p.left - c.left, c.height + 5);
        if (p.top > c.top + 0.5) uiRects.push(-5, -5, c.width + 5, p.top - c.top);
        if (p.right < c.right - 0.5) uiRects.push(p.right - c.left, -5, c.width + 5, c.height + 5);
        if (p.bottom < c.bottom - 0.5) uiRects.push(-5, p.bottom - c.top, c.width + 5, c.height + 5);
    }
    function addUiBoxes() {
        if (performance.now() - uiAt > 400) refreshUiRects();
        for (let i = 0; i < uiRects.length; i += 4) addBox(uiRects[i], uiRects[i + 1], uiRects[i + 2], uiRects[i + 3]);
        uiN = boxN;
    }
    // mode: 0 = beside the mark (right, left, above, below); 1 = centred on the point; 2 = above the point only
    // (alignment lines: when there is no room next to the mark, further up on a short leader line, and slid
    // sideways to stay on a narrow screen, rather than dropped); 3 = beside the mark, else beside the line itself
    // further along it (L.dx, L.dy: the line's screen direction at the mark), so the name never strays from its line.
    function queueLabel(pri, text, x, y, r, color, font, size, mode, force) {
        let L = labelPool[labelQ.length];
        if (!L) { L = {}; labelPool.push(L); }
        L.pri = pri; L.text = text; L.x = x; L.y = y; L.r = r; L.color = color; L.font = font; L.size = size * TS;
        L.mode = mode || 0; L.force = !!force; L.dx = 0; L.dy = -1;
        labelQ.push(L);
        return L;
    }
    const byPri = (a, b) => a.pri - b.pri;
    const LEADER_UP = [30, 46, 62, 80, 100];
    const cand = new Float32Array(2 * (5 + 3 * LEADER_UP.length));
    function flushLabels(ctx, sky) {
        labelQ.sort(byPri);
        ctx.lineJoin = 'round';
        ctx.textBaseline = 'alphabetic';
        const halo = sky.day > 0.5 ? 'rgba(8,20,46,0.78)' : 'rgba(2,4,10,0.72)';
        let font = '';
        for (let i = 0; i < labelQ.length; i++) {
            const L = labelQ[i];
            if (L.font !== font) {
                font = L.font; ctx.font = font;
                if ('letterSpacing' in ctx) ctx.letterSpacing = L.pri === PRI.con ? '1.5px' : '0px';
            }
            const w = textWidth(ctx, L.text, font), h = L.size, x = L.x, y = L.y, r = L.r;
            let n = 0;
            if (L.mode === 1) { cand[0] = x - w / 2; cand[1] = y + h * 0.35; n = 1; }
            else if (L.mode === 2) {
                cand[0] = x + 6; cand[1] = y - 7; cand[2] = x - w - 6; cand[3] = y - 7;
                cand[4] = x + 6; cand[5] = y - 9 - h * 1.25; cand[6] = x - w - 6; cand[7] = y - 9 - h * 1.25;
                cand[8] = x - w / 2; cand[9] = y - 11 - h * 2.5; n = 5;
                const mid = Math.max(6, Math.min(S.w - w - 6, x - w / 2));
                for (let u = 0; u < LEADER_UP.length; u++) {
                    const ly = y - LEADER_UP[u];
                    cand[n * 2] = x + 10; cand[n * 2 + 1] = ly; n++;
                    cand[n * 2] = x - w - 10; cand[n * 2 + 1] = ly; n++;
                    cand[n * 2] = mid; cand[n * 2 + 1] = ly; n++;
                }
            } else if (L.mode === 3) {
                cand[0] = x + 6; cand[1] = y - 7; cand[2] = x - w - 6; cand[3] = y - 7;
                cand[4] = x + 6; cand[5] = y + h + 5; cand[6] = x - w - 6; cand[7] = y + h + 5; n = 4;
                const across = Math.abs(L.dy) < 0.5; // a line lying across the screen: above or below it, else beside
                for (let u = 0; u < LEADER_UP.length; u++) {
                    const qx = x + L.dx * LEADER_UP[u], qy = y + L.dy * LEADER_UP[u];
                    if (across) { cand[n * 2] = qx - w / 2; cand[n * 2 + 1] = qy - 7; n++; cand[n * 2] = qx - w / 2; cand[n * 2 + 1] = qy + h + 5; n++; }
                    else { cand[n * 2] = qx + 8; cand[n * 2 + 1] = qy + h * 0.35; n++; cand[n * 2] = qx - w - 8; cand[n * 2 + 1] = qy + h * 0.35; n++; }
                }
            } else {
                cand[0] = x + r + 4; cand[1] = y + h * 0.35; cand[2] = x - r - 4 - w; cand[3] = y + h * 0.35;
                cand[4] = x - w / 2; cand[5] = y - r - 5; cand[6] = x - w / 2; cand[7] = y + r + h + 2; n = 4;
            }
            // A forced label (Sun, Moon, planets) that finds no free spot may overlap other labels, but still not
            // the page's overlays: second pass, last candidate first.
            let placed = false;
            for (let pass = 0; pass < (L.force ? 2 : 1) && !placed; pass++) {
                for (let j = 0; j < n; j++) {
                    const k = pass === 0 ? j : n - 1 - j;
                    const lx = cand[k * 2], ly = cand[k * 2 + 1];
                    const x0 = lx - 3, y0 = ly - h, x1 = lx + w + 3, y1 = ly + 4;
                    if (x0 < 0 || x1 > S.w || y0 < 0 || y1 > S.h) continue;
                    if (!(pass === 0 ? boxFree(x0, y0, x1, y1) : boxFree(x0, y0, x1, y1, uiN))) continue;
                    addBox(x0, y0, x1, y1);
                    if (L.mode === 2 && k >= 5) {
                        // Leader from the mark to the nearest point under the text.
                        const ax = Math.max(lx + 2, Math.min(lx + w - 2, x)), ay = ly + 3;
                        ctx.beginPath(); ctx.moveTo(x, y - 5); ctx.lineTo(ax, ay);
                        ctx.strokeStyle = halo; ctx.lineWidth = 2.2; ctx.stroke();
                        const a0 = ctx.globalAlpha; ctx.globalAlpha = 0.9 * a0; ctx.strokeStyle = L.color; ctx.lineWidth = 1; ctx.stroke(); ctx.globalAlpha = a0;
                    }
                    if (L.pri !== PRI.con) { ctx.strokeStyle = halo; ctx.lineWidth = 3; ctx.strokeText(L.text, lx, ly); }
                    ctx.fillStyle = L.color;
                    ctx.fillText(L.text, lx, ly);
                    placed = true;
                    break;
                }
            }
        }
        if ('letterSpacing' in ctx) ctx.letterSpacing = '0px';
        labelQ.length = 0;
    }

    // ---------- performance record ----------
    // Cheap enough to leave in: a few clock reads per draw, and only while Settings › Record performance is on.
    // Draw time is split into phases (`lap`); "active" frames are draws less than 250 ms apart (panning,
    // zooming, live sky, fast time), and their spacing gives the frame rate the user actually saw.
    const PERF = {
        on: false, t: 0, draws: [], phase: {}, lastDraw: 0, activeMs: 0, activeDraws: 0, slow: 0, janky: 0,
        starsMax: 0, faintMax: 0, fovMin: 1e9, fovMax: 0, catalogMs: -1, catalogStars: 0, firstFullAt: -1, firstFullMs: -1,
    };
    function lap(k) {
        if (!PERF.on) return;
        const t = performance.now();
        PERF.phase[k] = (PERF.phase[k] || 0) + t - PERF.t;
        PERF.t = t;
    }
    function perfDrew(t0) {
        const now = performance.now(), ms = now - t0;
        if (S.cat && PERF.firstFullAt < 0) { PERF.firstFullAt = now; PERF.firstFullMs = ms; } // since the page loaded
        if (!PERF.on) return;
        PERF.draws.push(ms);
        if (PERF.lastDraw) {
            const gap = now - PERF.lastDraw;
            if (gap < 250) { PERF.activeMs += gap; PERF.activeDraws++; if (gap > 34) PERF.slow++; if (gap > 50) PERF.janky++; }
        }
        PERF.lastDraw = now;
        PERF.starsMax = Math.max(PERF.starsMax, S.starShown || 0);
        PERF.faintMax = Math.max(PERF.faintMax, FS.shown);
        PERF.fovMin = Math.min(PERF.fovMin, S.view.fov); PERF.fovMax = Math.max(PERF.fovMax, S.view.fov);
    }
    function perfTake() {
        const d = PERF.draws.slice().sort((a, b) => a - b), n = d.length;
        const q = f => n ? +d[Math.min(n - 1, Math.floor(f * n))].toFixed(1) : 0;
        const phases = {};
        for (const k in PERF.phase) phases[k] = n ? +(PERF.phase[k] / n).toFixed(2) : 0;
        const out = {
            draws: n, p50: q(0.5), p95: q(0.95), max: n ? +d[n - 1].toFixed(1) : 0,
            fps: PERF.activeMs > 0 ? +(PERF.activeDraws / (PERF.activeMs / 1000)).toFixed(1) : 0,
            activeS: +(PERF.activeMs / 1000).toFixed(1), slow: PERF.slow, janky: PERF.janky, phaseAvgMs: phases,
            starsMax: PERF.starsMax, faintMax: PERF.faintMax, fov: n ? [+PERF.fovMin.toFixed(1), +PERF.fovMax.toFixed(1)] : null,
            match: !!S.opts.skyMatch, live: !!S.arMode, camera: !!S.camMode, daylight: !!S.opts.daylight,
            size: [Math.round(S.w), Math.round(S.h)], dpr: S.dpr,
            catalogMs: +PERF.catalogMs.toFixed(1), catalogStars: PERF.catalogStars,
            firstFullSkyAtMs: Math.round(PERF.firstFullAt), firstFullDrawMs: +PERF.firstFullMs.toFixed(1),
        };
        PERF.draws = []; PERF.phase = {}; PERF.activeMs = 0; PERF.activeDraws = 0; PERF.slow = 0; PERF.janky = 0;
        PERF.starsMax = 0; PERF.faintMax = 0; PERF.fovMin = 1e9; PERF.fovMax = 0;
        return JSON.stringify(out);
    }

    // ---------- main render ----------
    function draw() {
        const ctx = S.ctx;
        if (!ctx || !S.w) return;
        const t0 = performance.now();
        PERF.on = !!S.opts.perf; PERF.t = t0;
        TS = S.opts.textScale > 0 ? S.opts.textScale : 1;
        INK = S.opts.colorSafe ? INKS.safe : INKS.usual;
        updateMatrix();
        setupCamera();
        viewCone();
        updateHorizon();
        S.hits = [];
        labelQ.length = 0; boxN = 0;
        addUiBoxes();
        const sky = skyState();
        const f = S.frame;
        // Matching the user's sky: the eye's limit (no zoom-dependent thinning, so a wide view shows every star the
        // eye would) and how far optical help reaches past it. Otherwise the atlas limits.
        const match = !!S.opts.skyMatch;
        SEE.nelm = Math.min(S.opts.nelm, sky.limit);
        SEE.reach = match ? Math.max(0, S.opts.reach) : 0;
        SEE.ext = f && f.extinction && f.extinction.length > 80 ? f.extinction : null;
        const limit = match ? SEE.nelm + SEE.reach : Math.min(sky.limit, fovLimit(), S.opts.limitMag);
        updateMoonlight(match ? SEE.nelm : sky.limit);
        // The atlas (not matching the eye) thins a wide view to fewer stars than a dark sky shows; the Moon takes
        // only what it would take from that dark sky (6.6, or twilight's limit), so the first magnitudes it costs
        // are already "spare" there. Zoomed in past 6.6 the chart is a telescope's view and loses the full amount.
        ML.spare = match ? 0 : Math.max(0, Math.min(6.6, sky.limit) - limit);
        const ink = clamp01(S.opts.inkAlpha ?? 1), terrain = clamp01(S.opts.terrainAlpha ?? 1);

        ctx.setTransform(S.dpr, 0, 0, S.dpr, 0, 0);
        ctx.globalAlpha = 1;
        if (S.camMode) ctx.clearRect(0, 0, S.w, S.h); // the camera picture shows through
        else paintSky(ctx, sky);
        lap('sky');
        drawMilkyWay(ctx, sky, match);
        lap('milkyway');
        const dayInk = sky.day > 0.5;

        ctx.globalAlpha = ink;
        drawGrid(ctx);
        if (S.cons && S.opts.bounds) {
            ctx.strokeStyle = dayInk ? 'rgba(225,235,255,0.2)' : 'rgba(120,140,200,0.24)'; ctx.lineWidth = 0.7; ctx.setLineDash([3, 4]);
            ctx.beginPath();
            for (const c of S.cons) for (const ring of c.bounds) traceEqLine(ctx, ring, true);
            ctx.stroke(); ctx.setLineDash([]);
        }
        if (S.cons && S.opts.constellations) {
            ctx.strokeStyle = dayInk ? 'rgba(235,242,255,0.26)' : 'rgba(104,140,214,0.42)'; ctx.lineWidth = 0.9;
            ctx.beginPath();
            for (const c of S.cons) for (const l of c.lines) traceEqLine(ctx, l, false);
            ctx.stroke();
        }
        if (S.opts.mulApin) drawCulture(ctx, CULT.mulApin, dayInk);
        if (S.opts.egyptDecans) drawCulture(ctx, CULT.decans, dayInk);
        if (S.opts.equator) {
            ctx.strokeStyle = INK.equator; ctx.lineWidth = 1; ctx.setLineDash([6, 5]);
            strokeHorLine(ctx, equatorOfDate(), false); ctx.setLineDash([]);
        }
        if (S.opts.ecliptic) {
            // Dash-dot, thinner and cooler than the Sun's daily path and the solstice lines it runs near.
            ctx.strokeStyle = dayInk ? INK.ecliptic.day : INK.ecliptic.night; ctx.lineWidth = 1; ctx.setLineDash([10, 4, 2, 4]);
            strokeHorLine(ctx, eqLine(eclipticOfDate()), false); ctx.setLineDash([]);
        }
        if (S.cons && S.opts.conNames && S.opts.labels && S.view.fov < 170) {
            const color = dayInk ? 'rgba(235,242,255,0.55)' : 'rgba(132,162,226,0.62)';
            const font = fnt('600', 10);
            for (const c of S.cons) {
                if (S.view.fov > 120 && c.rank > 1) continue;
                if (!projEq(c.label[0], c.label[1], c.label[2]) || P.cz < 0.05) continue;
                if (P.x < 0 || P.x > S.w || P.y < 0 || P.y > S.h || hidden(P.hx, P.hy, P.hz)) continue;
                queueLabel(PRI.con, c.upper, P.x, P.y, 0, color, font, 10, 1);
            }
        }
        lap('lines');
        if (S.cat && S.opts.deep) drawDeepSky(ctx, limit, sky, match, ink);
        if (LOOKS.items.length && (S.opts.deepLooks || LOOKS.byId.has(S.selected))) drawDeepLooks(ctx, ink);
        lap('deep');
        if (S.cat) drawStars(ctx, limit, match);
        lap('stars');
        if (S.cat && limit > FAINT_FROM) { drawFaint(ctx, limit, match); lap('faint'); } else FS.shown = 0;
        ctx.globalAlpha = ink;
        if (f && S.opts.archaeo && f.archaeo) drawArchaeo(ctx, f.archaeo, sky);
        if (f && S.opts.myLines && f.myLines) drawMyLines(ctx, f.myLines, sky);
        if (f && S.opts.paths) drawDailyPaths(ctx, f, sky);
        if (f && S.opts.track && f.track) drawTrack(ctx, f.track);
        lap('lines');
        ctx.globalAlpha = 1;
        if (f && f.smear && S.opts.deltaTArcs) drawSmear(ctx, f);
        if (f) drawBodies(ctx, f, sky, match);
        lap('bodies');
        if (S.camMode) { ctx.globalAlpha = terrain; drawSkylineOutline(ctx); if (S.trace) drawTrace(ctx); }
        else if (S.opts.ground) drawGround(ctx, sky, terrain);
        lap('ground');
        ctx.globalAlpha = ink;
        drawAzimuthScale(ctx, sky);
        flushLabels(ctx, sky);
        lap('labels');
        if (S.opts.crosshair) drawCrosshair(ctx);
        ctx.globalAlpha = 1;
        drawSelection(ctx);
        lap('other');
        if (S.opts.fov) { drawFov(ctx); lap('fov'); }
        S.lastDraw = performance.now();
        S.dirty = false;
        perfDrew(t0);
    }

    // What the eye can see (set each frame by draw): limit at the zenith, extra reach, extinction by altitude.
    const SEE = { nelm: 6, reach: 0, ext: null };
    // Magnitudes the atmosphere takes off at a direction whose horizon z (sine of apparent altitude) is `hz`,
    // relative to the zenith. Schaefer's model from the frame; Kasten and Young's air mass at k = 0.2 until it arrives.
    function extinctionAt(hz) {
        const alt = Math.asin(Math.max(-1, Math.min(1, hz))) * RAD;
        if (alt < -1) return 99;
        const t = SEE.ext;
        if (t) {
            if (alt <= 0) return t[0];
            const i = Math.min(89, Math.floor(alt)), u = alt - i;
            return t[i] + u * (t[i + 1] - t[i]);
        }
        const a = Math.max(0, alt);
        return 0.2 * (1 / (Math.sin(a * DEG) + 0.50572 * Math.pow(a + 6.07995, -1.6364)) - 1);
    }
    const AIDED_INK = 'rgba(150,192,255,0.8)';

    // ---------- coordinate grids ----------
    // A grid line: n points on one circle of the sphere, p_i = C + U cos t_i + V sin t_i with t_i = t0 + i dt
    // (radians), stored flat in `src` in the grid's own frame (horizon for alt/az, J2000 for RA/Dec) exactly as they
    // were built; the circle itself only serves to find, without visiting every point, which points can be on
    // screen. RA/Dec lines also keep `hor`, each point as a (refracted) horizon vector, made when the point is first
    // needed after the matrix changed, and `hst`, the GRIDHOR stamp it was made at.
    function gridLine(pts, C, U, V, t0, dt) {
        const n = pts.length, src = new Float64Array(3 * n);
        for (let i = 0; i < n; i++) { src[3 * i] = pts[i][0]; src[3 * i + 1] = pts[i][1]; src[3 * i + 2] = pts[i][2]; }
        const cir = new Float64Array([C[0], C[1], C[2], U[0], U[1], U[2], V[0], V[1], V[2]]);
        return { n, src, cir, t0, dt, per: 2 * Math.PI / dt, hor: null, hst: null, vst: -1, vlo: 0, vhi: -1 };
    }
    const GRID_STEP = 3 * DEG;  // no two neighbouring points of a grid line are farther apart
    const GRID_REFR = 1.5 * DEG; // more than refraction moves a point (at most about 1 degree, at the horizon)
    const GRID_MARGIN = 6;      // px past the screen: more than the width of a join of these thin lines
    // The matrix and refraction setting the RA/Dec lines' horizon vectors were made with (stamp: which of them), and
    // how far that matrix is from a rotation (e: a fast clock interpolates between two samples; |M v| is then within
    // sqrt(1 -+ 3e) of 1).
    const GRIDHOR = { m: [0, 0, 0, 0, 0, 0, 0, 0, 0], refraction: null, stamp: 0, e: 0 };
    // The screen, GRID_MARGIN px wider, as four half-spaces h . N <= c of horizon directions h (N of unit length):
    // the stereographic and gnomonic projections take circles of the sphere to circles and lines, so each edge of the
    // screen is the image of a circle. GPH: in the horizon frame; GPL: widened by an angle and in a line's own frame.
    const GPH = new Float64Array(16), GPL = new Float64Array(16);
    function gridPlanes() {
        const r = cam.r, u = cam.u, cR = cam.cosR, sR = cam.sinR;
        // Screen x and y from the centre, after roll: k (h . A) and -k (h . B), k = 2 scale / (1 + cz) or scale / cz.
        const A0 = cR * r[0] - sR * u[0], A1 = cR * r[1] - sR * u[1], A2 = -sR * u[2];
        const B0 = sR * r[0] + cR * u[0], B1 = sR * r[1] + cR * u[1], B2 = cR * u[2];
        // The view direction need not be mid-screen (VIEW_CHEAT): each edge at its own distance from it.
        const ax = S.w / 2 + GRID_MARGIN, top = cam.cy + GRID_MARGIN, bottom = S.h - cam.cy + GRID_MARGIN;
        gridPlane(0, 1, A0, A1, A2, ax); gridPlane(4, -1, A0, A1, A2, ax);
        gridPlane(8, 1, B0, B1, B2, top); gridPlane(12, -1, B0, B1, B2, bottom);
    }
    // s (h . P) k <= a:  s 2 scale (h . P) <= a (1 + h . f) (stereographic), s scale (h . P) <= a (h . f) (gnomonic, cz > 0).
    function gridPlane(o, s, P0, P1, P2, a) {
        const f = cam.f, k = s * (cam.gn ? 1 : 2) * cam.scale;
        const nx = k * P0 - a * f[0], ny = k * P1 - a * f[1], nz = k * P2 - a * f[2], nn = Math.hypot(nx, ny, nz) || 1;
        GPH[o] = nx / nn; GPH[o + 1] = ny / nn; GPH[o + 2] = nz / nn; GPH[o + 3] = (cam.gn ? 0 : a) / nn;
    }
    // GPL = GPH widened by `delta` radians (every direction within delta of the region), then taken into the J2000
    // frame through M when `eq` (N -> M-transposed N, with room for |M v| not being 1). c = Infinity: no bound.
    function gridWiden(delta, eq) {
        const e = eq ? GRIDHOR.e : 0, lo = Math.sqrt(Math.max(0, 1 - 3 * e)), hi = Math.sqrt(1 + 3 * e);
        for (let o = 0; o < 16; o += 4) {
            const th = Math.acos(Math.max(-1, Math.min(1, GPH[o + 3])));
            let c = th > delta ? Math.cos(th - delta) : Infinity;
            let nx = GPH[o], ny = GPH[o + 1], nz = GPH[o + 2];
            if (eq) {
                const x = M[0] * nx + M[3] * ny + M[6] * nz, y = M[1] * nx + M[4] * ny + M[7] * nz, z = M[2] * nx + M[5] * ny + M[8] * nz;
                nx = x; ny = y; nz = z;
                if (e >= 0.3) c = Infinity; else c *= c >= 0 ? hi : lo;
            }
            GPL[o] = nx; GPL[o + 1] = ny; GPL[o + 2] = nz; GPL[o + 3] = c;
        }
    }
    // The runs of a line's points that can be on screen: indices outside none of the four half-spaces GPL. Into GRUN
    // as [first, last] pairs; returns how many. Points left out are farther from the screen (with its margin) than
    // GRID_STEP (plus GRID_REFR for RA/Dec), so no segment that reaches the screen loses an end.
    const GOUT = new Float64Array(48), GRUN = new Int32Array(64);
    function gridRuns(line) {
        const n = line.n, q = line.cir, dt = line.dt, per = line.per;
        const C0 = q[0], C1 = q[1], C2 = q[2], U0 = q[3], U1 = q[4], U2 = q[5], V0 = q[6], V1 = q[7], V2 = q[8];
        let no = 0;
        for (let k = 0; k < 16; k += 4) {
            const nx = GPL[k], ny = GPL[k + 1], nz = GPL[k + 2];
            const nu = nx * U0 + ny * U1 + nz * U2, nv = nx * V0 + ny * V1 + nz * V2, A2 = nu * nu + nv * nv;
            // Outside where A cos(t - phi) > d, A = |(nu, nv)|.
            const d = GPL[k + 3] - (nx * C0 + ny * C1 + nz * C2);
            if (d >= 0 && d * d >= A2) continue;  // the whole circle is inside
            if (d < 0 && d * d > A2) return 0;    // the whole circle is outside
            // Outside: t within w of the direction phi (in index units: within hw of mid, every `per` indices).
            const hw = Math.acos(d / Math.sqrt(A2)) / dt, mid = (Math.atan2(nv, nu) - line.t0) / dt;
            for (let j = Math.ceil(-(mid + hw) / per), j1 = Math.floor((n - 1 - mid + hw) / per); j <= j1 && no < 48; j++) {
                const lo = Math.max(0, Math.ceil(mid - hw + j * per + 1e-7)), hi = Math.min(n - 1, Math.floor(mid + hw + j * per - 1e-7));
                if (lo > hi) continue;
                let p = no; // insertion by start
                while (p > 0 && GOUT[p - 2] > lo) { GOUT[p] = GOUT[p - 2]; GOUT[p + 1] = GOUT[p - 1]; p -= 2; }
                GOUT[p] = lo; GOUT[p + 1] = hi; no += 2;
            }
        }
        let runs = 0, pos = 0;
        for (let p = 0; p < no; p += 2) {
            if (GOUT[p] > pos + 1 && runs < 64) { GRUN[runs++] = pos; GRUN[runs++] = GOUT[p] - 1; }
            if (GOUT[p + 1] + 1 > pos) pos = GOUT[p + 1] + 1;
        }
        if (pos < n - 1 && runs < 64) { GRUN[runs++] = pos; GRUN[runs++] = n - 1; }
        return runs >> 1;
    }
    // Point i of `src` (J2000) as its horizon vector: M, then refraction (the first half of projEq), into hor; hst[i]
    // gets the stamp.
    function gridHor(src, hor, hst, i) {
        const v0 = src[3 * i], v1 = src[3 * i + 1], v2 = src[3 * i + 2];
        let x = M[0] * v0 + M[1] * v1 + M[2] * v2;
        let y = M[3] * v0 + M[4] * v1 + M[5] * v2;
        let z = M[6] * v0 + M[7] * v1 + M[8] * v2;
        const n = Math.hypot(x, y, z) || 1;
        x /= n; y /= n; z /= n;
        if (GRIDHOR.refraction) {
            const horiz = Math.hypot(x, y);
            if (horiz >= 1e-9) {
                const alt = Math.atan2(z, horiz) * RAD;
                const a2 = (alt + refraction(alt)) * DEG;
                const k = Math.cos(a2) / horiz;
                x *= k; y *= k; z = Math.sin(a2);
            }
        }
        hor[3 * i] = x; hor[3 * i + 1] = y; hor[3 * i + 2] = z;
        hst[i] = GRIDHOR.stamp;
    }
    // Add a grid line's runs (gridRuns, with GPL set) to the current path; true if anything was added. Within a run
    // each point is projected with the arithmetic of projHor, and neighbours are joined unless one is behind the
    // viewer or they jump across the screen, so every segment that reaches the screen is the one tracing every
    // point would draw. RA/Dec points get their horizon vectors first (vst, vlo..vhi: a stretch known to be made
    // for this stamp, so a view that only turns skips even the check).
    function traceGrid(ctx, line, eq) {
        const runs = gridRuns(line);
        if (!runs) return false;
        let src = line.src;
        if (eq) {
            if (!line.hor) { line.hor = new Float64Array(3 * line.n); line.hst = new Int32Array(line.n).fill(-1); }
            src = line.hor;
            const hst = line.hst, stamp = GRIDHOR.stamp;
            for (let q = 0; q < 2 * runs; q += 2) {
                const a = GRUN[q], b = GRUN[q + 1];
                if (line.vst === stamp && a >= line.vlo && b <= line.vhi) continue;
                for (let i = a; i <= b; i++) if (hst[i] !== stamp) gridHor(line.src, src, hst, i);
                if (line.vst !== stamp) { line.vst = stamp; line.vlo = a; line.vhi = b; }
                else if (a <= line.vhi + 1 && b >= line.vlo - 1) { line.vlo = Math.min(a, line.vlo); line.vhi = Math.max(b, line.vhi); }
            }
        }
        const f = cam.f, r = cam.r, u = cam.u, f0 = f[0], f1 = f[1], f2 = f[2], r0 = r[0], r1 = r[1], u0 = u[0], u1 = u[1], u2 = u[2];
        const gn = cam.gn, sc = cam.scale, cR = cam.cosR, sR = cam.sinR, ccx = cam.cx, ccy = cam.cy, czMin = gn ? GN_MIN : -0.9;
        const maxJump = Math.max(S.w, S.h) * 0.75, mj2 = maxJump * maxJump;
        let any = false;
        for (let q = 0; q < 2 * runs; q += 2) {
            let prev = false, pen = false, px = 0, py = 0;
            for (let i = GRUN[q], last = GRUN[q + 1]; i <= last; i++) {
                const j = 3 * i, x = src[j], y = src[j + 1], z = src[j + 2];
                const cz = x * f0 + y * f1 + z * f2;
                if (cz < czMin) { prev = false; continue; }
                const cx = x * r0 + y * r1, cy = x * u0 + y * u1 + z * u2;
                const k = gn ? sc / cz : 2 / (1 + cz) * sc;
                const X = k * cx, Y = k * cy;
                const sx = ccx + X * cR - Y * sR, sy = ccy - (X * sR + Y * cR);
                if (prev) {
                    const dx = sx - px, dy = sy - py;
                    if (dx * dx + dy * dy < mj2) {
                        if (!pen) ctx.moveTo(px, py);
                        ctx.lineTo(sx, sy); pen = true; any = true;
                    } else pen = false;
                }
                prev = true; px = sx; py = sy;
            }
        }
        return any;
    }

    function drawGrid(ctx) {
        const g = S.opts.grid;
        if (g === 'altaz') {
            ctx.strokeStyle = 'rgba(90,200,140,0.28)'; ctx.lineWidth = 0.8;
            gridPlanes(); gridWiden(GRID_STEP, false);
            // One stroke per line, as before: where two lines cross, the two strokes add up.
            for (const line of altAzGrid()) {
                ctx.beginPath();
                if (traceGrid(ctx, line, false)) ctx.stroke();
            }
        } else if (g === 'eq' || g === 'eqdate') {
            const grid = equatorialGrid(g === 'eqdate');
            ctx.strokeStyle = grid.ofDate ? 'rgba(196,150,255,0.3)' : 'rgba(90,160,255,0.28)'; ctx.lineWidth = 0.8;
            const gm = GRIDHOR.m;
            let same = GRIDHOR.refraction === !!S.opts.refraction;
            for (let i = 0; i < 9 && same; i++) same = gm[i] === M[i];
            if (!same) {
                for (let i = 0; i < 9; i++) gm[i] = M[i];
                GRIDHOR.refraction = !!S.opts.refraction; GRIDHOR.stamp++;
                let e = 0;
                for (let i = 0; i < 3; i++) for (let j = i; j < 3; j++)
                    e = Math.max(e, Math.abs(M[i] * M[j] + M[3 + i] * M[3 + j] + M[6 + i] * M[6 + j] - (i === j ? 1 : 0)));
                GRIDHOR.e = e;
            }
            gridPlanes(); gridWiden(GRID_STEP + (GRIDHOR.refraction ? GRID_REFR : 0), true);
            ctx.beginPath();
            for (const line of grid.lines) traceGrid(ctx, line, true);
            ctx.stroke();
            if (S.opts.labels) labelEquatorialGrid(grid);
        }
    }
    // The altitude/azimuth grid as horizon vectors, built once: circles of altitude every 10 degrees, of azimuth every 15.
    let ALTAZ = null;
    function altAzGrid() {
        if (ALTAZ) return ALTAZ;
        ALTAZ = [];
        for (let alt = -60; alt <= 80; alt += 10) {
            const pts = []; for (let az = 0; az <= 360; az += 3) pts.push(horVec(az, alt));
            const c = Math.cos(alt * DEG);
            ALTAZ.push(gridLine(pts, [0, 0, Math.sin(alt * DEG)], [c, 0, 0], [0, c, 0], 0, 3 * DEG));
        }
        for (let az = 0; az < 360; az += 15) {
            const pts = []; for (let alt = -88; alt <= 88; alt += 2) pts.push(horVec(az, alt));
            ALTAZ.push(gridLine(pts, [0, 0, 0], horVec(az, 0), [0, 0, 1], -88 * DEG, 2 * DEG));
        }
        return ALTAZ;
    }
    // The RA/Dec grid as J2000 vectors: parallels every 10 degrees, hour circles every hour. `ofDate`: the grid of
    // the equator and equinox of the displayed date (the frame's matrix, whose rows are the date's axes in J2000
    // coordinates): the true ones (Vondrak et al. 2011 precession times the engine's nutation, the rotation the stars
    // are drawn with) when the frame says trueOfDate, else the mean ones (precession only, as older builds sent).
    // Rebuilt when the date has moved a twentieth of a year (2.5 arcseconds of precession, under 1 of nutation).
    // Until a frame brings the matrix, and for 'eq', the J2000 grid. `lab`: the label places (every 15 degrees of RA
    // and 10 of declination), `labText`: the labels' words.
    const GRID = { key: NaN, ofDate: false, trueEq: false, lines: null, m: null, epoch: 2000, at: null, lab: null, labHor: null, labSt: null, tag: '', tagText: null };
    const GRID_DEC_TEXT = [], GRID_HOUR_TEXT = [];
    for (let dec = -80; dec <= 80; dec += 10) GRID_DEC_TEXT.push((dec > 0 ? '+' : dec < 0 ? '−' : '') + Math.abs(dec) + '°');
    for (let h = 0; h < 24; h++) GRID_HOUR_TEXT.push(h + 'h');
    function equatorialGrid(ofDate) {
        const f = S.frame, m = ofDate && f && f.precession && f.precession.length === 9 ? f.precession : null;
        const epoch = m ? f.epochYear : 2000, trueEq = !!(m && f.trueOfDate);
        if (GRID.lines && GRID.ofDate === !!m && GRID.trueEq === trueEq && Math.abs(GRID.key - epoch) < 0.05) return GRID;
        const at = (ra, dec) => {
            const v = vec(ra, dec);
            return m ? [m[0] * v[0] + m[3] * v[1] + m[6] * v[2], m[1] * v[0] + m[4] * v[1] + m[7] * v[2], m[2] * v[0] + m[5] * v[1] + m[8] * v[2]] : v;
        };
        // The date's axes in J2000: at(ra, dec) = cos dec (cos ra X + sin ra Y) + sin dec Z.
        const X = m ? [m[0], m[1], m[2]] : [1, 0, 0], Y = m ? [m[3], m[4], m[5]] : [0, 1, 0], Z = m ? [m[6], m[7], m[8]] : [0, 0, 1];
        const mul = (k, v) => [k * v[0], k * v[1], k * v[2]];
        const lines = [];
        for (let dec = -80; dec <= 80; dec += 10) {
            const pts = []; for (let ra = 0; ra <= 360; ra += 3) pts.push(at(ra, dec));
            const c = Math.cos(dec * DEG);
            lines.push(gridLine(pts, mul(Math.sin(dec * DEG), Z), mul(c, X), mul(c, Y), 0, 3 * DEG));
        }
        for (let ra = 0; ra < 360; ra += 15) {
            const pts = []; for (let dec = -88; dec <= 88; dec += 2) pts.push(at(ra, dec));
            const c = Math.cos(ra * DEG), s = Math.sin(ra * DEG);
            lines.push(gridLine(pts, [0, 0, 0], [c * X[0] + s * Y[0], c * X[1] + s * Y[1], c * X[2] + s * Y[2]], Z, -88 * DEG, 2 * DEG));
        }
        const lab = new Float64Array(24 * 17 * 3);
        for (let h = 0; h < 24; h++) for (let d = 0; d < 17; d++) { const v = at(h * 15, d * 10 - 80); lab.set(v, (h * 17 + d) * 3); }
        GRID.key = epoch; GRID.ofDate = !!m; GRID.trueEq = trueEq; GRID.lines = lines; GRID.m = m; GRID.epoch = epoch; GRID.at = at; GRID.lab = lab;
        GRID.labHor = new Float64Array(lab.length); GRID.labSt = new Int32Array(24 * 17).fill(-1);
        GRID.tag = m ? (trueEq ? ' · true equinox of date (' : ' · mean equinox of date (') + epochText(epoch) + ')' : ' · J2000';
        GRID.tagText = GRID_DEC_TEXT.map(t => t + GRID.tag);
        return GRID;
    }
    // Hours along the grid's equator and degrees down the hour circle nearest the middle of the view; the degree
    // label nearest the middle also says which equinox the grid belongs to, so the two grids cannot be confused.
    function labelEquatorialGrid(grid) {
        const color = grid.ofDate ? 'rgba(214,184,255,0.8)' : 'rgba(150,196,255,0.8)', font = fnt('', 10);
        const m = grid.m, f = cam.f, wide = S.view.fov > 100;
        // The view's centre in the grid's own frame: horizon -> J2000 (M transposed), then J2000 -> date.
        let cx = M[0] * f[0] + M[3] * f[1] + M[6] * f[2], cy = M[1] * f[0] + M[4] * f[1] + M[7] * f[2], cz = M[2] * f[0] + M[5] * f[1] + M[8] * f[2];
        if (m) { const x = m[0] * cx + m[1] * cy + m[2] * cz, y = m[3] * cx + m[4] * cy + m[5] * cz, z = m[6] * cx + m[7] * cy + m[8] * cz; cx = x; cy = y; cz = z; }
        const ra0 = ((Math.round(Math.atan2(cy, cx) * RAD / 15) * 15) + 360) % 360;
        const dec0 = Math.asin(Math.max(-1, Math.min(1, cz / (Math.hypot(cx, cy, cz) || 1)))) * RAD;
        const step = wide ? 20 : 10;
        let tagged = Math.round(dec0 / step) * step;
        tagged = Math.max(-80, Math.min(80, tagged));
        for (let dec = -80; dec <= 80; dec += step) {
            if (dec === 0 && tagged !== 0) continue; // the hour label sits there
            const d = (dec + 80) / 10;
            gridLabel(grid, ra0 / 15, dec, dec === tagged ? grid.tagText[d] : GRID_DEC_TEXT[d], dec === tagged ? PRI.track : PRI.hour, color, font);
        }
        for (let h = 0; h < 24; h += wide ? 2 : 1) if (h * 15 !== ra0 || tagged !== 0) gridLabel(grid, h, 0, GRID_HOUR_TEXT[h], PRI.hour, color, font);
    }
        // One label at a table place (hour h, declination dec): as projEq would place it, its horizon vector kept like
    // the lines' points.
    function gridLabel(grid, h, dec, text, pri, color, font) {
        const i = h * 17 + (dec + 80) / 10, o = 3 * i, lab = grid.lab, hor = grid.labHor;
        if (CONE.on && lab[o] * CONE.x + lab[o + 1] * CONE.y + lab[o + 2] * CONE.z < CONE.cos) return;
        if (grid.labSt[i] !== GRIDHOR.stamp) gridHor(lab, hor, grid.labSt, i);
        if (!projHor(hor[o], hor[o + 1], hor[o + 2]) || P.x < 0 || P.x > S.w || P.y < 0 || P.y > S.h || hidden(P.hx, P.hy, P.hz)) return;
        queueLabel(pri, text, P.x, P.y, 1, color, font, 10, 0);
    }
    // A Julian epoch as a year with one decimal, minus sign for years before 1 BCE (astronomical year numbering).
    function epochText(y) { return (y < 0 ? '−' : '') + Math.abs(y).toFixed(1); }

    // ---------- field of view of an instrument ----------
    // A circle (binoculars, an eyepiece) or a camera frame of the chosen instrument, true to scale, about the view
    // centre or the selected object. The outline is built on the sphere and projected point by point, so it is right
    // in every projection and off-centre; the frame's long side lies level with the horizon unless turned by fovRot.
    const FOV_INK = 'rgba(255,176,96,0.92)';
    function drawFov(ctx) {
        const o = S.opts, w = +o.fovW, hgt = +o.fovH;
        if (!(w > 0) || w > 170) return;
        let c = cam.f;
        if (o.fovOnSelected && S.selected) c = api.horizonOf(S.selected) || c;
        // Level and upward directions at c (the screen's own at the zenith or nadir, where "level" has no meaning).
        let e, n;
        const hz = Math.hypot(c[0], c[1]);
        if (hz > 1e-4) { e = [-c[1] / hz, c[0] / hz, 0]; n = [c[1] * e[2] - c[2] * e[1], c[2] * e[0] - c[0] * e[2], c[0] * e[1] - c[1] * e[0]]; }
        else { e = cam.r; n = cam.u; }
        const rot = (+o.fovRot || 0) * DEG, cr = Math.cos(rot), sr = Math.sin(rot);
        const ax = [e[0] * cr + n[0] * sr, e[1] * cr + n[1] * sr, e[2] * cr + n[2] * sr];
        const ay = [n[0] * cr - e[0] * sr, n[1] * cr - e[1] * sr, n[2] * cr - e[2] * sr];
        const pts = FOV_PTS;
        let np = 0, top = -1;
        const add = (a, b, d) => { // direction c*d + a*ax + b*ay, not yet of unit length
            const x = c[0] * d + ax[0] * a + ay[0] * b, y = c[1] * d + ax[1] * a + ay[1] * b, z = c[2] * d + ax[2] * a + ay[2] * b;
            const k = 1 / Math.hypot(x, y, z);
            if (projHor(x * k, y * k, z * k)) { pts[np * 2] = P.x; pts[np * 2 + 1] = P.y; } else { pts[np * 2] = NaN; pts[np * 2 + 1] = NaN; }
            if (!isNaN(pts[np * 2]) && (top < 0 || pts[np * 2 + 1] < pts[top * 2 + 1])) top = np;
            np++;
        };
        if (hgt > 0) {
            // A lens draws a rectangle on the tangent plane: half-sides tan(w/2), tan(h/2) at unit distance.
            const tx = Math.tan(Math.min(85, w / 2) * DEG), ty = Math.tan(Math.min(85, hgt / 2) * DEG), N = 12;
            for (let i = 0; i < N; i++) add(-tx + 2 * tx * i / N, ty, 1);
            for (let i = 0; i < N; i++) add(tx, ty - 2 * ty * i / N, 1);
            for (let i = 0; i < N; i++) add(tx - 2 * tx * i / N, -ty, 1);
            for (let i = 0; i < N; i++) add(-tx, -ty + 2 * ty * i / N, 1);
        } else {
            const rho = w / 2 * DEG, sn = Math.sin(rho), cs = Math.cos(rho), N = 72;
            for (let i = 0; i < N; i++) add(sn * Math.cos(i * 2 * Math.PI / N), sn * Math.sin(i * 2 * Math.PI / N), cs);
        }
        if (top < 0) return;
        const maxJump = Math.max(S.w, S.h) * 0.75;
        ctx.globalAlpha = 1; ctx.lineJoin = 'round'; ctx.setLineDash([]);
        ctx.beginPath();
        let prev = false, px = 0, py = 0;
        for (let i = 0; i <= np; i++) {
            const x = pts[(i % np) * 2], y = pts[(i % np) * 2 + 1];
            if (isNaN(x)) { prev = false; continue; }
            if (prev && Math.hypot(x - px, y - py) < maxJump) ctx.lineTo(x, y); else ctx.moveTo(x, y);
            prev = true; px = x; py = y;
        }
        ctx.strokeStyle = 'rgba(2,6,14,0.55)'; ctx.lineWidth = 3.2; ctx.stroke();
        ctx.strokeStyle = FOV_INK; ctx.lineWidth = 1.3; ctx.stroke();
        // Its name and size above the highest point of the outline, kept on the screen.
        const text = o.fovName || '';
        if (!text) return;
        const font = fnt('500', 11);
        ctx.font = font; ctx.textBaseline = 'alphabetic';
        const tw = textWidth(ctx, text, font);
        const lx = Math.max(4, Math.min(S.w - tw - 4, pts[top * 2] - tw / 2)), ly = pts[top * 2 + 1] - 7;
        if (ly < 12 || ly > S.h || !boxFree(lx - 3, ly - 11, lx + tw + 3, ly + 4, uiN)) return; // off screen or under the page's overlays
        ctx.strokeStyle = 'rgba(2,4,10,0.72)'; ctx.lineWidth = 3; ctx.strokeText(text, lx, ly);
        ctx.fillStyle = FOV_INK; ctx.fillText(text, lx, ly);
    }
    const FOV_PTS = new Float32Array(2 * 72);

    // Stars are bucketed by (colour, opacity step) and each bucket is filled as one path: a handful of fills per
    // frame instead of one per star.
    const ALPHA_STEPS = 4, BUCKETS = PALETTE_N * (ALPHA_STEPS + 1);
    const bucketHead = new Int32Array(BUCKETS);
    let bucketNext = new Int32Array(0);
    let aidedList = new Int32Array(0);
    function drawStars(ctx, limit, match) {
        const c = S.cat, xyz = c.xyz, hit = S.starHit, mags = c.mag, col = c.color;
        if (bucketNext.length < c.n) { bucketNext = new Int32Array(c.n); aidedList = new Int32Array(c.n); }
        bucketHead.fill(-1);
        let shown = 0, glows = 0, aided = 0;
        // Naked-eye stars are sized and faded against the eye's limit; stars only optical help reaches are rings.
        const eye = match ? SEE.nelm : limit;
        const labelLimit = S.opts.labels ? Math.min(eye - 1.2, 1.0 + 1.6 * Math.log2(Math.max(1, 120 / S.view.fov))) : -99;
        const W = S.w + 4, H = S.h + 4, TAU = 2 * Math.PI;
        const nameFont = fnt('', 11), brightFont = fnt('500', 12);
        const cone = CONE.on, kx = CONE.x, ky = CONE.y, kz = CONE.z, kcos = CONE.cos;
        const moon = ML.on, mx = ML.x, my = ML.y, mz = ML.z, dMag = ML.dMag, spare = ML.spare;
        for (let i = 0; i < c.n; i++) {
            const mag = mags[i];
            if (mag > limit) break; // brightest first
            hit[i * 3 + 2] = 0;
            if (cone && xyz[i * 3] * kx + xyz[i * 3 + 1] * ky + xyz[i * 3 + 2] * kz < kcos) continue; // far off screen
            if (!projEq(xyz[i * 3], xyz[i * 3 + 1], xyz[i * 3 + 2])) continue;
            const x = P.x, y = P.y;
            if (x < -4 || x > W || y < -4 || y > H) continue;
            let m = mag;
            if (moon) {
                const lost = moonLoss(dMag, P.hz, P.hx * mx + P.hy * my + P.hz * mz) - spare;
                if (lost > 0) { m += lost; if (m > limit) continue; }
            }
            if (match) {
                m += extinctionAt(P.hz);
                if (m > limit) continue;
                if (m > eye) {
                    aidedList[aided++] = i;
                    hit[i * 3] = x; hit[i * 3 + 1] = y; hit[i * 3 + 2] = 3;
                    continue;
                }
            }
            const d = eye - m;
            const r = starRadius(m, eye);
            const ci = col[i];
            if (d > 2.4 && glows < MAX_GLOWS) {
                // Soft halo for the brightest stars, in the star's own colour.
                const gr = Math.min(36, r * (2.8 + 0.6 * (d - 2.4)));
                ctx.globalAlpha = Math.min(0.9, 0.32 + 0.14 * (d - 2.4));
                ctx.drawImage(spriteFor(ci), x - gr, y - gr, gr * 2, gr * 2);
                glows++;
            }
            // Stars within 1.25 mag of the limit fade out rather than popping in.
            const level = d > 1.25 ? ALPHA_STEPS : Math.min(ALPHA_STEPS - 1, Math.floor((d / 1.25) * ALPHA_STEPS));
            const bk = ci * (ALPHA_STEPS + 1) + level;
            bucketNext[i] = bucketHead[bk]; bucketHead[bk] = i;
            hit[i * 3] = x; hit[i * 3 + 1] = y; hit[i * 3 + 2] = r + 1;
            shown = i + 1;
            if (m < labelLimit) {
                const name = c.names.get(i);
                if (name && !hidden(P.hx, P.hy, P.hz)) {
                    if (m < 1.5) queueLabel(PRI.star1, name, x, y, r, 'rgba(236,240,250,0.92)', brightFont, 12, 0);
                    else queueLabel(PRI.star, name, x, y, r, 'rgba(214,222,240,0.74)', nameFont, 11, 0);
                }
            }
        }
        let anyCore = false;
        for (let bk = 0; bk < BUCKETS; bk++) {
            let i = bucketHead[bk];
            if (i < 0) continue;
            const level = bk % (ALPHA_STEPS + 1);
            ctx.globalAlpha = level === ALPHA_STEPS ? 1 : 0.22 + 0.78 * (level + 0.5) / ALPHA_STEPS;
            ctx.fillStyle = PALETTE.css[(bk - level) / (ALPHA_STEPS + 1)];
            ctx.beginPath();
            for (; i >= 0; i = bucketNext[i]) {
                const x = hit[i * 3], y = hit[i * 3 + 1], r = hit[i * 3 + 2] - 1;
                if (r < 1.05) ctx.rect(x - r, y - r, r * 2, r * 2);
                else { ctx.moveTo(x + r, y); ctx.arc(x, y, r, 0, TAU); if (r > 2.3) anyCore = true; }
            }
            ctx.fill();
        }
        if (anyCore) { // bright stars burn out to white at the centre; the colour stays at the rim and in the halo
            ctx.globalAlpha = 0.8; ctx.fillStyle = '#ffffff';
            ctx.beginPath();
            for (let i = 0; i < shown; i++) {
                const r = hit[i * 3 + 2] - 1;
                if (r <= 2.3) { if (r > 0 && !match && !moon) break; continue; } // off screen, or (brightest first) no more big ones
                const x = hit[i * 3], y = hit[i * 3 + 1];
                ctx.moveTo(x + r * 0.58, y); ctx.arc(x, y, r * 0.58, 0, TAU);
            }
            ctx.fill();
        }
        if (aided) {
            ctx.globalAlpha = 1; ctx.strokeStyle = AIDED_INK; ctx.lineWidth = 0.9;
            const rr = 1.7 * S.sizeK;
            ctx.beginPath();
            for (let j = 0; j < aided; j++) {
                const i = aidedList[j], x = hit[i * 3], y = hit[i * 3 + 1];
                ctx.moveTo(x + rr, y); ctx.arc(x, y, rr, 0, TAU);
            }
            ctx.stroke();
            shown = Math.max(shown, aidedList[aided - 1] + 1);
        }
        ctx.globalAlpha = 1;
        S.starShown = shown;
    }

    // ---------- faint stars (Tycho-2) ----------
    // The stars the Hipparcos list lacks, to V 10: data/tycho2.bin (layout in scripts/data/build_tycho.py; adapted
    // from the Tycho-2 Catalogue, CC BY-NC 3.0 IGO, credit ESA). The file is fetched the first time the limit passes
    // FAINT_FROM, so a view at default settings never loads it, and each frame unpacks and draws only the tiles in
    // view. Tile t is GSC region t + 1, the first number of a TYC name, so a name leads straight to its tile.
    const FAINT_FROM = 6.6;     // SkyCatalog.BrightLimit: the default limits stop short of it
    const FAINT_BUDGET = 6000;  // faint stars aimed for in one frame; a wide field keeps the brightest of them
    const FAINT_EPOCH_STEP = 20; // years the unpacked positions may be away from the catalogue's epoch
    const MAS = DEG / 3600000;
    const FS = {
        state: 0, ready: null, tiles: 0, n: 0, vmin: 0, pmk: 0,
        dirF: null, dirU: null, off: null, x: null, y: null, id: null, mc: null, pa: null, pd: null,
        cap: null, cum: null, ci: null, xyz: null, done: null, epoch: NaN, vis: null,
        // What the last frame drew: screen x, y, hit radius per star, and its index in the file.
        sx: new Float32Array(0), sk: new Int32Array(0), next: new Int32Array(0), ring: new Int32Array(0),
        shown: 0, selId: null, selK: -1,
    };
    const faintHead = new Int32Array(BUCKETS);
    function loadFaint() {
        if (FS.state) return FS.ready;
        FS.state = 1;
        return FS.ready = (async () => {
            try {
                await afterNextPaint(); // never in the way of a frame
                const ab = await (await fetch('data/tycho2.bin')).arrayBuffer();
                const u8 = new Uint8Array(ab);
                const z = u8.indexOf(0), d0 = z + 1;
                const m = /^ASTROTOOL-TYCHO2 1 tiles=(\d+) stars=(\d+) vmin=([\d.]+) vstep=0\.01 bv0=-0\.50 bvstep=0\.02 pmk=([\d.]+)\n/
                    .exec(new TextDecoder().decode(u8.subarray(0, Math.max(0, z))));
                const T = m ? +m[1] : 0, N = m ? +m[2] : 0;
                if (!m || (d0 & 3) || u8.length !== d0 + 16 * T + 10 * N) throw new Error('unexpected file');
                // The typed-array views below read the file's little-endian values in place.
                if (new Uint8Array(new Uint16Array([1]).buffer)[0] !== 1) throw new Error('big-endian machine');
                const c0 = d0 + 16 * T;
                FS.tiles = T; FS.n = N; FS.vmin = +m[3]; FS.pmk = +m[4];
                FS.dirF = new Float32Array(ab, d0, T * 4); FS.dirU = new Uint16Array(ab, d0, T * 8);
                FS.x = new Uint16Array(ab, c0, N); FS.y = new Uint16Array(ab, c0 + 2 * N, N);
                FS.id = new Uint16Array(ab, c0 + 4 * N, N); FS.mc = new Uint16Array(ab, c0 + 6 * N, N);
                FS.pa = new Int8Array(ab, c0 + 8 * N, N); FS.pd = new Int8Array(ab, c0 + 9 * N, N);
                // Where each tile starts, and a cap that holds it: centre (unit vector) and radius (radians).
                const off = FS.off = new Int32Array(T + 1), cap = FS.cap = new Float32Array(T * 4);
                for (let t = 0, o = 0; t < T; t++) {
                    off[t] = o; o += FS.dirU[t * 8 + 6]; off[t + 1] = o;
                    const ra0 = FS.dirF[t * 4], dec0 = FS.dirF[t * 4 + 1];
                    const ra1 = ra0 + FS.dirU[t * 8 + 4] / 100, dec1 = dec0 + FS.dirU[t * 8 + 5] / 100;
                    let c, rad = 0;
                    if (ra1 - ra0 >= 180) { // a polar tile: a cap about the pole
                        c = [0, 0, dec0 + dec1 < 0 ? -1 : 1];
                        rad = (90 - Math.min(Math.abs(dec0), Math.abs(dec1))) * DEG;
                    } else {
                        const rm = (ra0 + ra1) / 2;
                        c = vec(rm, (dec0 + dec1) / 2);
                        for (const p of [vec(ra0, dec0), vec(ra1, dec0), vec(ra0, dec1), vec(ra1, dec1), vec(rm, dec0), vec(rm, dec1)])
                            rad = Math.max(rad, Math.acos(Math.min(1, c[0] * p[0] + c[1] * p[1] + c[2] * p[2])));
                    }
                    cap[t * 4] = c[0]; cap[t * 4 + 1] = c[1]; cap[t * 4 + 2] = c[2]; cap[t * 4 + 3] = rad;
                }
                if (off[T] !== N) throw new Error('tile counts do not add up');
                // How many stars the whole sky has down to each magnitude step: sets a wide field's limit.
                const cum = FS.cum = new Int32Array(512), mc = FS.mc;
                for (let k = 0; k < N; k++) cum[mc[k] & 511]++;
                for (let i = 1; i < 512; i++) cum[i] += cum[i - 1];
                FS.ci = new Uint8Array(128);
                for (let i = 0; i < 128; i++) FS.ci[i] = bvIndex(i === 127 ? 0.6 : -0.5 + 0.02 * i);
                FS.xyz = new Float32Array(N * 3); FS.done = new Uint8Array(T); FS.vis = new Int32Array(T);
                FS.epoch = NaN;
                FS.state = 2;
                S.dirty = true;
            } catch (e) { console.error('tycho2', e); FS.state = 3; }
        })();
    }
    // J2000-frame unit vectors of a tile's stars at FS.epoch (years from J2000), by proper motion along the sky.
    function unpackTile(t) {
        const o = FS.off[t], end = FS.off[t + 1], xyz = FS.xyz, yrs = FS.epoch * FS.pmk * MAS;
        const ra0 = FS.dirF[t * 4], dec0 = FS.dirF[t * 4 + 1];
        const kx = FS.dirU[t * 8 + 4] / 6553500, ky = FS.dirU[t * 8 + 5] / 6553500;
        for (let k = o; k < end; k++) {
            const ra = (ra0 + FS.x[k] * kx) * DEG, dec = (dec0 + FS.y[k] * ky) * DEG;
            const cd = Math.cos(dec), sd = Math.sin(dec), cr = Math.cos(ra), sr = Math.sin(ra);
            let X = cd * cr, Y = cd * sr, Z = sd;
            const a = FS.pa[k], d = FS.pd[k];
            if (yrs && (a || d)) {
                const ma = (a < 0 ? -a * a : a * a) * yrs, md = (d < 0 ? -d * d : d * d) * yrs;
                X += -ma * sr - md * sd * cr; Y += ma * cr - md * sd * sr; Z += md * cd;
                const n = Math.hypot(X, Y, Z);
                X /= n; Y /= n; Z /= n;
            }
            xyz[k * 3] = X; xyz[k * 3 + 1] = Y; xyz[k * 3 + 2] = Z;
        }
        FS.done[t] = 1;
    }
    function faintEpoch() {
        const ep = S.cat ? S.cat.epoch : 0;
        if (!(Math.abs(ep - FS.epoch) <= FAINT_EPOCH_STEP)) { FS.epoch = ep; FS.done.fill(0); }
    }
    function faintTileOf(k) {
        let lo = 0, hi = FS.tiles - 1;
        while (lo < hi) { const mid = (lo + hi + 1) >> 1; if (FS.off[mid] <= k) lo = mid; else hi = mid - 1; }
        return lo;
    }
    function faintId(k) {
        const id = FS.id[k];
        return `tyc:${faintTileOf(k) + 1}-${id >> 2}-${(id & 3) + 1}`;
    }
    // Index in the file of "tyc:R-N-C", or -1 (also while the file is not here).
    function faintIndex(id) {
        if (FS.state !== 2) return -1;
        if (id === FS.selId) return FS.selK;
        const m = /^tyc:(\d+)-(\d+)-(\d)$/.exec(id);
        let found = -1;
        if (m && +m[1] >= 1 && +m[1] <= FS.tiles) {
            const want = +m[2] * 4 + (+m[3] - 1);
            for (let k = FS.off[+m[1] - 1], end = FS.off[+m[1]]; k < end; k++) if (FS.id[k] === want) { found = k; break; }
        }
        FS.selId = id; FS.selK = found;
        return found;
    }
    function faintVec(id) {
        const k = faintIndex(id);
        if (k < 0) return null;
        faintEpoch();
        const t = faintTileOf(k);
        if (!FS.done[t]) unpackTile(t);
        return [FS.xyz[k * 3], FS.xyz[k * 3 + 1], FS.xyz[k * 3 + 2]];
    }
    // For .NET (details sheet): [RA, Dec (degrees, J2000 frame and epoch), V, B-V (99: unknown), proper motion in
    // RA*cos(Dec) and Dec (mas/yr)] of "tyc:R-N-C", or null. Fetches the file if it is not here yet.
    async function faintStar(id) {
        if (FS.state !== 2) await loadFaint();
        const k = faintIndex(id);
        if (k < 0) return null;
        const t = faintTileOf(k), mc = FS.mc[k], a = FS.pa[k], d = FS.pd[k];
        return [
            (FS.dirF[t * 4] + FS.x[k] * FS.dirU[t * 8 + 4] / 6553500) % 360,
            FS.dirF[t * 4 + 1] + FS.y[k] * FS.dirU[t * 8 + 5] / 6553500,
            Math.round(FS.vmin * 100 + (mc & 511)) / 100,
            (mc >> 9) === 127 ? 99 : Math.round(-50 + 2 * (mc >> 9)) / 100,
            (a < 0 ? -a * a : a * a) * FS.pmk, (d < 0 ? -d * d : d * d) * FS.pmk,
        ];
    }
    function drawFaint(ctx, limit, match) {
        FS.shown = 0;
        if (FS.state !== 2) { if (!FS.state) loadFaint(); return; }
        faintEpoch();
        // Tiles in view: first by the view cone (cheap), then by where the tile's centre falls on the screen. Tiles
        // wholly under the horizon are left out when the ground (or the eye's own limit) hides what is there.
        const cap = FS.cap, off = FS.off, vis = FS.vis, mc = FS.mc, xyz = FS.xyz;
        const vx = CONE.x, vy = CONE.y, vz = CONE.z, R = CONE.R, wide = !CONE.on;
        const under = match || (S.opts.ground && !S.camMode && (S.opts.terrainAlpha ?? 1) >= 1);
        const gn = cam.gn, sc = cam.scale, slack = 1.5 * DEG;
        let nVis = 0, inView = 0;
        for (let t = 0, T = FS.tiles; t < T; t++) {
            const rad = cap[t * 4 + 3];
            if (!wide) {
                const dot = cap[t * 4] * vx + cap[t * 4 + 1] * vy + cap[t * 4 + 2] * vz;
                if (Math.acos(dot > 1 ? 1 : dot < -1 ? -1 : dot) > R + rad) continue;
            }
            if (projEq(cap[t * 4], cap[t * 4 + 1], cap[t * 4 + 2])) {
                if (under && P.hz < -Math.sin(Math.min(1.5, rad + 3 * DEG))) continue;
                // Pixels per radian at the tile's centre, with room for the scale growing towards its far edge.
                const rp = (rad + slack) * 1.4 * (gn ? sc / (P.cz * P.cz) : 2 * sc / (1 + P.cz)) + 4;
                if (P.x < -rp || P.x > S.w + rp || P.y < -rp || P.y > S.h + rp) continue;
            } else if (rad < 0.3) continue; // behind the viewer
            vis[nVis++] = t; inView += off[t + 1] - off[t];
        }
        // A wide field would hold more stars than a frame should draw: keep the brightest.
        let code = Math.floor((limit - FS.vmin) * 100 + 1e-6);
        if (code > 511) code = 511;
        if (code < 0) return;
        const share = inView / FS.n;
        if (FS.cum[code] * share > FAINT_BUDGET) {
            let lo = 0, hi = code;
            while (lo < hi) { const mid = (lo + hi + 1) >> 1; if (FS.cum[mid] * share <= FAINT_BUDGET) lo = mid; else hi = mid - 1; }
            code = Math.min(code, lo - lo % 10); // in steps of 0.1 mag, so panning does not make single stars flicker
        }
        const eye = match ? SEE.nelm : limit;
        const W = S.w + 4, H = S.h + 4, TAU = 2 * Math.PI, vmin = FS.vmin, ci = FS.ci;
        const moon = ML.on, mx = ML.x, my = ML.y, mz = ML.z, dMag = ML.dMag, spare = ML.spare;
        let sx = FS.sx, sk = FS.sk, next = FS.next, ring = FS.ring;
        let n = 0, rings = 0, big = false;
        faintHead.fill(-1);
        for (let v = 0; v < nVis; v++) {
            const t = vis[v];
            let k = off[t];
            const end = off[t + 1];
            if (k === end || (mc[k] & 511) > code) continue;
            if (!FS.done[t]) unpackTile(t);
            for (; k < end; k++) {
                const c = mc[k];
                if ((c & 511) > code) break; // brightest first within a tile
                if (!projEq(xyz[k * 3], xyz[k * 3 + 1], xyz[k * 3 + 2])) continue;
                const x = P.x, y = P.y;
                if (x < -4 || x > W || y < -4 || y > H) continue;
                let m = vmin + (c & 511) / 100, aided = false;
                if (moon) {
                    const lost = moonLoss(dMag, P.hz, P.hx * mx + P.hy * my + P.hz * mz) - spare;
                    if (lost > 0) { m += lost; if (m > limit) continue; }
                }
                if (match) {
                    m += extinctionAt(P.hz);
                    if (m > limit) continue;
                    aided = m > eye;
                }
                if (n === sk.length) {
                    const len = Math.max(2048, n * 2);
                    const grow = (a, l) => { const b = new a.constructor(l); b.set(a); return b; };
                    sx = FS.sx = grow(sx, len * 3); sk = FS.sk = grow(sk, len); next = FS.next = grow(next, len);
                    ring = FS.ring = grow(ring, len);
                }
                sx[n * 3] = x; sx[n * 3 + 1] = y; sk[n] = k;
                if (aided) { sx[n * 3 + 2] = 3; ring[rings++] = n; }
                else {
                    const d = eye - m, r = starRadius(m, eye);
                    const level = d > 1.25 ? ALPHA_STEPS : Math.min(ALPHA_STEPS - 1, Math.floor((d / 1.25) * ALPHA_STEPS));
                    const bk = ci[c >> 9] * (ALPHA_STEPS + 1) + level;
                    next[n] = faintHead[bk]; faintHead[bk] = n;
                    sx[n * 3 + 2] = r + 1;
                    big = true;
                }
                n++;
            }
        }
        if (big) {
            for (let bk = 0; bk < BUCKETS; bk++) {
                let i = faintHead[bk];
                if (i < 0) continue;
                const level = bk % (ALPHA_STEPS + 1);
                ctx.globalAlpha = level === ALPHA_STEPS ? 1 : 0.22 + 0.78 * (level + 0.5) / ALPHA_STEPS;
                ctx.fillStyle = PALETTE.css[(bk - level) / (ALPHA_STEPS + 1)];
                ctx.beginPath();
                for (; i >= 0; i = next[i]) {
                    const x = sx[i * 3], y = sx[i * 3 + 1], r = sx[i * 3 + 2] - 1;
                    if (r < 1.05) ctx.rect(x - r, y - r, r * 2, r * 2);
                    else { ctx.moveTo(x + r, y); ctx.arc(x, y, r, 0, TAU); }
                }
                ctx.fill();
            }
        }
        if (rings) {
            ctx.globalAlpha = 1; ctx.strokeStyle = AIDED_INK; ctx.lineWidth = 0.9;
            const rr = 1.7 * S.sizeK;
            ctx.beginPath();
            for (let j = 0; j < rings; j++) {
                const i = ring[j], x = sx[i * 3], y = sx[i * 3 + 1];
                ctx.moveTo(x + rr, y); ctx.arc(x, y, rr, 0, TAU);
            }
            ctx.stroke();
        }
        ctx.globalAlpha = 1;
        FS.shown = n;
    }

    // Atlas conventions: galaxies as oriented ellipses (rose), open clusters dashed and globulars crossed circles
    // (yellow), planetary nebulae a circle with four ticks (teal), other nebulae a box (green).
    function drawDeepSky(ctx, limit, sky, match, ink) {
        const fov = S.view.fov, ppd = pxPerDeg();
        // Messier and naked-eye objects always; fainter NGC/IC objects as the view narrows.
        const ngcLimit = fov > 60 ? 6 : fov > 30 ? 8.5 : fov > 12 ? 10.5 : 13;
        const font = fnt('', 10), mFont = fnt('500', 10.5);
        ctx.lineWidth = 1;
        for (const d of S.cat.deep) {
            if (!d.messier && d.mag > ngcLimit) continue;
            if (d.messier && fov > 70 && d.mag > 5.5) continue;
            // Against the star limit: 4 mag past it (10.5 at the default 6.5, which keeps every Messier object), but
            // never beyond 12: a chart with stars to 10 is not to be crowded with 13th and 14th magnitude galaxies.
            if (!match && d.mag > Math.min(limit + 4, 12)) continue;
            if (!projEq(d.v[0], d.v[1], d.v[2]) || P.x < -30 || P.x > S.w + 30 || P.y < -30 || P.y > S.h + 30) continue;
            // Matching the user's sky: an extended object needs about a magnitude more than a star of the same total
            // brightness (a rough allowance for its surface brightness); beyond the eye but within reach it is faint.
            let aidedDeep = false;
            if (match) {
                const m = d.mag + 1 + extinctionAt(P.hz) + moonLossHere();
                if (m > limit) continue;
                aidedDeep = m > SEE.nelm;
            }
            ctx.globalAlpha = aidedDeep ? ink * 0.55 : ink;
            const p = [P.x, P.y], h = [P.hx, P.hy, P.hz];
            const rMaj = Math.max(3.5, Math.min(300, d.size / 60 * ppd / 2));
            const rMin = Math.max(2.5, Math.min(300, d.minor / 60 * ppd / 2));
            const t = d.type;
            const galaxy = t === 'g' || t === 's' || t === 'e' || t === 'i';
            const deep = INK.deep, rgb = galaxy ? deep.gal : t === 'oc' || t === 'pos' || t === 'as' || t === 'gc' ? deep.clu : t === 'pn' ? deep.pn : deep.neb;
            ctx.strokeStyle = `rgba(${rgb},${d.messier ? 0.8 : 0.5})`;
            ctx.beginPath();
            if (galaxy) {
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
            else if (t === 'oc' || t === 'pos' || t === 'as') { ctx.setLineDash([2, 2]); ctx.arc(p[0], p[1], rMaj, 0, 2 * Math.PI); }
            else if (t === 'gc') { ctx.arc(p[0], p[1], rMaj, 0, 2 * Math.PI); ctx.moveTo(p[0] - rMaj, p[1]); ctx.lineTo(p[0] + rMaj, p[1]); ctx.moveTo(p[0], p[1] - rMaj); ctx.lineTo(p[0], p[1] + rMaj); }
            else if (t === 'pn') {
                const k = Math.max(3, rMaj * 0.6);
                ctx.arc(p[0], p[1], rMaj, 0, 2 * Math.PI);
                ctx.moveTo(p[0] + rMaj, p[1]); ctx.lineTo(p[0] + rMaj + k, p[1]); ctx.moveTo(p[0] - rMaj, p[1]); ctx.lineTo(p[0] - rMaj - k, p[1]);
                ctx.moveTo(p[0], p[1] + rMaj); ctx.lineTo(p[0], p[1] + rMaj + k); ctx.moveTo(p[0], p[1] - rMaj); ctx.lineTo(p[0], p[1] - rMaj - k);
            }
            else ctx.rect(p[0] - rMaj, p[1] - rMin, rMaj * 2, rMin * 2);
            ctx.stroke(); ctx.setLineDash([]);
            S.hits.push({ id: d.id, name: d.label, x: p[0], y: p[1], r: rMaj + 2, pri: 4 });
            ctx.globalAlpha = ink;
            if (S.opts.labels && (fov < 45 || d.mag < (fov > 120 && !d.messier ? 3.5 : 4.5)) && !hidden(h[0], h[1], h[2]))
                queueLabel(d.messier ? PRI.messier : PRI.deep, d.label, p[0], p[1], Math.min(rMaj, 40), `rgba(${rgb},${d.messier ? 0.9 : 0.7})`, d.messier ? mFont : font, 10, 0);
        }
    }

    // ---------- famous deep looks (optional layer, off by default) ----------
    // Where the famous deep pictures were taken (C#: AstroTool.Core.Sky.FamousDeepLooks, sent once by setDeepLooks):
    // each picture's frame at its true place, size and turn (a circle where no frame is published), plus a small
    // diamond and the name so fields of a few arcminutes can be found zoomed out. About twenty entries; outlines are
    // built once on the sphere (J2000) and only projected per frame, and anything off the screen is skipped. With the
    // layer off nothing is drawn except a selected entry (chosen from search), so it can still be seen.
    const LOOKS = { items: [], byId: new Map() };
    const LOOK_RGB = '196,168,255';
    function setDeepLooks(list) {
        LOOKS.items = (list || []).map(e => {
            const [id, name, ra, dec, w, h, pa, circle] = e;
            const c = vec(ra, dec), a = ra * DEG, d = dec * DEG, t = pa * DEG;
            const east = [-Math.sin(a), Math.cos(a), 0];
            const north = [-Math.sin(d) * Math.cos(a), -Math.sin(d) * Math.sin(a), Math.cos(d)];
            // The picture's top at position angle pa (east of north); its right-hand side 90 degrees clockwise of that
            // on the sky (an unmirrored sky picture: east is to the left of north).
            const up = [0, 1, 2].map(k => east[k] * Math.sin(t) + north[k] * Math.cos(t));
            const right = [0, 1, 2].map(k => -east[k] * Math.cos(t) + north[k] * Math.sin(t));
            const at = (x, y) => { // tangent-plane point c + x right + y up, on the sphere
                const v = [0, 1, 2].map(k => c[k] + x * right[k] + y * up[k]);
                const n = Math.hypot(v[0], v[1], v[2]);
                return [v[0] / n, v[1] / n, v[2] / n];
            };
            const outline = [];
            if (circle) {
                const r = Math.tan(w / 120 * DEG);
                for (let i = 0; i < 32; i++) outline.push(at(r * Math.cos(i * Math.PI / 16), r * Math.sin(i * Math.PI / 16)));
            } else {
                const tx = Math.tan(w / 120 * DEG), ty = Math.tan(h / 120 * DEG), N = 4;
                for (let i = 0; i < N; i++) outline.push(at(-tx + 2 * tx * i / N, ty));
                for (let i = 0; i < N; i++) outline.push(at(tx, ty - 2 * ty * i / N));
                for (let i = 0; i < N; i++) outline.push(at(tx - 2 * tx * i / N, -ty));
                for (let i = 0; i < N; i++) outline.push(at(-tx, -ty + 2 * ty * i / N));
            }
            return { id, name, v: c, outline, halfDeg: (circle ? w : Math.hypot(w, h)) / 120 };
        });
        LOOKS.byId = new Map(LOOKS.items.map(l => [l.id, l]));
        S.dirty = true;
    }
    function drawDeepLooks(ctx, ink) {
        const ppd = pxPerDeg(), all = !!S.opts.deepLooks;
        const font = fnt('600', 10), color = `rgba(${LOOK_RGB},0.95)`;
        ctx.lineWidth = 1.2; ctx.setLineDash([]); ctx.globalAlpha = ink;
        for (const l of LOOKS.items) {
            if (!all && l.id !== S.selected) continue;
            if (!projEq(l.v[0], l.v[1], l.v[2])) continue;
            const x = P.x, y = P.y, hx = P.hx, hy = P.hy, hz = P.hz;
            const rPx = l.halfDeg * ppd;
            if (x < -rPx - 40 || x > S.w + rPx + 40 || y < -rPx - 40 || y > S.h + rPx + 40) continue; // off screen
            ctx.beginPath();
            if (rPx >= 3) traceEqLine(ctx, l.outline, true);
            // The diamond: always for a field too small to see, and at the centre of a larger one.
            const m = rPx < 8 ? 5 : 3;
            ctx.moveTo(x, y - m); ctx.lineTo(x + m, y); ctx.lineTo(x, y + m); ctx.lineTo(x - m, y); ctx.closePath();
            ctx.strokeStyle = 'rgba(2,6,14,0.55)'; ctx.lineWidth = 3; ctx.stroke();
            ctx.strokeStyle = color; ctx.lineWidth = 1.2; ctx.stroke();
            // Tap target: the centre (not the whole frame, so a large one like the Andromeda panorama does not hide
            // the stars and objects inside it).
            S.hits.push({ id: l.id, name: l.name, x, y, r: Math.min(Math.max(rPx, 6), 12), pri: 3 });
            if (S.opts.labels && !hidden(hx, hy, hz) && x > 0 && x < S.w && y > 0 && y < S.h)
                queueLabel(PRI.look, l.name, x, y, Math.min(Math.max(rPx, m), 40), color, font, 10, 0);
        }
    }

    function drawDailyPaths(ctx, f, sky) {
        const font = fnt('', 10);
        for (const path of f.paths) {
            const isSun = path.id === 'sun';
            const pts = [];
            for (let i = 0; i < path.pts.length; i += 2) pts.push(refract(horVec(path.pts[i], path.pts[i + 1])));
            const ink = isSun ? INK.sunPath : INK.moonPath;
            strokeCased(ctx, pts, ink.line, 1.1, isSun ? [] : [4, 4], sky);
            const every = S.view.fov > 120 ? 3 : S.view.fov > 60 ? 2 : 1;
            ctx.fillStyle = ink.mark;
            for (let k = 0; k < path.ticks.length; k++) {
                const t = path.ticks[k], h = pts[t.i];
                if (path.pts[t.i * 2 + 1] < -2 || !projHor(h[0], h[1], h[2])) continue;
                if (P.x < 0 || P.x > S.w || P.y < 0 || P.y > S.h) continue;
                const x = P.x, y = P.y;
                ctx.beginPath(); ctx.arc(x, y, 2, 0, 2 * Math.PI); ctx.fill();
                if (S.opts.labels && k % every === 0 && !hidden(h[0], h[1], h[2]))
                    queueLabel(PRI.hour, t.label, x, y, 2, ink.label, font, 10, 0);
            }
        }
    }

    // Declination lines (ArchaeoLines style): solstices, equinox, cross-quarters (gold), lunar standstills (silver),
    // labelled with their azimuth where they meet the horizon.
    function drawArchaeo(ctx, lines, sky) {
        const font = fnt('500', 11);
        for (const line of lines) {
            const moon = line.frame === 'hor-moon';
            const pts = [];
            for (let i = 0; i < line.pts.length; i += 2) pts.push(refract(horVec(line.pts[i], line.pts[i + 1])));
            const ink = moon ? INK.lunar : INK.solar;
            strokeCased(ctx, pts, ink.line, 1.4, moon ? [6, 3] : [], sky);
            for (const t of line.ticks) {
                const h = pts[t.i];
                if (!projHor(h[0], h[1], h[2]) || P.x < 0 || P.x > S.w || P.y < 0 || P.y > S.h) continue;
                const x = P.x, y = P.y;
                // Ring marker: the crossing point itself stays visible at its centre.
                ctx.fillStyle = 'rgba(8,10,16,0.75)'; ctx.strokeStyle = ink.mark; ctx.lineWidth = 1.5;
                ctx.beginPath(); ctx.arc(x, y, 3.5, 0, 2 * Math.PI); ctx.fill(); ctx.stroke();
                if (S.opts.labels && S.view.fov < 150)
                    queueLabel(PRI.archaeo, t.label, x, y, 4, ink.label, font, 11, 2);
            }
        }
    }

    // The user's own lines (Layers › My lines; Core SkyLines.Build): declination circles solid, azimuth lines dashed,
    // altitude circles dotted, bearings to places dash-dot, each in its chosen colour. Labels queue just after the
    // archaeo lines' and take the same "above the point, on a leader if crowded" placement, so the two sets share
    // the space instead of overprinting.
    const MINE_DASH = { dec: [], az: [8, 4], alt: [2, 4], bearing: [10, 3, 2, 3] };
    function drawMyLines(ctx, lines, sky) {
        const font = fnt('500', 11);
        for (const line of lines) {
            const pts = [];
            for (let i = 0; i < line.pts.length; i += 2) pts.push(refract(horVec(line.pts[i], line.pts[i + 1])));
            const color = line.color || '#4fe0b6';
            strokeCased(ctx, pts, color, 1.4, MINE_DASH[line.kind] || [], sky);
            for (const t of line.ticks) {
                const h = pts[t.i];
                if (!h || !projHor(h[0], h[1], h[2]) || P.x < 0 || P.x > S.w || P.y < 0 || P.y > S.h) continue;
                const x = P.x, y = P.y;
                ctx.fillStyle = 'rgba(8,10,16,0.75)'; ctx.strokeStyle = color; ctx.lineWidth = 1.5;
                ctx.beginPath(); ctx.rect(x - 3, y - 3, 6, 6); ctx.fill(); ctx.stroke(); // square: not an archaeo ring
                if (!S.opts.labels || S.view.fov >= 170) continue;
                // Anchored to the line (QA 2026-12-18: on a leader a bearing's name could sit ~100 px off it): the
                // line's direction on screen at the mark, pointing up the screen, for mode 3's places along it.
                const L = queueLabel(PRI.mine, t.label, x, y, 4, color, font, 11, 3);
                const nb = pts[t.i + 1] || pts[t.i - 1];
                if (nb && projHor(nb[0], nb[1], nb[2])) {
                    let dx = P.x - x, dy = P.y - y;
                    const len = Math.hypot(dx, dy);
                    if (len > 0.01) {
                        if (!pts[t.i + 1]) { dx = -dx; dy = -dy; }
                        if (dy > 0) { dx = -dx; dy = -dy; }
                        L.dx = dx / len; L.dy = dy / len;
                    }
                }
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
        ctx.strokeStyle = INK.track.line; ctx.lineWidth = 1.2; ctx.setLineDash([2, 3]);
        strokeHorLine(ctx, pts, false); ctx.setLineDash([]);
        ctx.fillStyle = INK.track.mark;
        const font = fnt('', 10);
        for (const t of track.ticks) {
            const h = pts[t.i];
            if (!projHor(h[0], h[1], h[2]) || P.x < 0 || P.x > S.w || P.y < 0 || P.y > S.h) continue;
            const x = P.x, y = P.y;
            ctx.beginPath(); ctx.arc(x, y, 2.2, 0, 2 * Math.PI); ctx.fill();
            if (S.opts.labels && !hidden(h[0], h[1], h[2])) queueLabel(PRI.track, t.label, x, y, 2, INK.track.label, font, 10, 0);
        }
    }

    // Layers › ΔT uncertainty: each body's places from ΔT − σ to ΔT + σ (frame.smear: J2000 unit vectors through the
    // drawn disc, DeltaTSpread in Core), as a faint band as wide as the disc, drawn behind it, with a dot at each end.
    // The ends are labelled "ΔT −1σ" and "ΔT +1σ" (the altitude graph's and details sheet's words) when the band is
    // long enough on screen.
    function drawSmear(ctx, f) {
        const ppd = pxPerDeg(), font = fnt('', 10);
        for (const s of f.smear) {
            const b = f.bodies.find(x => x.id === s.id);
            const hs = [];
            for (let i = 0; i + 2 < s.pts.length; i += 3) hs.push(refract(toHor([s.pts[i], s.pts[i + 1], s.pts[i + 2]])));
            if (hs.length < 2) continue;
            const a = project(hs[0]), z = project(hs[hs.length - 1]);
            if (!a || !z || (!onScreen(a, 80) && !onScreen(z, 80))) continue;
            const len = Math.hypot(z[0] - a[0], z[1] - a[1]);
            if (len < 2) continue;
            const isMoon = s.id === 'moon', isSun = s.id === 'sun';
            const rgb = isMoon ? '226,226,214' : isSun ? '255,226,150' : hexRgb(b ? b.color : '#ffffff');
            ctx.save();
            ctx.lineCap = 'round'; ctx.lineJoin = 'round';
            ctx.strokeStyle = `rgba(${rgb},${isMoon || isSun ? 0.2 : 0.28})`;
            ctx.lineWidth = Math.max(isMoon || isSun ? 5 : 3, s.diamDeg * ppd);
            strokeHorLine(ctx, hs, false);
            ctx.strokeStyle = `rgba(${rgb},0.45)`; ctx.lineWidth = 1; ctx.setLineDash([2, 3]);
            strokeHorLine(ctx, hs, false); ctx.setLineDash([]);
            ctx.fillStyle = `rgba(${rgb},0.75)`;
            for (const p of [a, z]) { ctx.beginPath(); ctx.arc(p[0], p[1], 2, 0, 2 * Math.PI); ctx.fill(); }
            ctx.restore();
            if (S.opts.labels && (isMoon || isSun) && len > 40) {
                const h0 = hs[0], h1 = hs[hs.length - 1];
                if (!hidden(h0[0], h0[1], h0[2])) queueLabel(PRI.track, 'ΔT −1σ', a[0], a[1], 3, `rgba(${rgb},0.8)`, font, 10, 0);
                if (!hidden(h1[0], h1[1], h1[2])) queueLabel(PRI.track, 'ΔT +1σ', z[0], z[1], 3, `rgba(${rgb},0.8)`, font, 10, 0);
            }
        }
    }
    function hexRgb(hex) {
        const n = parseInt(hex.slice(1), 16);
        return `${n >> 16 & 255},${n >> 8 & 255},${n & 255}`;
    }

    // Disc centred on the current origin: lit part towards +x, terminator an ellipse.
    function phasedDisc(ctx, r, illum, lit, dark) {
        ctx.fillStyle = dark; ctx.beginPath(); ctx.arc(0, 0, r, 0, 2 * Math.PI); ctx.fill();
        const k = 2 * illum - 1;
        ctx.fillStyle = lit; ctx.beginPath();
        ctx.arc(0, 0, r, -Math.PI / 2, Math.PI / 2, false);
        ctx.ellipse(0, 0, Math.max(0.01, Math.abs(k) * r), r, 0, Math.PI / 2, 3 * Math.PI / 2, k < 0);
        ctx.fill();
    }
    function shade(hex, k) {
        const n = parseInt(hex.slice(1), 16);
        return `rgb(${Math.round((n >> 16 & 255) * k)},${Math.round((n >> 8 & 255) * k)},${Math.round((n & 255) * k)})`;
    }

    // Shape of the Sun's or Moon's disc near the horizon: refraction lifts the lower limb more than the upper,
    // so the disc is squashed vertically. Returns false when the effect is below a pixel or refraction is off.
    const SQ = { x: 0, y: 0, ry: 0, rot: 0 };
    function squash(h0, radDeg, r) {
        if (!S.opts.refraction || r < 5) return false;
        const horiz = Math.hypot(h0[0], h0[1]);
        const alt = Math.atan2(h0[2], horiz) * RAD;
        if (alt > 20 || alt < -3 || horiz < 1e-6) return false;
        const az = Math.atan2(h0[1], h0[0]) * RAD;
        const up = alt + radDeg + refraction(alt + radDeg), lo = alt - radDeg + refraction(alt - radDeg);
        if (!projAzAlt(az, up)) return false;
        const ux = P.x, uy = P.y;
        if (!projAzAlt(az, lo)) return false;
        const ry = Math.hypot(ux - P.x, uy - P.y) / 2;
        if (r - ry < 0.4) return false;
        SQ.x = (ux + P.x) / 2; SQ.y = (uy + P.y) / 2; SQ.ry = ry;
        SQ.rot = Math.atan2(P.y - uy, P.x - ux) - Math.PI / 2; // rotation taking screen-down to "towards the nadir"
        return true;
    }

    function drawBodies(ctx, f, sky, match) {
        const ppd = pxPerDeg();
        const hor = {};
        for (const b of f.bodies) hor[b.id] = toHor(b.v);
        const sunH = hor.sun;
        const jup = f.bodies.find(b => b.id === 'jupiter');
        const jupP = jup ? project(refract(hor.jupiter)) : null;
        const jupR = jup ? Math.max(2, jup.diamDeg / 2 * ppd) : 0;
        const font = fnt('600', 12.5), moonFont = fnt('', 11);
        // Draw far-to-near so the Moon covers planets behind it.
        const order = f.bodies.slice().sort((a, b) => (a.kind === 'moon') - (b.kind === 'moon') || (a.kind === 'sun') - (b.kind === 'sun'));
        for (const b of order) {
            const h = refract(hor[b.id]);
            const p = project(h);
            if (!onScreen(p, 60)) continue;
            // Discs are drawn at their true angular size; below a few pixels a marker of minimum size stands in.
            const trueR = b.diamDeg / 2 * ppd * 2 / (1 + p[2]);
            const x = p[0], y = p[1];
            let r, pri = 2, aidedBody = false;
            if (match && b.kind !== 'sun' && b.kind !== 'moon') {
                // Same test as the stars: lost below the eye's limit unless optical help reaches it (the selected
                // object always stays, so a search result never vanishes).
                const m = b.mag + extinctionAt(h[2]) + (ML.on ? moonLoss(ML.dMag, h[2], h[0] * ML.x + h[1] * ML.y + h[2] * ML.z) : 0);
                if (m > SEE.nelm + SEE.reach && b.id !== S.selected) continue;
                aidedBody = m > SEE.nelm;
            }
            if (b.kind === 'sun') { r = Math.max(3.5, trueR); pri = 1; }
            else if (b.kind === 'moon') { r = Math.max(4, trueR); pri = 1; }
            else if (b.kind === 'satellite') {
                if (!jupP || Math.hypot(x - jupP[0], y - jupP[1]) < jupR + 3) continue; // hidden in Jupiter's glare at this scale
                r = Math.max(1.2, trueR); pri = 3;
            } else {
                if (sky.day > 0.5 && b.mag > -3.5 && b.mag > sky.limit) continue;
                r = Math.max(starRadius(b.mag, 6) * 0.9, trueR);
            }
            const sq = (b.kind === 'sun' || b.kind === 'moon') && squash(hor[b.id], b.diamDeg / 2, trueR);
            if (aidedBody && trueR < 4) { // a ring, like the stars that need binoculars
                r = Math.max(2.2, Math.min(r, 3.5));
                ctx.strokeStyle = AIDED_INK; ctx.lineWidth = 1.1;
                ctx.beginPath(); ctx.arc(x, y, r, 0, 2 * Math.PI); ctx.stroke();
            } else if (b.kind === 'sun') {
                // Reddened and dimmed by the atmosphere near the horizon.
                const alt = Math.asin(Math.max(-1, Math.min(1, h[2]))) * RAD;
                const k = Math.pow(clamp01((alt + 1) / 14), 0.6);
                const cr = 255, cg = Math.round(150 + 96 * k), cb = Math.round(72 + 142 * k);
                const gr = Math.max(r * 3.2, 20);
                const g = ctx.createRadialGradient(x, y, r * 0.6, x, y, gr);
                g.addColorStop(0, `rgba(${cr},${cg},${cb},0.55)`); g.addColorStop(0.35, `rgba(${cr},${cg},${cb},0.16)`); g.addColorStop(1, `rgba(${cr},${cg},${cb},0)`);
                ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, gr, 0, 2 * Math.PI); ctx.fill();
                ctx.save();
                if (sq) { ctx.translate(SQ.x, SQ.y); ctx.rotate(SQ.rot); ctx.scale(1, SQ.ry / trueR); } else ctx.translate(x, y);
                if (r > 7) { // limb darkening
                    const lg = ctx.createRadialGradient(0, 0, 0, 0, 0, r);
                    lg.addColorStop(0, `rgb(${cr},${Math.min(255, cg + 8)},${Math.min(255, cb + 20)})`); lg.addColorStop(0.7, `rgb(${cr},${cg},${cb})`);
                    lg.addColorStop(1, `rgb(${Math.round(cr * 0.97)},${Math.round(cg * 0.84)},${Math.round(cb * 0.7)})`);
                    ctx.fillStyle = lg;
                } else ctx.fillStyle = `rgb(${cr},${cg},${cb})`;
                ctx.beginPath(); ctx.arc(0, 0, r, 0, 2 * Math.PI); ctx.fill();
                ctx.restore();
            } else if (b.kind === 'moon' || (trueR > 4 && b.illum < 0.995)) { // a phase only on a disc that is really resolved
                const h0 = hor[b.id];
                const q = [h0[0] + 0.02 * (sunH[0] - h0[0]), h0[1] + 0.02 * (sunH[1] - h0[1]), h0[2] + 0.02 * (sunH[2] - h0[2])];
                const pq = project(refract(q));
                const ang = pq ? Math.atan2(pq[1] - y, pq[0] - x) : 0;
                const isMoon = b.kind === 'moon';
                if (isMoon && sky.day < 0.6 && r < 60) { // moonlight glow, stronger for a fuller Moon
                    const gr = Math.max(r * 2.6, 14);
                    const g = ctx.createRadialGradient(x, y, r * 0.8, x, y, gr);
                    g.addColorStop(0, `rgba(226,230,240,${(0.3 * b.illum * (1 - sky.day)).toFixed(3)})`); g.addColorStop(1, 'rgba(226,230,240,0)');
                    ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, gr, 0, 2 * Math.PI); ctx.fill();
                }
                ctx.save();
                if (sq) { ctx.translate(SQ.x, SQ.y); ctx.rotate(SQ.rot); ctx.scale(1, SQ.ry / trueR); ctx.rotate(ang - SQ.rot); }
                else { ctx.translate(x, y); ctx.rotate(ang); }
                // The unlit part takes the sky's colour by day (it is not darker than the sky in front of it).
                const dark = isMoon ? (sky.day > 0.5 ? 'rgba(120,150,190,0.35)' : '#262a33') : 'rgba(40,40,46,0.9)';
                phasedDisc(ctx, r, b.illum, isMoon ? '#efeee6' : b.color, dark);
                ctx.restore();
            } else {
                if (r > 4.5 && b.kind !== 'satellite') { // limb darkening on a resolved planet disc
                    const lg = ctx.createRadialGradient(x, y, 0, x, y, r);
                    lg.addColorStop(0, b.color); lg.addColorStop(0.6, b.color); lg.addColorStop(1, shade(b.color, 0.62));
                    ctx.fillStyle = lg;
                } else {
                    if (b.kind !== 'satellite' && trueR < r && b.mag < 1.5 && sky.day < 0.8) { // unresolved bright planet: same halo as a star
                        const d = 6 - b.mag, gr = Math.min(30, r * (2.6 + 0.5 * (d - 2.4)));
                        const g = ctx.createRadialGradient(x, y, r * 0.5, x, y, gr);
                        g.addColorStop(0, 'rgba(255,246,224,0.4)'); g.addColorStop(0.4, 'rgba(255,246,224,0.1)'); g.addColorStop(1, 'rgba(255,246,224,0)');
                        ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, gr, 0, 2 * Math.PI); ctx.fill();
                    }
                    ctx.fillStyle = b.color;
                }
                ctx.beginPath(); ctx.arc(x, y, r, 0, 2 * Math.PI); ctx.fill();
            }
            S.hits.push({ id: b.id, name: b.name, x, y, r: r + 2, pri });
            const rr = Math.min(r, 80);
            if (b.kind !== 'satellite' || S.view.fov < 4) addBox(x - rr, y - rr, x + rr, y + rr);
            if (S.opts.labels && !hidden(h[0], h[1], h[2])) {
                if (b.kind === 'satellite') { if (S.view.fov < 4) queueLabel(PRI.moonlet, b.name, x, y, r, 'rgba(232,230,220,0.9)', moonFont, 11, 0); }
                else queueLabel(PRI.body, b.name, x, y, S.selected === b.id ? Math.max(11, rr + 7) + 1 : rr, b.kind === 'sun' ? '#ffe9a0' : '#f6f2e6', font, 12.5, 0, true);
            }
        }
    }

    // ---------- ground and horizon ----------
    // One horizon point -> screen, valid all the way round (points far behind the viewer are pulled in radially,
    // which keeps their direction, so the outline stays a proper closed curve). False only at the exact antipode.
    const RMAX = 2e5;
    function horizonXY(azDeg, altDeg) {
        const az = azDeg * DEG, alt = altDeg * DEG, c = Math.cos(alt);
        const x = c * Math.cos(az), y = c * Math.sin(az), z = Math.sin(alt);
        const f = cam.f, r = cam.r, u = cam.u;
        const cz = x * f[0] + y * f[1] + z * f[2];
        if (cz < -0.9999999) return false;
        const k = 2 / (1 + cz) * cam.scale;
        let X = k * (x * r[0] + y * r[1]), Y = k * (x * u[0] + y * u[1] + z * u[2]);
        const rad = Math.hypot(X, Y);
        if (rad > RMAX) { X *= RMAX / rad; Y *= RMAX / rad; }
        P.x = cam.cx + X * cam.cosR - Y * cam.sinR;
        P.y = cam.cy - (X * cam.sinR + Y * cam.cosR);
        return true;
    }
    // Trace the visible horizon once round, starting behind the viewer. Segments that cross the screen are
    // subdivided so the curve is exact at any zoom. Returns true when the ground is the outside of the curve.
    function traceHorizon(ctx) {
        const az0 = Math.round(S.view.az + 180) % 360;
        const anti = -S.view.alt;
        let a0 = HZ.alt[az0];
        // If the curve passes (nearly) through the point directly behind the viewer, route it just below that point.
        if (Math.abs(a0 - anti) < 1.5) a0 = anti - 3;
        const outside = a0 > anti;
        let px = 0, py = 0, pa = a0, started = false;
        const m = 60, W = S.w + m, H = S.h + m;
        for (let i = 0; i <= 360; i++) {
            const az = az0 + i, alt = i === 0 || i === 360 ? a0 : HZ.alt[az % 360];
            if (!horizonXY(az, alt)) continue;
            const x = P.x, y = P.y;
            if (!started) { ctx.moveTo(x, y); started = true; }
            else {
                const len = Math.hypot(x - px, y - py);
                if (len > 50 && Math.max(x, px) > -m && Math.min(x, px) < W && Math.max(y, py) > -m && Math.min(y, py) < H) {
                    const n = Math.min(64, Math.ceil(len / 40));
                    for (let j = 1; j < n; j++) {
                        const t = j / n;
                        if (horizonXY(az - 1 + t, pa + t * (alt - pa))) ctx.lineTo(P.x, P.y);
                    }
                }
                ctx.lineTo(x, y);
            }
            px = x; py = y; pa = alt;
        }
        ctx.closePath();
        return outside;
    }
    function drawGround(ctx, sky, terrain = 1) {
        ctx.beginPath();
        const outside = traceHorizon(ctx);
        if (outside) { const big = RMAX * 2; ctx.rect(-big, -big, 2 * big, 2 * big); }
        ctx.fillStyle = sky.ground;
        ctx.fill('evenodd');
        ctx.globalAlpha = terrain;
        if (HZ.profile) {
            // The astronomical horizon (altitude 0) under a measured skyline, for reference.
            ctx.strokeStyle = INK.horizon0; ctx.lineWidth = 1;
            strokeHorLine(ctx, HORIZON0, false);
        }
        ctx.beginPath();
        traceHorizon(ctx);
        ctx.lineJoin = 'round';
        ctx.strokeStyle = sky.day > 0.5 ? INK.skyline.day : INK.skyline.night; ctx.lineWidth = HZ.profile ? 1.5 : 1.2;
        ctx.stroke();
        if (S.opts.horizonBand && HZ.profile) drawHorizonBand(ctx);
        ctx.globalAlpha = 1;
    }

    // Layers › Skyline ± band: the profile's altitude ± (frame.horizonErr, per whole degree, -1 = not stated) as a faint
    // band about the skyline, one quad per degree. Only quads with a corner close to the point straight behind the view
    // are skipped: there the projection runs off to infinity (and horizonXY pulls points in radially), so a quad could
    // smear across the screen. Such a corner is at least ~20 screen radii out, never on screen. (The cut used to be at
    // 107 degrees from the view centre, which is on screen in a wide view looking steeply down, so the band ended in a
    // straight edge there while the skyline went on; QA 2026-12-18.)
    const BAND_BEHIND = -0.95;
    function bandXY(azDeg, altDeg) {
        const az = azDeg * DEG, alt = altDeg * DEG, c = Math.cos(alt);
        const f = cam.f;
        if (c * Math.cos(az) * f[0] + c * Math.sin(az) * f[1] + Math.sin(alt) * f[2] < BAND_BEHIND) return false;
        return horizonXY(azDeg, altDeg);
    }
    function drawHorizonBand(ctx) {
        const err = S.frame && S.frame.horizonErr;
        if (!err || err.length < 361) return;
        const m = 60, W = S.w + m, H = S.h + m;
        ctx.beginPath();
        for (let a = 0; a < 360; a++) {
            const e0 = err[a], e1 = err[a + 1];
            if (!(e0 > 0) || !(e1 > 0)) continue;
            const h0 = HZ.alt[a], h1 = HZ.alt[a + 1];
            if (!bandXY(a, h0 + e0)) continue; const x0 = P.x, y0 = P.y;
            if (!bandXY(a + 1, h1 + e1)) continue; const x1 = P.x, y1 = P.y;
            if (!bandXY(a + 1, h1 - e1)) continue; const x2 = P.x, y2 = P.y;
            if (!bandXY(a, h0 - e0)) continue; const x3 = P.x, y3 = P.y;
            if (Math.max(x0, x1, x2, x3) < -m || Math.min(x0, x1, x2, x3) > W || Math.max(y0, y1, y2, y3) < -m || Math.min(y0, y1, y2, y3) > H) continue;
            ctx.moveTo(x0, y0); ctx.lineTo(x1, y1); ctx.lineTo(x2, y2); ctx.lineTo(x3, y3); ctx.closePath();
        }
        ctx.fillStyle = 'rgba(255,214,120,0.16)';
        ctx.fill('nonzero');
    }

    // Camera mode: the site's skyline as a bright outline to hold against the real one in the picture. Uses the
    // profile's own points (a computed terrain skyline is finer than the 1-degree table used for the ground).
    const OUTLINE = { src: undefined, pts: [] };
    function drawSkylineOutline(ctx) {
        const prof = S.frame && S.frame.horizon ? S.frame.horizon : null;
        if (prof !== OUTLINE.src) {
            OUTLINE.src = prof; OUTLINE.pts = [];
            const n = prof ? prof.length >> 1 : 0;
            if (n >= 2) for (let i = 0; i < n; i++) OUTLINE.pts.push(horVec(prof[i * 2], prof[i * 2 + 1]));
            else for (let a = 0; a < 360; a += 0.5) OUTLINE.pts.push(horVec(a, 0));
        }
        ctx.lineJoin = 'round'; ctx.lineCap = 'round';
        ctx.strokeStyle = 'rgba(0,0,0,0.55)'; ctx.lineWidth = 5;
        strokeHorLine(ctx, OUTLINE.pts, true);
        ctx.strokeStyle = S.matching ? 'rgba(255,224,90,1)' : 'rgba(255,214,80,0.85)'; ctx.lineWidth = S.matching ? 2.5 : 2;
        strokeHorLine(ctx, OUTLINE.pts, true);
        ctx.lineCap = 'butt';
    }

    // Skyline trace (W35): the stretches traced so far, sky blue over a dark under-stroke so it reads against the
    // yellow outline and the picture. Each stretch is drawn on its own: gaps are not joined.
    function drawTrace(ctx) {
        ctx.lineJoin = 'round'; ctx.lineCap = 'round';
        for (const run of S.trace) {
            ctx.strokeStyle = 'rgba(0,0,0,0.6)'; ctx.lineWidth = 5.5;
            strokeHorLine(ctx, run, false);
            ctx.strokeStyle = 'rgba(86,180,233,1)'; ctx.lineWidth = 3;
            strokeHorLine(ctx, run, false);
        }
        ctx.lineCap = 'butt';
    }

    // Azimuth scale along the astronomical horizon: ticks into the ground, spacing chosen from the zoom
    // (down to 0.1 deg), cardinal points named, degrees from north through east.
    const MINOR_STEPS = [0.1, 0.5, 1, 5, 15], LABEL_STEPS = [0.5, 1, 5, 15, 45]; // every step divides 45
    const CARDINALS = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'];
    function drawAzimuthScale(ctx, sky) {
        const v = S.view;
        const ppd = pxPerDeg() * 2 / (1 + Math.cos(v.alt * DEG)); // along the horizon where it is nearest the view centre
        let minor = 45, label = 45;
        for (const s of MINOR_STEPS) if (s * ppd >= 7) { minor = s; break; }
        for (const s of LABEL_STEPS) if (s * ppd >= 68 && s >= minor) { label = s; break; }
        const mid = minor === 1 ? 5 : minor === 0.1 ? 0.5 : minor === 5 ? 15 : 0;
        let from = 0, count = Math.round(360 / minor);
        if (minor < 1) { // zoomed in: only the stretch near the view
            const span = Math.min(180, v.fov * 3);
            from = Math.floor((v.az - span) / minor); count = Math.ceil(2 * span / minor);
        }
        const dAlt = Math.min(0.5, v.fov / 60);
        const tick = 'rgba(255,196,128,0.75)';
        const numFont = fnt('', 10.5), cardFont = fnt('700', 13), interFont = fnt('600', 11.5);
        const perLabel = Math.round(label / minor), perMid = mid ? Math.round(mid / minor) : 0, per45 = Math.round(45 / minor);
        ctx.strokeStyle = tick; ctx.lineWidth = 1; ctx.textBaseline = 'middle';
        ctx.lineJoin = 'round';
        let font = '';
        for (let i = 0; i < count; i++) {
            const k = from + i;
            const az = k * minor;
            if (!projAzAlt(az, 0) || P.cz < -0.5) continue;
            const x = P.x, y = P.y;
            if (x < -2 || x > S.w + 2 || y < -2 || y > S.h + 2) continue;
            if (!projAzAlt(az, -dAlt)) continue;
            let nx = P.x - x, ny = P.y - y;
            const nl = Math.hypot(nx, ny) || 1; nx /= nl; ny /= nl;
            const isCard = k % per45 === 0;
            const isLabel = k % perLabel === 0 || isCard;
            const len = isLabel ? 9 : perMid && k % perMid === 0 ? 6 : 3.5;
            ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + nx * len, y + ny * len); ctx.stroke();
            if (!isLabel) continue;
            const a = ((az % 360) + 360) % 360;
            const deg = (label < 1 ? a.toFixed(1) : String(Math.round(a))) + '°';
            let text = deg, f = numFont, color = 'rgba(255,208,150,0.82)', size = 10.5 * TS;
            if (isCard) {
                const ci = Math.round(a / 45) % 8;
                text = label <= 15 ? CARDINALS[ci] + ' ' + deg : CARDINALS[ci];
                if (ci % 2 === 0) { f = cardFont; color = '#ffb35c'; size = 13 * TS; } else { f = interFont; color = 'rgba(255,190,120,0.85)'; size = 11.5 * TS; }
            }
            if (f !== font) { font = f; ctx.font = f; }
            const w = textWidth(ctx, text, f);
            const half = Math.abs(nx) * w / 2 + Math.abs(ny) * size / 2;
            let cx = 0, cy = 0, x0 = 0, y0 = 0, x1 = 0, y1 = 0, ok = false, inside = false;
            for (let side = 0; side < 2 && !ok; side++) { // below the horizon if it fits on screen, else just above it
                const off = side === 0 ? len + 5 + half : -(4 + half);
                cx = x + nx * off; cy = y + ny * off;
                x0 = cx - w / 2 - 3; y0 = cy - size / 2 - 2; x1 = cx + w / 2 + 3; y1 = cy + size / 2 + 2;
                ok = x0 >= 0 && x1 <= S.w && y0 >= 0 && y1 <= S.h;
                inside = side === 1;
            }
            if (!ok || !boxFree(x0, y0, x1, y1)) continue;
            addBox(x0, y0, x1, y1);
            if (!S.opts.ground || inside) { ctx.strokeStyle = 'rgba(2,4,10,0.7)'; ctx.lineWidth = 3; ctx.strokeText(text, cx - w / 2, cy); ctx.strokeStyle = tick; ctx.lineWidth = 1; }
            ctx.fillStyle = color;
            ctx.fillText(text, cx - w / 2, cy);
        }
        ctx.textBaseline = 'alphabetic';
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
        if (id.startsWith('tyc:')) {
            const v = faintVec(id);
            const p = v && project(refract(toHor(v)));
            return p ? [p[0], p[1], 4] : null;
        }
        if (id.startsWith('look:')) {
            const l = LOOKS.byId.get(id);
            const p = l && project(refract(toHor(l.v)));
            return p ? [p[0], p[1], 6] : null;
        }
        return null;
    }
    function drawSelection(ctx) {
        const s = selectedScreenPos();
        if (!s || !onScreen(s, 20)) return;
        const r = Math.max(11, s[2] + 7);
        ctx.lineCap = 'round';
        for (let pass = 0; pass < 2; pass++) {
            ctx.strokeStyle = pass ? '#7fd4ff' : 'rgba(2,6,14,0.6)'; ctx.lineWidth = pass ? 1.8 : 3.6;
            for (let k = 0; k < 4; k++) {
                ctx.beginPath(); ctx.arc(s[0], s[1], r, k * Math.PI / 2 + 0.3, (k + 1) * Math.PI / 2 - 0.3); ctx.stroke();
            }
        }
        ctx.lineCap = 'butt';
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
            const sx = FS.sx;
            for (let j = 0; j < FS.shown; j++) {
                const d = Math.hypot(sx[j * 3] - x, sx[j * 3 + 1] - y) - sx[j * 3 + 2];
                if (d > tol) continue;
                const score = Math.max(d, 0) + 6 + (FS.vmin + (FS.mc[FS.sk[j]] & 511) / 100) * 0.8;
                if (score < bestScore) { bestScore = score; best = faintId(FS.sk[j]); }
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
            S.gesture = { pinch: Math.hypot(a.x - b.x, a.y - b.y), fov0: S.view.fov, scale0: S.camScale, moved: true };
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
            if (d > 10 && S.camMode) { S.camScale = Math.max(0.7, Math.min(1.4, g.scale0 * d / g.pinch)); S.dirty = true; }
            else if (d > 10) { S.view.fov = g.fov0 * g.pinch / d; clampView(); S.dirty = true; notifyView(); }
            return;
        }
        // A finger that slid is no tap, in the live sky too (where it does not turn the view).
        if (Math.hypot(e.offsetX - g.x0, e.offsetY - g.y0) > 6) g.moved = true;
        if (S.arMode) return;
        const dx = e.offsetX - g.lastX, dy = e.offsetY - g.lastY;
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
        if (g && g.pinch && S.camMode && S.dotnet) S.dotnet.invokeMethodAsync('OnCameraScale', S.camScale).catch(() => { });
        if (g && !g.moved && !g.pinch && performance.now() - g.t0 < 600) {
            const id = hitTest(e.offsetX, e.offsetY);
            tapped(id);
        }
    }
    // The system took the touch (an edge swipe for the bars or back, a scroll): never a tap.
    function onPointerCancel(e) {
        if (S.gesture) S.gesture.moved = true;
        onPointerUp(e);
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
        if (S.camMode) { S.camScale = Math.max(0.7, Math.min(1.4, S.camScale / factor)); S.dirty = true; return; }
        S.view.fov *= factor; clampView(); S.dirty = true; notifyView();
    }
    function onResize() {
        if (!S.canvas) return;
        const r = S.canvas.getBoundingClientRect();
        S.dpr = window.devicePixelRatio || 1;
        S.w = r.width; S.h = r.height;
        S.canvas.width = Math.round(r.width * S.dpr);
        S.canvas.height = Math.round(r.height * S.dpr);
        uiAt = -1e9; // the overlays moved with the window: read their rectangles again
        S.dirty = true;
    }

    // How long a still view may wait before it is drawn again because the sky has turned (ms). Nothing but the clock
    // moves it then, 15 arcseconds a second of time, which at a wide field is a hundredth of a pixel a second: the
    // wait is the time the sky takes to move half a device pixel at this zoom (a third more is allowed for the
    // edges of the stereographic view, where the scale is larger), between 33 ms and IDLE_MAX. Zoomed in, that is
    // as smooth as before; at a wide field the view is drawn when a frame arrives from .NET (every 5 s at real
    // time: the planets, the Moon, twilight) and otherwise left alone. A touch, an animation, the live sky and a
    // new frame all set S.dirty and are drawn on the next display frame as before.
    const IDLE_MAX = 5000, SKY_DEG_PER_S = 360 / 86164.09;
    function idleInterval() {
        const rate = S.frame ? Math.abs(S.frame.rate) : 0;
        if (rate === 0) return 1e9;
        if (rate > 30 || !cam) return 33;
        const pxPerS = rate * SKY_DEG_PER_S * pxPerDeg() * 1.33;
        return Math.max(33, Math.min(IDLE_MAX, 500 / ((S.dpr || 1) * pxPerS)));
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
        // Live sky: the phone's attitude arrives 20-50 times a second; ease the view towards the latest reading on
        // every display frame (time constant 60 ms), so motion is smooth at the screen's rate and sensor jitter is
        // damped. On the owner's phone the view ran at ~22 fps when each reading was drawn as it came.
        if (S.att) {
            const a = S.att, dt = Math.min(0.1, Math.max(0, now - S.attT) / 1000);
            S.attT = now;
            const k = 1 - Math.exp(-dt / 0.06);
            const daz = ((a.az - S.view.az + 540) % 360) - 180, dalt = a.alt - S.view.alt;
            const droll = ((a.roll - S.view.roll + 540) % 360) - 180;
            if (Math.abs(daz) + Math.abs(dalt) + Math.abs(droll) < 0.005) {
                S.view.az = a.az; S.view.alt = a.alt; S.view.roll = a.roll; S.att = null;
            } else {
                S.view.az = (S.view.az + daz * k + 360) % 360; S.view.alt += dalt * k;
                S.view.roll = ((S.view.roll + droll * k + 540) % 360) - 180;
            }
            clampView(); S.dirty = true; notifyView();
        }
        if (S.dirty || now - S.lastDraw > idleInterval()) {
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
            S.canvas.addEventListener('pointercancel', onPointerCancel);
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
                S.canvas.removeEventListener('pointercancel', onPointerCancel);
                S.canvas.removeEventListener('wheel', onWheel);
            }
            api.stopCamera();
            S.mirror = false; S.chart = false; S.camMode = false; S.matching = false;
            S.canvas = null; S.ctx = null; S.dotnet = null; S.pointers.clear();
        },
        hasCatalog() { return !!S.cat; },
        catalogEpoch() { return S.cat ? S.cat.epoch : null; },
        catalogState,
        afterNextPaint,
        // Performance summary since the last call (JSON), and what the device's web view is.
        perfTake,
        perfDevice() {
            return JSON.stringify({ ua: navigator.userAgent, screen: [screen.width, screen.height], dpr: window.devicePixelRatio,
                cores: navigator.hardwareConcurrency || 0, memGB: navigator.deviceMemory || 0 });
        },
        setCatalog,
        faintStar,
        setDeepLooks,
        // QA: the famous deep looks the view knows, and which are drawn now (with their screen place).
        deepLooksState() {
            return { count: LOOKS.items.length, on: !!S.opts.deepLooks,
                drawn: S.hits.filter(h => h.id.startsWith('look:')).map(h => ({ id: h.id, x: Math.round(h.x), y: Math.round(h.y), r: Math.round(h.r) })) };
        },
        // Shows picture bytes (a .NET byte[] arrives as a Uint8Array) in an <img> through a blob: URL, so a picture of a
        // few MB is not pushed through the page as a base64 data: URL; the previous blob of that <img> is released.
        showImageBytes(imgId, bytes, mime) {
            const img = document.getElementById(imgId);
            if (!img) return false;
            if (img.dataset.blob) URL.revokeObjectURL(img.dataset.blob);
            const url = URL.createObjectURL(new Blob([bytes], { type: mime === 'image/png' ? 'image/png' : 'image/jpeg' }));
            img.dataset.blob = url;
            img.src = url;
            return true;
        },
        releaseImage(imgId) {
            const img = document.getElementById(imgId);
            if (img && img.dataset.blob) { URL.revokeObjectURL(img.dataset.blob); delete img.dataset.blob; img.removeAttribute('src'); }
        },
        setFrame(f) {
            // Parts named in `same` were left out because they have not changed: keep the previous frame's (same
            // objects, so caches keyed on them, like the horizon table, stay valid).
            if (f.same && S.frame) for (const k of f.same) f[k] = S.frame[k];
            S.frame = f; S.recvReal = performance.now(); S.dirty = true;
        },
        setOptions(o) { Object.assign(S.opts, o); S.dirty = true; },
        // A cultural star list's entries as stored (for the Tools card's table); loads the file if no view did yet.
        async cultureEntries(key) {
            const C = CULT[key];
            if (!C) return [];
            if (!C.raw) await loadCulture(C);
            return C.raw || [];
        },
        getOptions() { return Object.assign({}, S.opts); },
        setView(v, ms) {
            const to = Object.assign({}, S.view, v);
            if (ms) S.anim = { from: Object.assign({}, S.view), to, t0: performance.now(), ms };
            else { S.view = to; clampView(); notifyView(); }
            S.dirty = true;
        },
        getView() { return Object.assign({}, S.view); },
        setArMode(on) {
            S.arMode = !!on;
            if (!on) { S.att = null; api.setTableMode(false); api.setCameraMode(false); S.matching = false; S.view.roll = 0; }
            S.dirty = true;
        },
        // Device attitude for window mode: where the back camera points, and screen roll (degrees).
        setAttitude(az, alt, roll) {
            if (!S.att) S.attT = performance.now() - 16;
            S.att = { az: ((az % 360) + 360) % 360, alt, roll: roll || 0 };
        },
        // Phone lying flat: an all-sky chart, its top edge towards `topAz` (setTableHeading). mirror = true: on a
        // table, seen from above (each object in its real direction from the centre); false: held overhead,
        // screen down, seen from below like an ordinary star chart (east to the left of north).
        setTableMode(on, mirror) {
            on = !!on;
            const was = S.chart;
            S.chart = on; S.mirror = on && mirror !== false;
            if (on && !was) { S.anim = null; S.tableFov = S.view.fov; S.view.fov = 185; S.view.alt = 90; S.view.roll = 0; }
            else if (!on && was && S.tableFov) { S.view.fov = S.tableFov; S.view.alt = 20; }
            clampView(); S.dirty = true; notifyView();
        },
        setTableHeading(topAz) {
            // Looking at the zenith with the view azimuth A, the top of the screen is azimuth A + 180.
            if (!S.att) S.attT = performance.now() - 16;
            S.att = { az: (((topAz + 180) % 360) + 360) % 360, alt: 90, roll: 0 };
        },
        // Camera mode: fovLong = degrees across the long side of the camera picture; scale = fine-tune factor.
        setCameraMode(on, fovLong, scale) {
            S.camMode = !!on;
            if (fovLong) S.camFovLong = fovLong;
            if (scale) S.camScale = scale;
            if (!on) S.matching = false;
            S.dirty = true;
        },
        // While matching the skyline the outline is frozen on screen (C# stops sending the attitude) and drawn bolder.
        setMatching(on) { S.matching = !!on; S.dirty = true; },
        // Skyline trace: runs = [[az, alt, az, alt, …], …] (true azimuth, apparent altitude, degrees), or null to clear.
        setTrace(runs) {
            S.trace = runs && runs.length ? runs.map(r => { const v = []; for (let i = 0; i + 1 < r.length; i += 2) v.push(horVec(r[i], r[i + 1])); return v; }) : null;
            S.dirty = true;
        },
        getCameraScale() { return S.camScale; },
        // Open the back camera into a <video>. On phones with several back cameras, prefer the Camera2 id whose
        // field of view was measured. Returns { ok, error, label, width, height }.
        async startCamera(videoId, cameraId) {
            const vid = document.getElementById(videoId);
            if (!vid || !navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) return { ok: false, error: 'This web view cannot open the camera.' };
            api.stopCamera();
            const size = { width: { ideal: 1920 }, height: { ideal: 1440 } };
            try {
                let stream = await navigator.mediaDevices.getUserMedia({ audio: false, video: Object.assign({ facingMode: { ideal: 'environment' } }, size) });
                if (cameraId != null) {
                    const tag = 'camera2 ' + cameraId + ',';
                    const t0 = stream.getVideoTracks()[0];
                    if (t0 && !t0.label.includes(tag)) {
                        const devs = await navigator.mediaDevices.enumerateDevices();
                        const d = devs.find(x => x.kind === 'videoinput' && x.label.includes(tag));
                        if (d) {
                            stream.getTracks().forEach(t => t.stop());
                            stream = await navigator.mediaDevices.getUserMedia({ audio: false, video: Object.assign({ deviceId: { exact: d.deviceId } }, size) });
                        }
                    }
                }
                S.stream = stream; S.video = vid;
                vid.muted = true; vid.setAttribute('playsinline', '');
                vid.onloadedmetadata = vid.onresize = () => { S.dirty = true; };
                vid.srcObject = stream;
                await vid.play().catch(() => { });
                const t = stream.getVideoTracks()[0], st = t && t.getSettings ? t.getSettings() : {};
                S.dirty = true;
                return { ok: true, error: null, label: t ? t.label : '', width: st.width || 0, height: st.height || 0 };
            } catch (err) {
                return { ok: false, error: (err && err.name ? err.name + ': ' : '') + (err && err.message ? err.message : String(err)), label: null, width: 0, height: 0 };
            }
        },
        stopCamera() {
            if (S.stream) S.stream.getTracks().forEach(t => t.stop());
            S.stream = null;
            if (S.video) { S.video.srcObject = null; S.video.onloadedmetadata = S.video.onresize = null; }
            S.video = null; S.dirty = true;
        },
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
            if (id.startsWith('tyc:')) { const v = faintVec(id); return v ? refract(toHor(v)) : null; }
            if (S.cat) { const d = S.cat.deep.find(x => x.id === id); if (d) return refract(toHor(d.v)); }
            if (id.startsWith('look:')) { const l = LOOKS.byId.get(id); if (l) return refract(toHor(l.v)); }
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
                starsDrawn: S.starShown || 0, faintDrawn: FS.shown, faintState: FS.state,
                objects: S.hits.filter(h => h.pri <= 3).map(h => ({ id: h.id, name: h.name, x: Math.round(h.x), y: Math.round(h.y) })),
            };
        },
        redraw() { S.dirty = true; },
        // Share this view: the canvas as it is now as PNG bytes (a Uint8Array, a byte[] in .NET), with a caption strip
        // below it holding `lines` (wrapped to the width; a long link breaks after its & signs). The camera picture
        // behind the canvas is not in it (only what the canvas draws).
        async snapshot(lines) {
            if (!S.canvas) return null;
            draw();
            const w = S.canvas.width, h = S.canvas.height;
            const px = Math.max(12, Math.round(w / 95)), lh = Math.round(px * 1.35), pad = Math.round(px * 0.8);
            const out = document.createElement('canvas');
            const c = out.getContext('2d');
            c.font = px + 'px system-ui, -apple-system, "Segoe UI", Roboto, sans-serif';
            const maxW = w - 2 * pad, rows = [];
            for (const line of (lines || [])) {
                const words = String(line).split(/(?<=[ &])/);
                let row = '';
                for (let word of words) {
                    while (c.measureText(word).width > maxW && word.length > 1) {
                        // A single run wider than the strip (a link with no &): cut it.
                        let n = word.length;
                        while (n > 1 && c.measureText(word.slice(0, n)).width > maxW) n--;
                        if (row) { rows.push(row.trimEnd()); row = ''; }
                        rows.push(word.slice(0, n)); word = word.slice(n);
                    }
                    if (row && c.measureText(row + word).width > maxW) { rows.push(row.trimEnd()); row = ''; }
                    row += word;
                }
                if (row) rows.push(row.trimEnd());
            }
            const strip = rows.length ? rows.length * lh + 2 * pad : 0;
            out.width = w; out.height = h + strip;
            c.fillStyle = '#05070d'; c.fillRect(0, 0, w, h + strip);
            c.drawImage(S.canvas, 0, 0);
            c.font = px + 'px system-ui, -apple-system, "Segoe UI", Roboto, sans-serif';
            c.fillStyle = '#e8e6dc'; c.textBaseline = 'top';
            rows.forEach((r, i) => c.fillText(r, pad, h + pad + i * lh));
            const blob = await new Promise(res => out.toBlob(res, 'image/png'));
            return blob ? new Uint8Array(await blob.arrayBuffer()) : null;
        },
        // What the moonlight model is doing (QA): Moon's altitude and phase angle, zenith extinction, and the
        // magnitudes of limit lost at the zenith, 90 degrees from the Moon at 45 degrees up, and 20 degrees from it.
        moonlightState() {
            const at = (altDeg, rhoDeg) => +moonLoss(ML.dMag, Math.sin(altDeg * DEG), Math.cos(rhoDeg * DEG)).toFixed(2);
            const mu = (altDeg, rhoDeg) => +moonLoss(ML.dMu, Math.sin(altDeg * DEG), Math.cos(rhoDeg * DEG)).toFixed(2);
            return ML.on ? { on: true, moonAlt: +ML.alt.toFixed(1), phaseAngle: +ML.phase.toFixed(1), k: ML.k, darkSkyNl: +ML.b0.toFixed(1),
                lossAt45: { rho20: at(45, 20), rho60: at(45, 60), rho90: at(45, 90), rho140: at(45, 140) },
                skyAt45: { rho20: mu(45, 20), rho60: mu(45, 60), rho90: mu(45, 90), rho140: mu(45, 140) },
                lossLow: { rho60: at(10, 60), rho120: at(10, 120) } } : { on: false };
        },
        idleInterval,
        // Draw synchronously (QA timing).
        _drawNow() { draw(); },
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
