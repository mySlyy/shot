# Slyy Shot changelog (formerly Slyy Snap)

## 2.9.1

- Fixed: Slyy Shot could quit now and then while an editor was open (drawing the toolbar's key
  letters; seen in 2.7.0 and 2.9.0). The cause was a font made anew on every redraw; fonts are now
  made once and reused. 2.7.1 had fixed the text colour, which made the crash rarer but not gone.

## 2.9.0

- Editor: new Line tool (key L), a straight line without a head; moves, recolours and resizes by
  its ends like the arrow.
- Editor: T cycles the width Thin > Medium > Thick (and restyles the selected mark). Text is now
  on E.

## 2.8.0

- Editor: resize marks. Select a mark and drag its handles: arrow ends, the corners and edges of
  boxes, ellipses, highlights, pixelate and blur areas; the corners of text, numbers and ✓ / ✗
  scale them. One undo step per drag.
- Light app icon: white with the black viewfinder and the blue Slyy dot (Dock, ⌘-Tab, Finder).

## 2.7.1

- ⌘-Tab switches back to Slyy Shot: while an editor or Keyboard Shortcuts is open the app shows in
  the ⌘-Tab switcher and the Dock (click the Dock icon to bring all shots to the front). With the
  last window closed it is menu bar only again.
- Fixed: opening an editor could crash Slyy Shot 2.7.0 now and then (drawing the tool key letters).

## 2.7.0

- New look in Slyy colours, same functions. Thumbnail: dark panel with the file name and pixel
  size, a blue Edit button, Copy shows "✓ Copied". Editor: square tool buttons with their key
  letter, the active tool in blue, Save as the only blue button, a status line with size, zoom,
  type and folder, crop selection in blue with its pixel size. Keyboard Shortcuts: keys as key
  caps, the row being recorded in blue, a refused shortcut in red.
- New app icon: viewfinder with the blue Slyy dot.
- Uses the Mac's own fonts (SF Pro, SF Mono): no download size added for fonts.

## 2.6.5

- Editor: Pixelate is hardened against "depixelation" tools: the area is blurred before it is
  pixelated and every block gets a little random brightness, so pixelated text cannot be
  reconstructed from the block colours. Looks the same as before.

## 2.6.4

- Launch at Login is on by default for new installs (Options > Launch at Login turns it
  off). Existing installs keep their setting.

## 2.6.3

- Copy plays a softer "Pop" instead of "Tink" (off with Options > Play Sound).
- Update and info alerts stay in front of other apps' windows when opened from
  the menu (Check for Updates…) instead of sinking behind them.

## 2.6.2

- Editor: the color button is a menu of Apple's 12 system colors (red ... brown),
  no color panel any more. Fixed sRGB values, so marks look the same in dark mode.

## 2.6.1

- Editor: Text tool: ⇧↩ (or ⌥↩) starts a new line, for long sentences; ↩ places
  the text as before. The field grows with the lines; edit, move, resize as before.

## 2.6.0

- Editor: Accept (Y, ✓) and Refuse (W, ✗) tools: one click places a round badge,
  green with a white check or red with a white cross, sized like a number badge
  (Thin/Medium/Thick). Move, recolor, delete, undo and resize like other marks.

## 2.5.0

- ⌘⇧F: Bring Shots to Front: all open editor windows in front of other apps
  (minimized ones restored).
- ⌘⌥⇧O: Open All Shots in Editor: every image in the shots folder, each in its own
  window, cascaded, newest on top. More than 20: asks (newest 20 or all).
- Both are global and mappable/removable under Options > Keyboard Shortcuts (⌘⇧F
  overrides Find in Files etc. in other apps while Slyy Shot runs). Also in the menu.
- Editor: ⌘D moves the shot to the Trash (like the Delete button) and the next
  open shot comes to the front.
- build.sh: ARCH=host builds for this Mac only (local test builds without Xcode).

## 2.4.2

- Signed with the Slyy Developer ID (Apple, team W5FXZ96W6V) and notarized by
  Apple: downloads open without "Open Anyway" in Privacy & Security.

## 2.4.1

