import 'dart:convert';

import 'package:material_ui/material_ui.dart';

import 'catalog.dart';
import 'cart.dart';

class Products extends StatefulWidget {
  final String? store;
  final Set<String> favorites;
  final List<Product>? items;
  const Products(this.store, this.favorites, {this.items, super.key});
  @override
  State<Products> createState() => _Products();
}

class _Products extends State<Products> {
  late final Future<List<Product>> load = widget.items == null
      ? catalog()
      : Future.value(widget.items!);
  String query = '', category = 'All';
  bool only = false;
  bool ascending = true;
  @override
  Widget build(BuildContext context) => FutureBuilder(
    future: load,
    builder: (context, snapshot) {
      if (snapshot.hasError) {
        return const Text('Sample catalog unavailable.');
      }
      if (!snapshot.hasData) {
        return const LinearProgressIndicator();
      }
      final all = snapshot.data!.where(
        (p) => widget.store == null || widget.store == p.store,
      );
      final list =
          all
              .where(
                (p) =>
                    (category == 'All' || p.category == category) &&
                    (!only || widget.favorites.contains(p.options.first.id)) &&
                    '${p.title} ${p.description} ${p.category}'
                        .toLowerCase()
                        .contains(query.trim().toLowerCase()),
              )
              .toList()
            ..sort((a, b) => a.title.compareTo(b.title) * (ascending ? 1 : -1));
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const SizedBox(height: 16),
          TextField(
            decoration: const InputDecoration(
              labelText: 'Search products',
              prefixIcon: Icon(Icons.search),
              border: OutlineInputBorder(),
            ),
            onChanged: (v) => setState(() => query = v),
          ),
          Wrap(
            spacing: 6,
            children: [
              for (final name in {'All', ...all.map((p) => p.category)})
                ChoiceChip(
                  label: Text(name),
                  selected: category == name,
                  onSelected: (_) => setState(() => category = name),
                ),
              FilterChip(
                label: const Text('Favorites'),
                selected: only,
                onSelected: (v) => setState(() => only = v),
              ),
              ActionChip(
                label: Text(ascending ? 'A–Z' : 'Z–A'),
                onPressed: () => setState(() => ascending = !ascending),
              ),
            ],
          ),
          if (list.isEmpty) const Text('No matching products.'),
          for (final p in list)
            ProductCard(
              p,
              key: ValueKey(p.options.first.id),
              favorite: widget.favorites.contains(p.options.first.id),
              toggle: () => setState(() {
                if (!widget.favorites.add(p.options.first.id)) {
                  widget.favorites.remove(p.options.first.id);
                }
              }),
            ),
        ],
      );
    },
  );
}

class ProductCard extends StatefulWidget {
  final Product product;
  final bool favorite;
  final VoidCallback toggle;
  const ProductCard(
    this.product, {
    super.key,
    required this.favorite,
    required this.toggle,
  });
  @override
  State<ProductCard> createState() => _ProductCard();
}

class _ProductCard extends State<ProductCard> {
  int index = 0;
  @override
  Widget build(BuildContext context) {
    final p = widget.product, v = p.options[index];
    return Card(
      clipBehavior: Clip.antiAlias,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (p.thumbnail)
            Image.memory(
              base64Decode(p.image),
              semanticLabel: p.title,
              height: 190,
              fit: BoxFit.contain,
            )
          else
            Image.asset(
              'assets/${p.image}.png',
              semanticLabel: p.title,
              height: 190,
              fit: BoxFit.contain,
              cacheWidth: 560,
            ),
          Padding(
            padding: const EdgeInsets.all(14),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text('${p.store.toUpperCase()}  /  ${p.category}'),
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        p.title,
                        style: Theme.of(context).textTheme.titleLarge,
                      ),
                    ),
                    IconButton(
                      onPressed: widget.toggle,
                      tooltip: 'Favorite ${p.title}',
                      icon: Icon(
                        widget.favorite
                            ? Icons.favorite
                            : Icons.favorite_border,
                      ),
                    ),
                  ],
                ),
                Text(p.description),
                Wrap(
                  spacing: 8,
                  children: [
                    for (int i = 0; i < p.options.length; i++)
                      ChoiceChip(
                        label: Text(p.options[i].label),
                        selected: i == index,
                        onSelected: (_) => setState(() => index = i),
                      ),
                  ],
                ),
                Text(
                  money(v.cents, p.currency),
                  style: Theme.of(context).textTheme.titleMedium,
                ),
                FilledButton.icon(
                  onPressed: () {
                    final note = Basket.of(context).add(p, v);
                    ScaffoldMessenger.of(context)
                      ..hideCurrentSnackBar()
                      ..showSnackBar(
                        SnackBar(content: Text(note ?? 'Added to cart')),
                      );
                  },
                  icon: const Icon(Icons.add_shopping_cart),
                  label: const Text('Add to cart'),
                ),
                Text(
                  v.stock == null
                      ? 'Pre-order · estimated price'
                      : '${v.stock} ready to order',
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
