import 'dart:convert';
import 'dart:io';

import 'package:customer/config.dart';
import 'package:customer/customer.dart';
import 'package:customer/main.dart' show CustomerApp;
import 'package:customer/split.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';

import 'package:customer/session.dart';

import 'stage_identity.dart';

import '../test/session_test.dart' show Vault;

class FixtureIdentity implements IdentityProvider {
  FixtureIdentity(this.token);
  final String token;

  @override
  Future<Session> signIn() async =>
      Session(token, DateTime.now().toUtc().add(const Duration(minutes: 3)));

  @override
  Future<void> signOut() async {}
}

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets('Android split checkout and process recovery', (tester) async {
    final client = HttpClient()..findProxy = (_) => 'DIRECT';
    addTearDown(() => client.close(force: true));
    Future<Data> send(String token, String path, Data? body) async {
      final req = await client.openUrl(
        body == null ? 'GET' : 'POST',
        Uri.parse('http://127.0.0.1:15884$path'),
      );
      req.followRedirects = false;
      req.headers.set(HttpHeaders.authorizationHeader, 'Bearer $token');
      if (body != null) {
        req.headers.contentType = ContentType.json;
        req.write(jsonEncode(body));
      }
      final res = await req.close();
      if (res.statusCode != 200) {
        throw HttpException('Unexpected fixture status ${res.statusCode}');
      }
      final decoded = jsonDecode(await utf8.decodeStream(res));
      return decoded is List ? {'stores': decoded} : decoded as Data;
    }

    if (await File('$cache/stage.crt').exists()) {
      return stagedCheckout(tester);
    }
    final bootstrap = await File(
      '/data/data/dev.merchora.customer/cache/fixture',
    ).readAsString();
    final credentials = await send(bootstrap.trim(), '/customer-session', null);
    final access = credentials['token'] as String;
    final user = Customer(
      AppConfig.production(
        'https://identity.example.invalid/realms/customers',
        'https://api.example.invalid',
        shopping: true,
      ),
      FixtureIdentity(access),
      Vault(),
      transport: send,
    );
    await journey(tester, user, (phase) => send(access, phase, null), false);
  });
}

Future<void> journey(
  WidgetTester tester,
  Customer user,
  Future<void> Function(String) signal,
  bool staging,
) async {
  addTearDown(user.dispose);
  final saved = jsonDecode(await SecureCheckouts().read() ?? '[]') as List;
  await user.login(restore: staging && saved.isNotEmpty);
  expect(user.signedIn, true);
  await tester.pumpWidget(CustomerApp(customer: user));
  Future<void> waitFor(Finder f) async {
    for (var i = 0; i < 100 && f.evaluate().isEmpty; i++) {
      await tester.pump(const Duration(milliseconds: 100));
    }
    expect(f, findsWidgets);
    await tester.pumpAndSettle();
  }

  Future<void> tap(Finder f) async {
    await waitFor(f);
    await tester.ensureVisible(f);
    await tester.pumpAndSettle();
    await tester.tap(f);
    await tester.pumpAndSettle();
  }

  await tap(find.text('Shop multiple stores'));
  Future<void> checkout() async {
    await waitFor(find.byTooltip('Add item'));
    await tap(find.byTooltip('Add item').first);
    await tap(find.byTooltip('Add item').last);
    await tap(find.text('Refresh availability'));
    await tap(find.text('Review cart'));
    await tap(find.text('Confirm seller orders'));
  }

  if (saved.isEmpty) {
    await checkout();
    await waitFor(find.text('Cancel seller order'));
    await tap(find.text('Cancel seller order').last);
    await tap(find.text('Confirm cancellation'));
  }
  if (saved.length < 2) {
    await waitFor(find.text('Partially cancelled'));
    expect(find.text('Requested'), findsOneWidget);
    expect(find.text('Cancelled'), findsOneWidget);
    if (saved.isEmpty) {
      await signal('/placed');
      return;
    }
    await tap(find.text('Start a new cart'));
    await checkout();
    await waitFor(find.text('Requested'));
    await signal('/accept-fixture');
    await tap(find.text('Refresh seller orders'));
    await tap(find.text('Review payment · THB 200.00'));
    await tap(find.text('Go back'));
    await tap(find.text('Review payment · THB 200.00'));
    await tap(find.text('Confirm test payment'));
    await waitFor(find.text('Paid  THB 100.00'));
    expect(find.text('Paid  THB 100.00'), findsNWidgets(2));
    await signal('/adjust-fixture');
    await tap(find.text('Refresh seller orders'));
    await waitFor(find.text('Refunded  THB 25.00'));
    expect(find.text('After refunds  THB 75.00'), findsOneWidget);
    await tap(find.text('Request return'));
    await tap(find.text('Confirm return request'));
    await waitFor(find.text('Return · Requested'));
    await signal('/return-fixture');
    await tap(find.text('Refresh seller orders'));
  }
  await waitFor(find.text('Return · Refunded'));
  expect(find.text('Tracking · TEST-ANDROID'), findsOneWidget);
  expect(find.text('After refunds  THB 0.00'), findsOneWidget);
  expect(find.text('Request return'), findsNothing);
  expect(find.text('After refunds  THB 100.00'), findsOneWidget);
  expect(find.text('Delivered'), findsNWidgets(2));
  expect(find.text('Confirm test payment'), findsNothing);
  await tester.pageBack();
  await tester.pumpAndSettle();
  await tap(find.text('Inbox'));
  if (saved.length < 2) {
    await tap(find.text('Refund issued · 12 unread'));
    await waitFor(find.text('Tracking · TEST-ANDROID'));
    expect(find.text('In transit'), findsOneWidget);
    await tap(find.text('Mark displayed updates read'));
  }
  await waitFor(find.text('Refund issued · 0 unread'));
  expect(user.unread, greaterThan(0));
  await signal(saved.length == 2 ? '/recovered' : '/paid');
}

Future<void> stagedCheckout(WidgetTester tester) async {
  final stage = await StageIdentity.open();
  final user = Customer(stage.config, stage, const PlatformSessionVault());
  await journey(tester, user, stage.signal, true);
}
