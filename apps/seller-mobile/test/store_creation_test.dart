import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:seller/store_api.dart';

import 'security_test.dart' as fixture;
import 'onboarding_test.dart' as setup;

const tenant = '55555555-5555-5555-5555-555555555555';
Map<String, dynamic> created([
  String name = 'Private store',
  String slug = 'private-store',
]) => {...fixture.storeJson(slug), 'tenantId': tenant, 'name': name};

class CreationTransport extends setup.SetupTransport {
  Map<String, dynamic>? saved, responseOverride;
  bool failRefresh = false;
  CreationTransport() {
    profile = setup.account();
    business = setup.seller();
    page = {'items': [], 'nextAfterSlug': null};
  }
  void commit(Map<String, dynamic> value) {
    saved = value;
    page = {
      'items': [value],
      'nextAfterSlug': null,
    };
  }

  @override
  Future<Object?> get(Uri uri, String token) async {
    if (uri.path == '/api/seller/dashboard') {
      calls.add(uri);
      if (failRefresh) throw const ApiFailure(503);
      return {
        'totalStores': saved == null ? 0 : 1,
        'configuredStores': 0,
        'unconfiguredStores': saved == null ? 0 : 1,
      };
    }
    if (uri.path.startsWith('/api/tenants/') && saved != null) {
      calls.add(uri);
      return saved;
    }
    return super.get(uri, token);
  }

  @override
  Future<Object?> post(
    Uri uri,
    String token, {
    Map<String, String>? body,
  }) async {
    if (!uri.path.endsWith('/stores')) {
      return super.post(uri, token, body: body);
    }
    writes.add((uri: uri, body: body));
    if (writeStatus != null) throw ApiFailure(writeStatus!);
    if (writing != null) return writing!.future;
    if (responseOverride != null) return responseOverride;
    if (saved == null) commit(created(body!['name']!, body['slug']!));
    return saved;
  }
}

