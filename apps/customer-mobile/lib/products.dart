import 'dart:convert';

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

String usd(int cents) =>
    'USD ${cents ~/ 100}.${(cents % 100).toString().padLeft(2, '0')}';

class Variant {
  final String id, label;
  final int cents;
  final int? stock;
  Variant(Map v)
    : id = v['id'],
      label = v['label'],
      cents = v['cents'],
      stock = v['stock'];
}

class Product {
  final String title, category, image, store, description;
  final List<Variant> options;
  Product(Map p)
    : title = p['title'],
      category = p['category'],
      image = p['image'],
      store = p['store'],
      description = p['description'],
      options = [for (final v in p['options']) Variant(v)];
}

Future<List<Product>> catalog() async => [
  for (final p in jsonDecode(
    await rootBundle.loadString('assets/catalog.json'),
  ))
    Product(p),
];

class Products extends StatefulWidget {
  final String? store;
  final Set<String> favorites;
  const Products(this.store, this.favorites, {super.key});
  @override
  State<Products> createState() => _Products();
}

class _Products extends State<Products> {
  final load = catalog();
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
                    (!only || widget.favorites.contains(p.image)) &&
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
              key: ValueKey(p.image),
              favorite: widget.favorites.contains(p.image),
              toggle: () => setState(() {
                if (!widget.favorites.add(p.image)) {
                  widget.favorites.remove(p.image);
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
                  usd(v.cents),
                  style: Theme.of(context).textTheme.titleMedium,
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
