import 'package:customer/config.dart';
import 'package:customer/customer.dart';
import 'package:customer/main.dart';
import 'package:customer/session.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets('Generated customer checkout and private session', (
    tester,
  ) async {
    final config = AppConfig.configured()!;
    final vault = const PlatformSessionVault();
    final client = Customer(config, NativeIdentityProvider(config), vault);
    Future<void> ready() async {
      await tester.pump();
      await tester.runAsync(() async {
        final end = DateTime.now().add(const Duration(seconds: 100));
        while (client.busy && DateTime.now().isBefore(end)) {
          await Future<void>.delayed(const Duration(milliseconds: 150));
        }
      });
      expect(client.busy, false);
      await tester.pumpAndSettle(
        const Duration(milliseconds: 100),
        EnginePhase.sendSemanticsUpdate,
        const Duration(seconds: 15),
      );
    }

    Future<void> tap(String label) async {
      final target = find.text(label).first;
      await tester.ensureVisible(target);
      await tester.pumpAndSettle();
      await tester.tap(target);
      await ready();
    }

    void stage(String name) => debugPrint('CUSTOMER_STAGE $name');
    await tester.pumpWidget(CustomerApp(customer: client));
    await ready();
    stage('login');
    await tap('Account');
    await tap('Sign in with Merchora');
    expect(client.signedIn, true);
    stage('profile');
    await tap('Save preferences');
    expect(client.profile?['revision'], 1);
    stage('restore');
    final restored = Customer(config, NativeIdentityProvider(config), vault);
    await tester.runAsync(() => restored.login(restore: true));
    expect(restored.signedIn, true);
    restored.dispose();
    stage('discovery');
    await tap('Discover');
    if (Customer.linked) {
      stage('catalog');
      await tap('Refresh Seller catalog');
      final bag = client.products.single;
      expect(bag.title, 'Test canvas bag');
      expect(bag.options.single.stock, 3);
      expect(bag.currency, 'THB');
      expect(bag.image, isNotEmpty);
      expect(client.shop.toString(), isNot(contains('SUPPLIER-PRIVATE')));
      await tap('Add to cart');
      await tap('Cart');
      stage('checkout');
      await tap('Review test order');
      await tap('Submit request');
      final order = client.orders.single;
      expect(order['status'], 'Requested');
      expect(order['total'], bag.options.single.cents);
      await tap('Orders');
      expect(find.text('Simulate seller quote'), findsNothing);
      stage('submitted');
      await tester.runAsync(() async {
        for (
          var i = 0;
          i < 75 && client.orders.single['status'] != 'Delivered';
          i++
        ) {
          await Future<void>.delayed(const Duration(seconds: 1));
          await client.sync();
        }
      });
      await ready();
      expect(client.orders.single['id'], order['id']);
      expect(client.orders.single['status'], 'Delivered');
      expect(find.text('Tracking · TEST-LINK'), findsOneWidget);
      await tap('Discover');
      await tap('Refresh Seller catalog');
      expect(client.products.single.options.single.stock, 2);
    } else {
      await tap('Visit Orchard Home');
      await tester.runAsync(
        () => Future<void>.delayed(const Duration(seconds: 1)),
      );
      await ready();
      await tap('Drinkware');
      await tap('Large');
      await tap('Add to cart');
      await tap('Cart');
      expect(find.text('Estimated total · USD 16.50'), findsOneWidget);
      stage('checkout');
      await tap('Review test order');
      await tap('Submit request');
      expect(client.orders.single['status'], 'Reserved');
      stage('orders');
      await tap('Orders');
      await tap('Cancel order');
      await tap('Confirm');
      expect(client.orders.single['status'], 'Cancelled');
    }
    stage('inbox');
    await tap('Inbox');
    expect(client.unread, Customer.linked ? 6 : 2);
    await tester.tap(find.byTooltip('Mark order read').first);
    await ready();
    expect(client.unread, 0);
    stage('logout');
    await tap('Account');
    await tap('Sign out');
    expect(client.signedIn, false);
    expect(client.orders, isEmpty);
    expect(await tester.runAsync(() => vault.read()), isNull);
    expect(client.message, isEmpty);
    await tester.pumpWidget(const SizedBox.shrink());
    client.dispose();
    stage('complete');
  });
}
