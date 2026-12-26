import 'package:customer/main.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('Private customer navigation starts signed out', (tester) async {
    await tester.pumpWidget(const CustomerApp());
    expect(find.text('Private preview'), findsOneWidget);
    for (final label in ['Cart', 'Orders', 'Inbox', 'Account']) {
      await tester.tap(find.text(label));
      await tester.pumpAndSettle();
      expect(find.text(label), findsNWidgets(2));
    }
    expect(find.text('Signed out'), findsOneWidget);
  });
}
