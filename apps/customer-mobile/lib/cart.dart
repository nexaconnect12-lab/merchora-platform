import 'package:material_ui/material_ui.dart';

import 'catalog.dart';

typedef Line = ({Product product, Variant variant, int quantity});

class Cart extends ChangeNotifier {
  final _lines = <String, Line>{};
  Iterable<Line> get lines => _lines.values;
  int get total =>
      lines.fold(0, (sum, l) => sum + l.variant.cents * l.quantity);
  String? add(Product product, Variant v) {
    if (!product.options.contains(v)) {
      return 'Invalid variant.';
    }
    if (lines.isNotEmpty) {
      if (lines.first.product.store != product.store) {
        return 'Clear your cart before switching stores.';
      }
      if ((lines.first.variant.stock == null) != (v.stock == null)) {
        return 'Order ready stock and pre-orders separately.';
      }
    }
    final count = (_lines[v.id]?.quantity ?? 0) + 1;
    if (count > (v.stock ?? 10)) {
      return 'Quantity limit reached.';
    }
    _lines[v.id] = (product: product, variant: v, quantity: count);
    notifyListeners();
    return null;
  }

  void less(Line l) {
    if (l.quantity <= 1) {
      _lines.remove(l.variant.id);
    } else {
      _lines[l.variant.id] = (
        product: l.product,
        variant: l.variant,
        quantity: l.quantity - 1,
      );
    }
    notifyListeners();
  }

  void clear() {
    _lines.clear();
    notifyListeners();
  }
}

class Basket extends InheritedNotifier<Cart> {
  const Basket({required Cart cart, required super.child, super.key})
    : super(notifier: cart);
  static Cart of(BuildContext context) =>
      context.dependOnInheritedWidgetOfExactType<Basket>()!.notifier!;
}

class CartView extends StatelessWidget {
  const CartView({super.key});
  @override
  Widget build(BuildContext context) {
    final cart = Basket.of(context);
    if (cart.lines.isEmpty) {
      return const Text('Your cart is empty.');
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(cart.lines.first.product.store.toUpperCase()),
        for (final line in cart.lines)
          Card(
            child: Padding(
              padding: const EdgeInsets.all(12),
              child: Column(
                children: [
                  Text('${line.product.title} · ${line.variant.label}'),
                  Row(
                    children: [
                      IconButton(
                        tooltip: 'Reduce quantity',
                        onPressed: () => cart.less(line),
                        icon: const Icon(Icons.remove),
                      ),
                      Text('${line.quantity}'),
                      IconButton(
                        tooltip: 'Increase quantity',
                        onPressed: line.quantity >= (line.variant.stock ?? 10)
                            ? null
                            : () => cart.add(line.product, line.variant),
                        icon: const Icon(Icons.add),
                      ),
                      Expanded(
                        child: Text(
                          usd(line.variant.cents * line.quantity),
                          textAlign: TextAlign.end,
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ),
          ),
        Text(
          'Estimated total · ${usd(cart.total)}',
          style: Theme.of(context).textTheme.titleMedium,
        ),
        TextButton(onPressed: cart.clear, child: const Text('Clear cart')),
        const Text(
          'No stock reserved. Sign in under Account to request a test order.',
        ),
      ],
    );
  }
}
