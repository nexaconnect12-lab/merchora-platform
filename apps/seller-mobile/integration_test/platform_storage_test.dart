import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:seller/config.dart';
import 'package:seller/seller_controller.dart';
import 'package:seller/session.dart';
import 'package:seller/store_api.dart';

class _NoBrowser implements IdentityProvider {
  @override
  Future<Session?> signIn() async =>
      throw StateError('Unexpected browser call');
  @override
  Future<void> signOut() async => throw StateError('Unexpected browser call');
}

class _EmptyApi implements JsonTransport {
  @override
  Future<Object?> get(Uri uri, String token) async =>
      uri.path == '/api/seller/dashboard'
      ? {'totalStores': 0, 'configuredStores': 0, 'unconfiguredStores': 0}
      : {'items': [], 'nextAfterSlug': null};
}

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets(
    'platform vault restores, expires, isolates and deletes sessions',
    (tester) async {
      var phase = 'initialization';
      await tester.pumpWidget(const SizedBox());
      await tester.runAsync(() async {
        const vault = PlatformSessionVault();
        final config = AppConfig(
          'https://identity.fixture.invalid/realms/test',
          'https://api.fixture.invalid',
        );
        SellerController? state;
        try {
          await vault.clear();
          expect(await vault.read() == null, isTrue);
          phase = 'round-trip and restoration';
          await vault.write(
            encodeSession(
              Session(
                'native-storage-fixture-only',
                DateTime.now().toUtc().add(const Duration(minutes: 5)),
              ),
              config,
            ),
          );
          final persisted = await const PlatformSessionVault().read();
          expect(persisted != null, isTrue);
          expect(
            decodeSession(
                  persisted!,
                  config,
                  DateTime.now().toUtc(),
                ).accessToken ==
                'native-storage-fixture-only',
            isTrue,
          );
          state = SellerController(
            config,
            _NoBrowser(),
            vault,
            StoreApi(config, _EmptyApi()),
          );
          await state.restore();
          expect(state.signedIn, isTrue);
          expect(state.summary?.total, 0);
          phase = 'local logout deletion';
          await state.signOut(provider: false);
          expect(state.signedIn, isFalse);
          expect(await vault.read() == null, isTrue);
          state.dispose();
          state = null;
          for (final value in [
            encodeSession(
              Session(
                'native-storage-fixture-only',
                DateTime.now().toUtc().subtract(const Duration(minutes: 1)),
              ),
              config,
            ),
            encodeSession(
              Session(
                'native-storage-fixture-only',
                DateTime.now().toUtc().add(const Duration(minutes: 5)),
              ),
              AppConfig(
                'https://other.fixture.invalid/realms/test',
                'https://api.fixture.invalid',
              ),
            ),
            'corrupt-fixture-only',
          ]) {
            phase = 'invalid persisted session rejection';
            await vault.write(value);
            state = SellerController(
              config,
              _NoBrowser(),
              vault,
              StoreApi(config, _EmptyApi()),
            );
            await state.restore();
            expect(state.signedIn, isFalse);
            expect(await vault.read() == null, isTrue);
            state.dispose();
            state = null;
          }
        } catch (_) {
          // Never serialize the platform exception or a stored credential on failure.
          throw StateError('Platform secure-storage check failed at $phase');
        } finally {
          state?.dispose();
          await vault.clear();
        }
      });
    },
  );
}
