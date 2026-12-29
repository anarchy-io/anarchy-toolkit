// The search dialog (_includes/search.html). The index is built in the browser from assets/data/search.json, which holds
// the text of the whole site, so it is only loaded when the search is first opened.
(() => {
  const dialog = document.querySelector(".search");
  const toggle = document.querySelector(".search-toggle");
  if (!dialog || !toggle) return;

  const input = dialog.querySelector(".search__input");
  const status = dialog.querySelector(".search__status");
  const results = dialog.querySelector(".search__results");
  let pages = [];
  let index = null;
  let lunr = null;
  let loading = null;

  const load = async () => {
    const [module, response] = await Promise.all([import("https://cdn.jsdelivr.net/npm/lunr@2.3.9/+esm"), fetch(dialog.dataset.index)]);
    if (!response.ok) throw new Error(`${response.status} ${response.url}`);
    lunr = module.default;
    pages = await response.json();
    index = lunr(function () {
      this.ref("id");
      this.field("title", { boost: 5 });
      this.field("text");
      this.pipeline.remove(lunr.trimmer); // would strip the punctuation of names such as `UseModule<T>`
      pages.forEach((page, id) => this.add({ id, title: page.title, text: page.text }));
    });
  };

  // Whole words first, then words starting with the last one typed, then likely typos
  const find = (text) => index.query((query) => {
    text.toLowerCase().split(lunr.tokenizer.separator).filter(Boolean).forEach((term) => {
      query.term(term, { boost: 100 });
      query.term(term, { usePipeline: false, wildcard: lunr.Query.wildcard.TRAILING, boost: 10 });
      if (term.length > 3) query.term(term, { usePipeline: false, editDistance: 1, boost: 1 });
    });
  });

  const excerpt = (text) => `${text.split(" ", 24).join(" ")}…`;

  const render = () => {
    const text = input.value.trim();
    if (!text || !index) {
      results.replaceChildren();
      status.textContent = text ? "Loading…" : "";
      return;
    }
    const found = find(text);
    status.textContent = found.length === 1 ? "1 result" : `${found.length} results`;
    results.replaceChildren(...found.map(({ ref }) => {
      const item = document.createElement("li");
      const link = document.createElement("a");
      const summary = document.createElement("span");
      link.href = pages[ref].url;
      summary.textContent = excerpt(pages[ref].text);
      link.append(pages[ref].title, summary);
      item.append(link);
      return item;
    }));
  };

  toggle.addEventListener("click", () => {
    dialog.showModal();
    input.select();
    loading ??= load().then(render).catch((error) => {
      loading = null; // the next opening tries again
      status.textContent = "The search could not be loaded.";
      console.error("search:", error);
    });
  });

  input.addEventListener("input", render);
  dialog.querySelector("form").addEventListener("submit", (event) => event.preventDefault());
  dialog.addEventListener("click", (event) => {
    if (event.target === dialog || event.target.closest(".search__close, a")) dialog.close();
  });
})();
