// AstroTool solar-system view: heliocentric positions (AU, J2000 ecliptic) seen from above with an adjustable tilt.
// Scale is true (linear) by default; "compressed" maps distance r to sqrt(r) so the outer planets fit on screen.
(function () {
    'use strict';
    const DEG = Math.PI / 180;
    const S = {
        canvas: null, ctx: null, w: 0, h: 0, dpr: 1, dotnet: null,
        view: { yaw: -90, pitch: 60, scale: 120, cx: 0, cy: 0, cz: 0, follow: null, compressed: false },
        frame: null, orbits: null, selected: null, hits: [], dirty: true, raf: 0,
        pointers: new Map(), gesture: null,
    };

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
    // World (ecliptic) -> screen: rotate about z by yaw, then tilt about x by pitch (90 = top-down).
    function makeProj() {
        const v = S.view, c = center();
        const cy = Math.cos(v.yaw * DEG), sy = Math.sin(v.yaw * DEG);
        const cp = Math.cos((90 - v.pitch) * DEG), sp = Math.sin((90 - v.pitch) * DEG);
        return p0 => {
            const p = radial(p0);
            const x = p[0] - c[0], y = p[1] - c[1], z = p[2] - c[2];
            const xr = x * cy - y * sy, yr = x * sy + y * cy;
            const y2 = yr * cp - z * sp, z2 = yr * sp + z * cp;
            return [S.w / 2 + xr * v.scale, S.h / 2 - y2 * v.scale, z2];
        };
    }

    function draw() {
        const ctx = S.ctx;
        if (!ctx || !S.w) return;
        ctx.setTransform(S.dpr, 0, 0, S.dpr, 0, 0);
        ctx.fillStyle = '#02040b'; ctx.fillRect(0, 0, S.w, S.h);
        S.hits = [];
        const proj = makeProj();
        // Ecliptic reference: direction of the March equinox and a faint 1 AU ring.
        ctx.strokeStyle = 'rgba(120,150,210,0.18)'; ctx.lineWidth = 1;
        const o = proj([0, 0, 0]);
        ctx.beginPath(); ctx.moveTo(o[0], o[1]); const eq = proj([S.view.compressed ? 6 : 40, 0, 0]); ctx.lineTo(eq[0], eq[1]); ctx.stroke();
        ctx.fillStyle = 'rgba(140,170,230,0.6)'; ctx.font = '11px system-ui, sans-serif';
        const lbl = proj([S.view.compressed ? 2.2 : 1.6, 0, 0]); ctx.fillText('♈ March equinox direction', lbl[0] + 4, lbl[1] - 4);

        if (S.orbits) {
            for (const orb of S.orbits) {
                const sel = orb.id === S.selected;
                const pts = orb.pts;
                let prev = null;
                for (let i = 0; i < pts.length; i += 3) {
                    const p = proj([pts[i], pts[i + 1], pts[i + 2]]);
                    if (prev) {
                        const below = pts[i + 2] < 0; // south of the ecliptic: dashed
                        ctx.strokeStyle = sel ? 'rgba(127,212,255,0.8)' : below ? 'rgba(110,140,200,0.22)' : 'rgba(110,140,200,0.45)';
                        ctx.setLineDash(below ? [3, 4] : []);
                        ctx.beginPath(); ctx.moveTo(prev[0], prev[1]); ctx.lineTo(p[0], p[1]); ctx.stroke();
                    }
                    prev = p;
                }
            }
            ctx.setLineDash([]);
        }
        if (!S.frame) return;
        const auKm = 149597870.7;
        const bodies = S.frame.bodies.map(b => ({ b, p: proj(b.p) })).sort((a, c) => a.p[2] - c.p[2]);
        for (const { b, p } of bodies) {
            const isMoon = b.kind === 'moon' || b.kind === 'satellite';
            const trueR = b.radiusKm / auKm * S.view.scale;
            let r = b.kind === 'sun' ? Math.max(6, trueR) : isMoon ? Math.max(1.5, trueR) : Math.max(3.5, trueR);
            if (isMoon) {
                // Only when the parent is resolved from its satellites at this zoom (true distances, linear scale).
                const parent = S.frame.bodies.find(x => x.id === b.parent);
                if (!parent || S.view.compressed) continue;
                const pp = proj(parent.p);
                if (Math.hypot(p[0] - pp[0], p[1] - pp[1]) < Math.max(6, parent.radiusKm / auKm * S.view.scale) + 4) continue;
            }
            if (p[0] < -50 || p[0] > S.w + 50 || p[1] < -50 || p[1] > S.h + 50) continue;
            if (b.kind === 'sun') {
                const g = ctx.createRadialGradient(p[0], p[1], r * 0.4, p[0], p[1], r * 3.5);
                g.addColorStop(0, 'rgba(255,240,180,0.7)'); g.addColorStop(1, 'rgba(255,240,180,0)');
                ctx.fillStyle = g; ctx.beginPath(); ctx.arc(p[0], p[1], r * 3.5, 0, 2 * Math.PI); ctx.fill();
            }
            ctx.fillStyle = b.color; ctx.beginPath(); ctx.arc(p[0], p[1], r, 0, 2 * Math.PI); ctx.fill();
            if (b.id === 'saturn' && !S.view.compressed) {
                ctx.strokeStyle = 'rgba(240,219,150,0.7)'; ctx.lineWidth = Math.max(1, r * 0.25);
                ctx.beginPath(); ctx.ellipse(p[0], p[1], r * 2.2, r * 0.8, -0.3, 0, 2 * Math.PI); ctx.stroke(); ctx.lineWidth = 1;
            }
            if (b.id === S.selected) {
                ctx.strokeStyle = '#7fd4ff'; ctx.lineWidth = 2; ctx.beginPath(); ctx.arc(p[0], p[1], r + 6, 0, 2 * Math.PI); ctx.stroke(); ctx.lineWidth = 1;
            }
            S.hits.push({ id: b.id === 'earth' ? null : b.id, name: b.name, x: p[0], y: p[1], r: r + 8, real: b.id });
            ctx.fillStyle = isMoon ? 'rgba(210,215,230,0.8)' : '#e8eef8';
            ctx.font = (isMoon ? '' : '600 ') + '12px system-ui, sans-serif';
            ctx.fillText(b.name, p[0] + r + 4, p[1] + 4);
        }
        S.dirty = false;
    }

    function loop() {
        S.raf = requestAnimationFrame(loop);
        if (S.dirty) { try { draw(); } catch (e) { console.error('system draw', e); S.dirty = false; } }
    }

    function onDown(e) {
        S.canvas.setPointerCapture(e.pointerId);
        S.pointers.set(e.pointerId, { x: e.offsetX, y: e.offsetY });
        if (S.pointers.size === 1) S.gesture = { x0: e.offsetX, y0: e.offsetY, lx: e.offsetX, ly: e.offsetY, moved: false, t0: performance.now() };
        else if (S.pointers.size === 2) { const [a, b] = [...S.pointers.values()]; S.gesture = { pinch: Math.hypot(a.x - b.x, a.y - b.y), s0: S.view.scale, moved: true }; }
    }
    function onMove(e) {
        if (!S.pointers.has(e.pointerId)) return;
        S.pointers.set(e.pointerId, { x: e.offsetX, y: e.offsetY });
        const g = S.gesture; if (!g) return;
        if (g.pinch && S.pointers.size === 2) {
            const [a, b] = [...S.pointers.values()];
            S.view.scale = Math.max(2, Math.min(2e6, g.s0 * Math.hypot(a.x - b.x, a.y - b.y) / g.pinch)); S.dirty = true; return;
        }
        if (Math.hypot(e.offsetX - g.x0, e.offsetY - g.y0) > 6) g.moved = true;
        if (!g.moved) return;
        const dx = e.offsetX - g.lx, dy = e.offsetY - g.ly; g.lx = e.offsetX; g.ly = e.offsetY;
        S.view.yaw += dx * 0.3; S.view.pitch = Math.max(5, Math.min(90, S.view.pitch + dy * 0.3)); S.dirty = true;
    }
    function onUp(e) {
        const g = S.gesture; S.pointers.delete(e.pointerId);
        if (S.pointers.size) return;
        S.gesture = null;
        if (g && !g.moved && !g.pinch) {
            let best = null, bd = 1e9;
            for (const h of S.hits) { const d = Math.hypot(h.x - e.offsetX, h.y - e.offsetY); if (d < h.r + 14 && d < bd) { bd = d; best = h; } }
            S.selected = best ? best.real : null; S.dirty = true;
            if (S.dotnet) S.dotnet.invokeMethodAsync('OnSystemTap', best ? best.real : null).catch(() => { });
        }
    }
    function onWheel(e) { e.preventDefault(); S.view.scale = Math.max(2, Math.min(2e6, S.view.scale * Math.pow(0.998, e.deltaY))); S.dirty = true; }
    function onResize() {
        const r = S.canvas.getBoundingClientRect();
        S.dpr = window.devicePixelRatio || 1; S.w = r.width; S.h = r.height;
        S.canvas.width = Math.round(r.width * S.dpr); S.canvas.height = Math.round(r.height * S.dpr); S.dirty = true;
    }

    const api = {
        init(id, dotnet) {
            api.dispose();
            S.canvas = document.getElementById(id); if (!S.canvas) return false;
            S.ctx = S.canvas.getContext('2d'); S.dotnet = dotnet;
            S.canvas.addEventListener('pointerdown', onDown); S.canvas.addEventListener('pointermove', onMove);
            S.canvas.addEventListener('pointerup', onUp); S.canvas.addEventListener('pointercancel', onUp);
            S.canvas.addEventListener('wheel', onWheel, { passive: false });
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
                S.canvas.removeEventListener('wheel', onWheel);
            }
            S.canvas = null; S.ctx = null; S.dotnet = null; S.pointers.clear();
        },
        setFrame(f) { S.frame = f; if (f.orbits) S.orbits = f.orbits; S.dirty = true; },
        setView(v) { Object.assign(S.view, v); S.dirty = true; },
        getView() { return Object.assign({}, S.view); },
        select(id) { S.selected = id || null; S.dirty = true; },
        // Fit the view to the orbit of the given body (AU radius), keeping the tilt.
        fitRadius(au) {
            const r = S.view.compressed ? Math.sqrt(au) : au;
            S.view.scale = Math.min(S.w, S.h) * 0.45 / r; S.dirty = true;
        },
        getState() { return { view: api.getView(), selected: S.selected, size: [S.w, S.h], bodies: S.hits.map(h => ({ id: h.real, x: Math.round(h.x), y: Math.round(h.y) })) }; },
    };
    window.AstroTool = window.AstroTool || {};
    window.AstroTool.system = api;
})();
