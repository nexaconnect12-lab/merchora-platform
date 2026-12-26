import 'package:flutter/foundation.dart';

class AppConfig {
  static const clientId = 'merchora-customer-mobile';
  static const redirect = 'dev.merchora.customer:/oauthredirect';
  static const logoutRedirect = 'dev.merchora.customer:/logout';
  final String realm;
  AppConfig(this.realm) {
    if (!kDebugMode ||
        !RegExp(r'^merchora-customer-test-[a-f0-9]{16}$').hasMatch(realm)) {
      throw const FormatException(
        'Only generated private customer fixtures are supported.',
      );
    }
  }
  static AppConfig? configured() {
    const realm = String.fromEnvironment('CUSTOMER_TEST_REALM');
    return kDebugMode && realm.isNotEmpty ? AppConfig(realm) : null;
  }

  Uri get issuer => Uri.parse('http://localhost:18880/realms/$realm');
  Uri get api => Uri.parse('http://127.0.0.1:15880');
  bool get localHttp => true;
  String get binding => '$issuer|$api|$clientId';
}
