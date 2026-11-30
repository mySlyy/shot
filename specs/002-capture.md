# 002 Capture

Mac: `mac/Sources/SlyyShot/Shooter.swift` (uses `/usr/sbin/screencapture`).

## Modes

| Id | Requirement | Mac | Win |
|---|---|---|---|
| CAP-01 | Area: drag a rectangle on any monitor. Esc cancels. Mac: Space toggles to window mode. | yes | impl |
| CAP-02 | Window: hover highlights a window, click captures it. Without the drop shadow (no transparent margin). Esc cancels. | yes | impl |
| CAP-03 | Screen: the main display (Win: the monitor with the mouse cursor, decision open). | yes | impl |
| CAP-04 | One capture at a time; a shortcut during a running capture is ignored. | yes | impl |

Win notes: per-monitor-v2 DPI aware; area overlay = topmost borderless window over the virtual
screen; window bounds via `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)`, pixels via
`PrintWindow(PW_RENDERFULLCONTENT)` or Windows.Graphics.Capture. Saved at physical pixel size.

## Files

| Id | Requirement | Mac | Win |
|---|---|---|---|
| CAP-05 | Name `slyy-NNNNN.png` (5 digits, zero-padded). Next number = max(highest number in the folder, stored lastShotNumber) + 1; skip existing names. Numbers are never reused. | yes | impl |
| CAP-06 | Folder created if missing; failure shows "Cannot create shot folder" with path and error. | yes | impl |
| CAP-07 | PNG at the screen's pixel size, keeps the display colour profile. | yes | impl |
| CAP-08 | Cancelled capture: no file, no sound, nothing else happens. | yes | impl |

## After a capture

In this order:

| Id | Requirement | Mac | Win |
|---|---|---|---|
| CAP-09 | lastShotNumber and "last shot" updated. | yes | impl |
| CAP-10 | Copy to Clipboard on: image copied (CLIP-01). | yes | impl |
| CAP-11 | Play Sound on: capture sound ("Tink"). | yes | impl |
| CAP-12 | Open Editor After Capture on: editor opens (005), else the thumbnail (004). | yes | impl |

## Clipboard

| Id | Requirement | Mac | Win |
|---|---|---|---|
| CLIP-01 | One clipboard entry with PNG, a bitmap format (Mac TIFF, Win CF_DIB) and the file path (Mac file URL, Win CF_HDROP): pastes as image in apps and as file in the file manager. | yes | impl |
| CLIP-02 | Copy actions (editor, thumbnail) play the copy sound ("Pop") if Play Sound is on. Capture keeps its own sound. | yes | impl |

## Permission (Mac only)

| Id | Requirement | Mac | Win |
|---|---|---|---|
| CAP-13 | Without Screen Recording permission no capture. First attempt: system prompt (a grant lost by an update is reset first). Later attempts: alert with "Open System Settings". | yes | n/a |

## Last-shot actions

| Id | Requirement | Mac | Win |
|---|---|---|---|
| CAP-14 | Edit Last Shot / Copy Last Shot / Show Last Shot follow renames and forget a trashed shot (005 ED-30, ED-31). | yes | impl |
