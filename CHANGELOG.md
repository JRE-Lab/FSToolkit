# FSToolkit.Next — Changelog
by James Elliott

## v10.6.5 (current)
- Subnet scan: multi-method discovery (ping + TCP ports + ARP) finds ping-silent devices; resolves host names; hardened.
- Richer peripheral names (bus-reported desc + manufacturer + VID:PID); per-device driver details on USB nodes.

## v10.6.4
- Performance: faster name resolution after Enter (no per-suffix double-retry); fast deterministic layout for large (post-scan) graphs instead of O(n^2) physics.

## v10.6.3
- Press Enter in the computer box to immediately run preflight and load the overview.

## v10.6.2
- Portable across sites: DNS suffix auto-detected from the host PC, with a Network-settings override (saved). Works at any site without knowing the domain in advance.

## v10.6.1
- Fixed graph actions needing a username (AD groups, contact info): params now declared + auto-filled from user nodes.

## v10.6.0
- Graph-first Phase 1: inline results, all 94 actions runnable from the graph (categorized),
  live node-status updates, monitoring mode (30s auto-refresh + change pulsing), drill-down sub-graphs.

## v10.5.4
- Fixed: remote -Session parameter binding in the loopback proxies (positional-arg error). Remote targets work.

## v10.5.3
- Added: startup warning when not running as administrator (prevents confusing "Access is denied" cascades).
- Fixed: remote-target overview/data collection (loopback shim was mis-routing remote -Session calls).

## v10.5.x
- Graph view: 6 new data categories (scheduled tasks, listening ports, key software, expiring
  certs, pending updates, hardware); per-node action lists; search/filter; issues-only toggle;
  snapshot + diff; PNG/JSON export; re-root to explore other hosts; parallel collection.

## v10.4.x
- Graph: live-detail fetch on node select; per-node action buttons; details-panel scroll fix.

## v10.3.0
- Loopback safety for all 95 scripts (the local machine works as a target everywhere now).
- Enriched scripts: event log (pulls recent errors), printers, BitLocker, monitors, USB.

## v10.2.x
- Graph view introduced: machine-centered node map, health coloring, collapsible clusters,
  right-click actions, passive LAN discovery.
- Fixed local-machine overview population.

## v10.1.x
- Fixed result Table population (PSObject columns), split Stream/Table view.

## v10.0.x
- Recovered from total source loss via decompile; rebuilt .NET 8 WPF app.
- Fixed DNS wildcard wrong-host targeting, friendly errors, live execution panel.
