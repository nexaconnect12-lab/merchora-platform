import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:seller/config.dart';
import 'package:seller/main.dart';
import 'package:seller/session.dart';
import 'package:seller/seller_controller.dart';
import 'package:seller/store_api.dart';
import 'package:seller/store_settings_api.dart';

import 'android_discovery.dart';

// Only the dedicated iOS test entrypoint installs this fixed-phase observer.
Future<void> Function(String phase)? observeNativeSetupPhase;

Future<void> setupPhase(WidgetTester tester, String phase) async {
  debugPrint('MOBILE_SETUP_PHASE: $phase');
  final observer = observeNativeSetupPhase;
  if (observer != null) {
    final acknowledged = await tester.runAsync(() async {
      await observer(phase);
      return true;
    });
    check(acknowledged == true);
  }
}

void check(bool condition) {
  if (!condition) throw StateError('Native setup assertion failed');
}

Future<void> ready(WidgetTester tester, SellerController state) async {
  await tester.pump();
  await tester.runAsync(() async {
    final deadline = DateTime.now().add(
      Duration(minutes: Platform.isIOS ? 8 : 2),
    );
    while (state.busy && DateTime.now().isBefore(deadline)) {
      await Future<void>.delayed(const Duration(milliseconds: 100));
    }
    check(!state.busy);
  });
  await tester.pumpAndSettle();
}

Future<void> reveal(WidgetTester tester, Finder target) async {
  FocusManager.instance.primaryFocus?.unfocus();
  await tester.pumpAndSettle();
  for (var i = 0; i < 40 && target.hitTestable().evaluate().isEmpty; i++) {
    final below =
        tester.getCenter(target).dy >
        tester.getRect(find.byType(ListView)).center.dy;
    await tester.drag(find.byType(ListView), Offset(0, below ? -240 : 240));
    await tester.pumpAndSettle();
  }
  check(target.hitTestable().evaluate().length == 1);
}

Future<void> tap(
  WidgetTester tester,
  SellerController state,
  String label,
) async {
  final target = find.text(label);
  await reveal(tester, target);
  await tester.tap(target.hitTestable());
  await ready(tester, state);
}

Future<void> enter(WidgetTester tester, String label, String text) async {
  final target = find.widgetWithText(TextFormField, label);
  await reveal(tester, target);
  await tester.tap(target);
  await tester.pumpAndSettle();
  await tester.enterText(target, text);
  await tester.pumpAndSettle();
  check(tester.widget<TextFormField>(target).controller!.text == text);
}

