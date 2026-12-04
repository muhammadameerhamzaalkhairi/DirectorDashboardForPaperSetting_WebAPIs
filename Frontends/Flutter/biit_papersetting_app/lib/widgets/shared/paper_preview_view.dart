import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';
import 'package:pdfrx/pdfrx.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'circle_icon_button.dart';
import 'state_views.dart';

// Full-screen PDF preview with zoom, page number, print and download.
// - bytes == null and errorMessage == null shows the loading state.
// - errorMessage shows the failure with "Try again".
//
// Used in: teacher paper preview, Director approved paper and Data Cell
// receipt.
class PaperPreviewView extends StatefulWidget {
  const PaperPreviewView({
    super.key,
    required this.bytes,
    required this.fileName,
    required this.onBack,
    required this.onRetry,
    this.errorMessage,
    this.onPrint,
    this.onDownload,
  });

  final Uint8List? bytes;
  final String fileName;
  final VoidCallback onBack;
  final VoidCallback onRetry;
  final String? errorMessage;
  final VoidCallback? onPrint;
  final VoidCallback? onDownload;

  @override
  State<PaperPreviewView> createState() {
    return _PaperPreviewViewState();
  }
}

class _PaperPreviewViewState extends State<PaperPreviewView> {
  final PdfViewerController _controller = PdfViewerController();
  int _page = 1;
  int _pageCount = 0;

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        _toolbar(),
        Expanded(child: _body()),
      ],
    );
  }

  // ---------- Green top bar ----------
  Widget _toolbar() {
    VoidCallback? zoomIn;
    VoidCallback? zoomOut;
    if (_pageCount > 0) {
      zoomIn = () {
        _controller.zoomUp();
      };
      zoomOut = () {
        _controller.zoomDown();
      };
    }
    String pages = '';
    if (_pageCount > 0) {
      pages = 'Page $_page of $_pageCount';
    }

    return Container(
      color: AppColors.primary,
      padding: const EdgeInsets.all(AppSpacing.md),
      child: Column(
        children: [
          Row(
            children: [
              CircleIconButton(
                icon: Icons.arrow_back,
                tooltip: 'Back',
                onPressed: widget.onBack,
              ),
              const SizedBox(width: AppSpacing.md),
              Expanded(
                child: Text(
                  'Paper Preview',
                  style: AppTextStyles.screenTitle.copyWith(
                    color: AppColors.onPrimary,
                  ),
                ),
              ),
              _barButton(Icons.print_outlined, 'Print', widget.onPrint),
              _barButton(Icons.download, 'Download', widget.onDownload),
            ],
          ),
          Row(
            children: [
              _barButton(Icons.remove, 'Zoom out', zoomOut),
              _barButton(Icons.add, 'Zoom in', zoomIn),
              const Spacer(),
              Text(
                pages,
                style: AppTextStyles.bodySmall.copyWith(
                  color: AppColors.onPrimary,
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }

  Widget _barButton(IconData icon, String tooltip, VoidCallback? onPressed) {
    return IconButton(
      tooltip: tooltip,
      onPressed: onPressed,
      color: AppColors.onPrimary,
      disabledColor: AppColors.onPrimaryBorder,
      icon: Icon(icon, size: AppSizes.icon),
    );
  }

  // ---------- Loading, error or the PDF ----------
  Widget _body() {
    final String? problem = widget.errorMessage;
    if (problem != null) {
      return Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(AppSpacing.screen),
          child: ErrorState(message: problem, onRetry: widget.onRetry),
        ),
      );
    }
    final Uint8List? data = widget.bytes;
    if (data == null) {
      return const LoadingView(message: 'Preparing the paper...');
    }
    return PdfViewer.data(
      data,
      sourceName: widget.fileName,
      controller: _controller,
      params: PdfViewerParams(
        backgroundColor: AppColors.background,
        onViewerReady: (PdfDocument document, PdfViewerController controller) {
          setState(() {
            _pageCount = document.pages.length;
          });
        },
        onPageChanged: (int? pageNumber) {
          if (pageNumber != null && mounted) {
            setState(() {
              _page = pageNumber;
            });
          }
        },
        errorBannerBuilder:
            (
              BuildContext context,
              Object error,
              StackTrace? stackTrace,
              PdfDocumentRef documentRef,
            ) {
              return ErrorState(
                message: 'This PDF could not be opened.',
                onRetry: widget.onRetry,
              );
            },
      ),
    );
  }
}
