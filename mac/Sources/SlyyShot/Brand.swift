import AppKit

/// Slyy CI in the app (spec 007, ED-34, PRE-07, SC-16): tokens from slyy.ai tokens.css, OS fonts only
/// (SF Pro for labels, SF Mono for machine facts: file names, px sizes, shortcuts), no bundled fonts.
/// Blue only for action and selection; square controls; windows keep the OS corner radius.
/// Win twin: win/src/SlyyShot/Brand.cs (same values).
enum Brand {
    static let accent = hex(0x2B3BFF)      // action, selection, focus, recording
    static let accentPressed = hex(0x1F2ED0)
    static let ink = hex(0x0A0A0A)         // thumbnail panel, status line, backdrop tint
    static let paper = hex(0xF4F4F2)
    static let text = hex(0x3D3D3D)
    static let muted = hex(0x5C5C5C)       // secondary text on white, 6.7:1
    static let rule = hex(0xE2E2E2)
    static let onInk = hex(0xD4D4D4)       // text on ink, 13.4:1
    static let onInkMuted = hex(0xA3A3A3)  // secondary text on ink, 7.8:1
    static let error = hex(0xC0261B)       // error frame + line, 5.9:1 on white

    /// Toolbar and window surfaces: white / ink text in light mode, near-black / white in dark mode.
    static let surface = NSColor(name: nil) { $0.isDark ? hex(0x1C1C1E) : .white }
    static let onSurface = NSColor(name: nil) { onSurfaceText($0) }
    static let onSurfaceMuted = NSColor(name: nil) { onSurfaceMutedText($0) }
    static let surfaceRule = NSColor(name: nil) { $0.isDark ? hex(0x3A3A3C) : rule }

    static func hex(_ v: Int) -> NSColor {
        NSColor(srgbRed: CGFloat(v >> 16) / 255, green: CGFloat(v >> 8 & 0xFF) / 255, blue: CGFloat(v & 0xFF) / 255, alpha: 1)
    }

    /// Text colours, picked for the view's appearance as plain sRGB colours: text attributes (NSAttributedString)
    /// get no dynamic NSColor(name:dynamicProvider:). (2.7.1 suspected them for the CoreText crash; the cause
    /// was the font, see `font` below. Plain colours stay: simpler than converting a dynamic one.)
    static let white = hex(0xFFFFFF)
    static func onSurfaceText(_ a: NSAppearance) -> NSColor { a.isDark ? white : ink }
    static func onSurfaceMutedText(_ a: NSAppearance) -> NSColor { a.isDark ? onInkMuted : muted }

    // Fonts are made once per kind, size and weight and then reused (every font in the app comes from here).
    // A font made fresh inside draw(_:) crashed CoreText now and then: "-[__NSPlaceholderDictionary
    // initWithObjects:forKeys:count:]: attempt to insert nil object" in NSAttributedString.size(), ToolButton key
    // letters, 2.7.0 and 2.9.0 (macOS 26.3). Reproduced with many redraws while switching light / dark mode:
    // fresh font 5 of 6 runs crashed, kept font 0 of 4; the text colour made no difference.
    static func ui(_ size: CGFloat, _ weight: NSFont.Weight = .regular) -> NSFont {
        font("ui", size, weight) { .systemFont(ofSize: size, weight: weight) }
    }
    static func mono(_ size: CGFloat, _ weight: NSFont.Weight = .regular) -> NSFont {
        font("mono", size, weight) { .monospacedSystemFont(ofSize: size, weight: weight) }
    }
    /// Text marks and the text field (ED-15).
    static func bold(_ size: CGFloat) -> NSFont { font("bold", size, .bold) { .boldSystemFont(ofSize: size) } }
    /// Number badges (ED-16).
    static func monoDigits(_ size: CGFloat, _ weight: NSFont.Weight) -> NSFont {
        font("digits", size, weight) { .monospacedDigitSystemFont(ofSize: size, weight: weight) }
    }
    /// Window title (rename hit area).
    static var titleBar: NSFont { font("title", 0, .regular) { .titleBarFont(ofSize: 0) } }

