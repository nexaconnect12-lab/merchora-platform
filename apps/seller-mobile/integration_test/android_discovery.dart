import 'dart:convert';
import 'dart:io';

import 'package:flutter/services.dart';
import 'package:seller/session.dart';

// Exercise the generated realm through adb reverse from the device itself.
// Never follow redirects or send credentials on this readiness probe.
Future<void> waitForAndroidIssuer(Uri issuer) async {
  if (issuer.origin != 'http://localhost:8080' ||
      !RegExp(r'^/realms/merchora-integration-[a-f0-9]+$')
          .hasMatch(issuer.path) ||
      issuer.hasQuery ||
      issuer.hasFragment ||
      issuer.userInfo.isNotEmpty) {
    throw StateError('Expected generated Android issuer');
  }
  final endpoint = issuer.replace(
    path: '${issuer.path}/.well-known/openid-configuration',
  );
  for (var attempt = 0; attempt < 6; attempt++) {
    final client = HttpClient()..findProxy = (_) => 'DIRECT';
    try {
      final ready = await (() async {
        final request = await client.getUrl(endpoint);
        request.followRedirects = false;
        final response = await request.close();
        if (response.statusCode != 200) return false;
        final document = jsonDecode(await utf8.decoder.bind(response).join());
        if (document['issuer'] != issuer.toString()) {
          throw StateError('Unexpected discovery issuer');
        }
        return true;
      })().timeout(const Duration(seconds: 4), onTimeout: () => false);
      if (ready) return;
    } on IOException {
      // The host and device can become ready at different times.
    } finally {
      client.close(force: true);
    }
    await Future<void>.delayed(const Duration(seconds: 1));
  }
  throw StateError('Android issuer discovery unavailable');
}

// Only the Android test driver retries discovery, before browser launch.
class AndroidFixtureIdentity implements IdentityProvider {
  final IdentityProvider native;
  AndroidFixtureIdentity(this.native);

  @override
  Future<Session?> signIn() async {
    for (var attempt = 0; ; attempt++) {
      try {
        return await native.signIn();
      } on PlatformException catch (error) {
        if (error.code != 'discovery_failed' || attempt >= 3) rethrow;
        await Future<void>.delayed(Duration(seconds: 1 << attempt));
      }
    }
  }

  @override
  Future<void> signOut() => native.signOut();
}
