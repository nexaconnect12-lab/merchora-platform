import 'dart:convert';
import 'dart:io';

import 'package:customer/cart.dart';
import 'package:customer/config.dart';
import 'package:customer/customer.dart';
import 'package:flutter_test/flutter_test.dart';

import 'session_test.dart' show Browser, Vault;

void main() {
  final run = Platform.environment['MERCHORA_SHOPPING_CONTRACT'];
  if (run == null) return;
  test('Flutter checkout matches the signed PostgreSQL API exchange', () async {
    expect(run, matches(RegExp(r'^[0-9a-f]{32}$')));
    final file = File(
      '${Directory.systemTemp.path}/merchora-shopping-$run.json',
    );
    final fixture = jsonDecode(await file.readAsString()) as Data;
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
    await user.refreshCatalog();
    final product = user.products.single;
    expect(base64Decode(product.image), isNotEmpty);
    final cart = Cart();
    addTearDown(cart.dispose);
    for (int i = 0; i < 2; i++) {
      expect(cart.add(product, product.options.single), isNull);
    }
    final order = user.orders.single;
    cart.pending = order['id'];
    expect(cart.total, order['total']);
    await user.sync(order: {...cart.request(), 'confirmed': true});
    expect(calls.single, fixture['buy']);
    await user.sync(
      change: {
        'id': order['id'],
        'revision': order['revision'],
        'action': 'cancel',
        'confirmed': true,
      },
    );
    expect(calls.last, fixture['move']);
    expect(user.orders.single['status'], 'Cancelled');
    expect(user.notices.first['status'], 'Cancelled');
  });
}
