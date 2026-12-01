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

        private void InitializeAnchorMode()
        {
            anchorModeMenuItem = new ToolStripMenuItem();
            OptionsMenuItem.DropDownItems.Insert(0, anchorModeMenuItem);
            anchorModeMenuItem.Click += AnchorModeMenuItem_Click;
            UpdateAnchorModeMenuLabel();
        }

        private void UpdateAnchorModeMenuLabel()
        {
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
        private int currentAnchorGalleryWidth = AnchorGalleryWidth;
        private int currentAnchorDetailsWidth = AnchorDetailsWidth;

        private const int AnchorGalleryWidth = 315;
        private const int AnchorDetailsWidth = 452;
        private const int MinimumAnchorDetailsWidth = 320;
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
                return ProcessName + ".exe — " + title;
            }
        }

        private sealed class AnchorSideWindow : Form
        {
            private const int WmMouseActivate = 0x0021;
            private const int MaNoActivate = 3;
            private readonly Action activateGameWindow;

            public AnchorSideWindow(Action activateGameWindow)
            {
                this.activateGameWindow = activateGameWindow;
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == WmMouseActivate)
                {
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

            List<AnchorGameWindowCandidate> candidates = FindAliceSoftGameWindows();
            if (candidates.Count == 0)
            {
                ShowErrorDialog(T("No supported AliceSoft game window was found. Make sure a supported game is open in windowed mode and try again.") +
                    Environment.NewLine + Environment.NewLine + anchorDetectionDiagnostics,
                    T("Anchor Mode"), MessageBoxIcon.Information);
                return;
            }

            AnchorGameWindowCandidate selectedGame = candidates.Count == 1
                ? candidates[0]
                : ChooseAliceSoftGameWindow(candidates);
            if (selectedGame == null) return;

            IntPtr gameWindow = selectedGame.Handle;
            Rectangle gameBounds = selectedGame.Bounds;

            Screen targetScreen = Screen.FromRectangle(gameBounds);
            Rectangle workArea = targetScreen.WorkingArea;
            int availableLeft = gameBounds.Left - workArea.Left;
            int availableRight = workArea.Right - gameBounds.Right;
            if (availableLeft < AnchorGalleryWidth || availableRight < MinimumAnchorDetailsWidth)
            {
                string detail = T("Anchor Mode needs at least 315 px on the left and 320 px on the right. The details panel can shrink to fit.") +
                    Environment.NewLine + Environment.NewLine +
                    T("Available space") + ":  " + availableLeft + " px  |  " + availableRight + " px";
                ShowErrorDialog(detail, T("Not enough room beside the game"), MessageBoxIcon.Information);
                return;
            }

            currentAnchorGalleryWidth = AnchorGalleryWidth;
            currentAnchorDetailsWidth = Math.Min(AnchorDetailsWidth, availableRight);

            StartAnchorMode(gameWindow, gameBounds);
        }

        private void StartAnchorMode(IntPtr gameWindow, Rectangle gameBounds)
        {
            savedGalleryBounds = panel1.Bounds;
            savedDetailsBounds = Panel2.Bounds;
            savedGalleryDock = panel1.Dock;
            savedDetailsDock = Panel2.Dock;
            savedMenuDock = AppMenuStrip.Dock;
            anchoredGameWindow = gameWindow;

            anchorLeftWindow = CreateAnchorSideWindow();
            anchorRightWindow = CreateAnchorSideWindow();
            anchorLeftWindow.FormClosing += AnchorSideWindow_FormClosing;
            anchorRightWindow.FormClosing += AnchorSideWindow_FormClosing;

            Controls.Remove(AppMenuStrip);
            Controls.Remove(panel1);
            Controls.Remove(Panel2);
            anchorLeftWindow.Controls.Add(panel1);
            anchorLeftWindow.Controls.Add(AppMenuStrip);
            anchorRightWindow.Controls.Add(Panel2);

            AppMenuStrip.Dock = DockStyle.Top;
            panel1.Dock = DockStyle.Fill;
            Panel2.Dock = DockStyle.Fill;

            isAnchorModeActive = true;
            ApplyUiLanguage();
            PlaceAnchorWindows(gameBounds);
            anchorLeftWindow.Show();
            anchorRightWindow.Show();
            PlaceAnchorWindows(gameBounds);
            Hide();

            anchorFollowTimer = new System.Windows.Forms.Timer { Interval = 350 };
            anchorFollowTimer.Tick += AnchorFollowTimer_Tick;
            anchorFollowTimer.Start();
        }

        private Form CreateAnchorSideWindow()
        {
            return new AnchorSideWindow(ActivateAnchoredGameWindow)
            {
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                TopMost = false,
                MinimizeBox = false,
                MaximizeBox = false
            };
        }

        private void ActivateAnchoredGameWindow()
        {
            if (isAnchorModeActive && anchoredGameWindow != IntPtr.Zero)
                SetForegroundWindow(anchoredGameWindow);
        }

        private void AnchorFollowTimer_Tick(object sender, EventArgs e)
        {
            List<AnchorGameWindowCandidate> candidates = FindAliceSoftGameWindows();
            AnchorGameWindowCandidate selectedGame = candidates.FirstOrDefault(candidate => candidate.Handle == anchoredGameWindow);
            if (selectedGame == null)
            {
                StopAnchorMode();
                ShowErrorDialog(T("The anchored AliceSoft game window closed. Anchor Mode has ended."),
                    T("Anchor Mode"), MessageBoxIcon.Information);
                return;
            }

            IntPtr gameWindow = selectedGame.Handle;
            Rectangle gameBounds = selectedGame.Bounds;

            if (selectedGame.IsMinimized)
            {
                anchorLeftWindow.Hide();
                anchorRightWindow.Hide();
                return;
            }

            Screen targetScreen = Screen.FromRectangle(gameBounds);
            Rectangle workArea = targetScreen.WorkingArea;
            int availableLeft = gameBounds.Left - workArea.Left;
            int availableRight = workArea.Right - gameBounds.Right;
            if (availableLeft < AnchorGalleryWidth || availableRight < MinimumAnchorDetailsWidth)
            {
                StopAnchorMode();
                ShowErrorDialog(T("There is no longer enough space beside the game window. Anchor Mode has ended."),
                    T("Anchor Mode"), MessageBoxIcon.Information);
                return;
            }

            currentAnchorGalleryWidth = AnchorGalleryWidth;
            currentAnchorDetailsWidth = Math.Min(AnchorDetailsWidth, availableRight);

            if (!anchorLeftWindow.Visible) anchorLeftWindow.Show();
            if (!anchorRightWindow.Visible) anchorRightWindow.Show();
            anchoredGameWindow = gameWindow;
            PlaceAnchorWindows(gameBounds);
        }

        private void PlaceAnchorWindows(Rectangle gameBounds)
        {
            int height = Math.Max(160, gameBounds.Height);
            uint placementFlags = SwpNoActivate | SwpShowWindow;
            IntPtr insertAfter = anchoredGameWindow;
            if (isAboutDialogOpen)
            {
                // A modal dialog owned by the gallery must stay above its owner until dismissed.
                // Keep tracking geometry, but don't push the side windows back behind the game.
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

        private void AddAnchorCandidate(IntPtr handle, string processName,
            Dictionary<IntPtr, AnchorGameWindowCandidate> candidatesByHandle)
        {
            if (handle == IntPtr.Zero || (!IsWindowVisible(handle) && !IsIconic(handle))) return;

            NativeWindowRect rect;
            bool minimized = IsIconic(handle);
            if (minimized)
            {
                var placement = new NativeWindowPlacement { Length = Marshal.SizeOf(typeof(NativeWindowPlacement)) };
                if (!GetWindowPlacement(handle, ref placement)) return;
                rect = placement.NormalPosition;
            }
            else if (!GetWindowRect(handle, out rect)) return;

            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            if (width < 200 || height < 150) return;

            var title = new StringBuilder(256);
            GetWindowText(handle, title, title.Capacity);
            candidatesByHandle[handle] = new AnchorGameWindowCandidate
            {
                Handle = handle,
                ProcessName = processName,
                WindowTitle = title.ToString(),
                Bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom),
                IsMinimized = minimized
            };
        }

        private AnchorGameWindowCandidate ChooseAliceSoftGameWindow(List<AnchorGameWindowCandidate> candidates)
        {
            using (var chooser = new Form
            {
                Text = T("Choose an AliceSoft game"),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(440, 188),
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                ShowIcon = false
            })
            {
                var prompt = new Label
                {
                    Text = T("More than one supported game is open. Choose which one to anchor to."),
                    Location = new Point(16, 14),
                    Size = new Size(408, 38)
                };
                var gameList = new ListBox
                {
                    Location = new Point(16, 54),
                    Size = new Size(408, 82),
                    IntegralHeight = false
                };
                foreach (AnchorGameWindowCandidate candidate in candidates)
                    gameList.Items.Add(candidate);
                gameList.SelectedIndex = 0;

                var chooseButton = new Button
                {
                    Text = T("Anchor to selected game"),
                    DialogResult = DialogResult.OK,
                    Location = new Point(280, 148),
                    Size = new Size(144, 26)
                };
                var cancelButton = new Button
                {
                    Text = T("Cancel"),
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(192, 148),
                    Size = new Size(80, 26)
                };
                gameList.DoubleClick += (sender, e) => { chooser.DialogResult = DialogResult.OK; chooser.Close(); };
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
            if (!isStoppingAnchorMode && isAnchorModeActive)
                StopAnchorMode();
        }

        private void StopAnchorMode()
        {
            if (!isAnchorModeActive || isStoppingAnchorMode) return;
            isStoppingAnchorMode = true;
            try
            {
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