- Updates: also accept builds signed with the Slyy Developer ID (Apple, team
  W5FXZ96W6V), besides the current certificate. Prepares notarized releases
  (no more "Open Anyway" on first launch). Same pin in shot-install.sh.

## 2.4.0

- Editor: Resize Image (⇧⌘R) shrinks or enlarges the shot by a percentage,
  default 75%, then the last value used. Arrows, boxes, text, number badges,
  pixelate/blur areas and the crop scale along; undo (⌘Z) restores the original
  pixels. Save writes the resized PNG; Retina point/pixel ratio and color profile
  are kept.

## 2.3.1

- Opening an image with Slyy Shot from Finder (Open With, drop on the app icon)
  failed with "Slyy Shot cannot open files in the PNG image format". Now opens it
  in the editor (PNG, JPEG, TIFF, HEIC, GIF, BMP). Preview stays the default viewer.

## 2.3.0

- Editor: Number tool (N, "#"): each click places the next number (1, 2, 3 …) on a
  rounded badge in the chosen color, to mark and refer to areas of a shot. Digit is
  white when it reaches WCAG AA for large text (3:1, e.g. on red or blue),
  else black or white by the higher contrast (WCAG relative luminance). Size follows Thin/Medium/Thick; badges move, recolor, delete and undo
  like other marks. Next number = highest on the shot + 1.

## 2.2.2

- Menu: "Report a Bug…" removed again (added in 2.2.1).

## 2.2.1

- Menu: "Report a Bug…" opens the Slyy Shot bug form on the public tracker
  github.com/mySlyy/releases/issues, with app version, macOS and chip filled in.
  Updates still come from github.com/mySlyy/shot.

## 2.2.0

- Shortcuts for Capture Area / Window / Screen are mappable: Options > Keyboard
  Shortcuts…, click one and press the new keys (with ⌘, ⌥ or ⌃, or an F-key
  alone). ⌫ removes a shortcut, "Default" restores ⌘⇧5/4/3. Keys already used by
  another Slyy Shot shortcut are refused; the menu shows the current keys.

## 2.1.0

- Editor: Delete button (next to Copy): moves the shot to the Trash and closes
  the editor (restore from the Trash if needed).
- Editor: Blur tool (B): drag an area to blur it strongly; movable,
  undoable like Pixelate. Copy/Save replace the pixels (no see-through leak).

## 2.0.4

- Editor pixelate (redaction): replaces the pixels instead of drawing over them.
  Before, see-through content under a pixelation (e.g. a translucent window)
  stayed readable in Copy/Save.

## 2.0.3

- Editor: the shot is 100% opaque again (2.0.2 made it see-through by mistake).
- Editor: the background around the shot is 30% transparent instead: plain grey
  at 70%, the desktop shows through sharp (no blur). Toolbar stays solid.

## 2.0.2

- Editor: the shot is 30% see-through on screen (floats on the translucent
  background); annotations stay solid. Copy/Save unchanged: fully opaque,
  pixel-identical.
- Editor: drop shadow only around the shot, never under it (would darken the
  see-through shot); follows an applied crop.

## 2.0.1

- Editor Copy/Save on Retina: the shot filled only a corner at 50% scale, the
  rest was transparent (pasted as white space, e.g. in Gmail). Now exactly the
  captured or cropped area at 100% scale, pixel-identical.
- Editor Copy/Save keep the shot's color profile (Display P3), no color shift.
- Window captures without the window's drop shadow (no transparent margin).

## 2.0.0

- Rebrand complete: "Shot" everywhere. Bundle ID ai.slyy.shot (was ai.slyy.snap),
  release tags slyy-shot-v*, update zip SlyyShot-X.Y.Z.zip, installer shot-install.sh.
- No update path from 1.x: reinstall once with shot-install.sh (quits 1.x, drops its
  Screen Recording entry). Settings are copied over on first launch; Screen
  Recording must be allowed again.
- Menu: "Last Shot", "Shots Folder" (was Snap).
- Editor: Copy (⌘C) copies only the selected crop area, also before Return
  applies it (before: the full image).
