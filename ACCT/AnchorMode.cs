using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private ToolStripMenuItem anchorModeMenuItem;
        private ToolStripMenuItem anyWindowAnchorMenuItem;
        private uint anchoredWindowProcessId;
        private bool anchorCanRepositionWindow;
        private bool anchorGameWasMinimized;
        private Rectangle lastPlacedAnchorGameBounds;
        private bool anchorAppWasMinimized;
        private int galleryScrollBeforeMinimize;
        private DateTime anchorActivationDeadline;
        private bool anchorMenuRequestsActivation;
        private ToolStripMenuItem closeAnchoredAppMenuItem;

        private void InitializeAnchorMode()
        {
            AppMenuStrip.IsGameBackground = point =>
                isAnchorModeActive && AppMenuStrip.ClientRectangle.Contains(point) &&
                (AppMenuStrip.GetItemAt(point) is ToolStripItem item ? item == anchorGalleryColumnSpacer : true);
            AppMenuStrip.GameBackgroundPressed += (sender, args) =>
            {
                GetOpenTopMenu()?.HideDropDown();
                CloseFilterPopups();
                ActivateAnchoredGameWindow();
            };
            AppMenuStrip.MouseActivationRequested += (sender, args) =>
            {
                if (!isAnchorModeActive) return;
                anchorActivationDeadline = DateTime.MinValue;
                anchorMenuRequestsActivation = true;
                BeginInvoke(new Action(() =>
                {
                    anchorMenuRequestsActivation = false;
                    if (anchorLeftWindow?.IsHandleCreated == true && GetForegroundWindow() == anchorLeftWindow.Handle)
                        RaiseAnchorGroupBehindMenu();
                }));
            };
            AppMenuStrip.PointerPressed += (sender, args) => RaiseAnchorGroupBehindMenu();
            AppMenuStrip.MenuActivate += (sender, args) => anchorActivationDeadline = DateTime.MinValue;
            foreach (ToolStripItem item in AppMenuStrip.Items) WatchMenuClose(item);
            AppMenuStrip.ItemAdded += (sender, args) => WatchMenuClose(args.Item);
            anchorModeMenuItem = new ToolStripMenuItem();
            OptionsMenuItem.DropDownItems.Insert(0, anchorModeMenuItem);
            anchorModeMenuItem.Click += AnchorModeMenuItem_Click;
            anyWindowAnchorMenuItem = new ToolStripMenuItem();
            anyWindowAnchorMenuItem.Click += (sender, args) => ChooseAnchorTarget(true);
            OptionsMenuItem.DropDownItems.Insert(1, anyWindowAnchorMenuItem);
            closeAnchoredAppMenuItem = new ToolStripMenuItem();
            closeAnchoredAppMenuItem.Click += (sender, args) => CloseAnchoredApplication();
            OptionsMenuItem.DropDownItems.Add(closeAnchoredAppMenuItem);
            UpdateAnchorModeMenuLabel();

            void WatchMenuClose(ToolStripItem item)
            {
                if (item is ToolStripDropDownItem menu)
                    menu.DropDownClosed += (sender, args) => ReturnFocusAfterAnchoredMenu();
            }
        }

        private void ReturnFocusAfterAnchoredMenu()
        {
            if (!isAnchorModeActive || isStoppingAnchorMode || !IsHandleCreated) return;
            BeginInvoke(new Action(() =>
            {
                // A command may open a dialog or another menu before deactivation completes.
                if (!isAnchorModeActive || isStoppingAnchorMode || isAboutDialogOpen ||
                    anchorGameWasMinimized || anchorAppWasMinimized ||
                    anchorLeftWindow?.IsHandleCreated != true || GetForegroundWindow() != anchorLeftWindow.Handle ||
                    GetOpenTopMenu() != null || GetOpenManagedPopup() != null || IsIconic(anchoredGameWindow)) return;
                ActivateAnchoredGameWindow();
            }));
        }

        private void UpdateAnchorModeMenuLabel()
        {
            anyWindowAnchorMenuItem.Text = T("Anchor to any window");
            anyWindowAnchorMenuItem.Visible = !isAnchorModeActive;
            closeAnchoredAppMenuItem.Text = T("Close ACCT");
            closeAnchoredAppMenuItem.Visible = isAnchorModeActive;
            if (anchorModeMenuItem != null)
            {
                anchorModeMenuItem.Text = isAnchorModeActive ? T("Exit Anchor Mode") : T("Anchor to AliceSoft Game");
                anchorModeMenuItem.ToolTipText = isAnchorModeActive
                    ? T("Restore ACCT to its normal window position.")
                    : T("Place ACCT beside a supported AliceSoft game window.");
            }
        }
        private Form anchorLeftWindow;
        private Form anchorRightWindow;
        private Panel anchorProgressHost;
        private Control anchorProgressSplitter;
        private Rectangle floatingProgressBounds;
        private int? preferredDockedProgressHeight;
        private int? preferredCombinedAnchorHeight;
        private Control anchorGalleryResizeGrip;
        private ToolStripControlHost anchorGalleryColumnHost;
        private ToolStripLabel anchorGalleryColumnSpacer;
        private Button fewerGalleryColumnsButton;
        private Button moreGalleryColumnsButton;
        private Control mainGalleryResizeGrip;
        private System.Windows.Forms.Timer anchorFollowTimer;
        private IntPtr anchoredGameWindow;
        private bool isAnchorModeActive;
        private bool isStoppingAnchorMode;
        private bool isAboutDialogOpen;
        private string anchorDetectionDiagnostics = string.Empty;
        private Rectangle savedGalleryBounds;
        private Rectangle savedDetailsBounds;
        private DockStyle savedGalleryDock;
        private DockStyle savedDetailsDock;
        private DockStyle savedMenuDock;
        private ToolStripLayoutStyle savedMenuLayout;
        private int currentAnchorGalleryWidth = AnchorGalleryWidth;
        private int preferredAnchorGalleryWidth = AnchorGalleryWidth;
        private int? anchorGalleryWidthAboveMinimum;
        private int? mainGalleryWidthAboveMinimum;
        // Anchor Mode can change the live column count. Persist the count paired with the main window's width.
        private int mainGalleryColumnsForWidth;
        private int fullGalleryMenuWidth;
        private int fullAnchorMenuRowWidth;
        private int availableAnchorGalleryWidth;
        private int currentAnchorDetailsWidth = AnchorDetailsWidth;
        private int preferredAnchorDetailsWidth = AnchorDetailsWidth;
        private int availableAnchorDetailsWidth;
        private int? preferredAnchorGalleryHeight;
        private int? preferredAnchorDetailsHeight;

        private const int AnchorGalleryWidth = 315;
        private const int FourColumnAnchorGalleryWidth = 409;
        private const int MinimumFourColumnAnchorGalleryWidth = 300;
        private const int AnchorColumnButtonWidth = 22;
        private const int AnchorColumnControlsWidth = 2 * AnchorColumnButtonWidth;
        private const int AnchorGallerySideMargins = 20;
        private int MinimumAnchorGalleryWidth => GetMinimumAnchorGalleryWidth(galleryColumnCount);
        private int GetMinimumAnchorGalleryWidth(int columns)
        {
            int width = AnchorGallerySideMargins + SystemInformation.VerticalScrollBarWidth + GalleryOuterSpace +
                columns * (MinimumGalleryTileWidth(columns) + GalleryTileMargins);
            if (columns == 4) width = Math.Max(width, MinimumFourColumnAnchorGalleryWidth);
            // The gallery keeps the original three-column floor in every UI language.
            return Math.Max(LogicalToDeviceUnits(279), width);
        }

        private int MaximumAnchorGalleryWidth => Math.Max(
            galleryColumnCount == 4 ? FourColumnAnchorGalleryWidth : AnchorGalleryWidth, MinimumAnchorGalleryWidth);
        private const int AnchorDetailsWidth = 452;
        private const int MinimumAnchorPanelHeight = 160;
        private const int AnchorVerticalResizeGripHeight = 6;
        private const int DefaultProfileHeightAboveProgress = 240;
        private const int MaximumAutomaticProgressExtension = 150;
        private const int AnchorWorkAreaBottomMargin = 8;
        private const int AutomaticAnchorPanelHeight = 500;
        private const int AnchorProgressSplitterHeight = 5;
        private const int MinimumCombinedAnchorHeight = MinimumAnchorPanelHeight + AnchorProgressSplitterHeight
            + GameProgressForm.MinimumProgressHeight;
        private const int SwpNoSize = 0x0001;
        private const int SwpNoMove = 0x0002;
        private const int SwpNoActivate = 0x0010;
        private const int SwpNoZOrder = 0x0004;
        private delegate bool EnumWindowsProc(IntPtr handle, IntPtr state);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr state);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr handle, out NativeWindowRect rect);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out NativeWindowRect rect, int size);

        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr window, ref Point point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetCapture();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr handle, StringBuilder text, int maxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowPlacement(IntPtr handle, ref NativeWindowPlacement placement);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr handle, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr BeginDeferWindowPos(int count);

        [DllImport("user32.dll")]
        private static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr handle, IntPtr insertAfter,
            int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool EndDeferWindowPos(IntPtr batch);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr handle, uint command);

        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr handle, int command);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeWindowRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeWindowPoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeWindowPlacement
        {
            public int Length;
            public int Flags;
            public int ShowCommand;
            public NativeWindowPoint MinPosition;
            public NativeWindowPoint MaxPosition;
            public NativeWindowRect NormalPosition;
        }

        private sealed class AnchorGameWindowCandidate
        {
            public IntPtr Handle { get; set; }
            public string ProcessName { get; set; }
            public string WindowTitle { get; set; }
            public Rectangle Bounds { get; set; }
            public bool IsMinimized { get; set; }

            public string GetDisplayText(string untitledLabel)
            {
                string title = string.IsNullOrWhiteSpace(WindowTitle) ? untitledLabel : WindowTitle;
                return string.IsNullOrWhiteSpace(ProcessName) ? title : title + " — " + ProcessName + ".exe";
            }
        }

        private sealed class AnchorSideWindow : Form, IMessageFilter
        {
            private const int WmMouseActivate = 0x0021;
            private const int WmMouseMove = 0x0200, WmLeftDown = 0x0201, WmLeftUp = 0x0202, WmLeftDoubleClick = 0x0203;
            private const int MkShift = 0x0004;
            private const int MaActivate = 1;
            private const int MaNoActivate = 3;
            private readonly Action activateGameWindow;
            private readonly Func<IntPtr, bool> allowInputActivation;
            private readonly Action<Form, int?, bool> resizeHeight;
            private readonly Action<Form, int?> resizeWidth;
            private readonly Func<Form, int, int> constrainWidth;
            private readonly Action<Form, bool> trackResize;
            private readonly bool resizeFromLeft;
            private readonly bool deferWidthResize;
            private Point dragStart;
            private int dragStartSize;
            private int lastHeightDragY;
            private bool resizingWidth;
            private bool trackingResize;
            private bool liveHeightResize;

            [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
            private static extern int GetWindowStyle(IntPtr handle, int index);
            [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
            private static extern int SetWindowStyle(IntPtr handle, int index, int style);

            public void SetLiveHeightResize(bool active)
            {
                if (active == liveHeightResize) return;
                liveHeightResize = active;
                if (!IsHandleCreated) return;
                // Match the main window: the details viewport buffers its own cells.
                // A second buffer on the host repaints rows already visible on every step.
                const int extendedStyle = -20;
                int style = GetWindowStyle(Handle, extendedStyle);
                SetWindowStyle(Handle, extendedStyle, active
                    ? style & ~WS_EX_COMPOSITED : style | WS_EX_COMPOSITED);
            }

            public bool TrackingHeight => trackingResize && !resizingWidth;
            private ProgressDockGuide widthGuide;

            public AnchorSideWindow(Action activateGameWindow, Func<IntPtr, bool> allowInputActivation,
                Action<Form, int?, bool> resizeHeight, Action<Form, int?> resizeWidth, Func<Form, int, int> constrainWidth,
                Action<Form, bool> trackResize, bool resizeFromLeft,
                bool deferWidthResize)
            {
                this.activateGameWindow = activateGameWindow;
                this.allowInputActivation = allowInputActivation;
                this.resizeHeight = resizeHeight;
                this.resizeWidth = resizeWidth;
                this.constrainWidth = constrainWidth;
                this.trackResize = trackResize;
                this.resizeFromLeft = resizeFromLeft;
                this.deferWidthResize = deferWidthResize;
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    var parameters = base.CreateParams;
                    parameters.ExStyle |= WS_EX_COMPOSITED;
                    return parameters;
                }
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (!(MainMenuStrip?.Renderer is ToolStripProfessionalRenderer renderer))
                {
                    base.OnPaintBackground(e);
                    return;
                }

                // A resize can expose the area behind the menu before the strip repaints.
                // Use the same palette even while the strip's redraw is suspended.
                int menuBottom = MainMenuStrip.Bottom;
                var menuArea = Rectangle.Intersect(e.ClipRectangle, new Rectangle(0, 0, ClientSize.Width, menuBottom));
                if (menuArea.Width > 0 && menuArea.Height > 0)
                    using (var brush = new SolidBrush(renderer.ColorTable.MenuStripGradientBegin))
                        e.Graphics.FillRectangle(brush, menuArea);

                if (e.ClipRectangle.Bottom > menuBottom)
                {
                    var belowMenu = Rectangle.Intersect(e.ClipRectangle,
                        Rectangle.FromLTRB(0, menuBottom, ClientSize.Width, ClientSize.Height));
                    if (belowMenu.Width > 0 && belowMenu.Height > 0)
                        using (var brush = new SolidBrush(BackColor))
                            e.Graphics.FillRectangle(brush, belowMenu);
                }
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                Application.AddMessageFilter(this);
            }

            protected override void OnHandleDestroyed(EventArgs e)
            {
                EndResizeTracking();
                ClearWidthGuide();
                Application.RemoveMessageFilter(this);
                base.OnHandleDestroyed(e);
            }

            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                base.OnMouseCaptureChanged(e);
                if (!Capture)
                {
                    EndResizeTracking();
                    ClearWidthGuide();
                }
            }

            private void EndResizeTracking()
            {
                if (!trackingResize) return;
                trackingResize = false;
                trackResize(this, false);
            }

            private void ClearWidthGuide()
            {
                widthGuide?.Dispose();
                widthGuide = null;
            }

            private void ShowWidthGuide(int width)
            {
                var bounds = new Rectangle(resizeFromLeft ? Right - width : Left + width - 2, Top, 2, Height);
                if (widthGuide == null)
                {
                    widthGuide = new ProgressDockGuide(bounds);
                    widthGuide.Highlight(true);
                    widthGuide.Show(this);
                }
                else if (widthGuide.Bounds != bounds)
                    widthGuide.Bounds = bounds;
            }

            public bool PreFilterMessage(ref Message message)
            {
                if (message.Msg < WmMouseMove || message.Msg > WmLeftDoubleClick) return false;
                var target = Control.FromChildHandle(message.HWnd);
                if (target != this && !Contains(target)) return false;
                if (message.Msg == WmLeftDown && GetForegroundWindow() == Handle &&
                    target?.FindForm() is GameProgressForm && !allowInputActivation(message.HWnd))
                    activateGameWindow?.Invoke();
                long location = message.LParam.ToInt64();
                var point = new Point(unchecked((short)location), unchecked((short)(location >> 16)));
                if (!ClientToScreen(message.HWnd, ref point)) return false;

                bool horizontal = resizingWidth;
                if (!Capture)
                {
                    if (message.Msg == WmLeftUp || GetCapture() != IntPtr.Zero) return false;
                    var clientPoint = PointToClient(point);
                    if (!ClientRectangle.Contains(clientPoint)) return false;
                    int distanceFromEdge = ClientSize.Height - 1 - clientPoint.Y;
                    bool vertical = distanceFromEdge < AnchorVerticalResizeGripHeight;
                    horizontal = !vertical && resizeWidth != null &&
                        (resizeFromLeft ? clientPoint.X < AnchorVerticalResizeGripHeight :
                            clientPoint.X >= ClientSize.Width - AnchorVerticalResizeGripHeight);
                    if (!vertical && !horizontal) return false;
                }

                Cursor.Current = horizontal ? Cursors.SizeWE : Cursors.SizeNS;
                bool synchronize = !horizontal && (message.WParam.ToInt64() & MkShift) != 0;
                void ResizeAt(int? requested)
                {
                    if (horizontal) resizeWidth(this, requested);
                    else resizeHeight(this, requested, synchronize);
                }
                int size = horizontal ? Width : Height;
                int RequestedSize()
                {
                    int delta = horizontal ? (resizeFromLeft ? dragStart.X - point.X : point.X - dragStart.X)
                        : point.Y - dragStart.Y;
                    int requested = dragStartSize + delta;
                    return horizontal ? constrainWidth(this, requested) : requested;
                }
                switch (message.Msg)
                {
                    case WmLeftDown:
                        dragStart = point;
                        dragStartSize = size;
                        lastHeightDragY = point.Y;
                        resizingWidth = horizontal;
                        Capture = true;
                        if (Capture && !(horizontal && deferWidthResize))
                        {
                            trackingResize = true;
                            trackResize(this, true);
                        }
                        break;
                    case WmLeftUp:
                        int finalSize = RequestedSize();
                        if (horizontal && deferWidthResize) Capture = false;
                        try
                        {
                            // Releasing Shift at a clamped edge must not resize a single pane again.
                            bool newPosition = horizontal || point.Y != lastHeightDragY;
                            if (newPosition && (finalSize != size || synchronize)) ResizeAt(finalSize);
                        }
                        finally { Capture = false; }
                        break;
                    case WmLeftDoubleClick:
                        Capture = false;
                        ResizeAt(null);
                        break;
                    case WmMouseMove:
                        if (Capture)
                        {
                            int requested = RequestedSize();
                            if (horizontal && deferWidthResize)
                            {
                                if (requested == size) ClearWidthGuide();
                                else ShowWidthGuide(requested);
                            }
                            else if ((horizontal || point.Y != lastHeightDragY) && (requested != size || synchronize))
                            {
                                ResizeAt(requested);
                                // Captured mouse moves can starve WM_PAINT outside the native
                                // sizing loop. Finish only the pending paint for this frame.
                                if (IsHandleCreated && (horizontal ? Width : Height) != size)
                                    RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, RDW_ALLCHILDREN | RDW_UPDATENOW);
                            }
                            if (!horizontal) lastHeightDragY = point.Y;
                        }
                        break;
                }
                return true;
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == WmMouseActivate)
                {
                    if (allowInputActivation(WindowFromPoint(Cursor.Position)))
                    {
                        message.Result = (IntPtr)MaActivate;
                        return;
                    }
                    activateGameWindow?.Invoke();
                    message.Result = (IntPtr)MaNoActivate;
                    return;
                }

                base.WndProc(ref message);
            }
        }

        private void AnchorModeMenuItem_Click(object sender, EventArgs e)
        {
            if (isAnchorModeActive)
            {
                StopAnchorMode();
                return;
            }

            ChooseAnchorTarget(false);
        }

        private void ChooseAnchorTarget(bool anyWindow)
        {
            var candidates = anyWindow ? FindExternalAnchorWindows() : FindAliceSoftGameWindows();
            if (candidates.Count == 0)
            {
                string message = anyWindow ? T("No other application window was found.") :
                    T("No supported AliceSoft game window was found. Make sure a supported game is open in windowed mode and try again.");
                if (anyWindow || string.IsNullOrWhiteSpace(anchorDetectionDiagnostics))
                    ShowNoticeDialog(message, T("Anchor Mode"));
                else
                    ShowErrorDialog(message + Environment.NewLine + Environment.NewLine + anchorDetectionDiagnostics,
                        T("Anchor Mode"), MessageBoxIcon.Information);
                return;
            }

            AnchorGameWindowCandidate selectedGame = !anyWindow && candidates.Count == 1
                ? candidates[0]
                : ChooseAnchorWindow(candidates, anyWindow);
            if (selectedGame == null) return;

            IntPtr gameWindow = selectedGame.Handle;
            GetWindowThreadProcessId(gameWindow, out uint windowProcessId);
            if (windowProcessId == 0 || !TryReadAnchorWindow(gameWindow, selectedGame.ProcessName, out selectedGame))
            {
                ShowNoticeDialog(T("The selected window is no longer available."), T("Anchor Mode"));
                return;
            }
            if (selectedGame.IsMinimized)
            {
#if DEBUG
                LogAnchorRestoreWarning(selectedGame, windowProcessId, anyWindow);
#endif
                ShowNoticeDialog(T("Restore the selected window before anchoring."), T("Anchor Mode"));
                return;
            }
            Rectangle gameBounds = selectedGame.Bounds;

            Rectangle workArea = Screen.FromRectangle(gameBounds).WorkingArea;
            if (!TryFitOrRepositionAnchor(gameWindow, ref gameBounds, workArea, anyWindow,
                preferDetails: true))
            {
                int availableLeft = gameBounds.Left - workArea.Left;
                int availableRight = workArea.Right - gameBounds.Right;
                string detail = string.Format(T("Anchor Mode needs at least {0} px on the left and {1} px on the right."),
                    MinimumAnchorGalleryWidth, MinimumDetailsPanelWidth) +
                    Environment.NewLine + Environment.NewLine +
                    T("Available space") + ":  " + availableLeft + " px  |  " + availableRight + " px";
                ShowNoticeDialog(detail, T("Not enough room beside the game"));
                return;
            }

            anchorCanRepositionWindow = anyWindow;
            anchoredWindowProcessId = windowProcessId;
            StartAnchorMode(gameWindow, gameBounds);
        }

