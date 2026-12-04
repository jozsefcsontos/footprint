# Examples

| Folder | What it is |
|---|---|
| [`shop.json`](shop.json) | A config that uses every field, for reference. |
| [`layered/`](layered/) | A small shop in layers: controllers, managers, repositories and shared services. |
| [`slices/`](slices/) | The same shop in vertical slices: one file per feature. |
| [`compare/`](compare/) | A generated side-by-side comparison of `layered` and `slices` (`compare.md` and `index.html`). |

`layered` and `slices` have the same features and behaviour, so Footprint's numbers compare their structure. The main [README](../README.md#example-layered-vs-vertical-slices) shows the comparison. Each folder holds:
- `src/`: the code. It builds with `dotnet build src/Shop.Web`.
- `layered.json` or `slices.json`: the Footprint config.
- `report/`: what Footprint wrote for it. Start with `report.md`, or open `index.html` from a clone.

To make the reports and the comparison again, from the repository root:

```powershell
pwsh ./footprint.ps1 -Config examples/layered/layered.json -OutDir examples/layered/report
pwsh ./footprint.ps1 -Config examples/slices/slices.json -OutDir examples/slices/report
pwsh ./footprint.ps1 -Compare examples/layered/report examples/slices/report -OutDir examples/compare
```
