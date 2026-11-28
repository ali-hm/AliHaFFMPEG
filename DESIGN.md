# AliHa FFMPEG Design Direction

Design Read: Desktop media conversion workbench for Windows users, in a calm native WinForms language, Dial: ENERGY 1 / RHYTHM 1 / MOTION 1.

## Identity & Dials

- **Product:** Native Windows WinForms GUI over `ffmpeg` and `ffprobe` for single-file and batch media conversion.
- **Dial:** `ENERGY 1 / RHYTHM 1 / MOTION 1` (calm utility chrome, consistent structured control grids, no decorative animation).
- **Focal point per screen:**
  - `Files & Queue`: bold `Convert` primary action and the file queue with live progress bar.
  - `Settings`: active preset readout (`lblPresetInfo`) above the three-column codec, output, and trim controls.
  - `Command & Log`: read-only `ffmpeg` command preview and rolling output log.
  - `About`: app version, detected `ffmpeg` binary, and update/download actions.
- **Identity motif:** Native Windows controls paired with one restrained steel-blue accent (`#005A9E`) for active preset readouts and external links, and crisp monospace (`Consolas`) strictly for live `ffmpeg` output.

## Color Palette

Every pairing below was verified with `antislop-human/contrast-check.py` against both `#FFFFFF` (ListView/TextBox window surface) and `#F0F0F0` (WinForms `SystemColors.Control` surface).

| Role | Value | Surface | Measured Ratio | Reason (R-31) |
|---|---|---|---|---|
| Primary surface | `SystemColors.Control` (`#F0F0F0`) | Form / tabs | Native | Matches Windows desktop chrome without custom skinning |
| Input / list surface | `SystemColors.Window` (`#FFFFFF`) | Lists / inputs | Native | Separates editable inputs and queue rows from chrome |
| Primary ink | `SystemColors.ControlText` (`#000000`) | `#F0F0F0` / `#FFFFFF` | 18.4:1 / 21.0:1 | Maximum legibility for labels, inputs, and pending rows |
| Secondary ink | `#333333` | `#F0F0F0` / `#FFFFFF` | 11.09:1 / 12.63:1 | Steps codec reference details cleanly below primary labels |
| Muted ink | `#555555` | `#F0F0F0` / `#FFFFFF` | 6.54:1 / 7.46:1 | Hardware probe hints, empty-state copy, and binary path notes |
| Accent (links & active preset) | `#005A9E` | `#F0F0F0` / `#FFFFFF` | 6.23:1 / 7.10:1 | One deliberate accent for GitHub links and active preset summary |
| Active link | `#003F73` | `#F0F0F0` | 9.41:1 | Clear pressed-link feedback |
| Visited link | `#5B2C8E` | `#F0F0F0` / `#FFFFFF` | 8.39:1 / 9.56:1 | Distinguishes visited links while exceeding AA |
| Status: Converting | `#944C00` | `#FFFFFF` | 6.38:1 | Warm amber paired with `"Converting..."` text |
| Status: Done | `#146C2E` | `#FFFFFF` | 6.53:1 | Deep green paired with `"Done"` text |
| Status: Failed / Warning | `Firebrick` (`#B22222`) | `#FFFFFF` / `#F0F0F0` | 6.68:1 / 5.86:1 | Error and compatibility warning highlight paired with explicit text |
| Status: Canceled | `DimGray` (`#696969`) | `#FFFFFF` | 5.49:1 | Neutral muted tone paired with `"Canceled"` text |

Status is never communicated by color alone: every queue row and warning displays explicit status text.

## Typography

- **UI font:** `Segoe UI`, 9pt regular for controls and labels (native Windows legibility and DPI scaling).
- **Emphasis:** `Segoe UI`, 9pt bold for `lblPresetInfo` and `lblWarnings`, 9.5pt bold for `btnConvert`, 16pt bold for `AboutForm` title (`lblTitle`).
- **Monospace:** `Consolas`, 8.5pt strictly for `txtLog` (raw `ffmpeg` stderr/stdout); never used for decorative headings.

## Layout, States & Accessibility

- **Layout:** Three task-ordered tabs (`Files & Queue`, `Settings`, `Command & Log`) with top-to-bottom, left-to-right visual flow. No decorative dividers, cards, badges, or shadows.
- **UI States (R-27):** Every data surface renders explicit empty, loading, and error states (queue empty prompt, media info default/probing text, log idle/running text, compatibility warning banner).
- **Keyboard & Screen Readers (R-32, R-39):**
  - `TabIndex` follows visual order on every tab and dialog, with each `Label` immediately preceding its paired control.
  - Every input, list, progress bar, and short-label button (`...`, `Del`) defines `AccessibleName`.
  - Every modal dialog sets `AcceptButton` and `CancelButton` so `Enter` and `Escape` work natively.
