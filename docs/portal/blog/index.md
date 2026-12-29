---
layout: archive
title: Blog
permalink: /blog/
classes:
  - wide
  - blog-index
sidebar: false
toc: false
---

Stories behind the Anarchy I/O Toolkit and lessons from building .NET applications. Start with
[**Building Anarchy**]({{ '/blog/building-anarchy/' | relative_url }}) for the decisions behind the toolkit, from the
problems that prompted it to the way teams can share and evolve their own engineering standards.

{% assign series_title = "Building Anarchy" %}
{% include post-series.html series=series_title show_excerpts=true %}

{% assign other_posts = site.posts | where_exp: "entry", "entry.series != series_title" %}
{% if other_posts.size > 0 %}
<h2 class="archive__subtitle">More posts</h2>
<div class="entries-list">
  {% for post in other_posts %}
    {% include archive-single.html type="list" %}
  {% endfor %}
</div>
{% endif %}
