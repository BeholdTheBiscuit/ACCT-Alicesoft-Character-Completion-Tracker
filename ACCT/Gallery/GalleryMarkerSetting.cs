using System.Drawing;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal enum MarkerLayout { Overlay, Below, Beside, None }

    internal sealed class GalleryMarkerSetting
    {
        public string Text { get; set; }
        public string ImagePath { get; set; }
        public Image LoadedImage { get; set; }
    }
}
