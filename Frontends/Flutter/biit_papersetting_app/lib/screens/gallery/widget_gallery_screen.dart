import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/headers.dart';
import 'auth_data_cell_gallery.dart';
import 'hod_director_gallery.dart';
import 'shared_gallery.dart';
import 'teacher_gallery.dart';

// Temporary screen for the visual review of all widgets (Step 4).
// It is one long scrolling page with made-up data. The chips at the top jump
// to a part. Login replaces it as the first screen in Step 5.
class WidgetGalleryScreen extends StatefulWidget {
  const WidgetGalleryScreen({super.key});

  @override
  State<WidgetGalleryScreen> createState() {
    return _WidgetGalleryScreenState();
  }
}

class _WidgetGalleryScreenState extends State<WidgetGalleryScreen> {
  static const List<FilterOption> _parts = [
    FilterOption('Shared'),
    FilterOption('Login'),
    FilterOption('Data Cell'),
    FilterOption('HOD'),
    FilterOption('Teacher'),
    FilterOption('Director'),
  ];

  // One key for each part, used to scroll to it.
  final List<GlobalKey> _keys = [
    GlobalKey(),
    GlobalKey(),
    GlobalKey(),
    GlobalKey(),
    GlobalKey(),
    GlobalKey(),
  ];

  int _selected = 0;

  void _jumpTo(int index) {
    setState(() {
      _selected = index;
    });
    final BuildContext? target = _keys[index].currentContext;
    if (target != null) {
      Scrollable.ensureVisible(
        target,
        duration: const Duration(milliseconds: 300),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            const ScreenHeader(
              title: 'Widget Gallery',
              subtitle: 'Sample data only',
              showLogo: true,
            ),
            Padding(
              padding: const EdgeInsets.symmetric(
                horizontal: AppSpacing.screen,
              ),
              child: FilterChipBar(
                options: _parts,
                selectedIndex: _selected,
                onSelected: _jumpTo,
              ),
            ),
            const SizedBox(height: AppSpacing.md),
            Expanded(
              // A Column inside a scroll view keeps every part built, so the
              // chips can jump to it and examples keep their state.
              child: SingleChildScrollView(
                padding: const EdgeInsets.symmetric(
                  horizontal: AppSpacing.screen,
                ),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    SharedGallery(key: _keys[0]),
                    AuthGallery(key: _keys[1]),
                    DataCellGallery(key: _keys[2]),
                    HodGallery(key: _keys[3]),
                    TeacherGallery(key: _keys[4]),
                    DirectorGallery(key: _keys[5]),
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
