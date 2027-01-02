import 'dart:convert';

import 'cart.dart';
import 'catalog.dart';
import 'customer.dart';
import 'session.dart';

class SplitCart {
  final Customer user;
  final SessionVault journal;
  late final String owner;
  late final int generation;
  SplitCart(this.user, this.journal) {
    owner = jsonEncode([user.config.binding, user.account!['subject']]);
    generation = user.generation;
  }
  void check() {
    if (!user.signedIn || generation != user.generation) throw Unauthorized();
  }

  List<Data> shops = [];
  final _applied = <String>{};
  bool applied(Variant v) => _applied.contains(v.id);
  int price(Variant v) => applied(v) ? v.coupon!.cents : v.cents;
  String offer(Variant v) => applied(v) ? v.coupon!.id : v.id;
  void toggle(Variant v) {
    if (current != null || v.coupon == null) return;
    if (!_applied.remove(v.id)) _applied.add(v.id);
  }

  final counts = <String, int>{};
  List<Data> history = [];
  Data? current, receipt;
  Future<void> open() async {
    final entries = jsonDecode(await journal.read() ?? '[]') as List;
    check();
    history = entries.cast<Data>().where((e) => e['owner'] == owner).toList();
    if (history.isNotEmpty) {
      await recover(history.first);
    } else {
      await browse();
    }
  }

  Future<void> browse() async {
    check();
    final data = await user.split('/split/catalog');
    final stores = (data['stores'] as List).cast<Data>();
    if (stores.length < 2 || stores.length > 5) throw const FormatException();
    final ids = <String>{};
    for (final s in stores) {
      for (final raw in s['products']) {
        final p = Product(raw);
        for (final v in p.options) {
          final coupon = v.coupon;
          if (coupon != null &&
              (!ids.add(coupon.id) ||
                  coupon.cents <= 0 ||
                  coupon.cents >= v.cents ||
                  v.regularCents != null ||
                  !RegExp(r'^[A-Z0-9]{3,20}$').hasMatch(coupon.code))) {
            throw const FormatException();
          }
          if (v.regularCents != null && v.regularCents! <= v.cents) {
            throw const FormatException();
          }
        }
        if (p.currency != 'THB' ||
            p.options.any(
              (v) => !ids.add(v.id) || v.cents <= 0 || v.stock == null,
            )) {
          throw const FormatException();
        }
      }
    }
    check();
    shops = stores;
    counts.clear();
    _applied.clear();
    current = null;
    receipt = null;
  }

  // Preserve only unchanged offers. Never silently reduce a requested quantity.
  Future<int> refreshAvailability() async {
    if (current != null) throw StateError('Checkout in progress');
    final selected = {
      for (final shop in shops)
        for (final l in lines(shop))
          if (l.quantity > 0)
            (
              l.product.store,
              l.variant.id,
              l.variant.cents,
              l.variant.label,
              l.product.title,
            ): (
              l.quantity,
              offer(l.variant),
              price(l.variant),
            ),
    };
    await browse();
    for (final shop in shops) {
      for (final l in lines(shop)) {
        final saved =
            selected[(
              l.product.store,
              l.variant.id,
              l.variant.cents,
              l.variant.label,
              l.product.title,
            )];
        if (saved != null && saved.$1 <= l.variant.stock!) {
          if (saved.$2 != l.variant.id) {
            if (l.variant.coupon?.id != saved.$2 ||
                l.variant.coupon?.cents != saved.$3) {
              continue;
            }
            _applied.add(l.variant.id);
          }
          counts[l.variant.id] = saved.$1;
        }
      }
    }
    return selected.length - counts.length;
  }

  Iterable<Line> lines(Data shop) sync* {
    for (final raw in shop['products']) {
      final p = Product(raw);
      for (final v in p.options) {
        yield (product: p, variant: v, quantity: counts[v.id] ?? 0);
      }
    }
  }

