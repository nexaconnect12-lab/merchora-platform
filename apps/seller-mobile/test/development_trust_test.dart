import 'package:flutter_test/flutter_test.dart';
import 'package:seller/config.dart';
import 'package:seller/store_api.dart';

void main() {
  const publicFixture =
      '-----BEGIN CERTIFICATE-----\nZml4dHVyZQ==\n-----END CERTIFICATE-----\n';
  test('development trust is debug-only, exact loopback, public certificate and session-bound', () {
    final dev = AppConfig(
      'https://localhost:8443/realms/merchora',
      'https://localhost:5443',
      debug: true,
      developmentCaPem: publicFixture,
    );
    expect(dev.localHttp, isFalse);
    expect(dev.binding, contains(publicFixture));
    for (final values in [
      [
        'https://localhost:8443/realms/merchora',
        'https://localhost:5443',
        false,
        publicFixture,
      ],
      [
        'https://identity.example/realms/merchora',
        'https://localhost:5443',
        true,
        publicFixture,
      ],
      [
        'https://localhost:8443/realms/other',
        'https://localhost:5443',
        true,
        publicFixture,
      ],
      [
        'https://localhost:8443/realms/merchora',
        'https://api.example',
        true,
        publicFixture,
      ],
      [
        'https://localhost:8443/realms/merchora',
        'https://localhost:5443',
        true,
        '-----BEGIN PRIVATE KEY-----\nfixture\n',
      ],
    ]) {
      expect(
        () => AppConfig(
          values[0] as String,
          values[1] as String,
          debug: values[2] as bool,
          developmentCaPem: values[3] as String,
        ),
        throwsFormatException,
      );
    }
  });
  test(
    'transport cannot apply development trust to another host, port or HTTP',
    () async {
      final transport = NativeJsonTransport(developmentCaPem: publicFixture);
      for (final uri in [
        'http://localhost:5443',
        'https://api.example',
        'https://localhost:5444',
      ]) {
        await expectLater(
          transport.get(Uri.parse(uri), 'fixture-invalid'),
          throwsFormatException,
        );
      }
    },
  );
}
