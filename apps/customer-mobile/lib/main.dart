import 'split_screen.dart';
import 'profile.dart';
import 'orders.dart';
import 'cart.dart';
import 'discover.dart';

import 'package:material_ui/material_ui.dart';

import 'config.dart';
import 'session.dart';
import 'customer.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  final config = AppConfig.configured();
  final customer = config == null
      ? null
      : Customer(
          config,
          NativeIdentityProvider(config),
          const PlatformSessionVault(),
        );
  runApp(CustomerApp(customer: customer));
  customer?.login(restore: true);
}

class CustomerApp extends StatelessWidget {
  final Customer? customer;
  const CustomerApp({super.key, this.customer});
  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'Merchora Customer',
    debugShowCheckedModeBanner: false,
    theme: ThemeData(
      colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xff006858)),
      scaffoldBackgroundColor: const Color(0xfff7f8f5),
    ),
    home:
        customer != null &&
            !customer!.config.localHttp &&
            !customer!.config.shopping
        ? AccountOnly(customer!)
        : CustomerHome(customer: customer),
  );
}

class CustomerHome extends StatefulWidget {
  final Customer? customer;
  const CustomerHome({super.key, this.customer});
  @override
  State<CustomerHome> createState() => _Home();
}

class _Home extends State<CustomerHome> with WidgetsBindingObserver {
  final cart = Cart();
  int generation = 0;
  int? revision;
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    widget.customer?.addListener(sessionChanged);
    sessionChanged();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    final user = widget.customer;
    if (state == AppLifecycleState.resumed &&
        user?.signedIn == true &&
        user!.config.shopping) {
      user.inbox();
    }
  }

  void sessionChanged() {
    final user = widget.customer;
    if (user == null) {
      return;
    }
    if (generation != user.generation) {
      generation = user.generation;
      cart.clear();
      cart.address = 'Demo home';
      revision = null;
    }
    final prefs = user.profile;
    if (prefs != null && revision != prefs['revision']) {
      revision = prefs['revision'];
      cart.address = prefs['address'];
      cart.pending = null;
    }
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    widget.customer?.removeListener(sessionChanged);
    cart.dispose();
    super.dispose();
  }

  int tab = 0;
  static const labels = ['Discover', 'Cart', 'Orders', 'Inbox', 'Account'];
  static const icons = [
    Icons.storefront_outlined,
    Icons.shopping_bag_outlined,
    Icons.receipt_long_outlined,
    Icons.notifications_outlined,
    Icons.person_outline,
  ];
  @override
  Widget build(BuildContext context) => ListenableBuilder(
    listenable: Listenable.merge([widget.customer]),
    builder: (_, _) => Basket(cart: cart, child: shell(widget.customer)),
  );
  Widget shell(Customer? user) => Scaffold(
    appBar: AppBar(
      title: const Text('Merchora'),
      actions: const [
        Padding(
          padding: EdgeInsets.only(right: 16),
          child: Text('Private preview'),
        ),
      ],
    ),
    body: SafeArea(
      child: ListView(
        padding: const EdgeInsets.all(18),
        children: [
          Text(labels[tab], style: Theme.of(context).textTheme.headlineMedium),
          const SizedBox(height: 16),
          if (tab == 0 && user?.signedIn == true && user!.config.shopping)
            FilledButton.icon(
              icon: const Icon(Icons.storefront),
              label: const Text('Shop multiple stores'),
              onPressed: () async {
                await Navigator.push(
                  context,
                  MaterialPageRoute(builder: (_) => SplitScreen(user)),
                );
                if (mounted && user.signedIn) {
                  await user.inbox();
                }
              },
            ),
          Visibility(
            visible: tab == 0,
            maintainState: true,
            child: user?.sellerCatalog == true
                ? LinkedShop(user, key: ValueKey(generation))
                : Discovery(key: ValueKey(generation)),
          ),
          if (tab == 0)
            const SizedBox.shrink()
          else if (tab == 1)
            CartView(user)
          else if (tab == 2 && user?.signedIn == true)
            Orders(user!)
          else if (tab == 3 && user?.signedIn == true)
            Inbox(user!)
          else if (tab == 4 && user != null) ...[
            Text(user.signedIn ? 'Signed in' : 'Signed out'),
            if (user.signedIn && user.profile != null)
              Profile(user, key: ValueKey(user.profile!['revision'])),
            FilledButton(
              onPressed: user.busy
                  ? null
                  : () => user.signedIn ? user.logout() : user.login(),
              child: Text(user.signedIn ? 'Sign out' : 'Sign in with Merchora'),
            ),
          ] else
            Text(
              [
                'No stores available.',
                'Your cart is empty.',
                'No test orders yet.',
                'No updates yet.',
                'Signed out',
              ][tab],
            ),
          if (tab == 4 && user == null)
            const Text('Private sign-in requires a configured test service.'),
          if (user != null && user.message.isNotEmpty) Text(user.message),
          if (user?.busy == true) const LinearProgressIndicator(),
        ],
      ),
    ),
    bottomNavigationBar: NavigationBar(
      selectedIndex: tab,
      onDestinationSelected: (v) {
        setState(() => tab = v);
        if (v == 3 && user?.signedIn == true && user!.config.shopping) {
          user.inbox();
        }
      },
      destinations: [
        for (int i = 0; i < labels.length; i++)
          NavigationDestination(
            icon: i == 3 && (user?.unread ?? 0) > 0
                ? Badge.count(count: user!.unread, child: Icon(icons[i]))
                : Icon(icons[i]),
            label: labels[i],
          ),
      ],
    ),
  );
}

class AccountOnly extends StatelessWidget {
  const AccountOnly(this.user, {super.key});
  final Customer user;

  @override
  Widget build(BuildContext context) => ListenableBuilder(
    listenable: user,
    builder: (context, _) => Scaffold(
      appBar: AppBar(title: const Text('Merchora Customer')),
      body: SafeArea(
        child: ListView(
          padding: const EdgeInsets.all(24),
          children: [
            Text(
              user.signedIn ? 'Signed in' : 'Your account',
              style: Theme.of(context).textTheme.headlineSmall,
            ),
            const SizedBox(height: 12),
            const Text('Shopping is currently unavailable.'),
            const SizedBox(height: 24),
            FilledButton(
              onPressed: user.busy
                  ? null
                  : () => user.signedIn ? user.logout() : user.login(),
              child: Text(user.signedIn ? 'Sign out' : 'Sign in with Merchora'),
            ),
            if (user.busy) const LinearProgressIndicator(),
            if (user.message.isNotEmpty) Text(user.message),
          ],
        ),
      ),
    ),
  );
}
