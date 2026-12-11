import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:seller/store_api.dart';

void main() {
  const enabled = bool.fromEnvironment('MERCHORA_DEVELOPMENT_TLS_SMOKE');
  final ca = utf8.decode(
    base64Decode(
      const String.fromEnvironment('MERCHORA_DEVELOPMENT_CA_BASE64'),
    ),
  );
  test(
    'opt-in shared development TLS preserves issuer and anonymous API denial',
    () async {
      final client = HttpClient(
        context: SecurityContext()
          ..setTrustedCertificatesBytes(utf8.encode(ca)),
      );
      try {
        final request = await client.getUrl(
          Uri.parse(
            'https://localhost:8443/realms/merchora/.well-known/openid-configuration',
          ),
        );
        request.followRedirects = false;
        final response = await request.close();
        expect(response.statusCode, 200);
        final metadata = jsonDecode(
          await utf8.decoder.bind(response).join(),
        ) as Map<String, dynamic>;
        expect(metadata['issuer'], 'https://localhost:8443/realms/merchora');
        await expectLater(
          NativeJsonTransport(developmentCaPem: ca).get(
            Uri.parse('https://localhost:5443/api/seller/dashboard'),
            'fixture-invalid-only',
          ),
          throwsA(
            isA<ApiFailure>().having((error) => error.status, 'status', 401),
          ),
        );
      } finally {
        client.close(force: true);
      }
    },
    skip: !enabled
        ? 'Explicit local TLS profile required; no real user credentials are used.'
        : false,
  );
}
