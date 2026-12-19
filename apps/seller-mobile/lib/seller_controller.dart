import 'dart:async';

import 'package:flutter/foundation.dart';

import 'config.dart';
import 'session.dart';
import 'store_api.dart';
import 'onboarding_api.dart';
import 'store_settings_api.dart';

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
  bool setupOpen = false;
  bool setupReady = false;
  AccountProfile? accountProfile;
  SellerProfile? sellerProfile;
  SellerStore? createdStore;
  bool storeCreationNeedsReview = false;
  bool settingsOpen = false, settingsNeedsReview = false, settingsSaved = false;
  SellerStore? settingsStore;
  StoreSettings? settingsSnapshot, latestSettings;

  void _clearSettings() {
    settingsOpen = false;
    settingsNeedsReview = false;
    settingsSaved = false;
    settingsStore = null;
    settingsSnapshot = null;
    latestSettings = null;
  }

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
    setupOpen = false;
    setupReady = false;
    accountProfile = null;
    sellerProfile = null;
    createdStore = null;
    storeCreationNeedsReview = false;
    _clearSettings();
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
    Future<void> Function(String token, int epoch) action, {
    bool setup = false,
    bool creatingStore = false,
    bool editingSettings = false,
  }) async {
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
        accountProfile = null;
        sellerProfile = null;
        setupReady = false;
        createdStore = null;
        _clearSettings();
      }
      if (setup && error.status != 400 && error.status != 429) {
        setupReady = false;
      }
      if (creatingStore && error.status != 400 && error.status != 429) {
        storeCreationNeedsReview = true;
      }
      if (editingSettings && error.status != 400 && error.status != 429) {
        settingsNeedsReview = true;
        latestSettings = null;
      }
      message = editingSettings
          ? switch (error.status) {
              400 => 'Check the text limits and supported country, currency and language codes.',
              409 => 'Settings changed in another save. Your edits are kept. Load current settings to compare before choosing how to continue.',
              429 => 'Too many requests. Wait before trying again.',
              403 || 404 => 'Store settings are unavailable. Refresh your stores to check access.',
              _ => 'Settings are unavailable. Load current settings before retrying.',
            }
          : creatingStore
          ? (createdStore != null
                ? 'Store created. The store list could not refresh; review stores and ownership before continuing.'
                : switch (error.status) {
                    400 => 'Check the store name and slug. Use a name of 1–160 characters and a slug of 3–63 letters, digits or single hyphens.',
                    409 => 'This slug is unavailable or conflicts with an existing store. Your entries have been kept. Review stores and ownership before retrying.',
                    429 => 'Too many requests. Wait before trying again.',
                    _ => 'Store creation is unavailable. Review stores and ownership before retrying.',
                  })
          : setup
          ? switch (error.status) {
              400 => 'Check the business name: use 1–160 characters without control characters.',
              409 => 'Setup changed or already exists. Refresh setup to review the current account and business before retrying. Your entry has been kept.',
              429 => 'Too many requests. Wait before refreshing setup or trying again.',
              _ => 'Setup is unavailable. Refresh setup and try again.',
            }
          : 'This information is unavailable. Refresh your stores and try again.';
    } catch (_) {
      if (_current(epoch)) {
        if (editingSettings) {
          settingsNeedsReview = true;
          latestSettings = null;
        }
        if (creatingStore) storeCreationNeedsReview = true;
        message = editingSettings
            ? 'The settings result is uncertain. Your edits are kept. Load current settings to compare before retrying.'
            : creatingStore
            ? (createdStore != null
                  ? 'Store created. The store list could not refresh; review stores and ownership before continuing.'
                  : 'The result is uncertain. Review stores and ownership before retrying. Your entries have been kept.')
            : setup
            ? 'Setup could not finish. Refresh setup to check whether it was saved before retrying.'
            : 'Could not load stores. Check your connection and try again.';
        if (setup) setupReady = false;
      }
    }
    if (!_current(epoch)) return;
    busy = false;
    _emit();
  }

  Future<void> refresh() => _load(_readStores);

  Future<void> _readStores(String token, int epoch) async {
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
  }

  OnboardingApi get _onboarding => OnboardingApi(config, api.transport);

  Future<void> openSetup() async {
    if (busy || !signedIn) return;
    setupOpen = true;
    await refreshSetup();
  }

  Future<void> refreshSetup() => _load(_readSetup, setup: true);

  Future<void> _readSetup(String token, int epoch) async {
    setupReady = false;
    accountProfile = null;
    sellerProfile = null;
    final account = await _onboarding.account(token);
    if (!_current(epoch)) return;
    final seller = account == null ? null : await _onboarding.seller(token);
    if (!_current(epoch)) return;
    accountProfile = account;
    sellerProfile = seller;
    if (seller == null) createdStore = null;
    setupReady = true;
  }

  Future<void> reviewStoreCreation() => _load(
    (token, epoch) async {
      await _readSetup(token, epoch);
      if (!_current(epoch)) return;
      await _readStores(token, epoch);
      if (!_current(epoch)) return;
      final receipt = createdStore;
      if (receipt != null) await api.detail(token, receipt);
      if (_current(epoch)) storeCreationNeedsReview = false;
    },
    setup: true,
    creatingStore: true,
  );

  Future<void> createStore(String name, String slug) async {
    if (!setupOpen ||
        !setupReady ||
        sellerProfile == null ||
        createdStore != null ||
        storeCreationNeedsReview) {
      return;
    }
    await _load(
      (token, epoch) async {
        final tenant = sellerProfile!.tenantId;
        final result = await api.create(
          token,
          tenantId: tenant,
          name: name,
          slug: slug,
        );
        if (!_current(epoch)) return;
        createdStore = result;
        await _readStores(token, epoch);
      },
      setup: true,
      creatingStore: true,
    );
  }

  void createAnotherStore() {
    if (busy ||
        storeCreationNeedsReview ||
        !setupReady ||
        sellerProfile == null) {
      return;
    }
    createdStore = null;
    message = null;
    _emit();
  }

  Future<void> createAccount() async {
    if (!setupOpen || !setupReady || accountProfile != null) return;
    await _load((token, epoch) async {
      final result = await _onboarding.createAccount(token);
      if (!_current(epoch)) return;
      final seller = await _onboarding.seller(token);
      if (_current(epoch)) {
        accountProfile = result;
        sellerProfile = seller;
      }
    }, setup: true);
  }

  Future<void> createSeller(String businessName) async {
    if (!setupOpen ||
        !setupReady ||
        accountProfile == null ||
        sellerProfile != null) {
      return;
    }
    await _load((token, epoch) async {
      final result = await _onboarding.createSeller(token, businessName);
      if (_current(epoch)) sellerProfile = result;
    }, setup: true);
  }

  void closeSetup() {
    if (busy) return;
    setupOpen = false;
    setupReady = false;
    accountProfile = null;
    sellerProfile = null;
    createdStore = null;
    storeCreationNeedsReview = false;
    message = null;
    _emit();
  }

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

  StoreSettingsApi get _settingsApi => StoreSettingsApi(config, api.transport);

  Future<void> openSettings() async {
    final store = selected;
    if (busy || !signedIn || store == null || settingsOpen) return;
    _clearSettings();
    settingsStore = store;
    settingsOpen = true;
    await loadCurrentSettings();
  }

  Future<void> loadCurrentSettings() async {
    final store = settingsStore;
    if (busy || !settingsOpen || store == null) return;
    settingsSaved = false;
    settingsNeedsReview = true;
    latestSettings = null;
    await _load((token, epoch) async {
      final result = await _settingsApi.read(token, store);
      if (!_current(epoch)) return;
      if (settingsSnapshot == null) {
        settingsSnapshot = result;
        settingsNeedsReview = false;
      } else {
        latestSettings = result;
      }
    }, editingSettings: true);
  }

  void useCurrentSettingsRevision() {
    if (busy || !settingsOpen || latestSettings == null) return;
    settingsSnapshot = latestSettings;
    latestSettings = null;
    settingsNeedsReview = false;
    settingsSaved = false;
    message = null;
    _emit();
  }

  Future<void> saveSettings(SettingsValues values) async {
    final store = settingsStore;
    final base = settingsSnapshot;
    if (busy ||
        !settingsOpen ||
        store == null ||
        base == null ||
        settingsNeedsReview) {
      return;
    }
    settingsSaved = false;
    await _load((token, epoch) async {
      final result = await _settingsApi.replace(
        token,
        store,
        base.revision,
        values,
      );
      if (!_current(epoch)) return;
      settingsSnapshot = result;
      settingsSaved = true;
      latestSettings = null;
      message = 'Settings saved. The store remains unpublished.';
    }, editingSettings: true);
  }

  void closeSettings() {
    if (busy) return;
    _clearSettings();
    message = null;
    _emit();
  }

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
    _clearSettings();
    super.dispose();
  }
}
