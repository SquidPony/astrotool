// The page's side of the screen settings (Services/ScreenSettings.cs, NightVision.cs).
// - Night vision on the page root: <html class="night"> turns the background black and reddens what sits outside the
//   app's own box (the error strip). Remembered for the next start, so the loading screen is already dark red.
// - Insets: while full screen runs the page edge to edge, how far the controls keep clear of the camera cutout, as the
//   CSS variables --cut-l/-t/-r/-b (app.css). Read natively (Android's web view does not reliably fill in
//   env(safe-area-inset-*)) and read again after every resize, since turning the phone moves the cutout.
window.AstroTool = window.AstroTool || {};
(function () {
    const root = document.documentElement;
    function setInsets(v) {
        const n = ['l', 't', 'r', 'b'];
        for (let i = 0; i < 4; i++) {
            const px = v && isFinite(v[i]) ? Math.max(0, Math.round(v[i])) : 0;
            root.style.setProperty('--cut-' + n[i], px + 'px');
        }
    }
    function readInsets() {
        if (!window.DotNet) return;
        window.DotNet.invokeMethodAsync('AstroTool', 'ScreenInsets').then(setInsets).catch(() => { });
    }
    let timer = 0;
    window.addEventListener('resize', () => {
        readInsets();
        // The system may report the new cutout a moment after the page has its new size.
        clearTimeout(timer);
        timer = setTimeout(readInsets, 350);
    });
    window.AstroTool.screen = {
        update(night, insets) {
            if (root.classList.contains('night') !== !!night) {
                root.classList.toggle('night', !!night);
                window.AstroTool.sky?.redraw?.(); // the Milky Way is laid on more faintly under night red (sky.js)
            }
            try { localStorage.setItem('astro.night', night ? '1' : '0'); } catch (e) { } // for the next start's first paint
            setInsets(insets);
        },
    };
})();
