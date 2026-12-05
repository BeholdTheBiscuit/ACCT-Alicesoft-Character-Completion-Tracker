using System.Drawing;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal enum MarkerLayout { Overlay, Below, Beside, None }

    internal sealed class GalleryMarkerSetting
    {
        public string Text { get; set; }
        public string ImagePath { get; set; }
        public string DarkImagePath { get; set; }
        public Image LoadedImage { get; set; }
        public Image LoadedDarkImage { get; set; }

        public Image GetImage(bool dark) => dark ? LoadedDarkImage ?? LoadedImage : LoadedImage;
    }
}
