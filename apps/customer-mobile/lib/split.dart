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
        if (p.currency != 'THB' ||
            p.options.any(
              (v) => !ids.add(v.id) || v.cents <= 0 || v.stock == null,
            )) {
          throw const FormatException();
        }
      }
    }
    shops = stores;
    counts.clear();
    current = null;
    receipt = null;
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
      lines(s).fold(0, (sum, l) => sum + l.quantity * l.variant.cents);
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
                  'id': l.variant.id,
                  'quantity': l.quantity,
                  'cents': l.variant.cents,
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

  Future<void> cancel(Data order) async {
    check();
    final id = receipt!['id'];
    receipt = null;
    accept(
      await user.split('/split/$id/cancel', {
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
