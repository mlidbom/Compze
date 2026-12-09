---
name: feedback_dont_plan_for_high_uptime_infrastructure_outages
description: "Don't raise, document or design for outages of infrastructure with very high uptime (GitHub Pages, Cloudflare DNS, nuget.org)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48a648eb-5113-4cf1-8120-e79dce054e26
  modified: 2026-12-05T02:41:06.543Z
---

Don't plan for, document or warn about what happens when very-high-uptime infrastructure is down: GitHub Pages, Cloudflare's
DNS, nuget.org, GitHub itself. Magnus, 2026-12-05, topic 337478818d8c46489ea0b2f0ba6486e9, after I relayed that a restore
fails with NU1301 while the shared feed (nuget.deskmancer.com, on GitHub Pages) is down: "Ah come on. We do not plan for
what happens if 99:999% uptime infrastrucure is down". He had also read my "while it's down" as an actual outage.

**Why:** such risks cost attention and documentation, and give nothing back; worded loosely, they read as incidents.

**How to apply:** leave these risks out of topics, documents and designs, and stop haigents from adding them. An outage
that actually happens is a finding as usual. Related: [[feedback_topics_are_executive_summaries]].
