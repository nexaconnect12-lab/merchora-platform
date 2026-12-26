import 'package:customer/customer.dart';
import 'package:customer/config.dart';
import 'package:flutter_test/flutter_test.dart';

import 'session_test.dart' show Vault, Browser, realm;

void main() {
  test(
    'acknowledgement uses current revision and logout clears private updates',
    () async {
      var seen = false;
      final c = Customer(
        AppConfig(realm),
        Browser(),
        Vault(),
        transport: (_, path, data) async {
          if (path == '/account') {
            return {'realm': realm, 'subject': 'one'};
          }
          if (path == '/transition') {
            expect(data, {'id': 'test', 'revision': 3, 'action': 'read'});
            seen = true;
          }
          return {
            'orders': [
              {'id': 'test', 'revision': 3},
            ],
            'notices': [
              {'orderId': 'test', 'seen': seen},
            ],
          };
        },
      );
      await c.login();
      expect(c.unread, 1);
      await c.markRead('test');
      expect(c.unread, 0);
      await c.logout();
      expect(c.notices, isEmpty);
      expect(c.orders, isEmpty);
      c.dispose();
    },
  );
}
