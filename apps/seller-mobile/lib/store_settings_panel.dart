import 'package:material_ui/material_ui.dart';

import 'seller_controller.dart';
import 'store_settings_api.dart';

class StoreSettingsPanel extends StatefulWidget {
  final SellerController state;
  const StoreSettingsPanel(this.state, {super.key});
  @override
  State<StoreSettingsPanel> createState() => _StoreSettingsPanelState();
}

class _StoreSettingsPanelState extends State<StoreSettingsPanel> {
  final _form = GlobalKey<FormState>();
  final _fields = {
    for (final field in settingsFields) field: TextEditingController(),
  };
  bool _initialized = false;
  int _version = 0;
  void _fill(StoreSettings settings) {
    for (final field in settingsFields) {
      _fields[field]!.text = settings.values.fields[field]!;
    }
    _version++;
  }

  @override
  void dispose() {
    for (final controller in _fields.values) {
      controller.clear();
      controller.dispose();
    }
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final state = widget.state;
    final snapshot = state.settingsSnapshot;
    if (!_initialized && snapshot != null) {
      _fill(snapshot);
      _initialized = true;
    }
    final editable = !state.busy && snapshot != null;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextButton.icon(
          onPressed: state.busy ? null : state.closeSettings,
          icon: const Icon(Icons.arrow_back),
          label: const Text('Back to store — discard unsaved edits'),
        ),
        Text(
          'Private store settings',
          style: Theme.of(context).textTheme.headlineMedium,
        ),
        if (state.settingsStore case final store?)
          Text('${store.name} · /${store.slug}'),
        const SizedBox(height: 12),
        const Text(
          'Saving replaces all settings. Blank optional text clears it. Policies are private seller-authored text; saving does not approve them or publish your store.',
        ),
        const SizedBox(height: 12),
        OutlinedButton(
          onPressed: state.busy ? null : state.loadCurrentSettings,
          child: const Text('Load current settings'),
        ),
        if (snapshot != null) ...[
          Text('Editing revision ${snapshot.revision}'),
          const SizedBox(height: 16),
          Form(
            key: _form,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                for (var index = 0; index < settingsFields.length; index++) ...[
                  if (index >= 1 && index <= 3)
                    DropdownButtonFormField<String>(
                      key: ValueKey('${settingsFields[index]}-$_version'),
                      initialValue: _fields[settingsFields[index]]!.text.isEmpty
                          ? null
                          : _fields[settingsFields[index]]!.text,
                      isExpanded: true,
                      decoration: InputDecoration(
                        labelText: settingsLabels[index],
                        border: const OutlineInputBorder(),
                      ),
                      items:
                          (index == 1
                                  ? settingsCountries
                                  : index == 2
                                  ? settingsCurrencies
                                  : settingsLanguages)
                              .map(
                                (code) => DropdownMenuItem(
                                  value: code,
                                  child: Text(code),
                                ),
                              )
                              .toList(),
                      onChanged: editable
                          ? (value) {
                              if (mounted && state.settingsOpen) {
                                _fields[settingsFields[index]]!.text =
                                    value ?? '';
                              }
                            }
                          : null,
                      validator: (value) =>
                          value == null ? 'Select a supported value.' : null,
                    )
                  else
                    TextFormField(
                      controller: _fields[settingsFields[index]],
                      enabled: editable,
                      maxLength: index == 0 ? 2000 : 4000,
                      minLines: 2,
                      maxLines: 4,
                      autocorrect: false,
                      enableSuggestions: false,
                      decoration: InputDecoration(
                        labelText: settingsLabels[index],
                        border: const OutlineInputBorder(),
                      ),
                      validator: (value) {
                        if ((value ?? '').length > (index == 0 ? 2000 : 4000) ||
                            RegExp(r'[\x00-\x08\x0b\x0c\x0e-\x1f\x7f-\x9f]')
                                .hasMatch(value ?? '')) {
                          return 'Check the length and remove unsupported control characters.';
                        }
                        return null;
                      },
                    ),
                  const SizedBox(height: 16),
                ],
                FilledButton(
                  onPressed: !editable || state.settingsNeedsReview
                      ? null
                      : () async {
                          if (!_form.currentState!.validate()) return;
                          await state.saveSettings(
                            SettingsValues({
                              for (final field in settingsFields)
                                field: _fields[field]!.text,
                            }),
                          );
                          if (mounted &&
                              state.settingsSaved &&
                              state.settingsSnapshot != null) {
                            setState(() => _fill(state.settingsSnapshot!));
                          }
                        },
                  child: const Text('Save private settings'),
                ),
              ],
            ),
          ),
          if (state.settingsNeedsReview)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 16),
              child: Text(
                'Your edits are retained. Load current settings, compare, then choose whether to keep or discard them. No automatic retry is made.',
              ),
            ),
          if (state.latestSettings case final latest?) ...[
            const SizedBox(height: 24),
            Text(
              'Current server revision ${latest.revision}',
              style: Theme.of(context).textTheme.titleLarge,
            ),
            for (var index = 0; index < settingsFields.length; index++)
              Padding(
                padding: const EdgeInsets.symmetric(vertical: 8),
                child: Text(
                  '${settingsLabels[index]} (current)\n${latest.values.fields[settingsFields[index]]!.isEmpty ? "Not set" : latest.values.fields[settingsFields[index]]}',
                ),
              ),
            OutlinedButton(
              onPressed: state.busy ? null : state.useCurrentSettingsRevision,
              child: const Text('Keep my edits using current revision'),
            ),
            OutlinedButton(
              onPressed: state.busy
                  ? null
                  : () {
                      state.useCurrentSettingsRevision();
                      setState(() => _fill(latest));
                    },
              child: const Text('Discard edits and load current settings'),
            ),
            const Text(
              'Keeping edits selects the current revision only. Press Save separately to replace the current settings.',
            ),
          ],
        ],
        const SizedBox(height: 16),
        const Text(
          'Edits stay only on this screen and clear on exit, sign-out or session expiry. Return to your stores and refresh to update the configuration counts.',
        ),
      ],
    );
  }
}
