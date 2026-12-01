// Swagger UI theme: follows the system preference by default (auto) and remembers the explicit choice made with the
// three-state control (auto, light, dark). The control is Swagger UI's own topbar toggle, reused so nothing is added
// to its React-managed DOM (adding a node there made React re-render in a loop). A capturing listener intercepts the
// click before Swagger UI's handler, which only switches light/dark, and cycles the three states instead.
(function () {
  var key = 'swagger-theme';
  var root = document.documentElement;
  var media = window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null;

  var icons = {
    auto: '<svg class="swagger-theme-icon" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9" fill="none" stroke="currentColor" stroke-width="2"/><path d="M12 3a9 9 0 0 1 0 18z" fill="currentColor" stroke="none"/></svg>',
    light: '<svg class="swagger-theme-icon" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="4.5" fill="currentColor"/><path d="M12 1.5v2.5M12 20v2.5M1.5 12h2.5M20 12h2.5M4.6 4.6l1.8 1.8M17.6 17.6l1.8 1.8M19.4 4.6l-1.8 1.8M6.4 17.6l-1.8 1.8" fill="none" stroke="currentColor" stroke-linecap="round" stroke-width="2"/></svg>',
    dark: '<svg class="swagger-theme-icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M20.5 15.5A9 9 0 0 1 8.5 3.5a9 9 0 1 0 12 12z" fill="currentColor"/></svg>'
  };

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

  function apply() {
    root.classList.toggle('dark-mode', resolved() === 'dark');
  }

  // Swagger UI's topbar toggle: a button inside .dark-mode-toggle.
  function toggleButton() {
    return document.querySelector('.swagger-ui .topbar .dark-mode-toggle button');
  }

  function refresh() {
    var button = toggleButton();
    if (!button) return;

    // Swagger's toggle sets dark-mode from the system preference when it mounts; keep the chosen mode.
    apply();

    var label = 'Theme: ' + labels[mode] + '. Click for ' + labels[next()] + '.';
    if (button.dataset.mode !== mode || !button.querySelector('.swagger-theme-icon')) {
      button.dataset.mode = mode;
      button.innerHTML = icons[mode];
      button.title = label;
      button.setAttribute('aria-label', label);
      button.removeAttribute('aria-pressed');
    } else {
      button.title = label;
      button.setAttribute('aria-label', label);
    }
  }

  document.addEventListener('click', function (event) {
    var target = event.target instanceof Element ? event.target.closest('.dark-mode-toggle button') : null;
    if (!target || !target.closest('.swagger-ui .topbar')) return;

    // Stop Swagger UI's own two-state handler before React sees the event.
    event.preventDefault();
    event.stopPropagation();
    event.stopImmediatePropagation();

    mode = next();
    write(mode);
    apply();
    refresh();
  }, true);

  apply();

  if (media) {
    var onSystemChange = function () {
      if (mode === 'auto') apply();
    };
    if (media.addEventListener) media.addEventListener('change', onSystemChange);
    else if (media.addListener) media.addListener(onSystemChange);
  }

  // The topbar is rendered after this script runs and re-rendered by Swagger UI; keep its icon in sync. This observer
  // only reads and updates the existing button, so it cannot feed itself through a DOM insertion.
  new MutationObserver(refresh).observe(document.body || root, { childList: true, subtree: true });
  refresh();
})();
