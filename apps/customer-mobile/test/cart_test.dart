import 'package:customer/cart.dart';
import 'package:customer/catalog.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  test('Seller price and pinned option survive checkout', () {
    final p = Product({
      'store': 'preview',
      'title': 'Bag',
      'category': 'Bag',
      'description': 'Cotton',
      'currency': 'THB',
      'image': 'AA==',
      'options': [
        {'id': 'pin', 'label': 'M', 'stock': 1, 'cents': 10000},
      ],
    });
    final c = Cart();
    expect(c.add(p, p.options.single), isNull);
    expect(money(c.total, p.currency), 'THB 100.00');
    expect(c.request()['lines'].single, {
      'id': 'pin',
      'quantity': 1,
      'cents': 10000,
    });
    expect(c.add(p, p.options.single), isNotNull);
  });
  test(
    'quantities, fulfilment and store boundaries use integer cents',
    () async {
      final p = await catalog(), c = Cart();
      expect(c.add(p.first, p.first.options.last), isNull);
      expect(c.add(p.first, p.first.options.last), isNull);
      expect(c.total, 3300);
      expect(c.add(p.first, p.first.options.last), isNotNull);
      expect(c.add(p[1], p[1].options.first), isNotNull);
      expect(c.add(p[2], p[2].options.first), isNotNull);
      c.less(c.lines.first);
      expect(c.total, 1650);
      final first = c.request();
      expect(c.request()['id'], first['id']);
      c.clear();
      expect(c.total, 0);
      expect(c.add(p[1], p[1].options.first), isNull);
      expect(c.request()['id'], isNot(first['id']));
    },
  );
}
