import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:seller/main.dart';

import 'security_test.dart' as fixture;
import 'onboarding_test.dart' as setup;

void main() {
  testWidgets(
    'narrow setup requires separate submissions and shows pending existing business',
    (tester) async {
      tester.view.physicalSize = const Size(360, 800);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);
      final transport = setup.SetupTransport();
      final state = fixture.controller(
        fixture.MemoryVault(),
        fixture.FakeIdentity(),
        transport,
      );
      await tester.pumpWidget(SellerApp(controller: state));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Sign in with Merchora'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Account and seller setup'));
      await tester.pumpAndSettle();
      expect(transport.writes, isEmpty);
      await tester.ensureVisible(find.text('Create account profile'));
      await tester.tap(find.text('Create account profile'));
      await tester.pumpAndSettle();
      expect(transport.writes.length, 1);
      await tester.ensureVisible(find.byType(TextFormField));
      await tester.enterText(find.byType(TextFormField), '  ');
      await tester.ensureVisible(find.text('Create seller business'));
      await tester.tap(find.text('Create seller business'));
      await tester.pumpAndSettle();
      expect(
        find.text('Use 1–160 characters without control characters.'),
        findsOneWidget,
      );
      expect(transport.writes.length, 1);
      await tester.enterText(find.byType(TextFormField), 'Fixture business');
      await tester.ensureVisible(find.text('Create seller business'));
      await tester.tap(find.text('Create seller business'));
      await tester.pumpAndSettle();
      expect(transport.writes.length, 2);
      expect(
        find.text('Verification status: Pending verification'),
        findsOneWidget,
      );
      expect(find.widgetWithText(TextFormField, 'Business name'), findsNothing);
      expect(find.widgetWithText(TextFormField, 'Store name'), findsOneWidget);
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox());
    },
  );

  testWidgets('conflicts preserve typed entry and logout destroys the form', (
    tester,
  ) async {
    final transport = setup.SetupTransport()..profile = setup.account();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    await tester.pumpWidget(SellerApp(controller: state));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Sign in with Merchora'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Account and seller setup'));
    await tester.pumpAndSettle();
    await tester.ensureVisible(find.byType(TextFormField));
    await tester.enterText(find.byType(TextFormField), 'Private draft');
    transport.writeStatus = 409;
    await tester.ensureVisible(find.text('Create seller business'));
    await tester.tap(find.text('Create seller business'));
    await tester.pumpAndSettle();
    expect(find.text('Private draft'), findsOneWidget);
    expect(
      tester
          .widget<FilledButton>(
            find.widgetWithText(FilledButton, 'Create seller business'),
          )
          .onPressed,
      isNull,
    );
    await tester.ensureVisible(find.text('Refresh setup'));
    await tester.tap(find.text('Refresh setup'));
    await tester.pumpAndSettle();
    expect(find.text('Private draft'), findsOneWidget);
    await tester.tap(find.text('Sign out'));
    await tester.pumpAndSettle();
    expect(find.text('Private draft'), findsNothing);
    await tester.tap(find.text('Sign in with Merchora'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Account and seller setup'));
    await tester.pumpAndSettle();
    expect(
      tester.widget<TextFormField>(find.byType(TextFormField)).controller!.text,
      isEmpty,
    );
    expect(tester.takeException(), isNull);
    await tester.pumpWidget(const SizedBox());
  });
}
