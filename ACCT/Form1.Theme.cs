using System;
using System.Drawing;
using System.ComponentModel;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal static class ThemePalette
    {
        public static readonly Color DarkSectionHeader = Color.FromArgb(49, 62, 79);
        public static Color SectionInset(bool dark) => dark ? Color.FromArgb(36, 44, 55) : Color.White;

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
        private const int WrappedTextWidth = 340;
        private readonly Dictionary<Control, string> wrappedCaptions = new Dictionary<Control, string>();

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

        public void SetWrappedToolTip(Control control, string caption)
        {
            if (string.IsNullOrEmpty(caption))
            {
                if (wrappedCaptions.Remove(control)) SetToolTip(control, null);
                return;
            }
            if (wrappedCaptions.TryGetValue(control, out string previous) && previous == caption) return;
            wrappedCaptions[control] = caption;
            SetToolTip(control, WrapCaption(caption));
        }

        private static string WrapCaption(string caption)
        {
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            var result = new StringBuilder();
            using (var font = SystemFonts.StatusFont)
            foreach (string paragraph in caption.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                if (TextRenderer.MeasureText(paragraph, font, Size.Empty, flags).Width <= WrappedTextWidth)
                {
                    result.AppendLine(paragraph);
                    continue;
                }

                int[] characters = StringInfo.ParseCombiningCharacters(paragraph);
                for (int first = 0; first < characters.Length;)
                {
                    int low = first + 1;
                    int high = characters.Length;
                    while (low < high)
                    {
                        int middle = (low + high + 1) / 2;
                        int end = middle == characters.Length ? paragraph.Length : characters[middle];
                        string candidate = paragraph.Substring(characters[first], end - characters[first]);
                        if (TextRenderer.MeasureText(candidate, font, Size.Empty, flags).Width <= WrappedTextWidth)
                            low = middle;
                        else
                            high = middle - 1;
                    }

                    // Prefer a space. Fall back to a character boundary for long words and unspaced languages.
                    int next = low;
                    if (low < characters.Length && !char.IsWhiteSpace(paragraph[characters[low]]))
                        for (int index = low - 1; index > first; index--)
                            if (char.IsWhiteSpace(paragraph[characters[index]]))
                            {
                                next = index;
                                break;
                            }
                    int endOfLine = next == characters.Length ? paragraph.Length : characters[next];
                    result.AppendLine(paragraph.Substring(characters[first], endOfLine - characters[first]).TrimEnd());
                    first = next;
                    while (first < characters.Length && char.IsWhiteSpace(paragraph[characters[first]])) first++;
                }
            }
            result.Length -= Environment.NewLine.Length;
            return result.ToString();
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
        internal sealed class ThemeSearchBox : TextBox
        {
            private string hint;
            private bool dark;
            internal bool BufferEmptyHint { get; private set; }

            internal void EnableBufferedHint()
            {
                BufferEmptyHint = true;
                DoubleBuffered = true;
            }

            public void SetHint(string text, bool darkMode)
            {
                hint = text;
                dark = darkMode;
                if (IsHandleCreated) UpdateNativeHint();
                Invalidate();
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                UpdateNativeHint();
            }

            private void UpdateNativeHint() =>
                SendMessage(Handle, EM_SETCUEBANNER, IntPtr.Zero, dark ? "" : hint ?? "");

            private bool DrawDarkHint => dark && !Focused && TextLength == 0;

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

            private void DrawHint(Graphics graphics) =>
                TextRenderer.DrawText(graphics, hint, Font, ClientRectangle,
                    Color.FromArgb(176, 190, 208), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix
                        | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (BufferEmptyHint && DrawDarkHint) DrawHint(e.Graphics);
            }

            protected override void WndProc(ref Message message)
            {
                const int WM_PAINT = 0x000F;
                // Buffer only the idle placeholder. Keep native editing, selection and caret painting.
                if (message.Msg == WM_PAINT && BufferEmptyHint && DrawDarkHint)
                {
                    SetStyle(ControlStyles.UserPaint, true);
                    try { base.WndProc(ref message); }
                    finally { SetStyle(ControlStyles.UserPaint, false); }
                    return;
                }
                base.WndProc(ref message);
                if (message.Msg != WM_PAINT || !IsHandleCreated || !DrawDarkHint) return;
                using (var graphics = Graphics.FromHwnd(Handle))
                    DrawHint(graphics);
            }
        }

        internal static readonly Color DarkControlBorder = Color.FromArgb(74, 84, 98);

        private bool darkTheme;
        private readonly ThemeToolTip menuToolTip = new ThemeToolTip { ShowAlways = true };
        private ToolStrip menuToolTipOwner;
        private ToolStripMenuItem themeMenuItem;
        private ToolStripMenuItem lightThemeItem;
        private ToolStripMenuItem darkThemeItem;
        private ToolStripRenderer lightMenuRenderer;
        private TitleBarSystemMenu titleBarMenu;
        private readonly ConditionalWeakTable<Control, ThemeColors> themeColors =
            new ConditionalWeakTable<Control, ThemeColors>();

        private sealed class ThemeColors
        {
            public Color Back, Fore, AppliedBack, AppliedFore;
            public bool VisualButton, InheritsBack, InheritsFore;
            public Color Border, Hover, Pressed, Checked;
            public Color Link, ActiveLink, VisitedLink;
        }

        internal sealed class DarkMenuColors : ProfessionalColorTable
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
            private static readonly Color LightPopupSurface = Color.FromArgb(232, 238, 244);
            private static readonly Color LightPopupImageMargin = Color.FromArgb(248, 250, 252);
            private static readonly Color LightOpenMenuOutline = Color.FromArgb(142, 170, 197);
            private static readonly Color DarkOpenMenuOutline = Color.FromArgb(111, 131, 154);
            private static readonly Color HoverSurface = Color.FromArgb(56, 61, 69);
            private readonly ToolStripMenuItem[] checkedMenus;
            private readonly bool dark;
            private Color OpenMenuOutline => dark ? DarkOpenMenuOutline : LightOpenMenuOutline;
            public bool UsePopupTextPalette { get; set; }
            public bool UseFlatPopupStyle { get; set; }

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

            private static bool IsMenuBarPopup(ToolStrip strip)
            {
                if (!(strip is ToolStripDropDown)) return false;
                while (strip is ToolStripDropDown menu)
                    strip = menu.OwnerItem?.Owner;
                return strip is MenuStrip;
            }

            private bool UsesFlatPopupStyle(ToolStrip strip) =>
                strip is ToolStripDropDown && (UseFlatPopupStyle || IsMenuBarPopup(strip));

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (e.Item.Owner is MenuStrip && e.Item.Enabled && (e.Item.Selected || e.Item.Pressed))
                {
                    var bounds = new Rectangle(Point.Empty, e.Item.Size);
                    if (bounds.IsEmpty) return;
                    using (var fill = new SolidBrush(ColorTable.MenuItemSelected))
                        e.Graphics.FillRectangle(fill, bounds);
                    if (e.Item.Pressed)
                        ControlPaint.DrawBorder(e.Graphics, bounds, OpenMenuOutline, ButtonBorderStyle.Solid);
                    return;
                }
                if (UsesFlatPopupStyle(e.Item.Owner) && (e.Item.Selected || e.Item.Pressed))
                {
                    if (e.Item.Enabled)
                        using (var fill = new SolidBrush(dark ? HoverSurface : ColorTable.MenuItemSelected))
                            e.Graphics.FillRectangle(fill, new Rectangle(Point.Empty, e.Item.Size));
                    return;
                }
                if (!dark || !UsesCompactCheckStyle(e.Item) || !e.Item.Selected)
                {
                    base.OnRenderMenuItemBackground(e);
                    return;
                }

                using (var hover = new SolidBrush(HoverSurface))
                    e.Graphics.FillRectangle(hover, 1, 0, e.Item.Width - 2, e.Item.Height);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                if (IsMenuBarPopup(e.ToolStrip))
                    ControlPaint.DrawBorder(e.Graphics, e.ToolStrip.ClientRectangle, OpenMenuOutline, ButtonBorderStyle.Solid);
                else
                    base.OnRenderToolStripBorder(e);
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                if (!dark && UsesFlatPopupStyle(e.ToolStrip))
                {
                    using (var fill = new SolidBrush(LightPopupSurface))
                        e.Graphics.FillRectangle(fill, e.AffectedBounds);
                    return;
                }
                base.OnRenderToolStripBackground(e);
            }

            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
            {
                if (!dark && UsesFlatPopupStyle(e.ToolStrip))
                {
                    using (var fill = new SolidBrush(LightPopupImageMargin))
                        e.Graphics.FillRectangle(fill, e.AffectedBounds);
                    return;
                }
                base.OnRenderImageMargin(e);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                if (dark && e.Item is ToolStripMenuItem item)
                    e.ArrowColor = item.Enabled ? Color.WhiteSmoke : Color.FromArgb(140, 153, 170);
                base.OnRenderArrow(e);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                if (UsePopupTextPalette)
                    e.TextColor = dark
                        ? (e.Item.Enabled ? Color.WhiteSmoke : Color.FromArgb(163, 177, 195))
                        : (e.Item.Enabled ? Color.FromArgb(48, 60, 66) : SystemColors.GrayText);
                base.OnRenderItemText(e);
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
            titleBarMenu = new TitleBarSystemMenu(this, () => CreateAppMenuCheckRenderer(), () => darkTheme);
            lightThemeItem = new ToolStripMenuItem(T("Light"), null, (sender, args) => SelectTheme(false));
            darkThemeItem = new ToolStripMenuItem(T("Dark"), null, (sender, args) => SelectTheme(true));
            themeMenuItem = new ToolStripMenuItem(T("Theme"));
            themeMenuItem.DropDownItems.AddRange(new ToolStripItem[] { lightThemeItem, darkThemeItem });
            OptionsMenuItem.DropDownItems.Add(themeMenuItem);
        }

        private void UpdateThemeMenuText()
        {
            themeMenuItem.Text = T("Theme");
            lightThemeItem.Text = T("Light");
            darkThemeItem.Text = T("Dark");
        }

        private const int WS_EX_COMPOSITED = 0x02000000;

        private void SelectTheme(bool dark)
        {
            if (darkTheme == dark) return;
            void UpdateTheme()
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

            PaintThemeTransition(UpdateTheme);
            SaveGameSelection();
        }

        protected override bool UseCompactFrame => true;
        protected override bool BufferWindowFrame => !isAnchorModeActive;
        protected override IDisposable CaptureZoomFrame() =>
            GalleryTransitionFrame.ShowOver(this, independent: true);

        protected override void FinishRestoreFrame()
        {
            try
            {
                if (IsHandleCreated && IsWindowVisible(Handle))
                {
                    // Finish the deferred metadata layout before exposing the restored card.
                    if (!isAnchorModeActive && profileFieldsResizeTimer.Enabled)
                    {
                        profileFieldsResizeTimer.Stop();
                        ReflowProfileFields();
                    }
                    RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero,
                        RDW_INVALIDATE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
                }
            }
            finally { ReleaseRestoreFrame(); }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();

        private void PaintThemeTransition(Action update)
        {
            // Embedded progress is painted by its host. Only capture each top-level window once.
            var windows = new Form[] { isAnchorModeActive ? anchorLeftWindow : this,
                anchorRightWindow, anchorProgressDockWindow, gameProgressForm }
                .Where(w => w != null && w.TopLevel && w.Visible && w.IsHandleCreated &&
                    !IsIconic(w.Handle)).ToArray();
            var frames = new List<GalleryTransitionFrame>();
            var held = new List<IntPtr>();
            var pending = new List<IntPtr>();
            bool synchronizePresentation = !isAnchorModeActive;
            try
            {
                foreach (var window in windows)
                {
                    var frame = GalleryTransitionFrame.ShowOver(window, independent: true,
                        preserveThemeBottomEdge: !isAnchorModeActive);
                    if (frame == null) continue;
                    frames.Add(frame);
                    // Keep a floating progress window behind anything that covered it.
                    SetWindowPos(frame.Handle, window.Handle, 0, 0, 0, 0,
                        SwpNoMove | SwpNoSize | SwpNoActivate);
                    if (synchronizePresentation) pending.Add(window.Handle);
                    else if (SetFrameCloaked(window.Handle, true)) held.Add(window.Handle);
                }
                if (pending.Count != 0)
                {
                    // Present the snapshots before hiding their windows so the
                    // compositor always has a surface covering each client area.
                    DwmFlush();
                    foreach (var handle in pending)
                        if (SetFrameCloaked(handle, true)) held.Add(handle);
                }
                update();
                ApplyMainCaptionTheme();
                FinishAnchorProfileLayout();
                if (gameProgressForm?.Visible == true && !IsIconic(gameProgressForm.Handle))
                    gameProgressForm.PrepareAnchorRepaint();
                foreach (var window in windows)
                    if (window.IsHandleCreated && window.Visible) PaintAnchorTransition(window);
            }
            finally
            {
                foreach (var handle in held) SetFrameCloaked(handle, false);
                // Let the repainted windows become visible before removing
                // the snapshots that cover the transition.
                if (synchronizePresentation && held.Count != 0) DwmFlush();
                foreach (var frame in frames) frame.Dispose();
            }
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

        private static AppMenuCheckRenderer CreateFlatPopupCheckRenderer(bool dark)
        {
            ProfessionalColorTable colors = dark ? (ProfessionalColorTable)new DarkMenuColors() : new DarkerMenuColorTable();
            return new AppMenuCheckRenderer(colors, dark) { RoundedEdges = true, UseFlatPopupStyle = true };
        }

        internal static ContextMenuStrip CreateProgressPopupMenu(bool dark)
        {
            var renderer = CreateFlatPopupCheckRenderer(dark);
            renderer.UsePopupTextPalette = true;
            return new ContextMenuStrip
            {
                BackColor = renderer.ColorTable.ToolStripDropDownBackground,
                ForeColor = dark ? Color.WhiteSmoke : Color.FromArgb(48, 60, 66),
                Renderer = renderer
            };
        }

        protected override void WndProc(ref Message message)
        {
            if (titleBarMenu?.TryHandle(ref message) != true) base.WndProc(ref message);
        }

        internal sealed class TitleBarSystemMenu
        {
            private const int WmSysCommand = 0x0112;
            private const int ScSize = 0xF000, ScMove = 0xF010, ScMinimize = 0xF020, ScMaximize = 0xF030;
            private const int ScClose = 0xF060, ScMouseMenu = 0xF090, ScKeyMenu = 0xF100, ScRestore = 0xF120;
            private readonly Form owner;
            private readonly Func<ToolStripRenderer> createRenderer;
            private readonly Func<bool> useDarkPalette;
            private ContextMenuStrip menu;

            public TitleBarSystemMenu(Form owner, Func<ToolStripRenderer> createRenderer, Func<bool> useDarkPalette)
            {
                this.owner = owner;
                this.createRenderer = createRenderer;
                this.useDarkPalette = useDarkPalette;
                owner.Disposed += (sender, args) => menu?.Dispose();
            }

            [DllImport("user32.dll")]
            private static extern IntPtr GetSystemMenu(IntPtr window, bool revert);

            [DllImport("user32.dll", EntryPoint = "GetMenuStringW", CharSet = CharSet.Unicode)]
            private static extern int GetWindowMenuText(IntPtr menu, uint command, StringBuilder text, int capacity, uint flags);

            public bool TryHandle(ref Message message)
            {
                const int rightButtonDownOnFrame = 0x00A4, rightButtonUpOnFrame = 0x00A5;
                const int caption = 2, systemMenu = 3, space = 0x20;
                bool rightClickOnTitle = (message.Msg == rightButtonDownOnFrame || message.Msg == rightButtonUpOnFrame) &&
                    (message.WParam == (IntPtr)caption || message.WParam == (IntPtr)systemMenu);
                if ((!rightClickOnTitle && message.Msg != WmSysCommand) || !owner.ControlBox || SystemInformation.HighContrast)
                    return false;

                // The default press starts Windows' own mouse tracking for the system menu.
                int command = (int)(message.WParam.ToInt64() & 0xFFF0);
                bool keyboard = message.Msg == WmSysCommand && command == ScKeyMenu && message.LParam == (IntPtr)space;
                bool mouse = rightClickOnTitle || (message.Msg == WmSysCommand && command == ScMouseMenu);
                if ((!keyboard && !mouse) || (message.Msg != rightButtonDownOnFrame &&
                    !Show(keyboard ? owner.PointToScreen(Point.Empty) : Cursor.Position)))
                    return false;
                message.Result = IntPtr.Zero;
                return true;
            }

            private bool Show(Point location)
            {
                IntPtr systemMenu = GetSystemMenu(owner.Handle, false);
                if (systemMenu == IntPtr.Zero) return false;
                if (menu == null) CreateMenu(systemMenu);
                if (menu.Items.Count == 0) return false;

                menu.Renderer = createRenderer();
                bool dark = useDarkPalette();
                foreach (ToolStripMenuItem item in menu.Items.OfType<ToolStripMenuItem>())
                {
                    switch ((int)item.Tag)
                    {
                        case ScRestore: item.Enabled = owner.WindowState != FormWindowState.Normal; break;
                        case ScMove: item.Enabled = owner.WindowState == FormWindowState.Normal; break;
                        case ScSize: item.Enabled = owner.WindowState == FormWindowState.Normal &&
                            (owner.FormBorderStyle == FormBorderStyle.Sizable || owner.FormBorderStyle == FormBorderStyle.SizableToolWindow); break;
                        case ScMinimize: item.Enabled = owner.MinimizeBox && owner.WindowState != FormWindowState.Minimized; break;
                        case ScMaximize: item.Enabled = owner.MaximizeBox && owner.WindowState != FormWindowState.Maximized; break;
                    }
                    item.ForeColor = !dark ? SystemColors.MenuText
                        : item.Enabled ? Color.FromArgb(229, 235, 243) : Color.FromArgb(140, 153, 170);
                }
                menu.Show(owner, owner.PointToClient(location));
                return true;
            }

            private void CreateMenu(IntPtr systemMenu)
            {
                menu = new ContextMenuStrip { ShowImageMargin = false };
                var text = new StringBuilder(128);
                foreach (int command in new[] { ScRestore, ScMove, ScSize, ScMinimize, ScMaximize, ScClose })
                {
                    text.Clear();
                    if (GetWindowMenuText(systemMenu, (uint)command, text, text.Capacity, 0) <= 0) continue;
                    if (command == ScClose) menu.Items.Add(new ToolStripSeparator());
                    string[] label = text.ToString().Split(new[] { '\t' }, 2);
                    var item = new ToolStripMenuItem(label[0]) { Tag = command };
                    if (label.Length > 1) item.ShortcutKeyDisplayString = label[1];
                    item.Click += (sender, args) => owner.BeginInvoke(new Action(() =>
                    {
                        if (!owner.IsDisposed && owner.IsHandleCreated)
                            SendWindowMessage(owner.Handle, WmSysCommand, (IntPtr)command, IntPtr.Zero);
                    }));
                    menu.Items.Add(item);
                }
            }
        }

        private void ApplyTheme()
        {
            lightThemeItem.Checked = !darkTheme;
            darkThemeItem.Checked = darkTheme;
            AppMenuStrip.Renderer = CreateAppMenuCheckRenderer(
                GameMenuItem, OptionsMenuItem, themeMenuItem, sortingMenuItem, markerLayoutMenu,
                automaticBottomMenu, progressOverlayMenu, progressOverlayCombinationMenu, languageMenuItem);
            HideMenuToolTip();
            uiToolTip.SetDarkPalette(darkTheme);
            quickFilterHint.SetDarkPalette(darkTheme);
            menuToolTip.SetDarkPalette(darkTheme);
            gameProgressForm?.SetTheme(darkTheme);
            AppMenuStrip.ShowItemToolTips = !darkTheme;
            ApplyMenuInk(AppMenuStrip.Items);
            ThemeControlTree(this);
            if (anchorLeftWindow != null) ThemeControlTree(anchorLeftWindow);
            if (anchorRightWindow != null) ThemeControlTree(anchorRightWindow);
            // Favorite has a state-specific palette and is skipped by ThemeControlTree.
            if (selectedCharacter != null) UpdateFavoriteButtonState(selectedCharacter);
            if (anchorProgressSplitter != null) anchorProgressSplitter.BackColor = AppMenuStrip.BackColor;
            if (anchorProgressHost != null && gameProgressForm != null) anchorProgressHost.BackColor = gameProgressForm.BackColor;
            if (anchorProgressDockWindow != null && gameProgressForm != null)
            {
                anchorProgressDockWindow.BackColor = gameProgressForm.BackColor;
                anchorProgressDockWindow.Invalidate(true);
            }
            UpdateAnchorGalleryColumnColors();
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

        private void ApplyMainCaptionTheme() => SetCaptionTheme(darkTheme);

        private void ApplyReportDialogTheme(AcctWindow dialog, params Button[] actionButtons)
        {
            if (darkTheme)
            {
                foreach (Button button in actionButtons)
                    button.FlatStyle = FlatStyle.Flat;
                ThemeControlTree(dialog);
            }
            dialog.SetCaptionLabels(T);
            dialog.SetCaptionTheme(darkTheme);
        }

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
            List<EmphasizedText> captions = null;
            ApplyTree(control);

            if (captions != null)
                foreach (EmphasizedText caption in captions)
                    for (Control surface = caption.Parent; surface != null; surface = surface.Parent)
                    {
                        if (surface.BackColor.A == 0) continue;
                        caption.BackColor = surface.BackColor;
                        caption.ForeColor = surface.ForeColor;
                        break;
                    }

            void ApplyTree(Control current)
            {
                // These hosts handle their own theme even when docked in the main window.
                if (ReferenceEquals(current, gameProgressForm) ||
                    ReferenceEquals(current, anchorGalleryColumnHost?.Control)) return;

                // A rich-text caption is opaque. Match its painted surface after the
                // parent has been themed, skipping transparent checkbox backgrounds.
                if (current is EmphasizedText caption)
                {
                    if (captions == null) captions = new List<EmphasizedText>();
                    captions.Add(caption);
                    return;
                }

                foreach (Control child in current.Controls) ApplyTree(child);
                ApplyControlTheme(current);
            }
        }

        private void ApplyControlTheme(Control control)
        {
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
            if (control is RoundedAvatarPictureBox avatar) avatar.Dark = darkTheme;
            if (control is CollapsedGalleryGroupButton collapsedGroup) collapsedGroup.Dark = darkTheme;
            if (control is Gallery.RoundedThumbnailPictureBox portrait && portrait.Dark != darkTheme)
                portrait.Dark = darkTheme;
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
            bool statisticsSurface = control is StatisticsSectionBody;
            if (!sectionSurface && !statisticsSurface && (colors.InheritsBack || colors.Back == ThemePalette.SectionInset(false)))
                for (Control parent = control.Parent; parent != null; parent = parent.Parent)
                {
                    if (parent is StatisticsSectionBody)
                    {
                        statisticsSurface = true;
                        break;
                    }
                    if (parent is DetailsSectionSurface)
                    {
                        sectionSurface = colors.InheritsBack;
                        break;
                    }
                }
            bool profileAction = PanelCompletionActions != null && control is ButtonBase &&
                ReferenceEquals(control.Parent, PanelCompletionActions);
            if (control is DetailsSectionHeader || profileAction)
                colors.AppliedBack = ThemePalette.DarkSectionHeader;
            else if (statisticsSurface && colors.Back.A != 0)
                colors.AppliedBack = ThemePalette.SectionInset(true);
            else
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
