import 'package:material_ui/material_ui.dart';

import 'customer.dart';

class Profile extends StatefulWidget {
  final Customer user;
  const Profile(this.user, {super.key});
  @override
  State<Profile> createState() => _Profile();
}

class _Profile extends State<Profile> {
  late final initial = widget.user.profile!;
  late String alias = initial['alias'], address = initial['address'];
  @override
  Widget build(BuildContext context) {
    final user = widget.user;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const Text('Test profile · sample details only'),
        DropdownButtonFormField<String>(
          decoration: const InputDecoration(labelText: 'Display name'),
          initialValue: alias,
          items: [
            for (final a in ['Explorer', 'Collector', 'Traveler'])
              DropdownMenuItem(value: a, child: Text(a)),
          ],
          onChanged: user.busy ? null : (v) => setState(() => alias = v!),
        ),
        DropdownButtonFormField<String>(
          decoration: const InputDecoration(labelText: 'Default demo address'),
          initialValue: address,
          items: [
            for (final a in ['Demo home', 'Demo office'])
              DropdownMenuItem(value: a, child: Text(a)),
          ],
          onChanged: user.busy ? null : (v) => setState(() => address = v!),
        ),
        FilledButton(
          onPressed: user.busy
              ? null
              : () => user.preferences({
                  'revision': initial['revision'],
                  'alias': alias,
                  'address': address,
                }),
          child: const Text('Save preferences'),
        ),
        TextButton(
          onPressed: user.busy ? null : () => user.preferences(),
          child: const Text('Refresh profile'),
        ),
      ],
    );
  }
}
