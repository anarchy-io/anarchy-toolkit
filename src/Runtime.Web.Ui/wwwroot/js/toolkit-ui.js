// Anarchy.Toolkit.Runtime.Web.Ui: toggles the scroll-edge shadow classes of horizontally scrollable tables.
// Styles live in css/toolkit-ui.css (.events-table / .table-scroll / .scrolled-from-start / .has-more-to-end).
(function () {
    function update(el) {
        var sc = el.querySelector('.table-scroll') || el;
        var max = sc.scrollWidth - sc.clientWidth;
        el.classList.toggle('scrolled-from-start', sc.scrollLeft > 1);
        el.classList.toggle('has-more-to-end', sc.scrollLeft < max - 1);
    }
    function updateAll() {
        document.querySelectorAll('.events-table').forEach(update);
    }
    var pending = false;
    function schedule() {
        if (pending) return;
        pending = true;
        requestAnimationFrame(function () { pending = false; updateAll(); });
    }
    document.addEventListener('scroll', function (e) {
        if (e.target && e.target.classList && e.target.classList.contains('table-scroll')) update(e.target.parentElement);
    }, true);
    window.addEventListener('resize', schedule);
    new MutationObserver(schedule).observe(document.body, { childList: true, subtree: true });
    document.addEventListener('DOMContentLoaded', schedule);
})();

// Anarchy.Toolkit.Runtime.Web.Ui: auto/light/dark mode. [data-theme-toggle] buttons (the ThemeToggle component) cycle
// the choice, which js stores and UiHeadAssets re-applies before paint. <html data-theme> is the resolved light|dark
// mode read by css/toolkit-ui.css, and data-theme-mode the choice (auto|light|dark) read by the toggle's icons. Auto
// follows the system preference and stays in sync with it.
(function () {
    var key = 'toolkit-ui-theme';
    var root = document.documentElement;
    var media = window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null;

    var labels = {
        auto: 'auto (follows the system)',
        light: 'light',
        dark: 'dark'
    };

    function read() {
        try {
            var value = localStorage.getItem(key);
            return value === 'light' || value === 'dark' ? value : 'auto';
        } catch (e) {
            return 'auto';
        }
    }

    function write(value) {
        try {
            if (value === 'auto') localStorage.removeItem(key);
            else localStorage.setItem(key, value);
        } catch (e) { /* storage unavailable */ }
    }

    var mode = read();

    function system() {
        return media && media.matches ? 'dark' : 'light';
    }

    function resolved() {
        return mode === 'auto' ? system() : mode;
    }

    function next() {
        if (mode === 'auto') return resolved() === 'dark' ? 'light' : 'dark';
        return mode === system() ? 'auto' : system();
    }

    function sync() {
        var label = 'Theme: ' + labels[mode] + '. Click for ' + labels[next()] + '.';
        document.querySelectorAll('[data-theme-toggle]').forEach(function (button) {
            button.setAttribute('aria-label', label);
            button.title = label;
            button.dataset.mode = mode;
        });
    }

    function apply() {
        root.dataset.theme = resolved();
        root.dataset.themeMode = mode;
    }

    function render() {
        apply();
        sync();
    }

    document.addEventListener('click', function (event) {
        var button = event.target.closest && event.target.closest('[data-theme-toggle]');
        if (!button) return;
        mode = next();
        write(mode);
        render();
    });

    if (media) {
        var onSystemChange = function () {
            if (mode === 'auto') render();
        };
        if (media.addEventListener) media.addEventListener('change', onSystemChange);
        else if (media.addListener) media.addListener(onSystemChange);
    }

    new MutationObserver(sync).observe(document.body, { childList: true, subtree: true });
    render();
})();
