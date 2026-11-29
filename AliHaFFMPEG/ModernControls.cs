using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AliHaFFMPEG
{
    internal enum ModernButtonRole
    {
        Secondary,
        Primary,
        Chip
    }

    internal static class ModernPaint
    {
        public static int ScalePx(Control control, int px)
        {
            var dpi = control != null && control.DeviceDpi > 0 ? control.DeviceDpi : 96;
            return Math.Max(1, (int)Math.Round(px * dpi / 96.0));
        }

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var maxRadius = Math.Min(bounds.Width, bounds.Height) / 2;
            var r = Math.Min(radius, maxRadius);
            if (r <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            var d = r * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath CreateTopRoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            var maxRadius = Math.Min(bounds.Width / 2, bounds.Height);
            var r = Math.Min(radius, maxRadius);
            if (r <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            var d = r * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddLine(bounds.Right, bounds.Bottom, bounds.X, bounds.Bottom);
            path.CloseFigure();
            return path;
        }
    }

    internal static class ModernNativeMethods
    {
        public const int WmSize = 0x0005;
        public const int WmPaint = 0x000F;
        public const int WmEraseBkgnd = 0x0014;
        public const int WmWindowPosChanging = 0x0046;
        public const int WmNcPaint = 0x0085;
        public const int WmReflectCtlColorEdit = 0x2133;
        public const int WmReflectCtlColorStatic = 0x2138;
        public const int EmSetMargins = 0x00D3;
        public const int EcLeftMargin = 0x0001;
        public const int EcRightMargin = 0x0002;
        public const int LvmGetHeader = 0x101F;
        public const int GwlStyle = -16;
        public const int WsHScroll = 0x00100000;
        public const int SbHorz = 0;
        public const uint SwpNosize = 0x0001;
        public const uint RdwInvalidate = 0x0001;
        public const uint RdwFrame = 0x0400;

        [StructLayout(LayoutKind.Sequential)]
        public struct WindowPos
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindowDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("user32.dll")]
        public static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowScrollBar(IntPtr hWnd, int wBar, [MarshalAs(UnmanagedType.Bool)] bool bShow);

        [DllImport("gdi32.dll")]
        public static extern int SetTextColor(IntPtr hdc, int color);

        [DllImport("gdi32.dll")]
        public static extern int SetBkColor(IntPtr hdc, int color);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateSolidBrush(int color);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)]
        private static extern int SetPreferredAppMode(int preferredAppMode);

        [DllImport("uxtheme.dll", EntryPoint = "#133", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AllowDarkModeForWindow(IntPtr hWnd, [MarshalAs(UnmanagedType.Bool)] bool allow);

        [DllImport("uxtheme.dll", EntryPoint = "#136", SetLastError = true)]
        private static extern void FlushMenuThemes();

        private static bool? _lastAppDarkMode;

        public static void ApplyPreferredAppDarkMode(bool dark)
        {
            if (_lastAppDarkMode == dark || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362))
            {
                return;
            }

            try
            {
                // Require SetPreferredAppMode(ForceDark) before DarkMode_Explorer, otherwise Windows strips visual styles to classic 3D scrollbars.
                _ = SetPreferredAppMode(dark ? 2 : 0);
                FlushMenuThemes();
                _lastAppDarkMode = dark;
            }
            catch
            {
            }
        }

        public static void ApplyDarkScrollbars(Control control, bool dark)
        {
            if (control == null || control.IsDisposed || !control.IsHandleCreated)
            {
                return;
            }

            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362))
            {
                return;
            }

            ApplyPreferredAppDarkMode(dark);
            try
            {
                _ = AllowDarkModeForWindow(control.Handle, dark);
                // Pass "ScrollBar" explicitly because Windows 11 renders horizontal scrollbars light under null sub-IDs.
                _ = SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : string.Empty, dark ? "ScrollBar" : null);
                _ = RedrawWindow(control.Handle, IntPtr.Zero, IntPtr.Zero, RdwFrame | RdwInvalidate);
            }
            catch
            {
            }
        }
    }

    internal sealed class ModernButton : Button
    {
        private ModernButtonRole _role = ModernButtonRole.Secondary;
        private bool _isActiveChip;
        private bool _hovered;
        private bool _pressed;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ModernButtonRole Role
        {
            get => _role;
            set
            {
                if (_role != value)
                {
                    _role = value;
                    ApplyThemeMode();
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsActiveChip
        {
            get => _isActiveChip;
            set
            {
                if (_isActiveChip != value)
                {
                    _isActiveChip = value;
                    ApplyThemeMode();
                }
            }
        }

        public ModernButton()
        {
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
                !hc);
            if (hc)
            {
                FlatStyle = FlatStyle.Standard;
                UseVisualStyleBackColor = _role != ModernButtonRole.Primary && !(_role == ModernButtonRole.Chip && _isActiveChip);
            }
            else
            {
                FlatStyle = FlatStyle.Flat;
                UseVisualStyleBackColor = false;
            }
            UpdateStyles();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            if (_pressed)
            {
                _pressed = false;
                Invalidate();
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (SystemInformation.HighContrast)
            {
                base.OnPaint(pevent);
                return;
            }

            var g = pevent.Graphics;
            var parentBg = Parent?.BackColor ?? WorkbenchTheme.WindowBg;
            g.Clear(parentBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            var radius = ModernPaint.ScalePx(this, _role == ModernButtonRole.Primary ? 6 : 4);
            ResolvePalette(out var fill, out var border, out var fore);

            using (var path = ModernPaint.CreateRoundedRect(rect, radius))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            if (Focused && ShowFocusCues && rect.Width > 8 && rect.Height > 8)
            {
                var focusRect = Rectangle.Inflate(rect, -2, -2);
                using var focusPath = ModernPaint.CreateRoundedRect(focusRect, Math.Max(2, radius - 2));
                using var focusPen = new Pen(WorkbenchTheme.AccentText, 1.5f);
                g.DrawPath(focusPen, focusPath);
            }

            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (!UseMnemonic)
            {
                flags |= TextFormatFlags.NoPrefix;
            }
            else if (!ShowKeyboardCues)
            {
                flags |= TextFormatFlags.HidePrefix;
            }
            var textRect = Rectangle.Inflate(ClientRectangle, -ModernPaint.ScalePx(this, 4), -1);
            TextRenderer.DrawText(g, Text, Font, textRect, fore, flags);
        }

        private void ResolvePalette(out Color fill, out Color border, out Color fore)
        {
            if (!Enabled)
            {
                if (_role == ModernButtonRole.Primary)
                {
                    fill = WorkbenchTheme.DisabledPrimaryBg;
                    border = WorkbenchTheme.BorderSubtle;
                    fore = WorkbenchTheme.DisabledPrimaryText;
                }
                else
                {
                    fill = WorkbenchTheme.DisabledButtonBg;
                    border = WorkbenchTheme.BorderSubtle;
                    fore = WorkbenchTheme.DisabledButtonText;
                }
                return;
            }

            switch (_role)
            {
                case ModernButtonRole.Primary:
                    fill = _pressed ? WorkbenchTheme.AccentPressed : (_hovered ? WorkbenchTheme.AccentHover : WorkbenchTheme.AccentPrimary);
                    border = WorkbenchTheme.AccentBorder;
                    fore = Color.White;
                    break;
                case ModernButtonRole.Chip:
                    fill = _isActiveChip
                        ? WorkbenchTheme.SelectedRowBg
                        : (_pressed ? WorkbenchTheme.CardBg : (_hovered ? WorkbenchTheme.ButtonBg : WorkbenchTheme.InputBg));
                    border = _isActiveChip || _hovered ? WorkbenchTheme.AccentBorder : WorkbenchTheme.BorderControl;
                    fore = _isActiveChip ? Color.White : (_hovered ? WorkbenchTheme.TextPrimary : WorkbenchTheme.TextSecondary);
                    break;
                default:
                    fill = _pressed ? WorkbenchTheme.CardBg : (_hovered ? WorkbenchTheme.ButtonHoverBg : WorkbenchTheme.ButtonBg);
                    border = _hovered || Focused ? WorkbenchTheme.BorderControlHover : WorkbenchTheme.BorderControl;
                    fore = WorkbenchTheme.TextPrimary;
                    break;
            }
        }
    }

    internal sealed class ModernTabControl : TabControl
    {
        private int _hoverIndex = -1;

        public ModernTabControl()
        {
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            // Suppress SysTabControl32 light background strip and 3D page edge in Dark Studio mode.
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
                !hc);
            DrawMode = hc ? TabDrawMode.OwnerDrawFixed : TabDrawMode.Normal;
            UpdateStyles();
            Invalidate();
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (!SystemInformation.HighContrast)
            {
                base.OnDrawItem(e);
                return;
            }

            if (e.Index < 0 || e.Index >= TabCount)
            {
                return;
            }

            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var bg = selected ? SystemColors.Highlight : SystemColors.Control;
            var fg = selected ? SystemColors.HighlightText : SystemColors.ControlText;
            using (var brush = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            var text = TabPages[e.Index].Text.Replace("&&", "&", StringComparison.Ordinal);
            TextRenderer.DrawText(
                e.Graphics,
                text,
                Font,
                e.Bounds,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (SystemInformation.HighContrast)
            {
                return;
            }

            var next = -1;
            for (var i = 0; i < TabCount; i++)
            {
                if (GetTabRect(i).Contains(e.Location))
                {
                    next = i;
                    break;
                }
            }

            if (next != _hoverIndex)
            {
                _hoverIndex = next;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                base.OnPaint(e);
                return;
            }

            var g = e.Graphics;
            var stripBottom = TabCount > 0 ? GetTabRect(0).Bottom : ModernPaint.ScalePx(this, 28);
            var bodyRect = new Rectangle(0, stripBottom, Math.Max(1, Width - 1), Math.Max(1, Height - stripBottom - 1));

            using (var bodyBrush = new SolidBrush(WorkbenchTheme.CardBg))
            using (var stripBrush = new SolidBrush(WorkbenchTheme.TabStripBg))
            using (var borderPen = new Pen(WorkbenchTheme.BorderSubtle))
            {
                g.FillRectangle(bodyBrush, ClientRectangle);
                g.FillRectangle(stripBrush, 0, 0, Width, stripBottom);
                g.DrawRectangle(borderPen, bodyRect);
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var radius = ModernPaint.ScalePx(this, 4);
            var accentBarHeight = Math.Max(2, ModernPaint.ScalePx(this, 2));

            for (var i = 0; i < TabCount; i++)
            {
                var raw = GetTabRect(i);
                var selected = i == SelectedIndex;
                var hovered = !selected && i == _hoverIndex;

                var tabRect = selected
                    ? new Rectangle(raw.X + 1, raw.Y + 1, Math.Max(4, raw.Width - 2), Math.Max(4, stripBottom - raw.Y))
                    : new Rectangle(raw.X + 2, raw.Y + 3, Math.Max(4, raw.Width - 4), Math.Max(4, stripBottom - raw.Y - 4));

                var bg = selected
                    ? WorkbenchTheme.CardBg
                    : (hovered ? WorkbenchTheme.ButtonHoverBg : WorkbenchTheme.TabStripBg);

                using (var path = ModernPaint.CreateTopRoundedRect(tabRect, radius))
                using (var fill = new SolidBrush(bg))
                {
                    g.FillPath(fill, path);
                    if (selected)
                    {
                        using var pen = new Pen(WorkbenchTheme.BorderSubtle);
                        g.DrawLine(pen, tabRect.Left, tabRect.Bottom, tabRect.Left, tabRect.Top + radius);
                        g.DrawArc(pen, tabRect.Left, tabRect.Top, radius * 2, radius * 2, 180, 90);
                        g.DrawLine(pen, tabRect.Left + radius, tabRect.Top, tabRect.Right - radius, tabRect.Top);
                        g.DrawArc(pen, tabRect.Right - radius * 2, tabRect.Top, radius * 2, radius * 2, 270, 90);
                        g.DrawLine(pen, tabRect.Right, tabRect.Top + radius, tabRect.Right, tabRect.Bottom);
                    }
                }

                if (selected)
                {
                    using var cardBridge = new Pen(WorkbenchTheme.CardBg);
                    g.DrawLine(cardBridge, tabRect.Left + 1, stripBottom, tabRect.Right - 1, stripBottom);
                    using var accentBrush = new SolidBrush(WorkbenchTheme.AccentBorder);
                    g.FillRectangle(accentBrush, tabRect.Left + radius, tabRect.Top + 1, Math.Max(4, tabRect.Width - (radius * 2)), accentBarHeight);
                }

                if (selected && Focused && ShowFocusCues && tabRect.Width > 8 && tabRect.Height > 8)
                {
                    var focusRect = new Rectangle(tabRect.Left + 3, tabRect.Top + accentBarHeight + 2, tabRect.Width - 6, tabRect.Height - accentBarHeight - 4);
                    using var focusPen = new Pen(WorkbenchTheme.AccentText);
                    g.DrawRectangle(focusPen, focusRect);
                }

                var text = TabPages[i].Text.Replace("&&", "&", StringComparison.Ordinal);
                var fg = selected
                    ? WorkbenchTheme.TextPrimary
                    : (hovered ? WorkbenchTheme.TextPrimary : WorkbenchTheme.TextMuted);

                if (selected)
                {
                    using var boldFont = new Font(Font, FontStyle.Bold);
                    TextRenderer.DrawText(
                        g,
                        text,
                        boldFont,
                        tabRect,
                        fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                else
                {
                    TextRenderer.DrawText(
                        g,
                        text,
                        Font,
                        tabRect,
                        fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }
    }

    internal sealed class ModernComboBox : ComboBox
    {
        private bool _hovered;

        public ModernComboBox()
        {
            DoubleBuffered = true;
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            FlatStyle = hc ? FlatStyle.Standard : FlatStyle.Flat;
            DrawMode = hc ? DrawMode.Normal : DrawMode.OwnerDrawFixed;
            BackColor = hc ? SystemColors.Window : WorkbenchTheme.InputBg;
            ForeColor = hc ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ItemHeight = Math.Max(ModernPaint.ScalePx(this, 19), Font.Height + ModernPaint.ScalePx(this, 4));
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnDropDown(EventArgs e)
        {
            base.OnDropDown(e);
            Invalidate();
        }

        protected override void OnDropDownClosed(EventArgs e)
        {
            base.OnDropDownClosed(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                base.OnDrawItem(e);
                return;
            }

            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected &&
                           (e.State & DrawItemState.ComboBoxEdit) == 0;
            var bg = selected
                ? WorkbenchTheme.SelectedRowBg
                : (Enabled ? WorkbenchTheme.InputBg : WorkbenchTheme.DisabledInputBg);
            var fg = selected
                ? Color.White
                : (Enabled ? WorkbenchTheme.TextPrimary : WorkbenchTheme.DisabledText);

            using (var brush = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            if (e.Index >= 0 && e.Index < Items.Count)
            {
                var text = GetItemText(Items[e.Index]) ?? string.Empty;
                var textBounds = new Rectangle(
                    e.Bounds.X + ModernPaint.ScalePx(this, 4),
                    e.Bounds.Y,
                    Math.Max(1, e.Bounds.Width - ModernPaint.ScalePx(this, 6)),
                    e.Bounds.Height);
                TextRenderer.DrawText(
                    e.Graphics,
                    text,
                    e.Font ?? Font,
                    textBounds,
                    fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == ModernNativeMethods.WmPaint &&
                !SystemInformation.HighContrast &&
                DropDownStyle == ComboBoxStyle.DropDownList &&
                IsHandleCreated &&
                Width > 4 &&
                Height > 4)
            {
                PaintDarkSurface();
            }
        }

        private void PaintDarkSurface()
        {
            using var g = Graphics.FromHwnd(Handle);
            var parentBg = Parent?.BackColor ?? WorkbenchTheme.CardBg;
            g.Clear(parentBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            var radius = ModernPaint.ScalePx(this, 4);
            var bg = Enabled ? WorkbenchTheme.InputBg : WorkbenchTheme.DisabledInputBg;
            var border = !Enabled
                ? WorkbenchTheme.BorderSubtle
                : (Focused || DroppedDown
                    ? WorkbenchTheme.AccentBorder
                    : (_hovered ? WorkbenchTheme.BorderControlHover : WorkbenchTheme.BorderControl));

            using (var path = ModernPaint.CreateRoundedRect(rect, radius))
            using (var fill = new SolidBrush(bg))
            using (var pen = new Pen(border, Focused || DroppedDown ? 1.5f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            var arrowZone = ModernPaint.ScalePx(this, 22);
            var textRect = new Rectangle(
                ModernPaint.ScalePx(this, 6),
                1,
                Math.Max(4, Width - arrowZone - ModernPaint.ScalePx(this, 8)),
                Math.Max(4, Height - 2));
            var fg = Enabled ? WorkbenchTheme.TextPrimary : WorkbenchTheme.DisabledText;
            var displayText = SelectedIndex >= 0 && SelectedIndex < Items.Count
                ? GetItemText(Items[SelectedIndex]) ?? string.Empty
                : string.Empty;

            TextRenderer.DrawText(
                g,
                displayText,
                Font,
                textRect,
                fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            var chevronColor = Enabled ? WorkbenchTheme.TextSecondary : WorkbenchTheme.DisabledText;
            var cx = Width - (arrowZone / 2f) - 1f;
            var cy = (Height / 2f) + 1f;
            var arm = ModernPaint.ScalePx(this, 3);
            using var chevronPen = new Pen(chevronColor, 1.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLines(chevronPen, new[]
            {
                new PointF(cx - arm, cy - (arm * 0.55f)),
                new PointF(cx, cy + (arm * 0.45f)),
                new PointF(cx + arm, cy - (arm * 0.55f))
            });
        }
    }

    internal sealed class ModernTextBox : TextBox
    {
        private readonly Dictionary<int, IntPtr> _brushes = new Dictionary<int, IntPtr>();
        private bool _hovered;

        public ModernTextBox()
        {
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            BorderStyle = hc ? BorderStyle.Fixed3D : BorderStyle.FixedSingle;
            BackColor = hc ? SystemColors.Window : WorkbenchTheme.InputBg;
            ForeColor = hc ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            RefreshFrame();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var margin = ModernPaint.ScalePx(this, 6);
            var lParam = (IntPtr)((margin << 16) | (margin & 0xFFFF));
            _ = ModernNativeMethods.SendMessage(
                Handle,
                ModernNativeMethods.EmSetMargins,
                (IntPtr)(ModernNativeMethods.EcLeftMargin | ModernNativeMethods.EcRightMargin),
                lParam);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            RefreshFrame();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            RefreshFrame();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            RefreshFrame();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            RefreshFrame();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            RefreshFrame();
        }

        protected override void WndProc(ref Message m)
        {
            if (!SystemInformation.HighContrast &&
                (m.Msg == ModernNativeMethods.WmReflectCtlColorStatic || m.Msg == ModernNativeMethods.WmReflectCtlColorEdit))
            {
                var bg = Enabled ? WorkbenchTheme.InputBg : WorkbenchTheme.DisabledInputBg;
                var fg = Enabled ? WorkbenchTheme.TextPrimary : WorkbenchTheme.DisabledText;
                _ = ModernNativeMethods.SetTextColor(m.WParam, ColorTranslator.ToWin32(fg));
                _ = ModernNativeMethods.SetBkColor(m.WParam, ColorTranslator.ToWin32(bg));
                m.Result = GetOrCreateBrush(bg);
                return;
            }

            base.WndProc(ref m);

            if (m.Msg == ModernNativeMethods.WmNcPaint &&
                !SystemInformation.HighContrast &&
                BorderStyle == BorderStyle.FixedSingle &&
                IsHandleCreated &&
                Width > 2 &&
                Height > 2)
            {
                PaintNonClientBorder();
            }
        }

        protected override void Dispose(bool disposing)
        {
            ClearBrushes();
            base.Dispose(disposing);
        }

        private IntPtr GetOrCreateBrush(Color color)
        {
            var argb = color.ToArgb();
            if (!_brushes.TryGetValue(argb, out var brush) || brush == IntPtr.Zero)
            {
                brush = ModernNativeMethods.CreateSolidBrush(ColorTranslator.ToWin32(color));
                _brushes[argb] = brush;
            }
            return brush;
        }

        private void ClearBrushes()
        {
            foreach (var brush in _brushes.Values)
            {
                if (brush != IntPtr.Zero)
                {
                    _ = ModernNativeMethods.DeleteObject(brush);
                }
            }
            _brushes.Clear();
        }

        private void RefreshFrame()
        {
            if (IsHandleCreated && !IsDisposed)
            {
                _ = ModernNativeMethods.RedrawWindow(
                    Handle,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    ModernNativeMethods.RdwFrame | ModernNativeMethods.RdwInvalidate);
            }
        }

        private void PaintNonClientBorder()
        {
            var hdc = ModernNativeMethods.GetWindowDC(Handle);
            if (hdc == IntPtr.Zero)
            {
                return;
            }
            try
            {
                using var g = Graphics.FromHdc(hdc);
                var border = !Enabled
                    ? WorkbenchTheme.BorderSubtle
                    : (Focused
                        ? WorkbenchTheme.AccentBorder
                        : (_hovered ? WorkbenchTheme.BorderControlHover : WorkbenchTheme.BorderControl));
                using var pen = new Pen(border);
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
            finally
            {
                _ = ModernNativeMethods.ReleaseDC(Handle, hdc);
            }
        }
    }

    internal sealed class ModernRichTextBox : RichTextBox
    {
        public ModernRichTextBox()
        {
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            BorderStyle = hc ? BorderStyle.Fixed3D : BorderStyle.FixedSingle;
            ModernNativeMethods.ApplyDarkScrollbars(this, !hc);
            if (IsHandleCreated && !IsDisposed)
            {
                _ = ModernNativeMethods.RedrawWindow(
                    Handle,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    ModernNativeMethods.RdwFrame | ModernNativeMethods.RdwInvalidate);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ModernNativeMethods.ApplyDarkScrollbars(this, !SystemInformation.HighContrast);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if (IsHandleCreated && !IsDisposed)
            {
                _ = ModernNativeMethods.RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, ModernNativeMethods.RdwFrame);
            }
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            if (IsHandleCreated && !IsDisposed)
            {
                _ = ModernNativeMethods.RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, ModernNativeMethods.RdwFrame);
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == ModernNativeMethods.WmNcPaint &&
                !SystemInformation.HighContrast &&
                BorderStyle == BorderStyle.FixedSingle &&
                IsHandleCreated &&
                Width > 2 &&
                Height > 2)
            {
                var hdc = ModernNativeMethods.GetWindowDC(Handle);
                if (hdc == IntPtr.Zero)
                {
                    return;
                }
                try
                {
                    using var g = Graphics.FromHdc(hdc);
                    using var pen = new Pen(Focused ? WorkbenchTheme.AccentBorder : WorkbenchTheme.BorderSubtle);
                    g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                }
                finally
                {
                    _ = ModernNativeMethods.ReleaseDC(Handle, hdc);
                }
            }
        }
    }

    internal sealed class ModernListView : ListView
    {
        private sealed class HeaderSubclass : NativeWindow
        {
            private readonly ModernListView _owner;

            public HeaderSubclass(ModernListView owner)
            {
                _owner = owner;
            }

            protected override void WndProc(ref Message m)
            {
                if (!SystemInformation.HighContrast && m.Msg == ModernNativeMethods.WmEraseBkgnd)
                {
                    using var g = Graphics.FromHdc(m.WParam);
                    var rect = GetHeaderClientRectangle(Handle);
                    using var brush = new SolidBrush(WorkbenchTheme.ListHeaderBg);
                    g.FillRectangle(brush, rect);
                    m.Result = (IntPtr)1;
                    return;
                }

                base.WndProc(ref m);

                if (!SystemInformation.HighContrast && m.Msg == ModernNativeMethods.WmPaint)
                {
                    _owner.PaintTrailingHeader(Handle);
                }
            }
        }

        private HeaderSubclass _headerSubclass;
        private BorderStyle _darkBorderStyle = BorderStyle.None;
        private bool _fittingAutoColumn;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int AutoFitColumnIndex { get; set; } = -1;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public BorderStyle DarkBorderStyle
        {
            get => _darkBorderStyle;
            set
            {
                _darkBorderStyle = value;
                ApplyThemeMode();
            }
        }

        public ModernListView()
        {
            DoubleBuffered = true;
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            OwnerDraw = !hc;
            BorderStyle = hc ? BorderStyle.Fixed3D : _darkBorderStyle;
            BackColor = hc ? SystemColors.Window : WorkbenchTheme.InputBg;
            ForeColor = hc ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            ModernNativeMethods.ApplyDarkScrollbars(this, !hc);
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ModernNativeMethods.ApplyDarkScrollbars(this, !SystemInformation.HighContrast);
            AttachHeaderSubclass();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            DetachHeaderSubclass();
            base.OnHandleDestroyed(e);
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                e.DrawDefault = true;
                base.OnDrawColumnHeader(e);
                return;
            }

            using (var bg = new SolidBrush(WorkbenchTheme.ListHeaderBg))
            using (var border = new Pen(WorkbenchTheme.BorderSubtle))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(border, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(border, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 5);
            }

            var pad = ModernPaint.ScalePx(this, 8);
            var textRect = new Rectangle(
                e.Bounds.X + pad,
                e.Bounds.Y,
                Math.Max(1, e.Bounds.Width - (pad * 2)),
                e.Bounds.Height);
            using var headerFont = new Font(Font, FontStyle.Bold);
            TextRenderer.DrawText(
                e.Graphics,
                e.Header?.Text ?? string.Empty,
                headerFont,
                textRect,
                WorkbenchTheme.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                e.DrawDefault = true;
                return;
            }
            if (View != View.Details)
            {
                e.DrawDefault = true;
            }
        }

        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                e.DrawDefault = true;
                base.OnDrawSubItem(e);
                return;
            }

            var selected = e.Item.Selected;
            var bg = selected
                ? WorkbenchTheme.SelectedRowBg
                : ((e.ItemIndex & 1) == 1 ? WorkbenchTheme.ListAltRowBg : WorkbenchTheme.InputBg);

            using (var bgBrush = new SolidBrush(bg))
            using (var sepPen = new Pen(WorkbenchTheme.RowDivider))
            {
                e.Graphics.FillRectangle(bgBrush, e.Bounds);
                e.Graphics.DrawLine(sepPen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }

            if (e.ColumnIndex == 0 && selected)
            {
                var barW = Math.Max(2, ModernPaint.ScalePx(this, 3));
                using var bar = new SolidBrush(WorkbenchTheme.AccentBorder);
                e.Graphics.FillRectangle(bar, e.Bounds.Left, e.Bounds.Top + 1, barW, Math.Max(1, e.Bounds.Height - 2));
            }

            var pad = ModernPaint.ScalePx(this, 8);
            var textX = e.Bounds.X + pad;
            var fg = selected ? Color.White : e.Item.ForeColor;

            if (e.ColumnIndex == 2 && e.Item.Tag is QueueItem queueItem)
            {
                var dotSize = ModernPaint.ScalePx(this, 7);
                var dotY = e.Bounds.Y + ((e.Bounds.Height - dotSize) / 2);
                var dotColor = selected ? Color.White : WorkbenchTheme.GetQueueStatusColor(queueItem.Status, highContrast: false);
                var oldSmooth = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var dotBrush = new SolidBrush(dotColor))
                {
                    e.Graphics.FillEllipse(dotBrush, textX, dotY, dotSize, dotSize);
                }
                e.Graphics.SmoothingMode = oldSmooth;
                textX += dotSize + ModernPaint.ScalePx(this, 6);
            }

            var textRect = new Rectangle(
                textX,
                e.Bounds.Y,
                Math.Max(1, e.Bounds.Right - textX - pad),
                e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                e.SubItem?.Text ?? string.Empty,
                Font,
                textRect,
                fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            FitAutoColumnToWidth(ClientSize.Width, shrinkOnly: false);
        }

        public void FitAutoColumn()
        {
            if (IsHandleCreated && !IsDisposed)
            {
                FitAutoColumnToWidth(ClientSize.Width, shrinkOnly: false);
            }
        }

        private void FitAutoColumnToWidth(int availableClientWidth, bool shrinkOnly)
        {
            if (_fittingAutoColumn || AutoFitColumnIndex < 0 || AutoFitColumnIndex >= Columns.Count || !IsHandleCreated || IsDisposed)
            {
                return;
            }

            var minWidth = ModernPaint.ScalePx(this, 120);
            var otherWidth = 0;
            for (var i = 0; i < Columns.Count; i++)
            {
                if (i != AutoFitColumnIndex)
                {
                    otherWidth += Columns[i].Width;
                }
            }

            var reserved = otherWidth + ModernPaint.ScalePx(this, 2);
            if (availableClientWidth <= reserved + minWidth)
            {
                return;
            }

            var targetWidth = availableClientWidth - reserved;
            var col = Columns[AutoFitColumnIndex];
            if ((shrinkOnly && col.Width <= targetWidth) || (!shrinkOnly && col.Width == targetWidth))
            {
                HideStaleHorizontalScrollBar(availableClientWidth, otherWidth + col.Width);
                return;
            }

            _fittingAutoColumn = true;
            try
            {
                col.Width = targetWidth;
                HideStaleHorizontalScrollBar(availableClientWidth, otherWidth + targetWidth);
            }
            finally
            {
                _fittingAutoColumn = false;
            }
        }

        private void HideStaleHorizontalScrollBar(int availableClientWidth, int totalColumnsWidth)
        {
            if (totalColumnsWidth <= availableClientWidth &&
                (ModernNativeMethods.GetWindowLong(Handle, ModernNativeMethods.GwlStyle) & ModernNativeMethods.WsHScroll) != 0)
            {
                _ = ModernNativeMethods.ShowScrollBar(Handle, ModernNativeMethods.SbHorz, false);
            }
        }

        protected override void WndProc(ref Message m)
        {
            // Pre-shrink the flexible column before SysListView32 handles WM_WINDOWPOSCHANGING/WM_SIZE so WS_HSCROLL never triggers.
            if (AutoFitColumnIndex >= 0 && IsHandleCreated && !IsDisposed)
            {
                if (m.Msg == ModernNativeMethods.WmWindowPosChanging && m.LParam != IntPtr.Zero)
                {
                    var wp = Marshal.PtrToStructure<ModernNativeMethods.WindowPos>(m.LParam);
                    if ((wp.flags & ModernNativeMethods.SwpNosize) == 0 && wp.cx > 0)
                    {
                        var ncWidth = Math.Max(0, Width - ClientSize.Width);
                        FitAutoColumnToWidth(wp.cx - ncWidth, shrinkOnly: true);
                    }
                }
                else if (m.Msg == ModernNativeMethods.WmSize)
                {
                    var nextClientWidth = unchecked((short)(m.LParam.ToInt64() & 0xFFFF));
                    if (nextClientWidth > 0)
                    {
                        FitAutoColumnToWidth(nextClientWidth, shrinkOnly: true);
                    }
                }
            }

            base.WndProc(ref m);

            if (m.Msg == ModernNativeMethods.WmNcPaint &&
                !SystemInformation.HighContrast &&
                BorderStyle == BorderStyle.FixedSingle &&
                IsHandleCreated &&
                Width > 2 &&
                Height > 2)
            {
                var hdc = ModernNativeMethods.GetWindowDC(Handle);
                if (hdc == IntPtr.Zero)
                {
                    return;
                }
                try
                {
                    using var g = Graphics.FromHdc(hdc);
                    using var pen = new Pen(Focused ? WorkbenchTheme.AccentBorder : WorkbenchTheme.BorderSubtle);
                    g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                }
                finally
                {
                    _ = ModernNativeMethods.ReleaseDC(Handle, hdc);
                }
            }
        }

        private void AttachHeaderSubclass()
        {
            DetachHeaderSubclass();
            if (!IsHandleCreated)
            {
                return;
            }
            var headerHwnd = ModernNativeMethods.SendMessage(Handle, ModernNativeMethods.LvmGetHeader, IntPtr.Zero, IntPtr.Zero);
            if (headerHwnd != IntPtr.Zero)
            {
                _headerSubclass = new HeaderSubclass(this);
                _headerSubclass.AssignHandle(headerHwnd);
            }
        }

        private void DetachHeaderSubclass()
        {
            if (_headerSubclass != null)
            {
                if (_headerSubclass.Handle != IntPtr.Zero)
                {
                    _headerSubclass.ReleaseHandle();
                }
                _headerSubclass = null;
            }
        }

        private static Rectangle GetHeaderClientRectangle(IntPtr headerHwnd)
        {
            using var g = Graphics.FromHwnd(headerHwnd);
            return Rectangle.Round(g.VisibleClipBounds);
        }

        private void PaintTrailingHeader(IntPtr headerHwnd)
        {
            if (SystemInformation.HighContrast || Columns.Count == 0)
            {
                return;
            }

            var totalColWidth = 0;
            foreach (ColumnHeader col in Columns)
            {
                totalColWidth += col.Width;
            }

            using var g = Graphics.FromHwnd(headerHwnd);
            var clip = Rectangle.Round(g.VisibleClipBounds);
            if (clip.Width <= 0 || clip.Height <= 0)
            {
                return;
            }

            if (totalColWidth < clip.Right)
            {
                var trail = new Rectangle(totalColWidth, 0, clip.Right - totalColWidth, clip.Height);
                using var bg = new SolidBrush(WorkbenchTheme.ListHeaderBg);
                using var border = new Pen(WorkbenchTheme.BorderSubtle);
                g.FillRectangle(bg, trail);
                g.DrawLine(border, trail.Left, trail.Bottom - 1, trail.Right, trail.Bottom - 1);
            }
        }
    }

    internal sealed class ModernProgressBar : ProgressBar
    {
        public ModernProgressBar()
        {
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
                !hc);
            UpdateStyles();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                base.OnPaint(e);
                return;
            }

            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? WorkbenchTheme.FooterBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            var radius = ModernPaint.ScalePx(this, 3);

            using (var trackPath = ModernPaint.CreateRoundedRect(rect, radius))
            using (var trackBrush = new SolidBrush(WorkbenchTheme.InputBg))
            using (var trackPen = new Pen(WorkbenchTheme.BorderSubtle))
            {
                g.FillPath(trackBrush, trackPath);
                g.DrawPath(trackPen, trackPath);
            }

            var span = Math.Max(1, Maximum - Minimum);
            var ratio = Math.Clamp((double)(Value - Minimum) / span, 0.0, 1.0);
            if (ratio <= 0.0)
            {
                return;
            }

            var fillWidth = (int)Math.Round((rect.Width - 2) * ratio);
            if (fillWidth <= 0)
            {
                return;
            }

            var fillRect = new Rectangle(1, 1, Math.Max(2, fillWidth), Math.Max(2, rect.Height - 1));
            using var fillPath = ModernPaint.CreateRoundedRect(fillRect, Math.Max(1, radius - 1));
            using var fillBrush = new SolidBrush(WorkbenchTheme.AccentBorder);
            g.FillPath(fillBrush, fillPath);
        }
    }

    internal sealed class ModernCheckBox : CheckBox
    {
        private bool _hovered;

        public ModernCheckBox()
        {
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
                !hc);
            UpdateStyles();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (SystemInformation.HighContrast)
            {
                base.OnPaint(pevent);
                return;
            }

            var g = pevent.Graphics;
            g.Clear(Parent?.BackColor ?? WorkbenchTheme.FooterBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var boxSize = ModernPaint.ScalePx(this, 15);
            var boxY = Math.Max(0, (Height - boxSize) / 2);
            var boxRect = new Rectangle(1, boxY, boxSize, boxSize);
            var radius = ModernPaint.ScalePx(this, 3);

            var boxFill = !Enabled
                ? WorkbenchTheme.DisabledInputBg
                : (Checked ? WorkbenchTheme.AccentPrimary : WorkbenchTheme.InputBg);
            var boxBorder = !Enabled
                ? WorkbenchTheme.BorderSubtle
                : (Focused || _hovered || Checked ? WorkbenchTheme.AccentBorder : WorkbenchTheme.BorderControl);

            using (var boxPath = ModernPaint.CreateRoundedRect(boxRect, radius))
            using (var brush = new SolidBrush(boxFill))
            using (var pen = new Pen(boxBorder))
            {
                g.FillPath(brush, boxPath);
                g.DrawPath(pen, boxPath);
            }

            if (Checked)
            {
                var checkColor = Enabled ? Color.White : WorkbenchTheme.DisabledText;
                using var checkPen = new Pen(checkColor, Math.Max(1.6f, boxSize / 8.5f))
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };
                g.DrawLines(checkPen, new[]
                {
                    new PointF(boxRect.Left + (boxSize * 0.22f), boxRect.Top + (boxSize * 0.54f)),
                    new PointF(boxRect.Left + (boxSize * 0.43f), boxRect.Top + (boxSize * 0.75f)),
                    new PointF(boxRect.Left + (boxSize * 0.78f), boxRect.Top + (boxSize * 0.28f))
                });
            }

            var textX = boxRect.Right + ModernPaint.ScalePx(this, 6);
            var textRect = new Rectangle(textX, 0, Math.Max(4, Width - textX - 2), Height);
            var fg = Enabled ? WorkbenchTheme.TextSecondary : WorkbenchTheme.DisabledText;
            var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (!UseMnemonic)
            {
                flags |= TextFormatFlags.NoPrefix;
            }
            else if (!ShowKeyboardCues)
            {
                flags |= TextFormatFlags.HidePrefix;
            }
            TextRenderer.DrawText(g, Text, Font, textRect, fg, flags);

            if (Focused && ShowFocusCues)
            {
                var focusRect = new Rectangle(0, 0, Math.Max(4, Width - 1), Math.Max(4, Height - 1));
                using var focusPen = new Pen(WorkbenchTheme.AccentText) { DashStyle = DashStyle.Dot };
                g.DrawRectangle(focusPen, focusRect);
            }
        }
    }

    internal sealed class ModernListBox : ListBox
    {
        public ModernListBox()
        {
            ApplyThemeMode();
        }

        public void ApplyThemeMode()
        {
            var hc = SystemInformation.HighContrast;
            BorderStyle = BorderStyle.None;
            BackColor = hc ? SystemColors.Window : WorkbenchTheme.SidebarBg;
            ForeColor = hc ? SystemColors.WindowText : WorkbenchTheme.TextPrimary;
            ModernNativeMethods.ApplyDarkScrollbars(this, !hc);
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ModernNativeMethods.ApplyDarkScrollbars(this, !SystemInformation.HighContrast);
        }
    }

    internal sealed class ModernCardPanel : Panel
    {
        public ModernCardPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var hc = SystemInformation.HighContrast;
            var border = hc ? SystemColors.WindowFrame : WorkbenchTheme.BorderSubtle;
            using var pen = new Pen(border);
            e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        }
    }
}
