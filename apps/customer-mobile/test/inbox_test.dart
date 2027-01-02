import 'package:customer/customer.dart';
import 'package:customer/config.dart';
import 'package:flutter_test/flutter_test.dart';

import 'session_test.dart' show Vault, Browser, realm;

void main() {
  test(
    'activity retries acknowledge only the viewed delivery revision',
    () async {
      const issuer = 'https://identity.example.invalid/realms/customers';
      final key = 'A' * 64;
      var attempts = 0;
      final summary = {
        'key': key,
        'orderId': 'order123',
        'storeNumber': 2,
        'revision': 3,
        'seen': false,
        'unread': 3,
      };
      final c = Customer(
        AppConfig.production(
          issuer,
          'https://api.example.invalid',
          shopping: true,
        ),
        Browser(),
        Vault(),
        transport: (_, path, data) async {
          if (path.endsWith('/account')) {
            return {'subject': 'one', 'issuer': issuer};
          }
          if (path.endsWith('/orders')) {
            return {
              'orders': [],
              'notices': [summary],
            };
          }
          if (path.endsWith('/activity/read')) {
            expect(data, {
              'key': key,
              'orderId': 'order123',
              'storeNumber': 2,
              'revision': 3,
              'confirmed': true,
            });
            if (++attempts == 1) {
              throw Exception();
            }
            return {};
          }
          if (path.endsWith('/activity')) {
            return {
              'notices': [
                {...summary, 'revision': 4, 'unread': 1},
              ],
            };
          }
          expect(path, '/api/customer/activity/$key');
          return {...summary, 'events': []};
        },
      );
      addTearDown(c.dispose);
      await c.login();
      expect(c.unread, 3);
      await c.inspectNotice(c.notices.single);
      final viewed = c.timeline!;
      await c.inbox(read: viewed);
      expect(c.unread, 3);
      await c.inbox(read: viewed);
      expect(c.unread, 1);
      expect(c.timeline, isNull);
      await c.logout();
      expect(c.notices, isEmpty);
    },
  );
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