Future<void> choose(WidgetTester tester, String label, String value) async {
  final target = find.widgetWithText(DropdownButtonFormField<String>, label);
  await reveal(tester, target);
  await tester.tap(target);
  await tester.pumpAndSettle();
  await tester.tap(find.text(value).last);
  await tester.pumpAndSettle();
}

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets(
    'native complete seller setup with real ownership and revision conflicts',
    (tester) async {
      await setupPhase(tester, 'start');
      final config = AppConfig.fromEnvironment()!;
      check(
        Platform.isIOS
            ? RegExp(
                    r'^https://localhost:8443/realms/merchora-ios-integration-[a-f0-9]{32}$',
                  ).hasMatch(config.issuer.toString()) &&
                  config.api.toString() == 'https://localhost:5443'
            : RegExp(
                r'^http://localhost:8080/realms/merchora-integration-[a-f0-9]+$',
              ).hasMatch(config.issuer.toString()),
      );
      const foreignTenant = String.fromEnvironment(
        'MERCHORA_SETUP_FOREIGN_TENANT',
      );
      const foreignStore = String.fromEnvironment(
        'MERCHORA_SETUP_FOREIGN_STORE',
      );
      final guid = RegExp(r'^[a-f0-9]{8}-([a-f0-9]{4}-){3}[a-f0-9]{12}$');
      check(guid.hasMatch(foreignTenant) && guid.hasMatch(foreignStore));
      if (Platform.isAndroid) {
        await tester.runAsync(() => waitForAndroidIssuer(config.issuer));
      }
      const vault = PlatformSessionVault();
      await tester.runAsync(vault.clear);
      SellerController create() => SellerController(
        config,
        Platform.isAndroid
            ? AndroidFixtureIdentity(NativeIdentityProvider(config))
            : NativeIdentityProvider(config),
        vault,
        StoreApi(config, NativeJsonTransport()),
      );
      var state = create();
      await tester.pumpWidget(SellerApp(controller: state));
      await ready(tester, state);
      await setupPhase(tester, 'sign-in');
      await tap(tester, state, 'Sign in with Merchora');
      check(
        state.signedIn &&
            state.message == null &&
            state.stores.isEmpty &&
            state.summary!.total == 0,
      );
      await tap(tester, state, 'Account and seller setup');
      check(state.accountProfile == null && state.sellerProfile == null);
      await setupPhase(tester, 'account');
      await tap(tester, state, 'Create account profile');
      check(state.accountProfile != null && state.sellerProfile == null);
      await setupPhase(tester, 'business');
      await enter(tester, 'Business name', 'Native setup business');
      await tap(tester, state, 'Create seller business');
      check(state.sellerProfile!.verificationStatus == 'PendingVerification');
      await tap(tester, state, 'Refresh setup');
      check(state.sellerProfile!.businessName == 'Native setup business');
      await setupPhase(tester, 'slug-conflict');
      await tap(tester, state, 'Create private store');
      check(state.createdStore == null && !state.storeCreationNeedsReview);
      await enter(tester, 'Store name', 'Native setup store');
      await enter(tester, 'Store slug', 'native-taken');
      await tap(tester, state, 'Create private store');
      check(state.createdStore == null && state.storeCreationNeedsReview);
      check(
        tester
                .widget<TextFormField>(
                  find.widgetWithText(TextFormField, 'Store name'),
                )
                .controller!
                .text ==
            'Native setup store',
      );
      await tap(tester, state, 'Review stores and ownership');
      check(state.stores.isEmpty);
      await setupPhase(tester, 'store');
      await enter(tester, 'Store slug', 'native-setup-store');
      await tap(tester, state, 'Create private store');
      final reason = state.message == null
          ? 0
          : state.message!.startsWith('This slug')
          ? 1
          : state.message!.startsWith('Check the store')
          ? 2
          : state.message!.startsWith('Store creation is unavailable')
          ? 3
          : state.message!.startsWith('The result is uncertain')
          ? 4
          : state.message!.startsWith('Your session ended')
          ? 5
          : 6;
      bool matches(String label, String value) {
        final field = find.widgetWithText(TextFormField, label);
        return field.evaluate().length == 1 &&
            tester.widget<TextFormField>(field).controller!.text == value;
      }

      debugPrint(
        'MOBILE_SETUP_STORE_RESULT: signedIn=${state.signedIn ? 1 : 0} ready=${state.setupReady ? 1 : 0} review=${state.storeCreationNeedsReview ? 1 : 0} receipt=${state.createdStore != null ? 1 : 0} name=${matches("Store name", "Native setup store") ? 1 : 0} slug=${matches("Store slug", "native-setup-store") ? 1 : 0} message=$reason',
      );
      check(
        state.createdStore!.publicationStatus == 'Unpublished' &&
            state.stores.length == 1,
      );
      final owned = state.createdStore!;
      await tap(tester, state, 'Back to stores');
      await tap(tester, state, 'Native setup store');
      // A second real client uses this generated identity's securely stored token only in memory.
      // It is not a bypass, fake service, or credential compiled into the app.
      final session = await tester.runAsync(
        () async =>
            decodeSession((await vault.read())!, config, DateTime.now()),
      );
      check(session != null);
      final transport = NativeJsonTransport();
      await setupPhase(tester, 'isolation');
      await tester.runAsync(() async {
        try {
          await transport.get(
            config.api.replace(
              path:
                  '/api/tenants/$foreignTenant/stores/$foreignStore/configuration',
            ),
            session!.accessToken,
          );
          check(false);
        } on ApiFailure catch (error) {
          check(error.status == 404);
        }
        try {
          await StoreApi(config, transport).create(
            session!.accessToken,
            tenantId: foreignTenant,
            name: 'Denied fixture',
            slug: 'native-foreign-denied',
          );
          check(false);
        } on ApiFailure catch (error) {
          check(error.status == 403);
        }
      });
      await setupPhase(tester, 'settings');
      await tap(tester, state, 'Edit private settings');
      check(state.settingsSnapshot!.revision == 0);
      await enter(tester, 'Description', 'Native initial description');
      await choose(tester, 'Business country', 'SG');
      await choose(tester, 'Default currency', 'SGD');
      await choose(tester, 'Preferred language', 'en');
      await enter(tester, 'Delivery policy', 'Native initial policy');
      await enter(tester, 'Return policy', 'Native return policy');
      await tap(tester, state, 'Save private settings');
      check(state.settingsSaved && state.settingsSnapshot!.revision == 1);
      await setupPhase(tester, 'settings-conflict');
      await enter(tester, 'Delivery policy', 'Native draft policy');
      await enter(tester, 'Return policy', '');
      await tester.runAsync(() async {
        final api = StoreSettingsApi(config, transport);
        final current = await api.read(session!.accessToken, owned);
        await api.replace(
          session.accessToken,
          owned,
          current.revision,
          SettingsValues({
            ...current.values.fields,
            'deliveryPolicy': 'Native concurrent policy',
          }),
        );
      });
      await tap(tester, state, 'Save private settings');
      check(state.settingsNeedsReview && state.settingsSnapshot!.revision == 1);
      await tap(tester, state, 'Load current settings');
      check(state.latestSettings!.revision == 2);
      check(
        tester
                .widget<TextFormField>(
                  find.widgetWithText(TextFormField, 'Delivery policy'),
                )
                .controller!
                .text ==
            'Native draft policy',
      );
      await tap(tester, state, 'Keep my edits using current revision');
      check(!state.settingsSaved && state.settingsSnapshot!.revision == 2);
      await tap(tester, state, 'Save private settings');
      check(
        state.settingsSnapshot!.revision == 3 &&
            state.settingsSnapshot!.values.fields['deliveryPolicy'] ==
                'Native draft policy',
      );
      await tap(tester, state, 'Back to store — discard unsaved edits');
      check(
        state.settingsSnapshot == null &&
            find.textContaining('Native draft policy').evaluate().isEmpty,
      );
      await setupPhase(tester, 'secure-restore');
      await tester.pumpWidget(const SizedBox());
      state = create();
      await tester.pumpWidget(SellerApp(controller: state));
      await ready(tester, state);
      check(
        state.signedIn &&
            state.stores.length == 1 &&
            state.stores.single.id == owned.id,
      );
      await tap(tester, state, 'Native setup store');
      await tap(tester, state, 'Edit private settings');
      check(
        state.settingsSnapshot!.revision == 3 &&
            state.settingsSnapshot!.values.fields['deliveryPolicy'] ==
                'Native draft policy',
      );
      await setupPhase(tester, 'provider-logout');
      await tap(tester, state, 'Sign out');
      check(
        !state.signedIn &&
            state.settingsSnapshot == null &&
            state.message == null,
      );
      check((await tester.runAsync(vault.read)) == null);
      await setupPhase(tester, 'signed-out-relaunch');
      await tester.pumpWidget(const SizedBox());
      state = create();
      await tester.pumpWidget(SellerApp(controller: state));
      await ready(tester, state);
      check(
        !state.signedIn &&
            state.stores.isEmpty &&
            state.settingsSnapshot == null,
      );
      await tester.pumpWidget(const SizedBox());
      await setupPhase(tester, 'complete');
    },
    timeout: Timeout(Duration(minutes: Platform.isIOS ? 25 : 15)),
  );
}
