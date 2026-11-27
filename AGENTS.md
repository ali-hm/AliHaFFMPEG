# Repository Agent Rules

## Antislop (During Mode)

For all future UI, copywriting, documentation, and code-comment work in this repository, apply `antislop` and `antislop-code` in **during** mode:

- **Mode:** `during` (prevent slop while writing; do not wait for an after-the-fact pass).
- **UI and copy:** read `DESIGN.md` (when present) for visual direction, then apply `antislop` rules (`R-01` through `R-40`) during planning and implementation.
  - Never use em dashes (`—`) in UI copy, docs, or README prose (`R-02`).
  - Keep all text and status colors at or above WCAG AA contrast: 4.5:1 normal text, 3:1 large text (`R-25`).
  - Keep keyboard navigation (`Tab`/`Shift+Tab`, `Enter`/`Space`, `Escape`) and accessible control names intact across all WinForms dialogs (`R-32`, `R-39`).
  - Provide explicit empty, loading, and error states for data views (`R-27`).
  - Verify changes by building and running tests before finishing (`R-35`).
- **Code comments (`antislop-code`):**
  - Comment only non-obvious constraints, platform quirks, invariants, or why a workaround exists.
  - Keep comments short (one line, two at most), natural, and sentence case.
  - Avoid decorative separator banners, ALL-CAPS headers, step-by-step narration, obvious restatements, signature-echo docs, vague TODOs, and decorative emoji.
- **Delivery Gate:** run the `antislop` Delivery Gate and `antislop-code` Code Comment Checklist before finalizing UI or copy work.

## Build and Test

```powershell
dotnet build AliHaFFMPEG.sln -c Release
dotnet test AliHaFFMPEG.Core.Tests -c Release --no-build
```
