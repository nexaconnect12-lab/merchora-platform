import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:seller/config.dart';
import 'package:seller/session.dart';
import 'package:seller/store_api.dart';
import 'package:seller/seller_controller.dart';

final config = AppConfig(
  'https://identity.example/realms/merchora',
  'https://api.example',
);
final instant = DateTime.utc(2026, 12, 8);
Session session() =>
    Session('fixture-only-token', instant.add(const Duration(minutes: 5)));
Map<String, dynamic> storeJson(String slug) => {
  'id': '11111111-1111-1111-1111-111111111111',
  'tenantId': '22222222-2222-2222-2222-222222222222',
  'name': 'Fixture store',
  'slug': slug,
  'publicationStatus': 'Unpublished',
  'isConfigured': false,
};

class MemoryVault implements SessionVault {
  String? value;
  bool failRead = false, failWrite = false, failClear = false;
  Completer<void>? writing;
  @override
  Future<String?> read() async {
    if (failRead) throw StateError('fixture failure');
    return value;
  }

  @override
  Future<void> write(String value) async {
    if (failWrite) throw StateError('fixture failure');
    await writing?.future;
    this.value = value;
  }

  @override
  Future<void> clear() async {
    if (failClear) throw StateError('fixture failure');
    value = null;
  }
}

class FakeIdentity implements IdentityProvider {
  Session? result = session();
  Completer<Session?>? pending;
  bool failLogout = false;
  @override
  Future<Session?> signIn() async => pending == null ? result : pending!.future;
  @override
  Future<void> signOut() async {
    if (failLogout) throw StateError('fixture failure');
  }
}

class FakeTransport implements JsonTransport {
  final List<Uri> calls = [];
  int? status;
  Completer<Object?>? pending;
  Object? page = {
    'items': [storeJson('alpha')],
    'nextAfterSlug': 'alpha',
  };
  @override
  Future<Object?> get(Uri uri, String token) async {
    calls.add(uri);
    if (status != null) throw ApiFailure(status!);
    if (pending != null) return pending!.future;
    if (uri.path == '/api/seller/dashboard') {
      return {'totalStores': 1, 'configuredStores': 0, 'unconfiguredStores': 1};
    }
    if (uri.path == '/api/seller/stores') return page;
    return storeJson('alpha');
  }
}

SellerController controller(
  MemoryVault vault,
  FakeIdentity identity,
  FakeTransport transport, {
  DateTime Function()? clock,
}) => SellerController(
  config,
  identity,
  vault,
  StoreApi(config, transport),
  clock: clock ?? () => instant,
);

