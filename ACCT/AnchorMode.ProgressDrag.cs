using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private enum ProgressDock { Floating, SplitRight, BesideProfile, BelowGame, SplitLeft, BesideGallery }
        private const int MinimumProgressHeightBelowGame = 270;

        private Form anchorProgressDockWindow;
        private ProgressDock progressDock;
        private bool HasStandaloneProgressBottomEdge => progressDock == ProgressDock.BelowGame ||
            progressDock == ProgressDock.BesideGallery || progressDock == ProgressDock.BesideProfile;
        private int? preferredProgressDockHeight;
        private int? preferredProgressDockWidth;
        private Control progressDragHandle;
        private bool progressDragActive;

        private void ConfigureAnchorProgressDragHandle()
        {
            if (gameProgressForm == null || gameProgressForm.IsDisposed) return;
            if (progressDragHandle == null || progressDragHandle.IsDisposed)
            {
                progressDragHandle = gameProgressForm.CreateAnchorDragHandle();
                InstallProgressDragEvents(progressDragHandle);
            }
            progressDragHandle.Visible = isAnchorModeActive;
        }

        private void InstallProgressDragEvents(Control grip)
        {
            Point start = Point.Empty;
            var guides = new Dictionary<ProgressDock, ProgressDockGuide>();
            void ClearGuides()
            {
                progressDragActive = false;
                foreach (var guide in guides.Values) guide.Dispose();
                guides.Clear();
            }

            grip.MouseDown += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left || !isAnchorModeActive) return;
                start = grip.PointToScreen(args.Location);
                grip.Capture = true;
            };
            grip.MouseMove += (sender, args) =>
            {
                if (!grip.Capture || args.Button != MouseButtons.Left) return;
                Point point = grip.PointToScreen(args.Location);
                if (!progressDragActive)
                {
                    Size threshold = SystemInformation.DragSize;
                    if (Math.Abs(point.X - start.X) < threshold.Width / 2 &&
                        Math.Abs(point.Y - start.Y) < threshold.Height / 2) return;
                    if (!TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var game)) return;
                    progressDragActive = true;
                    var owner = (gameProgressForm.TopLevelControl as Form) ?? anchorRightWindow;
                    foreach (var zone in ProgressDockZones(game.Bounds))
                    {
                        var guide = new ProgressDockGuide(zone.Value);
                        guides.Add(zone.Key, guide);
                        guide.Show(owner);
                    }
                }
                var activeGuide = guides.Values.FirstOrDefault(guide => guide.Bounds.Contains(point));
                foreach (var guide in guides.Values) guide.Highlight(guide == activeGuide);
            };
            grip.MouseUp += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left || !grip.Capture) return;
                Point point = grip.PointToScreen(args.Location);
                bool moved = progressDragActive;
                grip.Capture = false;
                ClearGuides();
                if (!moved || !isAnchorModeActive ||
                    !TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var game)) return;
                // Recheck the available space at release. The game may have moved while the guides were visible.
                var drop = ProgressDockZones(game.Bounds).FirstOrDefault(zone => zone.Value.Contains(point));
                ApplyProgressDrop(drop.Key, drop.Value, point, game.Bounds);
            };
            grip.MouseCaptureChanged += (sender, args) => { if (!grip.Capture) ClearGuides(); };
            grip.Disposed += (sender, args) => ClearGuides();
        }

        private IEnumerable<KeyValuePair<ProgressDock, Rectangle>> ProgressDockZones(Rectangle gameBounds)
        {
            foreach (var dock in new[] { ProgressDock.SplitRight, ProgressDock.BesideProfile,
                ProgressDock.BelowGame, ProgressDock.SplitLeft, ProgressDock.BesideGallery })
            {
                Rectangle bounds = ProgressDockBounds(dock, gameBounds);
                if (!bounds.IsEmpty) yield return new KeyValuePair<ProgressDock, Rectangle>(dock, bounds);
            }
        }

        private Rectangle ProgressDockBounds(ProgressDock dock, Rectangle gameBounds)
        {
            Rectangle work = Screen.FromRectangle(gameBounds).WorkingArea;
            int margin = LogicalToDeviceUnits(AnchorWorkAreaBottomMargin);
            int bottom = work.Bottom - margin;
            const int minHeight = GameProgressForm.MinimumProgressHeight + AnchorVerticalResizeGripHeight;
            int? preferredHeight = dock == progressDock ? preferredProgressDockHeight : null;
            switch (dock)
            {
                case ProgressDock.SplitRight:
                case ProgressDock.SplitLeft:
                    if (!AnchorProgressFits(gameBounds)) return Rectangle.Empty;
                    bool splitGallery = dock == ProgressDock.SplitLeft;
                    int height = CombinedAnchorHeight(gameBounds, splitGallery);
                    int lowerHeight = DockedProgressHeight(gameBounds, height);
                    return new Rectangle(splitGallery ? gameBounds.Left - currentAnchorGalleryWidth : gameBounds.Right,
                        gameBounds.Top + height - lowerHeight, splitGallery ? currentAnchorGalleryWidth : currentAnchorDetailsWidth, lowerHeight);
                case ProgressDock.BesideProfile:
                case ProgressDock.BesideGallery:
                    bool besideGallery = dock == ProgressDock.BesideGallery;
                    int available = besideGallery ? gameBounds.Left - work.Left : work.Right - gameBounds.Right;
                    int minimumAsideWidth = besideGallery ? MinimumAnchorGalleryWidth : MinimumDetailsPanelWidth;
                    if (available < minimumAsideWidth + GameProgressForm.MinimumProgressWidth) return Rectangle.Empty;
                    int asideWidth = Math.Min(besideGallery ? currentAnchorGalleryWidth : currentAnchorDetailsWidth,
                        available - GameProgressForm.MinimumProgressWidth);
                    int width = Math.Min(preferredProgressDockWidth ?? AnchorDetailsWidth, available - asideWidth);
                    int x = besideGallery ? gameBounds.Left - asideWidth - width : gameBounds.Right + asideWidth;
                    int sideHeight = Math.Min(bottom - gameBounds.Top, Math.Max(preferredHeight ?? gameBounds.Height, minHeight));
                    return width >= GameProgressForm.MinimumProgressWidth && sideHeight >= minHeight && gameBounds.Top >= work.Top
                        ? new Rectangle(x, gameBounds.Top, width, sideHeight) : Rectangle.Empty;
                case ProgressDock.BelowGame:
                    const int minVerticalHeight = MinimumProgressHeightBelowGame + AnchorVerticalResizeGripHeight;
                    int left = Math.Max(work.Left, gameBounds.Left);
                    int span = Math.Min(work.Right, gameBounds.Right) - left;
                    int verticalSpace = bottom - gameBounds.Bottom;
                    int verticalHeight = Math.Min(Math.Max(minVerticalHeight, preferredHeight ?? LogicalToDeviceUnits(420)), verticalSpace);
                    return span >= GameProgressForm.MinimumProgressWidth && verticalHeight >= minVerticalHeight
                        ? new Rectangle(left, gameBounds.Bottom, span, verticalHeight)
                        : Rectangle.Empty;
                default:
                    return Rectangle.Empty;
            }
        }

        private void ApplyProgressDrop(ProgressDock dock, Rectangle bounds, Point cursor, Rectangle gameBounds)
        {
            var progress = gameProgressForm;
            if (progress == null || progress.IsDisposed) return;
            if (dock == progressDock && (anchorProgressHost != null || anchorProgressDockWindow != null)) return;

            if (progress.TopLevel)
                floatingProgressBounds = progress.WindowState == FormWindowState.Normal ? progress.Bounds : progress.RestoreBounds;
            progress.Hide();
            ReleaseProgressDock(showFloating: false);
            if (anchorProgressHost != null)
            {
                var pane = SplitProgressPane;
                DetachAnchorGameProgress(showFloating: false);
                ResizeAnchorPanelHeight(pane, pane == anchorLeftWindow ? preferredAnchorGalleryHeight : preferredAnchorDetailsHeight);
            }

            if ((dock == ProgressDock.SplitRight || dock == ProgressDock.SplitLeft) &&
                TryDockAnchorGameProgress(progress, alongsideGallery: dock == ProgressDock.SplitLeft)) return;
            if (dock == ProgressDock.Floating || bounds.IsEmpty)
            {
                floatingProgressBounds.Location = new Point(cursor.X - floatingProgressBounds.Width / 2, cursor.Y - 12);
                ShowFloatingAnchorProgress(Screen.FromRectangle(gameBounds).WorkingArea);
                return;
            }

            progressDock = dock;
            if (dock == ProgressDock.BesideProfile)
            {
                ResizeAnchorDetails(preferredAnchorDetailsWidth);
                bounds = ProgressDockBounds(dock, gameBounds);
            }
            if (dock == ProgressDock.BesideGallery)
            {
                ResizeAnchorGallery(preferredAnchorGalleryWidth);
                bounds = ProgressDockBounds(dock, gameBounds);
            }
            var host = CreateAnchorSideWindow(
                resizeFromRight: dock == ProgressDock.BesideProfile, resizeFromLeft: dock == ProgressDock.BesideGallery);
            host.Bounds = bounds;
            host.BackColor = progress.BackColor;
            anchorProgressDockWindow = host;
            progress.SetAnchorEmbedded(true);
            host.Controls.Add(progress);
            var grip = new Panel
            {
                Dock = DockStyle.Bottom, Height = AnchorVerticalResizeGripHeight,
                Cursor = Cursors.SizeNS, TabStop = false
            };
            uiToolTip.SetToolTip(grip, T("Drag to resize. Double-click to restore automatic height."));
            grip.Disposed += (sender, args) => uiToolTip.SetToolTip(grip, null);
            grip.Paint += (sender, args) =>
            {
                using (var pen = new Pen(MainPanelDividerColor))
                    args.Graphics.DrawLine(pen, 0, grip.Height / 2, grip.ClientSize.Width, grip.Height / 2);
            };
            // The composited host can retain the old divider until the next paint.
            // Finish this six-pixel strip as soon as docking moves it.
            grip.LocationChanged += (sender, args) =>
            {
                if (grip.IsHandleCreated && grip.Visible) grip.Refresh();
            };
            host.Controls.Add(grip);
            if (dock == ProgressDock.BesideProfile)
                AddAnchorSeparator(host, onRight: false, neighbor: anchorRightWindow);
            else if (dock == ProgressDock.BesideGallery)
                AddAnchorSeparator(host, onRight: true, neighbor: anchorLeftWindow);
            else if (dock == ProgressDock.BelowGame)
            {
                AddAnchorSeparator(host, onRight: false, neighbor: anchorLeftWindow);
                AddAnchorSeparator(host, onRight: true, neighbor: anchorRightWindow);
            }
            progress.Show();
            SetWindowPos(host.Handle, anchoredGameWindow, bounds.X, bounds.Y,
                bounds.Width, bounds.Height, SwpNoActivate);
            ShowProgressDock(host, progress);
        }

        private static void ShowProgressDock(Form host, GameProgressForm progress)
        {
            // The dock already uses WS_EX_COMPOSITED. Keep its surface opaque
            // and finish the entire child tree before returning to the message loop.
            host.Show();
            progress?.PrepareAnchorRepaint();
            PaintAnchorTransition(host);
        }

        private void FollowProgressDock(Rectangle gameBounds, IntPtr insertAfter, uint placementFlags, bool gameMoving)
        {
            if (anchorProgressDockWindow == null || progressDragActive) return;
            Rectangle bounds = ProgressDockBounds(progressDock, gameBounds);
            if (bounds.IsEmpty)
            {
                if (!gameMoving) ReleaseProgressDock(showFloating: true);
                return;
            }
            var host = anchorProgressDockWindow;
            if (GetForegroundWindow() == host.Handle) placementFlags |= SwpNoZOrder;
            SetWindowPos(host.Handle, insertAfter, bounds.X, bounds.Y, bounds.Width, bounds.Height, placementFlags);
            if (!host.Visible) ShowProgressDock(host, gameProgressForm);
        }

        private void ResizeAnchorProgressWidth(Form window, int? requestedWidth)
        {
            if (window != anchorProgressDockWindow ||
                (progressDock != ProgressDock.BesideProfile && progressDock != ProgressDock.BesideGallery) ||
                !TryReadAnchorWindow(anchoredGameWindow, string.Empty, out var game)) return;
            ResizeAnchorProgressDock(game.Bounds, requestedWidth, horizontal: true);
        }

        private int DetailsWidthAvailableWithProgress(int available) =>
            progressDock == ProgressDock.BesideProfile && available >= MinimumDetailsPanelWidth + GameProgressForm.MinimumProgressWidth
                ? available - GameProgressForm.MinimumProgressWidth : available;

        private int GalleryWidthAvailableWithProgress(int available) =>
            progressDock == ProgressDock.BesideGallery && available >= MinimumAnchorGalleryWidth + GameProgressForm.MinimumProgressWidth
                ? available - GameProgressForm.MinimumProgressWidth : available;

        private void ResizeAnchorProgressDock(Rectangle gameBounds, int? requestedSize, bool horizontal = false)
        {
            int? previous = horizontal ? preferredProgressDockWidth : preferredProgressDockHeight;
            if (horizontal)
                preferredProgressDockWidth = requestedSize.HasValue ? (int?)Math.Max(GameProgressForm.MinimumProgressWidth, requestedSize.Value) : null;
            else
                preferredProgressDockHeight = requestedSize;
            Rectangle bounds = ProgressDockBounds(progressDock, gameBounds);
            int? appliedSize = bounds.IsEmpty ? previous :
                requestedSize.HasValue ? (int?)(horizontal ? bounds.Width : bounds.Height) : null;
            if (horizontal) preferredProgressDockWidth = appliedSize;
            else preferredProgressDockHeight = appliedSize;
            if (bounds.IsEmpty) return;

            var host = anchorProgressDockWindow;
            if (host.Bounds == bounds) return;
            Rectangle previousBounds = host.Bounds;
            if (horizontal) MoveProgressBarFrame(host, bounds.Right - host.Right);
            SetWindowPos(host.Handle, IntPtr.Zero, bounds.X, bounds.Y,
                bounds.Width, bounds.Height, SwpNoActivate | SwpNoZOrder);
            if (horizontal) MoveProgressBarFrame(host, 0);
            else InvalidatePreviousProgressGrip(host, previousBounds);
        }

        private static void InvalidatePreviousProgressGrip(Form host, Rectangle previousBounds)
        {
            // Repaint the strip where Windows can retain pixels from the previous bottom grip.
            if (host.Top == previousBounds.Top && host.Height > previousBounds.Height)
                host.Invalidate(new Rectangle(0, Math.Max(0, previousBounds.Height - AnchorVerticalResizeGripHeight),
                    host.ClientSize.Width, Math.Min(AnchorVerticalResizeGripHeight, host.Height - previousBounds.Height)),
                    invalidateChildren: true);
        }

        private void ReleaseProgressDock(bool showFloating)
        {
            if (anchorProgressDockWindow == null) return;
            var host = anchorProgressDockWindow;
            bool wasBesideProfile = progressDock == ProgressDock.BesideProfile;
            bool wasBesideGallery = progressDock == ProgressDock.BesideGallery;
            anchorProgressDockWindow = null;
            progressDock = ProgressDock.Floating;
            preferredProgressDockHeight = null;
            preferredProgressDockWidth = null;
            if (gameProgressForm != null) host.Controls.Remove(gameProgressForm);
            host.Dispose();
            if (wasBesideProfile && !isStoppingAnchorMode) ResizeAnchorDetails(preferredAnchorDetailsWidth);
            if (wasBesideGallery && !showFloating && !isStoppingAnchorMode) ResizeAnchorGallery(preferredAnchorGalleryWidth);
            if (showFloating && gameProgressForm != null && !gameProgressForm.IsDisposed)
                ShowFloatingAnchorProgress(Screen.FromControl(anchorRightWindow).WorkingArea);
        }

        private void ShowFloatingAnchorProgress(Rectangle work)
        {
            var progress = gameProgressForm;
            progress.SetAnchorEmbedded(false);
            int width = Math.Min(floatingProgressBounds.Width, work.Width);
            int height = Math.Min(floatingProgressBounds.Height, work.Height);
            progress.Bounds = new Rectangle(
                Math.Max(work.Left, Math.Min(floatingProgressBounds.Left, work.Right - width)),
                Math.Max(work.Top, Math.Min(floatingProgressBounds.Top, work.Bottom - height)), width, height);
            progress.ShowAfterAnchorDetach();
        }

        private sealed class ProgressDockGuide : Form
        {
            protected override bool ShowWithoutActivation => true;
            protected override CreateParams CreateParams
            {
                get
                {
                    var parameters = base.CreateParams;
                    const int transparent = 0x20, noActivate = 0x08000000;
                    parameters.ExStyle |= transparent | noActivate;
                    return parameters;
                }
            }

            public ProgressDockGuide(Rectangle bounds)
            {
                StartPosition = FormStartPosition.Manual;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                BackColor = Color.FromArgb(69, 133, 207);
                Opacity = .23;
                Bounds = bounds;
            }

            public void Highlight(bool active)
            {
                double opacity = active ? .48 : .23;
                if (Opacity != opacity) Opacity = opacity;
            }
        }
    }
}
