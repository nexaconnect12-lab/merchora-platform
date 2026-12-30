import 'dart:io';

import 'package:customer/customer.dart';
import 'package:customer/main.dart' show CustomerApp;
import 'package:customer/session.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';

import 'stage_identity.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  if (!kDebugMode) throw StateError('Private development only');
  final stage = await StageIdentity.open();
  final customer = Customer(stage.config, stage, const PlatformSessionVault());
  runApp(CustomerApp(customer: customer));
  await customer.login(restore: true);
  if (await File('$cache/manual-verify').exists()) {
    if (!customer.signedIn) await customer.login();
    if (customer.signedIn) {
      final catalog = await customer.split('/split/catalog');
      if ((catalog['stores'] as List).length == 2) {
        await File('$cache/state').writeAsString('catalog');
      }
    }
  }
}