- Updates: accepted only when signed by the pinned Slyy Shot signer, also on
  ad-hoc builds (before, they skipped the signature check). Same pin in shot-install.sh.
- Release feed and installer moved to github.com/mySlyy/shot.
- Editor: floating look. Translucent background (blurred desktop behind), the
  image casts a soft shadow; an applied crop cuts the outside away instead of
  graying it.

## 1.4.0

- Shortcuts: ⌘⇧5 area, ⌘⇧4 window, ⌘⇧3 screen (⌃⇧E edit last). Shows once
  where to switch off macOS' own screenshot shortcuts, which otherwise win.

## 1.3.4

- Editor: small shots are centered in the window.

## 1.3.3

- Editor crop: C, drag the area, Return crops (undo with ⌘Z).
- Editor: Esc deselects and switches back to the Move tool.
- After installing or updating: offers to move leftover installers (DMG/zip in
  Downloads) to the Trash and eject the installer disk, listing them first.
- Removed Options > "Reset Screen Recording Permission…" (handled automatically).

## 1.3.2

- Editor: freehand pen tool removed.

## 1.3.1

- Editor: open-hand cursor when hovering over a movable item.

## 1.3.0

- Renamed to Slyy Shot: the app renames itself to "Slyy Shot.app" and moves
  ~/Pictures/Slyy Snap to ~/Pictures/Slyy Shot (permission and settings kept).
- Editor: click any arrow, box, ellipse, pen line, highlight or pixelation to
  select it; drag to move; change its color or thickness in the toolbar;
  Delete removes it, Esc deselects.
- Editor: click a text to edit it in place (text, color, size); drag to move.
- Code cleanup (no behavior change).

## 1.2.1

- Signed with the Slyy Snap certificate: macOS keeps the Screen Recording
  permission across updates from now on (allow it one last time after this
  update). Updates are only accepted if signed with the same certificate.
- Screen Recording: if an update made macOS forget the permission (the old
  entry stays switched on but no longer applies), Slyy Snap removes the stale
  entry and asks again; switch it on once and choose "Quit & Reopen".
- No capture without the permission (it would only record the wallpaper);
  instead a short explanation with a button to System Settings.

## 1.2.0

- Snaps are named slyy-00001.png, slyy-00002.png, … (no spaces, no date;
  numbers are never reused).
- After a capture: floating thumbnail with Edit / Copy / Show / close (click
  the image to edit too). The editor opening right away is now an option
  (Options > "Open Editor After Capture", off by default).
- Editor: click the file name in the title bar to rename the file.
- Editor: Move tool (V): drag any arrow, box, text, highlight … to move it.
- Editor: text is typed in place where you click (Return or click elsewhere
  places it, Esc cancels).
- Prepared for a stable signing certificate (keeps the Screen Recording
  permission across updates once release builds are signed with it); signed
  builds then only accept updates signed with the same certificate.
- Screen Recording prompt at most once per launch; new Options >
  "Reset Screen Recording Permission…" for a stuck entry.

## 1.1.1

- Slyy logo as app icon; menu bar icon: Slyy dot in a viewfinder.

## 1.1.0

- Editor: opens after each capture (switch off under Options) or via
  "Edit Last Snap" (⌃⇧E) / "Open Image in Editor…".
  Tools: arrow, box, ellipse, pen, highlight, text, pixelate, crop
  (keys A R O P H T X C), color, 3 line widths, undo (⌘Z),
  copy (⌘C), save (⌘S), save as (⇧⌘S).
- Release pipeline ready for Developer ID signing + notarization; once active,
  updates are only accepted from the same signing team.

## 1.0.1

- DMG download: double-click, drag Slyy Snap to Applications.

## 1.0.0

- Menu bar screenshot tool: area (⌃⇧1), window (⌃⇧2), screen (⌃⇧3).
- Saves PNGs to ~/Pictures/Slyy Snap (changeable) and copies them to the clipboard.
- Options: clipboard, sound, launch at login, automatic update checks.
- Self-update from github.com/simplify-erp/slyy-releases (SHA-256 + signature checked).
