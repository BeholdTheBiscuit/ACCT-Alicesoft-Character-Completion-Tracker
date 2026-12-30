using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;

namespace AcctDatabaseEditor
{
    internal sealed class GameProgressLayoutDialog : Form
    {
        private readonly List<GameProgressTab> tabs;
        private readonly Size dockedMinimumSize = new Size(930, 565);
        private readonly ListBox tabList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = "Tabs" };
        private readonly ListBox sectionList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = "Sections" };
        private readonly SplitContainer workspace = new WorkspaceDivider
        {
            Dock = DockStyle.Fill, Size = new Size(1130, 750), SplitterWidth = 6, SplitterDistance = 670,
            Panel1MinSize = 520, Panel2MinSize = 385, AccessibleName = "Editor and preview divider"
        };
        private readonly WorkspaceDivider editing = new WorkspaceDivider
        {
            Dock = DockStyle.Fill, Size = new Size(670, 750), Orientation = Orientation.Horizontal,
            SplitterWidth = 6, SplitterDistance = 245, Panel1MinSize = 185, Panel2MinSize = 270,
            AccessibleName = "Layout and contents divider"
        };
        private readonly Button togglePreview = new Button { Text = "Detach preview", AutoSize = true };
        private readonly Button toggleContents = new Button { Text = "Detach Contents", AutoSize = true };
        private readonly Panel workspaceBody = new WorkspaceSurface { Dock = DockStyle.Fill };
        private readonly Panel editorPane = new WorkspaceSurface { Dock = DockStyle.Fill };
        private readonly Panel previewPane = new WorkspaceSurface { Dock = DockStyle.Fill };
        private readonly TableLayoutPanel layoutPane;
        private int detachedPreviewWidth;
        private int detachedContentsHeight;
        private int? removedWorkspaceHeight;
        private Form floatingContents;
        private WorkspaceTransitionCover previewCover;
        private WorkspaceTransitionCover layoutListsCover;
        private bool redrawPending;
        private bool paneRedrawSuspended;
        private readonly Button apply = new Button { Text = "Apply workspace", AutoSize = true, DialogResult = DialogResult.OK };
        private readonly Button template = new Button { Text = "Use DaiAkuji layout template", AutoSize = true };
        private readonly Button addSection = new Button { Text = "Add…", AutoSize = true };
        private readonly Button removeTab = new Button { Text = "Remove", AccessibleName = "Remove tab", AutoSize = true };
        private readonly Button removeSection = new Button { Text = "Remove", AutoSize = true, AccessibleName = "Remove section" };
        private readonly Label validationCount = new Label
        {
            AutoSize = true, UseMnemonic = false, AccessibleName = "Workspace validation"
        };
        private readonly LinkLabel showValidationList = new LinkLabel { AutoSize = true, LinkBehavior = LinkBehavior.HoverUnderline };
        private readonly FlowLayoutPanel validationList = CreateValidationList();
        private readonly TableLayoutPanel validationPanel = new TableLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1, Visible = false
        };
        private List<WorkspaceIssue> validationIssues = new List<WorkspaceIssue>();
        private Form validationDialog;
        private FlowLayoutPanel validationDialogList;
        private const int InlineIssueLimit = 3;

        private sealed class WorkspaceIssue
        {
            public readonly GameProgressTab Tab;
            public readonly GameProgressSection Section;
            public readonly SimpleProgressObjective Row;
            public readonly string Path;
            public readonly string Message;
            public string Text => Path.Length == 0 ? Message : Path + Environment.NewLine + Message;

            public WorkspaceIssue(GameProgressTab tab, GameProgressSection section, SimpleProgressObjective row, string message)
            {
                Tab = tab;
                Section = section;
                Row = row;
                Message = message;
                Path = string.Join(" → ", new[] { tab?.Title, section?.Title,
                    row == null ? null : GameProgressContents.ObjectiveCaption(section, row) }
                    .Where(part => part != null));
            }
        }
        public GameProgressTab SelectedTab => tabList.SelectedItem as GameProgressTab;
        public GameProgressSection SelectedSection => sectionList.SelectedItem as GameProgressSection;
        public bool CancelRequested { get; private set; }
        public string PreviewValidationNotice => validationIssues.FirstOrDefault(issue => issue.Tab != null)?.Text;
        public event Action PreviewChanged;
        public event Action TogglePreviewRequested;
        public event Action<GameProgressTab, GameProgressSection, SimpleProgressObjective> CorrectionRequested;
        public event Action<IReadOnlyList<GameProgressSection>> SectionsRemoved;
        public Func<IReadOnlyList<GameProgressSection>, List<GameProgressTab>> ProjectRemoval { private get; set; }

        private readonly Func<List<GameProgressTab>, IEnumerable<(SimpleProgressObjective Row, string Message)>> profileLinkProblems;

        public GameProgressLayoutDialog(List<GameProgressTab> tabs,
            Func<List<GameProgressTab>, IEnumerable<(SimpleProgressObjective Row, string Message)>> profileLinkProblems)
        {
            this.tabs = tabs;
            this.profileLinkProblems = profileLinkProblems;
            Text = "Game Progress Workspace";
            ClientSize = new Size(1130, 785);
            MinimumSize = dockedMinimumSize;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowInTaskbar = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(12, 8, 12, 4) };
            layoutPane = layout;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var templateActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
            templateActions.Controls.Add(template);
            templateActions.Controls.Add(new Label
            {
                Text = "Creates empty tabs and sections.", AutoSize = true, Anchor = AnchorStyles.Left
            });
            layout.Controls.Add(templateActions, 0, 0);
            layout.SetColumnSpan(templateActions, 2);
            template.Click += (sender, args) => ApplyTemplate();
            layout.Controls.Add(new Label { Text = "Tabs", AutoSize = true, Margin = new Padding(3, 10, 3, 3) }, 0, 1);
            layout.Controls.Add(new Label { Text = "Sections", AutoSize = true, Margin = new Padding(3, 10, 3, 3) }, 1, 1);
            layout.Controls.Add(BuildList(tabList, new Control[]
            {
                MakeButton("Add…", AddTab), MakeButton("Rename…", RenameTab), removeTab,
                MakeButton("Up", () => MoveTab(-1)), MakeButton("Down", () => MoveTab(1))
            }), 0, 2);
            layout.Controls.Add(BuildList(sectionList, new Control[]
            {
                addSection, MakeButton("Rename…", RenameSection), removeSection,
                MakeButton("Up", () => MoveSection(-1)), MakeButton("Down", () => MoveSection(1))
            }), 1, 2);
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(8, 3, 8, 3), WrapContents = false
            };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            footer.Controls.Add(cancel);
            footer.Controls.Add(apply);
            footer.Controls.Add(togglePreview);
            footer.Controls.Add(toggleContents);
            togglePreview.Click += (sender, args) => TogglePreviewRequested?.Invoke();
            validationPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            validationPanel.Controls.Add(validationCount);
            validationPanel.Controls.Add(validationList);
            validationPanel.Controls.Add(showValidationList);
            validationList.SizeChanged += (sender, args) => WrapValidationItems(validationList);
            showValidationList.LinkClicked += (sender, args) => OpenValidationList();
            layout.Controls.Add(validationPanel, 0, 3);
            layout.SetColumnSpan(validationPanel, 2);
            editing.Panel1.Controls.Add(layout);
            editorPane.Controls.Add(editing);
            workspace.Panel1.Controls.Add(editorPane);
            workspaceBody.Controls.Add(workspace);
            workspace.Panel2.Controls.Add(previewPane);
            workspace.Panel2.Controls.Add(new Label
            {
                Text = "Preview", Dock = DockStyle.Top, Height = 25,
                Padding = new Padding(12, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft
            });
            layoutPane.ClientSizeChanged += (sender, args) =>
            {
                if (validationIssues.Count > 0 && InlineValidationFits != (validationList.Controls.Count > 0))
                    UpdateValidationDisplay();
            };
            Controls.Add(workspaceBody);
            Controls.Add(footer);
            AcceptButton = apply;
            CancelButton = cancel;
            apply.Click += (sender, args) => { DialogResult = DialogResult.OK; Close(); };
            cancel.Click += (sender, args) => { CancelRequested = true; Close(); };
            addSection.Click += (sender, args) => AddSection();
            removeTab.Click += (sender, args) => RemoveTab();
            removeSection.Click += (sender, args) => RemoveSection();
            tabList.SelectedIndexChanged += (sender, args) => RefreshSections();
            sectionList.SelectedIndexChanged += (sender, args) =>
            {
                RefreshActions();
                PreviewChanged?.Invoke();
            };
            tabList.DoubleClick += (sender, args) => RenameTab();
            sectionList.DoubleClick += (sender, args) => RenameSection();
            RefreshTabs(tabs.FirstOrDefault());
        }

        public void SetContents(GameProgressContents contents)
        {
            editing.Panel2.Controls.Add(contents);
            toggleContents.Click += (sender, args) =>
            {
                if (floatingContents == null) DetachContents(contents);
                else floatingContents.Close();
            };
        }

        private void DetachContents(GameProgressContents contents)
        {
            Rectangle screen = Screen.FromControl(this).WorkingArea;
            int splitterDistance = editing.SplitterDistance;
            detachedContentsHeight = editing.Height - editing.Panel1.Height;
            var window = new ContentsWindow
            {
                Text = "Game Progress — Contents", StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false, MinimizeBox = false, MinimumSize = new Size(535, 330),
                ClientSize = new Size(Math.Max(520, contents.Width), Math.Max(360, contents.Height))
            };
            window.Size = new Size(Math.Min(window.Width, screen.Width), Math.Min(window.Height, screen.Height));
            const int gap = 8;
            int x = Right + gap + window.Width <= screen.Right ? Right + gap :
                Left - gap - window.Width >= screen.Left ? Left - gap - window.Width : screen.Right - window.Width;
            window.Location = new Point(Math.Max(screen.Left, x),
                Math.Max(screen.Top, Math.Min(Top, screen.Bottom - window.Height)));
            window.FormClosing += (sender, args) =>
            {
                if (args.CloseReason != CloseReason.UserClosing) return;
                KeepLayoutListsVisible(() => AttachContents(window, contents, splitterDistance));
            };
            window.FormClosed += (sender, args) => floatingContents = null;
            floatingContents = window;
            using (var snapshot = CapturePane(contents))
            {
                MoveContentsToFloatingWindow(contents, window);
                var cover = ShowContentsCover(snapshot, window.RectangleToScreen(window.ClientRectangle), window);
                try
                {
                    window.Show(this);
                    RedrawWorkspaceNow(window.Handle);
                }
                finally { cover.UncoverAfterPaint(); }
            }
        }

        private void MoveContentsToFloatingWindow(GameProgressContents contents, Form window)
        {
            // Hold the entire left pane, including Contents, until Layout has reached its final height.
            layoutListsCover?.Dispose();
            using (var snapshot = CapturePane(editorPane))
            using (var cover = ShowContentsCover(snapshot, editorPane.RectangleToScreen(editorPane.ClientRectangle), this))
            {
                contents.SuspendLayout();
                try
                {
                    window.Controls.Add(contents);
                    editorPane.Controls.Add(layoutPane);
                    editing.Hide();
                    editing.Panel2Collapsed = true;
                    UpdateWorkspaceHeight();
                    toggleContents.Text = "Attach Contents";
                }
                finally { contents.ResumeLayout(true); }

                cover.Bounds = editorPane.RectangleToScreen(editorPane.ClientRectangle);
                RedrawWorkspaceNow(Handle);
                DwmFlush();
            }
        }

        private void AttachContents(Form window, GameProgressContents contents, int splitterDistance)
        {
            ActiveControl = toggleContents;
            window.ActiveControl = null;
            const int layoutOverlap = 16;
            int bandHeight = layoutOverlap + editing.SplitterWidth;
            Rectangle contentsBounds = ContentsDockBounds(splitterDistance);
            using (var snapshot = CaptureContentsDockTransition(contents, contentsBounds.Width, layoutOverlap))
            {
                var cover = ShowContentsCover(snapshot, IncludeDockBand(contentsBounds, bandHeight), this);
                try
                {
                    window.Hide();
                    editing.Panel2Collapsed = false;
                    UpdateWorkspaceHeight();
                    editing.Panel1.Controls.Add(layoutPane);
                    editing.Show();
                    editing.SplitterDistance = ContentsSplitterDistance(splitterDistance, editing.Height);
                    cover.Bounds = IncludeDockBand(editing.Panel2.RectangleToScreen(editing.Panel2.ClientRectangle), bandHeight);
                    bool enabled = contents.Enabled;
                    contents.Enabled = false;
                    contents.SuspendLayout();
                    try { editing.Panel2.Controls.Add(contents); }
                    finally
                    {
                        contents.ResumeLayout(true);
                        contents.Enabled = enabled;
                    }
                    toggleContents.Text = "Detach Contents";
                    toggleContents.Select();
                    RedrawWorkspaceNow(Handle);
                }
                finally { cover.UncoverAfterPaint(); }
            }
        }

        private static Rectangle IncludeDockBand(Rectangle bounds, int bandHeight) =>
            new Rectangle(bounds.X, bounds.Y - bandHeight, bounds.Width, bounds.Height + bandHeight);

        private Bitmap CaptureContentsDockTransition(Control contents, int width, int overlap)
        {
            using (var layoutImage = CapturePane(layoutPane))
            using (var contentsImage = CapturePane(contents))
            {
                var snapshot = new Bitmap(width, contentsImage.Height + overlap + editing.SplitterWidth);
                using (var graphics = Graphics.FromImage(snapshot))
                using (var pen = new Pen(editing.DividerColor()))
                {
                    graphics.Clear(layoutPane.BackColor);
                    int stripWidth = Math.Min(width, layoutImage.Width);
                    graphics.DrawImage(layoutImage, new Rectangle(0, 0, stripWidth, overlap),
                        new Rectangle(0, layoutImage.Height - overlap, stripWidth, overlap), GraphicsUnit.Pixel);
                    int lineY = overlap + editing.SplitterWidth / 2;
                    graphics.DrawLine(pen, 0, lineY, width - 1, lineY);
                    graphics.DrawImageUnscaled(contentsImage, 0, overlap + editing.SplitterWidth);
                }
                return snapshot;
            }
        }

        private static Bitmap CapturePane(Control pane)
        {
            var snapshot = new Bitmap(pane.Width, pane.Height);
            pane.DrawToBitmap(snapshot, new Rectangle(Point.Empty, snapshot.Size));
            return snapshot;
        }

        private static WorkspaceTransitionCover ShowContentsCover(Bitmap snapshot, Rectangle bounds, Form owner)
        {
            var cover = new WorkspaceTransitionCover(snapshot, bounds, headerHeight: 0);
            cover.Show(owner);
            cover.Refresh();
            DwmFlush();
            return cover;
        }

        private int ContentsSplitterDistance(int requested, int editorHeight) =>
            Math.Max(editing.Panel1MinSize, Math.Min(requested, editorHeight - editing.Panel2MinSize - editing.SplitterWidth));

        private Rectangle ContentsDockBounds(int splitterDistance)
        {
            int height = Height;
            int top = Top;
            if (removedWorkspaceHeight.HasValue && WindowState == FormWindowState.Normal)
            {
                Rectangle workArea = Screen.FromControl(this).WorkingArea;
                height = Math.Min(Height + removedWorkspaceHeight.Value, workArea.Height);
                top = Math.Max(workArea.Top, Math.Min(Top, workArea.Bottom - height));
            }
            int editorHeight = editorPane.Height + height - Height;
            int offset = ContentsSplitterDistance(splitterDistance, editorHeight) + editing.SplitterWidth;
            Point origin = editorPane.PointToScreen(Point.Empty);
            return new Rectangle(origin.X, origin.Y + top - Top + offset, editorPane.Width, Math.Max(1, editorHeight - offset));
        }

        private sealed class ContentsWindow : Form
        {
            public ContentsWindow() => DoubleBuffered = true;
        }

        private sealed class WorkspaceSurface : Panel
        {
            public WorkspaceSurface()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
            }
        }

        private void QueueWorkspaceRedraw()
        {
            if (paneRedrawSuspended || redrawPending || !IsHandleCreated || Disposing) return;
            redrawPending = true;
            BeginInvoke((Action)(() =>
            {
                redrawPending = false;
                if (!IsDisposed && !Disposing) Invalidate(true);
            }));
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr value, IntPtr unused);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(IntPtr window, int index, int value);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr window, IntPtr rectangle, IntPtr region, uint flags);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();

        private static void RedrawWorkspaceNow(IntPtr window)
        {
            const uint RDW_INVALIDATE = 0x0001, RDW_ERASE = 0x0004, RDW_ALLCHILDREN = 0x0080,
                RDW_UPDATENOW = 0x0100, RDW_FRAME = 0x0400;
            RedrawWindow(window, IntPtr.Zero, IntPtr.Zero,
                RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME);
        }

        public void RedrawDockedPreview()
        {
            if (IsHandleCreated && IsWindowVisible(Handle)) RedrawWorkspaceNow(Handle);
            previewCover?.UncoverAfterPaint();
        }

        public void KeepLayoutListsVisible(Action change)
        {
            layoutListsCover?.Dispose();
            if (!tabList.Visible || !sectionList.Visible || tabList.Height <= 0 || sectionList.Height <= 0)
            {
                change();
                return;
            }

            Control tabsPanel = tabList.Parent;
            Control sectionsPanel = sectionList.Parent;
            Rectangle tabsBounds = tabsPanel.RectangleToScreen(tabsPanel.ClientRectangle);
            Rectangle sectionsBounds = sectionsPanel.RectangleToScreen(sectionsPanel.ClientRectangle);
            Rectangle bounds = Rectangle.Union(tabsBounds, sectionsBounds);
            int footerHeight = Math.Max(tabsPanel.ClientSize.Height - tabList.Bottom,
                sectionsPanel.ClientSize.Height - sectionList.Bottom);
            using (var snapshot = new Bitmap(bounds.Width, bounds.Height))
            {
                using (var graphics = Graphics.FromImage(snapshot)) graphics.Clear(SystemColors.Control);
                tabsBounds.Offset(-bounds.X, -bounds.Y);
                sectionsBounds.Offset(-bounds.X, -bounds.Y);
                tabsPanel.DrawToBitmap(snapshot, tabsBounds);
                sectionsPanel.DrawToBitmap(snapshot, sectionsBounds);
                layoutListsCover = new WorkspaceTransitionCover(snapshot, bounds, headerHeight: 0, footerHeight: footerHeight);
            }

            var cover = layoutListsCover;
            cover.Disposed += (sender, args) => layoutListsCover = null;
            cover.Show(this);
            cover.Refresh();
            DwmFlush();
            try { change(); }
            finally
            {
                if (!cover.IsDisposed)
                {
                    cover.Bounds = Rectangle.Union(tabsPanel.RectangleToScreen(tabsPanel.ClientRectangle),
                        sectionsPanel.RectangleToScreen(sectionsPanel.ClientRectangle));
                    cover.UncoverAfterPaint();
                }
            }
        }

        public void RedrawAfterPaneChange(Action change)
        {
            if (paneRedrawSuspended || !IsHandleCreated || !IsWindowVisible(Handle))
            {
                change();
                return;
            }

            const int WM_SETREDRAW = 0x000B;
            const int GWL_EXSTYLE = -20;
            const int WS_EX_COMPOSITED = 0x02000000;
            IntPtr window = Handle;
            int style = GetWindowLong(window, GWL_EXSTYLE);
            paneRedrawSuspended = true;
            SendMessage(window, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                SetWindowLong(window, GWL_EXSTYLE, style | WS_EX_COMPOSITED);
                change();
            }
            finally
            {
                paneRedrawSuspended = false;
                if (IsHandleCreated && Handle == window)
                {
                    SendMessage(window, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                    try { RedrawWorkspaceNow(window); }
                    finally { SetWindowLong(window, GWL_EXSTYLE, style); }
                }
            }
        }

        private sealed class WorkspaceDivider : SplitContainer
        {
            private DividerGuide dragGuide;
            private int dragOffset;

            public WorkspaceDivider()
            {
                SetStyle(ControlStyles.ResizeRedraw, true);
                SplitterMoved += (sender, args) => Invalidate();
            }

            private int Axis(Point point) => Orientation == Orientation.Horizontal ? point.Y : point.X;

            protected override void OnMouseDown(MouseEventArgs args)
            {
                var owner = FindForm();
                if (owner == null || args.Button != MouseButtons.Left || IsSplitterFixed || Panel1Collapsed || Panel2Collapsed ||
                    !SplitterRectangle.Contains(args.Location))
                {
                    base.OnMouseDown(args);
                    return;
                }
                Focus();
                dragOffset = Axis(args.Location) - SplitterDistance;
                // Windows composites the guide separately, so moving it never paints over the controls below.
                dragGuide = new DividerGuide { BackColor = DividerColor() };
                MoveGuide(SplitterDistance);
                dragGuide.Show(owner);
                Capture = true;
                Invalidate(SplitterRectangle);
            }

            protected override void OnMouseMove(MouseEventArgs args)
            {
                if (dragGuide == null)
                {
                    base.OnMouseMove(args);
                    return;
                }
                MoveGuide(DragDistance(args.Location));
            }

            private int DragDistance(Point location)
            {
                int extent = Orientation == Orientation.Horizontal ? ClientSize.Height : ClientSize.Width;
                int limit = Math.Max(Panel1MinSize, extent - Panel2MinSize - SplitterWidth);
                return Math.Max(Panel1MinSize, Math.Min(Axis(location) - dragOffset, limit));
            }

            private void MoveGuide(int distance)
            {
                var origin = PointToScreen(Point.Empty);
                int center = distance + SplitterWidth / 2;
                if (Orientation == Orientation.Horizontal)
                    dragGuide.SetBounds(origin.X, origin.Y + center, ClientSize.Width, 1);
                else
                    dragGuide.SetBounds(origin.X + center, origin.Y, 1, ClientSize.Height);
            }

            private void RemoveGuide()
            {
                var guide = dragGuide;
                dragGuide = null;
                guide?.Dispose();
            }

            protected override void OnMouseUp(MouseEventArgs args)
            {
                if (args.Button == MouseButtons.Left && dragGuide != null)
                {
                    int distance = DragDistance(args.Location);
                    RemoveGuide();
                    SplitterDistance = distance;
                    Capture = false;
                }
                else base.OnMouseUp(args);
            }

            protected override void OnMouseCaptureChanged(EventArgs args)
            {
                if (!Capture) RemoveGuide();
                base.OnMouseCaptureChanged(args);
                Invalidate(SplitterRectangle);
            }

            protected override bool ProcessCmdKey(ref Message message, Keys keyData)
            {
                if (keyData != Keys.Escape || dragGuide == null) return base.ProcessCmdKey(ref message, keyData);
                RemoveGuide();
                Capture = false;
                return true;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) RemoveGuide();
                base.Dispose(disposing);
            }

            public Color DividerColor()
            {
                Color background = BackColor;
                Color shade = SystemColors.ControlDark;
                return SystemInformation.HighContrast ? shade : Color.FromArgb(
                    (background.R + shade.R) / 2, (background.G + shade.G) / 2, (background.B + shade.B) / 2);
            }

            protected override void OnPaint(PaintEventArgs args)
            {
                // Paint the splitter ourselves to avoid the native dotted focus outline.
                if (Panel1Collapsed || Panel2Collapsed || dragGuide != null) return;
                Rectangle divider = SplitterRectangle;
                Color line = Focused && ShowFocusCues ? SystemColors.ControlDark : DividerColor();
                using (var pen = new Pen(line))
                {
                    if (Orientation == Orientation.Horizontal)
                    {
                        int y = divider.Top + divider.Height / 2;
                        args.Graphics.DrawLine(pen, divider.Left, y, divider.Right - 1, y);
                    }
                    else
                    {
                        int x = divider.Left + divider.Width / 2;
                        args.Graphics.DrawLine(pen, x, divider.Top, x, divider.Bottom - 1);
                    }
                }
            }

            private sealed class DividerGuide : Form
            {
                public DividerGuide()
                {
                    AutoScaleMode = AutoScaleMode.None;
                    FormBorderStyle = FormBorderStyle.None;
                    StartPosition = FormStartPosition.Manual;
                    ShowInTaskbar = false;
                    Opacity = 0.99;
                }

                protected override bool ShowWithoutActivation => true;

                protected override CreateParams CreateParams
                {
                    get
                    {
                        const int WS_EX_TRANSPARENT = 0x20;
                        const int WS_EX_NOACTIVATE = 0x08000000;
                        var parameters = base.CreateParams;
                        parameters.ExStyle |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
                        return parameters;
                    }
                }
            }
        }

        public void SetDockedPreview(Control preview, Bitmap transitionImage = null)
        {
            previewCover?.Dispose();
            if (preview == null)
            {
                if (WindowState == FormWindowState.Normal)
                {
                    int editorWidth = editorPane.Width;
                    detachedPreviewWidth = workspace.Width - editorWidth;
                    workspaceBody.Controls.Add(editorPane);
                    workspace.Hide();
                    workspace.Panel2Collapsed = true;
                    UpdateWorkspaceHeight();
                    Width -= detachedPreviewWidth;
                }
                togglePreview.Text = "Attach preview";
                QueueWorkspaceRedraw();
                return;
            }

            previewPane.Controls.Add(preview);
            togglePreview.Text = "Detach preview";
            if (workspace.Panel2Collapsed) RestoreWorkspaceWithPreview(transitionImage);
        }

        private void RestoreWorkspaceWithPreview(Bitmap transitionImage)
        {
            int editorWidth = editorPane.Width;
            Rectangle bounds = Bounds;
            int horizontalChrome = Width - workspaceBody.Width;
            int verticalChrome = Height - workspaceBody.Height;
            bool resize = WindowState == FormWindowState.Normal;
            if (resize)
            {
                Rectangle workArea = Screen.FromControl(this).WorkingArea;
                bounds.Width = Math.Min(workArea.Width, Math.Max(dockedMinimumSize.Width, Width + detachedPreviewWidth));
                bounds.Height = Math.Min(workArea.Height, Math.Max(dockedMinimumSize.Height, Height + (removedWorkspaceHeight ?? 0)));
                bounds.X = Math.Max(workArea.Left, Math.Min(Left, workArea.Right - bounds.Width));
                bounds.Y = Math.Max(workArea.Top, Math.Min(Top, workArea.Bottom - bounds.Height));
            }

            // Arrange the populated right pane behind the window's current bounds before expanding them.
            workspaceBody.SuspendLayout();
            try
            {
                workspace.Size = new Size(bounds.Width - horizontalChrome, bounds.Height - verticalChrome);
                workspace.Panel2Collapsed = false;
                workspace.Panel1.Controls.Add(editorPane);
                workspace.SplitterDistance = Math.Max(workspace.Panel1MinSize,
                    Math.Min(editorWidth, workspace.Width - workspace.Panel2MinSize - workspace.SplitterWidth));
                workspace.Show();
                if (resize)
                {
                    if (transitionImage != null)
                    {
                        Rectangle coverBounds = workspace.Panel2.RectangleToScreen(workspace.Panel2.ClientRectangle);
                        coverBounds.Offset(bounds.X - Left, bounds.Y - Top);
                        var cover = new WorkspaceTransitionCover(transitionImage, coverBounds, previewPane.Top);
                        previewCover = cover;
                        cover.Disposed += (sender, args) => previewCover = null;
                        cover.Show(this);
                        cover.Refresh();
                        // Present the cover before exposing the newly expanded part of the window.
                        DwmFlush();
                    }
                    const uint SWP_NOZORDER = 0x0004, SWP_NOREDRAW = 0x0008, SWP_NOACTIVATE = 0x0010;
                    if (!SetWindowPos(Handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                        SWP_NOZORDER | SWP_NOREDRAW | SWP_NOACTIVATE))
                        Bounds = bounds;
                }
                MinimumSize = dockedMinimumSize;
                removedWorkspaceHeight = null;
            }
            finally { workspaceBody.ResumeLayout(true); }
        }

        private sealed class WorkspaceTransitionCover : Form
        {
            private readonly Bitmap snapshot;
            private readonly Timer timer = new Timer { Interval = 90 };
            private readonly int headerHeight;
            private readonly int footerHeight;

            public WorkspaceTransitionCover(Bitmap image, Rectangle bounds, int headerHeight, int footerHeight = 0)
            {
                snapshot = new Bitmap(image);
                this.headerHeight = headerHeight;
                this.footerHeight = footerHeight;
                AutoScaleMode = AutoScaleMode.None;
                DoubleBuffered = true;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                Opacity = 0.99;
                Bounds = bounds;
                timer.Tick += (sender, args) => Dispose();
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    const int WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x08000000;
                    var parameters = base.CreateParams;
                    parameters.ExStyle |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
                    return parameters;
                }
            }

            protected override void OnPaint(PaintEventArgs args)
            {
                args.Graphics.FillRectangle(SystemBrushes.Control, ClientRectangle);
                if (footerHeight > 0 && ClientSize.Height != snapshot.Height)
                {
                    int bodyHeight = Math.Max(0, ClientSize.Height - footerHeight);
                    int snapshotBody = snapshot.Height - footerHeight;
                    int width = Math.Min(ClientSize.Width, snapshot.Width);
                    int visibleBody = Math.Min(bodyHeight, snapshotBody);
                    if (visibleBody > 0)
                    {
                        var body = new Rectangle(0, 0, width, visibleBody);
                        args.Graphics.DrawImage(snapshot, body, body, GraphicsUnit.Pixel);
                    }
                    args.Graphics.DrawImage(snapshot, new Rectangle(0, bodyHeight, width, footerHeight),
                        new Rectangle(0, snapshotBody, width, footerHeight), GraphicsUnit.Pixel);
                    return;
                }
                if (headerHeight == 0)
                {
                    args.Graphics.DrawImageUnscaled(snapshot, Point.Empty);
                    return;
                }
                if (headerHeight > 0)
                    TextRenderer.DrawText(args.Graphics, "Preview", Font,
                        new Rectangle(12, 0, ClientSize.Width - 12, headerHeight), SystemColors.ControlText,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                args.Graphics.DrawImage(snapshot, new Rectangle(0, headerHeight, ClientSize.Width,
                    Math.Max(1, ClientSize.Height - headerHeight)));
            }

            public void UncoverAfterPaint() => timer.Start();

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    timer.Dispose();
                    snapshot.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        private void UpdateWorkspaceHeight()
        {
            bool layoutOnly = workspace.Panel2Collapsed && editing.Panel2Collapsed;
            int minimumWidth = workspace.Panel2Collapsed
                ? workspace.Panel1MinSize + Width - ClientSize.Width : dockedMinimumSize.Width;
            int minimumHeight = layoutOnly ? editing.Panel1MinSize + Height - workspaceBody.Height : dockedMinimumSize.Height;
            // MinimumSize can resize the window as soon as the panes are reattached.
            int currentHeight = Height;
            MinimumSize = new Size(minimumWidth, minimumHeight);
            if (layoutOnly && !removedWorkspaceHeight.HasValue && WindowState == FormWindowState.Normal)
            {
                Height = Math.Max(MinimumSize.Height, currentHeight - detachedContentsHeight);
                removedWorkspaceHeight = currentHeight - Height;
            }
            else if (!layoutOnly && removedWorkspaceHeight.HasValue)
            {
                if (WindowState == FormWindowState.Normal)
                {
                    Rectangle workArea = Screen.FromControl(this).WorkingArea;
                    Height = Math.Min(currentHeight + removedWorkspaceHeight.Value, workArea.Height);
                    Top = Math.Max(workArea.Top, Math.Min(Top, workArea.Bottom - Height));
                }
                removedWorkspaceHeight = null;
            }
        }

        public void SelectSection(GameProgressTab tab, GameProgressSection section)
        {
            if (tab != null && tab != SelectedTab) tabList.SelectedItem = tab;
            if (section != null && section != SelectedSection) sectionList.SelectedItem = section;
        }

        public List<GameProgressTab> PreviewTabs()
        {
            var choiceRewards = new HashSet<string>(tabs.SelectMany(tab => tab.Sections)
                .SelectMany(section => section.Objectives).Where(row => row.ExclusiveReward != null)
                .SelectMany(row => row.ExclusiveReward.RewardIds), StringComparer.Ordinal);
            var numbers = tabs.SelectMany(tab => tab.Sections)
                .SelectMany(section => section.Objectives.Where(row => row.IsNumber && row.NumberRecord == null && section.ValidNumber(row)))
                .ToDictionary(row => row.Id, StringComparer.Ordinal);
            var unlocks = new HashSet<string>(tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives)
                .Where(row => GameProgressContents.ValidObjective(row) && GameProgressLayout.CanUnlockSetup(row))
                .Select(row => row.Id), StringComparer.Ordinal);
            var objectives = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives).ToList();
            bool PreviewableSetupOption(AuthoredSetupChoice option) =>
                (option.RequiresEverId == null || unlocks.Contains(option.RequiresEverId)) &&
                (option.RequiredCounterId == null || numbers.ContainsKey(option.RequiredCounterId));
            var setupOptions = objectives.Where(row => row.IsSetupChoice && row.SetupOptions.Any(PreviewableSetupOption))
                .ToDictionary(row => row.Id, row => row.SetupOptions.Where(PreviewableSetupOption)
                    .Select(option => option.Id).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
            var setupBlockers = objectives.Where(row => row.IsSetupChoice && setupOptions.ContainsKey(row.Id)).ToDictionary(
                row => row.Id, row => row.SetupBlockedBy?.Where(pair => setupOptions.ContainsKey(pair.Key) && pair.Value != null)
                    .Select(pair => (pair.Key, Options: pair.Value.Where(setupOptions[pair.Key].Contains).ToArray()))
                    .Where(pair => pair.Options.Length > 0).ToDictionary(pair => pair.Key, pair => pair.Options, StringComparer.Ordinal),
                StringComparer.Ordinal);
            if (GameProgressLayout.SetupOrder(setupBlockers) == null) setupBlockers.Clear();
            var preview = tabs.Select(tab => new GameProgressTab
            {
                Id = tab.Id,
                Title = tab.Title,
                Sections = tab.Sections.Select(section => PreviewSection(section, choiceRewards, numbers, unlocks, objectives,
                    PreviewableSetupOption, setupBlockers)).ToList()
            }).ToList();
            var invalidRecords = GameProgressLayout.InvalidNumberRecords(preview).ToHashSet();
            var invalidGroups = GameProgressLayout.InvalidCheckboxGroups(preview).ToHashSet();
            if (invalidRecords.Count == 0 && invalidGroups.Count == 0) return preview;
            var serializer = new System.Web.Script.Serialization.JavaScriptSerializer();
            foreach (var section in preview.SelectMany(tab => tab.Sections))
                for (int index = 0; index < section.Objectives.Count; index++)
                {
                    var source = section.Objectives[index];
                    if (!invalidRecords.Contains(source) && !invalidGroups.Contains(source)) continue;
                    var row = serializer.Deserialize<SimpleProgressObjective>(serializer.Serialize(source));
                    if (invalidRecords.Contains(source)) row.NumberRecord = null;
                    if (invalidGroups.Contains(source)) row.CheckboxGroupMembers = null;
                    section.Objectives[index] = row;
                }
            return preview;
        }

        private static GameProgressSection PreviewSection(GameProgressSection section, HashSet<string> choiceRewards,
            Dictionary<string, SimpleProgressObjective> numbers, HashSet<string> unlocks, List<SimpleProgressObjective> objectives,
            Func<AuthoredSetupChoice, bool> previewableSetupOption, Dictionary<string, Dictionary<string, string[]>> setupBlockers)
        {
            var counter = section.Counter;
            if (!GameProgressContents.ValidCounter(section))
                counter = new GameProgressCounter { Id = counter.Id, Label = counter.Label, Unit = counter.Unit, Target = 1 };
            return new GameProgressSection
            {
                Id = section.Id, Title = section.Title,
                Counter = counter, Checklist = section.Checklist, ListOptions = section.ListOptions,
                ShowEverCount = section.ShowEverCount,
                ShowEverCountAsTotal = section.ShowEverCountAsTotal,
                ShowEverAndRunCounts = section.ShowEverAndRunCounts,
                ShowRunCountOnly = section.ShowRunCountOnly,
                IncludeHeaderTotal = section.IncludeHeaderTotal,
                ShowFloorCaption = section.ShowFloorCaption,
                ColumnHeading = section.ColumnHeading,
                ShowCampaignClears = section.ShowCampaignClears, Objectives = section.Objectives
                    .Where(row => row.IsSetupChoice ? row.SetupOptions.Any(previewableSetupOption) :
                        GameProgressContents.ValidObjective(row) || row.Threshold > 0 ||
                        row.ProgressMaximum > 0 || row.IsNumber || choiceRewards.Contains(row.Id))
                    .Select(row => GameProgressContents.ValidObjective(row) && section.ValidCheckboxPlacement(row) &&
                        section.ValidObjectiveProgress(row) && PreviewablePrerequisite(row) && PreviewableMirror(row) && PreviewableSummary(row) &&
                        (!row.IsSetupChoice || row.SetupBlockedBy == null && row.SetupOptions.All(previewableSetupOption)) &&
                        row.CounterLinks.All(link => PreviewableCounterLink(row, link)) ? row : new SimpleProgressObjective
                    {
                        Id = row.Id, Title = string.IsNullOrWhiteSpace(row.Title) ? "(untitled objective)" : row.Title,
                        CompactTitle = row.CompactTitle, Description = row.Description, Source = row.Source, Acquisition = row.Acquisition,
                        Badges = row.Badges, Warning = row.Warning, Threshold = row.Threshold,
                        Indented = row.Indented, EarnedAtMilestoneId = row.EarnedAtMilestoneId,
                        EarnedAtDungeonId = row.EarnedAtDungeonId, EarnedAtFloor = row.EarnedAtFloor,
                        ManualSources = row.ManualSources,
                        PrerequisiteObjectiveId = PreviewablePrerequisite(row) ? row.PrerequisiteObjectiveId : null,
                        CountsTowardCampaignMinimum = row.CountsTowardCampaignMinimum,
                        CampaignClearContribution = row.CampaignClearContribution,
                        IsNumber = row.IsNumber,
                        OptionalNumber = row.OptionalNumber,
                        NumberRecord = row.NumberRecord,
                        IsInformation = row.IsInformation,
                        ExcludeFromHeaderCounts = row.ExcludeFromHeaderCounts,
                        MirrorsObjectiveId = PreviewableMirror(row) ? row.MirrorsObjectiveId : null,
                        UnlocksEverObjectiveId = PreviewableSummary(row) ? row.UnlocksEverObjectiveId : null,
                        SetupOptions = row.SetupOptions?.Where(previewableSetupOption).ToArray(),
                        SetupBlockedBy = setupBlockers.TryGetValue(row.Id, out var blockers) ? blockers : null,
                        CounterLinks = row.CounterLinks.Where(link => PreviewableCounterLink(row, link)).ToArray(),
                        ExclusiveReward = row.ExclusiveReward,
                        FloorRecruitments = row.FloorRecruitments,
                        CheckboxGroupMembers = row.CheckboxGroupMembers,
                        CheckboxBesideTitle = !row.IsInformation && section.ValidCheckboxPlacement(row) && section.CheckboxBesideTitle(row),
                        ProgressMaximum = section.ValidObjectiveProgress(row) ? row.ProgressMaximum : 0,
                        ProgressTicks = section.ValidObjectiveProgress(row) ? row.ProgressTicks : Array.Empty<int>(),
                        TrackEver = row.TrackEver,
                        TrackCurrentPlaythrough = !row.IsSetupChoice && !row.IsInformation && (row.TrackCurrentPlaythrough || !row.TrackEver)
                    }).ToList()
            };

            bool PreviewableMirror(SimpleProgressObjective row) => row.MirrorsObjectiveId == null ||
                objectives.Any(source => source.Id == row.MirrorsObjectiveId && unlocks.Contains(source.Id) &&
                    GameProgressLayout.CanLinkHistoricalMirror(row, source, objectives));

            bool PreviewableSummary(SimpleProgressObjective row) => row.UnlocksEverObjectiveId == null ||
                objectives.Any(summary => summary.Id == row.UnlocksEverObjectiveId && unlocks.Contains(summary.Id) &&
                    GameProgressLayout.CanLinkHistoricalSummary(row, summary, objectives));

            bool PreviewableCounterLink(SimpleProgressObjective row, ObjectiveCounterLink link) =>
                numbers.TryGetValue(link.CounterId, out var number) && GameProgressLayout.CanLinkCounter(row, number);

            bool PreviewablePrerequisite(SimpleProgressObjective row) => row.PrerequisiteObjectiveId == null ||
                (section.ValidPrerequisite(row) && section.Objectives.Any(candidate =>
                    candidate.Id == row.PrerequisiteObjectiveId && GameProgressContents.ValidObjective(candidate)));
        }

        private static Control BuildList(ListBox list, Control[] buttons)
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            foreach (Button button in buttons)
                button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            actions.Controls.AddRange(buttons);
            layout.Controls.Add(list, 0, 0);
            layout.Controls.Add(actions, 0, 1);
            return layout;
        }

        private static Button MakeButton(string caption, Action action)
        {
            var button = new Button { Text = caption, AutoSize = true };
            button.Click += (sender, args) => action();
            return button;
        }

        private void RefreshTabs(GameProgressTab selected)
        {
            tabList.BeginUpdate();
            tabList.Items.Clear();
            tabList.Items.AddRange(tabs.Cast<object>().ToArray());
            tabList.SelectedItem = selected;
            tabList.EndUpdate();
            RefreshSections();
        }

        private void RefreshSections(GameProgressSection selected = null)
        {
            sectionList.BeginUpdate();
            sectionList.Items.Clear();
            var sections = SelectedTab?.Sections;
            if (sections != null)
            {
                sectionList.Items.AddRange(sections.Cast<object>().ToArray());
                sectionList.SelectedItem = selected ?? sections.FirstOrDefault();
            }
            sectionList.EndUpdate();
            RefreshActions();
            PreviewChanged?.Invoke();
        }

        public void RefreshActions()
        {
            template.Enabled = tabs.Count == 0;
            RefreshValidationList();
            addSection.Enabled = SelectedTab != null;
            removeTab.Enabled = SelectedTab != null;
            removeSection.Enabled = SelectedSection != null;
        }

        private static FlowLayoutPanel CreateValidationList() => new FlowLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Margin = Padding.Empty
        };

        private void RefreshValidationList()
        {
            var issues = FindValidationProblems(tabs).ToList();
            int count = issues.Count;
            apply.Enabled = count == 0;
            if (issues.Select(issue => (issue.Tab, issue.Section, issue.Row, issue.Text))
                .SequenceEqual(validationIssues.Select(issue => (issue.Tab, issue.Section, issue.Row, issue.Text)))) return;
            validationIssues = issues;
            validationCount.Text = count == 1 ? "1 error blocks Apply workspace." : $"{count} errors block Apply workspace.";
            validationPanel.Visible = count > 0;
            showValidationList.Text = $"Show all {count} errors…";
            UpdateValidationDisplay();
            if (validationDialog == null) return;
            if (count == 0) validationDialog.Close();
            else
            {
                validationDialog.Text = $"Workspace errors ({count})";
                FillValidationList(validationDialogList, issues);
            }
        }

        private bool InlineValidationFits => validationIssues.Count <= InlineIssueLimit && layoutPane.ClientSize.Height >= 230;

        private void UpdateValidationDisplay()
        {
            int count = validationIssues.Count;
            bool showInline = count > 0 && InlineValidationFits;
            showValidationList.Visible = count > 0 && !showInline;
            FillValidationList(validationList, showInline ? validationIssues : Enumerable.Empty<WorkspaceIssue>());
        }

        private void FillValidationList(FlowLayoutPanel list, IEnumerable<WorkspaceIssue> issues)
        {
            list.SuspendLayout();
            try
            {
                foreach (Control old in list.Controls.Cast<Control>().ToArray()) old.Dispose();
                foreach (var issue in issues)
                {
                    var item = CreateIssueLink(issue.Path, issue.Message);
                    item.LinkClicked += (sender, args) => CorrectionRequested?.Invoke(issue.Tab, issue.Section, issue.Row);
                    list.Controls.Add(item);
                }
                WrapValidationItems(list);
            }
            finally { list.ResumeLayout(true); }
        }

        private static LinkLabel CreateIssueLink(string path, string message) => new LinkLabel
        {
            Text = path.Length == 0 ? message : path + Environment.NewLine + message,
            AutoSize = true, UseMnemonic = false, LinkBehavior = LinkBehavior.HoverUnderline,
            AccessibleName = "Workspace error", LinkArea = new LinkArea(0, path.Length)
        };

        private static void WrapValidationItems(FlowLayoutPanel list)
        {
            int width = Math.Max(1, list.ClientSize.Width - 10);
            foreach (Control item in list.Controls) item.MaximumSize = new Size(width, 0);
        }

        private void OpenValidationList()
        {
            if (validationDialog != null)
            {
                validationDialog.Activate();
                return;
            }
            var dialog = new Form
            {
                Text = $"Workspace errors ({validationIssues.Count})", ClientSize = new Size(600, 370),
                MinimumSize = new Size(420, 230), StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false
            };
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12) };
            var list = CreateValidationList();
            list.SizeChanged += (sender, args) => WrapValidationItems(list);
            scroll.Controls.Add(list);
            dialog.Controls.Add(scroll);
            validationDialog = dialog;
            validationDialogList = list;
            dialog.FormClosed += (sender, args) => { validationDialog = null; validationDialogList = null; };
            FillValidationList(list, validationIssues);
            dialog.Show(this);
        }

        private IEnumerable<WorkspaceIssue> FindValidationProblems(List<GameProgressTab> tabs)
        {
            if (tabs.Count == 0)
            {
                yield return new WorkspaceIssue(null, null, null, "Add a tab or start with the DaiAkuji layout template.");
                yield break;
            }

            var sections = tabs.SelectMany(tab => tab.Sections.Select(section => (Tab: tab, Section: section))).ToList();
            var locations = sections.SelectMany(item => item.Section.Objectives.Select(row => (Row: row, Location: item)))
                .ToDictionary(item => item.Row, item => item.Location);
            WorkspaceIssue At(SimpleProgressObjective row, string message)
            {
                var location = locations[row];
                return new WorkspaceIssue(location.Tab, location.Section, row, message);
            }

            foreach (var item in sections)
            {
                if (!GameProgressContents.ValidCounter(item.Section))
                    yield return new WorkspaceIssue(item.Tab, item.Section, null, "Set a shared counter bar target, tick or milestone.");
                foreach (var row in item.Section.Objectives)
                    foreach (string message in ObjectiveProblems(item.Section, row))
                        yield return At(row, message);
            }

            foreach (var issue in GameProgressLayout.InvalidMilestoneRewards(tabs)) yield return At(issue.Row, issue.Message);
            foreach (var issue in GameProgressLayout.InvalidFloorRewardLinks(tabs)) yield return At(issue.Row, issue.Message);
            foreach (var issue in profileLinkProblems(tabs)) yield return At(issue.Row, issue.Message);
            foreach (var row in GameProgressLayout.InvalidCheckboxGroups(tabs)) yield return At(row, GameProgressLayout.CheckboxGroupError);
            foreach (var row in GameProgressLayout.InvalidCounterLinks(tabs))
                yield return At(row, "Open Counter links and choose an existing counter with the same tracking scope.");
            foreach (var row in GameProgressLayout.InvalidNumberRecords(tabs))
                yield return At(row, "Open Number settings and check the category source and the optional setup source.");
            foreach (var row in GameProgressLayout.InvalidSetupChoices(tabs))
                yield return At(row, row.SetupOptions.Length == 0 ? "Add an option in Edit choices." :
                    "Check the option labels and the historical or counter requirements in Edit choices.");
            foreach (var row in GameProgressLayout.InvalidSetupBlockers(tabs))
                yield return At(row, "Open Blocked by and remove missing options or a circular dependency between menus.");
            foreach (var row in GameProgressLayout.InvalidHistoricalMirrors(tabs))
                yield return At(row, "Select a compatible Ever-only checkbox in Mirror “Ever” checkbox.");
            foreach (var source in GameProgressLayout.InvalidHistoricalSummaries(tabs))
            {
                var summary = locations.Keys.FirstOrDefault(row => row.Id == source.UnlocksEverObjectiveId);
                yield return summary == null ? At(source, "The historical summary linked to this checkbox is missing.") :
                    At(summary, $"Review the link to “{source.Title}” in Historical summary. Both checkboxes must be Ever-only.");
            }
        }

        private static IEnumerable<string> ObjectiveProblems(GameProgressSection section, SimpleProgressObjective row)
        {
            if (string.IsNullOrWhiteSpace(row.Title)) yield return "Enter a title for this objective.";
            if (!row.IsSetupChoice && !row.IsInformation && !row.TrackEver && !row.TrackCurrentPlaythrough)
                yield return "Choose at least one tracking scope, Ever or This run.";
            if (!section.ValidPrerequisite(row)) yield return "Choose a compatible prerequisite or select None in Requires.";
            if (!section.ValidCheckboxPlacement(row)) yield return "Choose one tracking scope for Checkbox beside title.";
            if (!section.ValidObjectiveProgress(row)) yield return "Check the progress bar maximum, ticks and tracking scope.";
            if (!section.ValidCampaignClears(row)) yield return "Check the Campaign clears effect and the tracking scope.";
            if (!section.ValidNumber(row)) yield return "A counter needs one tracking scope and cannot also have checkbox rules.";
            if (!row.ValidInformation) yield return "Remove tracking rules from the info entry.";
        }

        private static bool IsEmpty(GameProgressSection section) =>
            section.Counter == null && section.ListOptions == null &&
            !section.ShowCampaignClears && section.Objectives.Count == 0;

        private void AddTab()
        {
            string title = AskTitle(this, "Add tab");
            if (title == null) return;
            var tab = new GameProgressTab { Title = title };
            tabs.Add(tab);
            RefreshTabs(tab);
        }

        private void RenameTab()
        {
            var tab = SelectedTab;
            if (tab == null) return;
            string title = AskTitle(this, "Rename tab", tab.Title);
            if (title == null) return;
            tab.Title = title;
            RefreshTabs(tab);
        }

        private void RemoveTab()
        {
            var tab = SelectedTab;
            if (tab == null) return;
            if (tab.Sections.Count > 0 && !ConfirmRemoval(tab.Sections,
                $"“{tab.Title}” contains sections. Remove the tab, all its sections and their contents from the workspace?",
                "Remove tab with sections")) return;
            int index = tabList.SelectedIndex;
            tabs.RemoveAt(index);
            SectionsRemoved?.Invoke(tab.Sections);
            RefreshTabs(tabs.ElementAtOrDefault(Math.Min(index, tabs.Count - 1)));
        }

        private void MoveTab(int delta)
        {
            var tab = SelectedTab;
            if (MoveEntry(tabs, tabList.SelectedIndex, delta)) RefreshTabs(tab);
        }

        private void AddSection()
        {
            var tab = SelectedTab;
            if (tab == null) return;
            string title = AskTitle(this, "Add section");
            if (title == null) return;
            var section = new GameProgressSection { Title = title };
            tab.Sections.Add(section);
            RefreshSections(section);
        }

        private void RenameSection()
        {
            var section = SelectedSection;
            if (section == null) return;
            string title = AskTitle(this, "Rename section", section.Title);
            if (title == null) return;
            section.Title = title;
            RefreshSections(section);
        }

        private void RemoveSection()
        {
            var section = SelectedSection;
            if (section == null) return;
            var sections = new[] { section };
            if (!IsEmpty(section) && !ConfirmRemoval(sections,
                $"“{section.Title}” contains data. Remove the section and its contents from the workspace?",
                "Remove populated section")) return;
            SelectedTab.Sections.Remove(section);
            SectionsRemoved?.Invoke(sections);
            RefreshSections();
        }

        private bool ConfirmRemoval(IReadOnlyList<GameProgressSection> sections, string message, string title)
        {
            var projectedTabs = ProjectRemoval(sections);
            // The projection removes sections and edits rules, leaving the order of surviving objectives intact.
            var originalSections = tabs.Zip(projectedTabs, (tab, projectedTab) =>
                tab.Sections.Where(section => !sections.Contains(section)).Zip(projectedTab.Sections,
                    (section, projectedSection) => (Tab: tab, Section: section, Projected: projectedSection)))
                .SelectMany(pair => pair).ToDictionary(pair => pair.Projected);
            var existing = new HashSet<(GameProgressSection, SimpleProgressObjective, string)>(
                FindValidationProblems(tabs).Select(issue => (issue.Section, issue.Row, issue.Message)));
            var projected = FindValidationProblems(projectedTabs)
                .Where(issue => issue.Section != null)
                .Select(issue =>
                {
                    var original = originalSections[issue.Section];
                    var row = issue.Row == null ? null : original.Section.Objectives[issue.Section.Objectives.IndexOf(issue.Row)];
                    return new WorkspaceIssue(original.Tab, original.Section, row, issue.Message);
                })
                .Where(issue => !existing.Contains((issue.Section, issue.Row, issue.Message)));
            WorkspaceIssue selected = null;
            var affected = projected.GroupBy(issue => (issue.Section, issue.Row)).Select(group =>
            {
                var target = group.First();
                var link = CreateIssueLink(target.Path, string.Join(Environment.NewLine, group.Select(issue => issue.Message).Distinct()));
                link.LinkClicked += (sender, args) => selected = target;
                return link;
            }).ToList();
            bool confirmed = EditorDialogs.ConfirmRemoval(this, message, title, affected);
            if (selected != null) CorrectionRequested?.Invoke(selected.Tab, selected.Section, selected.Row);
            return confirmed;
        }

        private void MoveSection(int delta)
        {
            var section = SelectedSection;
            if (SelectedTab != null && MoveEntry(SelectedTab.Sections, sectionList.SelectedIndex, delta)) RefreshSections(section);
        }

        private static bool MoveEntry<T>(List<T> items, int index, int delta)
        {
            int next = index + delta;
            if (index < 0 || next < 0 || next >= items.Count) return false;
            var item = items[index];
            items.RemoveAt(index);
            items.Insert(next, item);
            return true;
        }

        private void ApplyTemplate()
        {
            if (tabs.Count > 0) return;
            Add("Objectives", "Zoo milestones", "Special buildings");
            Add("Exploration", "Dungeons");
            Add("Collection", "Items", "Global CGs", "Unfinished Collection");
            Add("Game Course", "Route endings", "New Game+ setup");
            RefreshTabs(tabs[0]);

            void Add(string title, params string[] sections)
            {
                var tab = new GameProgressTab { Title = title };
                tab.Sections.AddRange(sections.Select(section => new GameProgressSection { Title = section }));
                tabs.Add(tab);
            }
        }

        internal static string AskTitle(Form owner, string caption, string title = "")
        {
            using (var dialog = new Form
            {
                Text = caption, ClientSize = new Size(350, 84), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false
            })
            {
                var input = new TextBox { Text = title, Bounds = new Rectangle(12, 12, 326, 24), AccessibleName = "Title" };
                var save = new Button { Text = "OK", DialogResult = DialogResult.OK, Bounds = new Rectangle(174, 45, 80, 27) };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(258, 45, 80, 27) };
                input.TextChanged += (sender, args) => save.Enabled = !string.IsNullOrWhiteSpace(input.Text);
                save.Enabled = !string.IsNullOrWhiteSpace(input.Text);
                dialog.Controls.AddRange(new Control[] { input, save, cancel });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                input.SelectAll();
                return dialog.ShowDialog(owner) == DialogResult.OK ? input.Text.Trim() : null;
            }
        }
    }
}
