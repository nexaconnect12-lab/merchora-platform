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
      var cancelled = false;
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
                            'stock': 2,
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
          if (path.endsWith('/cancel')) {
            cancelled = true;
            throw Exception();
          }
          expect(path, '/api/customer/split/${submitted!['id']}');
          return {
            'id': submitted!['id'],
            'orders': [
              {'id': 'first', 'revision': 1},
              {'id': 'second', 'revision': 1},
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
      await expectLater(cart.submit('Demo home'), throwsException);
      final restarted = SplitCart(user, journal);
      await restarted.open();
      expect(posts, 1);
      await expectLater(
        restarted.cancel(restarted.receipt!['orders'][0]),
        throwsException,
      );
      await restarted.open();
      expect(restarted.receipt!['partialCancellation'], true);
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
