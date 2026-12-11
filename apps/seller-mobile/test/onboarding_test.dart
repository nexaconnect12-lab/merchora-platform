import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:seller/onboarding_api.dart';
import 'package:seller/store_api.dart';

import 'security_test.dart' as fixture;

Map<String, dynamic> account() => {
  'id': '33333333-3333-3333-3333-333333333333',
};
Map<String, dynamic> seller([String name = 'Fixture business']) => {
  'sellerProfileId': '44444444-4444-4444-4444-444444444444',
  'tenantId': '55555555-5555-5555-5555-555555555555',
  'businessName': name,
  'verificationStatus': 'PendingVerification',
};

class SetupTransport extends fixture.FakeTransport
    implements JsonCommandTransport {
  Map<String, dynamic>? profile, business;
  final writes = <({Uri uri, Map<String, String>? body})>[];
  int? writeStatus;
  Completer<Object?>? writing;
  Completer<Object?>? reading;
  @override
  Future<Object?> get(Uri uri, String token) async {
    if (uri.path == '/api/account/profile' ||
        uri.path == '/api/seller/profile') {
      calls.add(uri);
      if (uri.path == '/api/account/profile' && reading != null) {
        return reading!.future;
      }
      if (status != null) throw ApiFailure(status!);
      final result = uri.path == '/api/account/profile' ? profile : business;
      if (result == null) throw const ApiFailure(404);
      return result;
    }
    return super.get(uri, token);
  }

  @override
  Future<Object?> post(
    Uri uri,
    String token, {
    Map<String, String>? body,
  }) async {
    writes.add((uri: uri, body: body));
    if (writeStatus != null) throw ApiFailure(writeStatus!);
    if (writing != null) return writing!.future;
    if (uri.path == '/api/account/profile') return profile ??= account();
    return business ??= seller(body!['businessName']!);
  }
}

