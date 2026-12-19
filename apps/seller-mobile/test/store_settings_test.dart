import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:seller/store_api.dart';
import 'package:seller/store_settings_api.dart';

import 'security_test.dart' as fixture;

Map<String, String> values({
  String description = 'Saved description',
  String policy = 'Private saved policy',
}) => {
  'description': description,
  'businessCountry': 'SG',
  'defaultCurrency': 'SGD',
  'preferredLanguage': 'en',
  'deliveryPolicy': policy,
  'returnPolicy': '',
  'cancellationPolicy': '',
};
Map<String, dynamic> settings({
  int revision = 1,
  Map<String, String>? fields,
}) => {
  'tenantId': fixture.storeJson('alpha')['tenantId'],
  'storeId': fixture.storeJson('alpha')['id'],
  'revision': revision,
  ...(fields ?? values()),
};

class SettingsTransport extends fixture.FakeTransport
    implements JsonReplacementTransport {
  Map<String, dynamic> current = settings();
  Map<String, dynamic>? responseOverride;
  final writes = <({Uri uri, Map<String, Object> body})>[];
  int? writeStatus, readStatus;
  Completer<Object?>? reading, writing;
  @override
  Future<Object?> get(Uri uri, String token) async {
    if (!uri.path.endsWith('/configuration')) return super.get(uri, token);
    calls.add(uri);
    if (readStatus != null) throw ApiFailure(readStatus!);
    if (reading != null) return reading!.future;
    return Map<String, dynamic>.from(current);
  }

  @override
  Future<Object?> put(
    Uri uri,
    String token, {
    required Map<String, Object> body,
  }) async {
    writes.add((uri: uri, body: body));
    if (writeStatus != null) throw ApiFailure(writeStatus!);
    if (writing != null) return writing!.future;
    if (responseOverride != null) return responseOverride;
    if (body['expectedRevision'] != current['revision']) {
      throw const ApiFailure(409);
    }
    current = settings(
      revision: (current['revision'] as int) + 1,
      fields: {
        for (final field in settingsFields) field: body[field] as String,
      },
    );
    return current;
  }
}

