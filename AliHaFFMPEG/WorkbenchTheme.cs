using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AliHaFFMPEG
{
    /// <summary>Dark Studio color tokens and High Contrast adaptation shared across all forms.</summary>
    internal static class WorkbenchTheme
    {
        public static readonly Color WindowBg = Color.FromArgb(28, 30, 34);
        public static readonly Color SidebarBg = Color.FromArgb(34, 37, 43);
        public static readonly Color CardBg = Color.FromArgb(35, 38, 45);
        public static readonly Color TabHeaderBg = Color.FromArgb(32, 34, 40);
        public static readonly Color FooterBg = Color.FromArgb(24, 26, 30);
        public static readonly Color QueueFooterBg = Color.FromArgb(31, 34, 40);
        public static readonly Color HintStripBg = Color.FromArgb(27, 29, 35);
        public static readonly Color InputBg = Color.FromArgb(24, 26, 31);
        public static readonly Color LogBg = Color.FromArgb(21, 23, 27);
        public static readonly Color ButtonBg = Color.FromArgb(40, 44, 52);
        public static readonly Color ButtonHoverBg = Color.FromArgb(50, 55, 65);
        public static readonly Color BorderSubtle = Color.FromArgb(53, 57, 68);
        public static readonly Color BorderControl = Color.FromArgb(112, 120, 135);
        public static readonly Color BorderControlHover = Color.FromArgb(138, 148, 166);
        public static readonly Color AccentPrimary = Color.FromArgb(0, 90, 158);
        public static readonly Color AccentHover = Color.FromArgb(0, 76, 135);
        public static readonly Color AccentPressed = Color.FromArgb(0, 62, 110);
        public static readonly Color AccentBorder = Color.FromArgb(56, 152, 255);
        public static readonly Color AccentText = Color.FromArgb(124, 192, 255);
        public static readonly Color SelectedRowBg = Color.FromArgb(35, 73, 116);
        public static readonly Color TabStripBg = Color.FromArgb(30, 32, 38);
        public static readonly Color ListHeaderBg = Color.FromArgb(32, 34, 40);
        public static readonly Color ListAltRowBg = Color.FromArgb(28, 31, 38);
        public static readonly Color RowDivider = Color.FromArgb(38, 42, 51);
        public static readonly Color DisabledInputBg = Color.FromArgb(30, 32, 38);
        public static readonly Color DisabledText = Color.FromArgb(160, 170, 184);
        public static readonly Color DisabledButtonBg = Color.FromArgb(33, 36, 43);
        public static readonly Color DisabledButtonText = Color.FromArgb(158, 167, 181);
        public static readonly Color DisabledPrimaryBg = Color.FromArgb(36, 52, 71);
        public static readonly Color DisabledPrimaryText = Color.FromArgb(148, 163, 184);
        public static readonly Color TextPrimary = Color.FromArgb(243, 244, 246);
        public static readonly Color TextMuted = Color.FromArgb(180, 188, 200);
        public static readonly Color TextSecondary = Color.FromArgb(203, 213, 225);
        public static readonly Color BadgeModifiedBg = Color.FromArgb(61, 46, 20);
        public static readonly Color BadgeModifiedFg = Color.FromArgb(252, 211, 77);
        public static readonly Color StatusPending = Color.FromArgb(226, 232, 240);
        public static readonly Color StatusConverting = Color.FromArgb(252, 211, 77);
        public static readonly Color StatusDone = Color.FromArgb(74, 222, 128);
        public static readonly Color StatusFailed = Color.FromArgb(252, 165, 165);
        public static readonly Color StatusCanceled = Color.FromArgb(180, 188, 200);
        public static readonly Color VisitedLink = Color.FromArgb(199, 146, 234);

        private const int DwmwaUseImmersiveDarkMode = 20;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static bool IsHighContrast => SystemInformation.HighContrast;

        public static void ApplyWindowChrome(Form form)
        {
            if (form == null || form.IsDisposed || !form.IsHandleCreated)
            {
                return;
            }
            var dark = IsHighContrast ? 0 : 1;
            ModernNativeMethods.ApplyPreferredAppDarkMode(dark == 1);
            try
            {
                _ = DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
            }
            catch
            {
            }
        }

        public static void ApplyForm(Form form)
        {
            if (form == null || form.IsDisposed)
            {
                return;
            }
            var hc = IsHighContrast;
            form.BackColor = hc ? SystemColors.Control : WindowBg;
            form.ForeColor = hc ? SystemColors.ControlText : TextPrimary;
            ApplyWindowChrome(form);
            ApplyChildren(form, hc);
        }

        public static Color GetQueueStatusColor(QueueStatus status, bool highContrast)
        {
            if (highContrast)
            {
                return SystemColors.WindowText;
            }
            return status switch
            {
                QueueStatus.Converting => StatusConverting,
                QueueStatus.Done => StatusDone,
                QueueStatus.KeptOriginal => AccentText,
                QueueStatus.Failed => StatusFailed,
                QueueStatus.Canceled => StatusCanceled,
                _ => StatusPending
            };
        }

        public static void ApplyChildren(Control parent, bool highContrast)
        {
            foreach (Control child in parent.Controls)
            {
                switch (child)
                {
                    case ModernButton mbtn:
                        mbtn.ApplyThemeMode();
                        break;
                    case Button btn:
                        StyleSecondaryButton(btn, highContrast);
                        break;
                    case ModernTextBox mtb:
                        mtb.ApplyThemeMode();
                        break;
                    case TextBox tb:
                        tb.BackColor = highContrast ? SystemColors.Window : InputBg;
                        tb.ForeColor = highContrast ? SystemColors.WindowText : TextPrimary;
                        tb.BorderStyle = highContrast ? BorderStyle.Fixed3D : BorderStyle.FixedSingle;
                        break;
                    case ModernRichTextBox mrtb:
                        mrtb.BackColor = highContrast ? SystemColors.Window : InputBg;
                        mrtb.ForeColor = highContrast ? SystemColors.WindowText : TextPrimary;
                        mrtb.ApplyThemeMode();
                        break;
                    case RichTextBox rtb:
                        rtb.BackColor = highContrast ? SystemColors.Window : InputBg;
                        rtb.ForeColor = highContrast ? SystemColors.WindowText : TextPrimary;
                        rtb.BorderStyle = highContrast ? BorderStyle.Fixed3D : BorderStyle.FixedSingle;
                        break;
                    case ModernComboBox mcb:
                        mcb.ApplyThemeMode();
                        break;
                    case ComboBox cb:
                        cb.BackColor = highContrast ? SystemColors.Window : InputBg;
                        cb.ForeColor = highContrast ? SystemColors.WindowText : TextPrimary;
                        cb.FlatStyle = highContrast ? FlatStyle.Standard : FlatStyle.Flat;
                        break;
                    case ModernListView mlv:
                        mlv.ApplyThemeMode();
                        break;
                    case ListView lv:
                        lv.BackColor = highContrast ? SystemColors.Window : InputBg;
                        lv.ForeColor = highContrast ? SystemColors.WindowText : TextPrimary;
                        lv.BorderStyle = highContrast ? BorderStyle.Fixed3D : BorderStyle.FixedSingle;
                        ModernNativeMethods.ApplyDarkScrollbars(lv, !highContrast);
                        break;
                    case ModernListBox mlb:
                        mlb.ApplyThemeMode();
                        break;
                    case ListBox lb:
                        lb.BackColor = highContrast ? SystemColors.Window : SidebarBg;
                        lb.ForeColor = highContrast ? SystemColors.WindowText : TextPrimary;
                        lb.BorderStyle = BorderStyle.None;
                        ModernNativeMethods.ApplyDarkScrollbars(lb, !highContrast);
                        break;
                    case ModernProgressBar mpb:
                        mpb.ApplyThemeMode();
                        break;
                    case ModernCheckBox mchk:
                        mchk.ForeColor = highContrast ? SystemColors.ControlText : TextSecondary;
                        mchk.ApplyThemeMode();
                        break;
                    case CheckBox chk:
                        chk.ForeColor = highContrast ? SystemColors.ControlText : TextSecondary;
                        break;
                    case LinkLabel lnk:
                        StyleLink(lnk, highContrast);
                        break;
                    case TabPage tp:
                        tp.BackColor = highContrast ? SystemColors.Control : CardBg;
                        tp.ForeColor = highContrast ? SystemColors.ControlText : TextPrimary;
                        ModernNativeMethods.ApplyDarkScrollbars(tp, !highContrast);
                        break;
                    case ModernTabControl mtc:
                        mtc.BackColor = highContrast ? SystemColors.Control : CardBg;
                        mtc.ForeColor = highContrast ? SystemColors.ControlText : TextPrimary;
                        mtc.ApplyThemeMode();
                        break;
                    case TabControl tc:
                        tc.BackColor = highContrast ? SystemColors.Control : CardBg;
                        tc.ForeColor = highContrast ? SystemColors.ControlText : TextPrimary;
                        break;
                }

                if (child.HasChildren)
                {
                    ApplyChildren(child, highContrast);
                }
            }
        }

        public static void StylePrimaryButton(Button btn, bool highContrast)
        {
            if (btn == null || btn.IsDisposed)
            {
                return;
            }
            if (btn is ModernButton mbtn)
            {
                mbtn.Role = ModernButtonRole.Primary;
                return;
            }
            if (highContrast)
            {
                btn.FlatStyle = FlatStyle.Standard;
                btn.UseVisualStyleBackColor = true;
                btn.BackColor = SystemColors.Highlight;
                btn.ForeColor = SystemColors.HighlightText;
                return;
            }
            btn.UseVisualStyleBackColor = false;
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = AccentPrimary;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = AccentBorder;
            btn.FlatAppearance.MouseOverBackColor = AccentHover;
            btn.FlatAppearance.MouseDownBackColor = AccentHover;
        }

        public static void StyleSecondaryButton(Button btn, bool highContrast)
        {
            if (btn == null || btn.IsDisposed)
            {
                return;
            }
            if (btn is ModernButton mbtn)
            {
                mbtn.Role = ModernButtonRole.Secondary;
                return;
            }
            if (highContrast)
            {
                btn.FlatStyle = FlatStyle.Standard;
                btn.UseVisualStyleBackColor = true;
                btn.BackColor = SystemColors.Control;
                btn.ForeColor = SystemColors.ControlText;
                return;
            }
            btn.UseVisualStyleBackColor = false;
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = ButtonBg;
            btn.ForeColor = TextPrimary;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = BorderControl;
            btn.FlatAppearance.MouseOverBackColor = ButtonHoverBg;
            btn.FlatAppearance.MouseDownBackColor = BorderSubtle;
        }

        public static void StyleChipButton(Button btn, bool active, bool highContrast)
        {
            if (btn == null || btn.IsDisposed)
            {
                return;
            }
            if (btn is ModernButton mbtn)
            {
                mbtn.Role = ModernButtonRole.Chip;
                mbtn.IsActiveChip = active;
                return;
            }
            if (highContrast)
            {
                btn.FlatStyle = FlatStyle.Standard;
                btn.UseVisualStyleBackColor = !active;
                btn.BackColor = active ? SystemColors.Highlight : SystemColors.Control;
                btn.ForeColor = active ? SystemColors.HighlightText : SystemColors.ControlText;
                return;
            }
            btn.UseVisualStyleBackColor = false;
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = active ? SelectedRowBg : InputBg;
            btn.ForeColor = active ? Color.White : TextSecondary;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = active ? AccentBorder : BorderControl;
            btn.FlatAppearance.MouseOverBackColor = active ? SelectedRowBg : ButtonBg;
        }

        public static void StyleLink(LinkLabel link, bool highContrast)
        {
            if (link == null || link.IsDisposed)
            {
                return;
            }
            if (highContrast)
            {
                link.LinkColor = SystemColors.HotTrack;
                link.ActiveLinkColor = SystemColors.HotTrack;
                link.VisitedLinkColor = SystemColors.HotTrack;
                return;
            }
            link.LinkColor = AccentText;
            link.ActiveLinkColor = Color.White;
            link.VisitedLinkColor = VisitedLink;
        }

        public static void ConfigureInspectorTabs(TabControl tabs, bool highContrast)
        {
            if (tabs == null || tabs.IsDisposed)
            {
                return;
            }
            if (tabs is ModernTabControl mtc)
            {
                mtc.ApplyThemeMode();
                return;
            }
            tabs.DrawMode = highContrast ? TabDrawMode.Normal : TabDrawMode.OwnerDrawFixed;
            tabs.Invalidate();
        }

        public static void DrawInspectorTabItem(TabControl tabs, DrawItemEventArgs e)
        {
            if (tabs == null || e.Index < 0 || e.Index >= tabs.TabPages.Count)
            {
                return;
            }

            var page = tabs.TabPages[e.Index];
            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var bg = selected ? CardBg : TabHeaderBg;
            var fg = selected ? AccentText : TextMuted;

            using (var brush = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            if (selected)
            {
                var lineHeight = Math.Max(2, (int)Math.Round(2 * tabs.DeviceDpi / 96.0));
                using var accent = new SolidBrush(AccentBorder);
                e.Graphics.FillRectangle(accent, e.Bounds.X, e.Bounds.Bottom - lineHeight, e.Bounds.Width, lineHeight);
            }

            var text = page.Text.Replace("&&", "&", StringComparison.Ordinal);
            TextRenderer.DrawText(
                e.Graphics,
                text,
                tabs.Font,
                e.Bounds,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
