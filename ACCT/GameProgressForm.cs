using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal sealed partial class GameProgressForm : AcctWindow
    {
        internal const int MinimumProgressHeight = 300;
        internal const int MinimumProgressWidth = Form1.MinimumDetailsPanelWidth;
        private readonly ProfileFonts interfaceFonts;
        private bool resizingInteractively;
        private Form1.TitleBarSystemMenu titleBarMenu;

        protected override bool UseCompactFrame => true;
        protected override bool BufferWindowFrame => TopLevel && !anchorEmbedded;
        protected override IDisposable CaptureZoomFrame() =>
            Form1.GalleryTransitionFrame.ShowOver(this, independent: true);

        protected override void FinishRestoreFrame()
        {
            try
            {
                if (!IsHandleCreated || !Visible || !BufferWindowFrame) return;
                PrepareAnchorRepaint();
                Refresh();
            }
            finally { ReleaseRestoreFrame(); }
        }

        internal void InstallTitleBarMenu(Func<ToolStripRenderer> createRenderer)
        {
            titleBarMenu = new Form1.TitleBarSystemMenu(this, createRenderer, () => palette.Dark);
        }

        protected override void WndProc(ref Message message)
        {
            if (titleBarMenu?.TryHandle(ref message) != true) base.WndProc(ref message);
        }

        private sealed class ProgressPalette
        {
            public ProgressPalette(bool dark) { Dark = dark; }
            public bool Dark { get; }
            public Color Background => Dark ? ThemePalette.Surface(SystemColors.Control) : SystemColors.Control;
            public Color Surface => ThemePalette.SectionInset(Dark);
            public Color Text => Dark ? Color.WhiteSmoke : Color.FromArgb(48, 60, 66);
            public Color Muted => Dark ? Color.FromArgb(177, 190, 207) : Color.FromArgb(94, 104, 113);
            public Color Header => Dark ? ThemePalette.DarkSectionHeader : Color.FromArgb(245, 248, 251);
            public Color HeaderBorder => Dark ? Header : Color.FromArgb(213, 222, 226);
            public Color Border => Dark ? Form1.DarkControlBorder : Color.FromArgb(205, 213, 223);
            public Color Button => Dark ? ThemePalette.Surface(Color.FromArgb(246, 248, 251)) : Color.FromArgb(246, 248, 251);
            public Color ButtonHover => Dark ? Color.FromArgb(54, 68, 87) : Color.FromArgb(232, 238, 246);
            public Color ButtonChecked => Dark ? Color.FromArgb(70, 88, 112) : Color.FromArgb(181, 215, 243);
            public Color Input => Dark ? Color.FromArgb(29, 36, 46) : Color.White;
            public Color Divider => Dark ? Color.FromArgb(59, 70, 84) : Color.FromArgb(219, 225, 230);
            public Color Badge => Dark ? Color.FromArgb(42, 51, 63) : Color.FromArgb(232, 238, 246);
            public Color Warning => Dark ? Color.FromArgb(255, 190, 103) : Color.FromArgb(126, 67, 14);
            public Color Link => Dark ? Color.LightSkyBlue : Color.FromArgb(34, 86, 146);
            public Color Track => Dark ? Color.FromArgb(52, 62, 74) : Color.FromArgb(221, 229, 239);
            public Color TrackTick => Dark ? Color.LightGray : Color.FromArgb(101, 114, 132);
        }

        private ProgressPalette palette;
        private event Action PaletteChanged;

        private void ApplyPalette(Action update)
        {
            update();
            PaletteChanged += update;
        }

        internal void SetTheme(bool dark)
        {
            if (palette.Dark == dark) return;
            palette = new ProgressPalette(dark);
            SuspendLayout();
            try { PaletteChanged?.Invoke(); }
            finally { ResumeLayout(true); }
            SetCaptionTheme(palette.Dark);
            Invalidate(true);
        }

        protected override void OnResizeBegin(EventArgs e)
        {
            SetInteractiveResize(true);
            base.OnResizeBegin(e);
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            SetInteractiveResize(false);
        }

        internal ProgressScrollBar ActivePageBar => Controls.OfType<FlatProgressTabs>().FirstOrDefault()
            ?.SelectedTab?.Controls.OfType<BufferedProgressPage>().FirstOrDefault()?.ScrollBar;

        internal void SetInteractiveResize(bool resizing)
        {
            if (resizingInteractively == resizing) return;
            resizingInteractively = resizing;
            if (resizing || IsDisposed) return;
            foreach (var tabs in Controls.OfType<FlatProgressTabs>())
                tabs.SelectedTab?.Controls.OfType<BufferedProgressPage>().FirstOrDefault()?.RefreshScrollAfterLayout();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            // Set the footer height before the form lays out its bottom-docked controls.
            resizeFooter?.Invoke();
            base.OnSizeChanged(e);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_COMPOSITED = 0x02000000;
                CreateParams parameters = base.CreateParams;
                // Include the window background and footer when a resize moves the tabs.
                parameters.ExStyle |= WS_EX_COMPOSITED;
                return parameters;
            }
        }

        private sealed class FlatProgressTabs : Panel
        {
            private const int CompactVisibleTabs = 4;
            private readonly Panel header = new Panel { Dock = DockStyle.Top, TabIndex = 0 };
            private readonly Panel viewport = new Panel { AccessibleRole = AccessibleRole.PageTabList, TabIndex = 1 };
            private readonly Panel strip = new Panel();
            private readonly Panel content = new Panel { Dock = DockStyle.Fill, TabIndex = 1 };
            private readonly Button previous;
            private readonly Button next;
            private readonly List<(Panel Page, Form1.SingleClickButton Button)> tabs = new List<(Panel, Form1.SingleClickButton)>();
            private readonly ThemeToolTip tabTips = new ThemeToolTip();
            private ProgressPalette colors;
            private Font compactTabFont;
            private int arrowGutter;
            private int offset;
            private int maxOffset;
            private int selectedIndex = -1;
            private int layoutWidth = -1;
            private bool CompactStrip => header.ClientSize.Width <= LogicalToDeviceUnits(280);

            public FlatProgressTabs()
            {
                previous = CreateArrow(-1);
                next = CreateArrow(1);
                previous.TabIndex = 0;
                next.TabIndex = 2;
                viewport.Controls.Add(strip);
                header.Controls.AddRange(new Control[] { viewport, previous, next });
                Controls.Add(content);
                Controls.Add(header);
                header.SizeChanged += (sender, args) =>
                {
                    if (header.ClientSize.Width != layoutWidth) LayoutStrip();
                };
                header.FontChanged += (sender, args) =>
                {
                    var oldFont = compactTabFont;
                    compactTabFont = null;
                    LayoutStrip();
                    oldFont?.Dispose();
                };
                LayoutStrip();
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing)
                {
                    tabTips.Dispose();
                    compactTabFont?.Dispose();
                }
            }

            public event EventHandler SelectionChanged;
            public Panel SelectedTab => selectedIndex < 0 ? null : tabs[selectedIndex].Page;

            public void SetPalette(ProgressPalette palette)
            {
                colors = palette;
                tabTips.SetDarkPalette(colors.Dark);
                BackColor = colors.Background;
                header.BackColor = viewport.BackColor = strip.BackColor =
                    SystemInformation.HighContrast ? SystemColors.Control : colors.Header;
                StyleButton(previous, false);
                StyleButton(next, false);
                if (!SystemInformation.HighContrast)
                    previous.BackColor = next.BackColor = colors.Badge;
                for (int i = 0; i < tabs.Count; i++)
                    StyleButton(tabs[i].Button, i == selectedIndex);
            }

            public void SetArrowLabels(string previousLabel, string nextLabel)
            {
                previous.AccessibleName = previousLabel;
                next.AccessibleName = nextLabel;
            }

            public void AddPage(Panel page)
            {
                int index = tabs.Count;
                var button = new Form1.SingleClickButton
                {
                    Text = page.Text, SingleLineCaption = true, AllowTwoLineCaption = true, CaptionVerticalInset = 0,
                    DrawCaptionBorder = false, UseMnemonic = false,
                    AccessibleRole = AccessibleRole.PageTab, Margin = Padding.Empty, TabStop = false
                };
                StyleButton(button, false);
                page.TextChanged += (sender, args) =>
                {
                    button.Text = page.Text;
                    LayoutStrip();
                };
                button.Click += (sender, args) => SelectIndex(index);
                button.Enter += (sender, args) =>
                {
                    if (MouseButtons == MouseButtons.None) Reveal(button);
                };
                page.Dock = DockStyle.Fill;
                page.Visible = false;
                tabs.Add((page, button));
                content.Controls.Add(page);
                strip.Controls.Add(button);
                LayoutStrip();
                if (index == 0) SelectIndex(index);
            }

            public void SelectTab(string id)
            {
                int index = tabs.FindIndex(tab => Equals(tab.Page.Tag, id));
                if (index >= 0) SelectIndex(index);
            }

            private void SelectIndex(int index)
            {
                if (index != selectedIndex)
                {
                    // Finish showing and laying out the page before Windows can paint its
                    // native scrollbar. The custom scrollbar is a sibling of the viewport.
                    Form1.RedrawAfterUpdate(content, () =>
                    {
                        if (selectedIndex >= 0)
                        {
                            tabs[selectedIndex].Page.Hide();
                            tabs[selectedIndex].Button.TabStop = false;
                            StyleButton(tabs[selectedIndex].Button, false);
                        }
                        selectedIndex = index;
                        tabs[index].Button.TabStop = true;
                        StyleButton(tabs[index].Button, true);
                        tabs[index].Page.Show();
                    });
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                }
                Reveal(tabs[index].Button);
            }

            private Button CreateArrow(int direction)
            {
                var button = new Button { Visible = false, Margin = Padding.Empty };
                button.Click += (sender, args) =>
                {
                    if (CompactStrip)
                    {
                        int first = tabs.FindIndex(tab => tab.Button.Right > offset);
                        int target = Math.Max(0, Math.Min(tabs.Count - 1, first + direction * CompactVisibleTabs));
                        ScrollTo(tabs[target].Button.Left);
                    }
                    else
                        ScrollTo(offset + direction * Math.Max(1, viewport.Width * 3 / 4));
                };
                button.SizeChanged += (sender, args) =>
                {
                    if (button.Width == 0 || button.Height == 0) return;
                    using (var outline = new GraphicsPath())
                    {
                        outline.AddEllipse(button.ClientRectangle);
                        var oldRegion = button.Region;
                        button.Region = new Region(outline);
                        oldRegion?.Dispose();
                    }
                };
                button.Paint += (sender, e) =>
                {
                    int x = button.ClientSize.Width / 2;
                    int y = button.ClientSize.Height / 2;
                    int halfWidth = LogicalToDeviceUnits(3);
                    int halfHeight = LogicalToDeviceUnits(5);
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var pen = new Pen(button.ForeColor, LogicalToDeviceUnits(2)))
                        e.Graphics.DrawLines(pen, new[]
                        {
                            new Point(x - direction * halfWidth, y - halfHeight),
                            new Point(x + direction * halfWidth, y),
                            new Point(x - direction * halfWidth, y + halfHeight)
                        });
                };
                return button;
            }

            private void StyleButton(Button button, bool selected)
            {
                button.FlatStyle = FlatStyle.Flat;
                button.UseVisualStyleBackColor = false;
                button.FlatAppearance.BorderSize = 0;
                bool highContrast = SystemInformation.HighContrast;
                button.BackColor = selected
                    ? (highContrast ? SystemColors.Highlight : colors.ButtonChecked)
                    : header.BackColor;
                button.ForeColor = highContrast
                    ? (selected ? SystemColors.HighlightText : SystemColors.ControlText)
                    : colors.Text;
                button.FlatAppearance.MouseOverBackColor = highContrast ? button.BackColor : colors.ButtonHover;
                button.FlatAppearance.MouseDownBackColor = highContrast ? button.BackColor : colors.ButtonChecked;
            }

            private void LayoutStrip()
            {
                int margin = LogicalToDeviceUnits(1);
                int available = header.ClientSize.Width;
                layoutWidth = available;
                double spacing = Math.Max(0, Math.Min(1, (available - LogicalToDeviceUnits(280)) / (double)LogicalToDeviceUnits(140)));
                int ResponsiveSize(int narrow, int regular) =>
                    LogicalToDeviceUnits(narrow) + (int)Math.Round(LogicalToDeviceUnits(regular - narrow) * spacing);
                int gap = ResponsiveSize(3, 6);
                int extraLabelPadding = ResponsiveSize(0, 12);
                bool compact = CompactStrip;
                if (compact && compactTabFont == null)
                {
                    float size = Math.Min(header.Font.SizeInPoints, Math.Max(7f, header.Font.SizeInPoints - 1f));
                    compactTabFont = new Font(header.Font.FontFamily, size, header.Font.Style, GraphicsUnit.Point);
                }
                int visibleCount = Math.Max(1, Math.Min(tabs.Count, CompactVisibleTabs));
                int SlotWidth(int space) => Math.Max(0, (space - (visibleCount - 1) * gap) / visibleCount);
                int[] tabWidths = new int[tabs.Count];
                int[] captionWidths = new int[tabs.Count];
                for (int i = 0; i < tabs.Count; i++)
                {
                    var button = tabs[i].Button;
                    button.Font = compact ? compactTabFont : null;
                    captionWidths[i] = button.MeasureCaptionWidth(button.Text);
                    tabWidths[i] = Math.Min(available, captionWidths[i] + extraLabelPadding);
                }
                int totalGap = Math.Max(0, tabs.Count - 1) * gap;
                bool compressTitles = compact && tabWidths.Sum() + totalGap > available;
                if (compressTitles)
                {
                    int slotWidth = SlotWidth(available);
                    for (int i = 0; i < tabWidths.Length; i++)
                        tabWidths[i] = Math.Min(tabWidths[i], slotWidth);
                }
                arrowGutter = tabWidths.Sum() + totalGap > available
                    ? Math.Min(ResponsiveSize(24, 36), Math.Max(0, (available - 1) / 2)) : 0;

                int scrollingWidth = available - 2 * arrowGutter;
                int scrollingTabWidth = compressTitles && arrowGutter > 0 ? SlotWidth(scrollingWidth) : scrollingWidth;
                int height = LogicalToDeviceUnits(24);
                for (int i = 0; i < tabs.Count; i++)
                {
                    var button = tabs[i].Button;
                    tabWidths[i] = Math.Min(tabWidths[i], scrollingTabWidth);
                    bool wraps = tabWidths[i] < captionWidths[i] && button.TrySplitCaption(tabWidths[i], out _, out _);
                    height = Math.Max(height, (wraps ? 2 : 1) * button.Font.Height + 2 * margin);
                }
                header.Height = height;
                int buttonHeight = height - 2 * margin;
                int arrowSize = Math.Min(arrowGutter, Math.Min(buttonHeight, ResponsiveSize(20, 28)));
                int arrowInset = (arrowGutter - arrowSize) / 2;
                int arrowTop = (height - arrowSize) / 2;
                previous.SetBounds(arrowInset, arrowTop, arrowSize, arrowSize);
                next.SetBounds(available - arrowInset - arrowSize, arrowTop, arrowSize, arrowSize);

                int width = 0;
                for (int i = 0; i < tabs.Count; i++)
                {
                    if (i > 0) width += gap;
                    int buttonWidth = tabWidths[i];
                    var button = tabs[i].Button;
                    button.SetBounds(width, margin, buttonWidth, buttonHeight);
                    bool truncated = buttonWidth < captionWidths[i] && !button.TryGetTwoLineCaption(out _, out _);
                    tabTips.SetWrappedToolTip(button, truncated ? button.Text : null);
                    width += buttonWidth;
                }

                strip.Size = new Size(width, height);
                if (width <= available) arrowGutter = 0;
                // At the end, only the previous arrow uses space.
                maxOffset = Math.Max(0, width - (available - arrowGutter));
                ScrollTo(offset);
            }

            private void Reveal(Button button)
            {
                if (button.Left < offset) ScrollTo(button.Left);
                else if (button.Right > offset + viewport.Width)
                    ScrollTo(button.Right - (header.ClientSize.Width - 2 * arrowGutter));
            }

            private void ScrollTo(int target)
            {
                offset = Math.Max(0, Math.Min(maxOffset, target));
                strip.Left = -offset;
                bool canGoBack = offset > 0;
                bool canGoForward = offset < maxOffset;
                int left = canGoBack ? arrowGutter : 0;
                int right = canGoForward ? arrowGutter : 0;
                viewport.SetBounds(left, 0, header.ClientSize.Width - left - right, header.ClientSize.Height);
                // Move focus before hiding an arrow so focus does not jump to the selected tab.
                if (!canGoBack && canGoForward && previous.Focused)
                {
                    next.Show();
                    next.Focus();
                }
                else if (!canGoForward && canGoBack && next.Focused)
                {
                    previous.Show();
                    previous.Focus();
                }
                previous.Visible = canGoBack;
                next.Visible = canGoForward;
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                int direction;
                bool focusTab = tabs.Any(tab => tab.Button.Focused);
                switch (keyData)
                {
                    case Keys.Control | Keys.Tab: direction = 1; break;
                    case Keys.Control | Keys.Shift | Keys.Tab: direction = -1; break;
                    case Keys.Right when focusTab: direction = 1; break;
                    case Keys.Left when focusTab: direction = -1; break;
                    default: return base.ProcessCmdKey(ref msg, keyData);
                }
                if (tabs.Count == 0) return base.ProcessCmdKey(ref msg, keyData);
                SelectIndex((selectedIndex + direction + tabs.Count) % tabs.Count);
                tabs[selectedIndex].Button.Focus();
                return true;
            }
        }

        private sealed class BufferedProgressPage : Panel
        {
            public BufferedProgressPage(bool preview)
            {
                if (preview) DoubleBuffered = true;
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    const int WS_CLIPSIBLINGS = 0x04000000;
                    var parameters = base.CreateParams;
                    // The custom scrollbar is a sibling covering the native gutter.
                    parameters.Style |= WS_CLIPSIBLINGS;
                    return parameters;
                }
            }

            private bool updatingScrollExtent;
            private bool scrollRefreshPending;
            public ProgressScrollBar ScrollBar { get; set; }
            public BufferedProgressPage WheelParent { get; set; }

            private Size? clippedSize;

            private void ClipNativeGutter(Size? size)
            {
                if (clippedSize == size) return;
                clippedSize = size;
                Region = size.HasValue ? new Region(new Rectangle(Point.Empty, size.Value)) : null;
            }

            protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
            {
                // Windows paints the non-client scrollbar before the tab has finished laying out.
                // Exclude the new gutter before shrinking, and expose new content only after growth.
                if (ScrollBar != null && VerticalScroll.Visible && width < Width)
                    ClipNativeGutter(new Size(Math.Max(0, width - (Width - ClientSize.Width)), ClientSize.Height));
                base.SetBoundsCore(x, y, width, height, specified);
                SyncGutter();
            }

            private void SyncGutter()
            {
                if (ScrollBar == null) return;
                ClipNativeGutter(VerticalScroll.Visible && Width > ClientSize.Width ? ClientSize : (Size?)null);
            }

            public void ForwardWheel(MouseEventArgs args) => OnMouseWheel(args);

            public void ScrollFromBar(Point position)
            {
                // Native scrolling moves child windows before the owner-drawn rows have caught up.
                // Invalidate the viewport after the scroll position and visible controls agree.
                Form1.RedrawAfterUpdate(this, () => AutoScrollPosition = position);
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                (FindForm() as GameProgressForm)?.openProgressDropDown?.CloseMenu();
                int offset = -AutoScrollPosition.Y;
                bool atEdge = !VerticalScroll.Visible || (e.Delta > 0 ? offset == 0 :
                    offset >= DisplayRectangle.Height - ClientSize.Height);
                if (WheelParent != null && atEdge)
                    WheelParent.ForwardWheel(e);
                else
                    base.OnMouseWheel(e);
            }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                UpdateScrollExtent();
                SyncGutter();
                ScrollBar?.Sync();
            }

            public void UpdateScrollExtent()
            {
                if (!Visible || updatingScrollExtent || (FindForm() as GameProgressForm)?.resizingInteractively == true) return;

                updatingScrollExtent = true;
                try
                {
                    var stack = Controls.OfType<TableLayoutPanel>().FirstOrDefault(control => control.Visible);
                    if (stack == null) return;

                    // Dock and AutoSize already measured the visible stack at its actual width.
                    int height = stack.Height;
                    var scrollSize = new Size(0, height + Padding.Vertical);
                    // A previous gutter can wrap a short filtered list and keep its scrollbar alive.
                    bool fitsWithoutGutter = WheelParent != null && VerticalScroll.Visible &&
                        stack.GetPreferredSize(new Size(Width - Padding.Horizontal, 0)).Height + Padding.Vertical <= ClientSize.Height;
                    if (scrollSize.Height <= ClientSize.Height || fitsWithoutGutter)
                    {
                        if (AutoScrollPosition != Point.Empty)
                            AutoScrollPosition = Point.Empty;
                        if (AutoScrollMinSize != Size.Empty)
                            AutoScrollMinSize = Size.Empty;
                        if (AutoScroll || VerticalScroll.Visible)
                        {
                            AutoScroll = false;
                            AdjustFormScrollbars(false);
                        }
                        if (stack.Width != ClientSize.Width - Padding.Horizontal)
                            PerformLayout();
                        return;
                    }

                    if (!AutoScroll)
                        AutoScroll = true;
                    scrollSize.Height = stack.Height + Padding.Vertical;
                    if (AutoScrollMinSize != scrollSize)
                        AutoScrollMinSize = scrollSize;
                    AdjustFormScrollbars(true);
                    if (stack.Width != ClientSize.Width - Padding.Horizontal)
                        PerformLayout();

                    int currentOffset = -AutoScrollPosition.Y;
                    int maximumOffset = Math.Max(0, scrollSize.Height - ClientSize.Height);
                    if (currentOffset > maximumOffset)
                        AutoScrollPosition = new Point(-AutoScrollPosition.X, maximumOffset);
                }
                finally
                {
                    updatingScrollExtent = false;
                    ScrollBar?.Sync();
                }
            }

            public void RefreshScrollAfterLayout()
            {
                UpdateScrollExtent();
                if (!IsHandleCreated || scrollRefreshPending) return;
                scrollRefreshPending = true;
                BeginInvoke((Action)(() =>
                {
                    if (!scrollRefreshPending) return;
                    scrollRefreshPending = false;
                    if (!IsDisposed) UpdateScrollExtent();
                }));
            }

            public void FinishScrollLayout()
            {
                PerformLayout();
                // The window is still hidden. Finish here instead of repainting
                // the native gutter again after the first frame is presented.
                scrollRefreshPending = false;
                UpdateScrollExtent();
            }

            protected override void OnVisibleChanged(EventArgs e)
            {
                base.OnVisibleChanged(e);
                if (Visible) RefreshScrollAfterLayout();
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                SyncGutter();
                ScrollBar?.Sync();
                base.OnSizeChanged(e);
                if (Visible) RefreshScrollAfterLayout();
            }

        }

        // The parent stack asks for the same table at several widths while docking
        // and showing the scrollbar. Reuse the measurements until the rows change.
        private sealed class MeasuredTableSection : Panel
        {
            private readonly TableLayoutPanel table;
            private readonly BufferedProgressPage viewport;
            private readonly int scrollThreshold;
            private readonly int scrolledHeight;
            private readonly Dictionary<int, Size> measurements = new Dictionary<int, Size>();

            public MeasuredTableSection(TableLayoutPanel table, BufferedProgressPage viewport = null,
                int scrollThreshold = 0, int scrolledHeight = 0)
            {
                this.table = table;
                this.viewport = viewport;
                this.scrollThreshold = scrollThreshold;
                this.scrolledHeight = scrolledHeight;
                table.AutoSize = viewport != null;
                table.Dock = viewport == null ? DockStyle.Fill : DockStyle.Top;
                if (viewport == null)
                    Controls.Add(table);
                else
                {
                    viewport.Dock = DockStyle.Fill;
                    Controls.Add(viewport);
                    viewport.Controls.Add(table);
                    if (!SystemInformation.HighContrast)
                    {
                        viewport.ScrollBar = new ProgressScrollBar(viewport, viewport.ForwardWheel,
                            setPageScrollPosition: viewport.ScrollFromBar);
                        Controls.Add(viewport.ScrollBar);
                        viewport.ScrollBar.BringToFront();
                        table.LocationChanged += (sender, args) => viewport.ScrollBar.Sync();
                    }
                }
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
            }

            public override Size GetPreferredSize(Size proposedSize)
            {
                if (table == null) return base.GetPreferredSize(proposedSize);
                int width = proposedSize.Width;
                if (!measurements.TryGetValue(width, out Size measured))
                {
                    measured = table.GetPreferredSize(new Size(width, 0));
                    if (Visible && width > 1)
                    {
                        if (measurements.Count >= 8) measurements.Clear();
                        measurements[width] = measured;
                    }
                }
                if (scrolledHeight > 0 && measured.Height > scrollThreshold)
                    measured.Height = scrolledHeight;
                return measured;
            }

            public void ContentChanged()
            {
                measurements.Clear();
                viewport?.PerformLayout();
                Parent?.PerformLayout(this, nameof(PreferredSize));
                viewport?.RefreshScrollAfterLayout();
            }

            protected override void OnFontChanged(EventArgs e)
            {
                measurements?.Clear();
                base.OnFontChanged(e);
            }
        }

        private const int StatusColumnWidth = 62;
        private const int ProgressNumberWidth = 54;
        private const int MilestoneHeadingHeight = 24;
        private const int SectionScrollThresholdLines = 54;
        private const int ScrolledSectionHeight = 260;

        private sealed class Entry
        {
            public string Id { get; set; }
            public string Phase { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public bool Indented { get; set; }
            public string[] Badges { get; set; }
            public string Source { get; set; }
            public string Acquisition { get; set; }
            public string Warning { get; set; }
            public SetupOption[] SetupOptions { get; set; }
            public Dictionary<string, string[]> SetupBlockedBy { get; set; }
            public string CompactTitle { get; set; }
            public string CounterId { get; set; }
            public string CounterLabel { get; set; }
            public int Threshold { get; set; }
            public string EarnedAtMilestoneId { get; set; }
            public string EarnedAtDungeonId { get; set; }
            public int EarnedAtFloor { get; set; }
            public bool IsFloorPrerequisite { get; set; }
            internal string[] ManualSources { get; set; } = Array.Empty<string>();
            public int MaxFloor { get; set; }
            public int[] RewardFloors { get; set; }
            public FloorChoice FloorChoice { get; set; }
            public string RequiresChoiceId { get; set; }
            public string MirrorsObjectiveId { get; set; }
            public string UnlocksEverObjectiveId { get; set; }
            public int CampaignClearContribution { get; set; }
            internal bool CountsTowardCampaignMinimum { get; set; }
            internal bool IsNumber { get; set; }
            internal bool OptionalNumber { get; set; }
            internal ObjectiveCounterLink[] CounterLinks { get; set; } = Array.Empty<ObjectiveCounterLink>();
            public FloorRecruitment[] FloorRecruitments { get; set; } = Array.Empty<FloorRecruitment>();
            public ProfileRecruitmentLink ThisRunProfileLink { get; set; }
            public string[] CheckboxGroupMembers { get; set; } = Array.Empty<string>();
            public bool IsCheckboxGroup => CheckboxGroupMembers.Length > 0;
            public bool IsCondition { get; set; }
            public bool TrackCurrentPlaythrough { get; set; }
            internal bool ExcludeFromHeaderCounts { get; set; }
            internal bool CheckboxBesideTitle { get; set; }
            internal bool TrackEver { get; set; } = true;
            internal string PrerequisiteObjectiveId { get; set; }
        }

        private sealed class FloorChoice
        {
            public int Floor { get; set; }
            public FloorChoiceOption[] Options { get; set; }
        }

        private sealed class FloorChoiceOption
        {
            public string Id { get; set; }
            public string Title { get; set; }
            public bool HideEverSuffix { get; set; }
            internal ProfileRecruitmentLink[] Links { get; set; } = Array.Empty<ProfileRecruitmentLink>();
        }

        private sealed class SetupOption
        {
            public string Id { get; set; }
            public string Title { get; set; }
            public string RequiresEverId { get; set; }
            internal string RequiredCounterId { get; set; }
            internal int CounterMinimum { get; set; }
        }

        private sealed class ProgressState
        {
            public List<string> Completed { get; set; } = new List<string>();
            public List<string> CompletedThisPlaythrough { get; set; } = new List<string>();
            public List<string> CheckboxGroupsEver { get; set; }
            public List<string> CheckboxGroupsThisPlaythrough { get; set; }
            public List<string> IndependentEver { get; set; }
            public List<string> IndependentCurrent { get; set; }
            public Dictionary<string, int> Floors { get; set; }
            public Dictionary<string, int> Counters { get; set; }
            public int ZooAnimalsSent { get; set; }
            public int? RecordedCampaignClears { get; set; }
            public Dictionary<string, int> ObjectiveNumbers { get; set; }
            public Dictionary<string, string> SetupSelections { get; set; }
            public Dictionary<string, string> ManualAcquisitionSources { get; set; }
            public bool AlwaysOnTop { get; set; }
            public bool CompactView { get; set; }
        }

        private readonly string savePath;
        private readonly List<Entry> entries;
        private readonly Func<string, string> translate;
        private readonly HashSet<string> completed;
        private readonly HashSet<string> completedThisPlaythrough;
        private readonly HashSet<string> checkboxGroupsEver;
        private readonly HashSet<string> checkboxGroupsThisPlaythrough;
        private readonly ILookup<string, Entry> checkboxGroupsByMember;
        private HashSet<string> independentEver;
        private HashSet<string> independentCurrent;
        private bool LinkedCheckboxUpdatesPaused => independentEver != null;
        private readonly Dictionary<string, int> counters;
        private readonly Dictionary<string, Entry> byId;
        private readonly ILookup<string, Entry> lifetimeRecords;
        private readonly ILookup<string, Entry> dependentObjectives;
        private readonly ILookup<string, Entry> everUnlockers;
        private readonly ILookup<string, Entry> floorRewards;
        private readonly Dictionary<string, Entry> choiceOwners;
        private readonly Dictionary<string, int> floors;
        private readonly Dictionary<string, int> objectiveNumbers;
        private readonly ILookup<string, (Entry Source, ObjectiveCounterLink Link)> numberLinks;
        private readonly Dictionary<string, string> manualAcquisitionSources;
        private readonly List<Entry> routeEndings;
        private readonly List<Entry> campaignClearContributors;
        private int recordedCampaignClears;
        private readonly Dictionary<string, string> setupSelections;
        private event Action ProgressSaved;
        private event Action LanguageChanged;
        private event Action CorrectionStatusChanged;
        private string correctionText;
        private string correctionSummary;
        private string[] correctionDetails = Array.Empty<string>();
        private readonly Queue<string[]> correctionLog = new Queue<string[]>();
        private bool compactView;
        private bool anchorEmbedded;
        private Action resizeFooter;
        private bool showingAfterAnchorDetach;
        private bool floatingAlwaysOnTop;
        private event Action AnchorEmbeddingChanged;
        private event Action CompactLayoutChanged;
        private string T(string text) => translate(text);
        private string Format(string text, params object[] args) => string.Format(T(text), args);

        private void Localize(Action update)
        {
            update();
            LanguageChanged += update;
        }

        internal void RefreshLanguage()
        {
            SuspendLayout();
            try { LanguageChanged?.Invoke(); }
            finally { ResumeLayout(true); }
            Invalidate(true);
        }

        private readonly Dictionary<string, int> counterLimits;

        private int CountFor(string id) => counters.TryGetValue(id, out int value) ? LimitCount(id, value) : 0;

        private int LimitCount(string id, int value) =>
            Math.Max(0, Math.Min(value, counterLimits.TryGetValue(id, out int limit) ? limit : int.MaxValue));

        private bool IsEarnedAtMilestone(Entry entry) =>
            !string.IsNullOrEmpty(entry.EarnedAtMilestoneId) &&
            byId.TryGetValue(entry.EarnedAtMilestoneId, out Entry milestone) &&
            CountFor(milestone.CounterId) >= milestone.Threshold;

        private bool IsCurrent(Entry entry) => !entry.IsNumber && entry.TrackCurrentPlaythrough &&
            (LinkedCheckboxUpdatesPaused ? independentCurrent.Contains(entry.Id) :
                entry.IsCheckboxGroup ? entry.CheckboxGroupMembers.All(id => IsCurrent(byId[id])) :
                IsCurrentWithoutGroup(entry) || checkboxGroupsByMember[entry.Id].Any(group => checkboxGroupsThisPlaythrough.Contains(group.Id)));

        private bool IsCurrentWithoutGroup(Entry entry) => !entry.IsNumber && entry.TrackCurrentPlaythrough &&
            (string.IsNullOrEmpty(entry.CounterId)
                ? completedThisPlaythrough.Contains(entry.Id) || IsEarnedAtMilestone(entry) || IsEarnedAtFloor(entry)
                : CountFor(entry.CounterId) >= entry.Threshold);

        private bool IsEver(Entry entry) => !entry.IsNumber && entry.TrackEver &&
            (LinkedCheckboxUpdatesPaused ? independentEver.Contains(entry.Id) :
                entry.IsCheckboxGroup ? entry.CheckboxGroupMembers.All(id => IsEver(byId[id])) :
                completed.Contains(entry.Id) || IsUnlockedByEverRecord(entry) ||
                checkboxGroupsByMember[entry.Id].Any(group => checkboxGroupsEver.Contains(group.Id) ||
                    checkboxGroupsThisPlaythrough.Contains(group.Id)));

        private void SetCheckboxGroup(Entry entry, bool currentColumn, bool value)
        {
            var marks = currentColumn ? checkboxGroupsThisPlaythrough : checkboxGroupsEver;
            bool changed = value ? marks.Add(entry.Id) : marks.Remove(entry.Id);
            bool removedRun = !value && !currentColumn && checkboxGroupsThisPlaythrough.Remove(entry.Id);
            if ((!changed && !removedRun) || SaveProgress()) return;
            if (changed)
            {
                if (value) marks.Remove(entry.Id);
                else marks.Add(entry.Id);
            }
            if (removedRun) checkboxGroupsThisPlaythrough.Add(entry.Id);
        }

        private bool ClearCheckboxGroupMember(Entry entry, bool currentColumn)
        {
            var groups = checkboxGroupsByMember[entry.Id];
            if (!groups.Any()) return false;
            var run = groups.Select(group => group.Id).Where(checkboxGroupsThisPlaythrough.Contains).ToArray();
            var ever = currentColumn ? Array.Empty<string>() :
                groups.Select(group => group.Id).Where(checkboxGroupsEver.Contains).ToArray();
            if (run.Length == 0 && ever.Length == 0) return false;

            checkboxGroupsThisPlaythrough.ExceptWith(run);
            checkboxGroupsEver.ExceptWith(ever);
            bool removedCurrent = completedThisPlaythrough.Remove(entry.Id);
            bool removedEver = !currentColumn && completed.Remove(entry.Id);
            if (!SaveProgress())
            {
                checkboxGroupsThisPlaythrough.UnionWith(run);
                checkboxGroupsEver.UnionWith(ever);
                if (removedCurrent) completedThisPlaythrough.Add(entry.Id);
                if (removedEver) completed.Add(entry.Id);
            }
            return true;
        }

        internal bool SetLinkedCheckboxUpdatesPaused(bool paused)
        {
            if (paused == LinkedCheckboxUpdatesPaused) return true;
            var previousEver = independentEver;
            var previousCurrent = independentCurrent;
            if (paused)
            {
                independentCurrent = new HashSet<string>(entries.Where(IsCurrent).Select(entry => entry.Id), StringComparer.Ordinal);
                independentEver = new HashSet<string>(entries.Where(IsEver).Select(entry => entry.Id), StringComparer.Ordinal);
                if (SaveProgress()) return true;
            }
            else
            {
                var oldEver = completed.ToArray();
                var oldCurrent = completedThisPlaythrough.ToArray();
                independentEver = independentCurrent = null;
                NormalizeLinkedCheckboxRecords();
                if (SaveProgress()) return true;
                completed.Clear();
                completed.UnionWith(oldEver);
                completedThisPlaythrough.Clear();
                completedThisPlaythrough.UnionWith(oldCurrent);
            }
            independentEver = previousEver;
            independentCurrent = previousCurrent;
            return false;
        }

        private void SetIndependentCheckbox(Entry entry, bool currentColumn, bool value)
        {
            string id = entry.Id;
            var marks = currentColumn ? independentCurrent : independentEver;
            if (!SetMark(marks, value)) return;

            bool oldEver = completed.Contains(id);
            bool oldCurrent = completedThisPlaythrough.Contains(id);
            // Keep direct checklist progress when links resume; counter and reward
            // rows keep their own sources of truth.
            if (!entry.IsCheckboxGroup && IsIndependentSimpleObjective(entry) && entry.RequiresChoiceId == null)
            {
                SetMark(completed, entry.TrackEver && (currentColumn ? oldEver || value : value));
                SetMark(completedThisPlaythrough, entry.TrackCurrentPlaythrough && value && (currentColumn || oldCurrent));
            }

            if (SaveProgress()) return;
            SetMark(marks, !value);
            SetMark(completed, oldEver);
            SetMark(completedThisPlaythrough, oldCurrent);

            bool SetMark(HashSet<string> set, bool marked) => marked ? set.Add(id) : set.Remove(id);
        }

        private bool IsUnlockedByEverRecord(Entry entry) =>
            everUnlockers[entry.Id].Any(unlocker => completed.Contains(unlocker.Id));

        private long CampaignClearContributions =>
            campaignClearContributors.Where(IsEver).Sum(entry => (long)entry.CampaignClearContribution);

        private int CampaignClearCount => (int)Math.Min(int.MaxValue,
            Math.Max(recordedCampaignClears, routeEndings.Count(IsEver)) + CampaignClearContributions);

        private static bool IsRouteEnding(Entry entry) =>
            entry.CountsTowardCampaignMinimum;

        private int FloorFor(Entry entry) => floors.TryGetValue(entry.Id, out int floor) ? floor : 0;

        private (int Minimum, int Extra) NumberContributions(Entry counter)
        {
            int minimum = 0, extra = 0;
            foreach (var link in numberLinks[counter.Id])
            {
                if (!(counter.TrackEver ? IsEver(link.Source) : IsCurrent(link.Source))) continue;
                if (link.Link.RaisesMinimum) minimum++;
                else extra++;
            }
            return (minimum, extra);
        }

        private int NumberFor(Entry counter)
        {
            var (minimum, extra) = NumberContributions(counter);
            objectiveNumbers.TryGetValue(counter.Id, out int recorded);
            return (int)Math.Min(int.MaxValue, (long)Math.Max(recorded, minimum) + extra);
        }

        private void SetNumber(Entry counter, int value)
        {
            if (value == NumberFor(counter)) return;
            var (_, extra) = NumberContributions(counter);
            SetRecordedNumber(counter.Id, Math.Max(0, value - extra));
        }

        private void SetRecordedNumber(string id, int value)
        {
            bool hadSaved = objectiveNumbers.TryGetValue(id, out int previous);
            if (previous == value) return;
            if (value == 0) objectiveNumbers.Remove(id);
            else objectiveNumbers[id] = value;
            if (SaveProgress()) return;
            if (hadSaved) objectiveNumbers[id] = previous;
            else objectiveNumbers.Remove(id);
        }

        private bool IsEarnedAtFloor(Entry entry) =>
            !string.IsNullOrEmpty(entry.EarnedAtDungeonId) && FloorFor(byId[entry.EarnedAtDungeonId]) >= entry.EarnedAtFloor;

        private void SetFloorReward(Entry reward, bool current)
        {
            var dungeon = byId[reward.EarnedAtDungeonId];
            int floor = FloorFor(dungeon);
            SetFloor(dungeon, current ? Math.Max(floor, reward.EarnedAtFloor) : Math.Min(floor, reward.EarnedAtFloor - 1),
                clearManualReward: reward.IsFloorPrerequisite ? reward.Id : null);
        }

        private static string[] ManualFloorSources(Entry entry) => entry.ManualSources;

        private void SetManualFloorAccess(Entry item, string source)
        {
            string id = item.Id;
            manualAcquisitionSources.TryGetValue(id, out string previousSource);
            if (string.Equals(previousSource, source, StringComparison.Ordinal)) return;
            if (source == null)
            {
                manualAcquisitionSources.Remove(id);
                completedThisPlaythrough.Remove(id);
            }
            else
            {
                manualAcquisitionSources[id] = source;
                completedThisPlaythrough.Add(id);
            }
            bool addedEver = source != null && item.TrackEver && completed.Add(id);
            if (SaveProgress()) return;
            if (previousSource == null)
            {
                manualAcquisitionSources.Remove(id);
                completedThisPlaythrough.Remove(id);
            }
            else
            {
                manualAcquisitionSources[id] = previousSource;
                completedThisPlaythrough.Add(id);
            }
            if (addedEver) completed.Remove(id);
        }

        private string[] RecordFloorRewards(Entry dungeon, int floor) =>
            floorRewards[dungeon.Id].Where(reward => reward.TrackEver && floor >= reward.EarnedAtFloor && completed.Add(reward.Id))
                .Select(reward => reward.Id).ToArray();

        private void SetChoiceFromChecklist(Entry entry, Entry dungeon, bool current)
        {
            if (current)
                SetFloorChoice(dungeon, entry.Id, advanceFloor: true);
            else if (completedThisPlaythrough.Contains(entry.Id))
                SetFloorChoice(dungeon, null);
        }

        private string[] RemoveDependentMarks(IEnumerable<string> removedChoices)
        {
            var removed = new HashSet<string>(removedChoices, StringComparer.Ordinal);
            return entries.Where(entry => entry.RequiresChoiceId != null && removed.Contains(entry.RequiresChoiceId)
                    && completedThisPlaythrough.Remove(entry.Id))
                .Select(entry => entry.Id).ToArray();
        }

        internal bool RecordProfileReward(ProfileRewardState link, bool completedStep = true)
        {
            if (LinkedCheckboxUpdatesPaused) return true;
            if (link.ObjectiveId != null)
                return byId.TryGetValue(link.ObjectiveId, out var objective) &&
                    objective.ThisRunProfileLink != null && SetThisRunCompletion(objective, completedStep);
            if (!byId.TryGetValue(link.DungeonId, out var dungeon)) return false;
            if (link.OptionId != null)
                return completedStep ? SetFloorChoice(dungeon, link.OptionId, advanceFloor: true) :
                    !completedThisPlaythrough.Contains(link.OptionId) || SetFloorChoice(dungeon, null);
            int floor = FloorFor(dungeon);
            return SetFloor(dungeon, completedStep ? Math.Max(floor, link.Floor) : Math.Min(floor, link.Floor - 1));
        }

        private bool SetThisRunCompletion(Entry entry, bool value)
        {
            bool wasCurrent = completedThisPlaythrough.Contains(entry.Id);
            bool addedEver = value && entry.TrackEver && completed.Add(entry.Id);
            if (wasCurrent == value && !addedEver) return true;
            if (value) completedThisPlaythrough.Add(entry.Id);
            else completedThisPlaythrough.Remove(entry.Id);
            if (SaveProgress()) return true;
            if (wasCurrent) completedThisPlaythrough.Add(entry.Id);
            else completedThisPlaythrough.Remove(entry.Id);
            if (addedEver) completed.Remove(entry.Id);
            return false;
        }

        private void CompleteChoiceAction(Entry entry)
        {
            SetFloorChoice(choiceOwners[entry.RequiresChoiceId], entry.RequiresChoiceId,
                advanceFloor: true, actionId: entry.Id);
        }

        private bool SetFloorChoice(Entry dungeon, string optionId, bool advanceFloor = false, string actionId = null)
        {
            var choice = dungeon.FloorChoice;
            int previousFloor = FloorFor(dungeon);
            if (optionId != null && ((!advanceFloor && previousFloor < choice.Floor) ||
                !choice.Options.Any(option => option.Id == optionId))) return false;

            var previous = choice.Options.Where(option => completedThisPlaythrough.Contains(option.Id))
                .Select(option => option.Id).ToArray();
            if ((actionId == null || completedThisPlaythrough.Contains(actionId)) &&
                (!advanceFloor || previousFloor >= choice.Floor) &&
                ((optionId == null && previous.Length == 0) || (previous.Length == 1 && previous[0] == optionId))) return true;
            if (!ConfirmLostRecruitments(RecruitmentsLostFromChoice(dungeon, optionId))) return false;
            bool advanced = advanceFloor && previousFloor < choice.Floor;
            bool addedDungeonCurrent = false;
            bool addedDungeonEver = false;
            if (advanced)
            {
                floors[dungeon.Id] = choice.Floor;
                if (choice.Floor == dungeon.MaxFloor)
                {
                    addedDungeonCurrent = completedThisPlaythrough.Add(dungeon.Id);
                    addedDungeonEver = dungeon.TrackEver && completed.Add(dungeon.Id);
                }
            }

            var floorRecords = advanced ? RecordFloorRewards(dungeon, choice.Floor) : Array.Empty<string>();
            completedThisPlaythrough.ExceptWith(previous);
            var removedDependents = RemoveDependentMarks(previous.Where(id => id != optionId));
            bool addedEver = false;
            if (optionId != null)
            {
                completedThisPlaythrough.Add(optionId);
                addedEver = (!byId.TryGetValue(optionId, out Entry reward) || reward.TrackEver) && completed.Add(optionId);
            }
            bool addedActionCurrent = actionId != null && completedThisPlaythrough.Add(actionId);
            bool addedActionEver = actionId != null && byId[actionId].TrackEver && completed.Add(actionId);
            if (SaveProgress()) return true;
            if (addedActionCurrent) completedThisPlaythrough.Remove(actionId);
            if (addedActionEver) completed.Remove(actionId);
            if (optionId != null) completedThisPlaythrough.Remove(optionId);
            completedThisPlaythrough.UnionWith(previous);
            completedThisPlaythrough.UnionWith(removedDependents);
            if (addedEver) completed.Remove(optionId);
            if (advanced) floors[dungeon.Id] = previousFloor;
            if (addedDungeonCurrent) completedThisPlaythrough.Remove(dungeon.Id);
            if (addedDungeonEver) completed.Remove(dungeon.Id);
            completed.ExceptWith(floorRecords);
            return false;
        }

        private IEnumerable<string> RecruitmentsLostFromChoice(Entry dungeon, string nextOption) =>
            dungeon.FloorChoice.Options.Where(option => option.Id != nextOption && completedThisPlaythrough.Contains(option.Id))
                .SelectMany(option => option.Links).Where(link => link.ConfirmRecruitmentLoss).Select(link => link.Character);

        private bool confirmingRecruitmentLoss;
        internal Func<string, bool> ConfirmRecruitmentRemoval { get; set; }

        private bool ConfirmLostRecruitments(IEnumerable<string> names)
        {
            if (LinkedCheckboxUpdatesPaused || ConfirmRecruitmentRemoval == null) return true;
            foreach (string name in names.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (confirmingRecruitmentLoss) return false;
                confirmingRecruitmentLoss = true;
                try
                {
                    if (!ConfirmRecruitmentRemoval(name)) return false;
                }
                finally { confirmingRecruitmentLoss = false; }
            }
            return true;
        }

        private bool SetFloor(Entry entry, int value, string clearManualReward = null, Entry[] clearHistory = null)
        {
            value = Math.Max(0, Math.Min(entry.MaxFloor, value));
            int previous = FloorFor(entry);
            bool clearsChoice = entry.FloorChoice != null && value < entry.FloorChoice.Floor;
            var lost = entry.FloorRecruitments.Where(link => link.ConfirmRecruitmentLoss &&
                previous >= link.Floor && value < link.Floor).Select(link => link.Character);
            if (clearsChoice) lost = lost.Concat(RecruitmentsLostFromChoice(entry, null));
            if (!ConfirmLostRecruitments(lost)) return false;
            bool removedManualReward = clearManualReward != null && completedThisPlaythrough.Remove(clearManualReward);
            string previousSource = null;
            if (removedManualReward && manualAcquisitionSources.TryGetValue(clearManualReward, out previousSource))
                manualAcquisitionSources.Remove(clearManualReward);
            if (value == previous && !removedManualReward && clearHistory == null) return true;
            bool wasEver = completed.Contains(entry.Id);
            floors[entry.Id] = value;
            var removedChoices = new List<string>();
            if (clearsChoice)
                foreach (var option in entry.FloorChoice.Options)
                    if (completedThisPlaythrough.Remove(option.Id)) removedChoices.Add(option.Id);
            if (value == entry.MaxFloor)
            {
                completedThisPlaythrough.Add(entry.Id);
                if (entry.TrackEver) completed.Add(entry.Id);
            }
            else completedThisPlaythrough.Remove(entry.Id);
            var removedDependents = RemoveDependentMarks(removedChoices);
            var floorRecords = RecordFloorRewards(entry, value);
            var removedHistory = ClearRecords(clearHistory);
            if (SaveProgress()) return true;
            RestoreRecords(removedHistory);
            floors[entry.Id] = previous;
            completed.ExceptWith(floorRecords);
            if (removedManualReward)
            {
                completedThisPlaythrough.Add(clearManualReward);
                if (previousSource != null) manualAcquisitionSources[clearManualReward] = previousSource;
            }
            completedThisPlaythrough.UnionWith(removedChoices);
            completedThisPlaythrough.UnionWith(removedDependents);
            if (previous == entry.MaxFloor) completedThisPlaythrough.Add(entry.Id);
            else completedThisPlaythrough.Remove(entry.Id);
            if (!wasEver) completed.Remove(entry.Id);
            return false;
        }

        private string LifetimeRecordId(Entry entry)
        {
            if (entry.MirrorsObjectiveId != null) return entry.MirrorsObjectiveId;
            if (!string.IsNullOrEmpty(entry.EarnedAtMilestoneId)) return entry.EarnedAtMilestoneId;
            if (!entry.IsFloorPrerequisite && !string.IsNullOrEmpty(entry.EarnedAtDungeonId) && entry.EarnedAtFloor == byId[entry.EarnedAtDungeonId].MaxFloor)
                return entry.EarnedAtDungeonId;
            return entry.Id;
        }

        private void SetLifetimeRecord(Entry entry, bool value)
        {
            if (IsUnlockedByEverRecord(entry)) return;
            if (HasMirroredCompletion(entry) || (IsIndependentSimpleObjective(entry) && entry.UnlocksEverObjectiveId == null && entry.ThisRunProfileLink == null))
            {
                SetMirroredCompletion(entry, currentColumn: false, value: value);
                return;
            }
            var linked = lifetimeRecords[LifetimeRecordId(entry)];
            if (!value && HistoricalMilestone(entry) is Entry milestone)
            {
                var records = entries.Where(target => target.CounterId == milestone.CounterId && target.Threshold >= milestone.Threshold)
                    .SelectMany(target => lifetimeRecords[target.Id]).Distinct().ToArray();
                int count = CountFor(milestone.CounterId);
                int next = Math.Min(count, milestone.Threshold - 1);
                ApplyHistoricalCorrection(entry, () => SetCount(milestone.CounterId, next, clearHistory: records),
                    next == count ? null : Format("{0}: {1} → {2}.", T(milestone.CounterLabel ?? "Counter"), count, next));
                return;
            }
            if (!value && HistoricalRewardDungeon(entry) is Entry dungeon)
            {
                int floor = FloorFor(dungeon);
                int next = Math.Min(floor, entry.EarnedAtFloor - 1);
                // This award and the clear share their historical record.
                ApplyHistoricalCorrection(entry, () => SetFloor(dungeon, next, clearHistory: linked.ToArray()),
                    next == floor ? null : Format("{0}: floor {1} → {2}.", RecordTitle(dungeon), floor, next));
                return;
            }
            if (!value && linked.Any(IsCurrent)) return;
            var changed = new List<string>();
            foreach (var member in linked.Where(member => member.TrackEver))
                if (value ? completed.Add(member.Id) : completed.Remove(member.Id))
                    changed.Add(member.Id);
            // Once a specific objective is known, it replaces the manual unlock confirmation.
            bool replacedManualUnlock = value && entry.UnlocksEverObjectiveId != null &&
                completed.Remove(entry.UnlocksEverObjectiveId);
            if ((changed.Count == 0 && !replacedManualUnlock) || SaveProgress()) return;
            if (value) completed.ExceptWith(changed);
            else completed.UnionWith(changed);
            if (replacedManualUnlock) completed.Add(entry.UnlocksEverObjectiveId);
        }

        private bool CanEditLifetimeRecord(Entry entry) =>
            LinkedCheckboxUpdatesPaused || !IsUnlockedByEverRecord(entry) &&
            ((IsIndependentSimpleObjective(entry) && entry.ThisRunProfileLink == null) || HasMirroredCompletion(entry) ||
                HistoricalMilestone(entry) != null || HistoricalRewardDungeon(entry) != null ||
                !lifetimeRecords[LifetimeRecordId(entry)].Any(IsCurrent));

        private Entry HistoricalMilestone(Entry entry)
        {
            if (entry.EarnedAtMilestoneId != null) return byId[entry.EarnedAtMilestoneId];
            return entry.CounterId != null && entry.Threshold > 0 ? entry : null;
        }

        private Entry HistoricalRewardDungeon(Entry entry) =>
            !ShowsCurrentRecord(entry) && !entry.IsFloorPrerequisite && entry.EarnedAtDungeonId != null &&
                entry.EarnedAtFloor == byId[entry.EarnedAtDungeonId].MaxFloor ? byId[entry.EarnedAtDungeonId] : null;

        private static bool ShowsCurrentRecord(Entry entry) =>
            entry.TrackCurrentPlaythrough && !entry.IsCondition;

        private (string[] Ever, string[] Current) ClearRecords(Entry[] records) => records == null
            ? (Array.Empty<string>(), Array.Empty<string>())
            : (records.Where(row => completed.Remove(row.Id)).Select(row => row.Id).ToArray(),
                records.Where(row => completedThisPlaythrough.Remove(row.Id)).Select(row => row.Id).ToArray());

        private void RestoreRecords((string[] Ever, string[] Current) records)
        {
            completed.UnionWith(records.Ever);
            completedThisPlaythrough.UnionWith(records.Current);
        }

        private string RecordTitle(Entry entry) => T(entry.Title);

        private void ApplyHistoricalCorrection(Entry selected, Func<bool> apply, string adjustment)
        {
            var everBefore = entries.Where(IsEver).ToArray();
            var currentBefore = entries.Where(row => ShowsCurrentRecord(row) && IsCurrent(row)).ToArray();
            if (!apply()) return;

            var everRemoved = everBefore.Where(row => !IsEver(row)).ToArray();
            var currentRemoved = currentBefore.Where(row => !IsCurrent(row)).Select(RecordTitle).ToArray();
            int marks = everRemoved.Length + currentRemoved.Length;
            if (marks == 0 && adjustment == null) return;
            var consequences = everRemoved.Where(row => row != selected)
                .Select(row => Format("{0} (Ever) - Cleared", RecordTitle(row)))
                .Concat(currentRemoved.Select(name => Format("{0} (This run) - Cleared", name)))
                .Concat(adjustment == null ? Array.Empty<string>() : new[] { adjustment }).ToArray();
            var directChange = new[] { Format("You cleared Ever for {0}.", RecordTitle(selected)) };
            correctionDetails = consequences.Length == 0 ? directChange : directChange
                .Concat(new[] { T("Automatic changes") })
                .Concat(consequences.Select(change => "  • " + change)).ToArray();
            correctionLog.Enqueue(correctionDetails);
            if (correctionLog.Count > 25) correctionLog.Dequeue();
            correctionText = string.Join(" ", new[]
            {
                everRemoved.Length == 0 ? null : Format("Ever cleared: {0}.", string.Join(", ", everRemoved.Select(RecordTitle))),
                currentRemoved.Length == 0 ? null : Format("This run cleared: {0}.", string.Join(", ", currentRemoved)),
                adjustment
            }.Where(text => text != null));
            correctionSummary = Format("Marks cleared: {0}.", marks);
            CorrectionStatusChanged?.Invoke();
        }

        private Control BuildCorrectionStatus()
        {
            var status = new Panel { Dock = DockStyle.Bottom, Height = 0, Padding = new Padding(8, 2, 8, 2) };
            var text = new Label
            {
                Dock = DockStyle.Fill, UseMnemonic = false, AutoEllipsis = true,
                AccessibleRole = AccessibleRole.StatusBar
            };
            Localize(() => text.AccessibleName = T("Progress correction"));
            var details = new LinkLabel
            {
                Dock = DockStyle.Right, AutoSize = true, Padding = new Padding(6, 0, 0, 0),
                UseMnemonic = false, TextAlign = ContentAlignment.BottomRight, LinkBehavior = LinkBehavior.HoverUnderline
            };
            var log = new LinkLabel
            {
                Dock = DockStyle.Right, AutoSize = true, Padding = new Padding(6, 0, 0, 0),
                UseMnemonic = false, TextAlign = ContentAlignment.BottomRight, LinkBehavior = LinkBehavior.HoverUnderline
            };
            ApplyPalette(() =>
            {
                status.BackColor = palette.Background;
                text.ForeColor = palette.Text;
                details.LinkColor = details.ActiveLinkColor = log.LinkColor = log.ActiveLinkColor = palette.Link;
            });
            int measuredWidth = -1;
            void RefreshStatus()
            {
                measuredWidth = status.ClientSize.Width;
                bool hasLog = correctionLog.Count > 0;
                log.Visible = hasLog;
                if (correctionText == null && !hasLog)
                {
                    details.Hide();
                    text.Text = "";
                    status.Height = 0;
                    return;
                }

                const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
                int MeasureHeight(string message, int width) => string.IsNullOrEmpty(message) ? 0 :
                    TextRenderer.MeasureText(message, text.Font, new Size(Math.Max(1, width), int.MaxValue), flags).Height;
                int lineHeight = MeasureHeight("Ag", int.MaxValue);
                int maxTextHeight = lineHeight + text.Font.Height;
                Size logSize = hasLog ? log.GetPreferredSize(Size.Empty) : Size.Empty;
                int available = measuredWidth - status.Padding.Horizontal - logSize.Width;
                int textHeight = MeasureHeight(correctionText, available);
                bool showDetails = textHeight > maxTextHeight;
                details.Visible = showDetails;
                text.Text = showDetails ? correctionSummary : correctionText ?? "";
                Size detailsSize = showDetails ? details.GetPreferredSize(Size.Empty) : Size.Empty;
                if (showDetails) textHeight = MeasureHeight(text.Text, available - detailsSize.Width);
                status.Height = status.Padding.Vertical + Math.Max(Math.Min(textHeight, maxTextHeight),
                    Math.Max(logSize.Height, detailsSize.Height));
            }
            Localize(() =>
            {
                details.Text = T("Details…");
                log.Text = T("Log…");
                RefreshStatus();
            });
            details.LinkClicked += (sender, args) =>
                ShowCorrectionReport(T("Progress correction"), string.Join(Environment.NewLine, correctionDetails));
            log.LinkClicked += (sender, args) =>
                ShowCorrectionReport(T("Correction log"), string.Join(Environment.NewLine + Environment.NewLine,
                    correctionLog.Reverse().Select(record => string.Join(Environment.NewLine, record))));
            CorrectionStatusChanged += RefreshStatus;
            status.SizeChanged += (sender, args) =>
            {
                if (status.ClientSize.Width != measuredWidth) RefreshStatus();
            };
            status.FontChanged += (sender, args) => RefreshStatus();
            status.Controls.Add(text);
            status.Controls.Add(details);
            status.Controls.Add(log);
            RefreshStatus();
            return status;
        }

        private void ShowCorrectionReport(string title, string message) => ShowProgressDialog(title, message);

        private DialogResult ShowProgressDialog(string title, string message, string confirm = null)
        {
            using (var dialog = new CaptionDialog
            {
                Text = title, StartPosition = FormStartPosition.CenterParent,
                Font = Font,
                FormBorderStyle = confirm == null ? FormBorderStyle.Sizable : FormBorderStyle.FixedSingle,
                ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = confirm == null,
                BodySize = confirm == null ? new Size(480, 250) : new Size(410, 145),
                MinimumSize = new Size(320, 180), BackColor = palette.Background
            })
            {
                dialog.Body.Padding = new Padding(12);
                dialog.SetCaptionLabels(T);
                dialog.SetCaptionTheme(palette.Dark);
                var report = new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                    BackColor = palette.Input, ForeColor = palette.Text, Text = message
                };
                var footer = new Panel { Dock = DockStyle.Bottom, Height = 38, Padding = new Padding(0, 8, 0, 0) };
                var done = new Form1.SingleClickButton
                {
                    Text = T(confirm == null ? "Done" : "Cancel"), Dock = DockStyle.Right,
                    DialogResult = confirm == null ? DialogResult.OK : DialogResult.Cancel
                };
                StyleProgressButton(done, palette);
                footer.Controls.Add(done);
                if (confirm != null)
                {
                    var accept = new Form1.SingleClickButton
                    {
                        Text = confirm, Dock = DockStyle.Right, DialogResult = DialogResult.OK
                    };
                    StyleProgressButton(accept, palette);
                    footer.Controls.Add(accept);
                }
                dialog.Body.Controls.Add(report);
                dialog.Body.Controls.Add(footer);
                dialog.AcceptButton = dialog.CancelButton = done;
                dialog.ActiveControl = done;
                return dialog.ShowDialog(TopLevelControl ?? this);
            }
        }

        private bool IsIndependentSimpleObjective(Entry entry) =>
            entry.MaxFloor == 0 && entry.CounterId == null && entry.EarnedAtMilestoneId == null &&
            entry.EarnedAtDungeonId == null && !choiceOwners.ContainsKey(entry.Id);

        private bool HasObjectivePrerequisite(Entry entry) =>
            entry.PrerequisiteObjectiveId != null || dependentObjectives.Contains(entry.Id);

        private IEnumerable<Entry> PrerequisitesOf(Entry entry)
        {
            for (string id = entry.PrerequisiteObjectiveId; id != null;)
            {
                var prerequisite = byId[id];
                yield return prerequisite;
                id = prerequisite.PrerequisiteObjectiveId;
            }
        }

        private void SetPrerequisiteCompletion(Entry entry, bool currentColumn, bool value)
        {
            var affected = new List<Entry> { entry };
            if (value) affected.AddRange(PrerequisitesOf(entry));
            else
                for (int i = 0; i < affected.Count; i++)
                    affected.AddRange(dependentObjectives[affected[i].Id]);

            var previous = new List<(string Id, bool Ever, bool Current)>();
            foreach (var objective in affected)
            {
                string id = objective.Id;
                bool oldEver = completed.Contains(id);
                bool oldCurrent = completedThisPlaythrough.Contains(id);
                bool ever = (currentColumn && !value) ? oldEver : value && objective.TrackEver;
                bool current = value && (currentColumn || oldCurrent) && objective.TrackCurrentPlaythrough;
                if (oldEver == ever && oldCurrent == current) continue;
                previous.Add((id, oldEver, oldCurrent));
                SetState(id, ever, current);
            }
            if (previous.Count == 0 || SaveProgress()) return;
            foreach (var state in previous) SetState(state.Id, state.Ever, state.Current);

            void SetState(string id, bool ever, bool current)
            {
                if (ever) completed.Add(id); else completed.Remove(id);
                if (current) completedThisPlaythrough.Add(id); else completedThisPlaythrough.Remove(id);
            }
        }

        private bool HasMirroredCompletion(Entry entry) =>
            lifetimeRecords[LifetimeRecordId(entry)].Any(member => member.MirrorsObjectiveId != null);

        private void SetMirroredCompletion(Entry entry, bool currentColumn, bool value)
        {
            var linked = lifetimeRecords[LifetimeRecordId(entry)];
            bool wasEver = completed.Contains(entry.Id);
            bool wasCurrent = completedThisPlaythrough.Contains(entry.Id);
            bool ever = currentColumn ? wasEver || value : value;
            bool current = currentColumn ? value : wasCurrent && value;
            if (ever == wasEver && current == wasCurrent) return;

            void SetGroup(bool everValue, bool currentValue)
            {
                var ids = linked.Select(member => member.Id);
                if (everValue) completed.UnionWith(ids);
                else completed.ExceptWith(ids);
                if (currentValue) completedThisPlaythrough.UnionWith(ids);
                else completedThisPlaythrough.ExceptWith(ids);
            }

            SetGroup(ever, current);
            if (!SaveProgress()) SetGroup(wasEver, wasCurrent);
        }

        private void SetMilestoneReward(Entry reward, bool current)
        {
            Entry milestone = byId[reward.EarnedAtMilestoneId];
            int count = CountFor(milestone.CounterId);
            int next = current ? Math.Max(count, milestone.Threshold) : Math.Min(count, milestone.Threshold - 1);
            SetCount(milestone.CounterId, next, reward.Id);
        }

        private bool SetCount(string id, int value, string rewardId = null, Entry[] clearHistory = null)
        {
            value = LimitCount(id, value);
            int previous = CountFor(id);
            bool removedManualMark = rewardId != null && completedThisPlaythrough.Remove(rewardId);
            if (value == previous && !removedManualMark && clearHistory == null) return true;
            counters[id] = value;
            var added = new List<string>();
            foreach (var entry in entries)
                if (entry.TrackEver && ((entry.CounterId == id && entry.Threshold <= value) || IsEarnedAtMilestone(entry))
                    && completed.Add(entry.Id))
                    added.Add(entry.Id);
            var removedHistory = ClearRecords(clearHistory);
            if (SaveProgress()) return true;
            RestoreRecords(removedHistory);
            counters[id] = previous;
            if (removedManualMark) completedThisPlaythrough.Add(rewardId);
            completed.ExceptWith(added);
            return false;
        }

        public GameProgressForm(string definitionPath, string progressPath, Func<string, string> translate = null, bool dark = false)
            : this(definitionPath, progressPath, translate, dark, null)
        {
        }

        internal GameProgressForm(string definitionPath, string progressPath, Func<string, string> translate,
            bool dark, ProfileFonts interfaceFonts, bool pauseLinkedCheckboxUpdates = false)
            : this(ReadDefinition(File.ReadAllText(definitionPath), definitionPath,
                new JavaScriptSerializer { MaxJsonLength = int.MaxValue }),
                Path.GetFileName(Path.GetDirectoryName(definitionPath)), progressPath, translate, dark,
                interfaceFonts: interfaceFonts, pauseLinkedCheckboxUpdates: pauseLinkedCheckboxUpdates)
        {
        }

        private GameProgressForm((List<GameProgressTab> Tabs, List<Entry> Entries) definition, string profileTitle, string progressPath,
            Func<string, string> translate, bool dark, ProgressState previewState = null, ProfileFonts interfaceFonts = null,
            bool pauseLinkedCheckboxUpdates = false)
        {
            this.savePath = progressPath;
            this.translate = translate ?? (text => text);
            palette = new ProgressPalette(dark);
            this.interfaceFonts = interfaceFonts ?? ProfileFonts.Default;
            if (this.interfaceFonts != ProfileFonts.Default) Font = this.interfaceFonts.Get(DefaultFont.SizeInPoints);
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            entries = definition.Entries;
            counterLimits = entries.Where(entry => !string.IsNullOrEmpty(entry.CounterId))
                .GroupBy(entry => entry.CounterId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => Math.Max(1, group.Max(entry => entry.Threshold)), StringComparer.Ordinal);
            if (definition.Tabs != null)
                foreach (var counter in definition.Tabs.SelectMany(tab => tab.Sections).Select(section => section.Counter).Where(counter => counter != null))
                {
                    counterLimits.TryGetValue(counter.Id, out int highestThreshold);
                    counterLimits[counter.Id] = Math.Max(highestThreshold,
                        Math.Max(counter.Target, counter.Ticks.DefaultIfEmpty().Max()));
                }
            routeEndings = entries.Where(IsRouteEnding).ToList();
            campaignClearContributors = entries.Where(entry => entry.CampaignClearContribution > 0).ToList();
            var state = previewState ?? (File.Exists(progressPath)
                ? serializer.Deserialize<ProgressState>(File.ReadAllText(progressPath))
                : null);
            completed = new HashSet<string>(state?.Completed ?? new List<string>(), StringComparer.Ordinal);
            completedThisPlaythrough = new HashSet<string>(state?.CompletedThisPlaythrough ?? new List<string>(), StringComparer.Ordinal);
            var checkboxGroups = entries.Where(entry => entry.IsCheckboxGroup).ToList();
            var savedEverGroups = new HashSet<string>(state?.CheckboxGroupsEver ?? new List<string>(), StringComparer.Ordinal);
            var savedRunGroups = new HashSet<string>(state?.CheckboxGroupsThisPlaythrough ?? new List<string>(), StringComparer.Ordinal);
            checkboxGroupsEver = new HashSet<string>(StringComparer.Ordinal);
            checkboxGroupsThisPlaythrough = new HashSet<string>(StringComparer.Ordinal);
            foreach (var group in checkboxGroups)
            {
                // A previously standalone summary may already have a saved mark.
                bool recordedEver = completed.Remove(group.Id);
                bool recordedRun = completedThisPlaythrough.Remove(group.Id);
                if (group.TrackEver && (recordedEver || savedEverGroups.Contains(group.Id))) checkboxGroupsEver.Add(group.Id);
                if (group.TrackCurrentPlaythrough && (recordedRun || savedRunGroups.Contains(group.Id)))
                    checkboxGroupsThisPlaythrough.Add(group.Id);
            }
            checkboxGroupsByMember = checkboxGroups.SelectMany(group => group.CheckboxGroupMembers
                .Select(id => (Member: id, Group: group))).ToLookup(link => link.Member, link => link.Group, StringComparer.Ordinal);
            completed.UnionWith(completedThisPlaythrough);
            completed.ExceptWith(entries.Where(entry => !entry.TrackEver).Select(entry => entry.Id));
            // Bring forward Ever from builds that still tracked run marks for these rows.
            completedThisPlaythrough.ExceptWith(entries
                .Where(entry => !entry.TrackCurrentPlaythrough)
                .Select(entry => entry.Id));
            byId = entries.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
            numberLinks = entries.SelectMany(entry => entry.CounterLinks.Select(link => (Source: entry, Link: link)))
                .ToLookup(pair => pair.Link.CounterId, StringComparer.Ordinal);
            objectiveNumbers = state?.ObjectiveNumbers ?? new Dictionary<string, int>(StringComparer.Ordinal);
            lifetimeRecords = entries.ToLookup(LifetimeRecordId, StringComparer.Ordinal);
            dependentObjectives = entries.Where(entry => entry.PrerequisiteObjectiveId != null)
                .ToLookup(entry => entry.PrerequisiteObjectiveId, StringComparer.Ordinal);
            everUnlockers = entries.Where(entry => entry.UnlocksEverObjectiveId != null)
                .ToLookup(entry => entry.UnlocksEverObjectiveId, StringComparer.Ordinal);
            floorRewards = entries.Where(entry => !string.IsNullOrEmpty(entry.EarnedAtDungeonId))
                .ToLookup(entry => entry.EarnedAtDungeonId, StringComparer.Ordinal);
            choiceOwners = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (var dungeon in entries.Where(entry => entry.FloorChoice != null))
                foreach (var option in dungeon.FloorChoice.Options)
                    choiceOwners.Add(option.Id, dungeon);
            floors = state?.Floors ?? new Dictionary<string, int>();
            manualAcquisitionSources = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var reward in entries.Where(entry => entry.IsFloorPrerequisite && completedThisPlaythrough.Contains(entry.Id)))
            {
                var sources = ManualFloorSources(reward);
                string recorded = null;
                state?.ManualAcquisitionSources?.TryGetValue(reward.Id, out recorded);
                manualAcquisitionSources[reward.Id] =
                    sources.FirstOrDefault(source => string.Equals(source, recorded, StringComparison.OrdinalIgnoreCase)) ?? sources[0];
            }
            // Older saves could mark a floor reward manually before the link existed.
            foreach (var group in floorRewards)
                foreach (var reward in group)
                    if (!reward.IsFloorPrerequisite && completedThisPlaythrough.Remove(reward.Id))
                        floors[group.Key] = Math.Max(FloorFor(byId[group.Key]), reward.EarnedAtFloor);
            foreach (var entry in entries.Where(e => e.MaxFloor > 0))
            {
                // A clear saved before floor tracking implies the last floor.
                int floor = completedThisPlaythrough.Contains(entry.Id) ? entry.MaxFloor : FloorFor(entry);
                floors[entry.Id] = Math.Max(0, Math.Min(entry.MaxFloor, floor));
                if (floors[entry.Id] == entry.MaxFloor)
                {
                    completedThisPlaythrough.Add(entry.Id);
                    if (entry.TrackEver) completed.Add(entry.Id);
                }
            }
            foreach (var dungeon in entries.Where(entry => entry.FloorChoice != null))
            {
                var choice = dungeon.FloorChoice;
                var marked = choice.Options.Where(option => completedThisPlaythrough.Contains(option.Id)).ToList();
                if (marked.Count != 1 || FloorFor(dungeon) < choice.Floor)
                    completedThisPlaythrough.ExceptWith(marked.Select(option => option.Id));
            }
            foreach (var action in entries.Where(entry => entry.RequiresChoiceId != null))
                if (!completedThisPlaythrough.Contains(action.RequiresChoiceId))
                    completedThisPlaythrough.Remove(action.Id);
            counters = state?.Counters ?? new Dictionary<string, int>();
            if (!counters.ContainsKey("zoo")) counters["zoo"] = Math.Max(0, state?.ZooAnimalsSent ?? 0);
            foreach (var reward in entries.Where(entry => entry.EarnedAtMilestoneId != null))
            {
                if (!completedThisPlaythrough.Remove(reward.Id)) continue;
                var milestone = byId[reward.EarnedAtMilestoneId];
                counters[milestone.CounterId] = Math.Max(CountFor(milestone.CounterId), milestone.Threshold);
            }
            foreach (var entry in entries)
                if (entry.TrackEver && (IsCurrentWithoutGroup(entry) || IsEarnedAtFloor(entry))) completed.Add(entry.Id);
            NormalizeLinkedCheckboxRecords();
            if (pauseLinkedCheckboxUpdates)
            {
                independentCurrent = new HashSet<string>(state?.IndependentCurrent ??
                    entries.Where(IsCurrent).Select(entry => entry.Id), StringComparer.Ordinal);
                independentEver = new HashSet<string>(state?.IndependentEver ??
                    entries.Where(IsEver).Select(entry => entry.Id), StringComparer.Ordinal);
            }
            recordedCampaignClears = Math.Max(0, state?.RecordedCampaignClears ?? 0);
            setupOrder = GameProgressLayout.SetupOrder(entries.Where(entry => entry.SetupOptions != null)
                .ToDictionary(entry => entry.Id, entry => entry.SetupBlockedBy, StringComparer.Ordinal))
                .Select(id => byId[id]).ToList();
            setupSelections = EligibleSetupSelections(state?.SetupSelections ?? new Dictionary<string, string>());
            floatingAlwaysOnTop = TopMost = state?.AlwaysOnTop ?? false;
            compactView = state?.CompactView ?? false;

            Localize(() => Text = T("Game Progress") + " — " + profileTitle);
            Localize(() => SetCaptionLabels(T));
            SetCaptionTheme(palette.Dark);
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = true;
            MaximizeBox = true;
            ShowInTaskbar = savePath != null;
            MinimumSize = new Size(SizeFromClientSize(new Size(MinimumProgressWidth, 0)).Width, MinimumProgressHeight);
            Size = new Size(440, 720);
            BuildProgressTabs(definition.Tabs);
        }

        private void NormalizeLinkedCheckboxRecords()
        {
            foreach (var entry in entries.Where(entry => entry.ThisRunProfileLink != null && entry.TrackEver &&
                completedThisPlaythrough.Contains(entry.Id)))
                completed.Add(entry.Id);

            foreach (var group in everUnlockers)
                if (group.Any(entry => completed.Contains(entry.Id)))
                    completed.Remove(group.Key);

            foreach (var group in lifetimeRecords)
            {
                if (group.Any(entry => completed.Contains(entry.Id)))
                    completed.UnionWith(group.Where(entry => entry.TrackEver).Select(entry => entry.Id));
                if (group.Any(entry => entry.MirrorsObjectiveId != null) && group.Any(IsCurrent))
                    completedThisPlaythrough.UnionWith(group.Select(entry => entry.Id));
            }
            foreach (var objective in entries.Where(entry => entry.PrerequisiteObjectiveId != null))
            {
                bool current = completedThisPlaythrough.Contains(objective.Id);
                if (!current && !IsEver(objective)) continue;
                foreach (var prerequisite in PrerequisitesOf(objective))
                {
                    if (prerequisite.TrackEver) completed.Add(prerequisite.Id);
                    if (current) completedThisPlaythrough.Add(prerequisite.Id);
                }
            }
        }

        internal static GameProgressDefinition ValidateDefinition(string json, string path)
        {
            var definition = GameProgressDefinition.Read(json, new JavaScriptSerializer { MaxJsonLength = int.MaxValue });
            PrepareDefinition(definition, path);
            return definition;
        }

        private static (List<GameProgressTab> Tabs, List<Entry> Entries) ReadDefinition(string json, string path, JavaScriptSerializer serializer)
            => PrepareDefinition(GameProgressDefinition.Read(json, serializer), path);

        internal static GameProgressForm CreatePreviewView(string json, GameProgressForm previous, bool preserveProgress)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var definition = ReadDefinition(json, "Game Progress preview", serializer);
            var state = previous == null ? null : preserveProgress
                ? previous.CaptureProgressState(previous.EligibleSetupSelections(previous.setupSelections))
                : new ProgressState { CompactView = previous.compactView };
            var preview = new GameProgressForm(definition, "Preview", null, null, false, state);
            if (previous != null && preserveProgress)
            {
                preview.correctionText = previous.correctionText;
                preview.correctionSummary = previous.correctionSummary;
                preview.correctionDetails = previous.correctionDetails;
                foreach (var record in previous.correctionLog) preview.correctionLog.Enqueue(record);
                preview.CorrectionStatusChanged?.Invoke();
            }
            return preview;
        }

        internal string SelectedPreviewTab => Controls.OfType<FlatProgressTabs>().First().SelectedTab?.Tag as string;
        protected override bool ShowWithoutActivation => savePath == null || showingAfterAnchorDetach;

        internal void ShowAfterAnchorDetach()
        {
            showingAfterAnchorDetach = true;
            try { Show(); }
            finally { showingAfterAnchorDetach = false; }
        }

        internal void SetAnchorEmbedded(bool embedded)
        {
            if (anchorEmbedded == embedded) return;
            openProgressDropDown?.CloseMenu();
            bool minimizedBeforeDocking = embedded && WindowState == FormWindowState.Minimized;
            Hide();
            WindowState = FormWindowState.Normal;
            // A hidden form only updates its managed state. Recreate the native
            // window before reparenting so it cannot carry WS_MINIMIZE into the dock.
            if (minimizedBeforeDocking && IsHandleCreated) RecreateHandle();
            if (embedded) TopMost = false;
            anchorEmbedded = embedded;
            TopLevel = !embedded;
            ShowInTaskbar = !embedded && savePath != null;
            FormBorderStyle = embedded ? FormBorderStyle.None : FormBorderStyle.Sizable;
            Dock = embedded ? DockStyle.Fill : DockStyle.None;
            MinimumSize = embedded ? Size.Empty :
                new Size(SizeFromClientSize(new Size(MinimumProgressWidth, 0)).Width, MinimumProgressHeight);
            if (!embedded) TopMost = floatingAlwaysOnTop;
            AnchorEmbeddingChanged?.Invoke();
        }

        internal Control CreateAnchorDragHandle()
        {
            var grip = new Panel
            {
                Dock = DockStyle.Top, Height = LogicalToDeviceUnits(18), Cursor = Cursors.SizeAll,
                TabStop = false, Margin = Padding.Empty
            };
            ApplyPalette(() => { grip.BackColor = palette.Header; grip.Invalidate(); });
            Localize(() => grip.AccessibleName = T("Drag Game Progress"));
            grip.Paint += (sender, args) =>
            {
                using (var ink = new SolidBrush(palette.Muted))
                {
                    int x = grip.ClientSize.Width / 2 - 5;
                    int y = grip.ClientSize.Height / 2 - 3;
                    for (int row = 0; row < 2; row++)
                        for (int column = 0; column < 3; column++)
                            args.Graphics.FillEllipse(ink, x + column * 4, y + row * 4, 2, 2);
                }
            };
            Controls.Add(grip);
            return grip;
        }

        internal bool NeedsAnchorInputFocus(Control control) => control is TextBoxBase || control is ProgressDropDownButton;

        internal void CloseAnchorPopup() => openProgressDropDown?.CloseMenu();

        internal void PrepareAnchorRepaint()
        {
            PerformLayout();
            var tab = Controls.OfType<FlatProgressTabs>().FirstOrDefault()?.SelectedTab;
            var page = tab?.Controls.OfType<BufferedProgressPage>().FirstOrDefault();
            page?.FinishScrollLayout();
        }

        internal void SelectPreviewTab(string id)
        {
            Controls.OfType<FlatProgressTabs>().First().SelectTab(id);
        }

        internal void RevealPreviewSection(string id)
        {
            if (id == null) return;
            var tab = Controls.OfType<FlatProgressTabs>().First().SelectedTab;
            var viewport = tab?.Controls.OfType<BufferedProgressPage>().FirstOrDefault();
            var stack = viewport?.Controls.OfType<TableLayoutPanel>().FirstOrDefault();
            var heading = stack?.Controls.Cast<Control>().FirstOrDefault(control => Equals(control.Tag, id));
            if (heading == null || !viewport.AutoScroll) return;
            // The stack's position already includes the current scroll displacement.
            int offset = heading.Top + stack.Top - viewport.AutoScrollPosition.Y - viewport.Padding.Top;
            viewport.AutoScrollPosition = new Point(0, Math.Max(0, offset));
        }

        private static (List<GameProgressTab> Tabs, List<Entry> Entries) PrepareDefinition(GameProgressDefinition definition, string path)
        {
            definition.ValidateLayout();
            var rows = new List<Entry>();
            var authored = definition.Tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives)
                .ToDictionary(objective => objective.Id, StringComparer.Ordinal);
            var choiceRewards = new HashSet<string>(authored.Values.Where(row => row.ExclusiveReward != null)
                .SelectMany(row => row.ExclusiveReward.RewardIds), StringComparer.Ordinal);
            foreach (var section in definition.Tabs.SelectMany(tab => tab.Sections))
            {
                rows.AddRange(section.Objectives.Select(objective => new Entry
                {
                    Id = objective.Id, Phase = section.Id, IsCondition = objective.IsInformation,
                    Title = objective.Title, CompactTitle = objective.CompactTitle, Description = objective.Description,
                    SetupOptions = objective.SetupOptions?.Select(option => new SetupOption
                    {
                        Id = option.Id, Title = option.Title, RequiresEverId = option.RequiresEverId,
                        RequiredCounterId = option.RequiredCounterId, CounterMinimum = option.CounterMinimum
                    }).ToArray(),
                    SetupBlockedBy = objective.SetupBlockedBy,
                    Source = objective.Source, Acquisition = objective.Acquisition,
                    Badges = objective.Badges, Warning = objective.Warning,
                    Indented = objective.Indented,
                    MirrorsObjectiveId = objective.MirrorsObjectiveId,
                    UnlocksEverObjectiveId = objective.UnlocksEverObjectiveId,
                    PrerequisiteObjectiveId = choiceRewards.Contains(objective.PrerequisiteObjectiveId) ? null : objective.PrerequisiteObjectiveId,
                    RequiresChoiceId = choiceRewards.Contains(objective.PrerequisiteObjectiveId) ? objective.PrerequisiteObjectiveId : null,
                    CheckboxBesideTitle = section.CheckboxBesideTitle(objective),
                    MaxFloor = objective.ProgressMaximum, RewardFloors = objective.ProgressTicks,
                    FloorRecruitments = objective.FloorRecruitments,
                    ThisRunProfileLink = objective.ThisRunProfileLink,
                    FloorChoice = objective.ExclusiveReward == null ? null : new FloorChoice
                    {
                        Floor = objective.ExclusiveReward.Floor,
                        Options = objective.ExclusiveReward.RewardIds.Select(id =>
                        {
                            objective.ExclusiveReward.OptionLabels.TryGetValue(id, out string label);
                            objective.ExclusiveReward.MenuOnlyOptions.TryGetValue(id, out var standalone);
                            return new FloorChoiceOption
                            {
                                Id = id, Title = standalone?.Title ?? label ?? authored[id].Title,
                                HideEverSuffix = standalone?.HideEverSuffix == true,
                                Links = objective.ExclusiveReward.LinksFor(id).ToArray()
                            };
                        }).ToArray()
                    },
                    CounterId = objective.Threshold > 0 ? section.Counter.Id : null, Threshold = objective.Threshold,
                    CounterLabel = section.Counter?.Label,
                    EarnedAtMilestoneId = objective.EarnedAtMilestoneId,
                    CountsTowardCampaignMinimum = objective.CountsTowardCampaignMinimum,
                    CampaignClearContribution = objective.CampaignClearContribution,
                    IsNumber = objective.IsNumber, CounterLinks = objective.CounterLinks,
                    OptionalNumber = objective.OptionalNumber,
                    EarnedAtDungeonId = objective.EarnedAtDungeonId, EarnedAtFloor = objective.EarnedAtFloor,
                    IsFloorPrerequisite = objective.TrackCurrentPlaythrough && objective.EarnedAtDungeonId != null &&
                        objective.ManualSources.Length > 0,
                    ManualSources = objective.ManualSources,
                    TrackEver = objective.TrackEver, TrackCurrentPlaythrough = objective.TrackCurrentPlaythrough,
                    CheckboxGroupMembers = objective.CheckboxGroupMembers ?? Array.Empty<string>(),
                    ExcludeFromHeaderCounts = objective.ExcludeFromHeaderCounts || GameProgressLayout.HasCheckboxGroup(objective)
                }));
            }
            ValidateEntries(rows, path);
            var automaticFloors = rows.Where(entry => entry.EarnedAtDungeonId != null)
                .ToLookup(entry => entry.EarnedAtDungeonId, entry => entry.EarnedAtFloor, StringComparer.Ordinal);
            foreach (var dungeon in rows.Where(entry => entry.MaxFloor > 0))
            {
                var rewardFloors = (dungeon.RewardFloors ?? Array.Empty<int>()).Union(automaticFloors[dungeon.Id])
                    .Union(dungeon.FloorRecruitments.Select(recruitment => recruitment.Floor));
                if (dungeon.FloorChoice != null) rewardFloors = rewardFloors.Append(dungeon.FloorChoice.Floor);
                dungeon.RewardFloors = rewardFloors.Distinct().OrderBy(floor => floor).ToArray();
            }
            return (definition.Tabs, rows);
        }

        private sealed class AnchoredResetTip : Form
        {
            private readonly Label caption = new Label
            {
                Dock = DockStyle.Fill, UseMnemonic = false, Padding = new Padding(6, 4, 6, 4)
            };

            public AnchoredResetTip()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                Font = SystemFonts.StatusFont;
                Padding = new Padding(1);
                Controls.Add(caption);
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    const int toolWindow = 0x80, noActivate = 0x08000000;
                    var parameters = base.CreateParams;
                    parameters.ExStyle |= toolWindow | noActivate;
                    return parameters;
                }
            }

            public void ShowAbove(Control anchor, string text, bool dark)
            {
                caption.Text = text;
                caption.BackColor = dark ? Color.FromArgb(34, 39, 46) : SystemColors.Info;
                caption.ForeColor = dark ? Color.FromArgb(229, 235, 243) : SystemColors.InfoText;
                BackColor = dark ? Color.FromArgb(74, 84, 98) : SystemColors.InfoText;
                var area = Screen.FromControl(anchor).WorkingArea;
                var inset = caption.Padding.Size + Padding.Size;
                int width = Math.Max(1, Math.Min(area.Width - inset.Width, LogicalToDeviceUnits(340)));
                var size = TextRenderer.MeasureText(text, Font, new Size(width, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                ClientSize = new Size(Math.Min(size.Width, width) + inset.Width, size.Height + inset.Height);
                var button = anchor.RectangleToScreen(anchor.ClientRectangle);
                Location = new Point(Math.Max(area.Left, Math.Min(button.Left, area.Right - Width)),
                    Math.Max(area.Top, button.Top - Height - 4));
                if (!Visible) Show(anchor.TopLevelControl);
            }
        }

        private void BuildProgressTabs(List<GameProgressTab> layout)
        {
            var tabs = new FlatProgressTabs { Dock = DockStyle.Fill };
            ApplyPalette(() =>
            {
                BackColor = palette.Background;
                ForeColor = palette.Text;
                tabs.SetPalette(palette);
            });
            Localize(() => tabs.SetArrowLabels(T("Scroll tabs left"), T("Scroll tabs right")));
            Controls.Add(tabs);
            Controls.Add(BuildCorrectionStatus());
            var footer = new Panel { Dock = DockStyle.Bottom, Padding = new Padding(8, 4, 8, 4) };
            ApplyPalette(() => footer.BackColor = palette.Background);
            var reset = new Form1.SingleClickButton { SingleLineCaption = true };
            ButtonBase rightAction;
            ButtonBase embeddedClose = null;
            ApplyPalette(() => StyleProgressButton(reset, palette));
            const int resetTipDuration = 12000;
            var resetTip = new ThemeToolTip { ShowAlways = true, AutoPopDelay = resetTipDuration };
            var dismissResetTip = new Timer { Interval = resetTipDuration };
            AnchoredResetTip anchoredResetTip = null;
            void HideAnchoredResetTip()
            {
                dismissResetTip.Stop();
                anchoredResetTip?.Hide();
            }
            dismissResetTip.Tick += (sender, args) => HideAnchoredResetTip();
            ApplyPalette(() =>
            {
                resetTip.SetDarkPalette(palette.Dark);
                HideAnchoredResetTip();
            });
            void RefreshResetTip()
            {
                HideAnchoredResetTip();
                resetTip.SetWrappedToolTip(reset, anchorEmbedded ? null : reset.AccessibleDescription);
            }
            AnchorEmbeddingChanged += RefreshResetTip;
            reset.Disposed += (sender, args) =>
            {
                AnchorEmbeddingChanged -= RefreshResetTip;
                dismissResetTip.Dispose();
                anchoredResetTip?.Dispose();
                resetTip.Dispose();
            };
            Localize(() =>
            {
                reset.Text = T("Reset current playthrough");
                reset.AccessibleDescription = T("Linked Character Clear and CG checkmarks in character profiles stay checked.");
                RefreshResetTip();
            });
            // The game can keep foreground focus. Show the tooltip from the button's own hover event.
            reset.MouseHover += (sender, args) =>
            {
                if (!anchorEmbedded) return;
                if (anchoredResetTip == null) anchoredResetTip = new AnchoredResetTip();
                anchoredResetTip.ShowAbove(reset, reset.AccessibleDescription, palette.Dark);
                dismissResetTip.Start();
            };
            reset.MouseLeave += (sender, args) => HideAnchoredResetTip();
            reset.MouseDown += (sender, args) => HideAnchoredResetTip();
            reset.VisibleChanged += (sender, args) =>
            {
                if (!reset.Visible) HideAnchoredResetTip();
            };
            reset.Click += (sender, args) => ResetCurrentPlaythrough();
            footer.Controls.Add(reset);
            if (savePath != null)
            {
                var alwaysOnTop = new ProgressToggleButton { Checked = floatingAlwaysOnTop };
                ApplyPalette(() => StyleProgressButton(alwaysOnTop, palette));
                Localize(() => alwaysOnTop.Text = T("Always on top"));
                alwaysOnTop.CheckedChanged += (sender, args) =>
                {
                    floatingAlwaysOnTop = TopMost = alwaysOnTop.Checked;
                    SaveProgress();
                };
                rightAction = alwaysOnTop;
                var close = new Form1.SingleClickButton { SingleLineCaption = true, Visible = false };
                ApplyPalette(() => StyleProgressButton(close, palette));
                Localize(() => close.Text = T("Close"));
                close.Click += (sender, args) => Close();
                embeddedClose = close;
                footer.Controls.Add(close);
            }
            else
            {
                var done = new Form1.SingleClickButton { DialogResult = DialogResult.OK };
                ApplyPalette(() => StyleProgressButton(done, palette));
                Localize(() => done.Text = T("Done"));
                done.Click += (sender, args) => Close();
                rightAction = done;
                CancelButton = done;
            }
            footer.Controls.Add(rightAction);
            Controls.Add(footer);

            TableLayoutPanel AddPage(GameProgressTab definition)
            {
                var tab = new Panel { Tag = definition.Id };
                Localize(() => { if (!tab.IsDisposed) tab.Text = T(definition.Title); });
                var page = new BufferedProgressPage(savePath == null) { Dock = DockStyle.Fill, Padding = new Padding(8) };
                tab.Controls.Add(page);
                if (!SystemInformation.HighContrast)
                {
                    page.ScrollBar = new ProgressScrollBar(page, page.ForwardWheel, setPageScrollPosition: page.ScrollFromBar);
                    tab.Controls.Add(page.ScrollBar);
                    page.ScrollBar.BringToFront();
                }
                ApplyPalette(() =>
                {
                    if (tab.IsDisposed) return;
                    tab.BackColor = page.BackColor = palette.Background;
                    tab.ForeColor = page.ForeColor = palette.Text;
                    page.ScrollBar?.SetLightPalette(!palette.Dark);
                });
                var stack = new TableLayoutPanel
                {
                    Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 1, GrowStyle = TableLayoutPanelGrowStyle.AddRows
                };
                stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                page.Controls.Add(stack);
                stack.LocationChanged += (sender, args) => (stack.Parent as BufferedProgressPage)?.ScrollBar?.Sync();
                tabs.AddPage(tab);
                return stack;
            }

            var sectionCounts = new Dictionary<TableLayoutPanel, int>();
            var compactTabs = new HashSet<Panel>();
            var headerTips = new ThemeToolTip();
            ApplyPalette(() => headerTips.SetDarkPalette(palette.Dark));
            Disposed += (sender, args) => headerTips.Dispose();
            void AddSection(TableLayoutPanel page, GameProgressSection definition)
            {
                var ordinaryRows = definition.Objectives.Where(row => row.NumberRecord == null).Select(row => byId[row.Id]).ToList();
                Control body = ordinaryRows.Count > 0 || definition.Counter != null || definition.ListOptions != null
                    ? BuildSimpleObjectives(page, definition, ordinaryRows) : null;
                var groupedNumbers = definition.Objectives.Where(row => row.NumberRecord != null).ToList();
                foreach (var row in groupedNumbers)
                {
                    var grouping = row.NumberRecord;
                    var categories = grouping.CustomCategories ?? layout.SelectMany(tab => tab.Sections)
                        .First(section => section.Id == grouping.CategorySectionId).Objectives
                        .Where(GameProgressLayout.IsNumberRecordCategory)
                        .Select(category => new NumberRecordCategory { Id = category.Id, Title = category.Title }).ToArray();
                    var setupOptions = grouping.CustomSetupValues ?? (grouping.SetupObjectiveId == null ? null :
                        byId[grouping.SetupObjectiveId].SetupOptions
                            .Select(option => new NumberRecordCategory { Id = option.Id, Title = option.Title }).ToArray());
                    body = Combine(body, BuildNumberRecords(row, categories, setupOptions));
                }
                if (definition.ShowCampaignClears)
                {
                    var counterGrid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Padding = new Padding(10, 5, 10, 5) };
                    counterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
                    counterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
                    AddCampaignClearCounter(counterGrid);
                    body = Combine(new MeasuredTableSection(counterGrid), body);
                }
                var tracked = definition.Objectives.Select(row => byId[row.Id])
                    .Where(row => !row.ExcludeFromHeaderCounts && !row.IsCondition && !row.IsNumber && row.SetupOptions == null)
                    .ToList();
                int everTotal = tracked.Count(row => row.TrackEver);
                bool tracksRuns = tracked.Any(ShowsCurrentRecord);
                bool showBoth = definition.ShowEverAndRunCounts ||
                    (!definition.HasCustomHeaderCounts && (everTotal > 0) == tracksRuns);

                string SummaryText()
                {
                    if (tracked.Count == 0 && groupedNumbers.Count > 0) return string.Empty;
                    int ThisRunCount() => tracked.Count(row => ShowsCurrentRecord(row) && IsCurrent(row));
                    if (showBoth)
                    {
                        if (definition.IncludeHeaderTotal)
                            return Format("{0} ever · {1} this run · of {2}", tracked.Count(IsEver), ThisRunCount(),
                                tracked.Count(row => row.TrackEver || ShowsCurrentRecord(row)));
                        return Format("{0} ever · {1} this run", tracked.Count(IsEver), ThisRunCount());
                    }
                    if (definition.ShowRunCountOnly || (!definition.HasCustomHeaderCounts && tracksRuns))
                        return Format("{0} this run", ThisRunCount());
                    if (definition.ShowEverCountAsTotal || !definition.ShowEverCount)
                        return Format("{0} ever", tracked.Count(IsEver));
                    return tracked.Count(IsEver) + "/" + everTotal;
                }
                if (body == null)
                {
                    var placeholder = new Label
                    {
                        Height = 34, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0)
                    };
                    Localize(() => placeholder.Text = T("No objectives in this section."));
                    ApplyPalette(() => placeholder.ForeColor = palette.Muted);
                    body = placeholder;
                }

                var header = new Form1.SingleClickButton
                {
                    Dock = DockStyle.Fill, Height = 26, SingleLineCaption = true, DrawCaptionBorder = false,
                    TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty, FlatStyle = FlatStyle.Flat
                };
                header.Tag = definition.Id;
                header.UseVisualStyleBackColor = false;
                header.FlatAppearance.BorderSize = 0;
                ApplyPalette(() =>
                {
                    header.BackColor = palette.Header;
                    header.ForeColor = palette.Text;
                    header.FlatAppearance.BorderColor = palette.HeaderBorder;
                    header.FlatAppearance.MouseOverBackColor = palette.Header;
                    header.FlatAppearance.MouseDownBackColor = palette.Header;
                });
                bool expanded = true;
                void RefreshCaption() => header.Text = (expanded ? "▼  " : "▶  ") + T(definition.Title);
                Localize(RefreshCaption);
                header.Click += (sender, args) =>
                {
                    Control viewport = page.Parent;
                    viewport?.SuspendLayout();
                    page.SuspendLayout();
                    try
                    {
                        expanded = !expanded;
                        body.Visible = expanded;
                        RefreshCaption();
                    }
                    finally
                    {
                        try { page.ResumeLayout(true); }
                        finally { viewport?.ResumeLayout(true); }
                    }
                    (viewport as BufferedProgressPage)?.RefreshScrollAfterLayout();

                };
                var heading = new Panel
                {
                    Dock = DockStyle.Fill, Height = header.Height, Margin = Padding.Empty, Padding = new Padding(1),
                    Tag = definition.Id
                };
                var summary = new Label
                {
                    Dock = DockStyle.Right, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true,
                    Padding = new Padding(0, 0, 6, 0), UseMnemonic = false
                };
                ApplyPalette(() =>
                {
                    heading.BackColor = palette.HeaderBorder;
                    summary.BackColor = palette.Header;
                    summary.ForeColor = palette.Muted;
                });
                void FitSummary()
                {
                    int width = TextRenderer.MeasureText(summary.Text, summary.Font, Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + summary.Padding.Horizontal;
                    int reservedTitle = Math.Min(LogicalToDeviceUnits(68), heading.ClientSize.Width / 2);
                    summary.Width = Math.Min(width, Math.Max(0, heading.ClientSize.Width - heading.Padding.Horizontal - reservedTitle));
                    string counter = compactView && definition.Counter != null && !string.IsNullOrWhiteSpace(definition.Counter.Unit)
                        ? Format("{0} {1} this run", CountFor(definition.Counter.Id), T(definition.Counter.Unit)) : null;
                    headerTips.SetWrappedToolTip(summary, counter == null ? (summary.Width < width ? summary.Text : null)
                        : summary.Text + Environment.NewLine + counter);
                    int titleWidth = heading.ClientSize.Width - heading.Padding.Horizontal - summary.Width;
                    headerTips.SetWrappedToolTip(header, header.MeasureCaptionWidth(header.Text) > titleWidth
                        ? T(definition.Title) : null);
                }
                void RefreshSummary()
                {
                    summary.Text = SummaryText();
                    FitSummary();
                }
                heading.SizeChanged += (sender, args) => FitSummary();
                header.TextChanged += (sender, args) => FitSummary();
                Localize(RefreshSummary);
                ProgressSaved += RefreshSummary;
                CompactLayoutChanged += RefreshSummary;
                summary.Click += (sender, args) => header.PerformClick();
                heading.Controls.Add(header);
                heading.Controls.Add(summary);
                page.Controls.Add(heading);
                body.Dock = DockStyle.Top;
                ApplyPalette(() => body.BackColor = palette.Surface);
                body.Margin = new Padding(0, 0, 0, 12);
                page.Controls.Add(body);
                TrackMeasurement(body);

                void TrackMeasurement(Control control)
                {
                    if (!(control is MeasuredTableSection section)) return;
                    LanguageChanged += section.ContentChanged;
                    CompactLayoutChanged += section.ContentChanged;
                }

                Control Combine(Control first, Control second)
                {
                    if (first == null || second == null) return first ?? second;
                    var table = new TableLayoutPanel { ColumnCount = 1 };
                    table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    foreach (var part in new[] { first, second })
                    {
                        part.Dock = DockStyle.Top;
                        part.Margin = Padding.Empty;
                        TrackMeasurement(part);
                        table.Controls.Add(part);
                    }
                    return new MeasuredTableSection(table);
                }
            }

            foreach (var tab in layout)
            {
                var page = AddPage(tab);
                sectionCounts.Add(page, tab.Sections.Count);
                foreach (var section in tab.Sections)
                {
                    if (section.Objectives.Count > 0)
                        compactTabs.Add((Panel)page.Parent.Parent);
                    AddSection(page, section);
                }
            }

            Control BuildSimpleObjectives(TableLayoutPanel page, GameProgressSection section, List<Entry> rows)
            {
                if (section.ListOptions != null) return BuildItems(page, section, rows, section.ListOptions);
                var table = new TableLayoutPanel { ColumnCount = 1, Padding = new Padding(10, 4, 10, 10) };
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                AddSectionCounter(table, section, rows);
                if (rows.Count == 0) return new MeasuredTableSection(table);
                var (list, _) = AddAuthoredRows(table, page, rows,
                    section.HeadingOr(rows.Any(row => row.Threshold > 0) ? "Milestone" : "Objective"), section.ShowFloorCaption == true);
                list.SetItems(rows);
                page.Layout += (sender, args) => list.RefreshChecks();
                if (rows.Any(row => row.MaxFloor > 0 || row.IsNumber)) ProgressSaved += list.RefreshProgress;
                else ProgressSaved += list.RefreshChecks;
                return new MeasuredTableSection(table);
            }

            void AddSectionCounter(TableLayoutPanel table, GameProgressSection section, List<Entry> rows)
            {
                if (section.Counter != null)
                {
                    int[] milestones = rows.Where(row => row.Threshold > 0).Select(row => row.Threshold)
                        .Concat(section.Counter.Ticks).Distinct().OrderBy(value => value).ToArray();
                    table.Controls.Add(BuildCounter(section.Counter.Id, section.Counter.Label, milestones));
                }
            }

            (VirtualProgressRows list, MeasuredTableSection boundedRows) AddAuthoredRows(
                TableLayoutPanel table, TableLayoutPanel page, List<Entry> rows, string heading, bool showFloorCaption)
            {
                var columnRows = rows.Where(row => !row.CheckboxBesideTitle && !row.IsNumber && !row.IsCondition && row.SetupOptions == null).ToList();
                return AddScrollableRows(table, page, (BufferedProgressPage)page.Parent,
                    columnRows.Count == 0 ? null : heading,
                    showFloors: rows.Any(row => row.MaxFloor > 0),
                    showCurrent: columnRows.Any(entry => entry.TrackCurrentPlaythrough),
                    showEver: columnRows.Any(entry => entry.TrackEver), showFloorCaption: showFloorCaption);
            }

            (VirtualProgressRows list, MeasuredTableSection boundedRows) AddScrollableRows(
                TableLayoutPanel table, TableLayoutPanel page, BufferedProgressPage pageViewport,
                string heading, bool showFloors = false, bool showCurrent = true, bool showEver = true, bool showFloorCaption = true)
            {
                if (sectionCounts[page] == 1)
                {
                    var pageRows = new VirtualProgressRows(this, pageViewport, page, heading, compactView, showFloors, showCurrent,
                        showEver: showEver, showFloorCaption: showFloorCaption);
                    CompactLayoutChanged += () => pageRows.SetCompact(compactView);
                    table.Controls.Add(pageRows);
                    return (pageRows, null);
                }

                var sectionViewport = new BufferedProgressPage(savePath == null) { WheelParent = pageViewport };
                var sectionStack = new TableLayoutPanel { ColumnCount = 1, AutoSizeMode = AutoSizeMode.GrowAndShrink };
                sectionStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                var list = new VirtualProgressRows(this, sectionViewport, sectionStack, heading, compactView, showFloors,
                    showCurrent, fixedHeader: heading != null, showEver: showEver, showFloorCaption: showFloorCaption);
                sectionStack.Controls.Add(list);
                if (heading != null) table.Controls.Add(list.CreateFixedHeader());
                var boundedRows = new MeasuredTableSection(sectionStack, sectionViewport,
                    SectionScrollThresholdLines * Font.Height, ScrolledSectionHeight)
                {
                    Dock = DockStyle.Top, Margin = Padding.Empty
                };
                ApplyPalette(() => sectionViewport.ScrollBar?.SetLightPalette(!palette.Dark));
                LanguageChanged += boundedRows.ContentChanged;
                CompactLayoutChanged += () =>
                {
                    list.SetCompact(compactView);
                    boundedRows.ContentChanged();
                };
                table.Controls.Add(boundedRows);
                return (list, boundedRows);
            }

            Control BuildItems(TableLayoutPanel collection, GameProgressSection definition, List<Entry> items,
                GameProgressListOptions options)
            {
                var viewport = (BufferedProgressPage)collection.Parent;
                var table = new TableLayoutPanel { ColumnCount = 1, Padding = new Padding(10, 4, 10, 10) };
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                AddSectionCounter(table, definition, items);
                bool hasFilters = options.FilterByCategory || options.FilterByStatus || options.Search;
                var filters = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2, Padding = new Padding(7, 4, 7, 0) };
                filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                var sourceFilter = new ProgressDropDownButton(this) { Dock = DockStyle.Fill };
                IEnumerable<string> Categories(Entry entry)
                {
                    var additional = (entry.Source ?? "").Split(',').Select(category => category.Trim());
                    return options.UseBadgesForCategories ? GetBadges(entry).Concat(additional) : additional;
                }
                var categories = items.SelectMany(Categories).Where(category => !string.IsNullOrWhiteSpace(category))
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(category => category, StringComparer.CurrentCultureIgnoreCase).ToArray();
                string allCategories = options.AllCategoriesText ?? (options.UseBadgesForCategories ? "All categories" : "All sources");
                var statusFilter = new ProgressDropDownButton(this) { Dock = DockStyle.Fill };
                ApplyPalette(() =>
                {
                    sourceFilter.SetTheme(palette);
                    statusFilter.SetTheme(palette);
                });
                bool TracksEver(Entry entry) => !entry.IsNumber && entry.TrackEver;
                bool TracksRun(Entry entry) => !entry.IsNumber && !entry.IsCondition && entry.TrackCurrentPlaythrough;
                var statusOptions = new List<(string Caption, Func<Entry, bool> Match)> { ("Status: all", entry => true) };
                if (items.Any(TracksEver))
                    statusOptions.Add(("Ever obtained", IsEver));
                if (items.Any(TracksRun))
                    statusOptions.Add(("Obtained this run", entry => TracksRun(entry) && IsCurrent(entry)));
                if (items.Any(TracksEver))
                    statusOptions.Add(("Never obtained", entry => TracksEver(entry) && !IsEver(entry)));
                if (items.Any(TracksRun))
                    statusOptions.Add(("Not obtained this run", entry => TracksRun(entry) && !IsCurrent(entry)));
                int sourceIndex = 0;
                int statusIndex = 0;
                var search = new Form1.ThemeSearchBox
                {
                    Dock = DockStyle.Fill, AutoSize = false, BorderStyle = BorderStyle.None
                };
                search.EnableBufferedHint();
                var searchFrame = new BufferedProgressPanel
                {
                    Dock = DockStyle.Fill, Height = 27,
                    Padding = new Padding(6, 4, 6, 3)
                };
                searchFrame.Paint += (sender, args) => ControlPaint.DrawBorder(args.Graphics, searchFrame.ClientRectangle,
                    palette.Border, ButtonBorderStyle.Solid);
                ApplyPalette(() =>
                {
                    searchFrame.BackColor = search.BackColor = palette.Input;
                    search.ForeColor = palette.Text;
                    search.SetHint(T(options.SearchPlaceholder ?? "Search..."), palette.Dark);
                });
                searchFrame.Controls.Add(search);
                filters.Controls.Add(sourceFilter, 0, options.FilterByCategory ? 0 : 2);
                filters.Controls.Add(statusFilter, options.FilterByCategory || !options.FilterByStatus ? 1 : 0,
                    options.FilterByStatus ? 0 : 2);
                filters.Controls.Add(searchFrame, 0, 1);
                filters.SetColumnSpan(searchFrame, 2);
                if (options.FilterByCategory && !options.FilterByStatus) filters.SetColumnSpan(sourceFilter, 2);
                if (options.FilterByStatus && !options.FilterByCategory) filters.SetColumnSpan(statusFilter, 2);
                sourceFilter.Visible = options.FilterByCategory;
                statusFilter.Visible = options.FilterByStatus;
                searchFrame.Visible = options.Search;
                filters.Visible = hasFilters;
                table.Controls.Add(filters);
                var (list, itemRows) = AddAuthoredRows(table, collection, items,
                    definition.HeadingOr(string.IsNullOrWhiteSpace(options.ColumnTitle) ? "Item" : options.ColumnTitle),
                    definition.ShowFloorCaption == true);
                var results = new Label { AutoSize = true, Margin = new Padding(10, 2, 0, 5), Visible = hasFilters };
                ApplyPalette(() => results.ForeColor = palette.Muted);
                table.Controls.Add(results);
                var section = new MeasuredTableSection(table);
                void FilterItems()
                {
                    string query = search.Text.Trim();
                    var matches = items.Where(entry =>
                    {
                        bool matchesStatus = statusOptions[statusIndex].Match(entry);
                        bool matchesCategory = sourceIndex == 0 ||
                            Categories(entry).Contains(categories[sourceIndex - 1], StringComparer.OrdinalIgnoreCase);
                        return matchesStatus && matchesCategory && (query.Length == 0 ||
                            new[] { entry.Title, entry.CompactTitle, entry.Description, entry.Acquisition, entry.Source }
                                .Concat(GetBadges(entry))
                                .Any(text => text != null && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0));
                    }).ToList();
                    list.SetItems(matches);
                    results.Text = Format("Showing {0} of {1}", matches.Count, items.Count);
                    itemRows?.ContentChanged();
                    section.ContentChanged();
                    viewport.RefreshScrollAfterLayout();
                }
                void RefreshFilters()
                {
                    sourceFilter.AccessibleName = T(options.UseBadgesForCategories ? "Filter by category" : "Item source");
                    sourceFilter.SetChoices(new[] { T(allCategories) }.Concat(categories).ToArray(), sourceIndex, index =>
                    {
                        sourceIndex = index;
                        RefreshFilters();
                        FilterItems();
                    });
                    statusFilter.AccessibleName = T("Item status");
                    statusFilter.SetChoices(statusOptions.Select(option => T(option.Caption)).ToArray(), statusIndex, index =>
                    {
                        statusIndex = index;
                        RefreshFilters();
                        FilterItems();
                    });
                }
                search.TextChanged += (sender, args) => FilterItems();
                Localize(() =>
                {
                    RefreshFilters();
                    search.AccessibleName = T("Search items");
                    search.SetHint(T(options.SearchPlaceholder ?? "Search..."), palette.Dark);
                    FilterItems();
                });
                bool hasProgressBars = items.Any(row => row.MaxFloor > 0 || row.IsNumber);
                ProgressSaved += () =>
                {
                    if (statusIndex > 0) FilterItems();
                    else if (hasProgressBars) list.RefreshProgress();
                    else list.RefreshChecks();
                };
                return section;
            }

            var compactItem = new ProgressToggleButton
            {
                Checked = compactView
            };
            ApplyPalette(() => StyleProgressButton(compactItem, palette));
            void RefreshCompactAvailability()
            {
                var selectedTab = tabs.SelectedTab;
                compactItem.Enabled = selectedTab != null && compactTabs.Contains(selectedTab);
                compactItem.ForeColor = compactItem.Enabled ? palette.Text : palette.Muted;
            }
            ApplyPalette(RefreshCompactAvailability);
            tabs.SelectionChanged += (sender, args) => RefreshCompactAvailability();
            Localize(() => compactItem.Text = T("Compact"));
            compactItem.CheckedChanged += (sender, args) =>
            {
                compactView = compactItem.Checked;
                var activePage = tabs.SelectedTab?.Controls.OfType<BufferedProgressPage>().FirstOrDefault();
                activePage?.SuspendLayout();
                try
                {
                    CompactLayoutChanged?.Invoke();
                }
                finally { activePage?.ResumeLayout(true); }
                activePage?.RefreshScrollAfterLayout();
                activePage?.Invalidate(true);
                SaveProgress();
            };
            footer.Controls.Add(compactItem);
            void LayoutFooter()
            {
                var trailing = anchorEmbedded && embeddedClose != null ? embeddedClose : rightAction;
                const int gap = 4;
                int rowHeight = Math.Max(LogicalToDeviceUnits(26), footer.Font.Height + LogicalToDeviceUnits(8));
                int width = Math.Max(0, ClientSize.Width - footer.Padding.Horizontal);
                int left = footer.Padding.Left;
                int top = footer.Padding.Top;
                int resetWidth = Math.Max(134, TextRenderer.MeasureText(reset.Text, reset.Font).Width + 18);
                int compactWidth = TextRenderer.MeasureText(compactItem.Text, compactItem.Font).Width + 16;
                int actionWidth = Math.Max(savePath == null || anchorEmbedded ? 75 : 112,
                    TextRenderer.MeasureText(trailing.Text, trailing.Font).Width + 18);
                bool stackReset = width < resetWidth + compactWidth + actionWidth + gap * 2;
                int bottomRow = stackReset ? top + rowHeight + gap : top;
                reset.SetBounds(left, top, stackReset ? width : resetWidth, rowHeight);
                trailing.SetBounds(left + Math.Max(0, width - actionWidth), bottomRow,
                    Math.Min(width, actionWidth), rowHeight);
                int compactLeft = stackReset ? left : reset.Right + gap;
                compactItem.SetBounds(compactLeft, bottomRow, Math.Max(0, trailing.Left - gap - compactLeft), rowHeight);
                footer.Height = bottomRow + rowHeight + footer.Padding.Bottom;
            }
            resizeFooter = LayoutFooter;
            AnchorEmbeddingChanged += () =>
            {
                LayoutFooter();
                rightAction.Visible = !anchorEmbedded;
                if (embeddedClose != null) embeddedClose.Visible = anchorEmbedded;
            };
            footer.FontChanged += (sender, args) => LayoutFooter();
            Localize(LayoutFooter);
        }

        private static IEnumerable<string> GetBadges(Entry entry)
        {
            return (entry.Badges ?? Array.Empty<string>()).Where(text => !string.IsNullOrWhiteSpace(text));
        }

        // The arrow overlay never changes the edit area or its horizontal centre.
        // Paint small custom outlines and captions together with their background.
        // The large, virtualized lists keep their own viewport-sized buffer.
        private class BufferedProgressPanel : Panel
        {
            public BufferedProgressPanel() => DoubleBuffered = true;
        }

        private sealed class ProgressNumber : BufferedProgressPanel
        {
            private readonly TextBox count;
            private readonly Panel arrows;
            private Color outlineColor;
            private Color arrowColor;
            private Func<int> read;
            private Action<int> write;
            private bool blankWhenZero;

            public ProgressNumber()
            {
                count = new TextBox
                {
                    BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center,
                    Dock = DockStyle.Top, MaxLength = 10
                };
                Width = ProgressNumberWidth;
                Height = count.PreferredHeight + 4;
                Padding = new Padding(3, 2, 3, 2);
                Margin = new Padding(0, 2, 3, 2);
                this.Controls.Add(count);
                this.Paint += (sender, args) =>
                {
                    using (var outline = new System.Drawing.Drawing2D.GraphicsPath())
                    using (var fill = new SolidBrush(count.BackColor))
                    using (var border = new Pen(outlineColor))
                    {
                        int right = this.ClientSize.Width - 1;
                        int bottom = this.ClientSize.Height - 1;
                        const int diameter = 10;
                        outline.AddArc(0, 0, diameter, diameter, 180, 90);
                        outline.AddArc(right - diameter, 0, diameter, diameter, 270, 90);
                        outline.AddArc(right - diameter, bottom - diameter, diameter, diameter, 0, 90);
                        outline.AddArc(0, bottom - diameter, diameter, diameter, 90, 90);
                        outline.CloseFigure();
                        args.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        args.Graphics.FillPath(fill, outline);
                        args.Graphics.DrawPath(border, outline);
                    }
                };
                const int arrowWidth = 12;
                arrows = new BufferedProgressPanel
                {
                    Bounds = new Rectangle(this.Width - this.Padding.Right - arrowWidth,
                        this.Padding.Top, arrowWidth, this.Height - this.Padding.Vertical),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom,
                    Cursor = Cursors.Hand
                };
                this.Controls.Add(arrows);
                arrows.BringToFront();
                arrows.Paint += (sender, args) =>
                {
                    int x = arrows.ClientSize.Width / 2;
                    int y = arrows.ClientSize.Height / 2;
                    args.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var pen = new Pen(arrowColor, 1.1f))
                    {
                        args.Graphics.DrawLines(pen, new[] { new Point(x - 2, y - 2), new Point(x, y - 4), new Point(x + 2, y - 2) });
                        args.Graphics.DrawLines(pen, new[] { new Point(x - 2, y + 2), new Point(x, y + 4), new Point(x + 2, y + 2) });
                    }
                };
                arrows.MouseDown += (sender, args) =>
                {
                    if (args.Button != MouseButtons.Left) return;
                    StepCount(args.Y < arrows.ClientSize.Height / 2 ? 1 : -1);
                };
                count.Leave += (sender, args) => CommitPending();
                count.KeyDown += (sender, args) =>
                {
                    if (args.KeyCode == Keys.Enter) CommitPending();
                    else if (args.KeyCode == Keys.Up) StepCount(1);
                    else if (args.KeyCode == Keys.Down) StepCount(-1);
                    else return;
                    args.SuppressKeyPress = true;
                };
            }

            public void SetTheme(ProgressPalette palette)
            {
                outlineColor = palette.Border;
                arrowColor = palette.Muted;
                count.BackColor = arrows.BackColor = palette.Input;
                count.ForeColor = palette.Text;
                Invalidate(true);
            }

            public void Bind(string name, Func<int> getValue, Action<int> setValue, bool blankWhenZero = false)
            {
                read = getValue;
                write = setValue;
                this.blankWhenZero = blankWhenZero;
                SetInputName(name);
                RefreshValue();
            }

            public void SetInputName(string name) => count.AccessibleName = name;

            public void RefreshValue()
            {
                int value = read();
                count.Text = value == 0 && blankWhenZero ? string.Empty : value.ToString();
            }

            public void CommitPending() => CommitCount(ReadCount());

            private int ReadCount() => blankWhenZero && string.IsNullOrWhiteSpace(count.Text) ? 0
                : int.TryParse(count.Text, out int value) && value >= 0 ? value : read();

            private void CommitCount(int value)
            {
                write(value);
                RefreshValue();
            }

            private void StepCount(int delta)
            {
                long value = (long)ReadCount() + delta;
                CommitCount((int)Math.Max(0, Math.Min(int.MaxValue, value)));
            }
        }

        private sealed class MilestoneProgressBar : Control
        {
            private readonly GameProgressForm owner;
            private readonly int[] milestones;
            private readonly int maximum;
            private int value;

            public MilestoneProgressBar(GameProgressForm owner, int maximum, int[] milestones)
            {
                this.owner = owner;
                this.milestones = milestones;
                this.maximum = Math.Max(1, maximum);
                AccessibleRole = AccessibleRole.ProgressBar;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public void SetValue(int count)
            {
                int next = Math.Min(count, maximum);
                if (value == next) return;
                value = next;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                DrawProgressBar(e.Graphics, 0, (ClientSize.Height - 4) / 2, ClientSize.Width,
                    value, maximum, milestones, owner.palette);
            }

            protected override AccessibleObject CreateAccessibilityInstance() => new MilestoneAccessibleObject(this);

            private sealed class MilestoneAccessibleObject : ControlAccessibleObject
            {
                private readonly MilestoneProgressBar bar;
                public MilestoneAccessibleObject(MilestoneProgressBar bar) : base(bar) { this.bar = bar; }
                public override string Value => bar.value + "/" + bar.maximum;
            }
        }

        private Control BuildCounter(string id, string label, int[] milestones)
        {
            var grid = new TableLayoutPanel
            {
                ColumnCount = 3, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty,
                Padding = new Padding(0, 3, 0, 4)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StatusColumnWidth));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StatusColumnWidth));

            const int leadingInset = 0;
            const int progressBarLeadingInset = 2; // Match the native label's text inset.
            var countLabel = new Label
            {
                AutoSize = true, Anchor = AnchorStyles.Left,
                Margin = new Padding(leadingInset, 3, 3, 3)
            };
            grid.Controls.Add(countLabel, 0, 0);
            grid.SetColumnSpan(countLabel, 2);
            var countFrame = new ProgressNumber { Anchor = AnchorStyles.Right };
            ApplyPalette(() => countFrame.SetTheme(palette));
            Localize(() =>
            {
                countLabel.Text = T(string.IsNullOrWhiteSpace(label) ? "Count this run" : label);
                countFrame.SetInputName(countLabel.Text);
            });
            countFrame.Bind(countLabel.Text, () => CountFor(id), value => SetCount(id, value));
            grid.Controls.Add(countFrame, 2, 0);
            var bar = new MilestoneProgressBar(this, counterLimits[id], milestones)
            {
                Height = 8, Dock = DockStyle.Fill,
                Margin = new Padding(progressBarLeadingInset, 5, 3, 9)
            };
            Localize(() => bar.AccessibleName = T("Progress towards the last milestone"));
            grid.Controls.Add(bar, 0, 1);
            grid.SetColumnSpan(bar, 3);

            void RefreshCounter()
            {
                countFrame.RefreshValue();
                bar.SetValue(CountFor(id));
            }
            ProgressSaved += RefreshCounter;
            RefreshCounter();
            return grid;
        }

        private void ResetCurrentPlaythrough()
        {
            if (counters.Values.All(value => value == 0) && floors.Values.All(value => value == 0) &&
                completedThisPlaythrough.Count == 0 && checkboxGroupsThisPlaythrough.Count == 0 &&
                (independentCurrent?.Count ?? 0) == 0 && setupSelections.Count == 0) return;
            if (ShowProgressDialog(T("Reset current playthrough"),
                T("Reset setup choices, counters, dungeon floors and completion marks for this playthrough? Lifetime records will be kept."),
                T("Reset")) != DialogResult.OK) return;

            ClearPlaythrough();
        }

        private IEnumerable<SetupOption> AvailableSetupOptions(Entry entry, IDictionary<string, string> selections = null)
        {
            selections = selections ?? setupSelections;
            if (entry.SetupBlockedBy != null && entry.SetupBlockedBy.Any(blocker =>
                selections.TryGetValue(blocker.Key, out string selection) && blocker.Value.Contains(selection)))
                return Enumerable.Empty<SetupOption>();

            return entry.SetupOptions.Where(option =>
                (option.RequiresEverId == null || IsEver(byId[option.RequiresEverId])) &&
                (option.RequiredCounterId == null || NumberFor(byId[option.RequiredCounterId]) >= option.CounterMinimum));
        }

        private readonly List<Entry> setupOrder;

        private Dictionary<string, string> EligibleSetupSelections(Dictionary<string, string> selections)
        {
            var available = new Dictionary<string, string>();
            foreach (var entry in setupOrder)
                if (selections.TryGetValue(entry.Id, out string selected) &&
                    AvailableSetupOptions(entry, available).Any(option => option.Id == selected))
                    available.Add(entry.Id, selected);
            return available;
        }

        private void SetSetupSelection(Entry entry, string selection)
        {
            setupSelections.TryGetValue(entry.Id, out string previous);
            if (selection == previous || (selection != null && !AvailableSetupOptions(entry).Any(option => option.Id == selection))) return;
            if (selection == null) setupSelections.Remove(entry.Id);
            else setupSelections[entry.Id] = selection;
            if (SaveProgress()) return;
            if (previous == null) setupSelections.Remove(entry.Id);
            else setupSelections[entry.Id] = previous;
            ProgressSaved?.Invoke();
        }

        private void AddCampaignClearCounter(TableLayoutPanel grid)
        {
            var clears = new ProgressNumber { Anchor = AnchorStyles.Left };
            ApplyPalette(() => clears.SetTheme(palette));
            clears.Bind(T("Campaign clears"), () => CampaignClearCount, value =>
            {
                if (value == CampaignClearCount) return;
                int previous = recordedCampaignClears;
                recordedCampaignClears = (int)Math.Max(0, value - CampaignClearContributions);
                if (SaveProgress()) return;
                recordedCampaignClears = previous;
                ProgressSaved?.Invoke();
            });
            var label = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
            Localize(() =>
            {
                label.Text = T("Campaign clears");
                clears.SetInputName(label.Text);
            });
            grid.Controls.Add(label);
            grid.Controls.Add(clears);
            ProgressSaved += clears.RefreshValue;
        }

        private Control BuildNumberRecords(SimpleProgressObjective row, NumberRecordCategory[] categories, NumberRecordCategory[] options)
        {
            var grid = new TableLayoutPanel { ColumnCount = 2, Padding = new Padding(10, 0, 10, 8) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var categoryButton = new ProgressDropDownButton(this) { Dock = DockStyle.Fill };
            var setupButton = options == null ? null : new ProgressDropDownButton(this) { Dock = DockStyle.Fill };
            var number = new ProgressNumber { Anchor = AnchorStyles.Left };
            AddField(row.NumberRecord.CategoryLabel ?? "Category", categoryButton);
            if (setupButton != null) AddField(row.NumberRecord.SetupLabel ?? "Mode", setupButton);
            AddField(row.Title, number);
            ApplyPalette(() =>
            {
                categoryButton.SetTheme(palette);
                setupButton?.SetTheme(palette);
                number.SetTheme(palette);
            });

            int categoryIndex = 0;
            int setupIndex = 0;
            string RecordKey() => row.Id + ":" + Uri.EscapeDataString(categories[categoryIndex].Id) + ":" +
                (options == null ? "" : Uri.EscapeDataString(options[setupIndex].Id));
            number.Bind(T(row.Title), () => objectiveNumbers.TryGetValue(RecordKey(), out int value) ? value : 0,
                value => SetRecordedNumber(RecordKey(), value), row.OptionalNumber);
            void RefreshChoices()
            {
                var captions = categories.Select(category =>
                    row.NumberRecord.CustomCategories == null ? T(category.Title) : category.Title).ToArray();
                categoryButton.SetChoices(captions, categoryIndex, index =>
                {
                    number.CommitPending();
                    categoryIndex = index;
                    RefreshChoices();
                });
                setupButton?.SetChoices(options.Select(choice =>
                    row.NumberRecord.CustomSetupValues == null ? T(choice.Title) : choice.Title).ToArray(), setupIndex, index =>
                {
                    number.CommitPending();
                    setupIndex = index;
                    RefreshChoices();
                });
                number.RefreshValue();
            }
            Localize(RefreshChoices);
            Localize(() => number.SetInputName(T(row.Title)));
            ProgressSaved += number.RefreshValue;
            return new MeasuredTableSection(grid);

            void AddField(string title, Control field)
            {
                var label = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
                Localize(() => label.Text = field.AccessibleName = T(title));
                grid.Controls.Add(label);
                grid.Controls.Add(field);
            }
        }

        private void ClearPlaythrough()
        {
            if (PreserveProfileChecksBeforeReset?.Invoke(RecruitmentFor(entries, completedThisPlaythrough, FloorFor)) == false) return;

            var previousFloors = floors.ToArray();
            floors.Clear();
            var previousCounts = counters.ToArray();
            var previousCompletion = completedThisPlaythrough.ToArray();
            var previousRunGroups = checkboxGroupsThisPlaythrough.ToArray();
            var previousIndependentCurrent = independentCurrent?.ToArray();
            var previousSources = manualAcquisitionSources.ToArray();
            var previousSetup = setupSelections.ToArray();
            var previousNumbers = entries.Where(entry => entry.IsNumber && entry.TrackCurrentPlaythrough &&
                objectiveNumbers.ContainsKey(entry.Id)).ToDictionary(entry => entry.Id, entry => objectiveNumbers[entry.Id]);
            foreach (string id in previousNumbers.Keys) objectiveNumbers.Remove(id);
            setupSelections.Clear();
            counters.Clear();
            completedThisPlaythrough.Clear();
            checkboxGroupsThisPlaythrough.Clear();
            independentCurrent?.Clear();
            manualAcquisitionSources.Clear();
            if (!SaveProgress(resetRecruitment: true))
            {
                foreach (var pair in previousFloors) floors[pair.Key] = pair.Value;
                foreach (var pair in previousCounts) counters[pair.Key] = pair.Value;
                completedThisPlaythrough.UnionWith(previousCompletion);
                checkboxGroupsThisPlaythrough.UnionWith(previousRunGroups);
                independentCurrent?.UnionWith(previousIndependentCurrent);
                foreach (var pair in previousSources) manualAcquisitionSources[pair.Key] = pair.Value;
                foreach (var pair in previousSetup) setupSelections[pair.Key] = pair.Value;
                foreach (var pair in previousNumbers) objectiveNumbers[pair.Key] = pair.Value;
                return;
            }

        }

        private static void ValidateEntries(List<Entry> rows, string path)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < rows.Count; i++)
            {
                Entry row = rows[i];
                if (row == null || string.IsNullOrWhiteSpace(row.Id) || string.IsNullOrWhiteSpace(row.Phase) || string.IsNullOrWhiteSpace(row.Title))
                    throw new InvalidDataException(path + " entry " + i + " must have Id, Phase, and Title values.");
                if (row.MaxFloor < 0 || (row.RewardFloors ?? Array.Empty<int>()).Any(f => f < 1 || f > row.MaxFloor))
                    throw new InvalidDataException(path + ": invalid floor for " + row.Id);
                if (!ids.Add(row.Id))
                    throw new InvalidDataException(path + " contains a duplicate objective Id: " + row.Id);
            }
            foreach (var entry in rows.Where(row => row.SetupOptions != null))
            {
                if (entry.SetupOptions.Length == 0 || entry.SetupOptions.Any(option =>
                        option == null || string.IsNullOrWhiteSpace(option.Id) || string.IsNullOrWhiteSpace(option.Title)) ||
                    entry.SetupOptions.Select(option => option.Id).Distinct(StringComparer.Ordinal).Count() != entry.SetupOptions.Length)
                    throw new InvalidDataException(path + ": invalid setup options for " + entry.Id);
            }
            var definitions = rows.ToDictionary(row => row.Id, StringComparer.Ordinal);
            foreach (var row in rows.Where(row => row.SetupOptions != null))
                if (row.SetupOptions.Any(option => option.RequiresEverId != null &&
                    (!definitions.TryGetValue(option.RequiresEverId, out var requirement) || !requirement.TrackEver ||
                     requirement.IsNumber || requirement.SetupOptions != null)))
                    throw new InvalidDataException(path + ": invalid historical setup requirement for " + row.Id);
            var setupMenus = rows.Where(row => row.SetupOptions != null).ToDictionary(row => row.Id, StringComparer.Ordinal);
            foreach (var row in setupMenus.Values)
                if (row.SetupBlockedBy != null && row.SetupBlockedBy.Any(blocker =>
                    !setupMenus.TryGetValue(blocker.Key, out Entry source) ||
                    blocker.Value == null || blocker.Value.Length == 0 ||
                    blocker.Value.Any(id => !source.SetupOptions.Any(option => option.Id == id))))
                    throw new InvalidDataException(path + ": invalid setup blocker for " + row.Id);
            if (GameProgressLayout.SetupOrder(setupMenus.ToDictionary(pair => pair.Key, pair => pair.Value.SetupBlockedBy,
                    StringComparer.Ordinal)) == null)
                throw new InvalidDataException(path + ": setup blockers cannot form a cycle.");
            foreach (var row in rows.Where(row => !string.IsNullOrEmpty(row.EarnedAtMilestoneId)))
                if (!row.TrackCurrentPlaythrough || row.IsCondition || !string.IsNullOrEmpty(row.CounterId) ||
                    !definitions.TryGetValue(row.EarnedAtMilestoneId, out var milestone) ||
                    string.IsNullOrEmpty(milestone.CounterId) || milestone.Threshold <= 0 ||
                    !string.IsNullOrEmpty(milestone.EarnedAtMilestoneId))
                    throw new InvalidDataException(path + ": invalid reward milestone for " + row.Id);
            foreach (var reward in rows.Where(row => !string.IsNullOrEmpty(row.EarnedAtDungeonId) || row.EarnedAtFloor != 0 || row.IsFloorPrerequisite))
            {
                if ((!reward.TrackCurrentPlaythrough && !reward.TrackEver) || reward.IsCondition ||
                    reward.MaxFloor != 0 || !string.IsNullOrEmpty(reward.CounterId) || !string.IsNullOrEmpty(reward.EarnedAtMilestoneId) ||
                    string.IsNullOrEmpty(reward.EarnedAtDungeonId) ||
                    !definitions.TryGetValue(reward.EarnedAtDungeonId, out Entry dungeon) ||
                    reward.EarnedAtFloor < 1 || reward.EarnedAtFloor > dungeon.MaxFloor)
                    throw new InvalidDataException(path + ": invalid floor reward for " + reward.Id);
            }
            var choiceIds = new HashSet<string>(StringComparer.Ordinal);
            var linkedSteps = new List<ProfileRecruitmentLink>();
            foreach (var dungeon in rows)
            {
                if (dungeon.FloorRecruitments == null) dungeon.FloorRecruitments = Array.Empty<FloorRecruitment>();
                foreach (var link in dungeon.FloorRecruitments)
                    if (link == null || link.Floor < 1 || link.Floor > dungeon.MaxFloor ||
                        string.IsNullOrWhiteSpace(link.Character) || linkedSteps.Any(link.ConflictsWith))
                        throw new InvalidDataException(path + ": invalid floor recruitment for " + dungeon.Id);
                    else linkedSteps.Add(link);
            }
            foreach (var dungeon in rows.Where(row => row.FloorChoice != null))
            {
                var choice = dungeon.FloorChoice;
                if (choice.Floor < 1 || choice.Floor > dungeon.MaxFloor ||
                    choice.Options == null || choice.Options.Length < 2)
                    throw new InvalidDataException(path + ": invalid floor choice for " + dungeon.Id);
                foreach (var option in choice.Options)
                    if (option == null || string.IsNullOrWhiteSpace(option.Id) || string.IsNullOrWhiteSpace(option.Title) ||
                        !choiceIds.Add(option.Id) || (definitions.TryGetValue(option.Id, out Entry target) &&
                        (target.MaxFloor > 0 || target.IsCondition || !target.TrackCurrentPlaythrough ||
                         !string.IsNullOrWhiteSpace(target.RequiresChoiceId) ||
                         !string.IsNullOrEmpty(target.CounterId) || !string.IsNullOrEmpty(target.EarnedAtMilestoneId) ||
                         !string.IsNullOrEmpty(target.EarnedAtDungeonId))))
                        throw new InvalidDataException(path + ": invalid or duplicate choice option for " + dungeon.Id);
                    else
                    {
                        foreach (var link in option.Links)
                        {
                            if (linkedSteps.Any(link.ConflictsWith))
                                throw new InvalidDataException(path + ": duplicate profile checkbox link for " + link.Character + ".");
                            linkedSteps.Add(link);
                        }
                    }

            }
            foreach (var row in rows.Where(row => !string.IsNullOrWhiteSpace(row.RequiresChoiceId)))
                if (!row.TrackCurrentPlaythrough || row.IsCondition || !choiceIds.Contains(row.RequiresChoiceId) ||
                    choiceIds.Contains(row.Id) || !string.IsNullOrEmpty(row.EarnedAtDungeonId) ||
                    !string.IsNullOrEmpty(row.CounterId) || !string.IsNullOrEmpty(row.EarnedAtMilestoneId))
                    throw new InvalidDataException(path + ": invalid choice prerequisite for " + row.Id);
            bool IsStandalone(Entry row) => !row.IsCondition &&
                row.SetupOptions == null && string.IsNullOrEmpty(row.CounterId) && row.MaxFloor == 0 &&
                string.IsNullOrEmpty(row.EarnedAtMilestoneId) && string.IsNullOrEmpty(row.EarnedAtDungeonId) &&
                string.IsNullOrEmpty(row.RequiresChoiceId) && !choiceIds.Contains(row.Id);
            var everUnlockTargets = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows.Where(row => row.UnlocksEverObjectiveId != null))
            {
                if (!definitions.TryGetValue(row.UnlocksEverObjectiveId, out Entry target) ||
                    !IsStandalone(row) || !IsStandalone(target) || row.TrackCurrentPlaythrough ||
                    target.TrackCurrentPlaythrough || row.MirrorsObjectiveId != null ||
                    target.MirrorsObjectiveId != null || target.UnlocksEverObjectiveId != null)
                    throw new InvalidDataException(path + ": invalid Ever unlock objective for " + row.Id);
                everUnlockTargets.Add(target.Id);
            }
            foreach (var row in rows.Where(row => row.CampaignClearContribution != 0))
                if (row.CampaignClearContribution < 0 || !IsStandalone(row) || IsRouteEnding(row) ||
                    row.TrackCurrentPlaythrough || row.MirrorsObjectiveId != null)
                    throw new InvalidDataException(path + ": invalid campaign clear contribution for " + row.Id);
            foreach (var row in rows.Where(row => row.MirrorsObjectiveId != null))
                if (!IsStandalone(row) || string.IsNullOrWhiteSpace(row.MirrorsObjectiveId) ||
                    !definitions.TryGetValue(row.MirrorsObjectiveId, out Entry source) ||
                    source.MirrorsObjectiveId != null || source.CampaignClearContribution != 0 || !IsStandalone(source) ||
                    source.UnlocksEverObjectiveId != null || everUnlockTargets.Contains(source.Id) ||
                    row.TrackCurrentPlaythrough != source.TrackCurrentPlaythrough)
                    throw new InvalidDataException(path + ": invalid mirrored objective for " + row.Id);
        }

        internal sealed class ProfileRewardState
        {
            public string ObjectiveId { get; set; }
            public string DungeonId { get; set; }
            public string OptionId { get; set; }
            public int Floor { get; set; }
            public ProfileRecruitmentLink Target { get; set; }
            public bool? Current { get; set; }
        }

        internal Action<Dictionary<string, List<ProfileRewardState>>, bool> RecruitmentChanged { get; set; }
        internal Func<Dictionary<string, List<ProfileRewardState>>, bool> PreserveProfileChecksBeforeReset { get; set; }

        internal static Dictionary<string, List<ProfileRewardState>> ReadRecruitment(string definitionPath, string progressPath)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var definitions = ReadDefinition(File.ReadAllText(definitionPath), definitionPath, serializer).Entries;
            var state = File.Exists(progressPath) ? serializer.Deserialize<ProgressState>(File.ReadAllText(progressPath)) : null;
            var current = new HashSet<string>(state?.CompletedThisPlaythrough ?? new List<string>());
            return RecruitmentFor(definitions, current, dungeon => current.Contains(dungeon.Id) ? dungeon.MaxFloor :
                state?.Floors != null && state.Floors.TryGetValue(dungeon.Id, out int floor) ? floor : 0);
        }

        private static Dictionary<string, List<ProfileRewardState>> RecruitmentFor(IEnumerable<Entry> definitions, HashSet<string> current, Func<Entry, int> floorFor)
        {
            var result = new Dictionary<string, List<ProfileRewardState>>(StringComparer.OrdinalIgnoreCase);
            void AddLink(string character, ProfileRewardState state)
            {
                if (!result.TryGetValue(character, out var links))
                    result.Add(character, links = new List<ProfileRewardState>());
                links.Add(state);
            }
            foreach (var objective in definitions.Where(entry => entry.ThisRunProfileLink != null))
            {
                var link = objective.ThisRunProfileLink;
                AddLink(link.Character, new ProfileRewardState
                {
                    ObjectiveId = objective.Id, Target = link, Current = current.Contains(objective.Id)
                });
            }
            foreach (var dungeon in definitions)
                foreach (var link in dungeon.FloorRecruitments)
                    AddLink(link.Character, new ProfileRewardState
                    {
                        DungeonId = dungeon.Id, Floor = link.Floor, Target = link,
                        Current = floorFor(dungeon) >= link.Floor
                    });
            foreach (var dungeon in definitions.Where(entry => entry.FloorChoice != null))
            {
                var options = dungeon.FloorChoice.Options;
                bool selected = options.Any(option => current.Contains(option.Id));
                foreach (var option in options)
                foreach (var link in option.Links)
                    AddLink(link.Character, new ProfileRewardState
                    {
                        DungeonId = dungeon.Id, OptionId = option.Id, Floor = dungeon.FloorChoice.Floor, Target = link,
                        Current = selected ? (bool?)current.Contains(option.Id) : null
                    });
            }
            return result;
        }

        private bool SaveProgress(bool resetRecruitment = false)
        {
            var availableSelections = EligibleSetupSelections(setupSelections);
            if (savePath != null && !WriteProgress(availableSelections)) return false;
            foreach (string id in setupSelections.Keys.Except(availableSelections.Keys).ToList())
                setupSelections.Remove(id);
            ProgressSaved?.Invoke();
            if (!LinkedCheckboxUpdatesPaused)
                RecruitmentChanged?.Invoke(RecruitmentFor(entries, completedThisPlaythrough, FloorFor), resetRecruitment);
            return true;
        }

        private bool WriteProgress(Dictionary<string, string> availableSelections)
        {
            try
            {
                string folder = Path.GetDirectoryName(savePath);
                Directory.CreateDirectory(folder);
                string temp = savePath + ".tmp";
                var state = CaptureProgressState(availableSelections);
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(state));
                if (File.Exists(savePath)) File.Replace(temp, savePath, null); else File.Move(temp, savePath);

            }
            catch (Exception ex)
            {
                ShowProgressDialog(T("Game Progress"), T("Could not save game progress:") + " " + ex.Message);
                return false;
            }
            return true;
        }

        private ProgressState CaptureProgressState(Dictionary<string, string> availableSelections) => new ProgressState
        {
            Completed = completed.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            CompletedThisPlaythrough = completedThisPlaythrough.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            CheckboxGroupsEver = checkboxGroupsEver.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            CheckboxGroupsThisPlaythrough = checkboxGroupsThisPlaythrough.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            IndependentEver = independentEver?.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            IndependentCurrent = independentCurrent?.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            ZooAnimalsSent = CountFor("zoo"),
            RecordedCampaignClears = recordedCampaignClears,
            ObjectiveNumbers = new Dictionary<string, int>(objectiveNumbers),
            SetupSelections = availableSelections,
            Counters = new Dictionary<string, int>(counters),
            Floors = new Dictionary<string, int>(floors),
            ManualAcquisitionSources = new Dictionary<string, string>(manualAcquisitionSources),
            AlwaysOnTop = floatingAlwaysOnTop,
            CompactView = compactView
        };
    }

    public sealed class GameProgressPreview : AcctWindow
    {
        private readonly Panel previewBody = new Panel { Dock = DockStyle.Fill };
        private readonly Label draftWarning = new Label
        {
            AccessibleName = "Preview validation", Dock = DockStyle.Top, AutoSize = true, UseMnemonic = false,
            Padding = new Padding(12, 8, 12, 8), BackColor = Color.FromArgb(251, 240, 212), ForeColor = Color.FromArgb(77, 52, 16)
        };
        private readonly Label error = new Label { Dock = DockStyle.Fill, Padding = new Padding(12), TextAlign = ContentAlignment.MiddleCenter };
        private GameProgressForm view;
        private string displayedJson;
        private string displayedSection;

        protected override bool ShowWithoutActivation => true;
        public bool ShowDoneButton { get; set; } = true;

        public GameProgressPreview()
        {
            Text = "Game Progress — Preview";
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MinimumSize = new Size(420, GameProgressForm.MinimumProgressHeight);
            Size = new Size(440, 720);
            previewBody.Controls.Add(error);
            Controls.Add(previewBody);
            Controls.Add(draftWarning);
            ClientSizeChanged += (sender, args) => draftWarning.MaximumSize = new Size(ClientSize.Width, 0);
            draftWarning.MaximumSize = new Size(ClientSize.Width, 0);
            draftWarning.Hide();
            error.Hide();
        }

        public void UpdateDefinition(string json, string tabId, bool preserveProgress, string sectionId = null) =>
            UpdateDefinition(json, tabId, preserveProgress, sectionId, null);

        public void UpdateDefinition(string json, string tabId, bool preserveProgress, string sectionId, string validationNotice)
        {
            string partialNotice = string.IsNullOrEmpty(validationNotice) ? null : "Partial preview" + Environment.NewLine + validationNotice;
            if (preserveProgress && view != null && displayedJson == json)
            {
                bool focused = ContainsFocus;
                if (!focused) view.Enabled = false;
                try
                {
                    view.SelectPreviewTab(tabId);
                    if (displayedSection != sectionId) view.RevealPreviewSection(sectionId);
                }
                finally { if (!focused) view.Enabled = true; }
                displayedSection = sectionId;
                error.Hide();
                ShowDraftWarning(partialNotice);
                return;
            }

            var selected = tabId ?? (preserveProgress ? view?.SelectedPreviewTab : null);
            GameProgressForm next;
            try { next = GameProgressForm.CreatePreviewView(json, view, preserveProgress); }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException || ex is InvalidOperationException)
            {
                if (view == null)
                {
                    error.Text = ex.Message;
                    error.Show();
                    error.BringToFront();
                    ShowDraftWarning(partialNotice);
                }
                else
                {
                    string detail = validationNotice ?? ex.Message;
                    ShowDraftWarning("Showing the last valid preview" + Environment.NewLine + detail);
                }
                return;
            }

            SuspendLayout();
            try
            {
                var previous = view;
                next.TopLevel = false;
                next.FormBorderStyle = FormBorderStyle.None;
                next.MinimumSize = Size.Empty;
                next.Dock = DockStyle.Fill;
                if (!ShowDoneButton && next.CancelButton is Control done)
                {
                    done.Hide();
                    next.CancelButton = null;
                }
                // WinForms can focus the first child when a form is shown or a tab is selected.
                next.Enabled = ContainsFocus;
                next.FormClosed += (sender, args) => { if (view == next) Close(); };
                view = next;
                displayedJson = json;
                displayedSection = sectionId;
                previewBody.Controls.Add(next);
                next.Show();
                next.BringToFront();
                next.SelectPreviewTab(selected);
                next.RevealPreviewSection(sectionId);
                previous?.Dispose();
                next.Enabled = true;
                error.Hide();
                ShowDraftWarning(partialNotice);
            }
            finally { ResumeLayout(true); }
        }

        private void ShowDraftWarning(string message)
        {
            draftWarning.Text = message ?? "";
            draftWarning.Visible = !string.IsNullOrEmpty(message);
        }
    }
}
