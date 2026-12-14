import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:seller/main.dart';

import 'security_test.dart' as fixture;
import 'store_creation_widget_test.dart' as ui;
import 'store_settings_test.dart' as settings;

void main() {
  testWidgets(
    'private settings at narrow width retain conflicts until explicit revision choice and save',
    (tester) async {
      tester.view.physicalSize = const Size(360, 800);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);
      final transport = settings.SettingsTransport();
      final state = fixture.controller(
        fixture.MemoryVault(),
        fixture.FakeIdentity(),
        transport,
      );
      await tester.pumpWidget(SellerApp(controller: state));
      await tester.pumpAndSettle();
      await ui.tapLabel(tester, 'Sign in with Merchora');
      expect(find.text('Private saved policy'), findsNothing);
      await ui.tapLabel(tester, 'Fixture store');
      expect(find.text('Private saved policy'), findsNothing);
      await ui.tapLabel(tester, 'Edit private settings');
      final policy = find.widgetWithText(TextFormField, 'Delivery policy');
      expect(
        tester.widget<TextFormField>(policy).controller!.text,
        'Private saved policy',
      );
      expect(transport.writes, isEmpty);
      await ui.reveal(tester, policy);
      await tester.enterText(policy, 'My private draft');
      transport.current = settings.settings(
        revision: 2,
        fields: settings.values(policy: 'Other current policy'),
      );
      await ui.tapLabel(tester, 'Save private settings');
      expect(
        tester.widget<TextFormField>(policy).controller!.text,
        'My private draft',
      );
      expect(
        tester
            .widget<FilledButton>(
              find.widgetWithText(FilledButton, 'Save private settings'),
            )
            .onPressed,
        isNull,
      );
      await ui.tapLabel(tester, 'Load current settings');
      expect(find.textContaining('Other current policy'), findsOneWidget);
      expect(
        tester.widget<TextFormField>(policy).controller!.text,
        'My private draft',
      );
      await ui.tapLabel(tester, 'Keep my edits using current revision');
      expect(transport.writes.length, 1);
      expect(
        tester.widget<TextFormField>(policy).controller!.text,
        'My private draft',
      );
      await ui.tapLabel(tester, 'Save private settings');
      expect(transport.writes.last.body['expectedRevision'], 2);
      expect(state.settingsSnapshot!.revision, 3);
      expect(transport.current['deliveryPolicy'], 'My private draft');
      await ui.tapLabel(tester, 'Back to store — discard unsaved edits');
      expect(state.settingsSnapshot, isNull);
      expect(find.textContaining('My private draft'), findsNothing);
      expect(find.textContaining('Other current policy'), findsNothing);
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox());
    },
  );

  testWidgets(
    'discard is explicit and access loss removes drafts and private comparison',
    (tester) async {
      final transport = settings.SettingsTransport();
      final state = fixture.controller(
        fixture.MemoryVault(),
        fixture.FakeIdentity(),
        transport,
      );
      await tester.pumpWidget(SellerApp(controller: state));
      await tester.pumpAndSettle();
      await ui.tapLabel(tester, 'Sign in with Merchora');
      await ui.tapLabel(tester, 'Fixture store');
      await ui.tapLabel(tester, 'Edit private settings');
      final policy = find.widgetWithText(TextFormField, 'Delivery policy');
      await ui.reveal(tester, policy);
      await tester.enterText(policy, 'Unsaved private draft');
      transport.current = settings.settings(
        revision: 2,
        fields: settings.values(policy: 'Current private text'),
      );
      await ui.tapLabel(tester, 'Load current settings');
      expect(
        tester.widget<TextFormField>(policy).controller!.text,
        'Unsaved private draft',
      );
      await ui.tapLabel(tester, 'Discard edits and load current settings');
      expect(
        tester.widget<TextFormField>(policy).controller!.text,
        'Current private text',
      );
      expect(transport.writes, isEmpty);
      transport.writeStatus = 404;
      await ui.tapLabel(tester, 'Save private settings');
      expect(state.settingsOpen, isFalse);
      expect(find.textContaining('Current private text'), findsNothing);
      expect(find.textContaining('Unsaved private draft'), findsNothing);
      expect(state.settingsSnapshot, isNull);
      expect(state.latestSettings, isNull);
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox());
    },
  );

  testWidgets(
    'initial settings require supported choices and blank optional policies clear on save',
    (tester) async {
      final transport = settings.SettingsTransport()
        ..current = settings.settings(
          revision: 0,
          fields: {
            'description': '',
            'businessCountry': '',
            'defaultCurrency': '',
            'preferredLanguage': '',
            'deliveryPolicy': '',
            'returnPolicy': '',
            'cancellationPolicy': '',
          },
        );
      final state = fixture.controller(
        fixture.MemoryVault(),
        fixture.FakeIdentity(),
        transport,
      );
      await tester.pumpWidget(SellerApp(controller: state));
      await tester.pumpAndSettle();
      await ui.tapLabel(tester, 'Sign in with Merchora');
      await ui.tapLabel(tester, 'Fixture store');
      await ui.tapLabel(tester, 'Edit private settings');
      await ui.tapLabel(tester, 'Save private settings');
      expect(transport.writes, isEmpty);
      expect(find.text('Select a supported value.'), findsNWidgets(3));
      for (final entry in [
        ('Business country', 'SG'),
        ('Default currency', 'SGD'),
        ('Preferred language', 'en'),
      ]) {
        final dropdown = find.widgetWithText(
          DropdownButtonFormField<String>,
          entry.$1,
        );
        await ui.reveal(tester, dropdown);
        await tester.tap(dropdown);
        await tester.pumpAndSettle();
        await tester.tap(find.text(entry.$2).last);
        await tester.pumpAndSettle();
      }
      await ui.tapLabel(tester, 'Save private settings');
      expect(transport.writes.single.body['expectedRevision'], 0);
      expect(transport.writes.single.body['deliveryPolicy'], '');
      expect(state.settingsSnapshot!.revision, 1);
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox());
    },
  );
}
