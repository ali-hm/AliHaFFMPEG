# UI Controls & Accessibility Contract (`004-fluent-controls-tabs`)

## 1. Native Win32 / UIA3 Preservation Rules

1. **Buttons (`ModernButton : Button`)**:
   - Supports `ButtonRole`: `Secondary` (`4px` radius), `Primary` (`6px` radius), `Chip` (`4px` radius).
   - Preserves `BM_CLICK`, `AcceptButton` / `CancelButton`, `&` keyboard mnemonics, `UseMnemonic`, `AutoSize`, and `ControlType.Button`.
   - Draws `2px` `#7CC0FF` focus outline when `Focused && ShowFocusCues`.
2. **Tabs (`ModernTabControl : TabControl`)**:
   - Keeps `SysTabControl32` window class so `ControlType.Tab`, `TabItems`, `SelectionItemPattern.Select()`, `Ctrl+Tab`, and arrow navigation work unchanged.
   - Startup tab is index `0` (`"General"`), followed by `"Video"`, `"Audio"`, `"Subtitle"`, `"Advanced"`, `"Command & Log"`.
3. **ComboBoxes (`ModernComboBox : ComboBox`)**:
   - Keeps `DropDownStyle = DropDownList`, native `CB_GETCOUNT` / `CB_GETLBTEXT` / `CB_SETCURSEL` / `CBN_SELCHANGE`, and `DisplayMember` lookup via `GetItemText`.
   - Replaces Win32 bright dropdown arrow and flat border via `WM_PAINT` + `OwnerDrawFixed`.
4. **Inputs (`ModernTextBox : TextBox`, `ModernRichTextBox : RichTextBox`)**:
   - Preserves `ValuePattern` / `TextPattern`, `PlaceholderText`, `AllowDrop`, `EnableAutoDragDrop = false` on `txtLog`, and all existing `AutomationId` names.
   - Intercepts `WM_CTLCOLORSTATIC` (`0x2138`) / `WM_CTLCOLOREDIT` (`0x2133`) and `WM_NCPAINT` (`0x0085`) in Dark Studio mode so disabled fields stay dark (`#1E2026` + `#A0AAB8`) and focus rings highlight in `#3898FF`.
   - Frees owned native GDI `HBRUSH` handles deterministically in `Dispose(bool)` / handle recreation.
5. **Lists (`ModernListView : ListView`)**:
   - Preserves `ControlType.List` / `ListItem` / `DataItem`, `FullRowSelect`, `AllowDrop`, `ToolTipText`, and keyboard navigation.
   - Owner-draws column headers + `SysHeader32` trailing area in `#202228`, alternating dark rows, `#234974` selection highlight with `#3898FF` edge bar, and semantic status dot + text for `lstQueue` status column.
6. **Progress & Toggles (`ModernProgressBar : ProgressBar`, `ModernCheckBox : CheckBox`, `ModernCardPanel : Panel`)**:
   - Preserves `ControlType.ProgressBar` and `TogglePattern` on `chkNotify` / `chkShutdown`.
   - Replaces `BorderStyle.FixedSingle` black boxes on workbench cards with clean `1px` `BorderSubtle` (`#353944`) outlines (`SystemColors.WindowFrame` in High Contrast).

## 2. Live UI Test Contract (`AliHaFFMPEG.UiTests`)

- `SelectTab(win, ...)` targets `"General"`, `"Video"`, `"Audio"`, `"Subtitle"`, `"Advanced"`, `"Command"`.
- `AssertAllTabsLayout` verifies containment, visibility, and non-overlap across all 6 tabs at Default, `1040x680`, `1240x710`, and Maximized sizes plus `AboutForm`, `PresetBrowserForm`, and `PresetNameForm`.
- `ClickThrough_DragDropTargets_AndDestFolderDrop_Behavior` verifies drag-drop on `General` startup tab, `Command & Log` (`tabs.SelectedIndex = 5`), and `Video` (`tabs.SelectedIndex = 1`).
