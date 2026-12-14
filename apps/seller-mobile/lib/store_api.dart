import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';

import 'config.dart';

class ApiFailure implements Exception {
  final int status;
  const ApiFailure(this.status);
}

abstract interface class JsonTransport {
  Future<Object?> get(Uri uri, String token);
}

abstract interface class JsonCommandTransport {
  Future<Object?> post(Uri uri, String token, {Map<String, String>? body});
}

abstract interface class JsonReplacementTransport {
  Future<Object?> put(
    Uri uri,
    String token, {
    required Map<String, Object> body,
  });
}

class NativeJsonTransport
    implements JsonTransport, JsonCommandTransport, JsonReplacementTransport {
  final String developmentCaPem;
  NativeJsonTransport({this.developmentCaPem = ''});
  @override
  Future<Object?> get(Uri uri, String token) => _request(uri, token, 'GET');

  @override
  Future<Object?> post(Uri uri, String token, {Map<String, String>? body}) =>
      _request(uri, token, 'POST', body: body);

  @override
  Future<Object?> put(
    Uri uri,
    String token, {
    required Map<String, Object> body,
  }) => _request(uri, token, 'PUT', body: body);

  Future<Object?> _request(
    Uri uri,
    String token,
    String method, {
    Map<String, Object>? body,
  }) async {
    final payload = body == null ? null : utf8.encode(jsonEncode(body));
    if (payload != null && payload.length > (method == 'PUT' ? 65536 : 2048)) {
      throw const FormatException('Request too large');
    }
    SecurityContext? context;
    if (developmentCaPem.isNotEmpty) {
      if (!kDebugMode ||
          uri.scheme != 'https' ||
          uri.host != 'localhost' ||
          uri.port != 5443) {
        throw const FormatException(
          'Development trust is restricted to debug localhost API',
        );
      }
      // iOS uses the owned simulator/device trust store. Other debug runtimes
      // trust this public development CA for this connection only, with normal
      // chain, hostname and expiry validation; never use badCertificateCallback.
      if (!Platform.isIOS) {
        context = SecurityContext()
          ..setTrustedCertificatesBytes(utf8.encode(developmentCaPem));
      }
    }
    final client = HttpClient(context: context)
      ..connectionTimeout = const Duration(seconds: 10);
    try {
      return await (() async {
        final request = await client.openUrl(method, uri);
        request.followRedirects = false;
        request.headers.set(HttpHeaders.authorizationHeader, 'Bearer $token');
        request.headers.set(HttpHeaders.acceptHeader, 'application/json');
        if (method != 'GET') {
          request.contentLength = payload?.length ?? 0;
          if (payload != null) {
            request.headers.contentType = ContentType.json;
            request.add(payload);
          }
        }
        final response = await request.close();
        if (response.statusCode != 200) throw ApiFailure(response.statusCode);
        if (response.headers.contentType?.mimeType != 'application/json') {
          throw const FormatException('Invalid response');
        }
        final bytes = <int>[];
        await for (final chunk in response) {
          if (bytes.length + chunk.length > 262144) {
            throw const FormatException('Response too large');
          }
          bytes.addAll(chunk);
        }
        return jsonDecode(utf8.decode(bytes));
      })().timeout(const Duration(seconds: 15));
    } finally {
      client.close(force: true);
    }
  }
}

String _text(Map<String, dynamic> data, String key, int max) {
  final value = data[key];
  if (value is! String || value.isEmpty || value.length > max) {
    throw const FormatException('Invalid response');
  }
  return value;
}

final _guid = RegExp(r'^[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}$');
final _slug = RegExp(r'^[a-z0-9]+(?:-[a-z0-9]+)*$');

String normalizeStoreName(String value) {
  final name = value.trim();
  if (name.isEmpty ||
      value.length > 160 ||
      RegExp(r'[\x00-\x1f\x7f-\x9f]').hasMatch(value)) {
    throw const FormatException('Invalid store name');
  }
  return name;
}

String normalizeStoreSlug(String value) {
  final slug = value.trim().toLowerCase();
  if (value.length > 63 || slug.length < 3 || !_slug.hasMatch(slug)) {
    throw const FormatException('Invalid store slug');
  }
  return slug;
}