void main() {
  test('store creation requires explicit setup and current seller; duplicate taps refresh one unpublished store', () async {
    final transport = CreationTransport();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.createStore('Private store', 'private-store');
    await state.restore();
    await state.signIn();
    expect(transport.writes, isEmpty);
    transport.business = null;
    await state.openSetup();
    await state.createStore('Private store', 'private-store');
    expect(transport.writes, isEmpty);
    transport.business = setup.seller();
    await state.refreshSetup();
    await Future.wait([
      state.createStore(' Private store ', ' PRIVATE-STORE '),
      state.createStore('Private store', 'private-store'),
    ]);
    expect(transport.writes.length, 1);
    expect(
      transport.writes.single.uri.toString(),
      'https://api.example/api/tenants/$tenant/stores',
    );
    expect(transport.writes.single.body, {
      'name': 'Private store',
      'slug': 'private-store',
    });
    expect(state.createdStore!.publicationStatus, 'Unpublished');
    expect(state.stores.single.slug, 'private-store');
    expect(state.summary!.total, 1);
    await state.createStore('Another', 'another-store');
    expect(transport.writes.length, 1);
  });

  test('invalid names, slugs and tenant paths fail before network', () async {
    final transport = CreationTransport();
    final api = StoreApi(fixture.config, transport);
    for (final name in ['', ' ', 'x' * 161, 'name\n', '\u0085']) {
      await expectLater(
        api.create(
          'fixture-only',
          tenantId: tenant,
          name: name,
          slug: 'valid-store',
        ),
        throwsFormatException,
      );
    }
    for (final slug in [
      'ab',
      'x' * 64,
      '-bad',
      'bad-',
      'bad--slug',
      '../store',
      'bad slug',
      '商店名',
    ]) {
      await expectLater(
        api.create('fixture-only', tenantId: tenant, name: 'Name', slug: slug),
        throwsFormatException,
      );
    }
    for (final id in ['../foreign', '00000000-0000-0000-0000-000000000000']) {
      await expectLater(
        api.create(
          'fixture-only',
          tenantId: id,
          name: 'Name',
          slug: 'valid-store',
        ),
        throwsFormatException,
      );
    }
    expect(transport.writes, isEmpty);
  });

  test('mismatched tenant, facts and publication state are never accepted as success', () async {
    final transport = CreationTransport();
    final api = StoreApi(fixture.config, transport);
    for (final change in [
      {'tenantId': '66666666-6666-6666-6666-666666666666'},
      {'name': 'Different'},
      {'slug': 'different'},
      {'publicationStatus': 'Published'},
      {'id': '00000000-0000-0000-0000-000000000000'},
    ]) {
      transport.responseOverride = {...created(), ...change};
      await expectLater(
        api.create(
          'fixture-only',
          tenantId: tenant,
          name: 'Private store',
          slug: 'private-store',
        ),
        throwsFormatException,
      );
    }
  });

  test('conflicts require review and uncertain committed requests retry idempotently', () async {
    final transport = CreationTransport();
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
    await state.createStore('Private store', 'private-store');
    expect(state.message, contains('entries have been kept'));
    expect(state.storeCreationNeedsReview, isTrue);
    await state.createStore('Private store', 'private-store');
    expect(transport.writes.length, 1);
    transport.writeStatus = null;
    await state.reviewStoreCreation();
    transport.writing = Completer<Object?>();
    final pending = state.createStore('Private store', 'private-store');
    await Future<void>.delayed(Duration.zero);
    transport.commit(created());
    transport.writing!.completeError(
      const FormatException('private response must not escape'),
    );
    await pending;
    expect(state.message, contains('result is uncertain'));
    expect(state.message, isNot(contains('private response')));
    expect(state.createdStore, isNull);
    await state.reviewStoreCreation();
    expect(state.stores.single.slug, 'private-store');
    transport.writing = null;
    await state.createStore('Private store', 'private-store');
    expect(state.createdStore!.id, transport.saved!['id']);
    expect(state.stores.length, 1);
  });

  test('a failed list refresh preserves confirmed creation and cannot send another POST', () async {
    final transport = CreationTransport();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    await state.openSetup();
    transport.failRefresh = true;
    await state.createStore('Private store', 'private-store');
    expect(state.createdStore!.name, 'Private store');
    expect(state.message, contains('Store created.'));
    await state.createStore('Private store', 'private-store');
    expect(transport.writes.length, 1);
    transport.failRefresh = false;
    await state.reviewStoreCreation();
    expect(state.storeCreationNeedsReview, isFalse);
    expect(state.stores.single.name, 'Private store');
    expect(transport.writes.length, 1);
  });

  test('logout wins a pending store write without issuing subsequent private reads', () async {
    final transport = CreationTransport();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    await state.openSetup();
    transport.writing = Completer<Object?>();
    final pending = state.createStore('Private store', 'private-store');
    await Future<void>.delayed(Duration.zero);
    final reads = transport.calls.length;
    await state.signOut(provider: false);
    transport.writing!.complete(created());
    await pending;
    expect(state.signedIn, isFalse);
    expect(state.createdStore, isNull);
    expect(state.stores, isEmpty);
    expect(transport.calls.length, reads);
  });

  test('401 clears sessions and 403 withdraws cached ownership without retrying grants', () async {
    for (final status in [401, 403]) {
      final transport = CreationTransport();
      final state = fixture.controller(
        fixture.MemoryVault(),
        fixture.FakeIdentity(),
        transport,
      );
      await state.restore();
      await state.signIn();
      await state.openSetup();
      transport.writeStatus = status;
      await state.createStore('Private store', 'private-store');
      expect(state.sellerProfile, isNull);
      expect(state.accountProfile, isNull);
      expect(state.createdStore, isNull);
      expect(state.stores, isEmpty);
      if (status == 401) expect(state.signedIn, isFalse);
      await state.createStore('Private store', 'private-store');
      expect(transport.writes.length, 1);
      state.dispose();
    }
  });
}
