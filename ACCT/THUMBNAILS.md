# Character thumbnail settings

Open the [Thumbnail Crop Tool](ThumbnailCropTool.html) in a browser. Load `characters.json` and the profile's image folder, adjust the crops you want, then download the updated JSON once for all edits. The tool processes files locally. It shows a 100 × 100 generated preview and a 76 × 76 gallery preview. The browser preview can look slightly less sharp than ACCT.

## Choosing the image

- **`ImagePath`** supplies the gallery image and, by default, the details portrait. To use a separate portrait on the right, set **`DetailImagePath`**.
- **`ThumbnailPath`** overrides the gallery thumbnail. If it is omitted, ACCT looks for an image with the same filename as `ImagePath` in the `thumbnails` folder beside `characters.json`. If the selected thumbnail is missing, ACCT generates one from `ImagePath`.
- Relative paths start at the folder containing `characters.json`. Use relative paths and keep the images in the profile folder so they travel with it. In the Database Editor, the **Images & extras** tab lets you set the gallery, details, and thumbnail paths.
- At 100% display scaling, the details portrait usually fills a 110 × 180 px box. Prepare the image at that aspect ratio, for example 220 × 360 px, to avoid stretching. Some built-in DaiTeikoku portraits use a 102 × 180 px box.

## Cropping a generated thumbnail

```json
"Thumbnail": {
  "CropOffsetX": 10,
  "CropOffsetY": -5,
  "CropSize": 120
}
```

All values are in source-image pixels. Positive offsets move the crop right or down. A smaller `CropSize` zooms in. Leave the settings out to use a centered crop with a default size of 120 pixels, limited by the image dimensions. ACCT renders the result at 100 × 100 and scales it to fit the gallery.

## Portrait backgrounds

Set `"ImageBackground": "blueGrid"` for a blue grid or `"ImageBackground": "greenGradient"` for a green gradient. An omitted or unrecognized value uses a plain white background. ACCT draws the background behind transparent pixels in both the portrait and the thumbnail, including custom thumbnails. The original images stay unchanged.

For a custom pattern or frame, compose it into the image you assign to `DetailImagePath`. Keep `ImagePath` separate if the gallery should show a different composition.

If you edit an image while ACCT is running, reload the game or restart ACCT to refresh the displayed image.
