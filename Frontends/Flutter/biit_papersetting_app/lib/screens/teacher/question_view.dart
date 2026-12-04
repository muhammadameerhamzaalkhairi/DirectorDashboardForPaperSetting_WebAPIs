import 'dart:typed_data';

import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/workspace_service.dart';
import '../../widgets/shared/question_content.dart';
import '../../widgets/teacher/question_images.dart';
import 'question_form.dart';

// Turns a saved question into what the cards show.

// The claimed CLO codes of a question (partKey null: of any of its parts).
String _codes(WorkspaceItem item, {int? partKey}) {
  final List<String> codes = [];
  for (final CloMapping mapping in item.cloMappings) {
    if (partKey != null && mapping.partKey != partKey) {
      continue;
    }
    if (!codes.contains(mapping.code)) {
      codes.add(mapping.code);
    }
  }
  codes.sort();
  return codes.join(', ');
}

QuestionContent questionContent(WorkspaceItem item) {
  final List<QuestionPartText> parts = [];
  if (!item.isSimple) {
    for (final QuestionPart part in item.parts) {
      String? detail;
      final double? marks = part.marks;
      if (marks != null) {
        detail = '[${marksText(marks)}]';
        final String codes = _codes(item, partKey: part.key);
        if (codes.isNotEmpty) {
          detail = '$detail • $codes';
        }
      }
      parts.add(QuestionPartText(part.label, part.text, detail: detail));
    }
  }
  String marksLabel = '${marksText(item.marks)} marks';
  final String codes = _codes(item);
  if (codes.isNotEmpty) {
    marksLabel = '$marksLabel • $codes';
  }
  return QuestionContent(
    text: item.fullText,
    parts: parts,
    marksLabel: marksLabel,
    difficulty: QuestionForm.levelName(item.difficulty),
  );
}

// Downloaded question images, kept while a screen is open.
class ImageStore {
  ImageStore(this.service);

  final WorkspaceService service;
  final Map<String, Uint8List> _bytes = {};

  Uint8List? of(String url) {
    return _bytes[url];
  }

  // Downloads what is missing. True when something new arrived.
  Future<bool> load(List<QuestionAttachment> files) async {
    bool added = false;
    for (final QuestionAttachment file in files) {
      if (_bytes.containsKey(file.url)) {
        continue;
      }
      try {
        _bytes[file.url] = await service.imageBytes(file.url);
        added = true;
      } on ApiException {
        // The card keeps its placeholder; opening it again retries.
      }
    }
    return added;
  }

  // Null when the question has no images.
  QuestionImages? view(WorkspaceItem item) {
    if (item.attachments.isEmpty) {
      return null;
    }
    final List<QuestionImage> images = [];
    for (final QuestionAttachment file in item.attachments) {
      images.add(QuestionImage(file.fileName, of(file.url)));
    }
    return QuestionImages(images: images);
  }
}
