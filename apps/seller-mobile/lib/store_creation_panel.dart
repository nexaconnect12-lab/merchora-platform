import 'package:material_ui/material_ui.dart';

import 'seller_controller.dart';
import 'store_api.dart';

class StoreCreationPanel extends StatefulWidget {
  final SellerController state;
  const StoreCreationPanel(this.state, {super.key});
  @override
  State<StoreCreationPanel> createState() => _StoreCreationPanelState();
}

class _StoreCreationPanelState extends State<StoreCreationPanel> {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _slug = TextEditingController();
  bool _seenSeller = false;
  @override
  void dispose() {
    _name.clear();
    _slug.clear();
    _name.dispose();
    _slug.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final state = widget.state;
    if (state.sellerProfile != null) _seenSeller = true;
    if (!_seenSeller) return const SizedBox.shrink();
    final enabled =
        !state.busy &&
        state.setupReady &&
        state.sellerProfile != null &&
        !state.storeCreationNeedsReview;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SizedBox(height: 24),
        Text(
          'Create a private store',
          style: Theme.of(context).textTheme.titleLarge,
        ),
        const SizedBox(height: 12),
        const Text(
          'New stores remain unpublished. Creating a store does not approve seller verification or make anything public. Open the store overview to edit private settings.',
        ),
        const SizedBox(height: 12),
        OutlinedButton(
          onPressed: state.busy ? null : state.reviewStoreCreation,
          child: const Text('Review stores and ownership'),
        ),
        if (state.sellerProfile == null)
          const Text(
            'Current business ownership is unavailable. Refresh and complete seller setup before creating a store.',
          ),
        const SizedBox(height: 16),
        if (state.createdStore case final store?) ...[
          Semantics(
            liveRegion: true,
            child: Text(
              'Store created: ${store.name}\n/${store.slug}\nStatus: Unpublished',
            ),
          ),
          const SizedBox(height: 12),
          OutlinedButton(
            onPressed: enabled
                ? () {
                    _name.clear();
                    _slug.clear();
                    state.createAnotherStore();
                  }
                : null,
            child: const Text('Create another store'),
          ),
        ] else
          Form(
            key: _form,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                TextFormField(
                  controller: _name,
                  enabled: enabled,
                  maxLength: 160,
                  autocorrect: false,
                  enableSuggestions: false,
                  decoration: const InputDecoration(
                    labelText: 'Store name',
                    border: OutlineInputBorder(),
                  ),
                  validator: (value) {
                    try {
                      normalizeStoreName(value ?? '');
                      return null;
                    } on FormatException {
                      return 'Use 1–160 characters without control characters.';
                    }
                  },
                ),
                const SizedBox(height: 12),
                TextFormField(
                  controller: _slug,
                  enabled: enabled,
                  maxLength: 63,
                  autocorrect: false,
                  enableSuggestions: false,
                  decoration: const InputDecoration(
                    labelText: 'Store slug',
                    helperText: '3–63 letters/digits with single hyphens.',
                    border: OutlineInputBorder(),
                  ),
                  validator: (value) {
                    try {
                      normalizeStoreSlug(value ?? '');
                      return null;
                    } on FormatException {
                      return 'Use 3–63 letters/digits and single hyphens, with no leading or trailing hyphen.';
                    }
                  },
                ),
                const SizedBox(height: 16),
                FilledButton(
                  onPressed: enabled
                      ? () async {
                          if (!_form.currentState!.validate()) return;
                          await state.createStore(_name.text, _slug.text);
                          if (mounted && state.createdStore != null) {
                            _name.clear();
                            _slug.clear();
                          }
                        }
                      : null,
                  child: const Text('Create private store'),
                ),
                const SizedBox(height: 12),
                const Text(
                  'Unsaved entries stay on this screen only. After a conflict or connection failure, review stores and ownership before retrying. An identical saved request returns the same store; changing a saved name is not supported here.',
                ),
              ],
            ),
          ),
      ],
    );
  }
}
