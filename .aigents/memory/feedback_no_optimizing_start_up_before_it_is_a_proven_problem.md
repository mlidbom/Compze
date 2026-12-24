---
name: feedback_no_optimizing_start_up_before_it_is_a_proven_problem
description: "Never let a program's start-up time hold up or shape a design, nor spend work on it, unless it's proven to be a real problem (Magnus 2026-12-24)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: a7465124-9612-465a-ba09-98c82201ce0f
---

Magnus, 2026-12-24, on topic 442e484e549549c589260954adaea8ff, after I had written that the design of one typermedia navigator first had to
answer what it does to the start of a short-lived program, "such as a hook or a command, where every millisecond counts":
"No. Unless it is proven that it is a real problem (and every single "it starts too slow" has proven nonsense") we do not spend time
optimizing this."

**Why:** every earlier worry that something starts too slowly turned out to be nonsense, and each cost time.

**How to apply:** don't raise start-up time as an open question or a condition of a design, and don't measure or optimize it in advance. If a
user of the program really notices it, prove that first. The numbers in [[project_typermedia_client_start_cost]] say what a start costs, not
that it is a problem.
