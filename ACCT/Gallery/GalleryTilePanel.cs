using System.Drawing;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal sealed class GalleryTilePanel : Panel
    {
        internal const string AffiliationHeaderName = "GalleryAffiliationHeader";
        internal int GalleryGroupRunId { get; set; } = -1;
        private bool isHovered;
        private bool isSelected;

        private bool isFavoriteTile;
        private bool isCompletedTile;

        public bool IsCompletedTile
        {
            get { return isCompletedTile; }
            set
            {
                if (isCompletedTile == value) return;
                isCompletedTile = value;
                RefreshChildSurfaces();
                Invalidate();
            }
        }

        public bool IsFavoriteTile
        {
            get { return isFavoriteTile; }
            set
            {
                if (isFavoriteTile == value) return;
                isFavoriteTile = value;
                RefreshChildSurfaces();
                Invalidate();
            }
        }

        public GalleryTilePanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BorderStyle = BorderStyle.None;
            BackColor = SystemColors.Control;
        }

        public bool IsSelected
        {
            get { return isSelected; }
            set
            {
                if (isSelected == value) return;
                isSelected = value;
                RefreshChildSurfaces();
                Invalidate();
            }
        }

        public void SetHovered(bool value)
        {
            if (isHovered == value) return;
            isHovered = value;
            RefreshChildSurfaces();
            Invalidate();
        }

        public void RefreshChildSurfaces()
        {
            foreach (Control child in Controls)
            {
                if (child is RoundedThumbnailPictureBox || child.Name == AffiliationHeaderName)
                    child.Invalidate();
                else if (child is Label)
                    child.Invalidate();
            }
        }

        public void RefreshHoverState()
        {
            Point cursor = PointToClient(Cursor.Position);
            SetHovered(ClientRectangle.Contains(cursor));
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Parent != null)
                e.Graphics.Clear(Parent.BackColor);
            else
                base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width < 8 || Height < 8) return;

            Rectangle bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            Color fillColor = isCompletedTile
                ? (isSelected ? Color.FromArgb(221, 226, 230) : isHovered ? Color.FromArgb(230, 233, 236) : Color.FromArgb(236, 238, 240))
                : isSelected
                    ? (isFavoriteTile ? Color.FromArgb(255, 248, 219) : Color.FromArgb(234, 243, 253))
                    : isHovered ? Color.FromArgb(246, 248, 250) : Color.White;
            Color borderColor = isSelected
                ? Color.FromArgb(49, 112, 181)
                : isHovered ? Color.FromArgb(174, 188, 201) : Color.FromArgb(207, 216, 210);
            if (BackColor.GetBrightness() < .35f)
            {
                if (isSelected)
                {
                    fillColor = isCompletedTile ? Color.FromArgb(45, 59, 75)
                        : isFavoriteTile ? Color.FromArgb(63, 54, 35)
                        : Color.FromArgb(40, 59, 82);
                }
                else
                {
                    fillColor = ThemePalette.Surface(fillColor);
                    borderColor = Color.FromArgb(75, 88, 104);
                }
            }
            if (isFavoriteTile) borderColor = Color.FromArgb(242, 185, 24);
            float borderWidth = isSelected || isFavoriteTile ? 2.25f : 1f;

            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var path = CreateRoundedPath(bounds, 8))
            using (var fill = new SolidBrush(fillColor))
            using (var border = new Pen(borderColor, borderWidth))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
        }

        internal static System.Drawing.Drawing2D.GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
