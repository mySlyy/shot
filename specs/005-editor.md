# 005 Editor

Mac: `mac/Sources/SlyyShot/Editor.swift`, `Contrast.swift`. One window per image. Marks are
vectors (movable, recolourable, undoable) until flattened into the PNG on Save / Copy.

## Windows

| Id | Requirement | Mac | Win |
|---|---|---|---|
| ED-01 | Opening a file that is already open brings its window to front. Unreadable file: "Cannot open image" + path. | yes | impl |
| ED-02 | Size: shot fitted into 85% of the screen work area (zoom ≤ 100%), min 640 × 360. Zoom 10–400% (pinch / Ctrl+wheel). Shot centred when smaller than the window. | yes | impl |
| ED-03 | Placement: cascade 24 px down-right from the newest open editor, else centred. | yes | impl |
| ED-04 | Background around the shot ink at 70% (desktop shows through 30%; Win: solid #3A3A3C), soft shadow around the shot, never under it. | yes | impl |
| ED-05 | Title = file name; unsaved changes marked (Mac: dot in close button; Win: "*" suffix). | yes | impl |
| ED-06 | Bring Shots to Front (SC-04): all editors in front, minimized ones restored, newest focused. No editor: beep. | yes | impl |
| ED-07 | Open All (SC-05): every image in the shots folder (types APP-03, no hidden files), oldest first so the newest ends on top. > 20: ask "Open Newest 20" / "Open All N" / "Cancel". None: "No shots to open". | yes | impl |

## Toolbar (left to right)

Tools, colour menu, width menu, spacer, Undo, Delete, Copy, Save (accent).

## Tools

Key without modifiers selects the tool; T cycles the width (ED-23). Default tool: Arrow.

| Id | Tool | Key | Behaviour |
|---|---|---|---|
| ED-10 | Move | V | click selects, drag moves (selection also works in every other tool except Crop) |
| ED-11 | Arrow | A | drag; head = max(12, width × 4) × scale, ±π/7, round cap shaft; kept if longer than 4 pt |
| ED-37 | Line | L | drag; straight line with round caps, no head; otherwise an arrow (kept if longer than 4 pt, moves, recolours, resizes by its two ends) |
| ED-12 | Box | R | drag; stroked rounded rect (radius 3); kept if > 3 × 3 |
| ED-13 | Ellipse | O | drag; stroked |
| ED-14 | Highlight | H | drag; filled rect, colour at 35% alpha |
| ED-15 | Text | E | click opens an in-place field; bold system font, size 12 + width × 4; soft black shadow (60%, blur 3); Return places, Shift+Return (and Alt+Return) inserts a line break, field grows with width and lines, top edge fixed; empty text not placed; click on a placed text edits it |
| ED-16 | Number | N | click places the next number (highest on the shot + 1) in a filled pill badge with shadow; digit black or white by WCAG contrast (ED-24) |
| ED-17 | Accept ✓ | Y | click places a round badge, always green #219640, white/black check by contrast |
| ED-18 | Refuse ✗ | W | click places a round badge, always red #E5372C |
| ED-19 | Pixelate | X | drag; area replaced (not drawn over) by a pixelated copy of the shot, block = max(8, width / 100) px. Hardened against depixelation: the shot is Gaussian-blurred first (σ = block), each block = average + random ±12/255 brightness jitter, so the original block averages are not recoverable |
| ED-20 | Blur | B | drag; area replaced by a Gaussian-blurred copy, radius = max(12, width / 100) px, edges clamped |
| ED-21 | Crop | C | drag a selection (outside dimmed in ink, dashed blue border, pixel size tag in blue, min 4 × 4); Return applies (outside becomes transparent on screen, cut on save); undoable |

Keys while the canvas has focus: Delete/Backspace removes the selected mark; Esc drops drafts,
deselects and switches to Move. A click on a mark selects it, drag moves it (one undo step), a
click without moving on a text edits it.

| Id | Requirement | Mac | Win |
|---|---|---|---|
| ED-36 | Resize handles on the selected mark (every tool except Crop; not while typing): square white 8 px handles with a blue edge, same size at any zoom, hit area 3 px around. Arrow and line: start and end. Box, ellipse, highlight, pixelate, blur: 4 corners + 4 edge middles; the dragged edges follow, the opposite ones stay, dragging past flips. Text, number, ✓ / ✗: 4 corners of the selection frame scale the mark around its centre, 0.25–8 × (font, badge and stroke together). A size too small to keep (box ≤ 3 px, arrow ≤ 4 px) stays at the last good size. One undo step per drag. Cursor: resize arrows on edge middles, diagonal (Win) or crosshair (Mac) on corners. Geometry: `SlyyShot.Core.Handles` (T-CORE-120..134), Mac twin `Mark.resized(handle:to:)`. | yes | impl |

## Colour and width

| Id | Requirement | Mac | Win |
|---|---|---|---|
| ED-22 | Colour menu: Apple's 12 system colours, fixed light-mode sRGB, as swatches with names; the button shows the current colour, the matching item is checked. Default Red. Changing the colour recolours the selected mark. | yes | impl |
| ED-23 | Width menu Thin / Medium / Thick = 2 / 4 / 8 (default Medium): stroke width, and text / number size. Changing it restyles the selected mark; selecting a mark shows its width. Key T (no modifier, not while typing) picks the next width, Thick wraps to Thin. | yes | impl |
| ED-24 | Badge text colour: white if its contrast to the badge is ≥ 3:1 (WCAG AA large), else whichever of black / white contrasts more. Relative luminance per WCAG 2 in sRGB. | yes | impl |
| ED-34 | Toolbar (007): 13 square 40 px tool buttons with the key letter in mono, active tool blue with a white icon; divider; colour menu; Thin / Medium / Thick as three square buttons (selected ink); right: Undo and Trash as icons, Copy as a link, Save filled blue. | yes | impl |
| ED-35 | Status line under the shot, ink, mono: pixel size (after crop), zoom %, file type, folder; while Crop is active also "Return applies · Esc cancels" (Win: Enter). | yes | impl |

Palette (name, sRGB hex):

| Red | Orange | Yellow | Green | Mint | Teal | Cyan | Blue | Indigo | Purple | Pink | Brown |
|---|---|---|---|---|---|---|---|---|---|---|---|
| FF3B30 | FF9500 | FFCC00 | 34C759 | 00C7BE | 30B0C7 | 32ADE6 | 007AFF | 5856D6 | AF52DE | FF2D55 | A2845E |

## Commands

| Id | Command | Mac | Win | Behaviour |
|---|---|---|---|---|
| ED-25 | Undo | ⌘Z | Ctrl+Z | one step back: marks, crop and image (resize) together |
| ED-26 | Copy | ⌘C | Ctrl+C | rendered PNG to the clipboard (no file path); a pending crop selection wins over the applied crop (copies what is on screen) without committing it; copy sound |
| ED-27 | Save | ⌘S | Ctrl+S | PNG files: overwrite in place; other types: Save As. After saving, Copy to Clipboard on: copies (CLIP-01) |
| ED-28 | Save As… | ⇧⌘S | Ctrl+Shift+S | PNG only, suggested "<name>-edited.png" in the same folder; the editor then shows the new file |
| ED-29 | Resize Image… | ⇧⌘R | Ctrl+Shift+R | percentage dialog (1–400, default 75, then the last used; shows current px size); resamples in high quality, marks and crop scale along; one undo step; invalid input: beep |
| ED-30 | Move to Trash | ⌘D / Delete button | Ctrl+D / Delete button | file to Trash / Recycle Bin, trash sound, closes without the save prompt, next open editor (after this one, wrapping) gets focus |
| ED-31 | Rename | click on the title | click on the title (or F2) | popover with the name selected, extension fixed; "/" and ":" become "-" (Win: also \ * ? " < > \|); exists: "Cannot rename"; case-only change allowed |
| ED-32 | Close | ⌘W | Ctrl+W | unsaved: "Save changes to <file>?" Save / Cancel / Don't Save |

Every command first places a text being typed.

## Export

| Id | Requirement | Mac | Win |
|---|---|---|---|
| ED-33 | PNG at the original pixel size (after resize: the new size), the shot's colour profile kept, marks on top, cut to the applied crop. The shot is always fully opaque in the export. | yes | impl |
