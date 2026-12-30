import 'dart:convert';
import 'dart:io';

import 'package:customer/config.dart';
import 'package:customer/session.dart';
import 'package:flutter_appauth/flutter_appauth.dart';

const cache = '/data/data/dev.merchora.customer/cache';
const host = 'stage.merchora.invalid';
const origin = 'https://$host';
const realm = '$origin/realms/customer';
const oidc = '$realm/protocol/openid-connect';

class StageIdentity extends HttpOverrides implements IdentityProvider {
  final config = AppConfig.production(realm, origin, shopping: true);
  final trust = SecurityContext();
  static Future<StageIdentity> open() async {
    final stage = StageIdentity();
    stage.trust.setTrustedCertificatesBytes(
      await File('$cache/stage.crt').readAsBytes(),
    );
    HttpOverrides.global = stage;
    return stage;
  }

  @override
  HttpClient createHttpClient(SecurityContext? context) {
    final client = super.createHttpClient(trust);
    client.connectionFactory = (uri, proxy, port) async {
      if (uri.origin != origin || proxy != null) {
        throw StateError('Unexpected staging origin');
      }
      final raw = await Socket.startConnect(
        InternetAddress.loopbackIPv4,
        18443,
      );
      return ConnectionTask.fromSocket(
        raw.socket.then(
          (socket) => SecureSocket.secure(socket, host: host, context: trust),
        ),
        raw.cancel,
      );
    };
    return client;
  }

  @override
  Future<Session> signIn() async {
    final response = await const FlutterAppAuth().authorize(
      AuthorizationRequest(
        AppConfig.clientId,
        AppConfig.redirect,
        serviceConfiguration: const AuthorizationServiceConfiguration(
          authorizationEndpoint: '$oidc/auth',
          tokenEndpoint: '$oidc/token',
        ),
        scopes: ['openid', 'profile'],
      ),
    );
    final client = HttpClient()..findProxy = (_) => 'DIRECT';
    try {
      final request = await client.postUrl(Uri.parse('$oidc/token'));
      request.followRedirects = false;
      request.headers.contentType = ContentType(
        'application',
        'x-www-form-urlencoded',
      );
      request.write(
        Uri(
          queryParameters: {
            'grant_type': 'authorization_code',
            'client_id': AppConfig.clientId,
            'redirect_uri': AppConfig.redirect,
            'code': response.authorizationCode!,
            'code_verifier': response.codeVerifier!,
          },
        ).query,
      );
      final result = await request.close();
      if (result.statusCode != 200) throw StateError('Code exchange denied');
      final data = jsonDecode(await utf8.decodeStream(result));
      return Session(
        data['access_token'],
        DateTime.now().toUtc().add(
          Duration(seconds: (data['expires_in'] as int) - 5),
        ),
      );
    } finally {
      client.close(force: true);
    }
  }

  @override
  Future<void> signOut() async {
    await const FlutterAppAuth().endSession(
      EndSessionRequest(
        serviceConfiguration: const AuthorizationServiceConfiguration(
          authorizationEndpoint: '$oidc/auth',
          tokenEndpoint: '$oidc/token',
          endSessionEndpoint: '$oidc/logout',
        ),
        postLogoutRedirectUrl: AppConfig.logoutRedirect,
        additionalParameters: {'client_id': AppConfig.clientId},
      ),
    );
  }

  Future<void> signal(String phase) async {
    final name = phase.substring(1);
    await File('$cache/state').writeAsString(name);
    if (['placed', 'paid', 'recovered'].contains(name)) return;
    for (var i = 0; i < 900; i++) {
      if (await File('$cache/$name.done').exists()) return;
      await Future<void>.delayed(const Duration(milliseconds: 150));
    }
    throw StateError('Staging handshake timed out');
  }
}
