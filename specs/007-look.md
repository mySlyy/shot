# 007 Look (Slyy CI)

Mac: `mac/Sources/SlyyShot/Brand.swift`. Win: `win/src/SlyyShot/Brand.cs`. Same values in both.
Design: wireframe "Slyy Shot CI Wireframe" v1 (boards 1-6). Tokens from slyy.ai `tokens.css`.

| Id | Requirement | Mac | Win |
|---|---|---|---|
| LOOK-01 | Colours: accent #2B3BFF (pressed #1F2ED0), ink #0A0A0A, text #3D3D3D, muted #5C5C5C, rule #E2E2E2, on-ink #D4D4D4 / #A3A3A3, error #C0261B. Text contrast ≥ 4.5:1. | yes | impl |
| LOOK-02 | Fonts: the OS's own only, nothing bundled. Labels: SF Pro / Segoe UI. Machine facts (file names, pixel sizes, zoom, folders, shortcuts): SF Mono / Cascadia Mono (fallback Consolas). | yes | impl |
| LOOK-03 | Blue only for action and selection: the one filled button of a surface (Edit, Save), the active tool, recording, crop selection, selected mark. Secondary actions are text with a 2 px underline (Copy, Show, Default). | yes | impl |
| LOOK-04 | Square controls (no radius); windows and the thumbnail panel keep the OS corner radius (Mac 12 px, Win 8 px). | yes | impl |
| LOOK-05 | Native and unchanged: title bars, tray / menu bar menu, alerts, file dialogs, colour menu items. Tray icon stays monochrome (APP-02). Mark colours (ED-22) are functional, not brand. | yes | impl |
