import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:seller/session.dart';

import '../integration_test/android_discovery.dart';

class Login implements IdentityProvider {
  final String code;
  int calls = 0;
  Login(this.code);
  @override
  Future<Session?> signIn() async {
    if (++calls == 1) throw PlatformException(code: code);
    return null;
  }

  @override
  Future<void> signOut() async {}
}

void main() {
  testWidgets('discovery retry stops at cancellation', (tester) async {
    final login = Login('discovery_failed');
    final result = AndroidFixtureIdentity(login).signIn();
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));
    expect(await result, isNull);
    expect(login.calls, 2);
  });
  test('never replay a failed authorization or token exchange', () async {
    for (final code in [
      'authorize_and_exchange_code_failed',
      'token_failed',
      'authorize_failed',
    ]) {
      final login = Login(code);
      await expectLater(
        AndroidFixtureIdentity(login).signIn(),
        throwsA(isA<PlatformException>()),
      );
      expect(login.calls, 1);
    }
  });
  test('reject non-fixture issuers before connecting', () async {
    await expectLater(
      waitForAndroidIssuer(Uri.parse('http://localhost:8080/realms/shared')),
      throwsStateError,
    );
  });
}
