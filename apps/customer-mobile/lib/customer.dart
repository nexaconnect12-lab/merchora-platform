import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';

import 'config.dart';
import 'catalog.dart';
import 'session.dart';

typedef Data = Map<String, dynamic>;

class Conflict implements Exception {}

class Unauthorized implements Exception {}

typedef Transport = Future<Data> Function(
  String token,
  String path,
  Data? body,
);

class Customer extends ChangeNotifier {
  final AppConfig config;
  final IdentityProvider provider;
  final SessionVault vault;
  final Transport? transport;
  Customer(this.config, this.provider, this.vault, {this.transport});
  static const linked = bool.fromEnvironment('CUSTOMER_SELLER_LINK');
  bool get sellerCatalog => linked || config.shopping;
  Data? shop;
  List<Product> products = [];
  Future<void> refreshCatalog() => _run(() async {
    shop = null;
    products = [];
    final data = await authorized('/catalog', null);
    final items = [for (final p in data['products']) Product(p)];
    if (items.any((p) => p.currency != 'THB' || p.options.isEmpty)) {
      throw const FormatException();
    }
    products = items;
    shop = data;
  });
  Data? account;
  int generation = 0;
  Data? get profile => account?['profile'] as Data?;
  Future<void> preferences([Data? input]) => _run(() async {
    final data = await authorized('/account', input);
    if (data['subject'] != account?['subject'] ||
        data['realm'] != config.realm) {
      throw Unauthorized();
    }
    account = data;
    message = input == null ? 'Profile refreshed.' : 'Preferences saved.';
  });
  List<Data> orders = [];
  List<Data> notices = [];
  int get unread => notices.fold<int>(
    0,
    (sum, n) => sum + (n['seen'] == true ? 0 : (n['unread'] as int? ?? 1)),
  );
  Data? timeline;
  Future<void> inbox({Data? read}) => _run(() async {
    timeline = null;
    if (read != null) {
      await authorized('/activity/read', {
        'confirmed': true,
        for (final k in ['key', 'orderId', 'storeNumber', 'revision'])
          k: read[k],
      });
    }
    final data = await authorized('/activity', null);
    notices = (data['notices'] as List).cast<Data>();
  });
  Future<void> inspectNotice(Data item) => _run(() async {
    timeline = null;
    final data = await authorized("/activity/${item['key']}", null);
    if (data['key'] != item['key'] || data['orderId'] != item['orderId']) {
      throw const FormatException();
    }
    timeline = data;
  });
  Future<void> markRead(String order) => sync(
    change: {
      'id': order,
      'action': 'read',
      'revision': orders.firstWhere((o) => o['id'] == order)['revision'],
    },
  );
  Future<Data> authorized(String path, Data? body) async {
    final session = _session;
    if (session == null || !signedIn) {
      throw Unauthorized();
    }
    final result = await _request(session.accessToken, path, body);
    if (session != _session || !signedIn) {
      throw Unauthorized();
    }
    return result;
  }

