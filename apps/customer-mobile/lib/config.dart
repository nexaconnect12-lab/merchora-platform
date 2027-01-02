import 'package:flutter/foundation.dart';

class AppConfig {
  static const clientId = 'merchora-customer-mobile';
  static const redirect = 'dev.merchora.customer:/oauthredirect';
  static const logoutRedirect = 'dev.merchora.customer:/logout';
  final String realm;
  final Uri issuer;
  final Uri api;
  final bool localHttp;
  final bool shopping;
  AppConfig(this.realm)
    : issuer = Uri.parse('http://localhost:18880/realms/$realm'),
      api = Uri.parse('http://127.0.0.1:15880'),
      shopping = false,
      localHttp = true {
    if (!kDebugMode ||
        !RegExp(r'^merchora-customer-test-[a-f0-9]{16}$').hasMatch(realm)) {
      throw const FormatException(
        'Only generated private customer fixtures are supported.',
      );
    }
  }
  AppConfig.production(String authority, String origin, {this.shopping = false})
    : issuer = Uri.parse(authority),
      api = Uri.parse(origin),
      realm = '',
      localHttp = false {
    if (shopping && !kDebugMode) {
      throw const FormatException('Shopping requires a private debug build');
    }
    for (final uri in [issuer, api]) {
      if (uri.scheme != 'https' ||
          uri.userInfo.isNotEmpty ||
          uri.hasQuery ||
          uri.hasFragment ||
          !RegExp(r'^[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}$')
              .hasMatch(uri.host) ||
          uri.host.endsWith('.localhost')) {
        throw const FormatException('Expected deployment HTTPS origins');
      }
    }
    if (authority != issuer.toString() ||
        origin != api.origin ||
        !RegExp(r'^/realms/[A-Za-z0-9_-]+$').hasMatch(issuer.path) ||
        issuer.pathSegments.last.startsWith('merchora-customer-test-')) {
      throw const FormatException('Invalid deployment realm or API');
    }
  }
  static AppConfig? configured() {
    const authority = String.fromEnvironment('CUSTOMER_ISSUER');
    const origin = String.fromEnvironment('CUSTOMER_API_ORIGIN');
    const realm = String.fromEnvironment('CUSTOMER_TEST_REALM');
    const shopping = bool.fromEnvironment('CUSTOMER_ISOLATED_SHOPPING');
    if (shopping && authority.isEmpty) {
      throw const FormatException('Shopping requires HTTPS configuration');
    }
    if (authority.isNotEmpty || origin.isNotEmpty) {
      if (realm.isNotEmpty ||
          const bool.fromEnvironment('CUSTOMER_SELLER_LINK')) {
        throw const FormatException('Mixed deployment profiles');
      }
      return AppConfig.production(authority, origin, shopping: shopping);
    }
    return kDebugMode && realm.isNotEmpty ? AppConfig(realm) : null;
  }

  String get binding => shopping
      ? '$issuer|$api|$clientId|isolated-shopping'
      : '$issuer|$api|$clientId';
}
