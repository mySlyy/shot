# 003 Global shortcuts

Mac: `mac/Sources/SlyyShot/Shortcuts.swift`, `HotKeys.swift` (Carbon RegisterEventHotKey, no
Accessibility permission). Win: `RegisterHotKey`.

## Actions and defaults

| Id | Action | Mac default | Win default | Mappable |
|---|---|---|---|---|
| SC-01 | Capture Area | ⌘⇧5 | Ctrl+Shift+5 | yes |
| SC-02 | Capture Window | ⌘⇧4 | Ctrl+Shift+4 | yes |
| SC-03 | Capture Screen | ⌘⇧3 | Ctrl+Shift+3 | yes |
| SC-04 | Bring Shots to Front | ⌘⇧F | Ctrl+Shift+F | yes |
| SC-05 | Open All Shots in Editor | ⌘⌥⇧O | Ctrl+Alt+Shift+O | yes |
| SC-06 | Edit Last Shot | ⌃⇧E | Ctrl+Shift+E | no (fixed) |

Global: they win over the same keys in other apps (e.g. ⌘⇧F Find in Files), hence mappable and
removable.

## Storage

| Id | Requirement | Mac | Win |
|---|---|---|---|
| SC-07 | Per action key `shortcut.<action>`: missing = default, empty = removed by the user, else {keyCode, modifiers, key}. Key codes are platform-native; not portable between Mac and Win. | yes | impl |

## Keyboard Shortcuts window (Options > Keyboard Shortcuts…)

| Id | Requirement | Mac | Win |
|---|---|---|---|
| SC-08 | One row per mappable action: label, recorder button (shows the shortcut or "None"), "Default" button (tooltip "Back to <default>"). | yes | impl |
| SC-09 | Click the recorder ("Type shortcut…"), press keys. Esc cancels, Backspace/Delete removes the shortcut. | yes | impl |
| SC-10 | Needs ⌘/⌥/⌃ (Win: Ctrl/Alt), or an F-key alone. Shift alone is refused ("Add ⌘, ⌥ or ⌃ to the key (or use an F-key)."), recording continues. | yes | impl |
| SC-11 | While recording, all global shortcuts are suspended; always resumed when recording ends or the window closes. | yes | impl |
| SC-12 | Conflict with another Slyy Shot shortcut (incl. Edit Last Shot): refused, "<keys> is already used for <action>." | yes | impl |
| SC-13 | Refused by the OS (taken by another app): old shortcut restored, "<keys> is taken by another app; pick other keys." | yes | impl |
| SC-14 | Errors shown in red with a beep; success restores the hint text. | yes | impl |
| SC-16 | Recorder as a square key cap, keys in mono; recording: blue 2 px frame, "Type shortcut…" in blue; a refused shortcut (SC-12, SC-13): red 2 px frame on that row until the next recording; "Default" as an underlined link. | yes | impl |
| SC-15 | Display: modifiers in order ⌃⌥⇧⌘ then key (F-keys, Space, arrows by name). Win: "Ctrl+Alt+Shift+Key". | yes | impl |
