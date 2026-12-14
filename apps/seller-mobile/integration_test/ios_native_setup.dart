// XCTest-only entrypoint. Test-control reports never contain tokens or private data.
import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:integration_test/integration_test.dart';
import 'package:seller/config.dart';

import 'native_setup_test.dart' as setup;

void main() {
  final config = AppConfig.fromEnvironment();
  if (!Platform.isIOS ||
      !const bool.fromEnvironment('MERCHORA_NATIVE_IOS_XCTEST') ||
      config == null ||
      !RegExp(
        r'^https://localhost:8443/realms/merchora-ios-integration-[a-f0-9]{32}$',
      ).hasMatch(config.issuer.toString())) {
    throw StateError('Owned iOS XCTest entrypoint required');
  }
  final endpoint = Uri.parse(
    'https://localhost:5544/native-setup/${config.issuer.pathSegments.last}',
  );
  Future<void> report(Map<String, Object> event) async {
    final client = HttpClient()
      ..connectionTimeout = const Duration(seconds: 15);
    try {
      await (() async {
        final request = await client.postUrl(endpoint);
        request.followRedirects = false;
        request.headers.contentType = ContentType.json;
        request.add(utf8.encode(jsonEncode(event)));
        final response = await request.close();
        await response.drain<void>();
        if (response.statusCode != 204) {
          throw StateError('Native test reporting failed');
        }
      })().timeout(const Duration(seconds: 20));
    } finally {
      client.close(force: true);
    }
  }

  // Do not advance a widget phase until its report is acknowledged. In particular,
  // the first cold-start TLS request cannot be lost behind an unawaited queue.
  setup.observeNativeSetupPhase = (phase) =>
      report({'kind': 'phase', 'phase': phase});
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  unawaited(
    binding.allTestsPassed.future.then((passed) async {
      final successful =
          passed &&
          binding.results.length == 1 &&
          binding.results.values.single == 'success';
      await report({
        'kind': 'result',
        'passed': successful,
        'count': binding.results.length,
      });
    }),
  );
  setup.main();
}
