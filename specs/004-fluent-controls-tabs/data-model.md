# Data & UI State Model: Modernized Workbench Controls and Tab Layout

## 1. Inspector Tab Topology (`MainForm.tabs`)

| Tab Index | Designer Name | Visible Label | Controls Inside | Enabled Lock While Converting |
|---|---|---|---|---|
| 0 (default) | `tabGeneral` | `General` | `label8`, `cmbOutputFormat`, `label20`, `cmbOutputName`, `label18`, `txtTrimStart`, `label19`, `txtTrimEnd` | `tlpGeneralGrid.Enabled = !isConverting` |
| 1 | `tabVideo` | `Video` | `label2`, `cmbVideoCodec`, `label24`, `cmbQualityMode`, `label1`, `cmbCrf`, `label25`, `txtVideoBitrate`, `label26`, `txtTargetSizeMB`, `label5`, `cmbPreset`, `label14`, `cmbScale`, `label15`, `cmbFps`, `label7`, `cmbPixFormat`, `label4`, `cmbProfile`, `label10`, `cmbLevel`, `label6`, `cmbTune` | `tlpVideoGrid.Enabled = !isConverting` |
| 2 | `tabAudio` | `Audio` | `label3`, `cmbAudioCodec`, `label16`, `cmbAudioBitrate` | `tlpAudioGrid.Enabled = !isConverting` |
| 3 | `tabSubtitle` | `Subtitle` | `label17`, `cmbSubs`, `lblSubtitleHint` | `tlpSubtitleGrid.Enabled = !isConverting` |
| 4 | `tabAdvanced` | `Advanced` | `label21`, `txtExtraArgs`, `labelQuickFlags`, `flpQuickFlags` (`btnFlag*`), `labelAdvPreview`, `txtAdvancedCommandPreview` | `txtExtraArgs.Enabled` and `flpQuickFlags.Enabled` |
| 5 | `tabCommand` | `Command & Log` | `btnCopyCommand`, `btnOpenLastLog`, `label23`, `txtCommandLine`, `label22`, `txtLog` | Always readable/copyable |

## 2. Dark Studio Token Extensions (`WorkbenchTheme`)

| Token | Hex | Contrast Pairing | Measured Ratio | Usage |
|---|---|---|---|---|
| `DisabledInputBg` | `#1E2026` | paired with `DisabledText` | `6.93:1` | Disabled `TextBox` / `ComboBox` / `CheckBox` fill |
| `DisabledText` | `#A0AAB8` | on `#1E2026` | `6.93:1` | Disabled input and dropdown text |
| `DisabledButtonBg` | `#21242B` | paired with `DisabledButtonText` | `6.40:1` | Disabled secondary/chip button fill |
| `DisabledButtonText` | `#9EA7B5` | on `#21242B` | `6.40:1` | Disabled secondary/chip button ink |
| `DisabledPrimaryBg` | `#243447` | paired with `DisabledPrimaryText` | `4.94:1` | Disabled primary CTA fill (`btnInstallUpdate`, etc.) |
| `DisabledPrimaryText` | `#94A3B8` | on `#243447` | `4.94:1` | Disabled primary CTA ink |
| `TabStripBg` | `#1E2026` | paired with `TextMuted` (`#B4BCC8`) | `8.50:1` | Unused tab strip and inactive tab surface |
| `ListHeaderBg` | `#202228` | paired with `TextSecondary` (`#CBD5E1`) | `10.71:1` | `ModernListView` header row & trailing header area |
| `ListAltRowBg` | `#1C1F26` | paired with `TextPrimary` (`#F3F4F6`) | `14.54:1` | Subtle alternating dark row in `ModernListView` |

## 3. Control Hierarchy Mapping

All serialized DTOs (`ConversionSettings`, `MyPreset`, `UiSettings`) and `AutomationId` values remain unchanged except renaming container `tabAudioTrim` -> `tabAudio` (plus new `tabGeneral` and `tabSubtitle`), while preserving every setting control's exact `Name` (`cmbOutputFormat`, `cmbOutputName`, `cmbAudioCodec`, `cmbAudioBitrate`, `cmbSubs`, `txtTrimStart`, `txtTrimEnd`).
