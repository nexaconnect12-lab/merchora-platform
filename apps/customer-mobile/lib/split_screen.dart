import 'dart:convert';

import 'package:material_ui/material_ui.dart';

import 'catalog.dart';
import 'customer.dart';
import 'split.dart';

class SplitScreen extends StatefulWidget {
  final Customer user;
  final SplitCart? cart;
  const SplitScreen(this.user, {super.key, this.cart});
  @override
  State<SplitScreen> createState() => _SplitScreen();
}

class _SplitScreen extends State<SplitScreen> {
  late final SplitCart cart =
      widget.cart ?? SplitCart(widget.user, SecureCheckouts());
  bool busy = false, review = false;
  String availabilityNotice = '';
  String address = 'Demo home', error = '';
  final scroll = ScrollController();
  @override
  void initState() {
    super.initState();
    run(cart.open);
  }

  @override
  void dispose() {
    scroll.dispose();
    super.dispose();
  }

  Future<void> run(Future<void> Function() action) async {
    if (busy) return;
    setState(() {
      busy = true;
      availabilityNotice = '';
      error = '';
    });
    try {
      await action();
      review = false;
    } on Conflict {
      error = 'The order or offer changed. Refresh before continuing.';
    } catch (exception, stack) {
      assert(() {
        debugPrint('Split shopping failed (${exception.runtimeType})');
        debugPrintStack(stackTrace: stack, maxFrames: 6);
        return true;
      }());
      error = 'Could not verify the current state. Check again before placing another order.';
    } finally {
      if (mounted) {
        setState(() => busy = false);
        if (scroll.hasClients) scroll.jumpTo(0);
      }
    }
  }

