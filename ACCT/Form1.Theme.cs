using System;
using System.Drawing;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal static class ThemePalette
    {
        public static Color Surface(Color color)
        {
            if (color.A == 0 || color == SystemColors.Highlight) return color;
            int shade = Math.Max(23, Math.Min(67, 270 - (color.R + color.G + color.B) / 3));
            return Color.FromArgb(shade, shade + 5, shade + 12);
        }

        public static Color Ink(Color color)
        {
            if (color.A == 0) return color;
            return color.GetBrightness() >= .65f ? color : Color.FromArgb(229, 235, 243);
        }
    }

    internal sealed class ThemeToolTip : ToolTip
    {
        public ThemeToolTip()
        {
            Draw += DrawDarkToolTip;
        }

        public void SetDarkPalette(bool dark)
        {
            if (OwnerDraw == dark) return;
            Color background = dark ? Color.FromArgb(34, 39, 46) : SystemColors.Info;
            Color foreground = dark ? Color.FromArgb(229, 235, 243) : SystemColors.InfoText;
            OwnerDraw = dark;
            BackColor = background;
            ForeColor = foreground;
        }

        private static void DrawDarkToolTip(object sender, DrawToolTipEventArgs e)
        {
            var tooltip = (ToolTip)sender;
            var textBounds = e.Bounds;
            // Use the native Light tooltip's text inset and the same font and line layout.
            textBounds.Inflate(-(int)Math.Round(3 * e.Graphics.DpiX / 96f),
                -(int)Math.Round(2 * e.Graphics.DpiY / 96f));
            e.DrawBackground();
            ControlPaint.DrawBorder(e.Graphics, e.Bounds, Color.FromArgb(74, 84, 98), ButtonBorderStyle.Solid);
            if (textBounds.Width > 0 && textBounds.Height > 0)
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, e.Font, textBounds, tooltip.ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    public partial class Form1
    {
        private sealed class ThemeSearchBox : TextBox
        {
            private string hint;
            private bool dark;

            public void SetHint(string text, bool darkMode)
            {
                hint = text;
                dark = darkMode;
                SendMessage(Handle, EM_SETCUEBANNER, (IntPtr)1, dark ? "" : text);
                Invalidate();
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                const int WM_PAINT = 0x000F;
                if (message.Msg != WM_PAINT || !dark || TextLength != 0 || !IsHandleCreated) return;
                using (var graphics = Graphics.FromHwnd(Handle))
                    TextRenderer.DrawText(graphics, hint, Font, ClientRectangle,
                        Color.FromArgb(176, 190, 208), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix
                            | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            }
        }

        private static readonly Color DarkControlBorder = Color.FromArgb(74, 84, 98);

        private bool darkTheme;
        private readonly ThemeToolTip menuToolTip = new ThemeToolTip { ShowAlways = true };
        private ToolStrip menuToolTipOwner;
        private ToolStripMenuItem themeMenuItem;
        private ToolStripMenuItem lightThemeItem;
        private ToolStripMenuItem darkThemeItem;
        private ToolStripRenderer lightMenuRenderer;
        private ContextMenuStrip titleBarMenu;
        private readonly ConditionalWeakTable<Control, ThemeColors> themeColors =
            new ConditionalWeakTable<Control, ThemeColors>();

        private sealed class ThemeColors
        {
            public Color Back, Fore, AppliedBack, AppliedFore;
            public bool VisualButton, InheritsBack, InheritsFore;
            public Color Border, Hover, Pressed, Checked;
            public Color Link, ActiveLink, VisitedLink;
        }

        private sealed class DarkMenuColors : ProfessionalColorTable
        {
            private static readonly Color Surface = Color.FromArgb(34, 39, 46);
            private static readonly Color ImageMargin = Color.FromArgb(43, 49, 58);
            private static readonly Color Selection = Color.FromArgb(62, 77, 97);
            public override Color MenuStripGradientBegin => Surface;
            public override Color MenuStripGradientEnd => Surface;
            public override Color ToolStripDropDownBackground => Surface;
            public override Color ImageMarginGradientBegin => ImageMargin;
            public override Color ImageMarginGradientMiddle => ImageMargin;
            public override Color ImageMarginGradientEnd => ImageMargin;
            public override Color MenuItemSelected => Selection;
            public override Color MenuItemSelectedGradientBegin => Selection;
            public override Color MenuItemSelectedGradientEnd => Selection;
            public override Color MenuItemPressedGradientBegin => Selection;
            public override Color MenuItemPressedGradientEnd => Selection;
            public override Color MenuBorder => Selection;
            public override Color MenuItemBorder => Selection;
        }

        private sealed class AppMenuCheckRenderer : ToolStripProfessionalRenderer
        {
            private readonly Color checkSurface;
            private readonly Color checkInk;
            private static readonly Color HoverSurface = Color.FromArgb(56, 61, 69);
            private readonly ToolStripMenuItem[] checkedMenus;
            private readonly bool dark;

            public AppMenuCheckRenderer(ProfessionalColorTable colors, bool dark, params ToolStripMenuItem[] checkedMenus)
                : base(colors)
            {
                this.dark = dark;
                this.checkedMenus = checkedMenus;
                checkSurface = dark ? Color.FromArgb(51, 70, 94) : Color.FromArgb(181, 215, 243);
                checkInk = dark ? Color.FromArgb(174, 215, 250) : Color.FromArgb(75, 81, 87);
            }

            private bool UsesCompactCheckStyle(ToolStripItem item)
            {
                return item.Owner is ToolStripDropDown dropdown &&
                    (checkedMenus.Length == 0
                        ? dropdown is ContextMenuStrip
                        : Array.IndexOf(checkedMenus, dropdown.OwnerItem) >= 0);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!dark || !UsesCompactCheckStyle(e.Item) || !e.Item.Selected)
                {
                    base.OnRenderMenuItemBackground(e);
                    return;
                }

                using (var hover = new SolidBrush(HoverSurface))
                    e.Graphics.FillRectangle(hover, 1, 0, e.Item.Width - 2, e.Item.Height);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                if (dark && e.Item is ToolStripMenuItem item)
                    e.ArrowColor = item.Enabled ? Color.WhiteSmoke : Color.FromArgb(140, 153, 170);
                base.OnRenderArrow(e);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                if (!UsesCompactCheckStyle(e.Item))
                {
                    base.OnRenderItemCheck(e);
                    return;
                }

                Rectangle box = e.ImageRectangle;
                using (var fill = new SolidBrush(checkSurface))
                    e.Graphics.FillRectangle(fill, box);
                var state = e.Graphics.Save();
                try
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var ink = new Pen(checkInk, Math.Max(1f, box.Width / 8f)))
                    {
                        ink.StartCap = ink.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                        ink.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                        e.Graphics.DrawLines(ink, new[]
                        {
                            new PointF(box.Left + box.Width * .23f, box.Top + box.Height * .51f),
                            new PointF(box.Left + box.Width * .42f, box.Top + box.Height * .70f),
                            new PointF(box.Left + box.Width * .77f, box.Top + box.Height * .31f)
                        });
                    }
                }
                finally
                {
                    e.Graphics.Restore(state);
                }
            }
        }

        private void InstallThemeMenu()
        {
            lightMenuRenderer = AppMenuStrip.Renderer;
            lightThemeItem = new ToolStripMenuItem("Light", null, (sender, args) => SelectTheme(false));
            darkThemeItem = new ToolStripMenuItem("Dark", null, (sender, args) => SelectTheme(true));
            themeMenuItem = new ToolStripMenuItem("Theme");
            themeMenuItem.DropDownItems.AddRange(new ToolStripItem[] { lightThemeItem, darkThemeItem });
            OptionsMenuItem.DropDownItems.Add(themeMenuItem);
        }

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_COMPOSITED = 0x02000000;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowExStyle(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowExStyle(IntPtr window, int index, int style);

        private void SelectTheme(bool dark)
        {
            if (darkTheme == dark) return;
            // Paint the window containing Tags once, after all theme updates are ready.
            Form redrawOwner = MetadataFilterButton.FindForm() ?? this;
            IntPtr redrawHandle = redrawOwner.IsHandleCreated && IsWindowVisible(redrawOwner.Handle)
                ? redrawOwner.Handle : IntPtr.Zero;
            int originalStyle = 0;
            if (redrawHandle != IntPtr.Zero)
            {
                SendWindowMessage(redrawHandle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
                originalStyle = GetWindowExStyle(redrawHandle, GWL_EXSTYLE);
                SetWindowExStyle(redrawHandle, GWL_EXSTYLE, originalStyle | WS_EX_COMPOSITED);
            }
            try
            {
                darkTheme = dark;
                CloseFilterPopups();
                HideRichMetadataPopup();
                ApplyTheme();
                UpdateStatusFilterAppearance();
                if (selectedCharacter != null)
                {
                    var offset = FlowLayoutPanelDetails.AutoScrollPosition;
                    DisplayCharacterDetails(selectedCharacter);
                    FlowLayoutPanelDetails.AutoScrollPosition = new Point(-offset.X, -offset.Y);
                }
                UpdateGalleryCountLabel(GetCharactersToDisplay().Count);
            }
            finally
            {
                if (redrawHandle != IntPtr.Zero && redrawOwner.IsHandleCreated && redrawOwner.Handle == redrawHandle)
                {
                    SendWindowMessage(redrawHandle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                    try
                    {
                        RedrawWindow(redrawHandle, IntPtr.Zero, IntPtr.Zero,
                            RDW_INVALIDATE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
                    }
                    finally
                    {
                        // Use the window-wide buffer only for this paint, leaving normal scrolling unchanged.
                        SetWindowExStyle(redrawHandle, GWL_EXSTYLE, originalStyle);
                    }
                }
            }
            SaveGameSelection();
        }

        private AppMenuCheckRenderer CreateAppMenuCheckRenderer(params ToolStripMenuItem[] checkedMenus)
        {
            var lightRenderer = lightMenuRenderer as ToolStripProfessionalRenderer;
            ProfessionalColorTable menuColors = darkTheme ? new DarkMenuColors()
                : lightRenderer?.ColorTable ?? new ProfessionalColorTable();
            return new AppMenuCheckRenderer(menuColors, darkTheme, checkedMenus)
            {
                RoundedEdges = darkTheme || lightRenderer?.RoundedEdges != false
            };
        }

        private const int WmSysCommand = 0x0112;
        private const int ScSize = 0xF000, ScMove = 0xF010, ScMinimize = 0xF020, ScMaximize = 0xF030;
        private const int ScClose = 0xF060, ScMouseMenu = 0xF090, ScKeyMenu = 0xF100, ScRestore = 0xF120;

        [DllImport("user32.dll")]
        private static extern IntPtr GetSystemMenu(IntPtr window, bool revert);

        [DllImport("user32.dll", EntryPoint = "GetMenuStringW", CharSet = CharSet.Unicode)]
        private static extern int GetWindowMenuText(IntPtr menu, uint command, StringBuilder text, int capacity, uint flags);

        protected override void WndProc(ref Message message)
        {
            const int rightButtonDownOnFrame = 0x00A4, rightButtonUpOnFrame = 0x00A5;
            const int caption = 2, systemMenu = 3, space = 0x20;
            bool rightClickOnTitle = (message.Msg == rightButtonDownOnFrame || message.Msg == rightButtonUpOnFrame) &&
                (message.WParam == (IntPtr)caption || message.WParam == (IntPtr)systemMenu);
            if ((rightClickOnTitle || message.Msg == WmSysCommand) && ControlBox &&
                lightMenuRenderer != null && !SystemInformation.HighContrast)
            {
                // The default press starts Windows' own mouse tracking for the system menu.
                if (rightClickOnTitle && message.Msg == rightButtonDownOnFrame)
                {
                    message.Result = IntPtr.Zero;
                    return;
                }
                int command = (int)(message.WParam.ToInt64() & 0xFFF0);
                bool keyboard = message.Msg == WmSysCommand && command == ScKeyMenu && message.LParam == (IntPtr)space;
                bool mouse = rightClickOnTitle || (message.Msg == WmSysCommand && command == ScMouseMenu);
                if ((keyboard || mouse) && ShowTitleBarMenu(keyboard ? PointToScreen(Point.Empty) : Cursor.Position))
                {
                    message.Result = IntPtr.Zero;
                    return;
                }
            }
            base.WndProc(ref message);
        }

        private bool ShowTitleBarMenu(Point location)
        {
            IntPtr systemMenu = GetSystemMenu(Handle, false);
            if (systemMenu == IntPtr.Zero) return false;
            if (titleBarMenu == null)
            {
                titleBarMenu = new ContextMenuStrip { ShowImageMargin = false };
                Disposed += (sender, args) => titleBarMenu.Dispose();
                var text = new StringBuilder(128);
                foreach (int command in new[] { ScRestore, ScMove, ScSize, ScMinimize, ScMaximize, ScClose })
                {
                    text.Clear();
                    if (GetWindowMenuText(systemMenu, (uint)command, text, text.Capacity, 0) <= 0) continue;
                    if (command == ScClose) titleBarMenu.Items.Add(new ToolStripSeparator());
                    string[] label = text.ToString().Split(new[] { '\t' }, 2);
                    var item = new ToolStripMenuItem(label[0]) { Tag = command };
                    if (label.Length > 1) item.ShortcutKeyDisplayString = label[1];
                    item.Click += (sender, args) => BeginInvoke(new Action(() =>
                    {
                        if (!IsDisposed && IsHandleCreated)
                            SendWindowMessage(Handle, WmSysCommand, (IntPtr)command, IntPtr.Zero);
                    }));
                    titleBarMenu.Items.Add(item);
                }
            }
            if (titleBarMenu.Items.Count == 0) return false;

            titleBarMenu.Renderer = CreateAppMenuCheckRenderer();
            foreach (ToolStripMenuItem item in titleBarMenu.Items.OfType<ToolStripMenuItem>())
            {
                switch ((int)item.Tag)
                {
                    case ScRestore: item.Enabled = WindowState != FormWindowState.Normal; break;
                    case ScMove: item.Enabled = WindowState == FormWindowState.Normal; break;
                    case ScSize: item.Enabled = WindowState == FormWindowState.Normal &&
                        (FormBorderStyle == FormBorderStyle.Sizable || FormBorderStyle == FormBorderStyle.SizableToolWindow); break;
                    case ScMinimize: item.Enabled = MinimizeBox && WindowState != FormWindowState.Minimized; break;
                    case ScMaximize: item.Enabled = MaximizeBox && WindowState != FormWindowState.Maximized; break;
                }
                item.ForeColor = !darkTheme ? SystemColors.MenuText
                    : item.Enabled ? Color.FromArgb(229, 235, 243) : Color.FromArgb(140, 153, 170);
            }
            titleBarMenu.Show(this, PointToClient(location));
            return true;
        }

        private void ApplyTheme()
        {
            lightThemeItem.Checked = !darkTheme;
            darkThemeItem.Checked = darkTheme;
            AppMenuStrip.Renderer = CreateAppMenuCheckRenderer(
                GameMenuItem, themeMenuItem, sortingMenuItem, markerLayoutMenu,
                progressOverlayMenu, progressOverlayCombinationMenu, languageMenuItem);
            HideMenuToolTip();
            uiToolTip.SetDarkPalette(darkTheme);
            quickFilterHint.SetDarkPalette(darkTheme);
            menuToolTip.SetDarkPalette(darkTheme);
            AppMenuStrip.ShowItemToolTips = !darkTheme;
            ApplyMenuInk(AppMenuStrip.Items);
            ThemeControlTree(this);
            if (affiliationDropDown != null)
            {
                affiliationDropDown.Renderer = new FilterPopupRenderer(darkTheme);
                ThemeControlTree(affiliationDropDown);
                if (affiliationDropDown.Items[0] is ToolStripControlHost host) ThemeControlTree(host.Control);
                UpdateAffiliationPopupText();
            }
            TextBoxSearch.SetHint(T("Search..."), darkTheme);
            Invalidate(true);
        }

        private void ApplyReportDialogTheme(Form dialog, Button closeButton)
        {
            if (!darkTheme) return;
            closeButton.FlatStyle = FlatStyle.Flat;
            ThemeControlTree(dialog);
            dialog.HandleCreated += (sender, args) =>
            {
                const int captionColorAttribute = 35, textColorAttribute = 36;
                int captionColor = ColorTranslator.ToWin32(dialog.BackColor);
                int textColor = ColorTranslator.ToWin32(dialog.ForeColor);
                if (DwmSetWindowAttribute(dialog.Handle, captionColorAttribute, ref captionColor, sizeof(int)) == 0)
                    DwmSetWindowAttribute(dialog.Handle, textColorAttribute, ref textColor, sizeof(int));
                else
                {
                    const int immersiveDarkModeAttribute = 20;
                    int enabled = 1;
                    DwmSetWindowAttribute(dialog.Handle, immersiveDarkModeAttribute, ref enabled, sizeof(int));
                }
            };
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        private void ApplyMenuInk(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                item.ForeColor = darkTheme ? Color.WhiteSmoke : Color.Empty;
                item.MouseHover -= ShowMenuToolTip;
                item.MouseLeave -= HideMenuToolTip;
                if (darkTheme && !string.IsNullOrEmpty(item.ToolTipText))
                {
                    item.MouseHover += ShowMenuToolTip;
                    item.MouseLeave += HideMenuToolTip;
                }
                if (!(item is ToolStripDropDownItem branch) || !branch.HasDropDownItems) continue;
                branch.DropDown.ShowItemToolTips = !darkTheme;
                branch.DropDownClosed -= HideMenuToolTip;
                branch.DropDownClosed += HideMenuToolTip;
                ApplyMenuInk(branch.DropDownItems);
            }
        }

        private void ShowMenuToolTip(object sender, EventArgs e)
        {
            if (!(sender is ToolStripItem item) || item.Owner?.Visible != true ||
                (item is ToolStripDropDownItem branch && branch.HasDropDownItems && branch.DropDown.Visible)) return;
            HideMenuToolTip();
            menuToolTipOwner = item.Owner;
            Point location = menuToolTipOwner.PointToClient(Cursor.Position + new Size(0, 18));
            menuToolTip.Show(item.ToolTipText, menuToolTipOwner, location, uiToolTip.AutoPopDelay);
        }

        private void HideMenuToolTip(object sender = null, EventArgs e = null)
        {
            if (menuToolTipOwner == null) return;
            menuToolTip.Hide(menuToolTipOwner);
            menuToolTipOwner = null;
        }

        private Color ThemeSurface(Color color) => darkTheme ? ThemePalette.Surface(color) : color;
        private Color ThemeInk(Color color) => darkTheme ? ThemePalette.Ink(color) : color;

        private void ThemeControlTree(Control control)
        {
            foreach (Control child in control.Controls) ThemeControlTree(child);
            if (control is ProgressScrollBar bar)
            {
                bar.SetLightPalette(!darkTheme);
                return;
            }
            // The favorite button uses its own palette for the active and inactive states.
            if (ReferenceEquals(control, ButtonFavorite)) return;
            if (control is StatusBadgeLabel statusBadge)
            {
                statusBadge.ApplyPalette(darkTheme);
                return;
            }
            if (control is Gallery.GalleryCharacterNameLabel galleryName) galleryName.Dark = darkTheme;
            if (control is CollapsedGalleryGroupButton collapsedGroup) collapsedGroup.Dark = darkTheme;
            if (control is Gallery.RoundedThumbnailPictureBox portrait && portrait.Dark != darkTheme)
            {
                portrait.Dark = darkTheme;
                if (galleryMarkerLayout != Gallery.MarkerLayout.Overlay && galleryMarkerLayout != Gallery.MarkerLayout.None &&
                    galleryMarkers.Values.Any(marker => marker.LoadedImage == null && marker.LoadedDarkImage != null))
                    uiToolTip?.SetToolTip(portrait, GetGalleryMarkerTooltip());
            }
            if (!darkTheme)
            {
                if (!themeColors.TryGetValue(control, out ThemeColors original)) return;
                if (control.BackColor == original.AppliedBack) control.BackColor = original.InheritsBack ? Color.Empty : original.Back;
                if (control.ForeColor == original.AppliedFore) control.ForeColor = original.InheritsFore ? Color.Empty : original.Fore;
                if (control is ButtonBase button)
                {
                    button.UseVisualStyleBackColor = original.VisualButton;
                    button.FlatAppearance.BorderColor = original.Border;
                    button.FlatAppearance.MouseOverBackColor = original.Hover;
                    button.FlatAppearance.MouseDownBackColor = original.Pressed;
                    button.FlatAppearance.CheckedBackColor = original.Checked;
                }
                if (control is LinkLabel link)
                {
                    link.LinkColor = original.Link;
                    link.ActiveLinkColor = original.ActiveLink;
                    link.VisitedLinkColor = original.VisitedLink;
                }
                themeColors.Remove(control);
                return;
            }

            var colors = themeColors.GetValue(control, c => new ThemeColors
            {
                Back = c.BackColor, Fore = c.ForeColor,
                InheritsBack = !TypeDescriptor.GetProperties(c)[nameof(Control.BackColor)].ShouldSerializeValue(c),
                InheritsFore = !TypeDescriptor.GetProperties(c)[nameof(Control.ForeColor)].ShouldSerializeValue(c),
                VisualButton = c is ButtonBase button && button.UseVisualStyleBackColor
            });
            if (colors.AppliedBack.IsEmpty && control is LinkLabel originalLink)
            {
                colors.Link = originalLink.LinkColor;
                colors.ActiveLink = originalLink.ActiveLinkColor;
                colors.VisitedLink = originalLink.VisitedLinkColor;
            }
            if (control is LinkLabel themedLink)
            {
                themedLink.LinkColor = ThemeInk(colors.Link);
                themedLink.ActiveLinkColor = ThemeInk(colors.ActiveLink);
                themedLink.VisitedLinkColor = ThemeInk(colors.VisitedLink);
            }
            if (colors.AppliedBack != control.BackColor) colors.Back = control.BackColor;
            if (colors.AppliedFore != control.ForeColor) colors.Fore = control.ForeColor;
            bool sectionSurface = control is DetailsSectionSurface || ReferenceEquals(control, PanelCompletionActions);
            if (colors.InheritsBack && !sectionSurface)
                for (Control parent = control.Parent; parent != null && !sectionSurface; parent = parent.Parent)
                    sectionSurface = parent is DetailsSectionSurface;
            colors.AppliedBack = sectionSurface && colors.Back.A != 0
                ? themeColors.TryGetValue(FlowLayoutPanelDetails, out ThemeColors details)
                    ? details.AppliedBack
                    : ThemeSurface(FlowLayoutPanelDetails.BackColor)
                : ThemeSurface(colors.Back);
            colors.AppliedFore = ThemeInk(colors.Fore);
            if (control is ButtonBase themedButton)
            {
                var appearance = themedButton.FlatAppearance;
                var border = DarkControlBorder;
                var hover = themedButton is DetailsSectionHeader ? colors.AppliedBack : Color.FromArgb(54, 68, 87);
                var pressed = themedButton is DetailsSectionHeader ? colors.AppliedBack : Color.FromArgb(70, 88, 112);
                if (appearance.BorderColor != border) colors.Border = appearance.BorderColor;
                if (appearance.MouseOverBackColor != hover) colors.Hover = appearance.MouseOverBackColor;
                if (appearance.MouseDownBackColor != pressed) colors.Pressed = appearance.MouseDownBackColor;
                if (appearance.CheckedBackColor != pressed) colors.Checked = appearance.CheckedBackColor;
                themedButton.UseVisualStyleBackColor = false;
                appearance.BorderColor = border;
                appearance.MouseOverBackColor = hover;
                appearance.MouseDownBackColor = pressed;
                appearance.CheckedBackColor = pressed;
            }
            control.BackColor = colors.AppliedBack;
            control.ForeColor = colors.AppliedFore;
        }
    }
}
