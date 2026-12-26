import 'package:customer/customer.dart';
import 'package:customer/config.dart';
import 'package:flutter_test/flutter_test.dart';

import 'session_test.dart' show Vault, Browser, realm;

void main() {
  test('account edits require matching issuer and subject', () async {
    var subject = 'shopper';
    final customer = Customer(
      AppConfig(realm),
      Browser(),
      Vault(),
      transport: (_, path, body) async {
        if (path == '/orders') {
          return {'orders': []};
        }
        return {
          'subject': subject,
          'realm': realm,
          'profile':
              body ??
              {'alias': 'Explorer', 'address': 'Demo home', 'revision': 0},
        };
      },
    );
    await customer.login();
    expect(customer.profile?['alias'], 'Explorer');
    await customer.preferences({
      'alias': 'Collector',
      'address': 'Demo office',
      'revision': 0,
    });
    expect(customer.profile?['address'], 'Demo office');
    subject = 'another';
    await customer.preferences();
    expect(customer.signedIn, false);
    expect(customer.profile, isNull);
    customer.dispose();
  });
}