void main() {
  test('settings reads are explicit and replacement is revision-bound, scoped and duplicate-safe', () async {
    final transport = SettingsTransport();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    await state.open(state.stores.first);
    expect(
      transport.calls.any((uri) => uri.path.endsWith('/configuration')),
      isFalse,
    );
    await state.openSettings();
    final reads = transport.calls.length;
    await state.openSettings();
    expect(transport.calls.length, reads);
    expect(
      state.settingsSnapshot!.values.fields['deliveryPolicy'],
      'Private saved policy',
    );
    expect(transport.writes, isEmpty);
    final draft = SettingsValues(
      values(description: ' New\r\ntext ', policy: ''),
    );
    await Future.wait([state.saveSettings(draft), state.saveSettings(draft)]);
    expect(transport.writes.length, 1);
    expect(
      transport.writes.single.uri.path,
      '/api/tenants/22222222-2222-2222-2222-222222222222/stores/11111111-1111-1111-1111-111111111111/configuration',
    );
    expect(transport.writes.single.body, {
      'expectedRevision': 1,
      ...values(description: 'New\ntext', policy: ''),
    });
    expect(state.settingsSnapshot!.revision, 2);
    expect(state.settingsSaved, isTrue);
    expect(state.selected!.publicationStatus, 'Unpublished');
    state.closeSettings();
    expect(state.settingsSnapshot, isNull);
    expect(state.latestSettings, isNull);
  });

  test('conflicts preserve the base until explicit current-revision selection and never auto-retry', () async {
    final transport = SettingsTransport();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    await state.open(state.stores.first);
    await state.openSettings();
    transport.current = settings(
      revision: 2,
      fields: values(policy: 'Other save'),
    );
    final draft = SettingsValues(values(policy: 'My draft'));
    await state.saveSettings(draft);
    expect(state.settingsNeedsReview, isTrue);
    expect(state.settingsSnapshot!.revision, 1);
    await state.saveSettings(draft);
    expect(transport.writes.length, 1);
    await state.loadCurrentSettings();
    expect(state.latestSettings!.revision, 2);
    expect(state.settingsSnapshot!.revision, 1);
    expect(transport.writes.length, 1);
    state.useCurrentSettingsRevision();
    expect(state.settingsSnapshot!.revision, 2);
    expect(transport.writes.length, 1);
    await state.saveSettings(draft);
    expect(transport.writes.last.body['expectedRevision'], 2);
    expect(state.settingsSnapshot!.values.fields['deliveryPolicy'], 'My draft');
  });

  test('uncertain committed writes require readback without claiming failure or resubmitting', () async {
    final transport = SettingsTransport();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    addTearDown(state.dispose);
    await state.restore();
    await state.signIn();
    await state.open(state.stores.first);
    await state.openSettings();
    transport.writing = Completer<Object?>();
    final draft = SettingsValues(values(policy: 'Possibly saved'));
    final pending = state.saveSettings(draft);
    await Future<void>.delayed(Duration.zero);
    transport.current = settings(revision: 2, fields: draft.fields);
    transport.writing!.completeError(
      const FormatException('private response never shown'),
    );
    await pending;
    expect(state.settingsNeedsReview, isTrue);
    expect(state.message, contains('uncertain'));
    expect(state.message, isNot(contains('private response')));
    await state.saveSettings(draft);
    await state.loadCurrentSettings();
    expect(
      state.latestSettings!.values.fields['deliveryPolicy'],
      'Possibly saved',
    );
    expect(transport.writes.length, 1);
  });

  test('unsupported codes, text bounds, controls and revision limits fail before writes', () async {
    final transport = SettingsTransport();
    final api = StoreSettingsApi(fixture.config, transport);
    final store = SellerStore.fromJson(fixture.storeJson('alpha'));
    for (final change in [
      {'description': 'x' * 2001},
      {'deliveryPolicy': 'x' * 4001},
      {'returnPolicy': 'bad\u0000'},
      {'cancellationPolicy': '\u0085'},
      {'businessCountry': 'XX'},
      {'defaultCurrency': 'ZZZ'},
      {'preferredLanguage': 'zz'},
    ]) {
      await expectLater(
        api.replace(
          'fixture-only',
          store,
          1,
          SettingsValues({...values(), ...change}),
        ),
        throwsFormatException,
      );
    }
    for (final revision in [-1, maxSettingsRevision]) {
      await expectLater(
        api.replace('fixture-only', store, revision, SettingsValues(values())),
        throwsFormatException,
      );
    }
    expect(transport.writes, isEmpty);
    expect(
      SettingsValues(values(description: 'x' * 2000, policy: 'x' * 4000))
          .normalized()
          .fields['description']!
          .length,
      2000,
    );
  });

  test('initial settings are empty and private response identity/facts/revision must match', () async {
    final transport = SettingsTransport()
      ..current = settings(
        revision: 0,
        fields: {for (final field in settingsFields) field: ''},
      );
    final api = StoreSettingsApi(fixture.config, transport);
    final store = SellerStore.fromJson(fixture.storeJson('alpha'));
    expect((await api.read('fixture-only', store)).revision, 0);
    expect(
      (await api.replace(
        'fixture-only',
        store,
        0,
        SettingsValues(values()),
      )).revision,
      1,
    );
    for (final change in [
      {'storeId': '66666666-6666-6666-6666-666666666666'},
      {'tenantId': '66666666-6666-6666-6666-666666666666'},
      {'revision': 1.5},
      {'revision': maxSettingsRevision + 1},
      {'revision': 7},
      {'deliveryPolicy': 'Different fact'},
    ]) {
      transport.responseOverride = {...settings(revision: 2), ...change};
      await expectLater(
        api.replace('fixture-only', store, 1, SettingsValues(values())),
        throwsFormatException,
      );
    }
  });

  test('logout wins pending private reads and writes without retaining policy data', () async {
    for (final phase in ['read', 'write']) {
      final transport = SettingsTransport();
      final vault = fixture.MemoryVault();
      final state = fixture.controller(
        vault,
        fixture.FakeIdentity(),
        transport,
      );
      await state.restore();
      await state.signIn();
      await state.open(state.stores.first);
      Future<void> pending;
      if (phase == 'read') {
        transport.reading = Completer<Object?>();
        pending = state.openSettings();
      } else {
        await state.openSettings();
        transport.writing = Completer<Object?>();
        pending = state.saveSettings(SettingsValues(values()));
      }
      await Future<void>.delayed(Duration.zero);
      await state.signOut(provider: false);
      if (phase == 'read') {
        transport.reading!.complete(settings());
      } else {
        transport.writing!.complete(settings(revision: 2));
      }
      await pending;
      expect(state.settingsSnapshot, isNull);
      expect(state.latestSettings, isNull);
      expect(state.settingsStore, isNull);
      expect(state.settingsOpen, isFalse);
      expect(vault.value, isNull);
      state.dispose();
    }
  });

  test('401/403/404 withdraw private policies and cannot issue another settings write', () async {
    for (final status in [401, 403, 404]) {
      final transport = SettingsTransport();
      final state = fixture.controller(
        fixture.MemoryVault(),
        fixture.FakeIdentity(),
        transport,
      );
      await state.restore();
      await state.signIn();
      await state.open(state.stores.first);
      await state.openSettings();
      transport.writeStatus = status;
      await state.saveSettings(SettingsValues(values()));
      expect(state.settingsSnapshot, isNull);
      expect(state.latestSettings, isNull);
      expect(state.settingsOpen, isFalse);
      expect(state.settingsStore, isNull);
      await state.saveSettings(SettingsValues(values()));
      expect(transport.writes.length, 1);
      if (status == 401) expect(state.signedIn, isFalse);
      state.dispose();
    }
  });

  test('native PUT sends integer revisions and bounded UTF-8 JSON without following redirects', () async {
    final server = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
    addTearDown(() => server.close(force: true));
    final observed = <({String method, String? contentType, Object? body})>[];
    server.listen((request) async {
      observed.add((
        method: request.method,
        contentType: request.headers.contentType?.mimeType,
        body: jsonDecode(await utf8.decoder.bind(request).join()),
      ));
      if (request.uri.path == '/redirect') {
        request.response.statusCode = 307;
        request.response.headers.set('location', '/must-not-receive-token');
      } else {
        request.response.headers.contentType = ContentType.json;
        request.response.write('{}');
      }
      await request.response.close();
    });
    final transport = NativeJsonTransport();
    final origin = 'http://127.0.0.1:${server.port}';
    final body = <String, Object>{
      'expectedRevision': 7,
      ...values(policy: '商店' * 1500),
    };
    await transport.put(
      Uri.parse('$origin/settings'),
      'fixture-only',
      body: body,
    );
    expect(observed.single.method, 'PUT');
    expect(observed.single.contentType, 'application/json');
    expect(observed.single.body, body);
    await expectLater(
      transport.put(Uri.parse('$origin/redirect'), 'fixture-only', body: body),
      throwsA(isA<ApiFailure>().having((e) => e.status, 'status', 307)),
    );
    expect(observed.length, 2);
    await expectLater(
      transport.put(
        Uri.parse('$origin/large'),
        'fixture-only',
        body: {'description': 'x' * 65536},
      ),
      throwsFormatException,
    );
    expect(observed.length, 2);
  });
}
