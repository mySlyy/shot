# 004 Thumbnail preview

Mac: `mac/Sources/SlyyShot/ShotPreview.swift`. Shown after a capture when Open Editor After
Capture is off.

| Id | Requirement | Mac | Win |
|---|---|---|---|
| PRE-01 | Floating panel bottom right of the work area of the screen with the mouse, 16 px from the edges, above normal windows, does not take focus, on all desktops. | yes | impl |
| PRE-02 | Thumbnail max 248 × 150 (min 140 × 60), panel 272 wide, ink background (007), OS radius (Mac 12 px, Win 8 px), shadow. | yes | impl |
| PRE-03 | Buttons: Edit (default, Return; filled blue), Copy and Show (file manager) as underlined links, ✕ close in the header. Clicking the image = Edit. | yes | impl |
| PRE-04 | Fades in (0.15 s). Closes after 8 s; if the mouse is over it, checks again every 2 s. | yes | impl |
| PRE-05 | Copy: copies (CLIP-01), copy sound, the button reads "✓ Copied", closes 3 s later (or when the mouse leaves). | yes | impl |
| PRE-07 | Layout: header (blue dot, file name in mono, ✕), image, action row with the pixel size in mono at the right. | yes | impl |
| PRE-06 | Edit / Show close the panel first. Only one thumbnail at a time; a new capture replaces it. | yes | impl |
