import 'package:customer/session.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets('private Customer vault writes, replaces and clears', (
    tester,
  ) async {
    const vault = PlatformSessionVault();
    await tester.runAsync(() async {
      if (await vault.read() != null) {
        fail('Requires a fresh dedicated test installation.');
      }
      try {
        await vault.write('fixture-one');
        expect(await vault.read() == 'fixture-one', isTrue);
        await vault.write('fixture-two');
        expect(await vault.read() == 'fixture-two', isTrue);
      } finally {
        await vault.clear();
      }
      expect(await vault.read() == null, isTrue);
    });
  });
}
