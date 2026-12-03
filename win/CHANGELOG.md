# Slyy Shot for Windows changelog

## 1.1.0

- Editor: new Line tool (key L), a straight line without a head; moves, recolours and resizes by
  its ends like the arrow.
- Editor: T cycles the width Thin > Medium > Thick (and restyles the selected mark). Text is now
  on E.

## 1.0.0

- Editor: resize marks. Select a mark and drag its handles: arrow ends, the corners and edges of
  boxes, ellipses, highlights, pixelate and blur areas; the corners of text, numbers and ✓ / ✗
  scale them. One undo step per drag. Same as Slyy Shot 2.8.0 for the Mac.
- Light app icon (white with the black viewfinder and the blue Slyy dot) and light installer
  images.

## 0.2.0

- New look in Slyy colours, same as Slyy Shot 2.7.0 for the Mac: dark thumbnail panel with the
  file name and pixel size, square editor tools with their key letter, the active tool and Save
  in blue, a status line with size, zoom, type and folder, crop selection in blue with its pixel
  size, shortcuts as key caps.
- New app icon and installer images with the blue Slyy dot.
- Uses Windows' own fonts (Segoe UI, Cascadia Mono / Consolas): no download size added for fonts.

## 0.1.3

- Editor: Pixelate is hardened against "depixelation" tools (blurred first, random brightness
  per block), same as Slyy Shot 2.6.5 for the Mac.

## 0.1.2

- Installer about 2 MB instead of 65-70 MB: Slyy Shot no longer bundles .NET. Setup installs the
  Microsoft .NET 10 Desktop Runtime once when it is missing (one administrator prompt).

## 0.1.0

First Windows version (MVP), same functions as Slyy Shot 2.6.4 for the Mac:

- Capture area (Ctrl+Shift+5), window (Ctrl+Shift+4) and screen (Ctrl+Shift+3) from the
  notification-area icon or the keyboard; shortcuts mappable under Options > Keyboard Shortcuts….
- Shots saved as slyy-NNNNN.png in Pictures\Slyy Shot and copied to the clipboard; thumbnail
  with Edit / Copy / Show after each capture.
- Editor: arrow, box, ellipse, highlight, text (Shift+Enter for a new line), numbers, ✓ / ✗,
  pixelate, blur, crop; 12 colours, 3 widths; undo, copy, save, save as, resize (Ctrl+Shift+R),
  move to Recycle Bin (Ctrl+D), rename (F2).
- Launch at Login on by default; self-update with signature check (once releases are signed).