class SellerStore {
  final String id, tenantId, name, slug, publicationStatus;
  final bool? configured;
  SellerStore.fromJson(Map<String, dynamic> data)
    : id = _text(data, 'id', 36),
      tenantId = _text(data, 'tenantId', 36),
      name = _text(data, 'name', 160),
      slug = _text(data, 'slug', 80),
      publicationStatus = _text(data, 'publicationStatus', 32),
      configured = data['isConfigured'] as bool? {
    if (!_guid.hasMatch(id) ||
        !_guid.hasMatch(tenantId) ||
        !_slug.hasMatch(slug)) {
      throw const FormatException('Invalid store');
    }
  }
}

class StorePage {
  final List<SellerStore> stores;
  final String? next;
  StorePage(this.stores, this.next);
}

class StoreSummary {
  final int total, configured, unconfigured;
  StoreSummary.fromJson(Map<String, dynamic> data)
    : total = data['totalStores'] as int,
      configured = data['configuredStores'] as int,
      unconfigured = data['unconfiguredStores'] as int {
    if (total < 0 ||
        configured < 0 ||
        unconfigured < 0 ||
        configured + unconfigured != total) {
      throw const FormatException('Invalid summary');
    }
  }
}

class StoreApi {
  final AppConfig config;
  final JsonTransport transport;
  StoreApi(this.config, this.transport);

  Future<SellerStore> create(
    String token, {
    required String tenantId,
    required String name,
    required String slug,
  }) async {
    if (!_guid.hasMatch(tenantId) ||
        tenantId == '00000000-0000-0000-0000-000000000000') {
      throw const FormatException('Invalid tenant');
    }
    final normalizedName = normalizeStoreName(name);
    final normalizedSlug = normalizeStoreSlug(slug);
    final writer = transport;
    if (writer is! JsonCommandTransport) {
      throw const FormatException('Commands unavailable');
    }
    final result = SellerStore.fromJson(
      await (writer as JsonCommandTransport).post(
        config.api.replace(path: '/api/tenants/$tenantId/stores'),
        token,
        body: {'name': normalizedName, 'slug': normalizedSlug},
      ) as Map<String, dynamic>,
    );
    if (result.tenantId.toLowerCase() != tenantId.toLowerCase() ||
        result.name != normalizedName ||
        result.slug != normalizedSlug ||
        result.publicationStatus != 'Unpublished' ||
        result.id == '00000000-0000-0000-0000-000000000000') {
      throw const FormatException('Conflicting store response');
    }
    return result;
  }

  Future<StoreSummary> summary(String token) async => StoreSummary.fromJson(
    await transport.get(
      config.api.replace(path: '/api/seller/dashboard'),
      token,
    ) as Map<String, dynamic>,
  );

  Future<StorePage> list(String token, {String? after}) async {
    if (after != null && (after.length > 80 || !_slug.hasMatch(after))) {
      throw const FormatException('Invalid cursor');
    }
    final data = await transport.get(
      config.api.replace(
        path: '/api/seller/stores',
        queryParameters: {'pageSize': '20', 'afterSlug': ?after},
      ),
      token,
    ) as Map<String, dynamic>;
    final items = data['items'] as List;
    if (items.length > 20) throw const FormatException('Oversized page');
    final stores = items
        .map((e) => SellerStore.fromJson(e as Map<String, dynamic>))
        .toList();
    var previous = after;
    for (final store in stores) {
      if (previous != null && store.slug.compareTo(previous) <= 0) {
        throw const FormatException('Invalid order');
      }
      previous = store.slug;
    }
    final next = data['nextAfterSlug'] as String?;
    if (next != null &&
        (stores.isEmpty || next != stores.last.slug || !_slug.hasMatch(next))) {
      throw const FormatException('Invalid cursor');
    }
    return StorePage(stores, next);
  }

  Future<SellerStore> detail(String token, SellerStore store) async {
    final result = SellerStore.fromJson(
      await transport.get(
        config.api.replace(
          path: '/api/tenants/${store.tenantId}/stores/${store.id}',
        ),
        token,
      ) as Map<String, dynamic>,
    );
    if (result.id != store.id || result.tenantId != store.tenantId) {
      throw const FormatException('Mismatched store');
    }
    return result;
  }
}