    private static let fontLock = NSLock()
    private static var fonts: [String: NSFont] = [:]
    private static func font(_ kind: String, _ size: CGFloat, _ weight: NSFont.Weight, make: () -> NSFont) -> NSFont {
        let key = "\(kind) \(size) \(weight.rawValue)"
        fontLock.lock(); defer { fontLock.unlock() }
        if let f = fonts[key] { return f }
        if fonts.count > 512 { fonts.removeAll() } // zoom and mark scale make many sizes; keep the cache small
        let f = make()
        fonts[key] = f
        return f
    }

    /// Label in SF Mono (file names, sizes, shortcuts).
    static func monoLabel(_ s: String, size: CGFloat = 11, color: NSColor) -> NSTextField {
        let l = NSTextField(labelWithString: s)
        l.font = mono(size)
        l.textColor = color
        l.lineBreakMode = .byTruncatingMiddle
        return l
    }
}

extension NSAppearance {
    var isDark: Bool { bestMatch(from: [.darkAqua, .aqua]) == .darkAqua }
}

/// The Slyy mark: a small blue dot (thumbnail header).
final class BrandDot: NSView {
    init(diameter: CGFloat = 8) {
        super.init(frame: NSRect(x: 0, y: 0, width: diameter, height: diameter))
        translatesAutoresizingMaskIntoConstraints = false
        widthAnchor.constraint(equalToConstant: diameter).isActive = true
        heightAnchor.constraint(equalToConstant: diameter).isActive = true
    }
    required init?(coder: NSCoder) { fatalError("not used") }
    override func draw(_ dirtyRect: NSRect) {
        Brand.accent.setFill()
        NSBezierPath(ovalIn: bounds).fill()
    }
}

/// Square text button: `.primary` = filled blue (the one main action), `.link` = text with a 2 px underline.
final class BrandButton: NSButton {
    enum Style { case primary, link }
    let style: Style
    /// Underline / text colour of a link button: nil = on-surface text for the appearance (ink on white, white
    /// in dark mode); the thumbnail sets white. Must be a plain colour (see Brand.onSurfaceText).
    var linkColor: NSColor? { didSet { restyle() } }

    init(_ title: String, style: Style, target: AnyObject?, action: Selector?) {
        self.style = style
        super.init(frame: .zero)
        self.title = title
        self.target = target
        self.action = action
        isBordered = false
        setButtonType(.momentaryChange)
        focusRingType = .default
        restyle()
    }
    required init?(coder: NSCoder) { fatalError("not used") }

    override var title: String { didSet { restyle() } }

    override func viewDidChangeEffectiveAppearance() {
        super.viewDidChangeEffectiveAppearance()
        restyle()
    }

    private func restyle() {
        let color = style == .link ? linkColor ?? Brand.onSurfaceText(effectiveAppearance) : Brand.white
        var attrs: [NSAttributedString.Key: Any] = [.font: Brand.ui(13, .semibold), .foregroundColor: color]
        if style == .link { attrs[.underlineStyle] = NSUnderlineStyle.thick.rawValue; attrs[.underlineColor] = color }
        attributedTitle = NSAttributedString(string: title, attributes: attrs)
        needsDisplay = true
    }

    override var intrinsicContentSize: NSSize {
        let s = attributedTitle.size()
        return style == .primary ? NSSize(width: ceil(s.width) + 28, height: 32) : NSSize(width: ceil(s.width) + 2, height: 24)
    }

    override func draw(_ dirtyRect: NSRect) {
        if style == .primary {
            (isHighlighted ? Brand.accentPressed : Brand.accent).setFill()
            bounds.fill() // square, like slyy.ai buttons
        }
        let s = attributedTitle.size()
        attributedTitle.draw(at: NSPoint(x: (bounds.width - s.width) / 2, y: (bounds.height - s.height) / 2))
    }
}

/// Toolbar icon button, 36–40 px square: SF Symbol, optional key letter bottom right in mono.
/// Selected = blue square with white icon (ED-34).
final class ToolButton: NSButton {
    private let symbol: NSImage?
    private let key: String?
    private let side: CGFloat
    var isOn = false { didSet { needsDisplay = true; setAccessibilityValue(isOn ? "selected" : nil) } }

