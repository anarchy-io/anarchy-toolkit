// What the pages' content needs from a script: links to headings, Mermaid diagrams and the embedded dependency map.
(() => {
  document.querySelectorAll(".page__content :is(h2, h3, h4)[id]").forEach((heading) => {
    const link = document.createElement("a");
    link.className = "heading-link";
    link.href = `#${heading.id}`;
    link.title = "Link to this section";
    link.innerHTML = '<i class="fas fa-link"></i>';
    // For the mouse only: it would be read as part of the heading, and "On this page" has the same links
    link.tabIndex = -1;
    link.ariaHidden = "true";
    heading.append(link);
  });

  // Renders ```mermaid blocks (left as code by kramdown) as diagrams, as GitHub does
  const drawDiagrams = async (blocks) => {
    const { default: mermaid } = await import("https://cdn.jsdelivr.net/npm/mermaid@11/dist/mermaid.esm.min.mjs");
    blocks.forEach((block) => {
      const diagram = document.createElement("div");
      diagram.className = "mermaid";
      diagram.textContent = block.textContent;
      (block.closest("div.language-mermaid") || block.parentElement).replaceWith(diagram);
    });
    // Brand tokens from assets/css/tokens.css
    const style = getComputedStyle(document.documentElement);
    const token = (name) => style.getPropertyValue(`--anarchy-${name}`).trim();
    mermaid.initialize({
      startOnLoad: false,
      theme: "base",
      themeVariables: {
        fontFamily: token("font-sans"),
        primaryColor: token("cloud"),
        primaryTextColor: token("black"),
        primaryBorderColor: token("red"),
        lineColor: token("steel"),
        secondaryColor: token("white"),
        tertiaryColor: token("cloud"),
        clusterBkg: token("white"),
        clusterBorder: token("border")
      }
    });
    await mermaid.run({ querySelector: ".mermaid" });
  };
  const blocks = document.querySelectorAll("div.language-mermaid, pre > code.language-mermaid");
  if (blocks.length > 0) drawDiagrams(blocks);

  // Posts the page's light/dark mode to the embedded dependency map, on load and on change, for when the map can't read
  // it directly (cross-origin, file://)
  const frames = document.querySelectorAll('iframe[src*="dependency-map.html"]');
  if (frames.length > 0) {
    const root = document.documentElement;
    const post = () => frames.forEach((frame) => frame.contentWindow?.postMessage({ type: "anarchy-theme", theme: root.dataset.theme }, "*"));
    frames.forEach((frame) => frame.addEventListener("load", post));
    new MutationObserver(post).observe(root, { attributes: true, attributeFilter: ["data-theme"] });
    post();
  }
})();
