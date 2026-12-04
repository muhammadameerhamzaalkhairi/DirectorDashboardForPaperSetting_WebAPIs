import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/bottom_sheet_frame.dart';
import '../shared/comment_widgets.dart';
import '../shared/section_card.dart';
import '../shared/segment_tabs.dart';
import '../shared/state_views.dart';

// One past paper that shares questions with the current paper.
class SimilarityMatch {
  const SimilarityMatch({
    required this.paperLabel,
    required this.percent,
    required this.questions,
    this.courseCode,
    this.details = const [],
  });

  // For example "Spring 2026 · Final Exam".
  final String paperLabel;
  final int percent;
  // For example "Current questions: Q2, Q4".
  final String questions;
  final String? courseCode;
  // One sentence per matched question.
  final List<String> details;
}

// The similarity report.
// - calculating shows the spinner.
// - an empty matches list shows "No matches".
//
// Used in: teacher paper workspace and Director review.
class SimilaritySheet extends StatelessWidget {
  const SimilaritySheet({
    super.key,
    required this.teachersLine,
    required this.matches,
    this.calculating = false,
    this.errorMessage,
    this.onOpenMatch,
    this.teacherDetails = const [],
    this.modeIndex = 0,
    this.onMode,
  });

  // For example "3 teachers".
  final String teachersLine;
  final List<SimilarityMatch> matches;
  final bool calculating;
  final String? errorMessage;
  // Receives the index of the tapped match.
  final ValueChanged<int>? onOpenMatch;
  // "Name: sections", shown when "Teachers & Sections" is opened.
  final List<String> teacherDetails;
  // 0 compares exact questions, 1 similar wording and meaning.
  final int modeIndex;
  // Null hides the switch.
  final ValueChanged<int>? onMode;

  Widget _teachers() {
    final List<Widget> lines = [];
    for (final String line in teacherDetails) {
      lines.add(
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpacing.xxs),
          child: Text(line, style: AppTextStyles.bodySmall),
        ),
      );
    }
    return SectionCard(
      outline: AppColors.border,
      shadow: false,
      padding: EdgeInsets.zero,
      child: ExpansionTile(
        shape: const Border(),
        title: Text(
          'Teachers & Sections',
          style: AppTextStyles.button.copyWith(color: AppColors.primary),
        ),
        subtitle: Text(teachersLine, style: AppTextStyles.caption),
        childrenPadding: const EdgeInsets.all(AppSpacing.md),
        expandedCrossAxisAlignment: CrossAxisAlignment.start,
        children: lines,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> children = [];
    final ValueChanged<int>? switchMode = onMode;
    if (switchMode != null) {
      children.add(
        FilledToggle(
          labels: const ['Exact', 'Similar wording'],
          selectedIndex: modeIndex,
          onSelected: switchMode,
        ),
      );
      children.add(const SizedBox(height: AppSpacing.md));
    }
    final String? problem = errorMessage;
    if (calculating) {
      children.add(const LoadingView(message: 'Calculating similarity...'));
    } else if (problem != null) {
      children.add(AppBanner(message: problem, tone: BannerTone.error));
    } else {
      children.add(_teachers());
      children.add(const SizedBox(height: AppSpacing.lg));
      children.add(
        const Text('Matches with Past Papers', style: AppTextStyles.cardTitle),
      );
      children.add(const SizedBox(height: AppSpacing.md));
      if (matches.isEmpty) {
        children.add(
          const EmptyState(
            title: 'No matches',
            message: 'No questions match an archived paper.',
            icon: Icons.verified_outlined,
          ),
        );
      }
      for (int index = 0; index < matches.length; index++) {
        children.add(_card(index));
      }
      children.add(const SizedBox(height: AppSpacing.xs));
      String compared = 'using exact matched questions';
      if (modeIndex == 1) {
        compared = 'comparing wording and meaning';
      }
      children.add(
        InfoNote(
          text:
              'Each percentage is calculated separately against one past paper, '
              '$compared—not marks.',
        ),
      );
    }
    return BottomSheetFrame(
      title: 'Paper Similarity Report',
      children: children,
    );
  }

  Widget _card(int index) {
    final SimilarityMatch match = matches[index];
    final List<Widget> top = [];
    final String? code = match.courseCode;
    if (code != null) {
      top.add(Text(code, style: AppTextStyles.label));
    }
    final List<Widget> lines = [];
    for (final String line in match.details) {
      lines.add(const SizedBox(height: AppSpacing.xs));
      lines.add(Text(line, style: AppTextStyles.bodySmall));
    }
    VoidCallback? tap;
    final ValueChanged<int>? open = onOpenMatch;
    if (open != null) {
      tap = () {
        open(index);
      };
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(
        outline: AppColors.border,
        shadow: false,
        padding: const EdgeInsets.all(AppSpacing.md),
        child: InkWell(
          onTap: tap,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              ...top,
              Row(
                children: [
                  Expanded(
                    child: Text(match.paperLabel, style: AppTextStyles.button),
                  ),
                  Text(
                    '${match.percent}%',
                    style: AppTextStyles.sectionTitle.copyWith(
                      color: AppColors.primary,
                    ),
                  ),
                ],
              ),
              const SizedBox(height: AppSpacing.xs),
              LinearProgressIndicator(
                value: match.percent / 100,
                backgroundColor: AppColors.background,
                borderRadius: BorderRadius.circular(AppRadius.pill),
              ),
              const SizedBox(height: AppSpacing.xs),
              Text(match.questions, style: AppTextStyles.caption),
              ...lines,
            ],
          ),
        ),
      ),
    );
  }
}
