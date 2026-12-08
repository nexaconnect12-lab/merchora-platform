import 'package:flutter/foundation.dart';

/// Public deployment settings only. No credentials belong in Dart defines.
class AppConfig {
  static const clientId = 'merchora-seller-mobile';
  static const redirect = 'dev.merchora.seller:/oauthredirect';
  static const logoutRedirect = 'dev.merchora.seller:/logout';
  final Uri issuer;
  final Uri api;
  final bool localHttp;

  AppConfig(
    String issuerUrl,
    String apiUrl, {
    bool debug = false,
    bool allowLocalHttp = false,
  }) : issuer = Uri.parse(issuerUrl),
       api = Uri.parse(apiUrl),
       localHttp = debug && allowLocalHttp {
    for (final uri in [issuer, api]) {
      if (!uri.hasAuthority ||
          uri.host.isEmpty ||
          uri.userInfo.isNotEmpty ||
          uri.hasQuery ||
          uri.hasFragment ||
          (uri.scheme != 'https' &&
              !(localHttp &&
                  uri.scheme == 'http' &&
                  ['localhost', '127.0.0.1', '::1'].contains(uri.host)))) {
        throw const FormatException('Invalid deployment configuration');
      }
    }
    if (!RegExp(r'^/realms/[A-Za-z0-9_-]+$').hasMatch(issuer.path) ||
        (api.path.isNotEmpty && api.path != '/')) {
      throw const FormatException('Invalid deployment paths');
    }
  }

  String get binding => '$issuer|$api|$clientId';

  static AppConfig? fromEnvironment() {
    try {
      return AppConfig(
        const String.fromEnvironment('MERCHORA_ISSUER'),
        const String.fromEnvironment('MERCHORA_API'),
        debug: kDebugMode,
        allowLocalHttp: const bool.fromEnvironment('MERCHORA_ALLOW_LOCAL_HTTP'),
      );
    } on FormatException {
      return null;
    }
  }
}
