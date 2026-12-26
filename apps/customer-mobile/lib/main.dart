import 'package:material_ui/material_ui.dart';

void main() => runApp(const CustomerApp());

class CustomerApp extends StatelessWidget {
  const CustomerApp({super.key});
  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'Merchora Customer',
    debugShowCheckedModeBanner: false,
    theme: ThemeData(
      colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xff006858)),
      scaffoldBackgroundColor: const Color(0xfff7f8f5),
    ),
    home: const CustomerHome(),
  );
}

class CustomerHome extends StatefulWidget {
  const CustomerHome({super.key});
  @override
  State<CustomerHome> createState() => _Home();
}

class _Home extends State<CustomerHome> {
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
  Widget build(BuildContext context) => Scaffold(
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
          Text(
            [
              'No stores available.',
              'Your cart is empty.',
              'No test orders yet.',
              'No updates yet.',
              'Signed out',
            ][tab],
          ),
        ],
      ),
    ),
    bottomNavigationBar: NavigationBar(
      selectedIndex: tab,
      onDestinationSelected: (v) => setState(() => tab = v),
      destinations: [
        for (int i = 0; i < labels.length; i++)
          NavigationDestination(icon: Icon(icons[i]), label: labels[i]),
      ],
    ),
  );
}
