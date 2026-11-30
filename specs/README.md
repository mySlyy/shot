# Slyy Shot specs

Behaviour of Slyy Shot, one source of truth for both apps: `mac/` (Swift/AppKit, reference
implementation) and `win/` (C#/.NET 10 WPF, MVP 0.1.0). Written from the Mac app 2.6.3.

Each requirement has an id (e.g. `CAP-03`). Code and tests reference it; a change of behaviour
changes the spec first. Platform columns: `yes` done and verified, `impl` implemented but not yet
verified on that platform, `-` open, `n/a` not applicable.

| Spec | Area |
|---|---|
| [001-app-shell](001-app-shell.md) | tray / menu bar app, menu, options, first-run hints |
| [002-capture](002-capture.md) | area / window / screen capture, file naming, after-capture actions |
| [003-shortcuts](003-shortcuts.md) | global shortcuts, defaults, recorder, conflicts |
| [004-preview](004-preview.md) | floating thumbnail after a capture |
| [005-editor](005-editor.md) | annotation editor: tools, marks, colours, save / copy / trash / rename |
| [006-updates](006-updates.md) | self-update, signature pinning, releases |
| [007-look](007-look.md) | Slyy CI: colours, OS fonts, buttons, icon |

## Platform mapping

| Mac | Windows |
|---|---|
| ⌘ | Ctrl |
| ⌥ | Alt |
| ⌃ | Ctrl (where ⌘ is not also used) / Win key not used |
| menu bar icon (NSStatusItem) | notification-area (tray) icon |
| ~/Pictures/Slyy Shot | %USERPROFILE%\Pictures\Slyy Shot (Known Folder "Pictures") |
| UserDefaults ai.slyy.shot | %APPDATA%\SlyyShot\settings.json |
| Trash | Recycle Bin |
| Finder "Show in Finder" | Explorer "Show in Explorer" (`explorer /select,`) |
| SMAppService (Launch at Login) | HKCU\Software\Microsoft\Windows\CurrentVersion\Run |
| Screen Recording permission | none needed |
| Developer ID + notarization | Authenticode (Azure Trusted Signing) |
| tags `slyy-shot-v*` | tags `slyy-shot-win-v*` |

## Conventions

- English UI (Mac today). German localisation: later, both apps at once.
- Exported images are PNG, colours fixed sRGB (no dark-mode variants).
- Sounds: capture "Tink", copy "Pop", trash "Funk" (Mac system sounds). Windows: ship own WAVs
  of similar character in `shared/` (to be added), all muted by Options > Play Sound except trash.

## Windows deviations (0.1.0)

- CAP-03 Capture Screen: the monitor with the mouse cursor.
- ED-04 editor background: solid grey (no see-through window).
- ED-31 rename: F2 (no click on the title bar yet).
- REL-03: without signing secrets CI publishes an unsigned prerelease (updater ignores prereleases).
- APP-04: n/a; the editor window has its own key bindings.
