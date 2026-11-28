---
paths:
  - "src/**/_docs/**"
  - "src/Websites/Website/**/*.md"
---

# compze.net's pages: what Magnus wants of them

The `_docs/` folders and the website's pages are compze.net. The site is published from each release's
commit, so keep a page current in the change that changes what it describes.

- **It describes Compze as it is now.** No warnings about limits since lifted, no lists of what isn't
  there yet that have gone stale, and no notices that what a page documents is supported: "a big fat
  notice that what is documented on a page is actually supported... Is just plain strange." Where what
  is true now is unclear, ask him.
- **No design deliberation:** not how a design came about, nor why its alternatives lost. "Thinking
  out loud about our design choices and why we made them" belongs in `dev_docs/`, if anywhere.
- **Every term is defined before it's used, in an order a newcomer can follow.** `docs/concepts.md`
  defines Compze's vocabulary (tessage, tevent, taggregate, tomponent...) in the order the terms build
  on each other, and links to the page that explains each. A new term goes there too.
- **One page per new concept:** "All in one page makes for one hell of a challenge to someone new to
  this."
