import AppKit
import Carbon.HIToolbox
import ServiceManagement

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private var statusItem: NSStatusItem!
    private let shooter = Shooter()
    private let updater = Updater()
    private var updateTimer: Timer?

    func applicationDidFinishLaunching(_ notification: Notification) {
        migrateSettingsFromLegacyBundleID() // first: everything below reads Settings
        updater.cleanUp()
        applyLaunchAtLoginDefault() // before offerToFreeSystemShortcuts: tells new installs from updates
        DispatchQueue.main.asyncAfter(deadline: .now() + 2) { offerInstallerCleanup() }
        if CGPreflightScreenCaptureAccess() { Settings.hadScreenAccess = true }
        NSApp.mainMenu = Self.mainMenu()
        let shooterForRename = shooter
        Editor.onRename = { old, new in shooterForRename.fileRenamed(from: old, to: new) }
        Editor.onDelete = { url in shooterForRename.fileDeleted(url) }

        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let button = statusItem.button {
            button.image = Self.menuBarIcon()
            button.toolTip = "Slyy Shot"
        }
        let menu = NSMenu()
        menu.autoenablesItems = false
        menu.delegate = self
        statusItem.menu = menu

        // Global shortcuts: user-mappable (Options > Keyboard Shortcuts…), default ⌘⇧5 area, ⌘⇧4 window,
        // ⌘⇧3 screen (macOS' own screenshot shortcuts must be off for those), ⌘⇧F bring shots to front,
        // ⌘⌥⇧O open all shots. ⌃⇧E edit last: fixed.
        let shooter = self.shooter
        ShortcutRegistry.perform = { action in Self.perform(action, shooter) }
        ShortcutRegistry.applyAll()
        let edit = ShortcutAction.editLast
        HotKeys.shared.register(id: ShortcutAction.editLastID, keyCode: edit.keyCode, modifiers: edit.modifiers) { shooter.editLast() }
        offerToFreeSystemShortcuts()

        // Updates: 10 s after launch, then every 6 h (if enabled).
        DispatchQueue.main.asyncAfter(deadline: .now() + 10) { [weak self] in
            if Settings.autoUpdate { self?.updater.check(userInitiated: false) }
        }
        updateTimer = Timer.scheduledTimer(withTimeInterval: 6 * 3600, repeats: true) { [weak self] _ in
            DispatchQueue.main.async {
                if Settings.autoUpdate { self?.updater.check(userInitiated: false) }
            }
        }
    }

    /// A mappable shortcut or its menu item.
    private static func perform(_ action: ShortcutAction, _ shooter: Shooter) {
        if let mode = action.mode { return shooter.capture(mode) }
        switch action {
        case .bringToFront: Editor.bringAllToFront()
        case .openAll: Editor.openAllInFolder()
        case .area, .window, .screen: break // captures, above
        }
    }

    /// Images opened from Finder (Open With, dropped on the app icon; types in Info.plist
    /// CFBundleDocumentTypes): each in its own editor, like "Open Image in Editor…".
    func application(_ application: NSApplication, open urls: [URL]) {
        for url in urls { Editor.open(url) }
    }

    /// Dock icon clicked (only shown while a window is open, APP-01): all shots to the front.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if Editor.hasOpenEditors { Editor.bringAllToFront() } else if ShortcutsWindow.isOpen { ShortcutsWindow.show() }
        return false
    }

    /// Slyy dot inside viewfinder corners; template image, so macOS tints it
    /// for light/dark menu bars.
    private static func menuBarIcon() -> NSImage {
        let image = NSImage(size: NSSize(width: 18, height: 18), flipped: false) { rect in
            NSColor.black.set()
            let inset = rect.insetBy(dx: 1.5, dy: 1.5)
            let arm: CGFloat = 4.5
            let corners = NSBezierPath()
            corners.lineWidth = 1.6
            corners.lineCapStyle = .round
            corners.lineJoinStyle = .round
            for (x, y, dx, dy) in [(inset.minX, inset.minY, arm, arm), (inset.maxX, inset.minY, -arm, arm),
                                   (inset.minX, inset.maxY, arm, -arm), (inset.maxX, inset.maxY, -arm, -arm)] {
                corners.move(to: NSPoint(x: x, y: y + dy))
                corners.line(to: NSPoint(x: x, y: y))
                corners.line(to: NSPoint(x: x + dx, y: y))
            }
            corners.stroke()
            NSBezierPath(ovalIn: rect.insetBy(dx: 5, dy: 5)).fill()
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = "Slyy Shot"
        return image
    }

    /// Hidden for a menu bar app, but gives editor windows and text fields
    /// their keyboard shortcuts (⌘S, ⌘Z, ⌘C, ⌘V, ⌘W …).
    private static func mainMenu() -> NSMenu {
        func item(_ title: String, _ action: Selector?, _ key: String, _ mods: NSEvent.ModifierFlags = .command) -> NSMenuItem {
            let i = NSMenuItem(title: title, action: action, keyEquivalent: key)
            i.keyEquivalentModifierMask = mods
            return i
        }
        let main = NSMenu()
        let appMenu = NSMenu(title: "Slyy Shot")
        appMenu.addItem(item("Quit Slyy Shot", #selector(NSApplication.terminate(_:)), "q"))
        let fileMenu = NSMenu(title: "File")
        fileMenu.addItem(item("Save", #selector(Editor.saveDocument(_:)), "s"))
        fileMenu.addItem(item("Save As…", #selector(Editor.saveDocumentAs(_:)), "s", [.command, .shift]))
        fileMenu.addItem(item("Move to Trash", #selector(Editor.deleteShot(_:)), "d"))
        fileMenu.addItem(item("Close", #selector(NSWindow.performClose(_:)), "w"))
        let editMenu = NSMenu(title: "Edit")
        editMenu.addItem(item("Undo", #selector(Editor.undoMark(_:)), "z"))
        editMenu.addItem(.separator())
        editMenu.addItem(item("Cut", #selector(NSText.cut(_:)), "x"))
        editMenu.addItem(item("Copy", #selector(NSText.copy(_:)), "c"))
        editMenu.addItem(item("Paste", #selector(NSText.paste(_:)), "v"))
        editMenu.addItem(item("Select All", #selector(NSText.selectAll(_:)), "a"))
        let imageMenu = NSMenu(title: "Image")
        imageMenu.addItem(item("Resize Image…", #selector(Editor.resizeImage(_:)), "r", [.command, .shift]))
        for sub in [appMenu, fileMenu, editMenu, imageMenu] {
            let holder = NSMenuItem(title: sub.title, action: nil, keyEquivalent: "")
            holder.submenu = sub
            main.addItem(holder)
        }
        return main
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        let cs: NSEvent.ModifierFlags = [.control, .shift]
        let shooter = self.shooter
        let updater = self.updater

        func shortcutItem(_ action: ShortcutAction, enabled: Bool = true) -> ActionItem { // shows the current (mapped) keys
            let s = Settings.shortcut(for: action)
            return ActionItem(action.title, key: s?.key ?? "", mods: s?.menuModifiers ?? [], enabled: enabled) {
                Self.perform(action, shooter)
            }
        }
        for action in ShortcutAction.allCases where action.mode != nil { menu.addItem(shortcutItem(action)) }
        menu.addItem(.separator())

        let hasLast = shooter.lastShot != nil
        menu.addItem(ActionItem("Edit Last Shot", key: "e", mods: cs, enabled: hasLast) { shooter.editLast() })
        menu.addItem(shortcutItem(.bringToFront, enabled: Editor.hasOpenEditors))
        menu.addItem(shortcutItem(.openAll))
        menu.addItem(ActionItem("Open Image in Editor…") { Editor.chooseAndOpen() })
        menu.addItem(ActionItem("Copy Last Shot", enabled: hasLast) { shooter.copyLast() })
        menu.addItem(ActionItem("Show Last Shot in Finder", enabled: hasLast) { shooter.revealLast() })
        menu.addItem(ActionItem("Open Shots Folder") { shooter.openFolder() })
        menu.addItem(ActionItem("Change Shots Folder…") { shooter.chooseFolder() })
        menu.addItem(.separator())

        let options = NSMenu()
        options.autoenablesItems = false
        options.addItem(ActionItem("Keyboard Shortcuts…") { ShortcutsWindow.show() })
        options.addItem(.separator())
        options.addItem(ActionItem("Open Editor After Capture", state: Settings.openEditor) {
            Settings.openEditor.toggle()
        })
        options.addItem(ActionItem("Copy to Clipboard", state: Settings.copyToClipboard) {
            Settings.copyToClipboard.toggle()
        })
        options.addItem(ActionItem("Play Sound", state: Settings.playSound) {
            Settings.playSound.toggle()
        })
        options.addItem(ActionItem("Launch at Login", state: SMAppService.mainApp.status == .enabled) {
            do {
                if SMAppService.mainApp.status == .enabled {
                    try SMAppService.mainApp.unregister()
                } else {
                    try SMAppService.mainApp.register()
                }
            } catch {
                Alerts.info("Launch at Login", error.localizedDescription)
            }
        })
        options.addItem(ActionItem("Check for Updates Automatically", state: Settings.autoUpdate) {
            Settings.autoUpdate.toggle()
        })
        let optionsItem = NSMenuItem(title: "Options", action: nil, keyEquivalent: "")
        optionsItem.submenu = options
        menu.addItem(optionsItem)
        menu.addItem(ActionItem("Check for Updates…") { updater.check(userInitiated: true) })
        menu.addItem(.separator())
        menu.addItem(ActionItem("Slyy Shot \(Version.current)", enabled: false) {})
        menu.addItem(ActionItem("Quit Slyy Shot", key: "q", mods: .command) { NSApp.terminate(nil) })
    }
}

/// NSMenuItem with a closure instead of target/selector plumbing.
final class ActionItem: NSMenuItem {
    private let handler: () -> Void

    init(_ title: String, key: String = "", mods: NSEvent.ModifierFlags = [],
         state on: Bool? = nil, enabled: Bool = true, handler: @escaping () -> Void) {
        self.handler = handler
        super.init(title: title, action: #selector(fire), keyEquivalent: key)
        target = self
        keyEquivalentModifierMask = mods
        isEnabled = enabled
        if let on { state = on ? .on : .off }
    }

    required init(coder: NSCoder) {
        fatalError("not used")
    }

    @objc private func fire() {
        handler()
    }
}

/// APP-01: menu bar only while no window is open. With an editor or Keyboard Shortcuts open the app is a
/// regular app, so it shows in ⌘-Tab and the Dock and people can switch back to it; the last window
/// closing makes it menu bar only again. The thumbnail and the capture overlay don't count.
@MainActor
enum DockPresence {
    static func update() {
        let policy: NSApplication.ActivationPolicy = Editor.hasOpenEditors || ShortcutsWindow.isOpen ? .regular : .accessory
        guard NSApp.activationPolicy() != policy else { return }
        NSApp.setActivationPolicy(policy)
    }
}
