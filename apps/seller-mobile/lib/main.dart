import 'dart:async';

import 'package:material_ui/material_ui.dart';

import 'config.dart';
import 'session.dart';
import 'store_api.dart';
import 'seller_controller.dart';
import 'onboarding_panel.dart';
import 'store_settings_panel.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  final config = AppConfig.fromEnvironment();
  runApp(
    SellerApp(
      controller: config == null
          ? null
          : SellerController(
              config,
              NativeIdentityProvider(config),
              const PlatformSessionVault(),
              StoreApi(
                config,
                NativeJsonTransport(developmentCaPem: config.developmentCaPem),
              ),
            ),
    ),
  );
}

class SellerApp extends StatefulWidget {
  final SellerController? controller;
  const SellerApp({super.key, this.controller});
  @override
  State<SellerApp> createState() => _SellerAppState();
}

class _SellerAppState extends State<SellerApp> with WidgetsBindingObserver {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    unawaited(widget.controller?.restore());
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      unawaited(widget.controller?.checkExpiry());
    }
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    widget.controller?.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'Merchora Seller',
    debugShowCheckedModeBanner: false,
    theme: ThemeData(
      colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xff224f48)),
      scaffoldBackgroundColor: const Color(0xfff5f7f4),
      useMaterial3: true,
    ),
    home: widget.controller == null
        ? const Scaffold(
            body: SafeArea(
              child: Center(
                child: Padding(
                  padding: EdgeInsets.all(24),
                  child: Text(
                    'Merchora Seller\n\nThis app needs a valid deployment configuration. Contact your development team.',
                    textAlign: TextAlign.center,
                  ),
                ),
              ),
            ),
          )
        : ListenableBuilder(
            listenable: widget.controller!,
            builder: (context, _) => _Home(widget.controller!),
          ),
  );
}

class _Home extends StatelessWidget {
  final SellerController state;
  const _Home(this.state);
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Merchora Seller'),
      actions: [
        if (state.signedIn)
          TextButton(
            onPressed: () => state.signOut(),
            child: const Text('Sign out'),
          ),
      ],
    ),
    body: SafeArea(
      child: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 800),
          child: ListView(
            padding: const EdgeInsets.all(24),
            children: [
              if (state.busy)
                const LinearProgressIndicator(semanticsLabel: 'Loading'),
              if (state.message != null)
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: 16),
                  child: Semantics(
                    liveRegion: true,
                    child: Text(state.message!),
                  ),
                ),
              if (!state.signedIn) ...[
                const SizedBox(height: 48),
                Text(
                  'Your business, together.',
                  style: Theme.of(context).textTheme.headlineLarge,
                ),
                const SizedBox(height: 16),
                const Text(
                  'Sign in with your shared Merchora account to view your private stores.',
                ),
                const SizedBox(height: 24),
                FilledButton.icon(
                  onPressed: state.busy ? null : state.signIn,
                  icon: const Icon(Icons.login),
                  label: const Text('Sign in with Merchora'),
                ),
                const SizedBox(height: 16),
                const Text(
                  'Account, seller and private store creation are available after sign-in. Signing in does not create business records.',
                ),
              ] else if (state.settingsOpen) ...[
                StoreSettingsPanel(
                  state,
                  key: ValueKey(
                    'private-store-settings-${state.settingsStore?.tenantId}-${state.settingsStore?.id}',
                  ),
                ),
              ] else if (state.setupOpen) ...[
                OnboardingPanel(state, key: const ValueKey('seller-setup')),
              ] else if (state.selected case final store?) ...[
                Align(
                  alignment: Alignment.centerLeft,
                  child: TextButton.icon(
                    onPressed: state.closeDetail,
                    icon: const Icon(Icons.arrow_back),
                    label: const Text('All stores'),
                  ),
                ),
                Text(
                  store.name,
                  style: Theme.of(context).textTheme.headlineMedium,
                ),
                const SizedBox(height: 16),
                Text('/${store.slug}'),
                const SizedBox(height: 16),
                Text('Status: ${store.publicationStatus}'),
                const SizedBox(height: 24),
                OutlinedButton(
                  onPressed: state.busy ? null : state.openSettings,
                  child: const Text('Edit private settings'),
                ),
              ] else ...[
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        'Your stores',
                        style: Theme.of(context).textTheme.headlineMedium,
                      ),
                    ),
                    IconButton(
                      onPressed: state.busy ? null : state.refresh,
                      tooltip: 'Refresh stores',
                      icon: const Icon(Icons.refresh),
                    ),
                  ],
                ),
                const SizedBox(height: 16),
                OutlinedButton(
                  onPressed: state.busy ? null : state.openSetup,
                  child: const Text('Account and seller setup'),
                ),
                const SizedBox(height: 16),
                if (state.summary case final summary?)
                  Wrap(
                    spacing: 12,
                    runSpacing: 12,
                    children: [
                      _count('Total', summary.total),
                      _count('Configured', summary.configured),
                      _count('Needs setup', summary.unconfigured),
                    ],
                  ),
                const SizedBox(height: 24),
                if (!state.busy &&
                    state.stores.isEmpty &&
                    state.message == null)
                  const Text(
                    'No stores yet. Open account and seller setup to create your business and a private store.',
                  ),
                for (final store in state.stores)
                  Card(
                    child: ListTile(
                      title: Text(store.name),
                      isThreeLine: true,
                      subtitle: Text(
                        '/${store.slug}\n${store.publicationStatus} · ${store.configured == true ? "Configured" : "Needs setup"}',
                      ),
                      trailing: const Icon(Icons.chevron_right),
                      enabled: !state.busy,
                      onTap: () => state.open(store),
                    ),
                  ),
                if (state.next != null)
                  OutlinedButton(
                    onPressed: state.busy ? null : state.loadMore,
                    child: const Text('Load more stores'),
                  ),
              ],
            ],
          ),
        ),
      ),
    ),
  );

  Widget _count(String label, int value) => Card(
    child: Padding(
      padding: const EdgeInsets.all(18),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            '$value',
            style: const TextStyle(fontSize: 28, fontWeight: FontWeight.w600),
          ),
          Text(label),
        ],
      ),
    ),
  );
}
