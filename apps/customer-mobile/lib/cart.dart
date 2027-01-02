import 'dart:math';

import 'customer.dart';

import 'package:material_ui/material_ui.dart';

import 'catalog.dart';

typedef Line = ({Product product, Variant variant, int quantity});

class Cart extends ChangeNotifier {
  String? pending;
  String address = 'Demo home';
  Data request() {
    final random = Random.secure();
    String hex(int length) => List.generate(
      length,
      (_) => random.nextInt(16).toRadixString(16),
    ).join();
    pending ??= '${hex(8)}-${hex(4)}-4${hex(3)}-8${hex(3)}-${hex(12)}';
    return {
      'id': pending,
      'address': address,
      'lines': [
        for (final l in lines)
          {
            'id': l.variant.id,
            'quantity': l.quantity,
            'cents': l.variant.cents,
          },
      ],
    };
  }

  final _lines = <String, Line>{};
  Iterable<Line> get lines => _lines.values;
  int get total =>
      lines.fold(0, (sum, l) => sum + l.variant.cents * l.quantity);
  String? add(Product product, Variant v) {
    if (!product.options.contains(v)) {
      return 'Invalid variant.';
    }
    if (lines.isNotEmpty) {
      if (lines.first.product.currency != product.currency) {
        return "Order one currency at a time.";
      }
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
    pending = null;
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
    pending = null;
    notifyListeners();
  }

  void clear() {
    _lines.clear();
    pending = null;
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
  final Customer? user;
  const CartView(this.user, {super.key});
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
                          money(
                            line.variant.cents * line.quantity,
                            line.product.currency,
                          ),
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
          'Estimated total · ${money(cart.total, cart.lines.first.product.currency)}',
          style: Theme.of(context).textTheme.titleMedium,
        ),
        TextButton(onPressed: cart.clear, child: const Text('Clear cart')),
        if (user?.signedIn != true)
          const Text(
            'No stock reserved. Sign in under Account to request a test order.',
          )
        else
          Checkout(user!, cart),
      ],
    );
  }
}

class Checkout extends StatefulWidget {
  final Customer user;
  final Cart cart;
  const Checkout(this.user, this.cart, {super.key});
  @override
  State<Checkout> createState() => _Checkout();
}

class _Checkout extends State<Checkout> {
  @override
  Widget build(BuildContext context) {
    final c = widget.cart, user = widget.user;
    return Column(
      children: [
        DropdownButton<String>(
          value: c.address,
          items: [
            for (final a in ['Demo home', 'Demo office'])
              DropdownMenuItem(value: a, child: Text(a)),
          ],
          onChanged: user.busy
              ? null
              : (a) => setState(() {
                  c.address = a!;
                  c.pending = null;
                }),
        ),
        FilledButton(
          onPressed: user.busy
              ? null
              : () async {
                  final approved = await showDialog<bool>(
                    context: context,
                    builder: (ctx) => AlertDialog(
                      title: const Text('Confirm test order'),
                      content: Text(
                        '${money(c.total, c.lines.first.product.currency)} · ${c.address}\nNo payment or delivery. Pre-orders need a final quote.',
                      ),
                      actions: [
                        TextButton(
                          onPressed: () => Navigator.pop(ctx, false),
                          child: const Text('Go back'),
                        ),
                        FilledButton(
                          onPressed: () => Navigator.pop(ctx, true),
                          child: const Text('Submit request'),
                        ),
                      ],
                    ),
                  );
                  if (approved == true && mounted && user.signedIn) {
                    final body = c.request();
                    if (user.config.shopping) body['confirmed'] = true;
                    await user.sync(
                      order: body,
                      done: () {
                        if (c.pending == body['id']) c.clear();
                      },
                    );
                  }
                },
          child: const Text('Review test order'),
        ),
      ],
    );
  }
}
