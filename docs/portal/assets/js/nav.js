// The masthead menus (_includes/masthead.html) and the "On this page" menu (_includes/page-toc.html). One menu is open
// at a time; Escape, a click elsewhere or following a link closes it.
(() => {
  const nav = document.querySelector(".site-nav");
  if (!nav) return;

  const drawerToggle = document.querySelector(".site-nav__toggle");
  const triggers = [...nav.querySelectorAll("button.site-nav__trigger")];
  const toc = document.querySelector(".page-toc");
  const isOpen = (button) => button.getAttribute("aria-expanded") === "true";
  const setOpen = (button, open) => button.setAttribute("aria-expanded", String(open));

  const closeMenus = (except) => triggers.forEach((trigger) => { if (trigger !== except) setOpen(trigger, false); });
  const closeToc = () => { if (toc) toc.open = false; };

  // The current page and its section. The masthead is rendered once for the whole site, so it can't mark them itself.
  const normalize = (path) => path.replace(/index\.html$/, "");
  const here = normalize(location.pathname);
  nav.querySelectorAll("a[href]").forEach((link) => {
    const url = new URL(link.href);
    if (url.origin === location.origin && !url.hash && normalize(url.pathname) === here) link.setAttribute("aria-current", "page");
  });
  const section = document.querySelector(".page-bar")?.dataset.section;
  const current = section && nav.querySelector(`.site-nav__trigger[data-section="${section}"]`);
  if (current) current.classList.add("is-current");

  triggers.forEach((trigger) => trigger.addEventListener("click", () => {
    const open = !isOpen(trigger);
    closeMenus(trigger);
    closeToc();
    setOpen(trigger, open);
  }));

  drawerToggle.addEventListener("click", () => {
    const open = !isOpen(drawerToggle);
    setOpen(drawerToggle, open);
    closeToc();
    // The drawer opens on the section being read
    closeMenus();
    if (open && current && triggers.includes(current)) setOpen(current, true);
  });

  document.addEventListener("click", (event) => {
    if (!event.target.closest(".site-nav, .site-nav__toggle")) {
      closeMenus();
      setOpen(drawerToggle, false);
    }
    if (toc && !toc.contains(event.target)) closeToc();
  });

  document.addEventListener("keydown", (event) => {
    if (event.key !== "Escape") return;
    const open = triggers.find(isOpen);
    if (toc?.open) {
      closeToc();
      toc.querySelector("summary").focus();
    } else if (isOpen(drawerToggle)) {
      closeMenus();
      setOpen(drawerToggle, false);
      drawerToggle.focus();
    } else if (open) {
      closeMenus();
      open.focus();
    }
  });

  // Tabbing out of a menu closes it
  nav.addEventListener("focusout", (event) => {
    if (event.relatedTarget && !nav.contains(event.relatedTarget) && !isOpen(drawerToggle)) closeMenus();
  });

  // Links to a heading of this page: the theme's smooth scrolling ignores the sticky bars and leaves the heading under
  // them, so let the browser scroll instead, which honours scroll-padding-top.
  window.addEventListener("click", (event) => {
    const link = event.target.closest?.("a[href*='#']");
    if (!link || link.origin !== location.origin || link.pathname !== location.pathname || link.hash.length < 2) return;
    event.stopPropagation();
    closeMenus();
    setOpen(drawerToggle, false);
    closeToc();
  }, true);

  if (!toc) return;

  // The heading being read, shown next to "On this page" and highlighted in the list
  const links = [...toc.querySelectorAll("a")];
  const headings = links.map((link) => document.getElementById(decodeURIComponent(link.hash.slice(1))));
  const label = toc.querySelector(".page-toc__current");
  let active = null;
  let queued = false;
  const update = () => {
    queued = false;
    const line = parseFloat(getComputedStyle(document.documentElement).scrollPaddingTop) + 8;
    let index = -1;
    headings.forEach((heading, i) => { if (heading && heading.getBoundingClientRect().top <= line) index = i; });
    if (index === active) return;
    active = index;
    links.forEach((link, i) => {
      if (i === index) link.setAttribute("aria-current", "location");
      else link.removeAttribute("aria-current");
    });
    label.textContent = index < 0 ? "" : links[index].textContent;
  };
  const queue = () => {
    if (queued) return;
    queued = true;
    requestAnimationFrame(update);
  };
  addEventListener("scroll", queue, { passive: true });
  addEventListener("resize", queue);
  update();
})();
