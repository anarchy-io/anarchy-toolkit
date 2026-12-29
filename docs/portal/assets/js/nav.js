// The masthead menus (_includes/masthead.html) and the "On this page" menu (_includes/page-toc.html). One menu is open
// at a time; Escape, a click elsewhere or following a link closes it.
(() => {
  const nav = document.querySelector(".site-nav");
  if (!nav) return;

  const drawerToggle = document.querySelector(".site-nav__toggle");
  const desktop = matchMedia("(width >= 64em)"); // below it, the menus are in the drawer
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

  const openMenu = (trigger) => {
    closeMenus(trigger);
    closeToc();
    setOpen(trigger, true);
  };

  // With a mouse, the menus also open on hover. Both ways wait a moment, so crossing the masthead doesn't flash menus and
  // cutting a corner on the way to one doesn't close it. Clicking an open menu's title keeps it open; again closes it.
  let hovered = null;
  let timer = 0;
  const later = (action, delay) => {
    clearTimeout(timer);
    timer = setTimeout(action, delay);
  };
  const closeHovered = () => {
    if (hovered) setOpen(hovered, false);
    hovered = null;
  };
  triggers.forEach((trigger) => {
    const item = trigger.closest(".site-nav__section"); // the title and its menu
    item.addEventListener("pointerenter", (event) => {
      if (event.pointerType !== "mouse" || !desktop.matches) return;
      clearTimeout(timer);
      if (isOpen(trigger)) return;
      later(() => {
        openMenu(trigger);
        hovered = trigger;
      }, 120);
    });
    item.addEventListener("pointerleave", (event) => {
      if (event.pointerType === "mouse" && desktop.matches) later(closeHovered, 250);
    });
  });

  triggers.forEach((trigger) => trigger.addEventListener("click", () => {
    clearTimeout(timer);
    if (isOpen(trigger) && hovered !== trigger) setOpen(trigger, false);
    else openMenu(trigger);
    hovered = null;
  }));

  // While the drawer covers the page, only it and the masthead can be reached
  const setDrawer = (open) => {
    setOpen(drawerToggle, open);
    document.querySelectorAll("body > :not(.masthead, dialog, script)").forEach((element) => { element.inert = open; });
    closeMenus();
    if (!open) return;
    closeToc();
    // It opens on the section being read
    const start = current ?? nav.querySelector(".site-nav__trigger");
    if (triggers.includes(start)) setOpen(start, true);
    start.focus();
  };
  drawerToggle.addEventListener("click", () => setDrawer(!isOpen(drawerToggle)));
  desktop.addEventListener("change", () => { if (isOpen(drawerToggle)) setDrawer(false); });

  document.addEventListener("click", (event) => {
    if (!event.target.closest(".site-nav, .site-nav__toggle")) {
      closeMenus();
      if (isOpen(drawerToggle)) setDrawer(false);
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
      setDrawer(false);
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

  // Links to a heading of this page don't load another one, so what they were in has to be closed
  document.addEventListener("click", (event) => {
    const link = event.target.closest("a[href*='#']");
    if (!link || link.origin !== location.origin || link.pathname !== location.pathname) return;
    if (isOpen(drawerToggle)) setDrawer(false);
    closeMenus();
    closeToc();
  });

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
