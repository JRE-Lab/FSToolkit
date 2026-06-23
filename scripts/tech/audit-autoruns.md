WHEN TO USE
  A user reports odd behavior (ads, pop-ups, slow boot) or you're doing a health check on a
  box that's been neglected. Also when an EDR alert fires and you want a second opinion on
  what's persistent.

WHAT IT DOES
  Enumerates the same surface as tech.autoruns (Run keys, Startup folders, auto-start services,
  logon/boot scheduled tasks, WMI permanent event subscriptions) and scores each entry for
  suspicion based on simple heuristics:
    - binary in AppData / Temp (+1)
    - random or GUID-style filename (+1)
    - unsigned binary (+2)
    - WMI permanent event subscription (+3 — almost always malicious)

WHAT IT DOES NOT DO
  Not an EDR replacement. Low score ≠ clean — legit software sometimes lives in AppData.
  High score ≠ certain malware — dev tools and portable apps trip heuristics all the time.
  Use this to prioritize what to look at, not as ground truth.

GOTCHAS
  Marked IsSensitive = true in audit because a positive finding often kicks off an incident
  response, and the audit record proves when an operator looked.
