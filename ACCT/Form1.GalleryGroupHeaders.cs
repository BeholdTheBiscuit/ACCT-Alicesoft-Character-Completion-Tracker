using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker.Gallery;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private bool affiliationHeadersEnabled = true;
        private bool ShowAffiliationHeaders => !alphabeticalGallerySort && affiliationHeadersEnabled;
        private ProfileFonts GalleryFonts => interfaceFonts == ProfileFonts.Default ? ProfileFonts.GalleryDefault : interfaceFonts;

        private void UpdateGalleryFilterLayout()
        {
            bool showAffiliations = !ShowAffiliationHeaders;
            bool showRoutes = availableRoutes.Count > 0;
            int remainingButtons = 1 + (showAffiliations ? 1 : 0) + (showRoutes ? 1 : 0);
            const int gap = 5;
            int left = PanelStatusFilter.Left;
            int remainingWidth = Math.Max(0, PanelStatusFilter.Width - gap * (remainingButtons - 1));

            if (showAffiliations) PlaceButton(AffiliationFilterButton);
            PlaceButton(MetadataFilterButton);
            if (showRoutes) PlaceButton(routeFilterButton);
            AffiliationFilterButton.Visible = showAffiliations;
            routeFilterButton.Visible = showRoutes;

            void PlaceButton(Button button)
            {
                int width = remainingWidth / remainingButtons;
                button.SetBounds(left, button.Top, width, button.Height);
                left += width + gap;
                remainingWidth -= width;
                remainingButtons--;
            }
        }

        private sealed class GalleryAffiliationHeaderControl : Control
        {
            public string HeaderText { get; set; }
            public ProfileFonts HeaderFonts { get; set; } = ProfileFonts.GalleryDefault;

            public GalleryAffiliationHeaderControl()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.FromArgb(245, 247, 249);
                Cursor = Cursors.Hand;
            }

            private float fontSize;

            public void FitToText(int maximumWidth)
            {
                const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                int minimumVisibleFrame = LogicalToDeviceUnits(12);
                for (fontSize = 8.25f; ; fontSize = Math.Max(6.5f, fontSize - 0.5f))
                {
                    var font = HeaderFonts.Get(fontSize, FontStyle.Bold);
                    int desiredWidth = TextRenderer.MeasureText(HeaderText, font, Size.Empty, flags).Width + 8;
                    if (desiredWidth <= maximumWidth || fontSize <= 6.5f)
                    {
                        Width = maximumWidth - desiredWidth <= minimumVisibleFrame ? maximumWidth : desiredWidth;
                        return;
                    }
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var font = HeaderFonts.Get(Math.Max(6.5f, fontSize), FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, HeaderText, font,
                    new Rectangle(4, 0, Math.Max(1, Width - 8), Height),
                    (BackColor.GetBrightness() < .35f ? ForeColor : Color.FromArgb(75, 84, 94)), TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }

        private bool galleryOutlineRedrawPending;
        private Point lastGalleryOutlineScrollPosition;

        private void QueueGalleryOutlineRedraw(object sender, EventArgs e)
        {
            var gallery = FlowLayoutPanelCharacterGallery;
            if (galleryOutlineRedrawPending || !gallery.IsHandleCreated || gallery.IsDisposed)
                return;

            // Let the current scroll message finish positioning the child tiles first.
            galleryOutlineRedrawPending = true;
            gallery.BeginInvoke((MethodInvoker)(() =>
            {
                galleryOutlineRedrawPending = false;
                if (!gallery.IsDisposed && gallery.AutoScrollPosition != lastGalleryOutlineScrollPosition)
                {
                    lastGalleryOutlineScrollPosition = gallery.AutoScrollPosition;
                    gallery.Invalidate();
                }
            }));
        }

        private sealed class CollapsedGalleryGroupButton : Button
        {
            public int CharacterCount { get; set; }
            public bool Dark { get; set; }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Control);
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var frame = new Rectangle(1, 1, Width - 3, Height - 3);
                Color fillColor = ClientRectangle.Contains(PointToClient(Cursor.Position))
                    ? Color.FromArgb(246, 248, 250) : Color.White;
                Color borderColor = Dark ? Color.FromArgb(75, 88, 104) : Color.FromArgb(207, 216, 210);
                using (var path = GalleryTilePanel.CreateRoundedPath(frame, 8))
                using (var fill = new SolidBrush(Dark ? ThemePalette.Surface(fillColor) : fillColor))
                using (var border = new Pen(borderColor))
                {
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(border, path);
                }
                Rectangle textBounds = Rectangle.Inflate(frame, -5, -3);
                int firstLineHeight = textBounds.Height / 2;
                var titleBounds = new Rectangle(textBounds.X, textBounds.Y, textBounds.Width, firstLineHeight);
                var countBounds = Rectangle.FromLTRB(textBounds.Left, titleBounds.Bottom,
                    textBounds.Right, textBounds.Bottom);
                const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
                TextRenderer.DrawText(e.Graphics, Text, Font, titleBounds, ForeColor,
                    flags | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(e.Graphics, $"({CharacterCount})", Font, countBounds, ForeColor, flags);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, textBounds);
            }
        }

        private void PaintGalleryGroupOutlines(object sender, PaintEventArgs e)
        {
                var tiles = FlowLayoutPanelCharacterGallery.Controls.OfType<GalleryTilePanel>()
                    .Where(tile => tile.GalleryGroupRunId >= 0 && tile.Visible)
                    .GroupBy(tile => tile.GalleryGroupRunId);

                using (var outlineBrush = new SolidBrush(Color.FromArgb(145, 160, 173)))
                {
                    Rectangle content = FlowLayoutPanelCharacterGallery.DisplayRectangle;
                    // DisplayRectangle starts at the padding and can temporarily include the scrollbar gutter.
                    int right = Math.Min(GalleryContentWidth, FlowLayoutPanelCharacterGallery.ClientSize.Width);
                    content = Rectangle.FromLTRB(content.Left, content.Top, Math.Min(content.Right, right), content.Bottom);
                    if (content.Width < 2 || content.Height < 2) return;
                    void DrawEdge(int x1, int y1, int x2, int y2)
                    {
                        Point Clamp(int x, int y) => new Point(
                            Math.Max(content.Left + 1, Math.Min(content.Right - 1, x)),
                            Math.Max(content.Top + 1, Math.Min(content.Bottom - 1, y)));
                        Point start = Clamp(x1, y1);
                        Point end = Clamp(x2, y2);
                        // Fill whole pixels so a shared edge has the same coverage
                        // whether it is painted by one group or by both neighbors.
                        Rectangle strip = x1 == x2
                            ? Rectangle.FromLTRB(start.X - 1, start.Y - 1, start.X + 1, end.Y + 1)
                            : Rectangle.FromLTRB(start.X - 1, start.Y - 1, end.X + 1, start.Y + 1);
                        strip.Intersect(content);
                        e.Graphics.FillRectangle(outlineBrush, strip);
                    }
                    foreach (var group in tiles)
                    {
                        var bounds = group.Select(tile =>
                        {
                            Rectangle overlayBounds = tile.Bounds;
                            overlayBounds.Inflate(2, 2);
                            return overlayBounds;
                        }).ToList();

                        for (int i = 0; i < bounds.Count; i++)
                        {
                            Rectangle current = bounds[i];
                            bool hasTop = bounds.Select((other, index) => new { other, index }).Any(item => item.index != i
                                && item.other.Bottom == current.Top
                                && Math.Min(item.other.Right, current.Right) > Math.Max(item.other.Left, current.Left));
                            bool hasRight = bounds.Select((other, index) => new { other, index }).Any(item => item.index != i
                                && item.other.Left == current.Right
                                && Math.Min(item.other.Bottom, current.Bottom) > Math.Max(item.other.Top, current.Top));
                            bool hasBottom = bounds.Select((other, index) => new { other, index }).Any(item => item.index != i
                                && item.other.Top == current.Bottom
                                && Math.Min(item.other.Right, current.Right) > Math.Max(item.other.Left, current.Left));
                            bool hasLeft = bounds.Select((other, index) => new { other, index }).Any(item => item.index != i
                                && item.other.Right == current.Left
                                && Math.Min(item.other.Bottom, current.Bottom) > Math.Max(item.other.Top, current.Top));

                            if (!hasTop) DrawEdge(current.Left, current.Top, current.Right, current.Top);
                            if (!hasRight) DrawEdge(current.Right, current.Top, current.Right, current.Bottom);
                            if (!hasBottom) DrawEdge(current.Left, current.Bottom, current.Right, current.Bottom);
                            if (!hasLeft) DrawEdge(current.Left, current.Top, current.Left, current.Bottom);
                        }
                    }
                }
        }

        private readonly List<HashSet<string>> collapsedGalleryGroups = new List<HashSet<string>>();
        private string loadedGalleryGroupStatePath;
        private string GalleryGroupStatePath =>
            Path.Combine(Path.GetDirectoryName(sectionStateFilePath), "gallery_group_state.json");

        private void LoadGalleryGroupStates()
        {
            loadedGalleryGroupStatePath = GalleryGroupStatePath;
            collapsedGalleryGroups.Clear();
            if (!File.Exists(loadedGalleryGroupStatePath)) return;

            try
            {
                var saved = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).Deserialize<List<string[]>>(
                    File.ReadAllText(loadedGalleryGroupStatePath));
                if (saved == null) return;
                foreach (var names in saved)
                    if (names != null && names.Length > 0)
                        collapsedGalleryGroups.Add(new HashSet<string>(names, StringComparer.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                ShowErrorDialog(T("Could not load gallery group preferences:") + " " + ex.Message,
                    T("Settings Error"), MessageBoxIcon.Warning);
            }
        }

        private void SaveGalleryGroupStates()
        {
            try
            {
                WriteJsonAtomically(GalleryGroupStatePath,
                    collapsedGalleryGroups.Select(group => group.ToArray()).ToArray());
            }
            catch (Exception ex)
            {
                ShowErrorDialog(T("Could not save gallery group preferences:") + " " + ex.Message,
                    T("Settings Error"), MessageBoxIcon.Warning);
            }
        }

        private void SetGalleryAffiliationHeader(GalleryTilePanel tile, string text, Action collapse)
        {
            const string headerName = GalleryTilePanel.AffiliationHeaderName;
            Control header = tile.Controls[headerName];
            if (string.IsNullOrWhiteSpace(text))
            {
                if (header != null)
                {
                    tile.Controls.Remove(header);
                    header.Dispose();
                    tile.RefreshChildSurfaces();
                }
                return;
            }

            if (!(header is GalleryAffiliationHeaderControl affiliationHeader))
            {
                affiliationHeader = new GalleryAffiliationHeaderControl()
                {
                    Name = headerName,
                    Location = Point.Empty,
                    Height = 17,
                    Width = 1
                };
                affiliationHeader.Click += (sender, e) => (affiliationHeader.Tag as Action)?.Invoke();
                affiliationHeader.MouseEnter += (sender, e) => tile.SetHovered(true);
                affiliationHeader.MouseLeave += (sender, e) => tile.RefreshHoverState();
                tile.Controls.Add(affiliationHeader);
                affiliationHeader.BringToFront();
            }

            affiliationHeader.Tag = collapse;
            affiliationHeader.HeaderText = text;
            affiliationHeader.HeaderFonts = GalleryFonts;
            affiliationHeader.FitToText(tile.Width);
            affiliationHeader.Invalidate();
            tile.RefreshChildSurfaces();
        }

        private List<List<Character>> GetGalleryAffiliationRuns(IEnumerable<Character> characters, HashSet<string> closedNames)
        {
            var groups = new List<List<Character>>();
            string previousGroup = null;
            bool previousClosed = false;
            foreach (var character in characters)
            {
                string group = galleryFilters.GetCharacterAffiliations(character).First();
                bool closed = closedNames.Contains(character.Name);
                if (groups.Count == 0 || previousClosed != closed ||
                    !string.Equals(previousGroup, group, StringComparison.OrdinalIgnoreCase))
                    groups.Add(new List<Character>());
                groups[groups.Count - 1].Add(character);
                previousGroup = group;
                previousClosed = closed;
            }
            return groups;
        }

    }
}
