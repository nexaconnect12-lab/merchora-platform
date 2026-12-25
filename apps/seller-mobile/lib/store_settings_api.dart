import 'package:flutter/foundation.dart';

import 'config.dart';
import 'store_api.dart';

const settingsFields = [
  'description',
  'businessCountry',
  'defaultCurrency',
  'preferredLanguage',
  'deliveryPolicy',
  'returnPolicy',
  'cancellationPolicy',
];
const settingsLabels = [
  'Description',
  'Business country',
  'Default currency',
  'Preferred language',
  'Delivery policy',
  'Return policy',
  'Cancellation policy',
];
const settingsCountries = [
  'SG',
  'MY',
  'TH',
  'ID',
  'PH',
  'VN',
  'AU',
  'GB',
  'JP',
  'US',
  'CN',
  'HK',
];
const settingsCurrencies = [
  'SGD',
  'MYR',
  'THB',
  'IDR',
  'PHP',
  'VND',
  'AUD',
  'GBP',
  'JPY',
  'USD',
  'EUR',
  'CNY',
  'HKD',
];
const settingsLanguages = ['en', 'ms', 'th', 'id', 'fil', 'vi', 'zh', 'ja'];
// Stay exactly representable across the existing web and native clients.
const maxSettingsRevision = 9007199254740990;

class SettingsValues {
  final Map<String, String> fields;
  SettingsValues(Map<String, String> fields)
    : fields = Map.unmodifiable(fields) {
    if (fields.length != settingsFields.length ||
        !settingsFields.every(fields.containsKey)) {
      throw const FormatException('Invalid settings fields');
    }
  }
  SettingsValues normalized() {
    final result = Map<String, String>.from(fields);
    for (final field in settingsFields) {
      final value = fields[field]!;
      final limit = field == 'description'
          ? 2000
          : field.endsWith('Policy')
          ? 4000
          : field == 'businessCountry'
          ? 2
          : 3;
      if (value.length > limit ||
          RegExp(r'[\x00-\x08\x0b\x0c\x0e-\x1f\x7f-\x9f]').hasMatch(value)) {
        throw const FormatException('Invalid settings text');
      }
      result[field] = value
          .replaceAll('\r\n', '\n')
          .replaceAll('\r', '\n')
          .trim();
    }
    result['businessCountry'] = result['businessCountry']!.toUpperCase();
    result['defaultCurrency'] = result['defaultCurrency']!.toUpperCase();
    result['preferredLanguage'] = result['preferredLanguage']!.toLowerCase();
    if (!settingsCountries.contains(result['businessCountry']) ||
        !settingsCurrencies.contains(result['defaultCurrency']) ||
        !settingsLanguages.contains(result['preferredLanguage'])) {
      throw const FormatException('Unsupported settings codes');
    }
    return SettingsValues(result);
  }
}

class StoreSettings {
  final int revision;
  final SettingsValues values;
  StoreSettings(this.revision, this.values);
  factory StoreSettings.parse(Object? raw, SellerStore store) {
    final data = raw as Map<String, dynamic>;
    final revision = data['revision'];
    if (data['tenantId'] != store.tenantId ||
        data['storeId'] != store.id ||
        revision is! int ||
        revision < 0 ||
        revision > maxSettingsRevision) {
      throw const FormatException('Invalid settings response');
    }
    final values = SettingsValues({
      for (final field in settingsFields) field: data[field] as String,
    });
    if (revision == 0) {
      if (values.fields.values.any((value) => value.isNotEmpty)) {
        throw const FormatException('Invalid initial settings');
      }
    } else if (!mapEquals(values.fields, values.normalized().fields)) {
      throw const FormatException('Invalid saved settings');
    }
    return StoreSettings(revision, values);
  }
}

class StoreSettingsApi {
  final AppConfig config;
  final JsonTransport transport;
  StoreSettingsApi(this.config, this.transport);
  Uri _uri(SellerStore store) {
    final id = RegExp(
      r'^[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}$',
    );
    for (final value in [store.tenantId, store.id]) {
      if (!id.hasMatch(value) ||
          value == '00000000-0000-0000-0000-000000000000') {
        throw const FormatException('Invalid settings target');
      }
    }
    return config.api.replace(
      path: '/api/tenants/${store.tenantId}/stores/${store.id}/configuration',
    );
  }

  Future<StoreSettings> read(String token, SellerStore store) async =>
      StoreSettings.parse(await transport.get(_uri(store), token), store);

  Future<StoreSettings> replace(
    String token,
    SellerStore store,
    int revision,
    SettingsValues draft,
  ) async {
    if (revision < 0 || revision >= maxSettingsRevision) {
      throw const FormatException('Invalid settings revision');
    }
    final values = draft.normalized();
    final writer = transport;
    if (writer is! JsonReplacementTransport) {
      throw const FormatException('Settings commands unavailable');
    }
    final result = StoreSettings.parse(
      await (writer as JsonReplacementTransport).put(
        _uri(store),
        token,
        body: {'expectedRevision': revision, ...values.fields},
      ),
      store,
    );
    if (result.revision != revision + 1 ||
        !mapEquals(result.values.fields, values.fields)) {
      throw const FormatException('Conflicting settings response');
    }
    return result;
  }
}