  int subtotal(Data s) =>
      lines(s).fold(0, (sum, l) => sum + l.quantity * price(l.variant));
  bool get ready => shops.isNotEmpty && shops.every((s) => subtotal(s) > 0);
  void adjust(Data s, Variant v, int delta) {
    final next = (counts[v.id] ?? 0) + delta;
    if (next < 0 || next > 99 || next > v.stock! || current != null) return;
    if (next == 1 && lines(s).where((l) => l.quantity > 0).length >= 10) return;
    counts[v.id] = next;
  }

  Future<void> submit(String address) async {
    if (!ready || current != null) throw StateError('Review required');
    final request = {
      'id': Cart().request()['id'],
      'confirmed': true,
      'address': address,
      'stores': [
        for (final s in shops)
          [
            for (final l in lines(s))
              if (l.quantity > 0)
                {
                  'id': offer(l.variant),
                  'quantity': l.quantity,
                  'cents': price(l.variant),
                },
          ],
      ],
    };
    final entry = {
      'owner': owner,
      'request': request,
      'names': [for (final s in shops) s['name']],
    };
    final saved = jsonDecode(await journal.read() ?? '[]') as List;
    check();
    await journal.write(jsonEncode([entry, ...saved]));
    history.insert(0, entry);
    current = entry;
    await retry();
  }

  Future<void> recover(Data entry) async {
    check();
    current = entry;
    receipt = null;
    final id = entry['request']['id'];
    accept(await user.split('/split/$id'));
  }

  void accept(Data result) {
    if (result['id'] != current!['request']['id'] ||
        result['orders'].length != current!['names'].length) {
      throw const FormatException();
    }
    receipt = result;
  }

  Future<void> retry() async {
    check();
    accept(await user.split('/split', current!['request']));
  }

  List<Data> get payable {
    final active = (receipt?['orders'] as List? ?? [])
        .cast<Data>()
        .where(
          (o) =>
              !const {'Cancelled', 'Declined', 'Expired'}.contains(o['status']),
        )
        .toList();
    if (active.any(
      (o) =>
          o['status'] != 'Accepted' ||
          o['currency'] != 'THB' ||
          o['captured'] != 0 ||
          o['total'] <= 0,
    )) {
      return [];
    }
    return active;
  }

  int get due => payable.fold(0, (sum, o) => sum + (o['total'] as int));

  Future<void> pay() async {
    check();
    if (payable.isEmpty) throw StateError('Orders require review');
    final id = receipt!['id'];
    final parts = [
      for (final o in payable)
        {'child': o['id'], 'revision': o['revision'], 'cents': o['total']},
    ];
    final saved = jsonDecode((await journal.read())!) as List;
    final entry = saved.cast<Data>().singleWhere(
      (e) => e['owner'] == owner && e['request']['id'] == id,
    );
    Data? command = entry['charge'];
    if (command == null || jsonEncode(command['parts']) != jsonEncode(parts)) {
      command = {
        'operation': Cart().request()['id'],
        'confirmed': true,
        'parts': parts,
        'total': due,
      };
      entry['charge'] = command;
      check();
      await journal.write(jsonEncode(saved));
    }
    check();
    receipt = null;
    final result = await user.split('/split/$id/charge', command);
    for (final part in parts) {
      final row = (result['orders'] as List).singleWhere(
        (o) => o['id'] == part['child'],
      );
      if (row['captureOperation'] != command['operation'] ||
          row['captured'] != part['cents']) {
        throw const FormatException();
      }
    }
    accept(result);
  }

  Future<void> cancel(Data order) => _change(order, 'cancel');
  Future<void> requestReturn(Data order) => _change(order, 'return');
  Future<void> _change(Data order, String action) async {
    check();
    final id = receipt!['id'];
    receipt = null;
    accept(
      await user.split('/split/$id/$action', {
        'confirmed': true,
        'child': order['id'],
        'revision': order['revision'],
      }),
    );
  }
}

class SecureCheckouts implements SessionVault {
  static const key = 'merchora.customer.split.v1';
  final storage = const PlatformSessionVault().storage;
  @override
  Future<String?> read() => storage.read(key: key);
  @override
  Future<void> write(String value) => storage.write(key: key, value: value);
  @override
  Future<void> clear() => storage.delete(key: key);
}
