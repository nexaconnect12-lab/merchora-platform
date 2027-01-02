import 'package:customer/config.dart';
import 'package:customer/customer.dart';
import 'package:customer/split.dart';
import 'package:customer/split_screen.dart';
import 'package:customer/session.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';

import 'session_test.dart' show Browser, Vault;

void main() => scenario(Vault());
void scenario(SessionVault journal) {
  testWidgets('Unified review, partial cancellation and secure reopen', (
    tester,
  ) async {
    const issuer = 'https://identity.example.invalid/realms/customers';
    var posts = 0;
    var cancelled = false;
    String? id;
    Customer create() => Customer(
      AppConfig.production(
        issuer,
        'https://api.example.invalid',
        shopping: true,
      ),
      Browser(),
      Vault(),
      transport: (token, path, body) async {
        if (path.endsWith('/account')) {
          return {'issuer': issuer, 'subject': 'fixture'};
        }
        if (path.endsWith('/orders')) return {'orders': []};
        if (path.endsWith('/catalog')) {
          return {
            'stores': [
              for (final name in ['Orchard', 'Harbor'])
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
                          if (name == 'Orchard') 'regularCents': 150,
                          if (name == 'Harbor')
                            'coupon': {
                              'code': 'SAVE25',
                              'id': 'deal',
                              'cents': 90,
                            },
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
          id = body!['id'];
          expect(body['confirmed'], true);
          expect(body['stores'], [
            for (final n in ['Orchard', 'Harbor'])
              [
                {
                  'id': n == 'Harbor' ? 'deal' : n,
                  'cents': n == 'Harbor' ? 90 : 120,
                  'quantity': 1,
                },
              ],
          ]);
        } else if (path.endsWith('/cancel')) {
          expect(body, {'child': 'child1', 'revision': 1, 'confirmed': true});
          cancelled = true;
        } else {
          expect(path, '/api/customer/split/$id');
        }
        return {
          'id': id,
          'partialCancellation': cancelled,
          'orders': [
            for (var i = 0; i < 2; i++)
              {
                'id': 'child$i',
                'index': i,
                'total': i == 1 ? 90 : 120,
                'revision': 1,
                'items': [],
                'status': cancelled && i == 1 ? 'Cancelled' : 'Requested',
              },
          ],
        };
      },
    );
    Future<void> launch() async {
      final user = create();
      addTearDown(user.dispose);
      await user.login();
      await tester.pumpWidget(
        MaterialApp(
          key: UniqueKey(),
          home: SplitScreen(user, cart: SplitCart(user, journal)),
        ),
      );
      await tester.pumpAndSettle();
    }

    Future<void> tap(Finder f) async {
      await tester.ensureVisible(f);
      await tester.pumpAndSettle();
      await tester.tap(f);
      await tester.pumpAndSettle();
    }

    await launch();
    await tap(find.byTooltip('Add item').first);
    expect(
      tester
          .widget<FilledButton>(
            find.widgetWithText(FilledButton, 'Review cart'),
          )
          .onPressed,
      isNull,
    );
    await tap(find.byTooltip('Add item').last);
    await tap(find.textContaining('Apply SAVE25'));
    expect(find.text('Total  THB 2.10'), findsOneWidget);
    await tap(find.text('Remove SAVE25'));
    expect(find.text('Total  THB 2.40'), findsOneWidget);
    await tap(find.textContaining('Apply SAVE25'));
    await tap(find.text('Refresh availability'));
    expect(find.text('Availability updated.'), findsOneWidget);
    expect(find.byType(SnackBar), findsNothing);
    await tap(find.text('Review cart'));
    expect(find.textContaining('Coupon SAVE25'), findsOneWidget);
    expect(find.text('Total  THB 2.10'), findsOneWidget);
    expect(posts, 0);
    await tap(find.text('Confirm seller orders'));
    await tap(find.text('Cancel seller order').last);
    await tap(find.text('Keep order'));
    expect(cancelled, false);
    await tap(find.text('Cancel seller order').last);
    await tap(find.text('Confirm cancellation'));
    expect(find.text('Partially cancelled'), findsOneWidget);
    await launch();
    expect(find.text('Cancelled'), findsOneWidget);
    expect(find.text('Requested'), findsOneWidget);
    expect(posts, 1);
  });
}
