import 'dart:async';

import 'package:flutter/foundation.dart';

import 'config.dart';
import 'session.dart';
import 'store_api.dart';

class SellerController extends ChangeNotifier {
  final AppConfig config;
  final IdentityProvider identity;
  final SessionVault vault;
  final StoreApi api;
  final DateTime Function() now;
  Session? _session;
  Timer? _expiry;
  int _epoch = 0;
  bool _disposed = false;
  // Serializes persistence so a late sign-in write cannot undo logout deletion.
  Future<void> _storage = Future.value();
  bool busy = true;
  String? message;
  StoreSummary? summary;
  List<SellerStore> stores = [];
  String? next;
  SellerStore? selected;
  bool get signedIn => _session != null;

  SellerController(
    this.config,
    this.identity,
    this.vault,
    this.api, {
    DateTime Function()? clock,
  }) : now = clock ?? DateTime.now;

  void _emit() {
    if (!_disposed) notifyListeners();
  }

  bool _current(int epoch) => !_disposed && epoch == _epoch;
  Future<void> _persist(Future<void> Function() action) {
    final operation = _storage.then((_) => action());
    _storage = operation.catchError((Object _) {});
    return operation;
  }

  Future<void> restore() async {
    final epoch = ++_epoch;
    try {
      final value = await vault.read();
      if (!_current(epoch)) return;
      if (value != null) _accept(decodeSession(value, config, now()));
    } catch (_) {
      if (!_current(epoch)) return;
      try {
        await _persist(vault.clear);
      } catch (_) {
        message = 'Secure storage is unavailable. Close the app and try again.';
      }
    }
    if (!_current(epoch)) return;
    busy = false;
    _emit();
    if (signedIn) await refresh();
  }

  void _accept(Session session) {
    _session = session;
    _expiry?.cancel();
    _expiry = Timer(session.expires.difference(now()), () {
      unawaited(signOut(provider: false));
    });
  }

  Future<void> signIn() async {
    if (busy || signedIn) return;
    final epoch = ++_epoch;
    busy = true;
    message = null;
    _emit();
    try {
      final session = await identity.signIn();
      if (!_current(epoch)) return;
      if (session != null) {
        if (!session.validAt(now()) ||
            session.expires.isAfter(now().add(const Duration(minutes: 30)))) {
          throw const FormatException('Invalid lifetime');
        }
        await _persist(() => vault.write(encodeSession(session, config)));
        if (!_current(epoch)) return;
        _accept(session);
      } else {
        message = 'Sign-in cancelled.';
      }
    } catch (_) {
      if (!_current(epoch)) return;
      try {
        await _persist(vault.clear);
      } catch (_) {}
      if (!_current(epoch)) return;
      message = 'Sign-in could not finish. Please try again.';
    }
    if (!_current(epoch)) return;
    busy = false;
    _emit();
    if (signedIn) await refresh();
  }

  Future<void> signOut({bool provider = true}) async {
    final epoch = ++_epoch;
    _expiry?.cancel();
    _session = null;
    summary = null;
    stores = [];
    next = null;
    selected = null;
    busy = true;
    message = null;
    _emit();
    try {
      await _persist(vault.clear);
    } catch (_) {
      if (_current(epoch)) message = 'Secure storage could not be cleared. Close the app and clear its data before sharing this device.';
    }
    if (provider && _current(epoch)) {
      try {
        await identity.signOut();
      } catch (_) {
        if (_current(epoch)) {
          message ??=
              'Signed out of this app. Browser sign-out did not finish.';
        }
      }
    }
    if (!_current(epoch)) return;
    busy = false;
    _emit();
  }

  Future<void> checkExpiry() async {
    if (_session != null && !_session!.validAt(now())) {
      await signOut(provider: false);
    }
  }

  Future<void> _load(
    Future<void> Function(String token, int epoch) action,
  ) async {
    await checkExpiry();
    if (busy || _session == null) return;
    final epoch = _epoch;
    busy = true;
    message = null;
    _emit();
    try {
      await action(_session!.accessToken, epoch);
    } on ApiFailure catch (error) {
      if (!_current(epoch)) return;
      if (error.status == 401) {
        final logoutEpoch = _epoch + 1;
        await signOut(provider: false);
        if (!_current(logoutEpoch) || signedIn) return;
        message = 'Your session ended. Please sign in again.';
        _emit();
        return;
      }
      if (error.status == 403 || error.status == 404) {
        // Withdraw cached labels when membership no longer authorizes this view.
        selected = null;
        stores = [];
        summary = null;
        next = null;
      }
      message =
          'This information is unavailable. Refresh your stores and try again.';
    } catch (_) {
      if (_current(epoch)) {
        message = 'Could not load stores. Check your connection and try again.';
      }
    }
    if (!_current(epoch)) return;
    busy = false;
    _emit();
  }

  Future<void> refresh() => _load((token, epoch) async {
    // Drop old private labels before rechecking current authorization.
    stores = [];
    summary = null;
    selected = null;
    next = null;
    final results = await Future.wait<Object>([
      api.summary(token),
      api.list(token),
    ]);
    if (!_current(epoch)) return;
    summary = results[0] as StoreSummary;
    final page = results[1] as StorePage;
    stores = page.stores;
    next = page.next;
  });

  Future<void> loadMore() => _load((token, epoch) async {
    if (next == null) return;
    final page = await api.list(token, after: next);
    if (!_current(epoch)) return;
    stores = [...stores, ...page.stores];
    next = page.next;
  });

  Future<void> open(SellerStore store) => _load((token, epoch) async {
    selected = null;
    final result = await api.detail(token, store);
    if (_current(epoch)) selected = result;
  });

  void closeDetail() {
    selected = null;
    _emit();
  }

  @override
  void dispose() {
    _disposed = true;
    ++_epoch;
    _expiry?.cancel();
    _session = null;
    super.dispose();
  }
}
