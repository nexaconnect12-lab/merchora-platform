import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:seller/main.dart';

import 'security_test.dart' as fixture;

void main() {
  testWidgets('unconfigured app makes no login available', (tester) async {
    await tester.pumpWidget(const SellerApp());
    expect(
      find.textContaining('valid deployment configuration'),
      findsOneWidget,
    );
    expect(find.text('Sign in with Merchora'), findsNothing);
  });

  testWidgets('sign-in, private store navigation and logout at narrow width', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(360, 800);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    final vault = fixture.MemoryVault();
    final state = fixture.controller(
      vault,
      fixture.FakeIdentity(),
      fixture.FakeTransport(),
    );
    await tester.pumpWidget(SellerApp(controller: state));
    await tester.pumpAndSettle();
    expect(find.text('Sign in with Merchora'), findsOneWidget);
    await tester.tap(find.text('Sign in with Merchora'));
    await tester.pumpAndSettle();
    expect(find.text('Fixture store'), findsOneWidget);
    expect(find.text('Load more stores'), findsOneWidget);
    await tester.tap(find.text('Fixture store'));
    await tester.pumpAndSettle();
    expect(find.text('Status: Unpublished'), findsOneWidget);
    await tester.tap(find.text('All stores'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Sign out'));
    await tester.pumpAndSettle();
    expect(find.text('Fixture store'), findsNothing);
    expect(find.text('Sign in with Merchora'), findsOneWidget);
    expect(vault.value, isNull);
    expect(tester.takeException(), isNull);
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets('empty state and generic API failure are readable', (
    tester,
  ) async {
    final transport = fixture.FakeTransport()
      ..page = {'items': [], 'nextAfterSlug': null};
    final state = fixture.controller(
      fixture.MemoryVault(),
      fixture.FakeIdentity(),
      transport,
    );
    await tester.pumpWidget(SellerApp(controller: state));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Sign in with Merchora'));
    await tester.pumpAndSettle();
    expect(find.textContaining('No stores yet'), findsOneWidget);
    transport.status = 503;
    await tester.tap(find.byTooltip('Refresh stores'));
    await tester.pumpAndSettle();
    expect(find.textContaining('information is unavailable'), findsOneWidget);
    expect(find.textContaining('fixture-only-token'), findsNothing);
    await tester.pumpWidget(const SizedBox());
  });
}