  Future<void> sync({Data? order, Data? change, VoidCallback? done}) =>
      _run(() async {
        final result = await authorized(
          change == null ? '/orders' : '/transition',
          change ?? order,
        );
        timeline = null;
        notices = ((result['notices'] ?? []) as List).cast<Data>();
        orders = (result['orders'] as List).cast<Data>();
        if (order != null && !orders.any((o) => o['id'] == order['id'])) {
          throw const FormatException();
        }
        done?.call();
        message = order == null ? '' : 'Test request saved. See Orders.';
      });
  Session? _session;
  Timer? _expiry;
  bool busy = false;
  String message = '';
  bool get signedIn =>
      account != null && _session?.validAt(DateTime.now().toUtc()) == true;
  Future<Data> _request(String token, String path, Data? body) async {
    const uuid =
        r'[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}';
    final splitRead =
        config.shopping &&
        (path == '/activity' ||
            RegExp(r'^/activity/[A-F0-9]{64}$').hasMatch(path) ||
            path == '/split/catalog' ||
            RegExp('^/split/$uuid\$').hasMatch(path));
    final splitWrite =
        config.shopping &&
        (path == '/activity/read' ||
            path == '/split' ||
            RegExp('^/split/$uuid/(cancel|charge|return)\$').hasMatch(path));
    if (!splitRead && !splitWrite && !RegExp(r'^/[a-z-]+$').hasMatch(path)) {
      throw ArgumentError();
    }
    if (!config.localHttp) {
      final read =
          body == null &&
          (splitRead ||
              path == '/account' ||
              config.shopping && (path == '/catalog' || path == '/orders'));
      final write =
          config.shopping &&
          body != null &&
          body['confirmed'] == true &&
          (splitWrite ||
              path == '/orders' ||
              path == '/transition' &&
                  const {'accept', 'cancel'}.contains(body['action']));
      if (!read && !write) throw StateError('Unsupported Customer request');
      path = '/api/customer$path';
    }
    if (transport != null) return transport!(token, path, body);
    final client = HttpClient()..findProxy = (_) => 'DIRECT';
    try {
      final request = await client
          .openUrl(body == null ? 'GET' : 'POST', config.api.resolve(path))
          .timeout(const Duration(seconds: 6));
      request.followRedirects = false;
      request.headers.set(HttpHeaders.authorizationHeader, 'Bearer $token');
      if (body != null) {
        request.headers.contentType = ContentType.json;
        request.write(jsonEncode(body));
      }
      final response = await request.close().timeout(
        const Duration(seconds: 8),
      );
      if (response.statusCode == 401 || response.statusCode == 403) {
        throw Unauthorized();
      }
      if (response.statusCode == 409) {
        throw Conflict();
      }
      if (response.statusCode != 200) throw const FormatException();
      final bytes = <int>[];
      await for (final block in response.timeout(const Duration(seconds: 6))) {
        if (bytes.length + block.length >
            (config.shopping ? 4194304 : 262144)) {
          throw const FormatException();
        }
        bytes.addAll(block);
      }
      final decoded = jsonDecode(utf8.decode(bytes));
      return path == '/api/customer/split/catalog'
          ? {'stores': decoded}
          : decoded as Data;
    } finally {
      client.close(force: true);
    }
  }

  Future<Data> split(String path, [Data? body]) async {
    if (!config.shopping || !path.startsWith('/split')) {
      throw StateError('Private shopping only');
    }
    try {
      return await authorized(path, body);
    } on Unauthorized {
      if (signedIn) {
        _forget();
        notifyListeners();
        await vault.clear();
      }
      rethrow;
    }
  }

  void _forget() {
    _expiry?.cancel();
    generation++;
    account = null;
    orders = [];
    shop = null;
    products = [];
    notices = [];
    timeline = null;
    _session = null;
  }

  Future<void> _run(Future<void> Function() task) async {
    if (busy) return;
    busy = true;
    message = '';
    notifyListeners();
    try {
      await task();
    } on Conflict {
      message =
          'Check availability or refresh your information before retrying.';
    } on Unauthorized {
      _forget();
      message = 'Session ended. Sign in again.';
      try {
        await vault.clear();
      } catch (_) {
        message = 'Secure storage unavailable.';
      }
    } catch (_) {
      message = 'Private service unavailable. Please try again.';
    } finally {
      busy = false;
      notifyListeners();
    }
  }

  Future<void> login({bool restore = false}) => _run(() async {
    Session? session;
    if (restore) {
      final saved = await vault.read();
      if (saved == null) return;
      try {
        session = decodeSession(saved, config, DateTime.now().toUtc());
      } catch (_) {
        await vault.clear();
        return;
      }
    } else {
      session = await provider.signIn();
    }
    if (session == null) return;
    final data = await _request(session.accessToken, '/account', null);
    if (data['subject'] is! String ||
        (data['subject'] as String).trim().isEmpty ||
        (config.localHttp
            ? data['realm'] != config.realm
            : data['issuer'] != config.issuer.toString())) {
      throw Unauthorized();
    }
    final history = config.localHttp || config.shopping
        ? await _request(session.accessToken, '/orders', null)
        : <String, dynamic>{'orders': <Data>[]};
    final initial = (history['orders'] as List).cast<Data>();
    await vault.write(encodeSession(session, config));
    final left = session.expires.difference(DateTime.now().toUtc());
    if (left <= Duration.zero) throw Unauthorized();
    _session = session;
    account = data;
    notices = ((history['notices'] ?? []) as List).cast<Data>();
    orders = initial;
    _expiry = Timer(left, () {
      _forget();
      message = 'Session expired.';
      notifyListeners();
    });
  });
  Future<void> logout() => _run(() async {
    _forget();
    notifyListeners();
    await vault.clear();
    try {
      await provider.signOut();
    } catch (_) {
      message = 'Signed out locally. Browser sign-out was not confirmed.';
    }
  });
  @override
  void dispose() {
    _expiry?.cancel();
    super.dispose();
  }
}
