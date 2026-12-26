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