  Future<void> cancel(Data order, String name) async {
    final ok = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text('Cancel $name?'),
        content: Text(
          'Only this seller’s order of ${money(order['total'], 'THB')} will be cancelled. Other reservations stay in place.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: const Text('Keep order'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Confirm cancellation'),
          ),
        ],
      ),
    );
    if (ok == true && mounted && widget.user.signedIn) {
      await run(() => cart.cancel(order));
    }
  }

  Widget heading(String text) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 12),
    child: Text(text, style: Theme.of(context).textTheme.titleLarge),
  );
  List<Widget> shopping() {
    final total = cart.shops.fold<int>(0, (n, s) => n + cart.subtotal(s));
    return [
      heading(
        review
            ? 'Review seller orders'
            : 'One cart · ${cart.shops.length} stores',
      ),
      Text(
        review
            ? 'One private order per seller. No payment will be taken.'
            : 'Choose at least one available item from each store.',
      ),
      OutlinedButton.icon(
        onPressed: busy
            ? null
            : () => run(() async {
                final removed = await cart.refreshAvailability();
                if (!mounted) return;
                availabilityNotice = removed == 0
                    ? 'Availability updated.'
                    : 'Removed $removed changed or unavailable selections. Review your cart.';
              }),
        icon: const Icon(Icons.refresh),
        label: const Text('Refresh availability'),
      ),
      if (availabilityNotice.isNotEmpty)
        Semantics(liveRegion: true, child: Text(availabilityNotice)),
      for (final (i, s) in cart.shops.indexed)
        Card(
          child: Padding(
            padding: const EdgeInsets.all(14),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                heading('${i + 1} · ${s['name']}'),
                if (s['more'] == true) const Text('First page only'),
                for (final l in cart.lines(s))
                  if (!review || l.quantity > 0) ...[
                    Row(
                      children: [
                        if (l.product.image.isNotEmpty)
                          Image.memory(
                            base64Decode(l.product.image),
                            width: 54,
                            height: 54,
                            fit: BoxFit.contain,
                            errorBuilder: (_, _, _) =>
                                const Icon(Icons.image_not_supported),
                          ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                l.product.title,
                                style: Theme.of(context).textTheme.titleMedium,
                              ),
                              Text(l.variant.label),
                              Text(
                                '${money(cart.price(l.variant), 'THB')} × ${l.quantity}',
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                    if (l.variant.regularCents case final regular?)
                      Text('Automatic discount · Was ${money(regular, "THB")}'),
                    if (l.variant.coupon case final coupon?)
                      if (!review)
                        TextButton(
                          onPressed: () =>
                              setState(() => cart.toggle(l.variant)),
                          child: Text(
                            cart.applied(l.variant)
                                ? 'Remove ${coupon.code}'
                                : 'Apply ${coupon.code} · ${money(coupon.cents, "THB")} each',
                          ),
                        )
                      else if (cart.applied(l.variant))
                        Text(
                          'Coupon ${coupon.code} · Was ${money(l.variant.cents, "THB")}',
                        ),
                    if (!review)
                      Row(
                        children: [
                          Expanded(child: Text('${l.variant.stock} available')),
                          IconButton(
                            tooltip: 'Remove item',
                            onPressed: l.quantity == 0
                                ? null
                                : () => setState(
                                    () => cart.adjust(s, l.variant, -1),
                                  ),
                            icon: const Icon(Icons.remove),
                          ),
                          Text('${l.quantity}'),
                          IconButton(
                            tooltip: 'Add item',
                            onPressed:
                                l.quantity >= l.variant.stock! ||
                                    l.quantity >= 99
                                ? null
                                : () => setState(
                                    () => cart.adjust(s, l.variant, 1),
                                  ),
                            icon: const Icon(Icons.add),
                          ),
                        ],
                      ),
                    const Divider(),
                  ],
                Text(
                  'Subtotal  ${money(cart.subtotal(s), 'THB')}',
                  style: Theme.of(context).textTheme.titleMedium,
                ),
              ],
            ),
          ),
        ),
      heading('Total  ${money(total, 'THB')}'),
      if (review) ...[
        Text('Deliver to $address'),
        FilledButton(
          onPressed: () => run(() => cart.submit(address)),
          child: const Text('Confirm seller orders'),
        ),
        TextButton(
          onPressed: () => setState(() => review = false),
          child: const Text('Edit cart'),
        ),
      ] else ...[
        DropdownButton<String>(
          value: address,
          items: [
            for (final a in ['Demo home', 'Demo office'])
              DropdownMenuItem(value: a, child: Text(a)),
          ],
          onChanged: (v) => setState(() => address = v!),
        ),
        FilledButton(
          onPressed: cart.ready
              ? () {
                  setState(() => review = true);
                  scroll.jumpTo(0);
                }
              : null,
          child: const Text('Review cart'),
        ),
      ],
    ];
  }

  Future<void> confirmPayment() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Review test payment'),
        content: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text('Simulated payment only. No money will move.'),
              for (final row in cart.payable)
                Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: Text(
                    "${row['index'] + 1} · ${cart.current!['names'][row['index']]}  ${money(row['total'], 'THB')}",
                  ),
                ),
              heading('Total  ${money(cart.due, 'THB')}'),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: const Text('Go back'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Confirm test payment'),
          ),
        ],
      ),
    );
    if (mounted && confirmed == true) {
      await run(cart.pay);
    }
  }

  Future<void> requestReturn(Data order) async {
    final name = cart.current!['names'][order['index']];
    final ok = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text('Return order from $name?'),
        content: Text(
          "Request a return of all items on this shipment. The remaining ${money(order['captured'] - order['refunded'], 'THB')} can be refunded after seller approval and receipt.",
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: const Text('Go back'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Confirm return request'),
          ),
        ],
      ),
    );
    if (ok == true && mounted && widget.user.signedIn) {
      await run(() => cart.requestReturn(order));
    }
  }

  List<Widget> orders(Data receipt) => [
    heading(
      receipt['partialCancellation'] == true
          ? 'Partially cancelled'
          : 'Seller orders',
    ),
    SelectableText(receipt['id']),
    if (cart.payable.isNotEmpty)
      FilledButton(
        onPressed: confirmPayment,
        child: Text("Review payment · ${money(cart.due, 'THB')}"),
      )
    else if ((receipt['orders'] as List).any((o) => o['status'] == 'Requested'))
      const Text('Refresh once all participating sellers have accepted.'),
    for (final Data o in receipt['orders'])
      Card(
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              heading(
                '${o['index'] + 1} · ${cart.current!['names'][o['index']]}',
              ),
              Text(o['status'], style: Theme.of(context).textTheme.titleMedium),
              if ((o['tracking'] ?? '') != '')
                SelectableText("Tracking · ${o['tracking']}"),
              if (o['returnState'] != null)
                Text("Return · ${o['returnState']}"),
              if (o['history'] != null)
                ExpansionTile(
                  title: const Text('Order timeline'),
                  children: [
                    for (final event in o['history'])
                      ListTile(
                        title: Text(event['status']),
                        subtitle: Text(
                          DateTime.parse(event['at']).toLocal().toString(),
                        ),
                      ),
                  ],
                ),
              if (o['status'] == 'Delivered' &&
                  o['settled'] == false &&
                  o['returnState'] == null &&
                  o['captured'] > o['refunded'])
                OutlinedButton(
                  onPressed: () => requestReturn(o),
                  child: const Text('Request return'),
                ),
              if ((o['captured'] ?? 0) > 0) ...[
                Text("Paid  ${money(o['captured'], 'THB')}"),
                Text("Refunded  ${money(o['refunded'], 'THB')}"),
                Text(
                  "After refunds  ${money(o['captured'] - o['refunded'], 'THB')}",
                ),
              ],
              for (final item in o['items'])
                Text(
                  "${item['quantity']} × ${item['title']} · ${item['size']} ${item['color']}",
                ),
              Text("Original total  ${money(o['total'], 'THB')}"),
              if (o['holdUntil'] != null)
                Text(
                  "Stock held until ${DateTime.parse(o['holdUntil']).toLocal()}",
                ),
              if (['Requested', 'Accepted'].contains(o['status']))
                OutlinedButton(
                  onPressed: () =>
                      cancel(o, cart.current!['names'][o['index']]),
                  child: const Text('Cancel seller order'),
                ),
            ],
          ),
        ),
      ),
  ];
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Multi-store shopping')),
    body: SafeArea(
      child: ListenableBuilder(
        listenable: widget.user,
        builder: (_, _) {
          if (!widget.user.signedIn ||
              widget.user.generation != cart.generation) {
            return const Center(child: Text('Sign in again.'));
          }
          if (busy) return const Center(child: CircularProgressIndicator());
          return SingleChildScrollView(
            controller: scroll,
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                if (error.isNotEmpty)
                  Text(
                    error,
                    style: TextStyle(
                      color: Theme.of(context).colorScheme.error,
                    ),
                  ),
                if (cart.current != null) ...[
                  if (cart.receipt != null) ...orders(cart.receipt!),
                  OutlinedButton(
                    onPressed: () => run(() => cart.recover(cart.current!)),
                    child: const Text('Refresh seller orders'),
                  ),
                  if (cart.receipt == null) ...[
                    Text("Checkout ${cart.current!['request']['id']}"),
                    for (final (i, lines)
                        in (cart.current!['request']['stores'] as List).indexed)
                      Text(
                        "${cart.current!['names'][i]} · ${money((lines as List).fold<int>(0, (sum, l) => sum + (l['cents'] as int) * (l['quantity'] as int)), 'THB')}",
                      ),
                    FilledButton(
                      onPressed: () => run(cart.retry),
                      child: const Text('Retry original checkout'),
                    ),
                  ],
                  TextButton(
                    onPressed: () => run(cart.browse),
                    child: const Text('Start a new cart'),
                  ),
                ] else if (cart.shops.isEmpty)
                  OutlinedButton(
                    onPressed: () => run(cart.open),
                    child: const Text('Try again'),
                  )
                else
                  ...shopping(),
                if (!review && cart.history.isNotEmpty) ...[
                  heading('Saved checkouts'),
                  for (final entry in cart.history)
                    ListTile(
                      title: Text((entry['names'] as List).join(' · ')),
                      subtitle: Text(entry['request']['id']),
                      onTap: () => run(() => cart.recover(entry)),
                    ),
                ],
              ],
            ),
          );
        },
      ),
    ),
  );
}
