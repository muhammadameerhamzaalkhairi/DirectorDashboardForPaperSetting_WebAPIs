import 'package:material_ui/material_ui.dart';

import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/workspace_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/teacher/trash_card.dart';

// The deleted questions of a draft. The setter can restore them.
class WorkspaceTrashScreen extends StatefulWidget {
  const WorkspaceTrashScreen({
    super.key,
    required this.service,
    required this.versionId,
  });

  final WorkspaceService service;
  final int versionId;

  @override
  State<WorkspaceTrashScreen> createState() {
    return _WorkspaceTrashScreenState();
  }
}

class _WorkspaceTrashScreenState extends State<WorkspaceTrashScreen> {
  Workspace? _workspace;
  List<TrashItem> _items = [];
  String? _error;
  // The question being restored.
  int? _restoring;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _error = null;
    });
    try {
      final Workspace workspace = await widget.service.load(widget.versionId);
      final List<TrashItem> items = await widget.service.loadTrash(
        widget.versionId,
      );
      if (mounted) {
        setState(() {
          _workspace = workspace;
          _items = items;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _error = error.message;
        });
      }
    }
  }

  String _placeName(String placement) {
    if (placement == 'EXTRA') {
      return 'Extra Questions';
    }
    return 'Full Paper';
  }

  Future<void> _restore(TrashItem item) async {
    final Workspace? workspace = _workspace;
    if (workspace == null || _restoring != null) {
      return;
    }
    setState(() {
      _restoring = item.paperItemId;
    });
    try {
      await widget.service.restore(
        widget.versionId,
        item.paperItemId,
        workspace.rowVersion,
      );
      if (mounted) {
        showAppSnackBar(
          context,
          'Restored to ${_placeName(item.originalPlacement)}.',
        );
      }
    } on ApiException catch (error) {
      if (mounted) {
        showAppSnackBar(context, error.message, isError: true);
      }
    }
    if (mounted) {
      await _load();
    }
    if (mounted) {
      setState(() {
        _restoring = null;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final Workspace? workspace = _workspace;
    final List<Widget> list = [];
    final String? failure = _error;
    if (failure != null) {
      list.add(ErrorState(message: failure, onRetry: _load));
    } else if (workspace == null) {
      list.add(const LoadingView());
    } else if (_items.isEmpty) {
      list.add(
        const EmptyState(
          icon: Icons.delete_outline,
          title: 'Trash is empty',
          message: 'Deleted questions appear here.',
        ),
      );
    } else {
      for (int index = 0; index < _items.length; index++) {
        final TrashItem item = _items[index];
        VoidCallback? restore;
        if (workspace.isSetter && workspace.isEditable) {
          restore = () {
            _restore(item);
          };
        }
        list.add(
          TrashCard(
            title: '${index + 1}',
            text: item.prompt,
            deletedLabel:
                'From ${_placeName(item.originalPlacement)} · removed by '
                '${item.removedBy}',
            busy: _restoring == item.paperItemId,
            onRestore: restore,
          ),
        );
      }
    }
    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            ScreenHeader(
              title: 'Trash',
              onBack: () {
                Navigator.pop(context);
              },
            ),
            Expanded(
              child: ListView(
                padding: const EdgeInsets.all(AppSpacing.screen),
                children: list,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
