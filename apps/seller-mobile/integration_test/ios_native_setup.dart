// XCTest-only entrypoint. No product code, secrets or synthetic API responses.
import 'dart:async';
import 'dart:io';

import 'package:integration_test/integration_test.dart';
import 'package:flutter_test/flutter_test.dart'
    show LiveTestWidgetsFlutterBindingFramePolicy;
import 'package:material_ui/material_ui.dart';

import 'native_setup_test.dart' as setup;

Object? _resultSemantics;

void main() {
  if (!Platform.isIOS ||
      !const bool.fromEnvironment('MERCHORA_NATIVE_IOS_XCTEST')) {
    throw StateError('Owned iOS XCTest entrypoint required');
  }
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  // Observe the framework's result after test teardown, rather than a transient
  // application screen. A missing, skipped or failed test cannot display success.
  unawaited(
    binding.allTestsPassed.future.then((passed) {
      final successful =
          passed &&
          binding.results.length == 1 &&
          binding.results.values.single == 'success';
      // The test has finished; allow ordinary engine frames for the result UI.
      binding.framePolicy = LiveTestWidgetsFlutterBindingFramePolicy.fullyLive;
      _resultSemantics ??= binding.ensureSemantics();
      runApp(
        Directionality(
          textDirection: TextDirection.ltr,
          child: Center(
            child: Text(
              successful
                  ? 'Native seller setup validation passed'
                  : 'Native seller setup validation failed',
            ),
          ),
        ),
      );
      binding.scheduleFrame();
    }),
  );
  setup.main();
}
