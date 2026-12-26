import 'dart:convert';

import 'package:flutter/services.dart';

String usd(int cents) => money(cents, "USD");
String money(int cents, String currency) =>
    '$currency ${cents ~/ 100}.${(cents % 100).toString().padLeft(2, '0')}';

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
  final bool thumbnail;
  final String currency, title, category, image, store, description;
  final List<Variant> options;
  Product(Map p)
    : thumbnail = p['currency'] != null,
      currency = p['currency'] ?? 'USD',
      title = p['title'],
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