#if DEBUG
        private static void LogAnchorRestoreWarning(AnchorGameWindowCandidate selected, uint processId, bool anyWindow)
        {
            string FormatHandle(IntPtr handle) => $"0x{handle.ToInt64():X}";
            string FormatRect(NativeWindowRect bounds) => $"({bounds.Left},{bounds.Top})-({bounds.Right},{bounds.Bottom})";
            var log = new StringBuilder();
            log.AppendLine($"{DateTimeOffset.Now:O} Anchor restore warning: process={selected.ProcessName} pid={processId}" +
                $" selected={FormatHandle(selected.Handle)} picker={(anyWindow ? "any-window" : "AliceSoft")}" +
                $" selectedMinimized={selected.IsMinimized} foreground={FormatHandle(GetForegroundWindow())}");

            void AppendWindow(IntPtr handle, string label)
            {
                uint thread = GetWindowThreadProcessId(handle, out uint windowProcessId);
                var title = new StringBuilder(256);
                GetWindowText(handle, title, title.Capacity);
                string singleLineTitle = title.ToString().Replace("\r", "\\r").Replace("\n", "\\n");
                var placement = new NativeWindowPlacement { Length = Marshal.SizeOf(typeof(NativeWindowPlacement)) };
                bool hasPlacement = GetWindowPlacement(handle, ref placement);
                string showCommand = hasPlacement ? placement.ShowCommand.ToString() : "unavailable";
                string normalBounds = hasPlacement ? FormatRect(placement.NormalPosition) : "unavailable";
                string bounds = GetWindowRect(handle, out var rect) ? FormatRect(rect) : "unavailable";
                log.AppendLine($"  {label} hwnd={FormatHandle(handle)} pid={windowProcessId} tid={thread}" +
                    $" IsIconic={IsIconic(handle)} IsWindowVisible={IsWindowVisible(handle)}" +
                    $" showCmd={showCommand} bounds={bounds} normalBounds={normalBounds} title=\"{singleLineTitle}\"");
            }

            AppendWindow(selected.Handle, "selected");
            EnumWindows((handle, state) =>
            {
                if (handle != selected.Handle)
                {
                    GetWindowThreadProcessId(handle, out uint candidateProcessId);
                    if (candidateProcessId == processId) AppendWindow(handle, "same-process");
                }
                return true;
            }, IntPtr.Zero);
            log.AppendLine();
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "anchor-restore-diagnostics.log"),
                    log.ToString(), Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
