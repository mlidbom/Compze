---
name: feedback-profiles-locate-benchmarks-size
description: "Magnus's profiling strategy: a profile's hotspots are far better than guesses at where the cost is, its shares are distorted; fix the hotspots, then measure how big each was."
metadata:
  node_type: memory
  type: feedback
  originSessionId: d7de920f-244c-43d2-a951-9a0fab6c0ea8
  modified: 2026-11-30T02:43:52.199Z
---

Magnus, 2026-11-30: "Profiles are always distorted, but usually what they claim are the expensive parts are incomparably
more accurate than one's guesses. So fix the hotspots and see how big they actually were is my strategy."

**Why:** in the System.Text.Json spike, the profiles named every real hotspot (the encoder's search, a `JsonNode` read, Newtonsoft's
renaming pass) and got each size wrong, sixfold over once and by half under once ([[project-pluggable-serializers-investigation]]).

**How to apply:** don't hold back a fix because a profile's share looks small, nor report that share as the cost. Fix what the
profile points at, then measure with a benchmark and report the measured size.
