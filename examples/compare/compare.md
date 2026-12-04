# Footprint comparison: Shop, layered vs. Shop, vertical slices

- **Before:** Shop, layered (commit `0549c7c`)
- **After:** Shop, vertical slices (commit `0549c7c`)

| Measure | Shop, layered | Shop, vertical slices | Change |
|---|---:|---:|---:|
| Files | 44 | 26 | -18 (-41%) |
| Lines of C# | 1,079 | 853 | -226 (-21%) |
| Entry points | 14 | 14 | 0 |
| Needed (typical lines) | 101 | 40 | -61 (-60%) |
| Opened (typical lines) | 444 | 122 | -322 (-73%) |
| Opened (worst 10% lines) | 595 | 187 | -408 (-69%) |
| Opened (typical files) | 18 | 5 | -13 (-72%) |
| Reachable (typical lines) | 483 | 109 | -374 (-77%) |
| AI agent tokens (typical) | 5,023 | 1,279 | -3,744 (-75%) |
| AI agent tokens (worst 10%) | 6,577 | 1,912 | -4,665 (-71%) |
| Call depth (typical) | 4 | 3 | -1 (-25%) |
| Modules per entry point (typical) | 3 | 2 | -1 (-33%) |
| Cross-module dependencies | 6 | 0 | -6 (-100%) |

## Entry point changes

1 matched, 13 added, 13 removed.

| Entry point | Before (lines) | After (lines) | Change |
|---|---:|---:|---:|
| AbandonedOrdersJob | 549 | 187 | -362 (-66%) |
