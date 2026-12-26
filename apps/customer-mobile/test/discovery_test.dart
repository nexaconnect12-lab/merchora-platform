import 'package:customer/discover.dart';
import 'package:customer/main.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('private discovery combines location and following', () {
    expect(findStores(' YANGON ', {'orchard'}, true).single.id, 'orchard');
    expect(findStores('travel', {'orchard'}, true), isEmpty);
  });
  testWidgets('guest opens a sample store without credentials', (t) async {
    await t.pumpWidget(const CustomerApp());
    await t.tap(find.byTooltip('Follow Orchard Home'));
    await t.tap(find.text('Following'));
    await t.pumpAndSettle();
    expect(find.text('Harbor Goods'), findsNothing);
    await t.tap(find.text('Visit Orchard Home'));
    await t.pumpAndSettle();
    expect(find.text('All stores'), findsOneWidget);
  });
}