#endif

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr window, uint flags);

        private DialogResult ShowWithAnchorOwner(Func<IWin32Window, DialogResult> show)
        {
            if (!isAnchorModeActive || anchorLeftWindow?.Visible != true)
                return show(this);

            CloseFilterPopups();
            HideRichMetadataPopup();
            bool wasDialogOpen = isAboutDialogOpen;
            isAboutDialogOpen = true;
            anchorActivationDeadline = DateTime.MinValue;
            try
            {
                return show(anchorLeftWindow);
            }
            finally
            {
                isAboutDialogOpen = wasDialogOpen;
            }
        }

        private void StartAnchorMode(IntPtr gameWindow, Rectangle gameBounds)
        {
            CloseFilterPopups();
            HideRichMetadataPopup();
            savedGalleryBounds = panel1.Bounds;
            savedDetailsBounds = Panel2.Bounds;
            savedGalleryDock = panel1.Dock;
            savedDetailsDock = Panel2.Dock;
            savedMenuDock = AppMenuStrip.Dock;
            savedMenuLayout = AppMenuStrip.LayoutStyle;
            anchoredGameWindow = gameWindow;
            anchorGameWasMinimized = false;
            anchorAppWasMinimized = false;
            anchorActivationDeadline = DateTime.MinValue;

            anchorLeftWindow = CreateAnchorSideWindow(resizeFromLeft: true, deferWidthResize: true);
            anchorLeftWindow.ShowInTaskbar = true;
            anchorLeftWindow.Text = "ACCT";
            anchorLeftWindow.Icon = Icon;
            anchorLeftWindow.Activated += AnchorTaskbarWindow_Activated;
            anchorLeftWindow.Resize += AnchorTaskbarWindow_Resize;
            anchorLeftWindow.Deactivate += ReleaseGalleryColumnFocus;
            anchorRightWindow = CreateAnchorSideWindow(resizeFromRight: true);
            anchorLeftWindow.FormClosing += AnchorSideWindow_FormClosing;
            anchorRightWindow.FormClosing += AnchorSideWindow_FormClosing;

            // Retain foreground ownership until the game is activated, without exposing
            // the main window as its controls move to the two companion windows.
            double previousOpacity = Opacity;
            try
            {
                Opacity = 0;
                anchorLeftWindow.Opacity = 0;
                anchorRightWindow.Opacity = 0;
                PrepareAnchorPanels(gameBounds);
                if (gameProgressForm?.Visible == true && gameProgressForm.WindowState != FormWindowState.Minimized)
                    TryDockAnchorGameProgress(gameProgressForm);
                FinishAnchorProfileLayout();
                PaintAnchorTransition(anchorLeftWindow);
                PaintAnchorTransition(anchorRightWindow);
                Hide();
            }
            finally
            {
                Opacity = previousOpacity;
                anchorLeftWindow.Opacity = 1;
                anchorRightWindow.Opacity = 1;
            }
            anchorLeftWindow.Refresh();
            anchorRightWindow.Refresh();
            ConfigureAnchorProgressDragHandle();

            anchorFollowTimer = new System.Windows.Forms.Timer { Interval = 350 };
            anchorFollowTimer.Tick += AnchorFollowTimer_Tick;
            anchorFollowTimer.Start();
        }

        private void FinishAnchorProfileLayout()
        {
            // Docking has finished. Resolve the delayed profile pagination before revealing the window.
            if (!profileFieldsResizeTimer.Enabled) return;
            profileFieldsResizeTimer.Stop();
            ReflowProfileFields();
        }

        private static void PaintAnchorTransition(Form window)
        {
            RedrawWindow(window.Handle, IntPtr.Zero, IntPtr.Zero,
                RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
        }

        private static void RevealAnchorCompanion(Form window, Action place, Action finishLayout)
        {
            if (window.Visible)
            {
                place();
                return;
            }

            double opacity = window.Opacity;
            try
            {
                window.Opacity = 0;
                place();
                window.Show();
                finishLayout();
                PaintAnchorTransition(window);
            }
            finally
            {
                // Removing WS_EX_LAYERED invalidates the first paint. Keep the
                // companion hidden until its scrollbars have covered the native gutters.
                var handle = window.Handle;
                bool held = SetFrameCloaked(handle, true);
                try
                {
                    window.Opacity = opacity;
                    PaintAnchorTransition(window);
                }
                finally { if (held) SetFrameCloaked(handle, false); }
            }
        }

        private void PrepareAnchorPanels(Rectangle gameBounds)
        {
            SuspendLayout();
            try
            {
                Controls.Remove(panel1);
                Controls.Remove(Panel2);
                Controls.Remove(AppMenuStrip);
            }
            finally
            {
                ResumeLayout(false);
            }
            anchorLeftWindow.Controls.Add(panel1);
            anchorLeftWindow.Controls.Add(AppMenuStrip);
            anchorLeftWindow.MainMenuStrip = AppMenuStrip;
            anchorRightWindow.Controls.Add(Panel2);
            anchorRightWindow.Controls.Add(CreateAnchorDetailsResizeGrip());

            AppMenuStrip.Dock = DockStyle.Top;
            AppMenuStrip.LayoutStyle = ToolStripLayoutStyle.Flow;
            ((FlowLayoutSettings)AppMenuStrip.LayoutSettings).WrapContents = true;
            panel1.Dock = DockStyle.Fill;
            Panel2.Dock = DockStyle.Fill;
            mainGalleryResizeGrip.Visible = false;
            anchorGalleryResizeGrip = CreateGalleryResizeGrip(anchored: true);
            panel1.Controls.Add(anchorGalleryResizeGrip);
            anchorGalleryResizeGrip.BringToFront();

            isAnchorModeActive = true;
            ApplyUiLanguage();
            PlaceAnchorWindows(gameBounds);
            anchorLeftWindow.Show();
            anchorRightWindow.Show();
            RefreshGalleryAfterAnchorModeChange();
            // Transfer foreground while the main ACCT window still owns the
            // user interaction that started Anchor Mode.
            ActivateAnchoredGameWindow();
            PlaceAnchorWindows(gameBounds);
        }

        private void AddAnchorSeparator(Form host, bool onRight, Form neighbor = null)
        {
            var separator = new Panel
            {
                Name = "AnchorEdgeSeparator",
                TabStop = false
            };
            void Position(object sender, EventArgs args)
            {
                int top = 0;
                int bottom = host.ClientSize.Height;
                if (neighbor != null)
                {
                    top = Math.Max(0, neighbor.Top - host.Top);
                    bottom = Math.Min(bottom, neighbor.Bottom - host.Top);
                    bool touches = onRight ? neighbor.Left == host.Right : neighbor.Right == host.Left;
                    separator.Visible = neighbor.Visible && touches && bottom > top;
                }
                separator.SetBounds(onRight ? Math.Max(0, host.ClientSize.Width - 1) : 0,
                    top, 1, Math.Max(0, bottom - top));
            }
            host.ClientSizeChanged += Position;
            if (neighbor != null)
            {
                host.LocationChanged += Position;
                neighbor.LocationChanged += Position;
                neighbor.SizeChanged += Position;
                neighbor.VisibleChanged += Position;
            }
            separator.Disposed += (sender, args) =>
            {
                host.ClientSizeChanged -= Position;
                if (neighbor == null) return;
                host.LocationChanged -= Position;
                neighbor.LocationChanged -= Position;
                neighbor.SizeChanged -= Position;
                neighbor.VisibleChanged -= Position;
            };
            separator.Paint += (sender, args) =>
            {
                using (var fill = new SolidBrush(MainPanelDividerColor))
                    args.Graphics.FillRectangle(fill, separator.ClientRectangle);
            };
            host.Controls.Add(separator);
            Position(host, EventArgs.Empty);
            separator.BringToFront();
        }

        private Control CreateGalleryResizeGrip(bool anchored)
        {
            const int gripWidth = 6;
            var grip = new Panel
            {
                Bounds = new Rectangle(anchored ? 0 : panel1.ClientSize.Width - gripWidth,
                    1, gripWidth, Math.Max(0, panel1.ClientSize.Height - 1)),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | (anchored ? AnchorStyles.Left : AnchorStyles.Right),
                Cursor = Cursors.SizeWE,
                TabStop = false,
                Name = anchored ? "AnchorGalleryResizeGrip" : "MainGalleryResizeGrip"
            };
            uiToolTip.SetToolTip(grip, T("Drag to resize. Double-click to restore automatic width."));

            int startX = 0;
            int startWidth = 0;
            GalleryWidthPreview guide = null;
            int RequestedWidth(Point point) => startWidth +
                (grip.PointToScreen(point).X - startX) * (anchored ? -1 : 1);
            void ClearGuide()
            {
                if (guide == null) return;
                guide.Dispose();
                guide = null;
                if (IsHandleCreated && Visible && !Disposing && !IsDisposed)
                    RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero,
                        RDW_INVALIDATE | RDW_NOERASE | RDW_ALLCHILDREN | RDW_UPDATENOW);
            }
            grip.MouseDown += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left) return;
                startX = grip.PointToScreen(args.Location).X;
                startWidth = panel1.Width;
                grip.Capture = true;
            };
            if (!anchored)
                grip.MouseMove += (sender, args) =>
                {
                    if (!grip.Capture || args.Button != MouseButtons.Left) return;
                    int width = ConstrainMainGalleryWidth(RequestedWidth(args.Location));
                    var line = width == startWidth ? Rectangle.Empty : Rectangle.Intersect(ClientRectangle,
                        new Rectangle(panel1.Left + width, panel1.Top, 2, panel1.Height));
                    if (guide == null)
                    {
                        if (line.IsEmpty || !Visible) return;
                        var snapshot = GalleryTransitionFrame.CaptureBitmap(this, clientOnly: true);
                        if (snapshot == null) return;
                        guide = new GalleryWidthPreview(snapshot, MainPanelDividerColor) { Bounds = ClientRectangle };
                        Controls.Add(guide);
                        guide.BringToFront();
                    }
                    guide.MoveLine(line);
                };
            grip.MouseUp += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left || !grip.Capture) return;
                int width = RequestedWidth(args.Location);
                grip.Capture = false;
                // Reflow the gallery once, after the drag ends.
                if (width != startWidth) SetManualGalleryWidth(width, anchored);
            };
            grip.MouseDoubleClick += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left) return;
                grip.Capture = false;
                SetManualGalleryWidth(null, anchored);
            };
            grip.MouseCaptureChanged += (sender, args) =>
            {
                if (!grip.Capture) ClearGuide();
            };
            grip.Disposed += (sender, args) =>
            {
                ClearGuide();
                uiToolTip.SetToolTip(grip, null);
            };
            return grip;
        }

        // The cover stays in place. Repainting the previous stripe restores the
        // exact pixels beneath it without uncovering child windows during the drag.
        private sealed class GalleryWidthPreview : Control
        {
            private readonly Bitmap snapshot;
            private readonly SolidBrush lineBrush;
            private Rectangle line;

            internal GalleryWidthPreview(Bitmap snapshot, Color lineColor)
            {
                this.snapshot = snapshot;
                lineBrush = new SolidBrush(lineColor);
                Enabled = false;
                TabStop = false;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            }

            internal void MoveLine(Rectangle bounds)
            {
                if (line == bounds) return;
                if (!line.IsEmpty) Invalidate(line);
                line = bounds;
                if (!line.IsEmpty) Invalidate(line);
                Update();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.DrawImageUnscaled(snapshot, 0, 0);
                if (!line.IsEmpty) e.Graphics.FillRectangle(lineBrush, line);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    snapshot.Dispose();
                    lineBrush.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        private int ConstrainMainGalleryWidth(int requestedWidth) =>
            Math.Max(MinimumAnchorGalleryWidth,
                Math.Min(requestedWidth, Math.Min(MaximumAnchorGalleryWidth, ClientSize.Width - MinimumDetailsPanelWidth)));

        private int GalleryWidthFromPreference(int? widthAboveMinimum) => widthAboveMinimum.HasValue
            ? MinimumAnchorGalleryWidth + Math.Min(widthAboveMinimum.Value, MaximumAnchorGalleryWidth - MinimumAnchorGalleryWidth)
            : MaximumAnchorGalleryWidth;

        private void SetManualGalleryWidth(int? requestedWidth, bool anchored)
        {
            if (anchored)
            {
                anchorGalleryWidthAboveMinimum = requestedWidth.HasValue
                    ? (int?)(Math.Max(MinimumAnchorGalleryWidth, Math.Min(MaximumAnchorGalleryWidth, requestedWidth.Value)) -
                        MinimumAnchorGalleryWidth)
                    : null;
                ResizeAnchorGallery(GalleryWidthFromPreference(anchorGalleryWidthAboveMinimum));
                return;
            }

            int? widthAboveMinimum = requestedWidth.HasValue
                ? (int?)(ConstrainMainGalleryWidth(requestedWidth.Value) - MinimumAnchorGalleryWidth)
                : null;
            bool preferenceChanged = mainGalleryWidthAboveMinimum != widthAboveMinimum ||
                (widthAboveMinimum.HasValue && mainGalleryColumnsForWidth != galleryColumnCount);
            mainGalleryWidthAboveMinimum = widthAboveMinimum;
            mainGalleryColumnsForWidth = galleryColumnCount;
            ResizeMainGallery(GalleryWidthFromPreference(mainGalleryWidthAboveMinimum));
            if (preferenceChanged) SaveGameSelection();
        }

        private void ApplyMainGalleryWidth(int width)
        {
            int minimumWindowWidth = Width - ClientSize.Width + width + MinimumDetailsPanelWidth;
            if (MinimumSize.Width != minimumWindowWidth)
                MinimumSize = new Size(minimumWindowWidth, MinimumSize.Height);
            panel1.Width = width;
        }

        private void ResizeMainGallery(int requestedWidth, bool columnsChanged = false)
        {
            int width = ConstrainMainGalleryWidth(requestedWidth);
            int minimumWindowWidth = Width - ClientSize.Width + width + MinimumDetailsPanelWidth;
            if (!columnsChanged && panel1.Width == width && MinimumSize.Width == minimumWindowWidth) return;

            var viewport = CaptureGalleryViewport();
            using (var snapshot = Visible && Opacity > 0 ? GalleryTransitionFrame.CaptureBitmap(this, clientOnly: true) : null)
            {
                // Cover the changing layout inside the app without copying its non-client frame.
                using (var overlay = snapshot == null ? null : new PictureBox
                {
                    Name = "MainGalleryTransition", Bounds = ClientRectangle, Image = snapshot,
                    Enabled = false, TabStop = false
                })
                {
                    if (overlay != null)
                    {
                        Controls.Add(overlay);
                        overlay.BringToFront();
                        overlay.Update();
                    }
                    ApplyMainGalleryWidth(width);
                    UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false, viewport: viewport, redrawDeferred: true);
                    if (GetOpenManagedPopup() != null) PositionAffiliationPopup();
                }
                if (Visible)
                    RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero,
                        RDW_INVALIDATE | RDW_NOERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
            }
        }

        private void ResizeAnchorGallery(int requestedWidth)
        {
            if (!TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var game)) return;
            Rectangle workArea = Screen.FromRectangle(game.Bounds).WorkingArea;
            preferredAnchorGalleryWidth = Math.Max(MinimumAnchorGalleryWidth, Math.Min(requestedWidth, MaximumAnchorGalleryWidth));
            if (!TryFitAnchorPanels(game.Bounds, workArea) ||
                anchorLeftWindow.Width == currentAnchorGalleryWidth) return;
            PlaceAnchorWindows(game.Bounds, galleryLayoutRequested: true);
            if (GetOpenManagedPopup() != null) PositionAffiliationPopup();
        }

        private void UpdateGalleryMenuMetrics()
        {
            if (anchorGalleryColumnHost == null) return;
            AppMenuStrip.SuspendLayout();
            try
            {
                UpdateGalleryMenuCaptions(false);
                MeasureGalleryMenu();
                LayoutAnchorGalleryColumnControls();
            }
            finally { AppMenuStrip.ResumeLayout(true); }
            // A language switch can leave the height of a transient third row behind.
            if (AppMenuStrip.LayoutStyle == ToolStripLayoutStyle.Flow)
                AppMenuStrip.Height = AppMenuStrip.GetPreferredSize(new Size(AppMenuStrip.Width, 0)).Height;
            SetAnchorColumnButtonLabel(fewerGalleryColumnsButton, "Fewer gallery columns");
            SetAnchorColumnButtonLabel(moreGalleryColumnsButton, "More gallery columns");
        }

        private void UpdateGalleryMenuCaptions(bool compact)
        {
            sortingMenuItem.Text = T(compact ? "Order" : "Sorting");
            progressOverlayMenu.Text = T(compact ? "Overlay" : "Progress overlay");
        }

        private void MeasureGalleryMenu()
        {
            int firstRow = 0;
            int secondRow = 0;
            bool afterProgressOverlay = false;
            foreach (ToolStripItem item in AppMenuStrip.Items)
            {
                if (!item.Available || item == anchorGalleryColumnHost || item == anchorGalleryColumnSpacer) continue;
                int width = item.GetPreferredSize(Size.Empty).Width + item.Margin.Horizontal;
                if (afterProgressOverlay) secondRow += width;
                else firstRow += width;
                afterProgressOverlay |= ReferenceEquals(item, progressOverlayMenu);
            }
            fullAnchorMenuRowWidth = Math.Max(firstRow, secondRow + AnchorColumnControlsWidth);
            fullGalleryMenuWidth = firstRow + secondRow + AnchorColumnControlsWidth;
        }

        private void InitializeGalleryColumnControls()
        {
            var group = new FlowLayoutPanel
            {
                AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty,
                FlowDirection = FlowDirection.RightToLeft, WrapContents = false
            };
            fewerGalleryColumnsButton = CreateAnchorColumnButton("−", "Fewer gallery columns", -1);
            moreGalleryColumnsButton = CreateAnchorColumnButton("+", "More gallery columns", 1);
            group.Controls.Add(moreGalleryColumnsButton);
            group.Controls.Add(fewerGalleryColumnsButton);
            anchorGalleryColumnHost = new ToolStripControlHost(group)
            {
                Name = "AnchorGalleryColumnControls",
                Alignment = ToolStripItemAlignment.Right, Overflow = ToolStripItemOverflow.Never,
                AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty
            };
            // Use an unpainted menu item to align the fixed-width buttons in the wrapped row.
            anchorGalleryColumnSpacer = new ToolStripLabel
            {
                Available = false, AutoSize = false, Enabled = false,
                Margin = Padding.Empty, Padding = Padding.Empty, Overflow = ToolStripItemOverflow.Never
            };
            AppMenuStrip.Items.Add(anchorGalleryColumnSpacer);
            AppMenuStrip.Items.Add(anchorGalleryColumnHost);
            mainGalleryResizeGrip = CreateGalleryResizeGrip(anchored: false);
            panel1.Controls.Add(mainGalleryResizeGrip);
            mainGalleryResizeGrip.BringToFront();
            AppMenuStrip.SizeChanged += AnchorGalleryMenuSizeChanged;
            Deactivate += ReleaseGalleryColumnFocus;
            UpdateAnchorGalleryColumnColors();
            UpdateAnchorGalleryColumnAvailability();
            LayoutAnchorGalleryColumnControls();
        }

        private Button CreateAnchorColumnButton(string text, string label, int delta)
        {
            var button = new Button
            {
                Text = text, Width = AnchorColumnButtonWidth,
                Margin = Padding.Empty, Padding = Padding.Empty, FlatStyle = FlatStyle.Flat
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (sender, args) => ChangeAnchorGalleryColumns(delta);
            SetAnchorColumnButtonLabel(button, label);
            button.Disposed += (sender, args) => uiToolTip.SetToolTip(button, null);
            return button;
        }

        private void ReleaseGalleryColumnFocus(object sender, EventArgs e)
        {
            if (sender is Form owner &&
                (owner.ActiveControl == fewerGalleryColumnsButton || owner.ActiveControl == moreGalleryColumnsButton))
            {
                // Return keyboard navigation to the gallery when Windows reactivates this window.
                owner.ActiveControl = FlowLayoutPanelCharacterGallery;
            }
        }

        private void SetAnchorColumnButtonLabel(Button button, string label)
        {
            button.AccessibleName = T(label);
            uiToolTip.SetToolTip(button, button.AccessibleName);
        }

        private void UpdateAnchorGalleryColumnColors()
        {
            if (anchorGalleryColumnHost == null) return;
            var palette = (AppMenuStrip.Renderer as ToolStripProfessionalRenderer)?.ColorTable ?? new DarkerMenuColorTable();
            anchorGalleryColumnHost.Control.BackColor = AppMenuStrip.BackColor;
            foreach (var button in new[] { fewerGalleryColumnsButton, moreGalleryColumnsButton })
            {
                button.BackColor = AppMenuStrip.BackColor;
                button.ForeColor = GameMenuItem.ForeColor;
                button.FlatAppearance.MouseOverBackColor = palette.MenuItemSelected;
                button.FlatAppearance.MouseDownBackColor = palette.MenuItemSelected;
            }
        }

        private void AnchorGalleryMenuSizeChanged(object sender, EventArgs e) => LayoutAnchorGalleryColumnControls();

        private void LayoutAnchorGalleryColumnControls(int? menuWidth = null)
        {
            if (anchorGalleryColumnHost == null) return;
            int available = (menuWidth ?? AppMenuStrip.ClientSize.Width) - AppMenuStrip.Padding.Horizontal;
            int required = AppMenuStrip.LayoutStyle == ToolStripLayoutStyle.Flow
                ? fullAnchorMenuRowWidth : fullGalleryMenuWidth;
            UpdateGalleryMenuCaptions(available < required);
            int used = 0;
            int rowHeight = 0;
            foreach (ToolStripItem item in AppMenuStrip.Items)
            {
                if (!item.Available || item == anchorGalleryColumnHost || item == anchorGalleryColumnSpacer) continue;
                Size size = item.GetPreferredSize(Size.Empty);
                int width = size.Width + item.Margin.Horizontal;
                if (used + width > available) used = 0;
                used += width;
                rowHeight = Math.Max(rowHeight, size.Height + item.Margin.Vertical);
            }
            int remaining = available - used;
            if (remaining < AnchorColumnControlsWidth) remaining = available;
            int spacerWidth = AppMenuStrip.LayoutStyle == ToolStripLayoutStyle.Flow
                ? Math.Max(0, remaining - AnchorColumnControlsWidth) : 0;
            if (spacerWidth > 0) anchorGalleryColumnSpacer.Size = new Size(spacerWidth, rowHeight);
            anchorGalleryColumnSpacer.Available = spacerWidth > 0;

            var hostSize = new Size(AnchorColumnControlsWidth, rowHeight);
            if (anchorGalleryColumnHost.Size == hostSize) return;
            fewerGalleryColumnsButton.Height = moreGalleryColumnsButton.Height = rowHeight;
            anchorGalleryColumnHost.Size = hostSize;
        }

        private void UpdateAnchorGalleryColumnAvailability()
        {
            if (anchorGalleryColumnHost == null) return;
            fewerGalleryColumnsButton.Enabled = galleryColumnCount > 2;
            moreGalleryColumnsButton.Enabled = galleryColumnCount < 4 &&
                (!isAnchorModeActive || GalleryWidthAvailableWithProgress(availableAnchorGalleryWidth) >= GetMinimumAnchorGalleryWidth(galleryColumnCount + 1));
        }

        private void ChangeAnchorGalleryColumns(int delta)
        {
            int columns = galleryColumnCount + delta;
            if (columns < 2 || columns > 4) return;
            if (!isAnchorModeActive)
            {
                if (mainGalleryWidthAboveMinimum == null && panel1.Width == MinimumAnchorGalleryWidth)
                    mainGalleryWidthAboveMinimum = 0;
                galleryColumnCount = columns;
                preferredAnchorGalleryWidth = GalleryWidthFromPreference(anchorGalleryWidthAboveMinimum);
                UpdateAnchorGalleryColumnAvailability();
                ResizeMainGallery(GalleryWidthFromPreference(mainGalleryWidthAboveMinimum), columnsChanged: true);
                if (mainGalleryWidthAboveMinimum.HasValue)
                {
                    mainGalleryColumnsForWidth = columns;
                    SaveGameSelection();
                }
                return;
            }

            if (!TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var game)) return;
            Rectangle workArea = Screen.FromRectangle(game.Bounds).WorkingArea;
            int minimumWidth = GetMinimumAnchorGalleryWidth(columns);
            if (GalleryWidthAvailableWithProgress(game.Bounds.Left - workArea.Left) < minimumWidth ||
                workArea.Right - game.Bounds.Right < MinimumDetailsPanelWidth) return;

            int oldWidth = anchorLeftWindow.Width;
            if (anchorGalleryWidthAboveMinimum == null && oldWidth == MinimumAnchorGalleryWidth)
                anchorGalleryWidthAboveMinimum = 0;
            galleryColumnCount = columns;
            preferredAnchorGalleryWidth = GalleryWidthFromPreference(anchorGalleryWidthAboveMinimum);
            if (!TryFitAnchorPanels(game.Bounds, workArea)) return;
            var pane = anchorLeftWindow;
            using (var frame = GalleryTransitionFrame.ShowOver(pane))
            {
                // The old frame covers only the original bounds. Keep the extra width
                // transparent until PlaceAnchorWindows finishes its synchronous repaint.
                bool expanding = frame != null && currentAnchorGalleryWidth > oldWidth;
                double opacity = pane.Opacity;
                try
                {
                    if (expanding) pane.Opacity = 0;
                    PlaceAnchorWindows(game.Bounds, galleryLayoutRequested: true);
                }
                finally
                {
                    if (expanding && !pane.IsDisposed) pane.Opacity = opacity;
                }
            }
        }

        // Keep the previous frame aligned with the game until all child windows have repainted.
        internal sealed class GalleryTransitionFrame : Form
        {
            [DllImport("user32.dll")]
            private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);

            private readonly Bitmap snapshot;

            protected override bool ShowWithoutActivation => true;

            private GalleryTransitionFrame(Form pane, Bitmap snapshot)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                Bounds = pane.Bounds;
                this.snapshot = snapshot;
                SetStyle(ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint, true);
            }

            public static Bitmap CaptureBitmap(Form pane, bool clientOnly)
            {
                const uint renderFullContent = 2;
                const uint renderClientOnly = 1;
                Size size = clientOnly ? pane.ClientSize : pane.Size;
                if (size.Width <= 0 || size.Height <= 0) return null;
                var image = new Bitmap(size.Width, size.Height);
                try
                {
                    using (var graphics = Graphics.FromImage(image))
                    {
                        IntPtr dc = graphics.GetHdc();
                        try
                        {
                            if (PrintWindow(pane.Handle, dc, renderFullContent | (clientOnly ? renderClientOnly : 0)))
                                return image;
                        }
                        finally { graphics.ReleaseHdc(dc); }
                    }
                }
                catch
                {
                    image.Dispose();
                    throw;
                }
                image.Dispose();
                return null;
            }

            [DllImport("dwmapi.dll")]
            private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out NativeFrameBounds bounds, int size);

            [StructLayout(LayoutKind.Sequential)]
            private struct NativeFrameBounds
            {
                public int Left, Top, Right, Bottom;
            }

            private static Bitmap CaptureThemeFrame(Form pane, Rectangle clientBounds, out Rectangle bounds)
            {
                bounds = clientBounds;
                var client = CaptureBitmap(pane, clientOnly: true);
                if (client == null) return null;
                const int extendedFrameBounds = 9;
                if (DwmGetWindowAttribute(pane.Handle, extendedFrameBounds, out var frame, 16) != 0 ||
                    frame.Bottom != clientBounds.Bottom + 1)
                    return client;

                // Cloaking hides the one-pixel native bottom edge too. Preserve
                // that row along with the client without copying the resize grip.
                var extended = new Rectangle(clientBounds.Location, new Size(client.Width, client.Height + 1));
                var snapshot = new Bitmap(extended.Width, extended.Height);
                try
                {
                    using (var graphics = Graphics.FromImage(snapshot))
                    {
                        graphics.DrawImageUnscaled(client, 0, 0);
                        graphics.CopyFromScreen(clientBounds.Left, clientBounds.Bottom,
                            0, client.Height, new Size(client.Width, 1));
                    }
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    snapshot.Dispose();
                    return client;
                }
                client.Dispose();
                bounds = extended;
                return snapshot;
            }
            public static GalleryTransitionFrame ShowOver(Form pane, bool independent = false, bool preserveThemeBottomEdge = false)
            {
                Rectangle bounds = independent ? pane.RectangleToScreen(pane.ClientRectangle) : pane.Bounds;
                var image = preserveThemeBottomEdge ? CaptureThemeFrame(pane, bounds, out bounds)
                    : CaptureBitmap(pane, clientOnly: independent);
                if (image == null) return null;
                GalleryTransitionFrame frame = null;
                try
                {
                    frame = new GalleryTransitionFrame(pane, image);
                    if (independent)
                    {
                        // A cloaked owner also hides its owned windows during maximize.
                        frame.Bounds = bounds;
                        frame.TopMost = pane.TopMost;
                        frame.Show();
                    }
                    else frame.Show(pane);
                    frame.Update();
                    return frame;
                }
                catch
                {
                    if (frame == null) image.Dispose();
                    else frame.Dispose();
                    throw;
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.DrawImageUnscaled(snapshot, 0, 0);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) snapshot?.Dispose();
                base.Dispose(disposing);
            }
        }

        private Control CreateAnchorDetailsResizeGrip()
        {
            var grip = new Panel
            {
                Dock = DockStyle.Right,
                Width = 6,
                Cursor = Cursors.SizeWE,
                BackColor = Panel2.BackColor,
                TabStop = false
            };
            grip.Paint += (sender, args) =>
            {
                using (var divider = new Pen(MainPanelDividerColor))
                    args.Graphics.DrawLine(divider, 0, 0, grip.ClientSize.Width, 0);
            };
            uiToolTip.SetToolTip(grip, T("Drag to resize. Double-click to restore automatic width."));

            int startX = 0;
            int startWidth = 0;
            grip.MouseDown += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left) return;
                startX = grip.PointToScreen(args.Location).X;
                startWidth = currentAnchorDetailsWidth;
                grip.Capture = true;
            };
            grip.MouseMove += (sender, args) =>
            {
                if (!grip.Capture || args.Button != MouseButtons.Left) return;
                int delta = grip.PointToScreen(args.Location).X - startX;
                if (delta == 0 && currentAnchorDetailsWidth == startWidth) return;
                ResizeAnchorDetails(Math.Min(startWidth + delta, availableAnchorDetailsWidth));
            };
            grip.MouseUp += (sender, args) => grip.Capture = false;
            grip.MouseDoubleClick += (sender, args) =>
            {
                if (args.Button == MouseButtons.Left) ResizeAnchorDetails(AnchorDetailsWidth);
            };
            grip.Disposed += (sender, args) => uiToolTip.SetToolTip(grip, null);
            return grip;
        }

        private bool pendingDetailRows, resizingStackedWidth;
        private ResizeBarFrame resizeBarFrame;
        private ResizeBarFrame progressBarFrame;

        private void MoveProgressBarFrame(Form pane, int delta)
        {
            if (!pane.Capture || (pane != SplitProgressPane && pane != anchorProgressDockWindow)) return;
            var bar = gameProgressForm?.ActivePageBar;
            if (bar?.Visible != true)
            {
                progressBarFrame?.Hide();
                return;
            }
            if (progressBarFrame == null)
            {
                progressBarFrame = new ResizeBarFrame(bar, Color.Empty);
                progressBarFrame.Position(pane, 0);
                bar.DragSurfaceActive = true;
                bar.Invalidate();
            }
            progressBarFrame.Invalidate();
            progressBarFrame.Position(pane, delta);
        }

        // Keep the live scrollbar over the exposed strip while the table cells reflow.
        private sealed class ResizeBarFrame : Form
        {
            private readonly ProgressScrollBar bar;
            private readonly Color dividerColor;
            private int barTop;
            protected override bool ShowWithoutActivation => true;

            public ResizeBarFrame(ProgressScrollBar bar, Color dividerColor)
            {
                this.bar = bar;
                this.dividerColor = dividerColor;
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                DoubleBuffered = true;
            }

            public void Position(Form pane, int delta)
            {
                var panel = bar.Parent;
                var origin = panel.PointToScreen(new Point(bar.Left, 0));
                barTop = bar.Top;
                BackColor = panel.BackColor;
                int width = dividerColor.IsEmpty ? bar.Width : pane.Right - origin.X;
                // WinForms can widen a new top-level window to the system minimum.
                // Create it hidden, then apply the narrow strip bounds before Show.
                if (!IsHandleCreated) CreateHandle();
                Bounds = new Rectangle(origin.X + delta, origin.Y, width, panel.Height);
                if (!Visible) Show(pane);
                Update();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && !bar.IsDisposed && bar.DragSurfaceActive)
                {
                    bar.DragSurfaceActive = false;
                    if (bar.Visible) bar.Refresh();
                }
                base.Dispose(disposing);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var state = e.Graphics.Save();
                try
                {
                    e.Graphics.TranslateTransform(0, barTop);
                    e.Graphics.SetClip(bar.ClientRectangle);
                    using (var args = new PaintEventArgs(e.Graphics, bar.ClientRectangle))
                        bar.PaintBar(args);
                }
                finally { e.Graphics.Restore(state); }
                if (dividerColor.IsEmpty) return;
                using (var divider = new Pen(dividerColor))
                    e.Graphics.DrawLine(divider, 0, 0, ClientSize.Width, 0);
            }
        }

        private void ResizeAnchorDetails(int requestedWidth)
        {
            preferredAnchorDetailsWidth = Math.Max(MinimumDetailsPanelWidth, Math.Min(AnchorDetailsWidth, requestedWidth));
            int width = Math.Min(preferredAnchorDetailsWidth, DetailsWidthAvailableWithProgress(availableAnchorDetailsWidth));
            if (width == currentAnchorDetailsWidth) return;
            currentAnchorDetailsWidth = width;
            var pane = anchorRightWindow;
            var bar = FlowLayoutPanelDetails.VerticalBar;
            if (pane.Capture && bar?.Visible == true)
            {
                if (resizeBarFrame == null)
                {
                    resizeBarFrame = new ResizeBarFrame(bar, MainPanelDividerColor);
                    resizeBarFrame.Position(pane, 0);
                    // Only the moving surface draws the thumb until capture ends.
                    bar.DragSurfaceActive = true;
                    FlowLayoutPanelDetails.Region = new Region(FlowLayoutPanelDetails.ClientRectangle);
                    bar.Invalidate();
                }
            }
            FlowLayoutPanelDetails.ResizeViewport(() =>
            {
                int delta = width - pane.Width;
                if (progressBarFrame == null) MoveProgressBarFrame(pane, 0);
                if (pane.Capture && Panel2.Parent == pane)
                {
                    // Keep the thumb at the previous edge until the new rows are measured.
                    pane.SuspendLayout();
                    try
                    {
                        resizingStackedWidth = anchorProgressHost?.Parent == pane;
                        try { Panel2.Width += delta; }
                        finally { resizingStackedWidth = false; }
                        if (anchorProgressHost?.Parent == pane)
                            RedrawAfterUpdate(anchorProgressHost, () => anchorProgressHost.Width += delta);
                    }
                    finally { pane.ResumeLayout(false); }
                    resizeBarFrame?.Position(pane, delta);
                }
                MoveProgressBarFrame(pane, 0);
                pane.Width = width;
            });
            MoveProgressBarFrame(pane, 0);
            if (resizeBarFrame != null)
            {
                if (bar.Visible)
                {
                    resizeBarFrame.Invalidate();
                    resizeBarFrame.Position(pane, 0);
                }
                else resizeBarFrame.Hide();
            }
            if (progressDock == ProgressDock.BesideProfile &&
                TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var game))
                FollowProgressDock(game.Bounds, IntPtr.Zero, SwpNoActivate | SwpNoZOrder, gameMoving: false);
            if (GetOpenManagedPopup() != null) PositionAffiliationPopup();
        }

        private void ResizeAnchorPanelHeight(Form window, int? requestedHeight, bool snapBottom = false, bool synchronize = false)
        {
            if (!TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var game)) return;
            if (window is AnchorSideWindow side && side.TrackingHeight &&
                (window == anchorLeftWindow || window == anchorRightWindow))
            {
                side.SetLiveHeightResize(true);
                if (synchronize)
                    ((window == anchorLeftWindow ? anchorRightWindow : anchorLeftWindow) as AnchorSideWindow)
                        ?.SetLiveHeightResize(true);
            }
            Rectangle workArea = Screen.FromRectangle(game.Bounds).WorkingArea;
            if (synchronize && requestedHeight.HasValue && HasStandaloneProgressBottomEdge &&
                anchorProgressDockWindow?.Visible == true && anchorLeftWindow?.Visible == true &&
                anchorRightWindow?.Visible == true &&
                TryAlignThreeBottomEdges(window, requestedHeight.Value, game.Bounds, workArea))
                return;
            if (synchronize && requestedHeight.HasValue &&
                (window == anchorLeftWindow || window == anchorRightWindow) &&
                anchorLeftWindow?.Visible == true && anchorRightWindow?.Visible == true)
            {
                var split = SplitProgressPane;
                if (split == null || AnchorProgressFits(game.Bounds))
                {
                    int minimum = split == null ? Math.Min(MinimumAnchorPanelHeight, game.Bounds.Height)
                        : MinimumCombinedAnchorHeight;
                    int maximum = split == null ? Math.Max(1, workArea.Bottom - game.Bounds.Top)
                        : AvailableCombinedAnchorHeight(game.Bounds, workArea);
                    int height = SnapAnchorBottomHeight(window, requestedHeight.Value, minimum, maximum, includeSidePanels: false);
                    height = Math.Min(maximum, Math.Max(minimum, height));
                    var other = window == anchorLeftWindow ? anchorRightWindow : anchorLeftWindow;
                    int otherHeight = other.Height;
                    if (other == split && otherHeight != height) gameProgressForm?.SetInteractiveResize(true);
                    ApplyAnchorPanelHeight(window, height, game.Bounds, workArea, snapBottom: false);
                    ApplyAnchorPanelHeight(other, height, game.Bounds, workArea, snapBottom: false);
                    if (other.IsHandleCreated && other.Height != otherHeight)
                        RedrawWindow(other.Handle, IntPtr.Zero, IntPtr.Zero, RDW_ALLCHILDREN | RDW_UPDATENOW);
                    return;
                }
            }
            ApplyAnchorPanelHeight(window, requestedHeight, game.Bounds, workArea, snapBottom);
        }

        private bool TryAlignThreeBottomEdges(Form source, int requestedHeight, Rectangle game, Rectangle work)
        {
            var progressBounds = ProgressDockBounds(progressDock, game);
            if (progressBounds.IsEmpty) return false;

            // A side dock starts at the game's top, a bottom dock at its bottom.
            // Clamp one shared screen coordinate so every pane stops at the same edge.
            int minimumProgressHeight = (progressDock == ProgressDock.BelowGame
                ? MinimumProgressHeightBelowGame : GameProgressForm.MinimumProgressHeight) + AnchorVerticalResizeGripHeight;
            int minimum = Math.Max(game.Top + Math.Min(MinimumAnchorPanelHeight, game.Height),
                progressBounds.Top + minimumProgressHeight);
            int maximum = work.Bottom - LogicalToDeviceUnits(AnchorWorkAreaBottomMargin);
            if (minimum > maximum) return false;
            int bottom = Math.Max(minimum, Math.Min(maximum, source.Top + requestedHeight));
            if (source is AnchorSideWindow side && side.TrackingHeight)
            {
                (anchorLeftWindow as AnchorSideWindow)?.SetLiveHeightResize(true);
                (anchorRightWindow as AnchorSideWindow)?.SetLiveHeightResize(true);
                gameProgressForm?.SetInteractiveResize(true);
            }

            var oldProgressBounds = anchorProgressDockWindow.Bounds;
            int sideHeight = bottom - game.Top;
            progressBounds.Height = bottom - progressBounds.Top;
            bool galleryChanged = anchorLeftWindow.Height != sideHeight;
            bool detailsChanged = anchorRightWindow.Height != sideHeight;
            bool progressChanged = oldProgressBounds != progressBounds;
            if (galleryChanged || detailsChanged || progressChanged)
            {
                // Submit all three bounds together so window notifications see one bottom edge.
                var batch = BeginDeferWindowPos(3);
                void Queue(Form pane, Rectangle bounds, bool changed)
                {
                    if (changed && batch != IntPtr.Zero)
                        batch = DeferWindowPos(batch, pane.Handle, IntPtr.Zero,
                            bounds.X, bounds.Y, bounds.Width, bounds.Height, SwpNoActivate | SwpNoZOrder);
                }
                Queue(anchorLeftWindow, new Rectangle(anchorLeftWindow.Location, new Size(anchorLeftWindow.Width, sideHeight)), galleryChanged);
                Queue(anchorRightWindow, new Rectangle(anchorRightWindow.Location, new Size(anchorRightWindow.Width, sideHeight)), detailsChanged);
                Queue(anchorProgressDockWindow, progressBounds, progressChanged);
                if (batch == IntPtr.Zero) return true;

                bool placed = false;
                FlowLayoutPanelCharacterGallery.ResizeViewport(() =>
                    FlowLayoutPanelDetails.ResizeViewport(() => placed = EndDeferWindowPos(batch)));
                if (!placed) return true;
                if (progressChanged) InvalidatePreviousProgressGrip(anchorProgressDockWindow, oldProgressBounds);
            }
            preferredAnchorGalleryHeight = preferredAnchorDetailsHeight = sideHeight;
            preferredProgressDockHeight = progressBounds.Height;

            void PaintChangedNeighbor(Form pane, bool heightChanged)
            {
                if (heightChanged && pane != source && pane.IsHandleCreated)
                    RedrawWindow(pane.Handle, IntPtr.Zero, IntPtr.Zero, RDW_ALLCHILDREN | RDW_UPDATENOW);
            }

            // Separators rely on two window bounds. Finish sizing the group before flushing paints.
            PaintChangedNeighbor(anchorLeftWindow, galleryChanged);
            PaintChangedNeighbor(anchorRightWindow, detailsChanged);
            PaintChangedNeighbor(anchorProgressDockWindow, progressChanged);
            return true;
        }

        private void ApplyAnchorPanelHeight(Form window, int? requestedHeight, Rectangle gameBounds,
            Rectangle workArea, bool snapBottom)
        {
            int bottom = workArea.Bottom;
            if (window == anchorProgressDockWindow)
            {
                if (snapBottom && requestedHeight.HasValue && HasStandaloneProgressBottomEdge)
                {
                    bool belowGame = progressDock == ProgressDock.BelowGame;
                    requestedHeight = SnapAnchorBottomHeight(window, requestedHeight.Value,
                        (belowGame ? MinimumProgressHeightBelowGame : GameProgressForm.MinimumProgressHeight)
                            + AnchorVerticalResizeGripHeight,
                        bottom - LogicalToDeviceUnits(AnchorWorkAreaBottomMargin) - (belowGame ? gameBounds.Bottom : gameBounds.Top));
                }
                ResizeAnchorProgressDock(gameBounds, requestedHeight);
                return;
            }
            bool isGallery = window == anchorLeftWindow;
            var scrollPane = isGallery ? FlowLayoutPanelCharacterGallery : FlowLayoutPanelDetails;
            if (window == SplitProgressPane)
            {
                if (!AnchorProgressFits(gameBounds)) return;
                if (snapBottom && requestedHeight.HasValue)
                    requestedHeight = SnapAnchorBottomHeight(window, requestedHeight.Value,
                        MinimumCombinedAnchorHeight, AvailableCombinedAnchorHeight(gameBounds, workArea));
                preferredCombinedAnchorHeight = requestedHeight;
                int combinedHeight = CombinedAnchorHeight(gameBounds, isGallery);
                int progressHeight = DockedProgressHeight(gameBounds, combinedHeight);
                if (window.Height == combinedHeight && anchorProgressHost.Height == progressHeight) return;
                scrollPane.ResizeViewport(() =>
                {
                    window.SuspendLayout();
                    try
                    {
                        window.Height = combinedHeight;
                        anchorProgressHost.Height = progressHeight;
                    }
                    finally { window.ResumeLayout(true); }
                });
                return;
            }

            int minimumHeight = Math.Min(MinimumAnchorPanelHeight, gameBounds.Height);
            if (snapBottom && requestedHeight.HasValue)
                requestedHeight = SnapAnchorBottomHeight(window, requestedHeight.Value, minimumHeight,
                    Math.Max(1, bottom - gameBounds.Top));
            int height = GetAnchorPanelHeight(requestedHeight, gameBounds, bottom);
            int? preferredHeight = requestedHeight.HasValue ? (int?)Math.Max(minimumHeight, height) : null;
            if (isGallery) preferredAnchorGalleryHeight = preferredHeight;
            else preferredAnchorDetailsHeight = preferredHeight;
            if (window.Height == height) return;
            scrollPane.ResizeViewport(() => window.Height = height);
            if (GetOpenManagedPopup() != null) PositionAffiliationPopup();
        }

        private int SnapAnchorBottomHeight(Form window, int requestedHeight, int minimumHeight, int maximumHeight,
            bool includeSidePanels = true)
        {
            int height = requestedHeight;
            int closest = LogicalToDeviceUnits(10) + 1;
            void Consider(Form neighbor)
            {
                if (neighbor == null || neighbor == window || !neighbor.Visible) return;
                int candidateHeight = neighbor.Bottom - window.Top;
                if (candidateHeight < minimumHeight || candidateHeight > maximumHeight) return;
                int distance = Math.Abs(candidateHeight - requestedHeight);
                if (distance >= closest) return;
                closest = distance;
                height = candidateHeight;
            }

            if (includeSidePanels)
            {
                Consider(anchorLeftWindow);
                Consider(anchorRightWindow);
            }
            if (HasStandaloneProgressBottomEdge) Consider(anchorProgressDockWindow);
            return height;
        }

        private int GetAnchorPanelHeight(int? preferredHeight, Rectangle gameBounds, int workAreaBottom)
        {
            if (!preferredHeight.HasValue)
            {
                int available = workAreaBottom - gameBounds.Top - LogicalToDeviceUnits(AnchorWorkAreaBottomMargin);
                int automaticHeight = Math.Min(available, LogicalToDeviceUnits(AutomaticAnchorPanelHeight));
                return Math.Max(gameBounds.Height, automaticHeight);
            }
            int minimumHeight = Math.Min(MinimumAnchorPanelHeight, gameBounds.Height);
            int availableHeight = Math.Max(1, workAreaBottom - gameBounds.Top);
            return Math.Min(availableHeight, Math.Max(minimumHeight, preferredHeight.Value));
        }

        private bool AnchorProgressFits(Rectangle gameBounds)
        {
            Rectangle workArea = Screen.FromRectangle(gameBounds).WorkingArea;
            return gameBounds.Top >= workArea.Top && AvailableCombinedAnchorHeight(gameBounds, workArea) >= MinimumCombinedAnchorHeight;
        }

        private int AvailableCombinedAnchorHeight(Rectangle gameBounds, Rectangle workArea) =>
            workArea.Bottom - gameBounds.Top - LogicalToDeviceUnits(AnchorWorkAreaBottomMargin);

        private int CombinedAnchorHeight(Rectangle gameBounds, bool alongsideGallery = false)
        {
            int available = AvailableCombinedAnchorHeight(gameBounds, Screen.FromRectangle(gameBounds).WorkingArea);
            int defaultHeight = BaseCombinedAnchorHeight(gameBounds, alongsideGallery) + MaximumAutomaticProgressExtension;
            return Math.Min(available, Math.Max(MinimumCombinedAnchorHeight, preferredCombinedAnchorHeight ?? defaultHeight));
        }

        private int BaseCombinedAnchorHeight(Rectangle gameBounds, bool alongsideGallery) => Math.Max(
            (alongsideGallery ? preferredAnchorGalleryHeight : preferredAnchorDetailsHeight) ?? gameBounds.Height,
            DefaultProfileHeightAboveProgress + AnchorProgressSplitterHeight + GameProgressForm.MinimumProgressHeight);

        private int DockedProgressHeight(Rectangle gameBounds, int combinedHeight)
        {
            int contentHeight = combinedHeight - AnchorProgressSplitterHeight;
            int automaticHeight = combinedHeight > gameBounds.Height
                ? Math.Max(GameProgressForm.MinimumProgressHeight, contentHeight / 2)
                : GameProgressForm.MinimumProgressHeight;
            return Math.Min(preferredDockedProgressHeight ?? automaticHeight, contentHeight - MinimumAnchorPanelHeight);
        }

        private static void PaintResizedAnchorProgress(Form pane)
        {
            RedrawWindow(pane.Handle, IntPtr.Zero, IntPtr.Zero, RDW_NOERASE | RDW_ALLCHILDREN | RDW_UPDATENOW);
        }

        private Control CreateAnchorProgressSplitter(Form pane)
        {
            var scrollPane = pane == anchorLeftWindow ? FlowLayoutPanelCharacterGallery : FlowLayoutPanelDetails;
            var divider = new Panel
            {
                Dock = DockStyle.Bottom, Height = AnchorProgressSplitterHeight, BackColor = AppMenuStrip.BackColor,
                Cursor = Cursors.SizeNS, TabStop = false
            };
            Panel guide = null;
            int grabOffset = 0;
            int TargetTop(Point location) => Math.Max(MinimumAnchorPanelHeight,
                Math.Min(pane.PointToClient(divider.PointToScreen(location)).Y - grabOffset,
                    pane.ClientSize.Height - AnchorProgressSplitterHeight - GameProgressForm.MinimumProgressHeight));
            void ClearGuide()
            {
                guide?.Dispose();
                guide = null;
            }
            divider.MouseDown += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left) return;
                grabOffset = args.Y;
                scrollPane.SuppressFocusScroll = true;
                divider.Capture = true;
                if (!divider.Capture) scrollPane.SuppressFocusScroll = false;
            };
            divider.MouseMove += (sender, args) =>
            {
                if (!divider.Capture || args.Button != MouseButtons.Left) return;
                if (guide == null)
                {
                    // A normal child window keeps the drag guide compatible with composited painting.
                    guide = new Panel { Height = 2, BackColor = MainPanelDividerColor, TabStop = false };
                    guide.SetBounds(0, TargetTop(args.Location), pane.ClientSize.Width, guide.Height);
                    pane.Controls.Add(guide);
                    guide.BringToFront();
                }
                else guide.Top = TargetTop(args.Location);
                guide.Update();
            };
            divider.MouseUp += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left || !divider.Capture) return;
                int height = pane.ClientSize.Height - TargetTop(args.Location) - divider.Height;
                try
                {
                    ClearGuide();
                    if (height == anchorProgressHost.Height) return;
                    preferredDockedProgressHeight = height;
                    anchorProgressHost.Height = height;
                    PaintResizedAnchorProgress(pane);
                }
                finally { divider.Capture = false; }
            };
            divider.MouseCaptureChanged += (sender, args) =>
            {
                if (divider.Capture) return;
                ClearGuide();
                scrollPane.SuppressFocusScroll = false;
            };
            divider.Disposed += (sender, args) =>
            {
                ClearGuide();
                scrollPane.SuppressFocusScroll = false;
            };
            return divider;
        }

        private Form SplitProgressPane => anchorProgressHost?.FindForm();

        private bool TryDockAnchorGameProgress(GameProgressForm progress, bool alongsideGallery = false)
        {
            if (!isAnchorModeActive || anchorRightWindow == null) return false;
            if (anchorProgressHost != null || anchorProgressDockWindow != null) return true;
            if (!TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var game) || !AnchorProgressFits(game.Bounds))
                return false;

            var pane = alongsideGallery ? anchorLeftWindow : anchorRightWindow;
            if (progress.TopLevel)
                floatingProgressBounds = progress.WindowState == FormWindowState.Normal ? progress.Bounds : progress.RestoreBounds;
            int height = CombinedAnchorHeight(game.Bounds, alongsideGallery);
            double opacity = pane.Opacity;
            using (var frame = opacity > 0 ? GalleryTransitionFrame.ShowOver(pane) : null)
            {
                if (frame != null) pane.Opacity = 0;
                pane.SuspendLayout();
                try
                {
                    anchorProgressHost = new Panel { Dock = DockStyle.Bottom, BackColor = progress.BackColor };
                    progressDock = alongsideGallery ? ProgressDock.SplitLeft : ProgressDock.SplitRight;
                    anchorProgressSplitter = CreateAnchorProgressSplitter(pane);
                    anchorProgressHost.Height = DockedProgressHeight(game.Bounds, height);
                    pane.Height = height;
                    pane.Controls.Add(anchorProgressSplitter);
                    pane.Controls.Add(anchorProgressHost);
                    progress.SetAnchorEmbedded(true);
                    anchorProgressHost.Controls.Add(progress);
                    progress.Show();
                }
                finally
                {
                    try
                    {
                        pane.ResumeLayout(true);
                        FinishAnchorProfileLayout();
                        PaintAnchorTransition(pane);
                    }
                    finally { pane.Opacity = opacity; }
                }
            }
            return true;
        }

        private void DetachAnchorGameProgress(bool showFloating)
        {
            if (anchorProgressHost == null) return;
            var pane = SplitProgressPane;
            var progress = gameProgressForm;
            if (progress != null) anchorProgressHost.Controls.Remove(progress);
            pane.SuspendLayout();
            try
            {
                anchorProgressSplitter.Dispose();
                anchorProgressHost.Dispose();
                anchorProgressSplitter = null;
                anchorProgressHost = null;
                progressDock = ProgressDock.Floating;
                preferredCombinedAnchorHeight = null;
            }
            finally { pane.ResumeLayout(true); }
            if (!showFloating || progress == null || progress.IsDisposed) return;

            ShowFloatingAnchorProgress(Screen.FromControl(pane).WorkingArea);
        }

        private void CloseAnchorGameProgress()
        {
            ReleaseProgressDock(showFloating: false);
            if (anchorProgressHost == null) return;
            var pane = SplitProgressPane;
            DetachAnchorGameProgress(showFloating: false);
            if (!isStoppingAnchorMode && pane.Visible)
                ResizeAnchorPanelHeight(pane, pane == anchorLeftWindow ? preferredAnchorGalleryHeight : preferredAnchorDetailsHeight);
        }

        private Form CreateAnchorSideWindow(bool resizeFromRight = false,
            bool resizeFromLeft = false, bool deferWidthResize = false)
        {
            bool canResizeWidth = resizeFromRight || resizeFromLeft;
            return new AnchorSideWindow(ActivateAnchoredGameWindow, AllowAnchoredInputActivation,
                (window, height, synchronize) => ResizeAnchorPanelHeight(window, height, snapBottom: true, synchronize: synchronize),
                canResizeWidth ? (Action<Form, int?>)ResizeAnchorPanelWidth : null,
                canResizeWidth ? (Func<Form, int, int>)ConstrainAnchorPanelWidth : null,
                TrackAnchorPanelResize, resizeFromLeft, deferWidthResize)
            {
                Font = Font,
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                TopMost = false,
                MinimizeBox = false,
                MaximizeBox = false
            };
        }

        private void TrackAnchorPanelResize(Form window, bool resizing)
        {
            if (!resizing)
            {
                if (resizeBarFrame != null)
                    FlowLayoutPanelDetails.Region = null;
                if (pendingDetailRows)
                {
                    pendingDetailRows = false;
                    lastDetailsContentWidth = -1;
                    FlowLayoutPanelDetails.ResizeViewport(ReflowDetailsContent);
                }
                progressBarFrame?.Dispose();
                progressBarFrame = null;
                resizeBarFrame?.Dispose();
                resizeBarFrame = null;
                (anchorLeftWindow as AnchorSideWindow)?.SetLiveHeightResize(false);
                (anchorRightWindow as AnchorSideWindow)?.SetLiveHeightResize(false);
            }
            if (window == anchorProgressDockWindow || window == SplitProgressPane ||
                (!resizing && gameProgressForm?.TopLevel == false))
                gameProgressForm?.SetInteractiveResize(resizing);
        }

        private int ConstrainAnchorPanelWidth(Form window, int requestedWidth)
        {
            if (window == anchorLeftWindow)
                return Math.Min(Math.Max(MinimumAnchorGalleryWidth, Math.Min(MaximumAnchorGalleryWidth, requestedWidth)),
                    GalleryWidthAvailableWithProgress(availableAnchorGalleryWidth));
            if (window == anchorRightWindow)
                return Math.Min(Math.Max(MinimumDetailsPanelWidth, Math.Min(AnchorDetailsWidth, requestedWidth)),
                    DetailsWidthAvailableWithProgress(availableAnchorDetailsWidth));
            Rectangle work = Screen.FromControl(window).WorkingArea;
            int available = progressDock == ProgressDock.BesideGallery ? window.Right - work.Left : work.Right - window.Left;
            return Math.Min(Math.Max(GameProgressForm.MinimumProgressWidth, requestedWidth), available);
        }

        private void ResizeAnchorPanelWidth(Form window, int? requestedWidth)
        {
            if (window == anchorLeftWindow)
                SetManualGalleryWidth(requestedWidth, anchored: true);
            else if (window == anchorRightWindow)
                ResizeAnchorDetails(requestedWidth ?? AnchorDetailsWidth);
            else
                ResizeAnchorProgressWidth(window, requestedWidth);
        }

        private bool AllowAnchoredInputActivation(IntPtr hit)
        {
            var target = Control.FromChildHandle(hit);
            if (target?.FindForm() is GameProgressForm progress && !progress.TopLevel)
            {
                anchorActivationDeadline = DateTime.MinValue;
                if (!progress.NeedsAnchorInputFocus(target)) return false;
                anchorMenuRequestsActivation = true;
                BeginInvoke(new Action(() => anchorMenuRequestsActivation = false));

                // Bring the game forward while leaving keyboard input with the editor control.
                SetWindowPos(anchoredGameWindow, IntPtr.Zero, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
                return true;
            }
            if (target == TextBoxSearch.Parent) target = TextBoxSearch;
            if (target != TextBoxSearch && !IsAnyFilterButtonAt(hit)) return false;
            if (!(target?.FindForm() is AnchorSideWindow menuOwner)) return false;
            anchorActivationDeadline = DateTime.MinValue;
            anchorMenuRequestsActivation = true;
            FocusAnchoredPointerTarget(menuOwner, target);
            BeginInvoke(new Action(() => anchorMenuRequestsActivation = false));
            return true;
        }

        private void FocusAnchoredPointerTarget(AnchorSideWindow owner, Control target)
        {
            // Mouse-opened gallery menus are positioned by their button, but keyboard focus
            // belongs to the gallery. This also covers clicks that close an open popup.
            owner.ActiveControl = owner == anchorLeftWindow && target != TextBoxSearch
                ? FlowLayoutPanelCharacterGallery
                : target;
        }

        private void ActivateAnchoredGameWindow()
        {
            if (isAnchorModeActive && anchoredGameWindow != IntPtr.Zero)
                SetForegroundWindow(anchoredGameWindow);
        }

        private void RaiseAnchorGroupBehindMenu()
        {
            if (!isAnchorModeActive || anchorGameWasMinimized || anchorAppWasMinimized ||
                anchorLeftWindow?.IsHandleCreated != true || anchoredGameWindow == IntPtr.Zero ||
                IsIconic(anchoredGameWindow)) return;

            IntPtr gallery = anchorLeftWindow.Handle;
            IntPtr details = anchorRightWindow?.Visible == true ? anchorRightWindow.Handle : IntPtr.Zero;
            IntPtr progress = anchorProgressDockWindow?.Visible == true ? anchorProgressDockWindow.Handle : IntPtr.Zero;
            if (AnchorGroupIsBehindMenu(gallery, anchoredGameWindow, details, progress)) return;

            const uint flags = SwpNoMove | SwpNoSize | SwpNoActivate;
            // The menu keeps focus in the left window. Raise the game and its other
            // companions immediately behind it, without restarting popup activation.
            if (!SetWindowPos(anchoredGameWindow, gallery, 0, 0, 0, 0, flags)) return;
            if (details != IntPtr.Zero)
                SetWindowPos(details, anchoredGameWindow, 0, 0, 0, 0, flags);
            if (progress != IntPtr.Zero)
                SetWindowPos(progress, anchoredGameWindow, 0, 0, 0, 0, flags);
        }

        private static bool AnchorGroupIsBehindMenu(IntPtr gallery, IntPtr game, IntPtr details, IntPtr progress)
        {
            // Reordering a window can call into the game's UI thread before the menu opens.
            // Skip that call when every companion already sits above the next visible app.
            const uint nextWindow = 2;
            for (IntPtr window = GetWindow(gallery, nextWindow); window != IntPtr.Zero; window = GetWindow(window, nextWindow))
            {
                if (!IsWindowVisible(window) || IsIconic(window)) continue;
                if (window == game) game = IntPtr.Zero;
                else if (window == details) details = IntPtr.Zero;
                else if (window == progress) progress = IntPtr.Zero;
                else return false;
                if (game == IntPtr.Zero && details == IntPtr.Zero && progress == IntPtr.Zero) return true;
            }
            return false;
        }

        private void AnchorTaskbarWindow_Activated(object sender, EventArgs e)
        {
            if (!isAnchorModeActive || isStoppingAnchorMode || isAboutDialogOpen ||
                anchorMenuRequestsActivation || AppMenuStrip.ContainsFocus || GetOpenManagedPopup() != null ||
                anchoredGameWindow == IntPtr.Zero) return;

            GetWindowThreadProcessId(anchoredGameWindow, out uint processId);
            if (processId == 0 || processId != anchoredWindowProcessId) return;

            const int restoreWindow = 9;
            anchorActivationDeadline = DateTime.UtcNow.AddSeconds(1.5);
            if (IsIconic(anchoredGameWindow))
                ShowWindowAsync(anchoredGameWindow, restoreWindow);

            // Let Windows finish activating the taskbar window first.
            BeginInvoke(new Action(() =>
            {
                if (isAnchorModeActive && anchorActivationDeadline != DateTime.MinValue)
                    AnchorFollowTimer_Tick(sender, EventArgs.Empty);
            }));
        }

        private void AnchorTaskbarWindow_Resize(object sender, EventArgs e)
        {
            if (!isAnchorModeActive || isStoppingAnchorMode || anchorGameWasMinimized) return;
            bool minimized = anchorLeftWindow.WindowState == FormWindowState.Minimized;
            if (minimized == anchorAppWasMinimized) return;
            anchorAppWasMinimized = minimized;
            if (minimized)
            {
                anchorLeftWindow.Opacity = 0;
                HideAnchoredCompanions();
            }
            else if (!IsIconic(anchoredGameWindow))
                BeginInvoke(new Action(() =>
                {
                    if (isAnchorModeActive && !anchorAppWasMinimized)
                        AnchorFollowTimer_Tick(sender, EventArgs.Empty);
                }));
        }

        private void HideAnchoredCompanions()
        {
            CloseFilterPopups();
            HideRichMetadataPopup();
            if (gameProgressForm?.TopLevel == false) gameProgressForm.CloseAnchorPopup();
            if (SplitProgressPane == anchorLeftWindow) gameProgressForm?.Hide();
            anchorRightWindow.Hide();
            anchorProgressDockWindow?.Hide();
        }

        private void AnchorFollowTimer_Tick(object sender, EventArgs e)
        {
            uint threadId = GetWindowThreadProcessId(anchoredGameWindow, out uint windowProcessId);
            if (windowProcessId == 0 || windowProcessId != anchoredWindowProcessId ||
                !TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var selectedGame))
            {
                StopAnchorMode();
                ShowNoticeDialog(T("The anchored window is no longer available. Anchor Mode has ended."), T("Anchor Mode"));
                return;
            }

            IntPtr gameWindow = selectedGame.Handle;
            Rectangle gameBounds = selectedGame.Bounds;
            bool waitingForActivation = ContinueAnchorActivation(gameWindow, selectedGame.IsMinimized);

            if (selectedGame.IsMinimized)
            {
                if (waitingForActivation) return;
                if (!anchorGameWasMinimized && !anchorAppWasMinimized)
                {
                    galleryScrollBeforeMinimize = -FlowLayoutPanelCharacterGallery.AutoScrollPosition.Y;
                    // Windows can restore the taskbar window before the next game tracking tick.
                    anchorLeftWindow.Opacity = 0;
                    anchorGameWasMinimized = true;
                    anchorLeftWindow.WindowState = FormWindowState.Minimized;
                }
                HideAnchoredCompanions();
                return;
            }
            if (anchorAppWasMinimized) return;

            var screen = Screen.FromRectangle(gameBounds);
            Rectangle workArea = screen.WorkingArea;
            bool gameIsMoving = IsMovingOrSizingWindow(threadId);
            if (!anchorGameWasMinimized && anchorLeftWindow.Opacity > 0)
            {
                PreserveWidthsLeavingScreenEdge(gameBounds, workArea);
                PreserveHeightsLeavingScreenBottom(gameBounds, workArea);
            }
            if (!TryFitAnchorPanels(gameBounds, workArea))
            {
                if (gameIsMoving) return;
                if (CoversAnchorScreen(gameBounds, screen.Bounds))
                {
                    EndAnchorMode(closingApplication: false, restoreWithoutActivation: true);
                    return;
                }
                if (!TryFitOrRepositionAnchor(gameWindow, ref gameBounds, workArea, anchorCanRepositionWindow))
                {
                    StopAnchorMode();
                    ShowNoticeDialog(T("There is no longer enough space beside the game window. Anchor Mode has ended."), T("Anchor Mode"));
                    return;
                }
            }

            if (anchorGameWasMinimized) anchorLeftWindow.WindowState = FormWindowState.Normal;
            if (!anchorLeftWindow.Visible) anchorLeftWindow.Show();
            anchoredGameWindow = gameWindow;
            RevealAnchorCompanion(anchorRightWindow,
                () => PlaceAnchorWindows(gameBounds, deferGalleryReflow: gameIsMoving && !anchorGameWasMinimized),
                () =>
                {
                    FinishAnchorProfileLayout();
                    if (SplitProgressPane == anchorRightWindow) gameProgressForm?.PrepareAnchorRepaint();
                });
            if (anchorGameWasMinimized || anchorLeftWindow.Opacity == 0)
            {
                if (anchorGameWasMinimized)
                    FlowLayoutPanelCharacterGallery.AutoScrollPosition = new Point(0, galleryScrollBeforeMinimize);
                if (SplitProgressPane == anchorLeftWindow)
                {
                    gameProgressForm?.Show();
                    gameProgressForm?.PrepareAnchorRepaint();
                }
                FinishAnchorProfileLayout();
                PaintAnchorTransition(anchorLeftWindow);
                anchorLeftWindow.Opacity = 1;
                anchorLeftWindow.Refresh();
                anchorGameWasMinimized = false;
            }
            if (GetOpenManagedPopup() != null) PositionAffiliationPopup();
        }

        private void PreserveWidthsLeavingScreenEdge(Rectangle gameBounds, Rectangle workArea)
        {
            var previous = lastPlacedAnchorGameBounds;
            if (previous.IsEmpty || gameBounds.Left == previous.Left || gameBounds.Width != previous.Width ||
                Screen.FromRectangle(previous).WorkingArea != workArea) return;

            var leftDock = progressDock == ProgressDock.BesideGallery ? anchorProgressDockWindow : null;
            var rightDock = progressDock == ProgressDock.BesideProfile ? anchorProgressDockWindow : null;
            bool touchesLeft = (leftDock ?? anchorLeftWindow).Left <= workArea.Left;
            bool touchesRight = (rightDock ?? anchorRightWindow).Right >= workArea.Right;
            if (touchesLeft == touchesRight) return;

            if (touchesLeft && gameBounds.Left > previous.Left)
            {
                preferredAnchorGalleryWidth = anchorLeftWindow.Width;
                if (leftDock != null) preferredProgressDockWidth = leftDock.Width;
            }
            else if (touchesRight && gameBounds.Left < previous.Left)
            {
                preferredAnchorDetailsWidth = anchorRightWindow.Width;
                if (rightDock != null) preferredProgressDockWidth = rightDock.Width;
            }
        }

        private void PreserveHeightsLeavingScreenBottom(Rectangle gameBounds, Rectangle workArea)
        {
            var previous = lastPlacedAnchorGameBounds;
            if (previous.IsEmpty || gameBounds.Top >= previous.Top || gameBounds.Height != previous.Height ||
                Screen.FromRectangle(previous).WorkingArea != workArea) return;

            int bottomWithMargin = workArea.Bottom - LogicalToDeviceUnits(AnchorWorkAreaBottomMargin);
            var split = SplitProgressPane;
            void PreserveSideHeight(Form pane, ref int? preferredHeight)
            {
                if (!pane.Visible) return;
                if (pane == split)
                {
                    if (pane.Bottom >= bottomWithMargin && CombinedAnchorHeight(gameBounds, pane == anchorLeftWindow) > pane.Height)
                        preferredCombinedAnchorHeight = pane.Height;
                    return;
                }

                int limit = preferredHeight.HasValue ? workArea.Bottom : bottomWithMargin;
                if (pane.Bottom >= limit && GetAnchorPanelHeight(preferredHeight, gameBounds, workArea.Bottom) > pane.Height)
                    preferredHeight = pane.Height;
            }

            // Hold the visible height as the game moves away, so newly available space does not stretch a pane back to the edge.
            PreserveSideHeight(anchorLeftWindow, ref preferredAnchorGalleryHeight);
            PreserveSideHeight(anchorRightWindow, ref preferredAnchorDetailsHeight);
            if (HasStandaloneProgressBottomEdge && anchorProgressDockWindow?.Visible == true &&
                anchorProgressDockWindow.Bottom >= bottomWithMargin &&
                ProgressDockBounds(progressDock, gameBounds).Height > anchorProgressDockWindow.Height)
                preferredProgressDockHeight = anchorProgressDockWindow.Height;
        }

        private bool ContinueAnchorActivation(IntPtr gameWindow, bool gameMinimized)
        {
            if (anchorActivationDeadline == DateTime.MinValue) return false;
            IntPtr foreground = GetForegroundWindow();
            if (DateTime.UtcNow >= anchorActivationDeadline || isAboutDialogOpen || AppMenuStrip.ContainsFocus ||
                TextBoxSearch.ContainsFocus ||
                GetOpenManagedPopup() != null ||
                (foreground != gameWindow && foreground != anchorLeftWindow.Handle))
            {
                anchorActivationDeadline = DateTime.MinValue;
                return false;
            }

            if (gameMinimized) return true;
            if (foreground != gameWindow) SetForegroundWindow(gameWindow);
            if (GetForegroundWindow() == gameWindow)
                anchorActivationDeadline = DateTime.MinValue;
            return anchorActivationDeadline != DateTime.MinValue;
        }

        private bool TryFitOrRepositionAnchor(IntPtr window, ref Rectangle bounds, Rectangle workArea, bool canReposition,
            bool preferDetails = false)
        {
            bool fits = TryFitAnchorPanels(bounds, workArea);
            bool expandDetails = preferDetails && workArea.Right - bounds.Right < preferredAnchorDetailsWidth;
            if (fits && !expandDetails) return true;
            if (!canReposition && !preferDetails) return false;

            int minLeft = workArea.Left + MinimumAnchorGalleryWidth;
            int maxLeft = workArea.Right - MinimumDetailsPanelWidth - bounds.Width;
            if (minLeft > maxLeft) return false;

            // At initial anchoring, use spare gallery width on the details side before shrinking the details.
            int preferredGameLeft = expandDetails
                ? Math.Min(bounds.Left, workArea.Right - preferredAnchorDetailsWidth - bounds.Width)
                : bounds.Left;
            int left = Math.Max(minLeft, Math.Min(preferredGameLeft, maxLeft));
            if (left == bounds.Left || !GetWindowRect(window, out NativeWindowRect outer) ||
                !SetWindowPos(window, IntPtr.Zero, outer.Left + (left - bounds.Left), outer.Top, 0, 0,
                    SwpNoSize | SwpNoZOrder | SwpNoActivate) ||
                !TryReadAnchorWindow(window, string.Empty, out var movedWindow))
                return fits;

            bounds = movedWindow.Bounds;
            return TryFitAnchorPanels(bounds, workArea);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AnchorGuiThreadInfo
        {
            public uint Size;
            public uint Flags;
            public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            public NativeWindowRect CaretBounds;
        }

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint threadId, ref AnchorGuiThreadInfo info);

        private static bool IsMovingOrSizingWindow(uint threadId)
        {
            const uint guiInMoveSize = 0x0002;
            var info = new AnchorGuiThreadInfo { Size = (uint)Marshal.SizeOf(typeof(AnchorGuiThreadInfo)) };
            return threadId != 0 && GetGUIThreadInfo(threadId, ref info) && (info.Flags & guiInMoveSize) != 0;
        }

        private bool TryFitAnchorPanels(Rectangle gameBounds, Rectangle workArea)
        {
            int availableLeft = gameBounds.Left - workArea.Left;
            int availableRight = workArea.Right - gameBounds.Right;
            int minimumLeft = MinimumAnchorGalleryWidth;
            if (availableLeft < minimumLeft || availableRight < MinimumDetailsPanelWidth)
                return false;

            availableAnchorGalleryWidth = availableLeft;
            int preferredLeft = Math.Max(minimumLeft, Math.Min(preferredAnchorGalleryWidth, MaximumAnchorGalleryWidth));
            currentAnchorGalleryWidth = Math.Min(preferredLeft, GalleryWidthAvailableWithProgress(availableLeft));
            availableAnchorDetailsWidth = availableRight;
            currentAnchorDetailsWidth = Math.Min(preferredAnchorDetailsWidth, DetailsWidthAvailableWithProgress(availableRight));
            return true;
        }

        private void PlaceAnchorWindows(Rectangle gameBounds, bool deferGalleryReflow = false, bool galleryLayoutRequested = false)
        {
            int bottom = Screen.FromRectangle(gameBounds).WorkingArea.Bottom;
            int galleryHeight = GetAnchorPanelHeight(preferredAnchorGalleryHeight, gameBounds, bottom);
            int detailsHeight = GetAnchorPanelHeight(preferredAnchorDetailsHeight, gameBounds, bottom);
            int? progressHeight = null;
            var splitPane = SplitProgressPane;
            bool splitGallery = splitPane == anchorLeftWindow;
            if (splitPane != null)
            {
                if (AnchorProgressFits(gameBounds))
                {
                    int height = CombinedAnchorHeight(gameBounds, splitGallery);
                    if (splitGallery) galleryHeight = height;
                    else detailsHeight = height;
                    progressHeight = DockedProgressHeight(gameBounds, height);
                }
                else if (deferGalleryReflow)
                {
                    if (splitGallery) galleryHeight = splitPane.Height;
                    else detailsHeight = splitPane.Height;
                }
                else
                    DetachAnchorGameProgress(showFloating: true);
            }
            // The caller shows the panels after their initial layout is ready.
            uint placementFlags = SwpNoActivate;
            IntPtr insertAfter = anchoredGameWindow;
            IntPtr foreground = GetForegroundWindow();
            if (galleryLayoutRequested || isAboutDialogOpen || richMetadataPopup?.Visible == true ||
                GetOpenManagedPopup() != null || GetOpenTopMenu() != null ||
                foreground == anchorLeftWindow.Handle || foreground == anchorRightWindow.Handle)
            {
                // Keep tracking geometry without reordering a panel that is handling input.
                placementFlags |= SwpNoZOrder;
                insertAfter = IntPtr.Zero;
            }
            // Insert each companion immediately behind the game in the normal Z-order.
            // This keeps them above windows behind the game and below anything in front of it.
            bool galleryWidthChanged = anchorLeftWindow.Width != currentAnchorGalleryWidth;
            if (!galleryWidthChanged || !deferGalleryReflow)
            {
                bool galleryVisible = anchorLeftWindow.IsHandleCreated && IsWindowVisible(anchorLeftWindow.Handle);
                bool reflowGallery = (galleryWidthChanged || galleryLayoutRequested) && galleryVisible;
                bool galleryProgressHeightChanged = splitGallery && progressHeight.HasValue && anchorProgressHost.Height != progressHeight.Value;
                var viewport = reflowGallery ? CaptureGalleryViewport() : null;
                void PlaceGallery()
                {
                    UpdateAnchorGalleryColumnAvailability();
                    bool layoutSuspended = galleryWidthChanged || galleryProgressHeightChanged;
                    if (layoutSuspended) anchorLeftWindow.SuspendLayout();
                    try
                    {
                        var bounds = new Rectangle(gameBounds.Left - currentAnchorGalleryWidth,
                            gameBounds.Top, currentAnchorGalleryWidth, galleryHeight);
                        if (galleryProgressHeightChanged) anchorProgressHost.Height = progressHeight.Value;
                        if (galleryWidthChanged)
                        {
                            AppMenuStrip.SuspendLayout();
                            try
                            {
                                // Set the spacer before docking measures the menu at the new width.
                                LayoutAnchorGalleryColumnControls(currentAnchorGalleryWidth);
                                if (reflowGallery)
                                {
                                    // Prepare both visible surfaces before moving the pane.
                                    int menuHeight = AppMenuStrip.GetPreferredSize(new Size(currentAnchorGalleryWidth, 0)).Height;
                                    AppMenuStrip.SetBounds(0, 0, currentAnchorGalleryWidth, menuHeight);
                                    int dockedHeight = splitGallery && anchorProgressHost != null
                                        ? anchorProgressHost.Height + anchorProgressSplitter.Height : 0;
                                    panel1.SetBounds(0, menuHeight, currentAnchorGalleryWidth, Math.Max(0, bounds.Height - menuHeight - dockedHeight));
                                }
                            }
                            finally
                            {
                                AppMenuStrip.ResumeLayout(reflowGallery);
                            }
                            if (reflowGallery)
                                UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false, viewport: viewport,
                                    redrawDeferred: true);
                        }
                        if (!galleryLayoutRequested || anchorLeftWindow.Bounds != bounds)
                        {
                            SetWindowPos(anchorLeftWindow.Handle, insertAfter, bounds.X, bounds.Y,
                                bounds.Width, bounds.Height, placementFlags);
                        }
                    }
                    finally
                    {
                        if (layoutSuspended) anchorLeftWindow.ResumeLayout(true);
                    }
                    if (reflowGallery && !galleryWidthChanged)
                        UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false, viewport: viewport,
                            redrawDeferred: true);
                }

                if (reflowGallery)
                {
                    // WM_SETREDRAW hides native child windows. Keep them visible during placement so
                    // Windows can retain their pixels until the composited repaint at the new size.
                    PlaceGallery();
                    RedrawWindow(anchorLeftWindow.Handle, IntPtr.Zero, IntPtr.Zero,
                        RDW_INVALIDATE | RDW_NOERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
                }
                else
                    PlaceGallery();
            }
            else
                UpdateAnchorGalleryColumnAvailability();
            var detailsBounds = new Rectangle(gameBounds.Right, gameBounds.Top, currentAnchorDetailsWidth, detailsHeight);
            bool progressHeightChanged = !splitGallery && progressHeight.HasValue && anchorProgressHost.Height != progressHeight.Value;
            if (!galleryLayoutRequested || anchorRightWindow.Bounds != detailsBounds || progressHeightChanged)
            {
                if (!progressHeightChanged)
                    SetWindowPos(anchorRightWindow.Handle, insertAfter, detailsBounds.X, detailsBounds.Y,
                        detailsBounds.Width, detailsBounds.Height, placementFlags);
                else
                {
                    anchorRightWindow.SuspendLayout();
                    try
                    {
                        SetWindowPos(anchorRightWindow.Handle, insertAfter, detailsBounds.X, detailsBounds.Y,
                            detailsBounds.Width, detailsBounds.Height, placementFlags);
                        anchorProgressHost.Height = progressHeight.Value;
                    }
                    finally { anchorRightWindow.ResumeLayout(true); }
                }
            }
            FollowProgressDock(gameBounds, insertAfter, placementFlags, deferGalleryReflow);
            lastPlacedAnchorGameBounds = gameBounds;
        }

        private List<AnchorGameWindowCandidate> FindAliceSoftGameWindows()
        {
            // These process names cover the supported XSystem runtimes and standalone game executable.
            // The detector is process based, so the particular game title can vary.
            string[] supportedProcessNames = { "xsystem35", "xsystem4", "System40", "System39", "Daiteikoku" };
            var processNamesById = new Dictionary<int, string>();
            var mainWindowsByHandle = new Dictionary<IntPtr, string>();
            int processCount = 0;
            foreach (string processName in supportedProcessNames)
            {
                Process[] processes = Process.GetProcessesByName(processName);
                processCount += processes.Length;
                foreach (Process process in processes)
                {
                    try
                    {
                        process.Refresh();
                        processNamesById[process.Id] = processName;
                        if (process.MainWindowHandle != IntPtr.Zero)
                            mainWindowsByHandle[process.MainWindowHandle] = processName;
                    }
                    catch (InvalidOperationException) { }
                    finally { process.Dispose(); }
                }
            }

            var candidatesByHandle = new Dictionary<IntPtr, AnchorGameWindowCandidate>();
            int windowsExamined = 0;
            EnumWindows((handle, state) =>
            {
                windowsExamined++;
                GetWindowThreadProcessId(handle, out uint processId);
                if (!processNamesById.TryGetValue((int)processId, out string processName)) return true;
                AddAnchorCandidate(handle, processName, candidatesByHandle);
                return true;
            }, IntPtr.Zero);

            // Keep a fallback for runtimes that expose their main window through Process
            // but omit it from ordinary top-level window enumeration.
            foreach (var mainWindow in mainWindowsByHandle)
            {
                AddAnchorCandidate(mainWindow.Key, mainWindow.Value, candidatesByHandle);
            }

            List<AnchorGameWindowCandidate> candidates = candidatesByHandle.Values
                .OrderByDescending(candidate => candidate.IsMinimized ? 0 : candidate.Bounds.Width * candidate.Bounds.Height)
                .ToList();
            if (candidates.Count == 0)
                anchorDetectionDiagnostics = string.Format(
                    "{0}: {1}; {2}: {3}; {4}.",
                    "supported game processes", processCount,
                    "top-level windows scanned", windowsExamined,
                    "supported process windows", candidatesByHandle.Count);
            else
                anchorDetectionDiagnostics = string.Empty;

            return candidates;
        }

        private List<AnchorGameWindowCandidate> FindExternalAnchorWindows()
        {
            int ownProcessId;
            using (var ownProcess = Process.GetCurrentProcess()) ownProcessId = ownProcess.Id;

            var candidates = new List<AnchorGameWindowCandidate>();
            EnumWindows((handle, state) =>
            {
                GetWindowThreadProcessId(handle, out uint processId);
                if (processId == 0 || processId == ownProcessId ||
                    !TryReadAnchorWindow(handle, string.Empty, out var candidate, useVisibleBounds: false) ||
                    string.IsNullOrWhiteSpace(candidate.WindowTitle)) return true;

                try
                {
                    using (var process = Process.GetProcessById((int)processId))
                        candidate.ProcessName = process.ProcessName;
                }
                catch (ArgumentException) { return true; }
                catch (InvalidOperationException) { return true; }
                catch (System.ComponentModel.Win32Exception) { }

                candidates.Add(candidate);
                return true;
            }, IntPtr.Zero);
            return candidates.OrderBy(candidate => candidate.IsMinimized)
                .ThenBy(candidate => candidate.WindowTitle, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private void AddAnchorCandidate(IntPtr handle, string processName,
            Dictionary<IntPtr, AnchorGameWindowCandidate> candidatesByHandle)
        {
            if (TryReadAnchorWindow(handle, processName, out var candidate, useVisibleBounds: false) &&
                candidate.Bounds.Width >= 200 && candidate.Bounds.Height >= 150)
                candidatesByHandle[handle] = candidate;
        }

        private static bool TryReadAnchorWindow(IntPtr handle, string processName, out AnchorGameWindowCandidate candidate,
            bool useVisibleBounds = true)
        {
            candidate = null;
            if (handle == IntPtr.Zero || (!IsWindowVisible(handle) && !IsIconic(handle))) return false;

            NativeWindowRect rect;
            bool minimized = IsIconic(handle);
            if (minimized)
            {
                var placement = new NativeWindowPlacement { Length = Marshal.SizeOf(typeof(NativeWindowPlacement)) };
                if (!GetWindowPlacement(handle, ref placement)) return false;
                rect = placement.NormalPosition;
            }
            else if (!GetWindowRect(handle, out rect)) return false;

            Rectangle bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            if (bounds.Width <= 0 || bounds.Height <= 0) return false;
            if (!minimized && useVisibleBounds) bounds = GetVisibleAnchorBounds(handle, bounds);

            var title = new StringBuilder(256);
            GetWindowText(handle, title, title.Capacity);
            candidate = new AnchorGameWindowCandidate
            {
                Handle = handle,
                ProcessName = processName,
                WindowTitle = title.ToString(),
                Bounds = bounds,
                IsMinimized = minimized
            };
            return true;
        }

        private static bool hasThreadDpiAwarenessContext = true;

        private static Rectangle GetVisibleAnchorBounds(IntPtr window, Rectangle logicalOuter)
        {
            const int extendedFrameBounds = 9;
            if (!hasThreadDpiAwarenessContext ||
                DwmGetWindowAttribute(window, extendedFrameBounds, out NativeWindowRect frame,
                    Marshal.SizeOf(typeof(NativeWindowRect))) != 0)
                return logicalOuter;

            IntPtr previousContext;
            try
            {
                var perMonitorAware = new IntPtr(-3);
                previousContext = SetThreadDpiAwarenessContext(perMonitorAware);
            }
            catch (EntryPointNotFoundException)
            {
                hasThreadDpiAwarenessContext = false;
                return logicalOuter;
            }
            if (previousContext == IntPtr.Zero) return logicalOuter;

            NativeWindowRect raw;
            try
            {
                if (!GetWindowRect(window, out raw)) return logicalOuter;
            }
            finally
            {
                SetThreadDpiAwarenessContext(previousContext);
            }

            Rectangle physicalOuter = Rectangle.FromLTRB(raw.Left, raw.Top, raw.Right, raw.Bottom);
            Rectangle physicalFrame = Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom);
            if (physicalFrame.Width <= 0 || physicalFrame.Height <= 0 || !physicalOuter.Contains(physicalFrame))
                return logicalOuter;

            // DWM reports physical pixels. Convert the insets using this window's DPI scale.
            double scaleX = logicalOuter.Width / (double)physicalOuter.Width;
            double scaleY = logicalOuter.Height / (double)physicalOuter.Height;
            Rectangle visible = Rectangle.FromLTRB(
                logicalOuter.Left + (int)Math.Round((frame.Left - raw.Left) * scaleX),
                logicalOuter.Top + (int)Math.Round((frame.Top - raw.Top) * scaleY),
                logicalOuter.Right - (int)Math.Round((raw.Right - frame.Right) * scaleX),
                logicalOuter.Bottom - (int)Math.Round((raw.Bottom - frame.Bottom) * scaleY));
            return visible.Width > 0 && visible.Height > 0 ? visible : logicalOuter;
        }

        private AnchorGameWindowCandidate ChooseAnchorWindow(List<AnchorGameWindowCandidate> candidates, bool anyWindow)
        {
            using (var chooser = CreateAnchorWindowChooser(candidates, anyWindow, out var gameList))
            {
                if (ShowWithAnchorOwner(owner => chooser.ShowDialog(owner)) != DialogResult.OK) return null;
                return gameList.SelectedItem as AnchorGameWindowCandidate;
            }
        }

        private Form CreateAnchorWindowChooser(List<AnchorGameWindowCandidate> candidates, bool anyWindow, out ListBox gameList)
        {
            bool highContrast = SystemInformation.HighContrast;
            var chooser = CreateCompactDialog(anyWindow ? T("Choose a window") : T("Choose an AliceSoft game"));
            chooser.BufferFirstPaint = true;
            chooser.BodySize = new Size(540, 328);
            var prompt = new Label
            {
                Text = anyWindow ? T("Choose the window to anchor ACCT to.") : T("More than one supported game is open. Choose which one to anchor to."),
                Location = new Point(16, 14),
                Size = new Size(508, 38)
            };
            var listFrame = new Panel
            {
                Bounds = new Rectangle(16, 54, 508, 222),
                Padding = new Padding(1)
            };
            var list = new SingleClickFilterListBox
            {
                AccessibleName = chooser.Text,
                AllowDoubleClick = true,
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                DrawMode = highContrast ? DrawMode.Normal : DrawMode.OwnerDrawFixed,
                HorizontalScrollbar = highContrast,
                IntegralHeight = false,
                ItemHeight = Math.Max(24, chooser.Font.Height + 8)
            };
            list.FormattingEnabled = true;
            list.Format += (sender, args) =>
            {
                if (args.ListItem is AnchorGameWindowCandidate candidate)
                    args.Value = candidate.GetDisplayText(T("Untitled window"));
            };
            list.Items.AddRange(candidates.ToArray());
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            listFrame.Controls.Add(list);

            var chooseButton = new Button
            {
                Text = anyWindow ? T("Anchor to selected window") : T("Anchor to selected game"),
                DialogResult = DialogResult.OK,
                Size = new Size(200, 28),
                Top = 288,
                Enabled = list.SelectedIndex >= 0
            };
            var cancelButton = new Button
            {
                Text = T("Cancel"),
                DialogResult = DialogResult.Cancel,
                Size = new Size(90, 28),
                Top = chooseButton.Top
            };
            list.MouseDoubleClick += (sender, e) =>
            {
                int index = list.IndexFromPoint(e.Location);
                if (e.Button != MouseButtons.Left || index < 0) return;
                list.SelectedIndex = index;
                chooser.DialogResult = DialogResult.OK;
            };
            chooser.Body.Controls.AddRange(new Control[] { prompt, listFrame, chooseButton, cancelButton });
            chooser.AcceptButton = chooseButton;
            chooser.CancelButton = cancelButton;
            chooser.ActiveControl = list;
            if (highContrast)
            {
                listFrame.BackColor = SystemColors.WindowText;
            }
            else
            {
                StyleAnchorWindowList(chooser, list);
                StyleAffiliationActionButton(chooseButton, true);
                StyleAffiliationActionButton(cancelButton, false);
                ApplyReportDialogTheme(chooser, chooseButton, cancelButton);
                listFrame.BackColor = darkTheme ? DarkControlBorder : Color.FromArgb(213, 222, 226);
            }
            foreach (var button in new[] { chooseButton, cancelButton })
                button.Width = Math.Max(button.Width, TextRenderer.MeasureText(button.Text, button.Font).Width + 16);
            chooseButton.Left = listFrame.Right - chooseButton.Width;
            cancelButton.Left = chooseButton.Left - cancelButton.Width - 8;
            gameList = list;
            return chooser;
        }

        private void StyleAnchorWindowList(Form chooser, SingleClickFilterListBox list)
        {
            const int rowPadding = 8;
            const TextFormatFlags rowTextFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            list.BackColor = Color.White;
            list.DrawItem += (sender, e) =>
            {
                if (e.Index < 0) return;
                Color background = (e.State & DrawItemState.Selected) != 0
                    ? (darkTheme ? Color.FromArgb(54, 68, 87) : Color.FromArgb(235, 246, 239))
                    : list.BackColor;
                using (var fill = new SolidBrush(background))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                var textBounds = Rectangle.Inflate(e.Bounds, -rowPadding, 0);
                TextRenderer.DrawText(e.Graphics, list.GetItemText(list.Items[e.Index]), list.Font, textBounds,
                    list.ForeColor, rowTextFlags);
            };

            var tooltip = new ThemeToolTip();
            tooltip.SetDarkPalette(darkTheme);
            chooser.Disposed += (sender, args) => tooltip.Dispose();
            int hoveredRow = -1;
            list.MouseMove += (sender, e) =>
            {
                int index = list.IndexFromPoint(e.Location);
                if (index == hoveredRow) return;
                hoveredRow = index;
                string text = index < 0 ? "" : list.GetItemText(list.Items[index]);
                int availableWidth = list.ClientSize.Width - 2 * rowPadding;
                var textSize = TextRenderer.MeasureText(text, list.Font, new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                tooltip.SetToolTip(list, textSize.Width > availableWidth ? text : "");
            };
            void ClearRowTooltip()
            {
                hoveredRow = -1;
                tooltip.SetToolTip(list, "");
            }
            list.MouseWheel += (sender, e) => ClearRowTooltip();
            list.MouseLeave += (sender, args) => ClearRowTooltip();
            list.InstallScrollBar();
        }

        private void AnchorSideWindow_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (isStoppingAnchorMode || !isAnchorModeActive || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            if (ReferenceEquals(sender, anchorLeftWindow))
                BeginInvoke(new Action(CloseAnchoredApplication));
            else
                BeginInvoke(new Action(StopAnchorMode));
        }

        private void CloseAnchoredApplication()
        {
            if (IsDisposed) return;
            EndAnchorMode(closingApplication: true);
            gameProgressForm?.Close();
            Close();
        }

        private static bool CoversAnchorScreen(Rectangle windowBounds, Rectangle screenBounds) =>
            windowBounds.Contains(Rectangle.Inflate(screenBounds, -2, -2));

        private bool restoringAnchorWithoutActivation;
        protected override bool ShowWithoutActivation => restoringAnchorWithoutActivation || base.ShowWithoutActivation;

        private void StopAnchorMode() => EndAnchorMode(closingApplication: false);

        private void EndAnchorMode(bool closingApplication, bool restoreWithoutActivation = false)
        {
            if (!isAnchorModeActive || isStoppingAnchorMode) return;
            isStoppingAnchorMode = true;
            try
            {
                CloseFilterPopups();
                StopFilterPopupMonitor();
                HideRichMetadataPopup();
                if (anchorFollowTimer != null)
                {
                    anchorFollowTimer.Stop();
                    anchorFollowTimer.Dispose();
                    anchorFollowTimer = null;
                }

                // Hide both hosts before detaching controls so no empty areas are exposed.
                anchorLeftWindow?.Hide();
                anchorRightWindow?.Hide();
                ReleaseProgressDock(showFloating: !closingApplication);
                DetachAnchorGameProgress(showFloating: !closingApplication);
                anchorGalleryResizeGrip?.Dispose();
                anchorGalleryResizeGrip = null;
                if (anchorLeftWindow != null) anchorLeftWindow.Controls.Remove(panel1);
                if (anchorRightWindow != null) anchorRightWindow.Controls.Remove(Panel2);
                if (anchorLeftWindow != null) anchorLeftWindow.Controls.Remove(AppMenuStrip);

                AppMenuStrip.Dock = savedMenuDock;
                AppMenuStrip.LayoutStyle = savedMenuLayout;
                panel1.Dock = savedGalleryDock;
                Panel2.Dock = savedDetailsDock;
                Controls.Add(Panel2);
                Controls.Add(panel1);
                Controls.Add(AppMenuStrip);
                MainMenuStrip = AppMenuStrip;
                panel1.Bounds = savedGalleryBounds;
                Panel2.Bounds = savedDetailsBounds;

                if (anchorLeftWindow != null) anchorLeftWindow.Close();
                if (anchorRightWindow != null) anchorRightWindow.Close();
                anchorLeftWindow = null;
                anchorRightWindow = null;
                preferredAnchorGalleryWidth = GalleryWidthFromPreference(anchorGalleryWidthAboveMinimum);
                preferredAnchorDetailsWidth = AnchorDetailsWidth;
                preferredAnchorGalleryHeight = null;
                preferredAnchorDetailsHeight = null;
                preferredCombinedAnchorHeight = null;
                anchoredGameWindow = IntPtr.Zero;
                anchorActivationDeadline = DateTime.MinValue;
                isAnchorModeActive = false;
                if (closingApplication) return;
                ConfigureAnchorProgressDragHandle();
                // The gallery and scrollbars need visible controls to measure the normal layout.
                double previousOpacity = Opacity;
                restoringAnchorWithoutActivation = restoreWithoutActivation;
                try
                {
                    Opacity = 0;
                    WindowState = FormWindowState.Normal;
                    Show();
                    if (!restoreWithoutActivation) BringToFront();
                    mainGalleryResizeGrip.Visible = true;
                    mainGalleryResizeGrip.BringToFront();
                    ApplyUiLanguage();
                    UpdateAnchorGalleryColumnAvailability();
                    RefreshGalleryAfterAnchorModeChange();
                    FinishAnchorProfileLayout();
                    UpdateMinimumMainWindowHeight();
                    PaintAnchorTransition(this);
                }
                finally
                {
                    restoringAnchorWithoutActivation = false;
                    Opacity = previousOpacity;
                }
                Refresh();
            }
            finally
            {
                isStoppingAnchorMode = false;
            }
        }
    }
}

