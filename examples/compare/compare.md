# Footprint comparison: Shop, layered vs. Shop, vertical slices

- **Before:** Shop, layered (commit `048d209`)
- **After:** Shop, vertical slices (commit `048d209`)

| Metric | Shop, layered | Shop, vertical slices | Change |
|---|---:|---:|---:|
| Projects | 3 | 1 | -2 (-67%) |
| Files | 44 | 26 | -18 (-41%) |
| Source lines | 951 | 774 | -177 (-19%) |
| Executable lines | 358 | 307 | -51 (-14%) |
| Types | 61 | 58 | -3 (-5%) |
| Methods | 161 | 76 | -85 (-53%) |
| Maintainability Index (0-100) | 87 | 86 | -1 (-1%) |
| Lowest Method MI | 50 | 47 | -3 (-6%) |
| Methods with MI < 20 (Yellow/Red) | 0 | 0 | 0 |
| Cyclomatic Complexity (total) | 299 | 224 | -75 (-25%) |
| Max Method Cyclomatic Complexity | 10 | 10 | 0 |
| Methods with CC > 20 (Red) | 0 | 0 | 0 |
| Avg Class Coupling | 6.0 | 7.2 | +1.2 (+20%) |
| Max Class Coupling | 34 | 29 | -5 (-15%) |
| Classes with Coupling > 30 (Red) | 1 | 0 | -1 (-100%) |
| Max Depth of Inheritance | 3 | 2 | -1 (-33%) |
| Cross-module dependencies | 6 | 0 | -6 (-100%) |
| Module dependency cycles | 1 | 0 | -1 (-100%) |
| Class dependency cycles | 0 | 0 | 0 |
| Entry point total CC (median) | 23 | 12 | -11 (-48%) |
| Entry point classes touched (median) | 10 | 5 | -5 (-50%) |
| Entry point call depth (median) | 4 | 3 | -1 (-25%) |
| Code it runs per entry point: lines (median) | 103 | 55 | -48 (-47%) |
| Code it runs per entry point: tokens (median) | 1,393 | 829 | -564 (-40%) |
| Code you read per entry point: lines (median) | 501 | 138 | -363 (-72%) |
| Code you read per entry point: tokens (median) | 5,438 | 1,374 | -4,064 (-75%) |
| Code it depends on per entry point: lines (median) | 483 | 109 | -374 (-77%) |
| Code it depends on per entry point: tokens (median) | 4,996 | 1,018 | -3,978 (-80%) |

## Largest class metric changes

| Class | MI | CC | Class Coupling |
|---|---:|---:|---:|
| Program | 44 -> 38 (-6 (-14%)) | 2 -> 2 (0) | 10 -> 19 (+9 (+90%)) |
