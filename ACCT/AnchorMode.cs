using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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
        private bool anchorAllowsCompactDetails;
        private bool anchorGameWasMinimized;
        private DateTime anchorActivationDeadline;
        private bool anchorMenuRequestsActivation;
        private ToolStripMenuItem closeAnchoredAppMenuItem;

        private void InitializeAnchorMode()
        {
            AppMenuStrip.MouseActivationRequested += (sender, args) =>
            {
                if (!isAnchorModeActive) return;
                anchorActivationDeadline = DateTime.MinValue;
                anchorMenuRequestsActivation = true;
                BeginInvoke(new Action(() => anchorMenuRequestsActivation = false));
            };
            AppMenuStrip.MenuActivate += (sender, args) => anchorActivationDeadline = DateTime.MinValue;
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
        private int currentAnchorDetailsWidth = AnchorDetailsWidth;

        private const int AnchorGalleryWidth = 315;
        private const int AnchorDetailsWidth = 452;
        private const int MinimumAnchorDetailsWidth = 320;
        private const int CompactAnchorDetailsWidth = 280;
        private const int SwpNoSize = 0x0001;
        private const int SwpNoActivate = 0x0010;
        private const int SwpShowWindow = 0x0040;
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

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr handle, StringBuilder text, int maxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowPlacement(IntPtr handle, ref NativeWindowPlacement placement);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr handle, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr handle);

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

            public override string ToString()
            {
                string title = string.IsNullOrWhiteSpace(WindowTitle) ? "Untitled game window" : WindowTitle;
                return string.IsNullOrWhiteSpace(ProcessName) ? title : title + " — " + ProcessName + ".exe";
            }
        }

        private sealed class AnchorSideWindow : Form
        {
            private const int WmMouseActivate = 0x0021;
            private const int MaActivate = 1;
            private const int MaNoActivate = 3;
            private readonly Action activateGameWindow;
            private readonly Func<bool> allowMenuActivation;

            public AnchorSideWindow(Action activateGameWindow, Func<bool> allowMenuActivation)
            {
                this.activateGameWindow = activateGameWindow;
                this.allowMenuActivation = allowMenuActivation;
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == WmMouseActivate)
                {
                    if (allowMenuActivation())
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
                ShowErrorDialog(anyWindow ? T("No other application window was found.") :
                    T("No supported AliceSoft game window was found. Make sure a supported game is open in windowed mode and try again.") +
                    Environment.NewLine + Environment.NewLine + anchorDetectionDiagnostics,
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
                ShowErrorDialog(T("The selected window is no longer available."), T("Anchor Mode"), MessageBoxIcon.Information);
                return;
            }
            if (selectedGame.IsMinimized)
            {
                ShowErrorDialog(T("Restore the selected window before anchoring."), T("Anchor Mode"), MessageBoxIcon.Information);
                return;
            }
            Rectangle gameBounds = selectedGame.Bounds;

            Rectangle workArea = Screen.FromRectangle(gameBounds).WorkingArea;
            if (!TryFitOrRepositionAnchor(gameWindow, ref gameBounds, workArea, anyWindow))
            {
                int availableLeft = gameBounds.Left - workArea.Left;
                int availableRight = workArea.Right - gameBounds.Right;
                string detail = (anyWindow
                    ? T("Compact Anchor Mode needs at least 315 px on the left and 280 px on the right.")
                    : T("Anchor Mode needs at least 315 px on the left and 320 px on the right. The details panel can shrink to fit.")) +
                    Environment.NewLine + Environment.NewLine +
                    T("Available space") + ":  " + availableLeft + " px  |  " + availableRight + " px";
                ShowErrorDialog(detail, T("Not enough room beside the game"), MessageBoxIcon.Information);
                return;
            }

            anchorAllowsCompactDetails = anyWindow;
            anchoredWindowProcessId = windowProcessId;
            StartAnchorMode(gameWindow, gameBounds);
        }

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
            anchorActivationDeadline = DateTime.MinValue;

            anchorLeftWindow = CreateAnchorSideWindow();
            anchorLeftWindow.ShowInTaskbar = true;
            anchorLeftWindow.Text = "ACCT";
            anchorLeftWindow.Icon = Icon;
            anchorLeftWindow.Activated += AnchorTaskbarWindow_Activated;
            anchorRightWindow = CreateAnchorSideWindow();
            anchorLeftWindow.FormClosing += AnchorSideWindow_FormClosing;
            anchorRightWindow.FormClosing += AnchorSideWindow_FormClosing;

            Controls.Remove(AppMenuStrip);
            Controls.Remove(panel1);
            Controls.Remove(Panel2);
            anchorLeftWindow.Controls.Add(panel1);
            anchorLeftWindow.Controls.Add(AppMenuStrip);
            anchorLeftWindow.MainMenuStrip = AppMenuStrip;
            anchorRightWindow.Controls.Add(Panel2);

            AppMenuStrip.Dock = DockStyle.Top;
            AppMenuStrip.LayoutStyle = ToolStripLayoutStyle.Flow;
            ((FlowLayoutSettings)AppMenuStrip.LayoutSettings).WrapContents = true;
            panel1.Dock = DockStyle.Fill;
            Panel2.Dock = DockStyle.Fill;

            isAnchorModeActive = true;
            ApplyUiLanguage();
            PlaceAnchorWindows(gameBounds);
            anchorLeftWindow.Show();
            anchorRightWindow.Show();
            // Transfer foreground while the main ACCT window still owns the
            // user interaction that started Anchor Mode.
            ActivateAnchoredGameWindow();
            PlaceAnchorWindows(gameBounds);
            Hide();

            anchorFollowTimer = new System.Windows.Forms.Timer { Interval = 350 };
            anchorFollowTimer.Tick += AnchorFollowTimer_Tick;
            anchorFollowTimer.Start();
        }

        private Form CreateAnchorSideWindow()
        {
            return new AnchorSideWindow(ActivateAnchoredGameWindow, AllowAnchoredMenuActivation)
            {
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                TopMost = false,
                MinimizeBox = false,
                MaximizeBox = false
            };
        }

        private bool AllowAnchoredMenuActivation()
        {
            if (!IsAnyFilterButtonAt(WindowFromPoint(Cursor.Position))) return false;
            anchorActivationDeadline = DateTime.MinValue;
            anchorMenuRequestsActivation = true;
            BeginInvoke(new Action(() => anchorMenuRequestsActivation = false));
            return true;
        }

        private void ActivateAnchoredGameWindow()
        {
            if (isAnchorModeActive && anchoredGameWindow != IntPtr.Zero)
                SetForegroundWindow(anchoredGameWindow);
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

        private void AnchorFollowTimer_Tick(object sender, EventArgs e)
        {
            uint threadId = GetWindowThreadProcessId(anchoredGameWindow, out uint windowProcessId);
            if (windowProcessId == 0 || windowProcessId != anchoredWindowProcessId ||
                !TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var selectedGame))
            {
                StopAnchorMode();
                ShowErrorDialog(T("The anchored window is no longer available. Anchor Mode has ended."),
                    T("Anchor Mode"), MessageBoxIcon.Information);
                return;
            }

            IntPtr gameWindow = selectedGame.Handle;
            Rectangle gameBounds = selectedGame.Bounds;
            bool waitingForActivation = ContinueAnchorActivation(gameWindow, selectedGame.IsMinimized);

            if (selectedGame.IsMinimized)
            {
                if (waitingForActivation) return;
                CloseFilterPopups();
                HideRichMetadataPopup();
                if (!anchorGameWasMinimized)
                    anchorLeftWindow.WindowState = FormWindowState.Minimized;
                anchorGameWasMinimized = true;
                anchorRightWindow.Hide();
                return;
            }

            Rectangle workArea = Screen.FromRectangle(gameBounds).WorkingArea;
            if (!TryFitAnchorPanels(gameBounds, workArea, anchorAllowsCompactDetails))
            {
                if (anchorAllowsCompactDetails && IsMovingOrSizingWindow(threadId)) return;
                if (!TryFitOrRepositionAnchor(gameWindow, ref gameBounds, workArea, anchorAllowsCompactDetails))
                {
                    StopAnchorMode();
                    ShowErrorDialog(T("There is no longer enough space beside the game window. Anchor Mode has ended."),
                        T("Anchor Mode"), MessageBoxIcon.Information);
                    return;
                }
            }

            if (anchorGameWasMinimized)
            {
                anchorLeftWindow.WindowState = FormWindowState.Normal;
                anchorGameWasMinimized = false;
            }
            if (!anchorLeftWindow.Visible) anchorLeftWindow.Show();
            if (!anchorRightWindow.Visible) anchorRightWindow.Show();
            anchoredGameWindow = gameWindow;
            PlaceAnchorWindows(gameBounds);
            if (GetOpenManagedPopup() != null) PositionAffiliationPopup();
        }

        private bool ContinueAnchorActivation(IntPtr gameWindow, bool gameMinimized)
        {
            if (anchorActivationDeadline == DateTime.MinValue) return false;
            IntPtr foreground = GetForegroundWindow();
            if (DateTime.UtcNow >= anchorActivationDeadline || isAboutDialogOpen || AppMenuStrip.ContainsFocus ||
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

        private bool TryFitOrRepositionAnchor(IntPtr window, ref Rectangle bounds, Rectangle workArea, bool compact)
        {
            if (TryFitAnchorPanels(bounds, workArea, compact)) return true;
            if (!compact) return false;

            int minLeft = workArea.Left + AnchorGalleryWidth;
            int maxLeft = workArea.Right - CompactAnchorDetailsWidth - bounds.Width;
            if (minLeft > maxLeft) return false;

            int left = Math.Max(minLeft, Math.Min(bounds.Left, maxLeft));
            if (left == bounds.Left ||
                !SetWindowPos(window, IntPtr.Zero, left, bounds.Top, 0, 0,
                    SwpNoSize | SwpNoZOrder | SwpNoActivate) ||
                !TryReadAnchorWindow(window, string.Empty, out var movedWindow))
                return false;

            bounds = movedWindow.Bounds;
            return TryFitAnchorPanels(bounds, workArea, compact);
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

        private bool TryFitAnchorPanels(Rectangle gameBounds, Rectangle workArea, bool allowCompactDetails)
        {
            int availableRight = workArea.Right - gameBounds.Right;
            int minimumRight = allowCompactDetails ? CompactAnchorDetailsWidth : MinimumAnchorDetailsWidth;
            if (gameBounds.Left - workArea.Left < AnchorGalleryWidth || availableRight < minimumRight)
                return false;

            currentAnchorGalleryWidth = AnchorGalleryWidth;
            currentAnchorDetailsWidth = Math.Min(AnchorDetailsWidth, availableRight);
            return true;
        }

        private void PlaceAnchorWindows(Rectangle gameBounds)
        {
            int height = Math.Max(160, gameBounds.Height);
            uint placementFlags = SwpNoActivate | SwpShowWindow;
            IntPtr insertAfter = anchoredGameWindow;
            IntPtr foreground = GetForegroundWindow();
            if (isAboutDialogOpen || richMetadataPopup?.Visible == true ||
                GetOpenManagedPopup() != null || GetOpenTopMenu() != null ||
                foreground == anchorLeftWindow.Handle || foreground == anchorRightWindow.Handle)
            {
                // Keep tracking geometry without reordering a panel that is handling input.
                placementFlags |= SwpNoZOrder;
                insertAfter = IntPtr.Zero;
            }
            // Insert each companion immediately behind the game in the normal Z-order.
            // This keeps them above windows behind the game and below anything in front of it.
            SetWindowPos(anchorLeftWindow.Handle, insertAfter, gameBounds.Left - currentAnchorGalleryWidth,
                gameBounds.Top, currentAnchorGalleryWidth, height, placementFlags);
            SetWindowPos(anchorRightWindow.Handle, insertAfter, gameBounds.Right,
                gameBounds.Top, currentAnchorDetailsWidth, height, placementFlags);
        }

        private List<AnchorGameWindowCandidate> FindAliceSoftGameWindows()
        {
            // These process names cover the XSystem runtimes currently being tested.
            // The detector is process based, so the particular game title can vary.
            string[] supportedProcessNames = { "xsystem35", "xsystem4", "System40", "System39" };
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
                    !TryReadAnchorWindow(handle, string.Empty, out var candidate) ||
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
            if (TryReadAnchorWindow(handle, processName, out var candidate) &&
                candidate.Bounds.Width >= 200 && candidate.Bounds.Height >= 150)
                candidatesByHandle[handle] = candidate;
        }

        private static bool TryReadAnchorWindow(IntPtr handle, string processName, out AnchorGameWindowCandidate candidate)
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

            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0) return false;

            var title = new StringBuilder(256);
            GetWindowText(handle, title, title.Capacity);
            candidate = new AnchorGameWindowCandidate
            {
                Handle = handle,
                ProcessName = processName,
                WindowTitle = title.ToString(),
                Bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom),
                IsMinimized = minimized
            };
            return true;
        }

        private AnchorGameWindowCandidate ChooseAnchorWindow(List<AnchorGameWindowCandidate> candidates, bool anyWindow)
        {
            using (var chooser = new Form
            {
                Text = anyWindow ? T("Choose a window") : T("Choose an AliceSoft game"),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(540, 328),
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                ShowIcon = false
            })
            {
                var prompt = new Label
                {
                    Text = anyWindow ? T("Choose the window to anchor ACCT to.") : T("More than one supported game is open. Choose which one to anchor to."),
                    Location = new Point(16, 14),
                    Size = new Size(508, 38)
                };
                var gameList = new ListBox
                {
                    Location = new Point(16, 54),
                    Size = new Size(508, 222),
                    HorizontalScrollbar = true,
                    IntegralHeight = false
                };
                foreach (AnchorGameWindowCandidate candidate in candidates)
                    gameList.Items.Add(candidate);
                gameList.SelectedIndex = 0;

                var chooseButton = new Button
                {
                    Text = anyWindow ? T("Anchor to selected window") : T("Anchor to selected game"),
                    DialogResult = DialogResult.OK,
                    Location = new Point(348, 288),
                    Size = new Size(176, 26)
                };
                var cancelButton = new Button
                {
                    Text = T("Cancel"),
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(260, 288),
                    Size = new Size(80, 26)
                };
                gameList.MouseDoubleClick += (sender, e) =>
                {
                    if (gameList.IndexFromPoint(e.Location) < 0) return;
                    chooser.DialogResult = DialogResult.OK;
                    chooser.Close();
                };
                chooser.Controls.Add(prompt);
                chooser.Controls.Add(gameList);
                chooser.Controls.Add(chooseButton);
                chooser.Controls.Add(cancelButton);
                chooser.AcceptButton = chooseButton;
                chooser.CancelButton = cancelButton;
                if (chooser.ShowDialog(this) != DialogResult.OK) return null;
                return gameList.SelectedItem as AnchorGameWindowCandidate;
            }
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
            StopAnchorMode();
            Close();
        }

        private void StopAnchorMode()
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
                anchoredGameWindow = IntPtr.Zero;
                anchorActivationDeadline = DateTime.MinValue;
                isAnchorModeActive = false;
                Show();
                WindowState = FormWindowState.Normal;
                BringToFront();
                ApplyUiLanguage();
            }
            finally
            {
                isStoppingAnchorMode = false;
            }
        }
    }
}

