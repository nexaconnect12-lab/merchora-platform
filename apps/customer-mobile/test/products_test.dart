import 'package:customer/products.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:flutter/services.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  test(
    'sample catalog has unique variants, valid assets and integer prices',
    () async {
      final products = await catalog();
      expect(products.length, 4);
      final ids = <String>{};
      for (final p in products) {
        expect(
          (await rootBundle.load('assets/${p.image}.png')).lengthInBytes,
          greaterThan(0),
        );
        for (final v in p.options) {
          expect(ids.add(v.id), true);
          expect(v.cents, greaterThan(0));
        }
      }
      expect(usd(950), 'USD 9.50');
    },
  );
}
