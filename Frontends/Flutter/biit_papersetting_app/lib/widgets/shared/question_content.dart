import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'status_badge.dart';

// One part of a question, such as "a)" with its marks and CLO.
class QuestionPartText {
  const QuestionPartText(this.label, this.text, {this.detail});

  final String label;
  final String text;
  // For example "[3] • CLO-1".
  final String? detail;
}

// Color of a difficulty pill.
StatusTone difficultyTone(String difficulty) {
  final String value = difficulty.toLowerCase();
  if (value == 'easy') {
    return StatusTone.success;
  } else if (value == 'hard') {
    return StatusTone.error;
  }
  return StatusTone.warning;
}

// The read-only body of a question: text, parts, marks and CLO pill,
// difficulty pill and an optional similarity note.
//
// Used in: teacher question cards and Director / HOD review cards.
class QuestionContent extends StatelessWidget {
  const QuestionContent({
    super.key,
    required this.text,
    this.parts = const [],
    this.marksLabel,
    this.difficulty,
    this.similarityNote,
    this.onSimilarity,
  });

  final String text;
  final List<QuestionPartText> parts;
  // For example "10 marks • CLO-2, CLO-3".
  final String? marksLabel;
  final String? difficulty;
  // For example "Similar with Spring 2026 · Final Exam · Q2".
  final String? similarityNote;
  // Opens the matching archived paper.
  final VoidCallback? onSimilarity;

  // The same question with a similarity note under it.
  QuestionContent withSimilarity(String note, VoidCallback onTap) {
    return QuestionContent(
      text: text,
      parts: parts,
      marksLabel: marksLabel,
      difficulty: difficulty,
      similarityNote: note,
      onSimilarity: onTap,
    );
  }

  // The same parts and pills without the main question text.
  QuestionContent withoutText() {
    return QuestionContent(
      text: '',
      parts: parts,
      marksLabel: marksLabel,
      difficulty: difficulty,
      similarityNote: similarityNote,
      onSimilarity: onSimilarity,
    );
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [];
    if (text.isNotEmpty) {
      column.add(Text(text, style: AppTextStyles.body));
    }

    for (final QuestionPartText part in parts) {
      final List<Widget> row = [
        SizedBox(
          width: AppSpacing.xxl,
          child: Text(
            part.label,
            style: AppTextStyles.label.copyWith(color: AppColors.primary),
          ),
        ),
        Expanded(child: Text(part.text, style: AppTextStyles.bodySmall)),
      ];
      final String? detail = part.detail;
      if (detail != null) {
        row.add(const SizedBox(width: AppSpacing.xs));
        row.add(Text(detail, style: AppTextStyles.caption));
      }
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: row),
      );
    }

    // ---------- Pills ----------
    final List<Widget> pills = [];
    final String? marks = marksLabel;
    if (marks != null) {
      pills.add(
        StatusBadge(label: marks, tone: StatusTone.success, large: true),
      );
    }
    final String? level = difficulty;
    if (level != null) {
      if (pills.isNotEmpty) {
        pills.add(const SizedBox(width: AppSpacing.xs));
      }
      pills.add(
        StatusBadge(label: level, tone: difficultyTone(level), large: true),
      );
    }
    if (pills.isNotEmpty) {
      column.add(const SizedBox(height: AppSpacing.md));
      // Scrolls sideways if many CLO codes make the pill long.
      column.add(
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Row(children: pills),
        ),
      );
    }

    final String? note = similarityNote;
    if (note != null) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(
        InkWell(
          onTap: onSimilarity,
          child: Row(
            children: [
              const Icon(
                Icons.info_outline,
                size: AppSizes.iconSmall,
                color: AppColors.infoText,
              ),
              const SizedBox(width: AppSpacing.xxs),
              Expanded(
                child: Text(
                  note,
                  style: AppTextStyles.caption.copyWith(
                    color: AppColors.infoText,
                    fontWeight: FontWeight.w700,
                  ),
                ),
              ),
            ],
          ),
        ),
      );
    }

    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: column,
    );
  }
}
