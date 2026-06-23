WHEN TO USE
  When a workstation reports "C: drive full" or slow performance from disk pressure.
  Point Depth=1 at C:\ for a 30-second top-level breakdown; Depth=2-3 to drill into suspects.

WHAT IT DOES
  Recursive file enumeration. Aggregates sizes into every ancestor folder up to Depth levels.
  Returns Top N rows sorted by size descending.

WHAT IT DOES NOT DO
  Does not delete anything. Pair with tech.advanced-disk-cleanup or maint.disk-cleanup-advanced
  if you actually want to reclaim space.

GOTCHAS
  Large volumes can take several minutes. Permission-denied folders are silently skipped
  with a count reported via Warning stream. A 200GB C: with 1M files is typical ~3-5min.
