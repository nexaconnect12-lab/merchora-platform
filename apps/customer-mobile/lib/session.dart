import 'dart:convert';

import 'package:flutter_appauth/flutter_appauth.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'config.dart';

class Session {
  final String accessToken;
  final DateTime expires;
  Session(this.accessToken, this.expires) {
    if (accessToken.isEmpty ||
        accessToken.length > 32768 ||
        RegExp(r'\s').hasMatch(accessToken)) {
      throw const FormatException('Invalid session');
    }
  }
  bool validAt(DateTime now) => expires.isAfter(now);
}

abstract interface class IdentityProvider {
  Future<Session?> signIn();
  Future<void> signOut();
}

class NativeIdentityProvider implements IdentityProvider {
  final AppConfig config;
  final FlutterAppAuth appAuth;
  NativeIdentityProvider(this.config, {this.appAuth = const FlutterAppAuth()});

  @override
  Future<Session?> signIn() async {
    try {
      final result = await appAuth.authorizeAndExchangeCode(
        AuthorizationTokenRequest(
          AppConfig.clientId,
          AppConfig.redirect,
          issuer: config.issuer.toString(),
          scopes: ['openid', 'profile'],
          promptValues: ['select_account'],
          allowInsecureConnections: config.localHttp,
        ),
      );
      final now = DateTime.now().toUtc();
      final expiry = result.accessTokenExpirationDateTime?.toUtc();
      if (result.accessToken == null || expiry == null) {
        throw const FormatException('Incomplete sign-in');
      }
      final limit = now.add(const Duration(minutes: 30));
      final end = (expiry.isBefore(limit) ? expiry : limit).subtract(
        const Duration(seconds: 5),
      );
      if (!end.isAfter(now)) throw const FormatException('Expired sign-in');
      // Refresh and ID tokens are deliberately not retained.
      return Session(result.accessToken!, end);
    } on FlutterAppAuthUserCancelledException {
      return null;
    }
  }

  @override
  Future<void> signOut() async {
    // No ID/access token in browser URLs. Keycloak asks for confirmation.
    await appAuth.endSession(
      EndSessionRequest(
        issuer: config.issuer.toString(),
        postLogoutRedirectUrl: AppConfig.logoutRedirect,
        additionalParameters: {'client_id': AppConfig.clientId},
        allowInsecureConnections: config.localHttp,
      ),
    );
  }
}

abstract interface class SessionVault {
  Future<String?> read();
  Future<void> write(String value);
  Future<void> clear();
}

class PlatformSessionVault implements SessionVault {
  static const _key = 'merchora.customer.session.v1';
  final FlutterSecureStorage storage;
  const PlatformSessionVault({
    this.storage = const FlutterSecureStorage(
      iOptions: IOSOptions(
        accessibility: KeychainAccessibility.unlocked_this_device,
      ),
    ),
  });
  @override
  Future<String?> read() => storage.read(key: _key);
  @override
  Future<void> write(String value) => storage.write(key: _key, value: value);
  @override
  Future<void> clear() => storage.delete(key: _key);
}

String encodeSession(Session session, AppConfig config) => jsonEncode({
  'version': 1,
  'binding': config.binding,
  'token': session.accessToken,
  'expires': session.expires.toUtc().toIso8601String(),
});

Session decodeSession(String value, AppConfig config, DateTime now) {
  if (value.length > 40000) throw const FormatException('Invalid session');
  final data = jsonDecode(value) as Map<String, dynamic>;
  if (data['version'] != 1 || data['binding'] != config.binding) {
    throw const FormatException('Session environment changed');
  }
  final session = Session(
    data['token'] as String,
    DateTime.parse(data['expires'] as String).toUtc(),
  );
  if (!session.validAt(now) ||
      session.expires.isAfter(now.add(const Duration(minutes: 30)))) {
    throw const FormatException('Session expired');
  }
  return session;
}