    init(symbol: String, label: String, key: String? = nil, side: CGFloat = 40, target: AnyObject?, action: Selector?) {
        self.symbol = NSImage(systemSymbolName: symbol, accessibilityDescription: label)?
            .withSymbolConfiguration(.init(pointSize: side < 30 ? 10 : 15, weight: .regular))
        self.key = key
        self.side = side
        super.init(frame: NSRect(x: 0, y: 0, width: side, height: side))
        self.target = target
        self.action = action
        title = ""
        isBordered = false
        toolTip = label
        setAccessibilityLabel(label)
    }
    required init?(coder: NSCoder) { fatalError("not used") }

    override var intrinsicContentSize: NSSize { NSSize(width: side, height: side) }

    override func draw(_ dirtyRect: NSRect) {
        let fg: NSColor
        if isOn {
            Brand.accent.setFill(); bounds.fill(); fg = .white
        } else {
            if isHighlighted { Brand.surfaceRule.setFill(); bounds.fill() }
            fg = Brand.onSurface
        }
        if let symbol {
            let tinted = NSImage(size: symbol.size, flipped: false) { r in
                symbol.draw(in: r)
                fg.set()
                r.fill(using: .sourceAtop)
                return true
            }
            let s = symbol.size
            tinted.draw(in: NSRect(x: (bounds.width - s.width) / 2, y: (bounds.height - s.height) / 2, width: s.width, height: s.height))
        }
        if let key {
            let attrs: [NSAttributedString.Key: Any] = [.font: Brand.mono(8, .medium), .foregroundColor: isOn ? Brand.white : Brand.onSurfaceMutedText(effectiveAppearance)]
            let k = NSAttributedString(string: key.uppercased(), attributes: attrs)
            let s = k.size()
            k.draw(at: NSPoint(x: bounds.width - s.width - 3, y: isFlipped ? bounds.height - s.height - 1 : 1))
        }
    }
}

/// Line-width choice (Thin / Medium / Thick) as three square buttons; selected = ink with a white bar.
final class WidthPicker: NSView {
    private(set) var selected = 1
    var onChange: ((Int) -> Void)?
    private var buttons: [NSButton] = []

    init() {
        super.init(frame: .zero)
        translatesAutoresizingMaskIntoConstraints = false
        let stack = NSStackView()
        stack.spacing = 0
        stack.translatesAutoresizingMaskIntoConstraints = false
        for (i, name) in ["Thin", "Medium", "Thick"].enumerated() {
            let b = WidthButton(index: i)
            b.target = self
            b.action = #selector(clicked(_:))
            b.toolTip = "\(name) line / text and number size"
            b.setAccessibilityLabel(name)
            buttons.append(b)
            stack.addArrangedSubview(b)
        }
        addSubview(stack)
        wantsLayer = true
        layer?.borderWidth = 1
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: leadingAnchor, constant: 1),
            stack.trailingAnchor.constraint(equalTo: trailingAnchor, constant: -1),
            stack.topAnchor.constraint(equalTo: topAnchor, constant: 1),
            stack.bottomAnchor.constraint(equalTo: bottomAnchor, constant: -1),
        ])
        select(1)
    }
    required init?(coder: NSCoder) { fatalError("not used") }

    override func updateLayer() { layer?.borderColor = Brand.surfaceRule.cgColor }
    override var wantsUpdateLayer: Bool { true }

    func select(_ i: Int) {
        selected = i
        for (j, b) in buttons.enumerated() { (b as? WidthButton)?.isOn = i == j }
    }

    @objc private func clicked(_ sender: NSButton) {
        guard let i = buttons.firstIndex(of: sender) else { return }
        select(i)
        onChange?(i)
    }

    private final class WidthButton: NSButton {
        let index: Int
        var isOn = false { didSet { needsDisplay = true } }
        init(index: Int) {
            self.index = index
            super.init(frame: NSRect(x: 0, y: 0, width: 34, height: 30))
            title = ""
            isBordered = false
        }
        required init?(coder: NSCoder) { fatalError("not used") }
        override var intrinsicContentSize: NSSize { NSSize(width: 34, height: 30) }
        override func draw(_ dirtyRect: NSRect) {
            if isOn { Brand.onSurface.setFill(); bounds.fill() }
            let h = CGFloat([2, 4, 7][index])
            (isOn ? Brand.surface : Brand.onSurface).setFill()
            NSRect(x: (bounds.width - 18) / 2, y: (bounds.height - h) / 2, width: 18, height: h).fill()
        }
    }
}
