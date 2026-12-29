// Light/dark mode for the documentation site. The mode is applied before painting by the inline script in
// _includes/head/custom.html: "auto" follows the system preference, "light" and "dark" are explicit choices remembered
// in the browser. This script keeps the page in sync (including live system changes) and drives the masthead control.
(() => {
  const key = "theme"; // DocFX's own key, so the API reference follows the same choice
  const root = document.documentElement;
  const media = window.matchMedia ? window.matchMedia("(prefers-color-scheme: dark)") : null;

  const icons = {
    auto: "fa-circle-half-stroke",
    light: "fa-sun",
    dark: "fa-moon"
  };

  const labels = {
    auto: "auto (follows the system)",
    light: "light",
    dark: "dark"
  };

  const read = () => {
    try {
      const value = localStorage.getItem(key);
      return value === "light" || value === "dark" ? value : "auto";
    } catch (error) {
      return "auto";
    }
  };

  const write = (value) => {
    try {
      if (value === "auto") localStorage.removeItem(key);
      else localStorage.setItem(key, value);
    } catch (error) { /* storage unavailable */ }
  };

  let mode = read();

  const resolved = () => mode === "auto" ? (media && media.matches ? "dark" : "light") : mode;

  const next = () => {
    const system = media && media.matches ? "dark" : "light";
    if (mode === "auto") return resolved() === "dark" ? "light" : "dark";
    return mode === system ? "auto" : system;
  };

  const render = () => {
    root.dataset.theme = resolved();
    root.dataset.themeMode = mode;

    const button = document.querySelector(".theme-toggle");
    if (!button) return;

    button.dataset.mode = mode;
    button.title = `Theme: ${labels[mode]}. Click for ${labels[next()]}.`;
    button.setAttribute("aria-label", button.title);

    const icon = button.querySelector("i");
    if (icon) icon.className = `fas ${icons[mode]}`;
  };

  document.addEventListener("click", (event) => {
    if (!event.target.closest(".theme-toggle")) return;
    mode = next();
    write(mode);
    render();
  });

  if (media) {
    const onSystemChange = () => {
      if (mode === "auto") render();
    };
    if (media.addEventListener) media.addEventListener("change", onSystemChange);
    else if (media.addListener) media.addListener(onSystemChange);
  }

  render();
})();
