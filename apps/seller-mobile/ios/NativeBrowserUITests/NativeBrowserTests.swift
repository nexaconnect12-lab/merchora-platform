import XCTest

final class NativeBrowserTests: XCTestCase {
    private let app = XCUIApplication(bundleIdentifier: "dev.merchora.seller")
    private var hosts: [XCUIApplication] {
        [app, XCUIApplication(bundleIdentifier: "com.apple.SafariViewService"),
         XCUIApplication(bundleIdentifier: "com.apple.mobilesafari"),
         XCUIApplication(bundleIdentifier: "com.apple.springboard")]
    }

    override func setUpWithError() throws {
        continueAfterFailure = false
        executionTimeAllowance = 420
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
        }
    }

    private func browserField(secure: Bool) -> XCUIElement? {
        for host in hosts where host.state != .notRunning {
            let view = host.webViews.firstMatch
            let field = secure ? view.secureTextFields.firstMatch : view.textFields.firstMatch
            if field.exists && field.isHittable { return field }
        }
        return nil
    }

    private func browserButton(_ names: [String]) -> XCUIElement? {
        for host in hosts where host.state != .notRunning {
            let query = host.webViews.buttons.matching(NSPredicate(format: "label IN %@", names))
            let button = query.firstMatch
            if button.exists && button.isHittable { return button }
        }
        return nil
    }

    private var signIn: XCUIElement { app.buttons["Sign in with Merchora"] }
    private var stores: XCUIElement { app.staticTexts["Your stores"] }

    func testSystemBrowserPKCEStorageAndLogout() throws {
        guard let password = ProcessInfo.processInfo.environment["MERCHORA_IOS_PASSWORD"], password.count >= 32 else {
            XCTFail("Missing scoped fixture credential"); return
        }
        print("IOS_BROWSER_PHASE: launch")
        app.launch()
        XCTAssertTrue(signIn.waitForExistence(timeout: 60))
        XCTAssertTrue(wait { self.signIn.isEnabled })
        signIn.tap()
        print("IOS_BROWSER_PHASE: provider-login")
        XCTAssertTrue(wait(90) { self.consentIfPresent(); return self.browserField(secure: false) != nil && self.browserField(secure: true) != nil })
        let username = try XCTUnwrap(browserField(secure: false))
        username.tap(); username.typeText("mobile-owner")
        let secure = try XCTUnwrap(browserField(secure: true))
        secure.tap(); secure.typeText(password)
        let login = try XCTUnwrap(browserButton(["Sign In", "Sign in", "Log In", "Log in"]))
        login.tap()
        XCTAssertTrue(stores.waitForExistence(timeout: 60))
        print("IOS_BROWSER_PHASE: private-stores")
        let first = app.descendants(matching: .any).matching(NSPredicate(format: "label BEGINSWITH %@", "iOS fixture store 001")).firstMatch
        XCTAssertTrue(first.waitForExistence(timeout: 20))
        first.tap()
        XCTAssertTrue(app.staticTexts["Status: Unpublished"].waitForExistence(timeout: 20))
        app.buttons["All stores"].tap()
        let more = app.buttons["Load more stores"]
        for _ in 0..<12 {
            if more.exists && more.isHittable { break }
            app.swipeUp()
        }
        XCTAssertTrue(more.exists && more.isHittable)
        more.tap()
        XCTAssertTrue(wait { !more.exists })
        print("IOS_BROWSER_PHASE: process-restoration")
        app.terminate(); app.launch()
        XCTAssertTrue(stores.waitForExistence(timeout: 40))
        XCTAssertTrue(first.waitForExistence(timeout: 20))
        XCTAssertFalse(signIn.exists)
        print("IOS_BROWSER_PHASE: provider-logout")
        app.buttons["Sign out"].tap()
        XCTAssertTrue(wait(60) { self.consentIfPresent(); return self.browserButton(["Log out", "Log Out"]) != nil })
        try XCTUnwrap(browserButton(["Log out", "Log Out"])).tap()
        XCTAssertTrue(signIn.waitForExistence(timeout: 40))
        XCTAssertTrue(wait { self.signIn.isEnabled })
        XCTAssertFalse(app.staticTexts["Signed out of this app. Browser sign-out did not finish."].exists)
        app.terminate(); app.launch()
        XCTAssertTrue(signIn.waitForExistence(timeout: 30))
        XCTAssertFalse(stores.exists)
        print("IOS_BROWSER_PHASE: passed")
        app.terminate()
    }
}
