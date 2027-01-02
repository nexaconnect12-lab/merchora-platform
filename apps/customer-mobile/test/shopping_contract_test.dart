import 'dart:convert';
import 'dart:io';

import 'package:customer/cart.dart';
import 'package:customer/main.dart';
import 'package:customer/config.dart';
import 'package:customer/customer.dart';
import 'package:flutter_test/flutter_test.dart';

import 'session_test.dart' show Browser, Vault;

void main() {
  final run = Platform.environment['MERCHORA_SHOPPING_CONTRACT'];
  if (run == null) return;
  testWidgets('Flutter checkout matches the signed Customer API exchange', (
    tester,
  ) async {
    expect(run, matches(RegExp(r'^[0-9a-f]{32}$')));
    final file = File(
      '${Directory.systemTemp.path}/merchora-shopping-$run.json',
    );
    final fixture = jsonDecode(file.readAsStringSync()) as Data;
    final calls = <Data>[];
    final user = Customer(
      AppConfig.production(
        'https://identity.example.invalid/realms/customers',
        'https://api.example.invalid',
        shopping: true,
      ),
      Browser(),
      Vault(),
      transport: (token, path, body) async {
        if (body != null) calls.add(body);
        return switch (path) {
          '/api/customer/account' => fixture['account'],
          '/api/customer/catalog' => fixture['catalog'],
          '/api/customer/orders' => fixture['accepted'],
          '/api/customer/transition' => fixture['cancelled'],
          _ => throw StateError('Unexpected route'),
        };
      },
    );
    addTearDown(user.dispose);
    await user.login();
    expect(user.orders.single['status'], 'Accepted');
    await tester.pumpWidget(CustomerApp(customer: user));
    Future<void> tap(Finder target) async {
      await tester.ensureVisible(target.first);
      await tester.pumpAndSettle();
      await tester.tap(target.first);
      await tester.pumpAndSettle();
    }

    await tap(find.text('Refresh Seller catalog'));
    expect(base64Decode(user.products.single.image), isNotEmpty);
    await tap(find.text('Add to cart'));
    await tap(find.text('Cart'));
    await tap(find.byTooltip('Increase quantity'));
    final cart = tester.widget<Basket>(find.byType(Basket)).notifier!;
    cart.pending = user.orders.single['id'];
    expect(cart.total, user.orders.single['total']);
    await tap(find.text('Review test order'));
    await tap(find.text('Go back'));
    expect(calls, isEmpty);
    await tap(find.text('Review test order'));
    await tap(find.text('Submit request'));
    expect(calls.single, fixture['buy']);
    await tap(find.text('Orders'));
    expect(find.textContaining('Stock held until'), findsOneWidget);
    expect(find.text('Simulate seller quote'), findsNothing);
    await tap(find.text('Cancel order'));
    await tap(find.text('Confirm'));
    expect(calls.last, fixture['move']);
    expect(user.orders.single['status'], 'Cancelled');
    expect(user.notices.first['status'], 'Cancelled');
    await tap(find.text('Account'));
    await tap(find.text('Sign out'));
    expect(user.orders, isEmpty);
    expect(user.products, isEmpty);
  });
}
