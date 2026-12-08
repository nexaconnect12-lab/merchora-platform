import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:seller/main.dart';
import 'package:seller/config.dart';
import 'package:seller/session.dart';
import 'package:seller/seller_controller.dart';
import 'package:seller/store_api.dart';
import 'package:flutter/widgets.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets(
    'native PKCE callback, private discovery, secure restore and logout',
    (tester) async {
      debugPrint('MOBILE_NATIVE_PHASE: start');
      final config = AppConfig.fromEnvironment()!;
      const vault = PlatformSessionVault();
      await vault.clear();
      SellerController create() => SellerController(
        config,
        NativeIdentityProvider(config),
        vault,
        StoreApi(config, NativeJsonTransport()),
      );
      var state = create();
      await tester.pumpWidget(SellerApp(controller: state));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Sign in with Merchora'));
      debugPrint('MOBILE_NATIVE_PHASE: sign-in');
      // runAsync lets the external Chrome driver complete the native browser flow.
      await tester.runAsync(() async {
        final deadline = DateTime.now().add(const Duration(minutes: 2));
        while ((!state.signedIn || state.busy) &&
            DateTime.now().isBefore(deadline)) {
          await Future<void>.delayed(const Duration(milliseconds: 250));
        }
      });
      await tester.pumpAndSettle();
      expect(state.signedIn, isTrue);
      debugPrint('MOBILE_NATIVE_PHASE: discovery');
      expect(state.message, isNull);
      expect(state.stores.length, 20);
      expect(state.summary!.total, 21);
      final store = state.stores.first;
      await tester.runAsync(() => state.open(store));
      await tester.pumpAndSettle();
      expect(state.selected!.id, store.id);
      expect(state.selected!.publicationStatus, 'Unpublished');
      state.closeDetail();
      debugPrint('MOBILE_NATIVE_PHASE: pagination');
      await tester.runAsync(state.loadMore);
      await tester.pumpAndSettle();
      expect(state.stores.length, 21);
      expect(state.next, isNull);
      // Destroy the controller and restore through the real Android secure-storage plugin.
      await tester.pumpWidget(const SizedBox());
      debugPrint('MOBILE_NATIVE_PHASE: secure-restore');
      state = create();
      await tester.pumpWidget(SellerApp(controller: state));
      await tester.runAsync(() async {
        final deadline = DateTime.now().add(const Duration(minutes: 1));
        while (state.busy && DateTime.now().isBefore(deadline)) {
          await Future<void>.delayed(const Duration(milliseconds: 100));
        }
      });
      await tester.pumpAndSettle();
      expect(state.signedIn, isTrue);
      expect(state.stores.length, 20);
      debugPrint('MOBILE_NATIVE_PHASE: provider-logout');
      await tester.runAsync(
        () => state.signOut().timeout(const Duration(minutes: 2)),
      );
      await tester.pumpAndSettle();
      expect(state.signedIn, isFalse);
      expect(state.stores, isEmpty);
      expect(await vault.read(), isNull);
      expect(state.message, isNull);
      await tester.pumpWidget(const SizedBox());
    },
  );
}
