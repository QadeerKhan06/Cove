# Test samples

Small sample files for the converter tests (card F-05). Tests copy them to a temp folder
before using them, so the files here are never changed.

| File | What it is |
| --- | --- |
| `sample.png` | 64×32, blue with a red block on the left, with transparency |
| `sample.jpg` | 64×32, same picture, quality 85 |
| `sample.webp` | 64×32, same picture |
| `sample.bmp` | 64×32, same picture |
| `sample.gif` | 64×32, two frames: the picture, then solid green |
| `sample.tif` | 64×32, same picture, LZW-compressed |
| `sample.heic` | *(optional)* a small real iPhone photo; tests use it if it's here |

The red block sits on the left of every picture, so a test can tell if an image got rotated.

The files were made with Python and Pillow. To make new ones, draw a 64×32 blue picture with a
red block in the 16 pixels on the left and save it in each format. Keep each file under a few KB.

A HEIC sample must be a real photo (no tool here can write HEIC). Before adding one, check it
has no location data, because it stays in git history forever.
