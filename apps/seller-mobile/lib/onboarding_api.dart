import 'config.dart';
import 'store_api.dart';

final _id = RegExp(r'^[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}$');

String _identifier(Object? value) {
  if (value is! String ||
      !_id.hasMatch(value) ||
      value == '00000000-0000-0000-0000-000000000000') {
    throw const FormatException('Invalid setup response');
  }
  return value;
}

String normalizeBusinessName(String value) {
  final name = value.trim();
  if (name.isEmpty ||
      value.length > 160 ||
      RegExp(r'[\x00-\x1f\x7f-\x9f]').hasMatch(value)) {
    throw const FormatException('Invalid business name');
  }
  return name;
}

class AccountProfile {
  final String id;
  AccountProfile.fromJson(Map<String, dynamic> data)
    : id = _identifier(data['id']);
}

class SellerProfile {
  final String id, tenantId, businessName, verificationStatus;
  SellerProfile.fromJson(Map<String, dynamic> data)
    : id = _identifier(data['sellerProfileId']),
      tenantId = _identifier(data['tenantId']),
      businessName = normalizeBusinessName(data['businessName'] as String),
      verificationStatus = data['verificationStatus'] as String {
    if (![
      'PendingVerification',
      'Verified',
      'Rejected',
      'Suspended',
    ].contains(verificationStatus)) {
      throw const FormatException('Invalid verification status');
    }
  }
}

/// Explicit commands only. Identity and ownership are always derived by the API.
class OnboardingApi {
  final AppConfig config;
  final JsonTransport transport;
  OnboardingApi(this.config, this.transport);

  Future<T?> _find<T>(
    String path,
    String token,
    T Function(Map<String, dynamic>) parse,
  ) async {
    try {
      return parse(
        await transport.get(config.api.replace(path: path), token)
            as Map<String, dynamic>,
      );
    } on ApiFailure catch (error) {
      if (error.status == 404) return null;
      rethrow;
    }
  }

  Future<AccountProfile?> account(String token) =>
      _find('/api/account/profile', token, AccountProfile.fromJson);
  Future<SellerProfile?> seller(String token) =>
      _find('/api/seller/profile', token, SellerProfile.fromJson);

  Future<Object?> _post(
    String path,
    String token, {
    Map<String, String>? body,
  }) {
    final writer = transport;
    if (writer is! JsonCommandTransport) {
      throw const FormatException('Commands unavailable');
    }
    return (writer as JsonCommandTransport).post(
      config.api.replace(path: path),
      token,
      body: body,
    );
  }

  Future<AccountProfile> createAccount(String token) async =>
      AccountProfile.fromJson(
        await _post('/api/account/profile', token) as Map<String, dynamic>,
      );

  Future<SellerProfile> createSeller(String token, String name) async {
    final normalized = normalizeBusinessName(name);
    final result = SellerProfile.fromJson(
      await _post(
        '/api/seller/onboarding',
        token,
        body: {'businessName': normalized},
      ) as Map<String, dynamic>,
    );
    if (result.businessName != normalized) {
      throw const FormatException('Conflicting setup response');
    }
    return result;
  }
}
