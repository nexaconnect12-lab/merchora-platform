import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:seller/main.dart';
import 'package:seller/config.dart';
import 'package:seller/session.dart';
import 'package:seller/seller_controller.dart';
import 'package:seller/store_api.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter/services.dart';

class _CheckedIdentity implements IdentityProvider {
  final NativeIdentityProvider native;
  String phase = 'waiting';
  _CheckedIdentity(AppConfig config) : native = NativeIdentityProvider(config);
  @override
  Future<Session?> signIn() async {
    try {
      Session? result;
      try {
        result = await native.signIn();
      } on PlatformException catch (error) {
        // AppAuth reports discovery failure before opening the authorization
        // page. Never retry a callback, token exchange or cancellation.
        if (error.code != 'discovery_failed') rethrow;
        await Future<void>.delayed(const Duration(seconds: 1));
        result = await native.signIn();
      }
      phase = result == null ? 'cancelled' : 'token-returned';
      return result;
    } on PlatformException catch (error) {
      const allowed = {
        'discovery_failed',
        'authorize_and_exchange_code_failed',
        'authorize_failed',
        'token_failed',
        'no_browser_available',
        'null_intent',
        'null_activity',
      };
      phase = allowed.contains(error.code) ? error.code : 'platform-failure';
      rethrow;
    } catch (_) {
      phase = 'provider-failure';
      rethrow;
    }
  }

  @override
  Future<void> signOut() => native.signOut();
}

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets(
    'native PKCE callback, private discovery, secure restore and logout',
    (tester) async {
      debugPrint('MOBILE_NATIVE_PHASE: start');
      final config = AppConfig.fromEnvironment()!;
      final identity = _CheckedIdentity(config);
      const vault = PlatformSessionVault();
      await vault.clear();
      SellerController create() => SellerController(
        config,
        identity,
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
          if (identity.phase != 'waiting' && !state.busy && !state.signedIn) {
            break;
          }
          await Future<void>.delayed(const Duration(milliseconds: 250));
        }
      });
      await tester.pumpAndSettle();
      if (!state.signedIn) {
        debugPrint('MOBILE_AUTH_RESULT: ${identity.phase}');
        if (state.message == 'Your session ended. Please sign in again.') {
          debugPrint('MOBILE_AUTH_RESULT: api-session-rejected');
        }
      }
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
