import XCTest
import Security

final class NativeBrowserTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "dev.merchora.seller")
    private var hosts: [XCUIApplication] {
        [app, XCUIApplication(bundleIdentifier: "com.apple.SafariViewService"),
         XCUIApplication(bundleIdentifier: "com.apple.AuthenticationServicesUI"),
         XCUIApplication(bundleIdentifier: "com.apple.mobilesafari"),
         XCUIApplication(bundleIdentifier: "com.apple.springboard")]
    }

    override func setUpWithError() throws {
        continueAfterFailure = false
        executionTimeAllowance = 900
        XCTAssertEqual(ProcessInfo.processInfo.environment["MERCHORA_IOS_NATIVE_GATE"], "1", "Disposable native fixture required")
    }

    private func wait(_ seconds: TimeInterval = 40, _ predicate: () -> Bool) -> Bool {
        let deadline = Date().addingTimeInterval(seconds)
        while Date() < deadline {
            if predicate() { return true }
            Thread.sleep(forTimeInterval: 0.25)
        }
        return false
    }

    private func consentIfPresent() {
        for host in hosts where host.state != .notRunning {
            let alert = host.alerts.firstMatch
            if alert.exists && alert.staticTexts.matching(NSPredicate(format: "label CONTAINS[c] 'localhost'")).firstMatch.exists {
                let button = alert.buttons["Continue"]
                if button.exists { button.tap(); return }
            }
            // System-consent fallback has no web view; avoid scanning rendered provider text for it.
            if host.webViews.count > 0 { continue }
            let consent = host.staticTexts.matching(NSPredicate(format: "label CONTAINS[c] 'localhost' AND label CONTAINS[c] 'sign in'")).firstMatch
            let continueButton = host.buttons["Continue"]
            if consent.exists && continueButton.exists && continueButton.isHittable && host.webViews.count == 0 {
                continueButton.tap(); return
            }
        }
    }

    private func diagnoseBrowser() {
        print("IOS_APP_DIAGNOSTIC: signin=\(signIn.exists ? 1 : 0) enabled=\(signIn.exists && signIn.isEnabled ? 1 : 0) failed=\(text("Sign-in could not finish. Please try again.").exists ? 1 : 0) cancelled=\(text("Sign-in cancelled.").exists ? 1 : 0)")
        for (index, host) in hosts.enumerated() {
            let state = host.state.rawValue
            if host.state != .notRunning {
                print("IOS_BROWSER_DIAGNOSTIC: host=\(index) state=\(state) web=\(host.webViews.count) text=\(host.webViews.textFields.count) secure=\(host.webViews.secureTextFields.count) alerts=\(host.alerts.count)")
                if host.webViews.count > 0 {
                    let labels = host.webViews.staticTexts
                    let usernameLabel = labels.matching(NSPredicate(format: "label CONTAINS[c] 'username'")).firstMatch.exists
                    let passwordLabel = labels.matching(NSPredicate(format: "label CONTAINS[c] 'password'")).firstMatch.exists
                    let networkError = labels.matching(NSPredicate(format: "label CONTAINS[c] 'cannot open' OR label CONTAINS[c] 'can’t open' OR label CONTAINS[c] 'could not establish' OR label CONTAINS[c] 'connection was lost' OR label CONTAINS[c] 'problem repeatedly occurred' OR label CONTAINS[c] 'server stopped responding'")).firstMatch.exists
                    print("IOS_PROVIDER_DIAGNOSTIC: host=\(index) labels=\(labels.count) usernameLabel=\(usernameLabel ? 1 : 0) secureLabel=\(passwordLabel ? 1 : 0) networkError=\(networkError ? 1 : 0)")
                }
            } else {
                print("IOS_BROWSER_DIAGNOSTIC: host=\(index) state=\(state) web=0 text=0 secure=0 alerts=0")
            }
        }
    }

    private func browserField(secure: Bool) -> XCUIElement? {
        // Address the system surface directly before considering the app's remote AX mirror.
        for host in [hosts[1], app, hosts[3]] where host.state == .runningForeground {
            let field = secure ? host.webViews.secureTextFields.firstMatch : host.webViews.textFields.firstMatch
            if field.exists { return field }
        }
        return nil
    }

    private func logoutPoint() -> CGPoint? {
        let names = ["Logout", "Log out", "Log Out"]
        for host in [hosts[1], app, hosts[3]] where host.state == .runningForeground {
            let query = host.webViews.buttons.matching(NSPredicate(format: "label IN %@", names))
            let button = query.firstMatch
            guard button.exists, button.isHittable, button.isEnabled else { continue }
            let frame = button.frame
            guard !frame.isEmpty else { continue }
            let point = CGPoint(x: frame.midX, y: frame.midY)
            if app.frame.contains(point) { return point }
        }
        return nil
    }

    private var signIn: XCUIElement { app.buttons["Sign in with Merchora"] }
    private func text(_ value: String) -> XCUIElement {
        app.descendants(matching: .any).matching(NSPredicate(format: "label CONTAINS %@", value)).firstMatch
    }
    private var stores: XCUIElement { text("Your stores") }

    private func beginSignIn() {
        for _ in 0..<2 {
            XCTAssertTrue(wait { self.signIn.exists && self.signIn.isEnabled && self.signIn.isHittable })
            signIn.tap()
            if wait(15, { !self.signIn.exists || !self.signIn.isEnabled }) { return }
            // Retry only an unchanged idle button, never a completed failed/cancelled attempt.
            if text("Sign-in could not finish.").exists || text("Sign-in cancelled.").exists ||
                text("Secure storage").exists { break }
        }
        diagnoseBrowser()
        XCTFail("Sign-in action did not start")
    }

    private func resumeAfterBrowser(_ completed: () -> Bool) {
        // The app's completed UI is authoritative; Safari's remote AX process can disappear mid-query.
        let returned = wait(300) {
            if completed() { return true }
            self.callbackPromptIfPresent()
            return completed()
        }
        if !returned { diagnoseBrowser() }
        XCTAssertTrue(returned)
        XCTAssertTrue([XCUIApplication.State.runningForeground, .runningBackground, .runningBackgroundSuspended].contains(app.state), "Application must survive browser handoff")
        if app.state != .runningForeground { app.activate() }
    }

    private func callbackPromptIfPresent() {
        // Safari can vanish while XCTest resolves a button on the app's mirrored alert.
        // Inspect one snapshot, then dispatch through the surviving app, never the remote element.
        let alert = app.alerts.firstMatch
        guard alert.exists, let snapshot = try? alert.snapshot() else { return }
        var nodes = [snapshot]
        var password = false, merchora = false
        var later: CGRect?, open: CGRect?
        while let node = nodes.popLast() {
            nodes.append(contentsOf: node.children)
            if node.elementType == .staticText {
                password = password || node.label.localizedCaseInsensitiveContains("password")
                merchora = merchora || node.label.localizedCaseInsensitiveContains("Merchora")
            }
            if node.elementType == .button && node.isEnabled {
                if node.label == "Not Now" { later = node.frame }
                if node.label == "Open" { open = node.frame }
            }
        }
        print("IOS_ALERT_DIAGNOSTIC: host=0 passwordPrompt=\(password ? 1 : 0) merchoraPrompt=\(merchora ? 1 : 0) later=\(later != nil ? 1 : 0) open=\(open != nil ? 1 : 0)")
        guard let target = password ? later : (merchora ? open : nil), !target.isEmpty,
              snapshot.frame.contains(target), alert.exists else { return }
        let frame = app.frame
        guard frame.contains(target) else { return }
        app.coordinate(withNormalizedOffset: .zero).withOffset(
            CGVector(dx: target.midX - frame.minX, dy: target.midY - frame.minY)).tap()
    }

    private func focusTextArea(_ field: XCUIElement, browser: XCUIApplication) {
        let keyboard = browser.keyboards.firstMatch
        for _ in 0..<4 {
            let covered = keyboard.exists && field.frame.maxY >= keyboard.frame.minY - 64
            if field.isHittable && !covered { break }
            browser.webViews.firstMatch.swipeUp()
        }
        XCTAssertTrue(field.exists && field.isHittable)
        // Avoid password visibility controls and keyboard/accessory overlap at the field edge.
        field.coordinate(withNormalizedOffset: CGVector(dx: 0.2, dy: 0.5)).tap()
    }

    private func authenticateFixture(_ password: String, timeout: TimeInterval = 240) throws {
        print("IOS_BROWSER_PHASE: provider-login")
        var nudges = 0
        // Slow remote snapshots can exhaust the wait before two scroll gestures.
        let refreshAfter = Date().addingTimeInterval(30)
        var refreshedViewport = false
        let browser = hosts[1]
        var nextNudge = Date().addingTimeInterval(15)
        let ready = wait(timeout) {
            // Once Safari owns a web view, avoid taking five extra remote AX snapshots per poll.
            if !browser.webViews.firstMatch.exists { self.consentIfPresent() }
            let username = self.browserField(secure: false)
            let usernameReady = username != nil
            let passwordReady = self.browserField(secure: true) != nil
            if usernameReady && passwordReady && username!.isHittable { return true }
            // WebKit can retain a title-only accessibility tree after the system handoff.
            // Force a layout pass in the same authorization session before entering any text.
            if !refreshedViewport && Date() >= refreshAfter &&
                !usernameReady && !passwordReady && browser.state == .runningForeground &&
                browser.webViews.firstMatch.exists {
                refreshedViewport = true
                XCUIDevice.shared.orientation = .landscapeLeft
                XCUIDevice.shared.orientation = .portrait
                nextNudge = Date().addingTimeInterval(15)
                print("IOS_BROWSER_PHASE: provider-viewport-refresh")
                return false
            }
            if nudges < 3 && Date() >= nextNudge && browser.state == .runningForeground {
                let web = browser.webViews.firstMatch
                if web.exists && web.isHittable {
                    // A native viewport gesture exposes offscreen/lazy WebKit AX fields; it submits nothing.
                    let revealAbove = username.map { $0.frame.midY < web.frame.midY } ?? (passwordReady || nudges == 1)
                    if revealAbove { web.swipeDown() } else { web.swipeUp() }
                    nudges += 1
                    nextNudge = Date().addingTimeInterval(15)
                    print("IOS_BROWSER_PHASE: provider-form-scroll")
                }
            }
            return false
        }
        if !ready { diagnoseBrowser() }
        XCTAssertTrue(ready)
        print("IOS_BROWSER_PHASE: provider-fields-ready")
        let username = try XCTUnwrap(browserField(secure: false))
        focusTextArea(username, browser: browser)
        print("IOS_BROWSER_PHASE: provider-username-focused")
        XCTAssertTrue(browser.keyboards.firstMatch.waitForExistence(timeout: 15))
        // A visible keyboard can still belong to Safari during the WebKit handoff.
        // Target the actual field and re-query it after keyboard-driven layout changes.
        let owner = "mobile-owner"
        username.typeText(owner)
        print("IOS_BROWSER_PHASE: provider-username-entered")
        let matchesOwner = { (self.browserField(secure: false)?.value as? String) == owner }
        var usernameEntered = wait(15) { matchesOwner() }
        if !usernameEntered, let input = browserField(secure: false), input.isHittable,
           let partial = input.value as? String, partial.count < owner.count,
           partial.allSatisfy({ owner.contains($0) }) {
            // Repair one dropped keystroke sequence before touching the password.
            // Place the caret at the end and clear only bounded fixture input.
            print("IOS_BROWSER_PHASE: provider-username-refocus")
            input.coordinate(withNormalizedOffset: CGVector(dx: 0.85, dy: 0.5)).tap()
            input.typeText(String(repeating: XCUIKeyboardKey.delete.rawValue, count: partial.count) + owner)
            usernameEntered = wait(15) { matchesOwner() }
        }
        print("IOS_INPUT_DIAGNOSTIC: username=\(usernameEntered ? 1 : 0) secureField=2")
        guard usernameEntered else { return XCTFail("Fixture username was not entered") }
        let secure = try XCTUnwrap(browserField(secure: true))
        let next = browser.toolbars.buttons.matching(NSPredicate(format: "label IN %@", ["Next", "Next field"])).firstMatch
        if next.exists && next.isEnabled && next.isHittable { next.tap() }
        else { focusTextArea(secure, browser: browser) }
        print("IOS_BROWSER_PHASE: provider-password-focused")
        XCTAssertTrue(secure.exists, "Provider password field must remain secure")
        XCTAssertTrue(browser.keyboards.firstMatch.waitForExistence(timeout: 15))
        // Field-scoped typing requires focus on this secure input, rather than another browser descendant.
        secure.typeText(password)
        print("IOS_BROWSER_PHASE: provider-credentials-entered")
        let usernameMatches = matchesOwner()
        let secretValue = secure.exists ? (secure.value as? String) : nil
        let secretState = secretValue.map { $0.isEmpty || $0 == "Password" ? 0 : 1 } ?? 2
        print("IOS_INPUT_DIAGNOSTIC: username=\(usernameMatches ? 1 : 0) secureField=\(secretState)")
        guard usernameMatches else { return XCTFail("Fixture username changed before submission") }
        // Submit through the focused form field; a web button may sit behind the keyboard.
        let go = browser.keyboards.buttons["Go"]
        if go.exists && go.isHittable { go.tap() } else { secure.typeText("\n") }
        print("IOS_BROWSER_PHASE: provider-submitted")
    }

    private final class SetupResponse: @unchecked Sendable {
        private let lock = NSLock()
        private var data: Data?
        func store(_ value: Data?) { lock.lock(); defer { lock.unlock() }; data = value }
        func read() -> Data? { lock.lock(); defer { lock.unlock() }; return data }
    }

    // Trust only this job's public CA, exact localhost control host and port.
    // Chain, validity and hostname checks remain enabled; host-wide trust is untouched.
    private final class SetupTrust: NSObject, URLSessionDelegate, @unchecked Sendable {
        private let anchor: SecCertificate
        init?(_ encoded: String) {
            guard encoded.count < 8192, let data = Data(base64Encoded: encoded),
                  let certificate = SecCertificateCreateWithData(nil, data as CFData) else { return nil }
            anchor = certificate
        }
        func urlSession(_ session: URLSession, didReceive challenge: URLAuthenticationChallenge,
                        completionHandler: @escaping (URLSession.AuthChallengeDisposition, URLCredential?) -> Void) {
            guard challenge.protectionSpace.authenticationMethod == NSURLAuthenticationMethodServerTrust,
                  challenge.protectionSpace.host == "localhost", challenge.protectionSpace.port == 5544,
                  let trust = challenge.protectionSpace.serverTrust else {
                completionHandler(.cancelAuthenticationChallenge, nil); return
            }
            SecTrustSetAnchorCertificates(trust, [anchor] as CFArray)
            SecTrustSetAnchorCertificatesOnly(trust, true)
            SecTrustSetPolicies(trust, SecPolicyCreateSSL(true, "localhost" as CFString))
            guard SecTrustEvaluateWithError(trust, nil) else {
                completionHandler(.cancelAuthenticationChallenge, nil); return
            }
            completionHandler(.useCredential, URLCredential(trust: trust))
        }
    }

    private func setupStatus(_ realm: String) -> [String: Any]? {
        guard let encoded = ProcessInfo.processInfo.environment["MERCHORA_IOS_SETUP_CA"],
              let trust = SetupTrust(encoded) else { return nil }
        let session = URLSession(configuration: .ephemeral, delegate: trust, delegateQueue: nil)
        defer { session.invalidateAndCancel() }
        var request = URLRequest(url: URL(string: "https://localhost:5544/native-setup/" + realm)!)
        request.timeoutInterval = 8
        let completed = DispatchSemaphore(value: 0)
        let result = SetupResponse()
        session.dataTask(with: request) { data, response, _ in
            if (response as? HTTPURLResponse)?.statusCode == 200 { result.store(data) }
            completed.signal()
        }.resume()
        guard completed.wait(timeout: .now() + 9) == .success, let data = result.read() else { return nil }
        return (try? JSONSerialization.jsonObject(with: data)) as? [String: Any]
    }

    // XCTest owns launch/browser prompts. Flutter drives all setup widgets and reports
    // its actual framework result over a separate bounded loopback test-control channel.
    func testAssistNativeSetupBrowser() throws {
        executionTimeAllowance = 1800
        guard let password = ProcessInfo.processInfo.environment["MERCHORA_IOS_PASSWORD"], password.count >= 32 else {
            XCTFail("Missing scoped fixture credential"); return
        }
        guard let realm = ProcessInfo.processInfo.environment["MERCHORA_IOS_SETUP_REALM"],
              realm.range(of: "^merchora-ios-integration-[a-f0-9]{32}$", options: .regularExpression) != nil else {
            XCTFail("Missing disposable setup realm"); return
        }
        print("IOS_BROWSER_PHASE: setup-assist-ready")
        app.launch()
        // Trigger native accessibility while Flutter's setup fixture is still
        // establishing its baseline, before the shared widget test begins.
        // Flutter can mount the bootstrap widget after the first AX request.
        // Keep requesting semantics until the widget test starts, then leave its
        // UI alone until it explicitly hands sign-in over to the browser driver.
        // Request semantics immediately, even if the first TLS status poll stalls.
        _ = app.staticTexts["Native setup fixture preparing"].exists
        var signInRequested = false
        let observed = wait(180) {
            guard let status = self.setupStatus(realm) else {
                _ = self.app.staticTexts["Native setup fixture preparing"].exists
                return false
            }
            if status["finished"] as? Bool == true { return true }
            switch status["phase"] as? String {
            case "none":
                _ = self.app.descendants(matching: .any).count
            case "sign-in":
                signInRequested = true
                return true
            default:
                break
            }
            Thread.sleep(forTimeInterval: 0.75)
            return false
        }
        guard observed && signInRequested else {
            return XCTFail("Flutter setup stopped before the sign-in handoff")
        }
        try authenticateFixture(password)
        var target: CGPoint?
        XCTAssertTrue(wait(900) {
            if self.setupStatus(realm)?["finished"] as? Bool == true { return true }
            self.callbackPromptIfPresent()
            self.consentIfPresent()
            target = self.logoutPoint()
            return target != nil
        })
        XCTAssertFalse(setupStatus(realm)?["finished"] as? Bool == true, "Native setup failed before provider logout")
        let point = try XCTUnwrap(target)
        let frame = app.frame
        XCTAssertTrue(frame.contains(point))
        app.coordinate(withNormalizedOffset: .zero).withOffset(CGVector(dx: point.x - frame.minX, dy: point.y - frame.minY)).tap()
        XCTAssertTrue(wait(300) {
            guard let status = self.setupStatus(realm) else { return false }
            if status["finished"] as? Bool == true { return true }
            self.callbackPromptIfPresent()
            if status["providerLogoutCompleted"] as? Bool == true &&
                [.runningBackground, .runningBackgroundSuspended].contains(self.app.state) { self.app.activate() }
            return status["finished"] as? Bool == true
        })
        XCTAssertTrue(setupStatus(realm)?["passed"] as? Bool == true, "Native Flutter framework result must pass")
        print("IOS_BROWSER_PHASE: setup-assist-complete")
        app.terminate()
    }

    func testSystemBrowserPKCEStorageAndLogout() throws {
        guard let password = ProcessInfo.processInfo.environment["MERCHORA_IOS_PASSWORD"], password.count >= 32 else {
            XCTFail("Missing scoped fixture credential"); return
        }
        print("IOS_BROWSER_PHASE: launch")
        app.launch()
        XCTAssertTrue(signIn.waitForExistence(timeout: 60))
        XCTAssertTrue(wait { self.signIn.isEnabled })
        beginSignIn()
        try authenticateFixture(password)
        resumeAfterBrowser { self.stores.exists }
        let privateStores = stores.waitForExistence(timeout: 60)
        if !privateStores { diagnoseBrowser() }
        XCTAssertTrue(privateStores)
        print("IOS_BROWSER_PHASE: private-stores")
        let first = app.buttons.matching(NSPredicate(format: "label CONTAINS %@", "iOS fixture store 001")).firstMatch
        XCTAssertTrue(first.waitForExistence(timeout: 20))
        XCTAssertTrue(wait { first.isEnabled && first.isHittable })
        first.tap()
        XCTAssertTrue(text("Status: Unpublished").waitForExistence(timeout: 20))
        XCTAssertTrue(text("/ios-store-001").exists)
        print("IOS_BROWSER_PHASE: private-detail")
        app.buttons["All stores"].tap()
        print("IOS_BROWSER_PHASE: pagination")
        let more = app.buttons["Load more stores"]
        for _ in 0..<12 {
            if more.exists && more.isHittable { break }
            app.swipeUp()
        }
        XCTAssertTrue(more.exists && more.isHittable)
        XCTAssertTrue(wait { more.isEnabled })
        more.tap()
        XCTAssertTrue(wait { !more.exists })
        let last = app.buttons.matching(NSPredicate(format: "label CONTAINS %@", "iOS fixture store 021")).firstMatch
        for _ in 0..<4 {
            if last.exists && last.isHittable { break }
            app.swipeUp()
        }
        XCTAssertTrue(last.exists && last.isHittable)
        print("IOS_BROWSER_PHASE: process-restoration")
        app.terminate(); app.launch()
        XCTAssertTrue(stores.waitForExistence(timeout: 40))
        XCTAssertTrue(first.waitForExistence(timeout: 20))
        XCTAssertFalse(signIn.exists)
        print("IOS_BROWSER_PHASE: provider-logout")
        app.buttons["Sign out"].tap()
        var target: CGPoint?
        XCTAssertTrue(wait(240) {
            self.consentIfPresent()
            target = self.logoutPoint()
            return target != nil
        })
        let point = try XCTUnwrap(target)
        let appFrame = app.frame
        XCTAssertTrue(appFrame.contains(point))
        print("IOS_BROWSER_PHASE: logout-confirmation")
        // Anchor the observed button's screen point to the surviving app, not Safari's closing AX process.
        app.coordinate(withNormalizedOffset: .zero).withOffset(CGVector(dx: point.x - appFrame.minX, dy: point.y - appFrame.minY)).tap()
        print("IOS_BROWSER_PHASE: logout-submitted")
        resumeAfterBrowser { self.signIn.exists && self.signIn.isEnabled }
        print("IOS_BROWSER_PHASE: local-signout")
        XCTAssertTrue(signIn.waitForExistence(timeout: 40))
        XCTAssertTrue(wait { self.signIn.isEnabled })
        XCTAssertFalse(text("Signed out of this app. Browser sign-out did not finish.").exists)
        XCTAssertFalse(text("Secure storage could not be cleared.").exists)
        print("IOS_BROWSER_PHASE: signed-out-relaunch")
        app.terminate(); app.launch()
        XCTAssertTrue(signIn.waitForExistence(timeout: 30))
        XCTAssertTrue(wait { self.signIn.isEnabled })
        XCTAssertFalse(text("Secure storage is unavailable.").exists)
        XCTAssertFalse(stores.exists)
        print("IOS_BROWSER_PHASE: passed")
        app.terminate()
    }
}