void main() {
  test('late setup reads cannot fetch seller data after logout', () async {
    final transport = SetupTransport()..reading = Completer<Object?>();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    final pending = state.openSetup();
    await Future<void>.delayed(Duration.zero);
    await state.signOut(provider: false);
    transport.reading!.complete(account());
    await pending;
    expect(state.accountProfile, isNull);
    expect(state.sellerProfile, isNull);
    expect(
      transport.calls.any((uri) => uri.path == '/api/seller/profile'),
      isFalse,
    );
    expect(transport.writes, isEmpty);
  });

  test('uncertain writes require readback and validation/rate limits never resubmit automatically', () async {
    final transport = SetupTransport()..profile = account();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    await state.openSetup();
    for (final status in [400, 429]) {
      transport.writeStatus = status;
      final before = transport.writes.length;
      await state.createSeller('Draft');
      expect(transport.writes.length, before + 1);
      expect(
        state.message,
        status == 400
            ? contains('Check the business name')
            : contains('Too many requests'),
      );
    }
    transport.writeStatus = null;
    transport.writing = Completer<Object?>();
    final pending = state.createSeller('Draft');
    await Future<void>.delayed(Duration.zero);
    transport.writing!.completeError(
      const FormatException('Private response must never appear'),
    );
    await pending;
    expect(state.setupReady, isFalse);
    expect(state.message, contains('check whether it was saved'));
    expect(state.message, isNot(contains('Private response')));
    final before = transport.writes.length;
    await state.createSeller('Draft');
    expect(transport.writes.length, before);
    transport.business = seller('Draft');
    await state.refreshSetup();
    expect(state.sellerProfile!.businessName, 'Draft');
    expect(transport.writes.length, before);
  });

  test('sign-in and setup reads never provision; commands are explicit, scoped and duplicate-safe', () async {
    final transport = SetupTransport();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.createAccount();
    await state.signIn();
    expect(transport.writes, isEmpty);
    expect(
      transport.calls.any((u) => u.path == '/api/account/profile'),
      isFalse,
    );
    await state.openSetup();
    expect(state.setupReady, isTrue);
    expect(state.accountProfile, isNull);
    expect(transport.writes, isEmpty);
    await state.createSeller('Ignored without profile');
    expect(transport.writes, isEmpty);
    await Future.wait([state.createAccount(), state.createAccount()]);
    expect(transport.writes.length, 1);
    expect(transport.writes.single.body, isNull);
    expect(
      transport.writes.single.uri.toString(),
      'https://api.example/api/account/profile',
    );
    await Future.wait([
      state.createSeller('  Fixture business  '),
      state.createSeller('Fixture business'),
    ]);
    expect(transport.writes.length, 2);
    expect(transport.writes.last.body, {'businessName': 'Fixture business'});
    expect(state.sellerProfile!.verificationStatus, 'PendingVerification');
    await state.createSeller('Do not rename');
    expect(transport.writes.length, 2);
    expect(state.sellerProfile!.businessName, 'Fixture business');
  });

  test('conflict and uncertain completion require refresh; existing business is never overwritten', () async {
    final transport = SetupTransport()..profile = account();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    await state.openSetup();
    transport.writeStatus = 409;
    await state.createSeller('My entry');
    expect(state.setupReady, isFalse);
    expect(state.message, contains('entry has been kept'));
    await state.createSeller('My entry');
    expect(transport.writes.length, 1);
    transport.business = seller('Previously saved business');
    await state.refreshSetup();
    expect(state.sellerProfile!.businessName, 'Previously saved business');
    await state.createSeller('My entry');
    expect(transport.writes.length, 1);
  });

  test(
    'logout wins a pending setup write and 401 clears all setup/session data',
    () async {
      final transport = SetupTransport()..profile = account();
      final vault = fixture.MemoryVault();
      final state = fixture.controller(
        vault,
        fixture.FakeIdentity(),
        transport,
      );
      addTearDown(state.dispose);
      await state.restore();
      await state.signIn();
      await state.openSetup();
      transport.writing = Completer<Object?>();
      final pending = state.createSeller('Private draft');
      await Future<void>.delayed(Duration.zero);
      await state.signOut(provider: false);
      transport.writing!.complete(seller('Private draft'));
      await pending;
      expect(state.signedIn, isFalse);
      expect(state.accountProfile, isNull);
      expect(state.sellerProfile, isNull);
      expect(state.setupOpen, isFalse);
      expect(vault.value, isNull);
      transport.writing = null;
      await state.signIn();
      await state.openSetup();
      transport.writeStatus = 401;
      await state.createSeller('Draft');
      expect(state.signedIn, isFalse);
      expect(state.accountProfile, isNull);
      expect(state.message, contains('session ended'));
    },
  );

  test('name validation blocks invalid input before network and forbidden writes withdraw cached setup', () async {
    final transport = SetupTransport()..profile = account();
    final api = OnboardingApi(fixture.config, transport);
    for (final name in ['', ' ', 'x' * 161, 'x\n', '\u007f', '\u0085']) {
      await expectLater(
        api.createSeller('fixture-only-token', name),
        throwsFormatException,
      );
    }
    expect(transport.writes, isEmpty);
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    await state.openSetup();
    transport.writeStatus = 403;
    await state.createSeller('Draft');
    expect(state.accountProfile, isNull);
    expect(state.sellerProfile, isNull);
    expect(state.stores, isEmpty);
    expect(state.setupReady, isFalse);
  });

  test('native POST sends no profile body, bounded business JSON and never follows redirects', () async {
    final server = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
    addTearDown(() => server.close(force: true));
    final observed =
        <({String method, String path, String body, String? contentType})>[];
    server.listen((request) async {
      final body = await utf8.decoder.bind(request).join();
      observed.add((
        method: request.method,
        path: request.uri.path,
        body: body,
        contentType: request.headers.contentType?.mimeType,
      ));
      if (request.uri.path == '/redirect') {
        request.response.statusCode = 307;
        request.response.headers.set('location', '/should-not-receive-token');
      } else {
        request.response.headers.contentType = ContentType.json;
        request.response.write(jsonEncode(account()));
      }
      await request.response.close();
    });
    final origin = 'http://127.0.0.1:${server.port}';
    final transport = NativeJsonTransport();
    await transport.post(Uri.parse('$origin/profile'), 'fixture-only-token');
    await transport.post(
      Uri.parse('$origin/business'),
      'fixture-only-token',
      body: {'businessName': 'Test & 商店'},
    );
    await expectLater(
      transport.post(Uri.parse('$origin/redirect'), 'fixture-only-token'),
      throwsA(isA<ApiFailure>().having((e) => e.status, 'status', 307)),
    );
    expect(observed.map((r) => r.method), everyElement('POST'));
    expect(observed.first.body, isEmpty);
    expect(observed[1].contentType, 'application/json');
    expect(jsonDecode(observed[1].body), {'businessName': 'Test & 商店'});
    expect(observed.length, 3);
    await expectLater(
      transport.post(
        Uri.parse('$origin/large'),
        'fixture-only-token',
        body: {'businessName': 'x' * 2048},
      ),
      throwsFormatException,
    );
    expect(observed.length, 3);
  });
}
