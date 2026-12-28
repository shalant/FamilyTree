// Once a day the tree grows in: the first time the tree page loads each (local) day, the people
// arrive one at a time over 4 seconds (app.css, .ft-leaf-intro). Never on a reload or later visit
// that day, under reduced motion, or in an automated browser (the E2E suite measures and clicks
// nodes). This runs in <head>, before anything paints, and only sets a class on <html>.
// FamilyTreeCanvas calls ftLeafIntroSettle (ftUtils.js) when it first draws, which removes the class
// after the 4 seconds; the timer below is the fallback if the canvas never draws (an empty tree).
(function () {
    try {
        // The viewer's look settings (ViewPreferences) go on <html> first, so a saved choice never flashes.
        var leaves = localStorage.getItem('ft-leaves') === 'off' ? 'off' : 'on';
        var years = localStorage.getItem('ft-years');
        if (years !== 'off' && years !== 'clear') years = 'faint';
        document.documentElement.setAttribute('data-leaves', leaves);
        var motion = localStorage.getItem('ft-motion') === 'off' ? 'off' : 'on';
        document.documentElement.setAttribute('data-years', years);
        document.documentElement.setAttribute('data-motion', motion);
        var look = localStorage.getItem('ft-look');
        document.documentElement.setAttribute('data-look', look === 'low' || look === 'high' ? look : 'medium');
        if (leaves === 'off' || motion === 'off') return; // plain look or still tree: no grow-in either
        if (location.pathname !== '/') return;
        if (navigator.webdriver) return;
        if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
        var d = new Date();
        var today = d.getFullYear() + '-' + (d.getMonth() + 1) + '-' + d.getDate();
        if (localStorage.getItem('ft-leaf-intro') === today) return;
        localStorage.setItem('ft-leaf-intro', today);
        var root = document.documentElement;
        root.classList.add('ft-leaf-intro');
        setTimeout(function () { root.classList.remove('ft-leaf-intro'); }, 20000);
    } catch (e) {
        // Storage can be blocked: then there is simply no intro.
    }
})();
