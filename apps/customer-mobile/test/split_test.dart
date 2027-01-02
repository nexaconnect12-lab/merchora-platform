import 'package:customer/customer.dart';
import 'package:customer/config.dart';
import 'package:customer/split.dart';
import 'package:flutter_test/flutter_test.dart';

import 'session_test.dart' show Browser, Vault;

void main() {
  test(
    'lost checkout and cancellation recover without duplicating requests',
    () async {
      const issuer = 'https://identity.example.invalid/realms/customers';
      final journal = Vault();
      var subject = 'one';
      Data? submitted;
      var posts = 0;
      var stockA = 2;
      var cancelled = false;
      final charges = <Data>[];
      final user = Customer(
        AppConfig.production(
          issuer,
          'https://api.example.invalid',
          shopping: true,
        ),
        Browser(),
        Vault(),
        transport: (token, path, body) async {
          if (path.endsWith('/account')) {
            return {'issuer': issuer, 'subject': subject};
          }
          if (path.endsWith('/orders')) return {'orders': []};
          if (path.endsWith('/catalog')) {
            return {
              'stores': [
                for (final name in ['A', 'B'])
                  {
                    'name': name,
                    'products': [
                      {
                        'store': name,
                        'currency': 'THB',
                        'title': 'Cup',
                        'category': 'Mugs',
                        'image': '',
                        'description': '',
                        'options': [
                          {
                            'id': name,
                            'label': 'Blue',
                            'cents': 120,
                            'stock': name == 'A' ? stockA : 2,
                          },
                        ],
                      },
                    ],
                  },
              ],
            };
          }
          if (path.endsWith('/split')) {
            posts++;
            submitted = body;
            throw Exception();
          }
          if (path.endsWith('/charge')) {
            charges.add(body!);
            throw Exception();
          }
          if (path.endsWith('/cancel')) {
            cancelled = true;
            throw Exception();
          }
          expect(path, '/api/customer/split/${submitted!['id']}');
          return {
            'id': submitted!['id'],
            'orders': [
              {
                'id': 'first',
                'revision': 1,
                'status': cancelled ? 'Cancelled' : 'Requested',
              },
              {
                'id': 'second',
                'revision': 2,
                'currency': 'THB',
                'captured': 0,
                'status': 'Accepted',
                'total': 240,
              },
            ],
            'partialCancellation': cancelled,
          };
        },
      );
      addTearDown(user.dispose);
      await user.login();
      final cart = SplitCart(user, journal);
      await cart.open();
      for (final s in cart.shops) {
        expect(cart.ready, false);
        final v = cart.lines(s).single.variant;
        for (var i = 0; i < 3; i++) {
          cart.adjust(s, v, 1);
        }
        expect(cart.subtotal(s), 240);
      }
      expect(cart.ready, true);
      stockA = 1;
      expect(await cart.refreshAvailability(), 1);
      expect(cart.ready, false);
      expect(cart.subtotal(cart.shops.last), 240);
      stockA = 5;
      expect(await cart.refreshAvailability(), 0);
      final first = cart.shops.first;
      expect(cart.lines(first).single.variant.stock, 5);
      expect(cart.subtotal(first), 0);
      cart.adjust(first, cart.lines(first).single.variant, 2);
      await expectLater(cart.submit('Demo home'), throwsException);
      final restarted = SplitCart(user, journal);
      await restarted.open();
      expect(posts, 1);
      expect(restarted.payable, isEmpty);
      await expectLater(
        restarted.cancel(restarted.receipt!['orders'][0]),
        throwsException,
      );
      await restarted.open();
      expect(restarted.receipt!['partialCancellation'], true);
      await expectLater(restarted.pay(), throwsException);
      final retry = SplitCart(user, journal);
      await retry.open();
      await expectLater(retry.pay(), throwsException);
      expect(charges.length, 2);
      expect(charges.last, charges.first);
      expect(charges.first['parts'], [
        {'child': 'second', 'revision': 2, 'cents': 240},
      ]);
      await expectLater(user.split('/split/../account'), throwsArgumentError);
      await expectLater(
        user.split('/split', {'confirmed': false}),
        throwsStateError,
      );
      await user.logout();
      subject = 'two';
      await user.login();
      final other = SplitCart(user, journal);
      await other.open();
      expect(other.history, isEmpty);
      await expectLater(cart.retry(), throwsA(isA<Unauthorized>()));
    },
  );
}
