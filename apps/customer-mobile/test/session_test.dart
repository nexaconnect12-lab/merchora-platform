import 'package:customer/customer.dart';
import 'package:customer/config.dart';
import 'package:customer/session.dart';
import 'package:flutter_test/flutter_test.dart';

class Vault implements SessionVault {
  String? value;
  @override
  Future<String?> read() async => value;
  @override
  Future<void> clear() async {
    value = null;
  }

  @override
  Future<void> write(String s) async {
    value = s;
  }
}

class Browser implements IdentityProvider {
  @override
  Future<Session?> signIn() async => Session(
    'sample',
    DateTime.now().toUtc().add(const Duration(minutes: 10)),
  );
  @override
  Future<void> signOut() async {}
}

const realm = 'merchora-customer-test-0000000000000001';
void main() {
  const issuer = 'https://identity.example.invalid/realms/customers';
  const origin = 'https://api.example.invalid';
  test('deployment rejects insecure and ambiguous endpoints', () {
    for (final url in [
      'http://api.example.invalid',
      'https://localhost',
      'https://127.0.0.1',
      'https://x@y.example.invalid',
      '$origin/path',
      '$origin?q=x',
    ]) {
      expect(() => AppConfig.production(issuer, url), throwsFormatException);
    }
    expect(
      () => AppConfig.production('$issuer/', origin),
      throwsFormatException,
    );
  });
  test(
    'deployment only exchanges the private identity and revalidates restore',
    () async {
      final vault = Vault();
      final config = AppConfig.production(issuer, origin);
      var valid = true;
      final paths = <String>[];
      Customer create() => Customer(
        config,
        Browser(),
        vault,
        transport: (token, path, body) async {
          paths.add(path);
          return {'issuer': valid ? issuer : 'wrong', 'subject': 'customer'};
        },
      );
      final client = create();
      await client.login();
      expect(client.signedIn, true);
      expect(config.localHttp, false);
      expect(client.orders, isEmpty);
      expect(vault.value, isNotNull);
      client.dispose();
      valid = false;
      final restored = create();
      await restored.login(restore: true);
      expect(restored.signedIn, false);
      expect(vault.value, isNull);
      expect(paths, ['/api/customer/account', '/api/customer/account']);
      restored.dispose();
    },
  );
  test('isolated HTTPS shopping binds the session, restores history and denies unconfirmed actions', () async {
    final config = AppConfig.production(issuer, origin, shopping: true);
    final vault = Vault();
    final paths = <String>[];
    var denied = false;
    var submitted = false;
    Customer create() => Customer(
      config,
      Browser(),
      vault,
      transport: (token, path, body) async {
        paths.add(path);
        if (denied) throw Unauthorized();
        if (path == '/api/customer/account') {
          return {'issuer': issuer, 'subject': 'alice'};
        }
        if (path == '/api/customer/catalog') {
          return {
            'name': 'Shop',
            'products': [
              {
                'store': 'demo',
                'category': 'Bag',
                'title': 'Canvas',
                'description': 'Sample',
                'currency': 'THB',
                'image': '',
                'options': [
                  {'id': 'pin', 'cents': 1200, 'stock': 2, 'label': 'M'},
                ],
              },
            ],
          };
        }
        if (body != null) submitted = true;
        return {
          'orders': [
            if (submitted) {'id': 'order'},
          ],
        };
      },
    );
    expect(config.binding, isNot(AppConfig.production(issuer, origin).binding));
    final client = create();
    await client.login();
    expect(client.sellerCatalog, true);
    await client.refreshCatalog();
    expect(client.products.single.options.single.stock, 2);
    await client.sync(order: {'id': 'order'});
    await client.sync(change: {'action': 'pay', 'confirmed': true});
    expect(submitted, false);
    await client.sync(order: {'id': 'order', 'confirmed': true});
    expect(client.orders.single['id'], 'order');
    client.dispose();
    final restored = create();
    await restored.login(restore: true);
    expect(restored.orders.single['id'], 'order');
    await restored.sync(change: {'action': 'cancel', 'confirmed': true});
    expect(paths.last, '/api/customer/transition');
    denied = true;
    await restored.refreshCatalog();
    expect(restored.signedIn, false);
    expect(restored.orders, isEmpty);
    expect(vault.value, isNull);
    restored.dispose();
  });
  test('reject nonfixture realms', () {
    expect(() => AppConfig('merchora'), throwsFormatException);
  });
  test(
    'restore revalidates, environment changes and denied sessions clear access',
    () async {
      final vault = Vault();
      var denied = false;
      final client = Customer(
        AppConfig(realm),
        Browser(),
        vault,
        transport: (token, path, body) async {
          if (path == '/orders') {
            return {'orders': []};
          }
          if (denied) throw Unauthorized();
          return {'realm': realm, 'subject': 'fixture'};
        },
      );
      await client.login();
      expect(client.signedIn, true);
      expect(
        () => decodeSession(
          vault.value!,
          AppConfig('merchora-customer-test-0000000000000002'),
          DateTime.now(),
        ),
        throwsFormatException,
      );
      denied = true;
      await client.login(restore: true);
      expect(client.signedIn, false);
      expect(vault.value, isNull);
      denied = false;
      await client.login();
      await client.logout();
      expect(vault.value, isNull);
      client.dispose();
    },
  );
}
