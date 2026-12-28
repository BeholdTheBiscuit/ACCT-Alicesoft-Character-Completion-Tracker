using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal sealed partial class GameProgressForm
    {
        private const int ProgressBarThickness = 4;
        private readonly BufferedGraphicsContext rowBuffer = new BufferedGraphicsContext();

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) rowBuffer.Dispose();
        }

        private static void DrawProgressBar(Graphics graphics, int left, int y, int width, int value, int maximum, int[] ticks,
            ProgressPalette palette)
        {
            if (width <= 0) return;
            int Position(int level) => (int)Math.Round((width - 1) * (double)level / maximum);
            using (var track = new SolidBrush(palette.Track))
                graphics.FillRectangle(track, left, y, width, ProgressBarThickness);
            if (value > 0) graphics.FillRectangle(Brushes.DodgerBlue, left, y, Position(value) + 1, ProgressBarThickness);
            using (var marker = new Pen(palette.TrackTick))
                foreach (int tick in ticks)
                {
                    int x = left + Position(tick);
                    graphics.DrawLine(marker, x, y - 2, x, y + 5);
                }
        }

        private static void StyleProgressButton(ButtonBase button, ProgressPalette palette)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.BackColor = palette.Button;
            button.ForeColor = palette.Text;
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.ButtonHover;
            button.FlatAppearance.MouseDownBackColor = palette.ButtonChecked;
            button.FlatAppearance.CheckedBackColor = palette.ButtonChecked;
        }

        private sealed class ProgressToggleButton : CheckBox
        {
            public ProgressToggleButton()
            {
                Appearance = Appearance.Button;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                bool hovered = Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
                Color background = Checked && Enabled ? FlatAppearance.CheckedBackColor
                    : hovered ? FlatAppearance.MouseOverBackColor : BackColor;
                using (var fill = new SolidBrush(background))
                    e.Graphics.FillRectangle(fill, ClientRectangle);
                ControlPaint.DrawBorder(e.Graphics, ClientRectangle, FlatAppearance.BorderColor, ButtonBorderStyle.Solid);
                TextRenderer.DrawText(e.Graphics, Text, Font, Rectangle.Inflate(ClientRectangle, -5, 0), ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -3, -3),
                        ForeColor, background);
            }
        }

        private ProgressDropDownButton openProgressDropDown;

        private sealed class ProgressDropDownButton : Form1.SingleClickButton
        {
            private readonly GameProgressForm owner;
            private ContextMenuStrip openMenu;
            private bool darkPalette;
            public Func<ContextMenuStrip> BuildMenu { get; set; }

            public ProgressDropDownButton(GameProgressForm owner)
            {
                this.owner = owner;
                SingleLineCaption = true;
                DrawDropDownArrow = true;
                Padding = new Padding(0, 0, 12, 0);
                Height = 27;
                EnabledChanged += (sender, args) => { if (!Enabled) CloseMenu(); };
                VisibleChanged += (sender, args) => { if (!Visible) CloseMenu(); };
                LocationChanged += (sender, args) => CloseMenu();
            }

            public void SetTheme(ProgressPalette palette)
            {
                CloseMenu();
                darkPalette = palette.Dark;
                StyleProgressButton(this, palette);
            }

            public void SetChoices(string[] captions, int selected, Action<int> select)
            {
                CloseMenu();
                Text = captions[selected];
                AccessibleDescription = Text;
                BuildMenu = () =>
                {
                    var menu = Form1.CreateProgressPopupMenu(darkPalette);
                    for (int i = 0; i < captions.Length; i++)
                    {
                        int index = i;
                        var item = new ToolStripMenuItem(captions[i]) { Checked = i == selected };
                        item.Click += (sender, args) => select(index);
                        menu.Items.Add(item);
                    }
                    return menu;
                };
            }

            public void CloseMenu()
            {
                if (openMenu != null && !openMenu.IsDisposed) openMenu.Close();
            }

            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                ToggleMenu();
            }

            protected override bool ProcessCmdKey(ref Message message, Keys keyData)
            {
                if (Enabled && (keyData == Keys.F4 || keyData == (Keys.Alt | Keys.Down) || keyData == Keys.Down))
                {
                    ToggleMenu();
                    return true;
                }
                return base.ProcessCmdKey(ref message, keyData);
            }

            private void ToggleMenu()
            {
                if (openMenu != null)
                {
                    CloseMenu();
                    return;
                }
                if (!Enabled || BuildMenu == null) return;
                owner.openProgressDropDown?.CloseMenu();
                var menu = BuildMenu();
                menu.MinimumSize = new Size(Width, 0);
                menu.Opened += (sender, args) =>
                {
                    // Measure against the final popup width, including any space added for long item captions.
                    menu.SuspendLayout();
                    try
                    {
                        foreach (ToolStripMenuItem item in menu.Items.OfType<ToolStripMenuItem>())
                        {
                            int rowWidth = menu.ClientSize.Width - menu.Padding.Right - item.Bounds.Left;
                            item.AutoSize = false;
                            item.Size = new Size(Math.Max(1, rowWidth), item.Height);
                        }
                    }
                    finally
                    {
                        menu.ResumeLayout(true);
                    }
                };
                var filter = new Form1.PopupOutsideClickMessageFilter(
                    () => menu.Visible, () => menu.Bounds, handle => IsHandleCreated && handle == Handle,
                    () => Rectangle.Empty, () => menu.Close(), handle => menu.Close(), closeOnOutsideWheel: true);
                openMenu = menu;
                owner.openProgressDropDown = this;
                menu.Closed += (sender, args) =>
                {
                    Application.RemoveMessageFilter(filter);
                    openMenu = null;
                    if (owner.openProgressDropDown == this) owner.openProgressDropDown = null;
                    // Finish WinForms item-click dispatch before destroying the popup handle.
                    if (IsHandleCreated && !Disposing) BeginInvoke((MethodInvoker)menu.Dispose);
                    else menu.Dispose();
                };
                Application.AddMessageFilter(filter);
                menu.Show(this, new Point(0, Height));
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) CloseMenu();
                base.Dispose(disposing);
            }
        }

        // The viewport owns scrolling. Only row geometry spans the full list.
        private sealed class VirtualProgressRows : Control
        {
            private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
            private const int RecordCheckSize = 18;
            private const int CompactCheckTop = 3;
            private const int CompactFloorGap = 6;
            private const int RowContentInset = 3;
            private const int IndentedInset = 21;
            private readonly GameProgressForm owner;
            private readonly BufferedProgressPage viewport;
            private Color muted => owner.palette.Muted;
            private readonly string heading;
            private bool compact;
            private readonly bool showFloors;
            private readonly bool showFloorCaption;
            private readonly bool showCurrent;
            private readonly bool showEver;
            private readonly bool fixedHeader;
            private readonly List<ProgressNumber> floorFields = new List<ProgressNumber>();
            private readonly ThemeToolTip tips = new ThemeToolTip();
            private readonly List<ProgressDropDownButton> choices = new List<ProgressDropDownButton>();
            private bool Records => heading != null;
            private bool BesideTitle(Entry entry) => !Records || entry.CheckboxBesideTitle || entry.IsNumber || entry.SetupOptions != null;
            private bool hasColumnRows;
            private string DescriptionFor(Entry entry) => entry.Description == null ? null : owner.T(entry.Description);

            private bool hasEverCaption;
            private bool hasCurrentCaption;
            private int HeaderHeight => hasColumnRows ? (compact && !showFloors ? 19 : MilestoneHeadingHeight + 6) : 0;
            private Control fixedHeaderControl;
            private int RowsTop => fixedHeader ? 0 : HeaderHeight;
            private string TitleFor(Entry entry) =>
                (entry.IsCondition ? "ⓘ  " : "") +
                ((compact ? entry.CompactTitle : null) ?? entry.Title);
            private readonly Font bold;
            private readonly Font badgeFont;
            private readonly Dictionary<Font, Dictionary<string, Size>> singleLineSizes = new Dictionary<Font, Dictionary<string, Size>>();
            private readonly List<CheckBox> checks = new List<CheckBox>();
            private readonly Dictionary<CheckBox, bool> checkScopes = new Dictionary<CheckBox, bool>();
            private readonly Dictionary<int, List<ProgressRow>> layouts = new Dictionary<int, List<ProgressRow>>();
            private List<Entry> items = new List<Entry>();
            private bool binding;

            private sealed class ProgressRow
            {
                public Entry Entry;
                public int Top, Bottom, FloorTop;
                public Rectangle Title, Description, Acquisition, Warning, Choice;
                public string Detail;
                public readonly List<KeyValuePair<string, Rectangle>> Badges = new List<KeyValuePair<string, Rectangle>>();
            }

            public VirtualProgressRows(GameProgressForm owner, BufferedProgressPage viewport, Control stack,
                string heading, bool compact, bool showFloors = false, bool showCurrent = true, bool fixedHeader = false,
                bool showEver = true, bool showFloorCaption = true)
            {
                this.showFloors = showFloors;
                this.showFloorCaption = showFloorCaption;
                this.showCurrent = heading != null && showCurrent;
                this.showEver = showEver;
                this.heading = heading;
                this.compact = compact;
                this.fixedHeader = fixedHeader;
                this.owner = owner;
                tips.SetDarkPalette(owner.palette.Dark);
                RefreshAnchorToolTips();
                this.viewport = viewport;
                bold = owner.interfaceFonts.Get(owner.Font.SizeInPoints, FontStyle.Bold);
                badgeFont = owner.interfaceFonts.Get(owner.Font.SizeInPoints * 0.85f);
                owner.LanguageChanged += RefreshLanguage;
                owner.PaletteChanged += RefreshTheme;
                owner.AnchorEmbeddingChanged += RefreshAnchorToolTips;
                AutoSize = true;
                Dock = DockStyle.Fill;
                Margin = Padding.Empty;
                TabStop = false;
                SetStyle(ControlStyles.Selectable, false);
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
                // Scrolling moves the entire stack, including wheel and keyboard scrolling.
                stack.LocationChanged += (sender, args) => RefreshChecks();
                viewport.ClientSizeChanged += (sender, args) => RefreshChecks();
                viewport.Layout += (sender, args) => RefreshChecks();
                VisibleChanged += (sender, args) => RefreshChecks();
                SizeChanged += (sender, args) => RefreshChecks();
                LocationChanged += (sender, args) => RefreshChecks();
            }

            public Control CreateFixedHeader()
            {
                var header = new BufferedProgressPanel { Dock = DockStyle.Top, Height = HeaderHeight, Visible = hasColumnRows, Margin = Padding.Empty };
                fixedHeaderControl = header;
                header.Paint += (sender, args) => PaintHeader(args.Graphics);
                SizeChanged += (sender, args) => header.Invalidate();
                owner.LanguageChanged += header.Invalidate;
                owner.PaletteChanged += header.Invalidate;
                header.Disposed += (sender, args) =>
                {
                    owner.LanguageChanged -= header.Invalidate;
                    owner.PaletteChanged -= header.Invalidate;
                };
                return header;
            }

            public void SetCompact(bool value)
            {
                if (compact == value) return;
                compact = value;
                if (fixedHeaderControl != null) fixedHeaderControl.Height = HeaderHeight;
                tips.SetWrappedToolTip(this, null);
                RefreshLanguage();
            }

            private void RefreshAnchorToolTips()
            {
                // In Anchor Mode the game can keep focus while the pointer is over a row.
                tips.ShowAlways = owner.anchorEmbedded;
            }

            private void RefreshTheme()
            {
                tips.SetDarkPalette(owner.palette.Dark);
                foreach (var choice in choices)
                {
                    choice.SetTheme(owner.palette);
                    if (choice.Tag is Entry entry && entry.IsFloorPrerequisite) choice.BackColor = owner.palette.Surface;
                }
                foreach (var field in floorFields) field.SetTheme(owner.palette);
                foreach (var check in checks) { check.ForeColor = owner.palette.Text; check.Invalidate(); }
                Invalidate();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    owner.LanguageChanged -= RefreshLanguage;
                    owner.PaletteChanged -= RefreshTheme;
                    owner.AnchorEmbeddingChanged -= RefreshAnchorToolTips;
                    tips.Dispose();
                }
                base.Dispose(disposing);
            }

            private void RefreshLanguage()
            {
                foreach (var choice in choices) choice.CloseMenu();
                layouts.Clear();
                RefreshChecks();
                Invalidate();
            }

            public void SetItems(List<Entry> matches)
            {
                items = matches;
                var columnRows = matches.Where(entry => !BesideTitle(entry) && !entry.IsCondition).ToList();
                hasColumnRows = columnRows.Count > 0;
                hasEverCaption = columnRows.Any(entry => ShowsCheck(entry, false));
                hasCurrentCaption = columnRows.Any(entry => ShowsCheck(entry, true));
                layouts.Clear();
                if (fixedHeaderControl != null)
                {
                    fixedHeaderControl.Height = HeaderHeight;
                    fixedHeaderControl.Visible = hasColumnRows;
                    fixedHeaderControl.Invalidate();
                }
                RefreshChecks();
                Invalidate();
            }

            private List<ProgressRow> Rows(int width)
            {
                if (layouts.TryGetValue(width, out var rows)) return rows;
                rows = MeasureRows(width);
                if (layouts.Count >= 24) layouts.Clear();
                layouts.Add(width, rows);
                return rows;
            }

            private Size Measure(string text, Font font, int width)
            {
                if (!singleLineSizes.TryGetValue(font, out var sizes))
                {
                    sizes = new Dictionary<string, Size>();
                    singleLineSizes.Add(font, sizes);
                }
                if (!sizes.TryGetValue(text, out Size natural))
                {
                    natural = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix);
                    sizes.Add(text, natural);
                }
                return natural.Width <= width ? natural :
                    TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue), Wrap);
            }

            private List<ProgressRow> MeasureRows(int width)
            {
                var rows = new List<ProgressRow>();
                var columns = StatusWidths(width);
                int textRight = width - columns.Ever - columns.Current;
                int textWidth = Math.Max(1, textRight - 3);
                int noteLeft = 0;
                int noteWidth = textWidth;
                int y = RowsTop;
                Rectangle Note(string text, int gap)
                {
                    if (string.IsNullOrWhiteSpace(text)) return Rectangle.Empty;
                    int height = Measure(text, Font, noteWidth).Height;
                    var bounds = new Rectangle(noteLeft, y, noteWidth, height);
                    y += height + gap;
                    return bounds;
                }
                void AddChoice(ProgressRow row)
                {
                    if (row.Entry.IsCondition || (row.Entry.FloorChoice == null && !row.Entry.IsFloorPrerequisite)) return;
                    int left = compact && showFloors ? row.Title.Left : RowContentInset;
                    row.Choice = new Rectangle(left, y, Math.Max(1, textWidth - left), 27);
                    y = row.Choice.Bottom + 4;
                }
                foreach (Entry entry in items)
                {
                    var row = new ProgressRow { Entry = entry, Top = y };
                    string titleText = TitleFor(entry);
                    int indent = entry.Indented ? IndentedInset : 0;
                    if (entry.SetupOptions != null)
                    {
                        int left = RowContentInset + indent;
                        int split = width * 43 / 100;
                        int titleWidth = Math.Max(1, split - left - 6);
                        int titleHeight = Measure(titleText, Font, titleWidth).Height;
                        int height = Math.Max(26, titleHeight);
                        row.Title = new Rectangle(left, y + 3 + (height - titleHeight) / 2, titleWidth, titleHeight);
                        row.Choice = new Rectangle(split, y + 3 + (height - 26) / 2, Math.Max(1, width - split - 3), 26);
                        y += height + 6;
                        row.Detail = DescriptionFor(entry) ?? "";
                        if (!compact)
                        {
                            noteLeft = left;
                            noteWidth = Math.Max(1, width - left - 3);
                            row.Description = Note(DescriptionFor(entry), 3);
                        }
                        row.Bottom = y;
                        rows.Add(row);
                        continue;
                    }
                    bool besideTitle = BesideTitle(entry);
                    if (compact || besideTitle)
                    {
                        string description = DescriptionFor(entry);
                        int left = RowContentInset + indent;
                        int right = (entry.IsNumber ? width - 65 : besideTitle ? width : textRight) - (compact ? 23 : 3);
                        string badges = string.Join(" · ", GetBadges(entry));
                        row.Detail = string.Join(Environment.NewLine, new[] { badges, description, entry.Acquisition, entry.Warning }
                            .Where(part => !string.IsNullOrWhiteSpace(part)));
                        int height = compact && (!besideTitle || entry.IsCondition) ? 15 : 19;
                        if (besideTitle && badges.Length > 0)
                        {
                            Size size = Measure(badges, badgeFont, Math.Max(1, width / 3));
                            right -= size.Width + 10;
                            row.Badges.Add(new KeyValuePair<string, Rectangle>(badges,
                                new Rectangle(right + 4, y + 3, size.Width + 6, size.Height + 2)));
                            height = Math.Max(height, size.Height + 2);
                        }
                        int available = Math.Max(1, right - left);
                        height = Math.Max(height, Measure(titleText, Font, Math.Max(1, available - (besideTitle && !entry.IsNumber ? 21 : 0))).Height);
                        if (entry.IsNumber) height = Math.Max(height, 24);
                        row.Title = new Rectangle(left, y + 3, available, height);
                        y += height + (compact ? 5 : 7);
                        if (!compact)
                        {
                            noteLeft = left + (entry.IsNumber ? 0 : 20);
                            noteWidth = Math.Max(1, width - noteLeft);
                            row.Description = Note(description, string.IsNullOrEmpty(entry.Warning) ? 5 : 2);
                            row.Acquisition = Note(entry.Acquisition, 3);
                            row.Warning = Note(entry.Warning, 3);
                        }
                        row.FloorTop = entry.IsNumber ? row.Top + 3 : compact
                            ? Math.Max(y, row.Top + CompactCheckTop + RecordCheckSize + CompactFloorGap)
                            : y;
                        if (entry.MaxFloor > 0) y = row.FloorTop + 29;
                        AddChoice(row);
                        row.Bottom = y;
                        rows.Add(row);
                        continue;
                    }
                    y += 12;
                    int availableText = Math.Max(1, textWidth - indent);
                    Size title = Measure(titleText, bold, availableText);
                    row.Title = new Rectangle(indent, y, Math.Min(availableText, title.Width), title.Height);
                    int x = row.Title.Right + 5;
                    int lineBottom = row.Title.Bottom;
                    foreach (string badge in GetBadges(entry))
                    {
                        Size size = Measure(badge, badgeFont, Math.Max(1, availableText - 4));
                        size.Width = Math.Min(availableText, size.Width + 4);
                        size.Height += 2;
                        if (x + size.Width > textWidth)
                        {
                            x = indent;
                            y = lineBottom + 2;
                        }
                        var bounds = new Rectangle(new Point(x, y), size);
                        row.Badges.Add(new KeyValuePair<string, Rectangle>(badge, bounds));
                        lineBottom = Math.Max(lineBottom, bounds.Bottom);
                        x = bounds.Right + 3;
                    }
                    y = Math.Max(row.Top + 12 + RecordCheckSize + 3, lineBottom + 4);
                    noteLeft = indent;
                    noteWidth = availableText;
                    row.Description = Note(DescriptionFor(entry), string.IsNullOrEmpty(entry.Warning) ? 4 : 8);
                    row.Acquisition = Note(string.IsNullOrWhiteSpace(entry.Acquisition) ? null :
                        owner.Format("Get: {0}", entry.Acquisition), 5);
                    row.Warning = Note(entry.Warning, 8);
                    if (string.IsNullOrEmpty(entry.Acquisition) && string.IsNullOrEmpty(entry.CounterId)) y += 4;
                    AddChoice(row);
                    row.FloorTop = row.Top + 34;
                    if (entry.MaxFloor > 0)
                        y = Math.Max(row.Top + 64, y + 16);
                    row.Bottom = y;
                    rows.Add(row);
                }
                return rows;
            }

            public override Size GetPreferredSize(Size proposedSize)
            {
                int width = proposedSize.Width > 1 ? proposedSize.Width : 360;
                var rows = Rows(width);
                return new Size(width, rows.Count == 0 ? RowsTop : rows.Last().Bottom);
            }

            private Rectangle ViewBounds()
            {
                return RectangleToClient(viewport.RectangleToScreen(viewport.ClientRectangle));
            }

            private string StatusCaption(bool current) =>
                owner.T(!current ? "Ever" : showFloors && showFloorCaption ? "This run /\nfloor" : "This run");

            private (int Ever, int Current) StatusWidths(int width)
            {
                int normalWidth = compact && !showFloors ? 52 : StatusColumnWidth;
                // Restore the regular spacing as the text column gets wider.
                double spacing = Math.Max(0, Math.Min(1, (width - 240) / 120.0));
                int ColumnWidth(bool current)
                {
                    int controlsWidth = current && showFloors ? ProgressNumberWidth : RecordCheckSize;
                    int minimum = Math.Max(controlsWidth, Measure(StatusCaption(current), Font, int.MaxValue).Width) + 4;
                    return minimum + (int)Math.Round(Math.Max(0, normalWidth - minimum) * spacing);
                }
                return (showEver ? ColumnWidth(false) : 0, showCurrent ? ColumnWidth(true) : 0);
            }

            private Rectangle StatusColumn(bool current)
            {
                var columns = StatusWidths(Width);
                return current
                    ? new Rectangle(Width - columns.Current, 0, columns.Current, HeaderHeight)
                    : new Rectangle(Width - columns.Current - columns.Ever, 0, columns.Ever, HeaderHeight);
            }

            private IEnumerable<ProgressRow> VisibleRows(Rectangle view)
            {
                var rows = Rows(Width);
                int start = 0;
                int end = rows.Count;
                while (start < end)
                {
                    int middle = start + (end - start) / 2;
                    if (rows[middle].Bottom <= view.Top) start = middle + 1;
                    else end = middle;
                }
                for (int i = start; i < rows.Count && rows[i].Top < view.Bottom; i++)
                    yield return rows[i];
            }

            private void PaintHeader(Graphics graphics)
            {
                if (!hasColumnRows) return;
                const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsTranslateTransform;
                int headingWidth = Math.Max(0, StatusColumn(false).Left);
                TextRenderer.DrawText(graphics, owner.T(heading), Font, new Rectangle(0, 0, headingWidth, HeaderHeight),
                    muted, flags | TextFormatFlags.EndEllipsis);
                for (int column = showEver ? 0 : 1; column < (showCurrent ? 2 : 1); column++)
                {
                    bool current = column == 1;
                    if (current ? !hasCurrentCaption : !hasEverCaption) continue;
                    bool floorCaption = current && showFloors && showFloorCaption;
                    TextRenderer.DrawText(graphics, StatusCaption(current), Font, StatusColumn(current),
                        muted, (floorCaption ? flags & ~TextFormatFlags.SingleLine : flags) | TextFormatFlags.HorizontalCenter);
                }
            }

            protected override void OnPaintBackground(PaintEventArgs e) { }

            protected override void OnPaint(PaintEventArgs e)
            {
                var clip = Rectangle.Intersect(e.ClipRectangle, ViewBounds());
                if (clip.IsEmpty) return;
                // Buffer only the visible rows, even when the list is thousands of pixels tall.
                var capacity = owner.rowBuffer.MaximumBuffer;
                if (clip.Width >= capacity.Width || clip.Height >= capacity.Height)
                    owner.rowBuffer.MaximumBuffer = new Size(Math.Max(capacity.Width, clip.Width + 1),
                        Math.Max(capacity.Height, clip.Height + 1));
                using (var buffer = owner.rowBuffer.Allocate(e.Graphics, clip))
                {
                    using (var background = new SolidBrush(BackColor))
                        buffer.Graphics.FillRectangle(background, clip);
                    PaintRows(buffer.Graphics, clip);
                    buffer.Render(e.Graphics);
                }
            }

            private void PaintRows(Graphics graphics, Rectangle clip)
            {
                const TextFormatFlags rowTextFlags = Wrap | TextFormatFlags.PreserveGraphicsTranslateTransform;
                if (!fixedHeader && Records && clip.Top < HeaderHeight) PaintHeader(graphics);
                using (var divider = new Pen(owner.palette.Divider))
                using (var badgeBrush = new SolidBrush(owner.palette.Badge))
                foreach (var row in VisibleRows(clip))
                {
                    bool besideTitle = BesideTitle(row.Entry);
                    if (!besideTitle && !compact && !row.Entry.Indented)
                        graphics.DrawLine(divider, 0, row.Top + 2, Width, row.Top + 2);
                    if (!besideTitle || row.Entry.IsCondition || row.Entry.IsNumber || row.Entry.SetupOptions != null)
                    {
                        var titleFlags = compact && showFloors ? rowTextFlags | TextFormatFlags.NoPadding : rowTextFlags;
                        TextRenderer.DrawText(graphics, TitleFor(row.Entry), compact || besideTitle ? Font : bold, row.Title,
                            row.Entry.IsCondition ? muted : ForeColor, titleFlags);
                    }
                    if (compact && row.Detail.Length > 0 && row.Entry.SetupOptions == null)
                    {
                        bool warning = !string.IsNullOrWhiteSpace(row.Entry.Warning);
                        TextRenderer.DrawText(graphics, warning ? "⚠" : "ⓘ", Font,
                            new Rectangle(row.Entry.IsNumber ? Width - 88 : besideTitle ? Width - 23 : row.Title.Right,
                                row.Title.Top, 23, row.Title.Height),
                            warning ? owner.palette.Warning : muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                            TextFormatFlags.PreserveGraphicsTranslateTransform);
                    }
                    foreach (var badge in row.Badges)
                    {
                        graphics.FillRectangle(badgeBrush, badge.Value);
                        TextRenderer.DrawText(graphics, badge.Key, badgeFont, Rectangle.Inflate(badge.Value, -2, -1), muted, rowTextFlags);
                    }
                    if (row.Entry.MaxFloor > 0) DrawFloorBar(graphics, row);
                    if (!row.Description.IsEmpty) TextRenderer.DrawText(graphics, DescriptionFor(row.Entry), Font, row.Description, muted, rowTextFlags);
                    if (!row.Acquisition.IsEmpty) TextRenderer.DrawText(graphics,
                        besideTitle ? row.Entry.Acquisition : owner.Format("Get: {0}", row.Entry.Acquisition),
                        Font, row.Acquisition, muted, rowTextFlags);
                    if (!row.Warning.IsEmpty) TextRenderer.DrawText(graphics, (besideTitle ? "⚠ " : "") + row.Entry.Warning,
                        Font, row.Warning, owner.palette.Warning, rowTextFlags);
                }
            }

            private void DrawFloorBar(Graphics graphics, ProgressRow row)
            {
                bool besideTitle = BesideTitle(row.Entry);
                int left = besideTitle || (compact && showFloors) ? row.Title.Left : RowContentInset;
                int width = Math.Max(1, StatusColumn(besideTitle).Left - left - 4);
                int fieldHeight = floorFields.Count > 0 ? floorFields[0].Height : Font.Height + 4;
                int top = compact ? row.FloorTop + (fieldHeight - ProgressBarThickness) / 2 : row.Bottom - 13;
                DrawProgressBar(graphics, left, top, width, owner.FloorFor(row.Entry),
                    row.Entry.MaxFloor, row.Entry.RewardFloors ?? Array.Empty<int>(), owner.palette);
            }

            private void BindNumber(ProgressRow row, int tabIndex)
            {
                Entry entry = row.Entry;
                var field = floorFields.FirstOrDefault(control => (string)control.Tag == entry.Id);
                if (field == null)
                {
                    field = floorFields.FirstOrDefault(control => control.Tag == null);
                    if (field == null)
                    {
                        field = new ProgressNumber();
                        field.SetTheme(owner.palette);
                        floorFields.Add(field);
                        Controls.Add(field);
                    }
                    field.Tag = entry.Id;
                    string name = entry.IsNumber ? owner.T(entry.Title) :
                        entry.Title + " · progress (0–" + entry.MaxFloor + ")";
                    if (entry.IsNumber) field.Bind(name, () => owner.NumberFor(entry), value => owner.SetNumber(entry, value),
                        blankWhenZero: entry.OptionalNumber);
                    else field.Bind(name, () => owner.FloorFor(entry), value => owner.SetFloor(entry, value));
                    foreach (Control part in field.Controls) tips.SetWrappedToolTip(part, name);
                }
                else if (!field.ContainsFocus) field.RefreshValue();
                field.TabIndex = tabIndex;
                Rectangle column = StatusColumn(true);
                int x = entry.IsNumber ? Width - field.Width - 3 : column.Left + (column.Width - field.Width) / 2;
                field.Location = new Point(x, row.FloorTop);
                field.Visible = true;
            }

            public void RefreshProgress()
            {
                RefreshChecks();
                foreach (var field in floorFields.Where(control => control.Visible)) field.RefreshValue();
                Invalidate();
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (!compact) return;
                string detail = VisibleRows(new Rectangle(e.X, e.Y, 1, 1)).FirstOrDefault()?.Detail;
                tips.SetWrappedToolTip(this, detail);
            }

            private void BindChoice(ProgressRow row, int index, int tabIndex)
            {
                if (index == choices.Count)
                {
                    var button = new ProgressDropDownButton(owner);
                    button.SetTheme(owner.palette);
                    button.BuildMenu = () => BuildChoiceMenu((Entry)button.Tag);
                    choices.Add(button);
                    Controls.Add(button);
                }
                var control = choices[index];
                var entry = row.Entry;
                if (control.Tag != entry) control.CloseMenu();
                control.Tag = entry;
                control.TabIndex = tabIndex;
                control.Bounds = row.Choice;
                control.DrawCaptionBorder = !entry.IsFloorPrerequisite;
                control.BackColor = entry.IsFloorPrerequisite ? owner.palette.Surface : owner.palette.Button;
                if (entry.SetupOptions != null)
                {
                    owner.setupSelections.TryGetValue(entry.Id, out string selection);
                    var options = owner.AvailableSetupOptions(entry).ToList();
                    control.Text = options.FirstOrDefault(option => option.Id == selection)?.Title ?? owner.T("Not recorded");
                    control.Enabled = options.Count > 0;
                    control.AccessibleName = entry.Title;
                    tips.SetWrappedToolTip(control, compact ? row.Detail : null);
                }
                else if (entry.IsFloorPrerequisite)
                {
                    control.Text = owner.manualAcquisitionSources.TryGetValue(entry.Id, out string recorded)
                        ? owner.Format("Obtained via: {0}", owner.T(recorded))
                        : owner.T("Obtained via…");
                    control.Width = Math.Min(row.Choice.Width,
                        TextRenderer.MeasureText(control.Text, control.Font).Width + control.Padding.Right + 8);
                    control.Enabled = true;
                }
                else
                {
                    var choice = entry.FloorChoice;
                    var selected = choice.Options.FirstOrDefault(option => owner.completedThisPlaythrough.Contains(option.Id));
                    control.Text = owner.Format("{0}F: {1}", choice.Floor, selected?.Title ?? owner.T("Choose reward"));
                    control.Enabled = owner.FloorFor(entry) >= choice.Floor;
                }
                if (entry.SetupOptions == null)
                {
                    control.AccessibleName = entry.Title + ", " + control.Text;
                    tips.SetWrappedToolTip(control, null);
                }
                control.Visible = true;
            }

            private ContextMenuStrip BuildChoiceMenu(Entry entry)
            {
                var menu = Form1.CreateProgressPopupMenu(owner.palette.Dark);
                if (entry.SetupOptions != null)
                {
                    owner.setupSelections.TryGetValue(entry.Id, out string selection);
                    menu.Items.Add(new ToolStripMenuItem(owner.T("Not recorded")) { Checked = selection == null });
                    menu.Items[0].Click += (sender, args) => owner.SetSetupSelection(entry, null);
                    foreach (var option in owner.AvailableSetupOptions(entry))
                    {
                        var item = new ToolStripMenuItem(option.Title) { Checked = option.Id == selection };
                        item.Click += (sender, args) => owner.SetSetupSelection(entry, option.Id);
                        menu.Items.Add(item);
                    }
                    return menu;
                }
                if (entry.IsFloorPrerequisite)
                {
                    owner.manualAcquisitionSources.TryGetValue(entry.Id, out string recorded);
                    bool inferred = owner.IsEarnedAtFloor(entry);
                    var dungeon = owner.byId[entry.EarnedAtDungeonId];
                    foreach (string source in ManualFloorSources(entry))
                    {
                        var manual = new ToolStripMenuItem(owner.T(source)) { Checked = recorded == source };
                        manual.Click += (sender, args) => owner.SetManualFloorAccess(entry, source);
                        menu.Items.Add(manual);
                    }
                    var fromFloor = new ToolStripMenuItem(owner.Format("From {0} ({1}F+)", dungeon.Title, entry.EarnedAtFloor))
                    {
                        Checked = inferred && recorded == null
                    };
                    fromFloor.Click += (sender, args) => owner.SetFloorReward(entry, true);
                    menu.Items.Add(fromFloor);
                    if (recorded != null && !inferred)
                        menu.Items.Add(owner.T("Clear recorded source"), null, (sender, args) => owner.SetManualFloorAccess(entry, null));
                }
                else
                {
                    foreach (var option in entry.FloorChoice.Options)
                    {
                        var item = new ToolStripMenuItem(!option.HideEverSuffix && owner.completed.Contains(option.Id)
                            ? owner.Format("{0} (Ever)", option.Title) : option.Title)
                        {
                            Checked = owner.completedThisPlaythrough.Contains(option.Id)
                        };
                        item.Click += (sender, args) => owner.SetFloorChoice(entry, option.Id);
                        menu.Items.Add(item);
                    }
                    menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add(owner.T("Clear choice this run"), null, (sender, args) => owner.SetFloorChoice(entry, null));
                }
                return menu;
            }

            public void RefreshChecks()
            {
                if (binding || IsDisposed || !Visible || !IsHandleCreated || Width <= 0) return;
                binding = true;
                SuspendLayout();
                try
                {
                    var view = ViewBounds();
                    foreach (var field in floorFields)
                    {
                        if (field.Tag == null || VisibleRows(view).Any(row => row.Entry.Id == (string)field.Tag)) continue;
                        if (field.ContainsFocus) field.CommitPending();
                        field.Visible = false;
                        field.Tag = null;
                    }
                    var visibleRows = VisibleRows(view).ToArray();
                    var visibleIds = new HashSet<string>(visibleRows.Select(row => row.Entry.Id), StringComparer.Ordinal);
                    // Keep the controls for rows that remain visible as the viewport moves.
                    var retainedChecks = new Dictionary<(string Id, bool Current), CheckBox>();
                    var reusableChecks = new Queue<CheckBox>();
                    foreach (var check in checks)
                    {
                        if (check.Visible && check.Tag is string id && visibleIds.Contains(id))
                            retainedChecks.Add((id, checkScopes[check]), check);
                        else
                            reusableChecks.Enqueue(check);
                    }
                    int usedChoices = 0;
                    int rowTabIndex = 0;
                    foreach (var row in visibleRows)
                    {
                        if (row.Entry.IsNumber) BindNumber(row, rowTabIndex + 2);
                        else if (row.Entry.SetupOptions != null) BindChoice(row, usedChoices++, rowTabIndex + 3);
                        else if (!row.Entry.IsCondition)
                        {
                            if (BesideTitle(row.Entry))
                                Bind(row, row.Entry.TrackCurrentPlaythrough, rowTabIndex, retainedChecks, reusableChecks);
                            else
                            {
                                if (ShowsCheck(row.Entry, false)) Bind(row, false, rowTabIndex, retainedChecks, reusableChecks);
                                if (ShowsCheck(row.Entry, true)) Bind(row, true, rowTabIndex + 1, retainedChecks, reusableChecks);
                            }
                            if (row.Entry.MaxFloor > 0) BindNumber(row, rowTabIndex + 2);
                            if (!row.Choice.IsEmpty) BindChoice(row, usedChoices++, rowTabIndex + 3);
                        }
                        rowTabIndex += 4;
                    }
                    for (int i = usedChoices; i < choices.Count; i++)
                        choices[i].Visible = false;
                    foreach (var check in reusableChecks)
                        check.Visible = false;
                }
                finally
                {
                    ResumeLayout(false);
                    binding = false;
                }
            }

            private bool ShowsCheck(Entry entry, bool current) => current
                ? showCurrent && entry.TrackCurrentPlaythrough
                : showEver && entry.TrackEver;

            private void Bind(ProgressRow row, bool current, int tabIndex,
                Dictionary<(string Id, bool Current), CheckBox> retainedChecks, Queue<CheckBox> reusableChecks)
            {
                string id = row.Entry.Id;
                if (!retainedChecks.TryGetValue((id, current), out CheckBox check))
                {
                    if (reusableChecks.Count > 0) check = reusableChecks.Dequeue();
                    else
                    {
                        var box = new Form1.ModernCheckBox
                        {
                            UseDarkPalette = () => owner.palette.Dark, ForeColor = owner.palette.Text,
                            Size = new Size(RecordCheckSize, RecordCheckSize), CheckAlign = ContentAlignment.MiddleCenter
                        };
                        box.CheckedChanged += (sender, args) => Change(box, checkScopes[box]);
                        checks.Add(box);
                        Controls.Add(box);
                        check = box;
                    }
                }
                checkScopes[check] = current;
                check.TabIndex = tabIndex;
                check.Tag = id;
                bool besideTitle = BesideTitle(row.Entry);
                tips.SetWrappedToolTip(check, compact ? row.Detail : null);
                check.AccessibleName = besideTitle ? row.Entry.Title :
                    owner.Format(current ? "{0} completed in this playthrough" : "{0} completed at least once", row.Entry.Title);
                if (!besideTitle)
                {
                    check.CheckAlign = ContentAlignment.MiddleCenter;
                    check.Text = "";
                    check.Size = new Size(RecordCheckSize, RecordCheckSize);
                    Rectangle column = StatusColumn(current);
                    check.Location = new Point(column.Left + (column.Width - check.Width) / 2,
                        row.Top + (compact ? CompactCheckTop : 12));
                }
                else
                {
                    check.CheckAlign = ContentAlignment.MiddleLeft;
                    check.Text = TitleFor(row.Entry);
                    check.UseMnemonic = false;
                    check.Bounds = row.Title;
                }
                check.Enabled = current || owner.CanEditLifetimeRecord(row.Entry);
                check.Checked = current ? owner.IsCurrent(row.Entry) : owner.IsEver(row.Entry);
                check.Visible = true;
            }

            // Tab across the full filtered list, including rows outside the current pool.
            protected override bool ProcessDialogKey(Keys keyData)
            {

                if (keyData != Keys.Tab && keyData != (Keys.Shift | Keys.Tab))
                    return base.ProcessDialogKey(keyData);
                var field = floorFields.FirstOrDefault(control => control.ContainsFocus);
                var box = checks.FirstOrDefault(control => control.Focused);
                var choice = choices.FirstOrDefault(control => control.Focused);
                if (field == null && box == null && choice == null) return base.ProcessDialogKey(keyData);
                string id = choice != null ? ((Entry)choice.Tag).Id : (string)(field != null ? field.Tag : box.Tag);
                var rows = Rows(Width);
                int index = rows.FindIndex(row => row.Entry.Id == id);
                if (index < 0) return base.ProcessDialogKey(keyData);
                int columns = showFloors || rows.Any(row => row.Entry.IsFloorPrerequisite || row.Entry.IsNumber ||
                    row.Entry.SetupOptions != null) ? 4 : 2;
                int column = choice != null ? 3 : field != null ? 2 :
                    BesideTitle(rows[index].Entry) || !checkScopes[box] ? 0 : 1;
                int step = keyData == Keys.Tab ? 1 : -1;
                field?.CommitPending();
                for (int cell = index * columns + column + step; cell >= 0 && cell < rows.Count * columns; cell += step)
                {
                    var row = rows[cell / columns];
                    int target = cell % columns;
                    if (row.Entry.SetupOptions != null)
                    {
                        if (target != 3 || !owner.AvailableSetupOptions(row.Entry).Any()) continue;
                        Reveal(row);
                        return choices.First(control => control.Visible && control.Tag == row.Entry).Focus();
                    }
                    bool besideTitle = BesideTitle(row.Entry);
                    bool current = besideTitle ? row.Entry.TrackCurrentPlaythrough : target == 1;
                    if (row.Entry.IsCondition || (target < 2 && (row.Entry.IsNumber || (besideTitle ? target != 0 : !ShowsCheck(row.Entry, current)))) ||
                        (target == 2 && row.Entry.MaxFloor == 0 && !row.Entry.IsNumber)
                        || (target == 3 && !row.Entry.IsFloorPrerequisite &&
                            (row.Entry.FloorChoice == null || owner.FloorFor(row.Entry) < row.Entry.FloorChoice.Floor))
                        || (target < 2 && !current && !owner.CanEditLifetimeRecord(row.Entry))) continue;
                    Reveal(row);
                    if (target == 3)
                        return choices.First(control => control.Visible && control.Tag == row.Entry).Focus();
                    if (target == 2)
                    {
                        var number = floorFields.FirstOrDefault(control => (string)control.Tag == row.Entry.Id);
                        return number != null && number.SelectNextControl(null, true, true, true, false);
                    }
                    var targetBox = checks.FirstOrDefault(control =>
                        control.Visible && (string)control.Tag == row.Entry.Id && checkScopes[control] == current);
                    return targetBox != null && targetBox.Focus();
                }
                return base.ProcessDialogKey(keyData);
            }

            private void Reveal(ProgressRow row)
            {
                var view = ViewBounds();
                int delta = row.Top < view.Top ? row.Top - view.Top : Math.Max(0, row.Bottom - view.Bottom);
                if (delta != 0)
                    viewport.AutoScrollPosition = new Point(0, -viewport.AutoScrollPosition.Y + delta);
                RefreshChecks();
            }

            private void Change(CheckBox check, bool current)
            {
                if (binding) return;
                string id = (string)check.Tag;
                Entry entry = owner.byId[id];
                if (owner.LinkedCheckboxUpdatesPaused)
                {
                    owner.SetIndependentCheckbox(entry, current, check.Checked);
                    RefreshChecks();
                    return;
                }
                if (owner.HasObjectivePrerequisite(entry))
                {
                    owner.SetPrerequisiteCompletion(entry, current, check.Checked);
                    RefreshChecks();
                    return;
                }
                if (current && owner.HasMirroredCompletion(entry))
                {
                    owner.SetMirroredCompletion(entry, current, check.Checked);
                    RefreshChecks();
                    return;
                }
                if (current && owner.choiceOwners.TryGetValue(id, out Entry dungeon))
                {
                    owner.SetChoiceFromChecklist(entry, dungeon, check.Checked);
                    RefreshChecks();
                    return;
                }
                if (current && check.Checked && !string.IsNullOrEmpty(entry.RequiresChoiceId))
                {
                    owner.CompleteChoiceAction(entry);
                    RefreshChecks();
                    return;
                }
                if (current && !string.IsNullOrEmpty(entry.EarnedAtMilestoneId))
                {
                    owner.SetMilestoneReward(entry, check.Checked);
                    RefreshChecks();
                    return;
                }
                if (current && !string.IsNullOrEmpty(entry.EarnedAtDungeonId))
                {
                    if (check.Checked && entry.IsFloorPrerequisite)
                    {
                        Reveal(Rows(Width).First(row => row.Entry == entry));
                        choices.FirstOrDefault(control => control.Visible && control.Tag == entry)?.PerformClick();
                        return;
                    }
                    owner.SetFloorReward(entry, check.Checked);
                    RefreshChecks();
                    return;
                }
                if (current && entry.MaxFloor > 0)
                {
                    owner.SetFloor(entry, check.Checked ? entry.MaxFloor : entry.MaxFloor - 1);
                    RefreshProgress();
                    return;
                }
                if (current && !string.IsNullOrEmpty(entry.CounterId))
                {
                    owner.SetCount(entry.CounterId, check.Checked ? entry.Threshold : entry.Threshold - 1);
                    RefreshChecks();
                    return;
                }
                if (!current)
                {
                    owner.SetLifetimeRecord(entry, check.Checked);
                    RefreshChecks();
                    return;
                }
                var state = owner.completedThisPlaythrough;
                bool wasEver = owner.completed.Contains(id);
                if (check.Checked)
                {
                    state.Add(id);
                    if (entry.TrackEver) owner.completed.Add(id);
                }
                else state.Remove(id);
                if (owner.SaveProgress()) return;
                if (check.Checked) state.Remove(id); else state.Add(id);
                if (!wasEver) owner.completed.Remove(id);
                RefreshChecks();
            }
        }
    }
}
