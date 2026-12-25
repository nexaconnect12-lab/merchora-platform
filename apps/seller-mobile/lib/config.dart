import 'package:flutter/foundation.dart';

import 'dart:convert';

/// Public deployment settings only. No credentials belong in Dart defines.
class AppConfig {
  static const clientId = 'merchora-seller-mobile';
  static const redirect = 'dev.merchora.seller:/oauthredirect';
  static const logoutRedirect = 'dev.merchora.seller:/logout';
  final Uri issuer;
  final Uri api;
  final bool localHttp;
  final String developmentCaPem;

  AppConfig(
    String issuerUrl,
    String apiUrl, {
    bool debug = false,
    bool allowLocalHttp = false,
    this.developmentCaPem = '',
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
    if (developmentCaPem.isNotEmpty &&
        (!debug ||
            issuer.toString() != 'https://localhost:8443/realms/merchora' ||
            api.toString() != 'https://localhost:5443' ||
            developmentCaPem.length > 8192 ||
            !RegExp(
              r'^-----BEGIN CERTIFICATE-----\r?\n[A-Za-z0-9+/=\r\n]+-----END CERTIFICATE-----\r?\n?$',
            ).hasMatch(developmentCaPem))) {
      throw const FormatException(
        'Invalid development certificate configuration',
      );
    }
  }

  String get binding =>
      '$issuer|$api|$clientId${developmentCaPem.isEmpty ? "" : "|$developmentCaPem"}';

  static AppConfig? fromEnvironment() {
    try {
      return AppConfig(
        const String.fromEnvironment('MERCHORA_ISSUER'),
        const String.fromEnvironment('MERCHORA_API'),
        debug: kDebugMode,
        allowLocalHttp: const bool.fromEnvironment('MERCHORA_ALLOW_LOCAL_HTTP'),
        developmentCaPem: utf8.decode(
          base64Decode(
            const String.fromEnvironment('MERCHORA_DEVELOPMENT_CA_BASE64'),
          ),
        ),
      );
    } on FormatException {
      return null;
    }
  }
}
