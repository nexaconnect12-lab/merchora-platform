import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:seller/main.dart';

import 'security_test.dart' as fixture;
import 'store_creation_test.dart' as creation;
import 'onboarding_test.dart' as setup;

Future<void> reveal(WidgetTester tester, Finder target) async {
  FocusManager.instance.primaryFocus?.unfocus();
  await tester.pumpAndSettle();
  for (
    var attempt = 0;
    attempt < 20 && target.hitTestable().evaluate().isEmpty;
    attempt++
  ) {
    final below =
        tester.getCenter(target).dy >
        tester.view.physicalSize.height / tester.view.devicePixelRatio / 2;
    await tester.drag(find.byType(ListView), Offset(0, below ? -250 : 250));
    await tester.pumpAndSettle();
  }
  expect(target.hitTestable(), findsOneWidget);
}

Future<void> tapLabel(WidgetTester tester, String label) async {
  final target = find.text(label);
  await reveal(tester, target);
  await tester.tap(target.hitTestable());
  await tester.pumpAndSettle();
}

void main() {
  testWidgets(
    'store drafts survive an actual loading frame while ownership is rechecked',
    (tester) async {
      final transport = creation.CreationTransport();
      final state = fixture.controller(
        fixture.MemoryVault(),
        fixture.FakeIdentity(),
        transport,
      );
      await tester.pumpWidget(SellerApp(controller: state));
      await tester.pumpAndSettle();
      await tapLabel(tester, 'Sign in with Merchora');
      await tapLabel(tester, 'Account and seller setup');
      final name = find.widgetWithText(TextFormField, 'Store name');
      await reveal(tester, name);
      await tester.enterText(name, 'Preserved store');
      await reveal(tester, find.text('Review stores and ownership'));
      transport.reading = Completer<Object?>();
      await tester.tap(find.text('Review stores and ownership').hitTestable());
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 50));
      expect(state.busy, isTrue);
      expect(
        tester.widget<TextFormField>(name).controller!.text,
        'Preserved store',
      );
      transport.reading!.complete(setup.account());
      await tester.pumpAndSettle();
      expect(
        tester.widget<TextFormField>(name).controller!.text,
        'Preserved store',
      );
      await tester.pumpWidget(const SizedBox());
    },
  );
  testWidgets(
    'narrow store form validates, keeps conflict drafts and refreshes successful unpublished creation',
    (tester) async {
      tester.view.physicalSize = const Size(360, 800);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);
      final transport = creation.CreationTransport();
      final state = fixture.controller(
        fixture.MemoryVault(),
        fixture.FakeIdentity(),
        transport,
      );
      await tester.pumpWidget(SellerApp(controller: state));
      await tester.pumpAndSettle();
      await tapLabel(tester, 'Sign in with Merchora');
      await tester.pumpAndSettle();
      await tapLabel(tester, 'Account and seller setup');
      await tester.pumpAndSettle();
      expect(transport.writes, isEmpty);
      final name = find.widgetWithText(TextFormField, 'Store name');
      final slug = find.widgetWithText(TextFormField, 'Store slug');
      await tapLabel(tester, 'Create private store');
      await tester.pumpAndSettle();
      expect(transport.writes, isEmpty);
      await reveal(tester, name);
      await tester.enterText(name, 'Private store');
      await reveal(tester, slug);
      await tester.enterText(slug, 'private-store');
      transport.writeStatus = 409;
      await tapLabel(tester, 'Create private store');
      await tester.pumpAndSettle();
      expect(
        tester.widget<TextFormField>(name).controller!.text,
        'Private store',
      );
      expect(
        tester.widget<TextFormField>(slug).controller!.text,
        'private-store',
      );
      expect(
        tester
            .widget<FilledButton>(
              find.widgetWithText(FilledButton, 'Create private store'),
            )
            .onPressed,
        isNull,
      );
      // Ordinary setup refresh also preserves the mounted store draft, but does not bypass conflict review.
      await tapLabel(tester, 'Refresh setup');
      await tester.pumpAndSettle();
      expect(
        tester.widget<TextFormField>(name).controller!.text,
        'Private store',
      );
      expect(state.storeCreationNeedsReview, isTrue);
      transport.writeStatus = null;
      await tapLabel(tester, 'Review stores and ownership');
      await tester.pumpAndSettle();
      expect(
        tester.widget<TextFormField>(slug).controller!.text,
        'private-store',
      );
      await tapLabel(tester, 'Create private store');
      await tester.pumpAndSettle();
      expect(
        find.textContaining('Store created: Private store'),
        findsOneWidget,
      );
      expect(transport.writes.length, 2);
      await tapLabel(tester, 'Back to stores');
      await tester.pumpAndSettle();
      expect(find.text('Private store'), findsOneWidget);
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox());
    },
  );

  testWidgets('leaving setup and signing out discard private store drafts', (
    tester,
  ) async {
    final transport = creation.CreationTransport();
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    await tester.pumpWidget(SellerApp(controller: state));
    await tester.pumpAndSettle();
    await tapLabel(tester, 'Sign in with Merchora');
    await tester.pumpAndSettle();
    final name = find.widgetWithText(TextFormField, 'Store name');
    for (final exit in ['Back to stores', 'Sign out']) {
      await tapLabel(tester, 'Account and seller setup');
      await tester.pumpAndSettle();
      await reveal(tester, name);
      await tester.enterText(name, 'Unsaved private name');
      await tapLabel(tester, exit);
      await tester.pumpAndSettle();
      expect(find.text('Unsaved private name'), findsNothing);
      if (exit == 'Sign out') {
        await tapLabel(tester, 'Sign in with Merchora');
        await tester.pumpAndSettle();
      }
    }
    await tapLabel(tester, 'Account and seller setup');
    await tester.pumpAndSettle();
    expect(tester.widget<TextFormField>(name).controller!.text, isEmpty);
    expect(transport.writes, isEmpty);
    expect(tester.takeException(), isNull);
    await tester.pumpWidget(const SizedBox());
  });
}
