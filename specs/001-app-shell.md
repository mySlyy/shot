# 001 App shell

Mac: `mac/Sources/SlyyShot/AppDelegate.swift`, `SlyyShotApp.swift`, `Settings.swift`.

## Process

| Id | Requirement | Mac | Win |
|---|---|---|---|
| APP-01 | Tray app, no main window, single instance. No Dock / taskbar button while no window is open; while an editor or Keyboard Shortcuts is open it has one, so ⌘-Tab / Alt+Tab switch back to it (Mac: regular activation policy while open, Dock click brings shots to front). | yes | impl |
| APP-02 | Tray icon: viewfinder corners with a dot, monochrome, follows light/dark theme. Tooltip "Slyy Shot". | yes | impl |
| APP-03 | Images opened from the file manager (Open With, drop on app icon) open each in an editor. Types: PNG, JPEG, TIFF, HEIC, GIF, BMP. | yes | impl |
| APP-05 | App icon (light): white rounded square with a hairline edge, ink viewfinder corners, blue dot (`mac/scripts/make_icon.py`; Win .ico from it). | yes | impl |
| APP-04 | Hidden app menu gives editor windows their shortcuts (Save, Save As, Trash, Close, Undo, Cut/Copy/Paste/Select All, Resize). Windows: editor-window key bindings instead. | yes | n/a |

## Tray menu (rebuilt on every open, in this order)

| Id | Item | Shortcut | Enabled when |
|---|---|---|---|
| MENU-01 | Capture Area | mapped (003) | always |
| MENU-02 | Capture Window | mapped | always |
| MENU-03 | Capture Screen | mapped | always |
| | separator | | |
| MENU-04 | Edit Last Shot | ⌃⇧E (fixed) | a last shot exists |
| MENU-05 | Bring Shots to Front | mapped | an editor is open |
| MENU-06 | Open All Shots in Editor | mapped | always |
| MENU-07 | Open Image in Editor… | - | always; open dialog starts in the shots folder |
| MENU-08 | Copy Last Shot | - | a last shot exists |
| MENU-09 | Show Last Shot in Finder / Explorer | - | a last shot exists |
| MENU-10 | Open Shots Folder | - | always; creates the folder if missing |
| MENU-11 | Change Shots Folder… | - | always; folder picker, can create folders |
| | separator | | |
| MENU-12 | Options > (see below) | | |
| MENU-13 | Check for Updates… | - | always (006) |
| | separator | | |
| MENU-14 | "Slyy Shot X.Y.Z" | - | never (version label) |
| MENU-15 | Quit Slyy Shot | ⌘Q / - | always |

Shown shortcut texts follow the current mapping (003).

## Options submenu

| Id | Item | Setting key | Default |
|---|---|---|---|
| OPT-01 | Keyboard Shortcuts… | (003) | |
| OPT-02 | Open Editor After Capture | openEditor | off (thumbnail instead, 004) |
| OPT-03 | Copy to Clipboard | copyToClipboard | on |
| OPT-04 | Play Sound | playSound | on |
| OPT-05 | Launch at Login | OS login item | on for new installs (registered once, on the first launch from the final install location); updates keep their state; errors shown in an alert |
| OPT-06 | Check for Updates Automatically | autoUpdate | on |

## Settings (all apps)

| Key | Type | Default | Meaning |
|---|---|---|---|
| folder | path | Pictures/Slyy Shot | where shots are saved |
| copyToClipboard, playSound, openEditor, autoUpdate | bool | see OPT | |
| lastShotNumber | int | 0 | highest slyy-NNNNN used (002 CAP-05) |
| resizePercent | int | 75 | last Resize Image percentage (005) |
| skippedVersion | string | none | "Skip This Version" (006) |
| shortcut.<action> | JSON / empty | none = default | 003 |
| shortcutsHintShown, cleanupAskedVersion, hadScreenAccess | | | one-time prompts (Mac) |

## Alerts

| Id | Requirement | Mac | Win |
|---|---|---|---|
| ALR-01 | Every alert activates the app and stays above other apps' windows and the thumbnail until answered (menu bar apps are not active when the menu closes). | yes | impl |
| ALR-02 | Once per user: hint that the OS screenshot keys may be taken (Mac: switch off macOS Screenshots shortcuts; Win: Win+Shift+S / PrintScreen belong to Snipping Tool), buttons "Open Keyboard Shortcuts" / "Later". | yes | impl |
| ALR-03 | Once per installed version: offer to trash leftover installers (`SlyyShot-*.dmg/.zip` in Downloads; Win: `SlyyShot-*Setup*.exe`), "Clean Up" / "Keep". | yes | impl |