void main() {
  test('secure storage failure does not authenticate and failed deletion is visible', () async {
    final vault = MemoryVault()
      ..failRead = true
      ..failClear = true;
    final transport = FakeTransport();
    final state = controller(vault, FakeIdentity(), transport);
    addTearDown(state.dispose);
    await state.restore();
    expect(state.signedIn, isFalse);
    expect(transport.calls, isEmpty);
    expect(state.message, contains('Secure storage'));
    vault.failRead = false;
    vault.failClear = false;
    await state.signIn();
    expect(state.signedIn, isTrue);
    vault.failClear = true;
    await state.signOut(provider: false);
    expect(state.signedIn, isFalse);
    expect(state.stores, isEmpty);
    expect(state.message, contains('clear its data'));
  });

  test('pagination appends only an ordered continuation and valid restore avoids browser', () async {
    final vault = MemoryVault()..value = encodeSession(session(), config);
    final identity = FakeIdentity()..result = null;
    final transport = FakeTransport();
    final state = controller(vault, identity, transport);
    addTearDown(state.dispose);
    await state.restore();
    expect(state.signedIn, isTrue);
    expect(state.stores.length, 1);
    transport.page = {
      'items': [storeJson('beta')],
      'nextAfterSlug': null,
    };
    await state.loadMore();
    expect(state.stores.map((s) => s.slug), ['alpha', 'beta']);
    expect(state.next, isNull);
    expect(transport.calls.last.queryParameters['afterSlug'], 'alpha');
  });

  test('deployment settings reject insecure release, credentials, query and path tricks', () {
    for (final api in [
      'http://127.0.0.1:5000',
      'https:///',
      'https://user:pass@api.example',
      'https://api.example?next=x',
      'https://api.example/#x',
      'https://api.example/api',
    ]) {
      expect(
        () => AppConfig('https://id.example/realms/main', api),
        throwsFormatException,
      );
    }
    expect(
      () => AppConfig('https://id.example/not-a-realm', 'https://api.example'),
      throwsFormatException,
    );
    expect(
      () => AppConfig(
        'http://localhost:8080/realms/main',
        'http://127.0.0.1:5000',
        debug: false,
        allowLocalHttp: true,
      ),
      throwsFormatException,
    );
    expect(
      AppConfig(
        'http://localhost:8080/realms/main',
        'http://127.0.0.1:5000',
        debug: true,
        allowLocalHttp: true,
      ).localHttp,
      isTrue,
    );
    expect(
      () => AppConfig(
        'http://10.0.2.2:8080/realms/main',
        'https://api.example',
        debug: true,
        allowLocalHttp: true,
      ),
      throwsFormatException,
    );
  });

  test('vault encoding binds environment and rejects expired/corrupt/overlong values', () {
    final value = encodeSession(session(), config);
    expect(
      decodeSession(value, config, instant).accessToken,
      'fixture-only-token',
    );
    expect(
      () =>
          decodeSession(value, config, instant.add(const Duration(minutes: 6))),
      throwsFormatException,
    );
    expect(
      () => decodeSession(
        value,
        AppConfig('https://other.example/realms/main', 'https://api.example'),
        instant,
      ),
      throwsFormatException,
    );
    expect(
      () => decodeSession('not json', config, instant),
      throwsFormatException,
    );
    expect(
      () => decodeSession('x' * 40001, config, instant),
      throwsFormatException,
    );
    expect(value, isNot(contains('refresh')));
    expect(() => Session('token\nheader', instant), throwsFormatException);
  });

  test('closed API methods construct same-origin GET paths and validate cursors/order', () async {
    final transport = FakeTransport();
    final api = StoreApi(config, transport);
    final page = await api.list('fixture');
    await api.detail('fixture', page.stores.single);
    await api.summary('fixture');
    expect(
      transport.calls.every((u) => u.origin == 'https://api.example'),
      isTrue,
    );
    expect(transport.calls.first.queryParameters, {'pageSize': '20'});
    await expectLater(
      api.list('fixture', after: '//foreign'),
      throwsFormatException,
    );
    transport.page = {
      'items': [storeJson('alpha')],
      'nextAfterSlug': 'foreign',
    };
    await expectLater(api.list('fixture'), throwsFormatException);
    transport.page = {
      'items': [storeJson('beta'), storeJson('alpha')],
      'nextAfterSlug': null,
    };
    await expectLater(api.list('fixture'), throwsFormatException);
    transport.page = {
      'items': [for (var i = 0; i < 21; i++) storeJson('alpha')],
      'nextAfterSlug': null,
    };
    await expectLater(api.list('fixture'), throwsFormatException);
  });

  test(
    'native transport refuses redirects without forwarding bearer tokens',
    () async {
      final target = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
      final source = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
      var targetCalls = 0;
      target.listen((request) {
        ++targetCalls;
        request.response.close();
      });
      source.listen((request) {
        request.response.statusCode = 302;
        request.response.headers.set(
          'location',
          'http://127.0.0.1:${target.port}/stolen',
        );
        request.response.close();
      });
      try {
        await expectLater(
          NativeJsonTransport().get(
            Uri.parse('http://127.0.0.1:${source.port}/'),
            'fixture',
          ),
          throwsA(isA<ApiFailure>().having((e) => e.status, 'status', 302)),
        );
        expect(targetCalls, 0);
      } finally {
        await source.close(force: true);
        await target.close(force: true);
      }
    },
  );

  test(
    'native transport rejects oversized and non-JSON successful responses',
    () async {
      final server = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
      server.listen((request) {
        if (request.uri.path == '/large') {
          request.response.headers.contentType = ContentType.json;
          request.response.write('x' * 262145);
        } else {
          request.response.headers.contentType = ContentType.html;
          request.response.write('no');
        }
        request.response.close();
      });
      try {
        for (final path in ['/large', '/html']) {
          await expectLater(
            NativeJsonTransport().get(
              Uri.parse('http://127.0.0.1:${server.port}$path'),
              'fixture',
            ),
            throwsFormatException,
          );
        }
      } finally {
        await server.close(force: true);
      }
    },
  );

  test('sign-in persists before discovery; cancellation and write failure grant no session', () async {
    final vault = MemoryVault();
    final identity = FakeIdentity();
    final transport = FakeTransport();
    final state = controller(vault, identity, transport);
    addTearDown(state.dispose);
    await state.restore();
    expect(transport.calls, isEmpty);
    identity.result = null;
    await state.signIn();
    expect(state.signedIn, isFalse);
    vault.failWrite = true;
    identity.result = session();
    await state.signIn();
    expect(state.signedIn, isFalse);
    expect(transport.calls, isEmpty);
    expect(vault.value, isNull);
    vault.failWrite = false;
    await state.signIn();
    expect(state.stores.single.slug, 'alpha');
    expect(vault.value, isNotNull);
    expect(transport.calls.map((u) => u.path), [
      '/api/seller/dashboard',
      '/api/seller/stores',
    ]);
  });

  test('restore clears expired/cross-environment/corrupt sessions without network calls', () async {
    for (final value in [
      'bad',
      encodeSession(
        Session('fixture', instant.subtract(const Duration(seconds: 1))),
        config,
      ),
      jsonEncode({
        'version': 1,
        'binding': 'other',
        'token': 'fixture',
        'expires': instant.toIso8601String(),
      }),
    ]) {
      final vault = MemoryVault()..value = value;
      final transport = FakeTransport();
      final state = controller(vault, FakeIdentity(), transport);
      await state.restore();
      expect(state.signedIn, isFalse);
      expect(vault.value, isNull);
      expect(transport.calls, isEmpty);
      state.dispose();
    }
  });

  test('logout wins over a pending browser callback', () async {
    final identity = FakeIdentity()..pending = Completer();
    final vault = MemoryVault();
    final state = controller(vault, identity, FakeTransport());
    addTearDown(state.dispose);
    await state.restore();
    final login = state.signIn();
    await state.signOut(provider: false);
    identity.pending!.complete(session());
    await login;
    expect(state.signedIn, isFalse);
    expect(vault.value, isNull);
    expect(state.stores, isEmpty);
  });

  test(
    'logout queues deletion after an in-flight secure storage write',
    () async {
      final vault = MemoryVault()..writing = Completer();
      final state = controller(vault, FakeIdentity(), FakeTransport());
      addTearDown(state.dispose);
      await state.restore();
      final login = state.signIn();
      await Future<void>.delayed(Duration.zero);
      final logout = state.signOut(provider: false);
      vault.writing!.complete();
      await Future.wait([login, logout]);
      expect(vault.value, isNull);
      expect(state.signedIn, isFalse);
    },
  );

  test(
    'late API results cannot repopulate private labels after logout',
    () async {
      final transport = FakeTransport();
      final state = controller(MemoryVault(), FakeIdentity(), transport);
      addTearDown(state.dispose);
      await state.restore();
      await state.signIn();
      transport.pending = Completer();
      final detail = state.open(state.stores.single);
      await Future<void>.delayed(Duration.zero);
      await state.signOut(provider: false);
      transport.pending!.complete(storeJson('alpha'));
      await detail;
      expect(state.selected, isNull);
      expect(state.stores, isEmpty);
      expect(state.summary, isNull);
    },
  );

  test(
    '401 clears session; revoked membership clears cached store labels',
    () async {
      final vault = MemoryVault();
      final transport = FakeTransport();
      final state = controller(vault, FakeIdentity(), transport);
      addTearDown(state.dispose);
      await state.restore();
      await state.signIn();
      transport.status = 403;
      await state.open(state.stores.single);
      expect(state.stores, isEmpty);
      expect(state.selected, isNull);
      expect(state.signedIn, isTrue);
      transport.status = 401;
      await state.refresh();
      expect(state.signedIn, isFalse);
      expect(vault.value, isNull);
    },
  );

  test(
    'resume expiry clears session and provider failure preserves local logout',
    () async {
      var time = instant;
      final vault = MemoryVault();
      final identity = FakeIdentity()..failLogout = true;
      final state = controller(
        vault,
        identity,
        FakeTransport(),
        clock: () => time,
      );
      addTearDown(state.dispose);
      await state.restore();
      await state.signIn();
      await state.signOut();
      expect(state.signedIn, isFalse);
      expect(vault.value, isNull);
      expect(state.message, contains('Browser'));
      await state.signIn();
      time = instant.add(const Duration(minutes: 6));
      await state.checkExpiry();
      expect(state.signedIn, isFalse);
      expect(vault.value, isNull);
    },
  );
}
