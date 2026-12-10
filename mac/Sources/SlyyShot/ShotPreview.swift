import AppKit

/// Floating thumbnail shown after a capture (bottom right of the screen with
/// the mouse): Edit / Copy / Show in Finder / close. Disappears after a few
/// seconds unless the mouse is over it. Clicking the image also opens the editor.
@MainActor
final class ShotPreview: NSObject {
    private static var current: ShotPreview?

    static func show(_ url: URL) {
        current?.close()
        guard let image = NSImage(contentsOf: url) else { return }
        let preview = ShotPreview(url: url, image: image)
        current = preview
        preview.present()
    }

    private let url: URL
    private let panel: NSPanel
    private var timer: Timer?

    private let copyButton: BrandButton

    private init(url: URL, image: NSImage) {
        self.url = url
        // PRE-07: one ink panel on Mac and Win; header (mark, file name, close), image, actions + pixel size.
        let pad: CGFloat = 12
        let width: CGFloat = 272
        let maxW = width - 2 * pad
        let maxH: CGFloat = 150
        let scale = min(maxW / max(image.size.width, 1), maxH / max(image.size.height, 1), 1)
        let thumb = NSSize(width: max(140, image.size.width * scale), height: max(60, image.size.height * scale))
        let header: CGFloat = 24
        let footer: CGFloat = 32
        let gap: CGFloat = 10
        let size = NSSize(width: width, height: pad + header + gap + thumb.height + gap + footer + pad)
        copyButton = BrandButton("Copy", style: .link, target: nil, action: nil)

        panel = NSPanel(contentRect: NSRect(origin: .zero, size: size),
                        styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        super.init()
        panel.isReleasedWhenClosed = false
        panel.level = .floating
        panel.isFloatingPanel = true
        panel.becomesKeyOnlyIfNeeded = true
        panel.hidesOnDeactivate = false
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = true
        panel.appearance = NSAppearance(named: .darkAqua) // ink panel in light and dark mode

        let background = NSView(frame: NSRect(origin: .zero, size: size))
        background.wantsLayer = true
        background.layer?.backgroundColor = Brand.ink.cgColor
        background.layer?.cornerRadius = 12 // OS radius kept
        background.layer?.masksToBounds = true

        // Header: blue dot, file name in mono, close at the right edge (fixed frames: a stack view shrinks to fit).
        let headerY = size.height - pad - header
        let dot = BrandDot(diameter: 8)
        dot.translatesAutoresizingMaskIntoConstraints = true
        dot.frame = NSRect(x: pad, y: headerY + (header - 8) / 2, width: 8, height: 8)
        let close = ToolButton(symbol: "xmark", label: "Close", side: 24, target: self, action: #selector(closeClicked))
        close.frame = NSRect(x: width - pad - 24, y: headerY, width: 24, height: 24)
        let name = Brand.monoLabel(url.lastPathComponent, color: Brand.onInk)
        let nameHeight = name.intrinsicContentSize.height
        name.frame = NSRect(x: pad + 16, y: headerY + (header - nameHeight) / 2, width: width - 2 * pad - 16 - 32, height: nameHeight)
        for v in [dot, name, close] as [NSView] { background.addSubview(v) }

        let imageButton = NSButton(frame: NSRect(x: (width - thumb.width) / 2, y: pad + footer + gap,
                                                 width: thumb.width, height: thumb.height))
        imageButton.image = image
        imageButton.imageScaling = .scaleProportionallyUpOrDown
        imageButton.isBordered = false
        imageButton.title = ""
        imageButton.target = self
        imageButton.action = #selector(edit)
        imageButton.toolTip = "Edit"
        background.addSubview(imageButton)

        let edit = BrandButton("Edit", style: .primary, target: self, action: #selector(edit))
        edit.keyEquivalent = "\r"
        copyButton.target = self
        copyButton.action = #selector(copyImage)
        copyButton.linkColor = Brand.white
        let reveal = BrandButton("Show", style: .link, target: self, action: #selector(reveal))
        reveal.linkColor = Brand.white
        reveal.toolTip = "Show in Finder"
        let px = image.representations.first.map { "\($0.pixelsWide) × \($0.pixelsHigh)" } ?? ""
        let pixels = Brand.monoLabel(px, size: 10, color: Brand.onInkMuted)
        let spacer = NSView()
        spacer.setContentHuggingPriority(.defaultLow, for: .horizontal)
        let row = NSStackView(views: [edit, copyButton, reveal, spacer, pixels])
        row.orientation = .horizontal
        row.spacing = 14
        row.distribution = .fill
        row.frame = NSRect(x: pad, y: pad, width: width - 2 * pad, height: footer)
        background.addSubview(row)

        panel.contentView = background
    }

    private func present() {
        let mouse = NSEvent.mouseLocation
        let screen = NSScreen.screens.first(where: { NSMouseInRect(mouse, $0.frame, false) }) ?? NSScreen.main
        let visible = screen?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
        let size = panel.frame.size
        panel.setFrameOrigin(NSPoint(x: visible.maxX - size.width - 16, y: visible.minY + 16))
        panel.alphaValue = 0
        panel.orderFrontRegardless()
        NSAnimationContext.runAnimationGroup { ctx in
            ctx.duration = 0.15
            panel.animator().alphaValue = 1
        }
        scheduleDismiss(after: 8)
    }

    private func scheduleDismiss(after seconds: TimeInterval) {
        timer?.invalidate()
        timer = Timer.scheduledTimer(withTimeInterval: seconds, repeats: false) { [weak self] _ in
            DispatchQueue.main.async { self?.dismissIfIdle() }
        }
    }

    private func dismissIfIdle() {
        if NSMouseInRect(NSEvent.mouseLocation, panel.frame, false) {
            scheduleDismiss(after: 2)
        } else {
            close()
        }
    }

    private func close() {
        timer?.invalidate()
        timer = nil
        panel.orderOut(nil)
        if ShotPreview.current === self { ShotPreview.current = nil }
    }

    @objc private func edit() {
        close()
        Editor.open(url)
    }

    @objc private func copyImage() {
        Clipboard.copy(url)
        Clipboard.playCopySound()
        copyButton.title = "✓ Copied" // PRE-05: visible state for its 3 s, not only the sound
        scheduleDismiss(after: 3)
    }

    @objc private func reveal() {
        close()
        NSWorkspace.shared.activateFileViewerSelecting([url])
    }

    @objc private func closeClicked() {
        close()
    }
}
