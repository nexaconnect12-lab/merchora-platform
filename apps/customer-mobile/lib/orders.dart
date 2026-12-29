import 'package:material_ui/material_ui.dart';

import 'customer.dart';
import 'catalog.dart';

class Orders extends StatelessWidget {
  final Customer user;
  const Orders(this.user, {super.key});
  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      OutlinedButton(
        onPressed: user.busy ? null : () => user.sync(),
        child: const Text('Refresh orders'),
      ),
      if (user.orders.isEmpty) const Text('No test orders yet.'),
      for (final order in user.orders) entry(context, order),
    ],
  );
  Widget entry(BuildContext context, Data r) {
    final actions = <String, String>{
      if (!user.sellerCatalog && r['status'] == 'Requested')
        'simulate-quote': 'Simulate seller quote',
      if (r['status'] == 'Quoted') 'accept': 'Accept final price',
      if (!user.sellerCatalog && r['status'] == 'Reserved')
        'simulate-ship': 'Simulate shipment',
      if (!user.sellerCatalog && r['status'] == 'Shipped')
        'simulate-delivery': 'Simulate delivery',
      if (['Requested', 'Reserved', 'Accepted', 'Quoted'].contains(r['status']))
        'cancel': 'Cancel order',
    };
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              '${r['status']} · ${r['id'].substring(0, 8)}',
              style: Theme.of(context).textTheme.titleMedium,
            ),
            Text('${r['store']} · ${r['address']}'),
            for (final item in r['items'])
              Text("${item['title']} · ${item['label']} × ${item['quantity']}"),
            Text(money(r['total'], r['currency'] ?? 'USD')),
            if ((r['tracking'] ?? '') != '')
              Text("Tracking · ${r['tracking']}"),
            if (r['holdUntil'] is String)
              Text(
                "Stock held until ${DateTime.parse(r['holdUntil']).toLocal()} · refresh for current status",
              ),
            Text(r['updated']),
            for (final action in actions.entries)
              TextButton(
                onPressed: user.busy
                    ? null
                    : () async {
                        final ok = await showDialog<bool>(
                          context: context,
                          builder: (ctx) => AlertDialog(
                            title: Text(action.value),
                            content: Text(
                              "Test order · ${money(r['total'], r['currency'] ?? 'USD')}",
                            ),
                            actions: [
                              TextButton(
                                onPressed: () => Navigator.pop(ctx, false),
                                child: const Text('Go back'),
                              ),
                              FilledButton(
                                onPressed: () => Navigator.pop(ctx, true),
                                child: const Text('Confirm'),
                              ),
                            ],
                          ),
                        );
                        if (ok == true && user.signedIn) {
                          await user.sync(
                            change: {
                              'id': r['id'],
                              'revision': r['revision'],
                              'action': action.key,
                              if (user.config.shopping) 'confirmed': true,
                            },
                          );
                        }
                      },
                child: Text(action.value),
              ),
          ],
        ),
      ),
    );
  }
}

class Inbox extends StatelessWidget {
  final Customer user;
  const Inbox(this.user, {super.key});
  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      Text(
        user.config.shopping
            ? '${user.unread} unread · all private stores'
            : '${user.unread} unread · private order updates',
      ),
      OutlinedButton(
        onPressed: user.busy
            ? null
            : () => user.config.shopping ? user.inbox() : user.sync(),
        child: const Text('Refresh inbox'),
      ),
      if (user.notices.isEmpty) const Text('No updates yet.'),
      for (final n in user.notices)
        if (user.config.shopping)
          Card(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                ListTile(
                  leading: Icon(
                    n['seen']
                        ? Icons.drafts_outlined
                        : Icons.mark_email_unread_outlined,
                  ),
                  title: Text("${n['status']} · ${n['unread']} unread"),
                  subtitle: Text(
                    "Store ${n['storeNumber']} · ${n['orderId'].substring(0, 8)}\n${DateTime.parse(n['updated']).toLocal()}",
                  ),
                  onTap: user.busy ? null : () => user.inspectNotice(n),
                ),
                if (user.timeline?['key'] == n['key']) ...[
                  if ((user.timeline!['tracking'] ?? '') != '')
                    ListTile(
                      title: Text("Tracking · ${user.timeline!['tracking']}"),
                    ),
                  for (final event in user.timeline!['events'])
                    ListTile(
                      title: Text(event['status']),
                      subtitle: Text(
                        DateTime.parse(event['at']).toLocal().toString(),
                      ),
                    ),
                  if (!user.timeline!['seen'])
                    TextButton(
                      onPressed: user.busy
                          ? null
                          : () => user.inbox(read: user.timeline!),
                      child: const Text('Mark displayed updates read'),
                    ),
                ] else
                  TextButton(
                    onPressed: user.busy ? null : () => user.inspectNotice(n),
                    child: const Text('View updates'),
                  ),
              ],
            ),
          )
        else
          Card(
            child: ListTile(
              leading: Icon(
                n['seen']
                    ? Icons.drafts_outlined
                    : Icons.mark_email_unread_outlined,
              ),
              title: Text("${n['status']} · ${n['orderId'].substring(0, 8)}"),
              subtitle: Text(n['updated']),
              trailing: n['seen']
                  ? null
                  : IconButton(
                      tooltip: 'Mark order read',
                      icon: const Icon(Icons.done_all),
                      onPressed: user.busy
                          ? null
                          : () => user.markRead(n['orderId']),
                    ),
            ),
          ),
    ],
  );
}
