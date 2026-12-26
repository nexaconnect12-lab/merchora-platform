import 'customer.dart';
import 'products.dart';

import 'package:flutter/foundation.dart';
import 'package:material_ui/material_ui.dart';

typedef Shop = ({
  String id,
  String name,
  String location,
  String summary,
  Color color,
});
const shops = <Shop>[
  (
    id: 'orchard',
    name: 'Orchard Home',
    location: 'Yangon',
    summary: 'Kitchen and everyday homeware',
    color: Color(0xff175641),
  ),
  (
    id: 'harbor',
    name: 'Harbor Goods',
    location: 'Mandalay',
    summary: 'Travel and small accessories',
    color: Color(0xff23476b),
  ),
];
List<Shop> findStores(String query, Set<String> followed, bool onlyFollowing) {
  final q = query.trim().toLowerCase();
  return shops
      .where(
        (s) =>
            (!onlyFollowing || followed.contains(s.id)) &&
            '${s.name} ${s.location} ${s.summary}'.toLowerCase().contains(q),
      )
      .toList();
}

class Discovery extends StatefulWidget {
  const Discovery({super.key});
  @override
  State<Discovery> createState() => _Discovery();
}

class _Discovery extends State<Discovery> {
  final favorites = <String>{};
  bool browse = false;
  String query = '';
  bool only = false;
  final followed = <String>{};
  Shop? selected;
  @override
  Widget build(BuildContext context) {
    if (!kDebugMode) return const Text('No published stores.');
    final store = selected;
    if (browse) {
      return Column(
        children: [
          TextButton(
            onPressed: () => setState(() => browse = false),
            child: const Text('Back to stores'),
          ),
          Products(null, favorites),
        ],
      );
    }
    if (store != null) {
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Align(
            alignment: Alignment.centerLeft,
            child: TextButton.icon(
              onPressed: () => setState(() => selected = null),
              icon: const Icon(Icons.arrow_back),
              label: const Text('All stores'),
            ),
          ),
          Text(store.name, style: Theme.of(context).textTheme.headlineSmall),
          Text('${store.location} · ${store.summary}'),
          Products(store.id, favorites),
        ],
      );
    }
    final results = findStores(query, followed, only);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        FilledButton(
          onPressed: () => setState(() => browse = true),
          child: const Text('Shop all products'),
        ),
        const Text('Sample stores · private shopping rehearsal'),
        const SizedBox(height: 14),
        TextField(
          decoration: const InputDecoration(
            labelText: 'Search stores or cities',
            prefixIcon: Icon(Icons.search),
            border: OutlineInputBorder(),
          ),
          onChanged: (v) => setState(() => query = v),
        ),
        Align(
          alignment: Alignment.centerLeft,
          child: FilterChip(
            label: const Text('Following'),
            selected: only,
            onSelected: (v) => setState(() => only = v),
          ),
        ),
        if (results.isEmpty) const Text('No matching stores.'),
        for (final s in results)
          Card(
            color: s.color,
            clipBehavior: Clip.antiAlias,
            child: Padding(
              padding: const EdgeInsets.all(18),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: Text(
                          s.location,
                          style: const TextStyle(color: Colors.white70),
                        ),
                      ),
                      IconButton(
                        color: Colors.white,
                        tooltip: followed.contains(s.id)
                            ? 'Unfollow ${s.name}'
                            : 'Follow ${s.name}',
                        icon: Icon(
                          followed.contains(s.id)
                              ? Icons.favorite
                              : Icons.favorite_border,
                        ),
                        onPressed: () => setState(() {
                          if (!followed.add(s.id)) followed.remove(s.id);
                        }),
                      ),
                    ],
                  ),
                  Text(
                    s.name,
                    style: Theme.of(context).textTheme.headlineSmall
                        ?.copyWith(color: Colors.white),
                  ),
                  Text(s.summary, style: const TextStyle(color: Colors.white)),
                  const SizedBox(height: 16),
                  OutlinedButton(
                    onPressed: () => setState(() => selected = s),
                    style: OutlinedButton.styleFrom(
                      foregroundColor: Colors.white,
                      side: const BorderSide(color: Colors.white54),
                    ),
                    child: Text('Visit ${s.name}'),
                  ),
                ],
              ),
            ),
          ),
      ],
    );
  }
}

class LinkedShop extends StatefulWidget {
  final Customer? user;
  const LinkedShop(this.user, {super.key});
  @override
  State<LinkedShop> createState() => _LinkedShop();
}

class _LinkedShop extends State<LinkedShop> {
  final favorites = <String>{};
  @override
  Widget build(BuildContext context) {
    final user = widget.user;
    if (!kDebugMode || user == null || !user.signedIn) {
      return const Text(
        'Sign in from Account to view the private Seller catalog.',
      );
    }
    final shop = user.shop;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        FilledButton(
          onPressed: user.busy ? null : user.refreshCatalog,
          child: const Text('Refresh Seller catalog'),
        ),
        if (shop != null) ...[
          Text(shop['name'], style: Theme.of(context).textTheme.headlineSmall),
          Text(
            shop['more'] == true
                ? 'First page · THB listings'
                : 'Private THB listings',
          ),
          if (user.products.isEmpty)
            const Text('No approved products available.')
          else
            Products(
              null,
              favorites,
              key: ObjectKey(user.products),
              items: user.products,
            ),
        ],
      ],
    );
  }
}
