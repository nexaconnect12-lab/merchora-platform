import 'package:material_ui/material_ui.dart';

import 'onboarding_api.dart';
import 'seller_controller.dart';
import 'store_creation_panel.dart';

class OnboardingPanel extends StatefulWidget {
  final SellerController state;
  const OnboardingPanel(this.state, {super.key});
  @override
  State<OnboardingPanel> createState() => _OnboardingPanelState();
}

class _OnboardingPanelState extends State<OnboardingPanel> {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController();
  @override
  void dispose() {
    _name.clear();
    _name.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final state = widget.state;
    final seller = state.sellerProfile;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Align(
          alignment: Alignment.centerLeft,
          child: TextButton.icon(
            onPressed: state.busy ? null : state.closeSetup,
            icon: const Icon(Icons.arrow_back),
            label: const Text('Back to stores'),
          ),
        ),
        Text(
          'Account and seller setup',
          style: Theme.of(context).textTheme.headlineMedium,
        ),
        const SizedBox(height: 16),
        const Text(
          'Signing in does not create an account profile or seller business. Complete each step only when you choose to proceed.',
        ),
        const SizedBox(height: 16),
        OutlinedButton(
          onPressed: state.busy ? null : state.refreshSetup,
          child: const Text('Refresh setup'),
        ),
        const SizedBox(height: 24),
        if (state.setupReady && state.accountProfile == null) ...[
          const Text(
            'Create your shared Merchora account profile. This does not create a business or grant store access.',
          ),
          const SizedBox(height: 12),
          FilledButton(
            onPressed: state.busy ? null : state.createAccount,
            child: const Text('Create account profile'),
          ),
        ],
        if (state.accountProfile != null) ...[
          const Text('Account profile ready.'),
          const SizedBox(height: 24),
          if (seller != null) ...[
            Text(
              seller.businessName,
              style: Theme.of(context).textTheme.titleLarge,
            ),
            const SizedBox(height: 12),
            Text(
              'Verification status: ${switch (seller.verificationStatus) {
                'PendingVerification' => 'Pending verification',
                'Verified' => 'Verified',
                'Suspended' => 'Suspended',
                _ => 'Rejected',
              }}',
            ),
            const SizedBox(height: 12),
            const Text(
              'This is your existing business. Setup cannot rename it or restore revoked permissions.',
            ),
          ] else
            Form(
              key: _form,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Text(
                    'Create your seller business and its initial owner membership. New businesses are pending verification; this does not approve verification, create a store or publish anything.',
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _name,
                    enabled: !state.busy && state.setupReady,
                    maxLength: 160,
                    autocorrect: false,
                    enableSuggestions: false,
                    decoration: const InputDecoration(
                      labelText: 'Business name',
                      border: OutlineInputBorder(),
                    ),
                    validator: (value) {
                      try {
                        normalizeBusinessName(value ?? '');
                        return null;
                      } on FormatException {
                        return 'Use 1–160 characters without control characters.';
                      }
                    },
                  ),
                  const SizedBox(height: 16),
                  FilledButton(
                    onPressed: state.busy || !state.setupReady
                        ? null
                        : () {
                            if (_form.currentState!.validate()) {
                              state.createSeller(_name.text);
                            }
                          },
                    child: const Text('Create seller business'),
                  ),
                  const SizedBox(height: 12),
                  const Text(
                    'Unsaved business names stay only on this screen. Leaving setup or signing out discards them. After a connection error, refresh setup before retrying.',
                  ),
                ],
              ),
            ),
        ],
        StoreCreationPanel(state, key: const ValueKey('store-creation')),
      ],
    );
  }
}
