import 'package:material_ui/material_ui.dart';

import '../../models/workspace.dart';

// The values typed into the question editor, and how they become the API's
// parts. No visuals here.

// One part, such as "(a)", possibly with sub-parts.
class PartForm {
  PartForm({this.topicId, this.difficulty, Set<int>? cloIds, this.savedKey})
    : cloIds = cloIds ?? <int>{};

  final TextEditingController text = TextEditingController();
  final TextEditingController marks = TextEditingController();
  int? topicId;
  // "Easy", "Medium" or "Hard", as the selector uses them.
  String? difficulty;
  Set<int> cloIds;
  // The key the saved question used; images are attached to it.
  final int? savedKey;
  final List<PartForm> subParts = [];

  // The marks of this part, or of its sub-parts.
  double get total {
    if (subParts.isEmpty) {
      return double.tryParse(marks.text.trim()) ?? 0;
    }
    double sum = 0;
    for (final PartForm part in subParts) {
      sum = sum + part.total;
    }
    return sum;
  }

  String snapshot() {
    return [
      text.text,
      marks.text,
      topicId,
      difficulty,
      cloIds.toList()..sort(),
      for (final PartForm part in subParts) part.snapshot(),
    ].toString();
  }

  void dispose() {
    text.dispose();
    marks.dispose();
    for (final PartForm part in subParts) {
      part.dispose();
    }
  }
}

class QuestionForm {
  QuestionForm();

  final TextEditingController text = TextEditingController();
  final TextEditingController marks = TextEditingController();
  int? topicId;
  String? difficulty;
  Set<int> cloIds = <int>{};
  final List<PartForm> parts = [];
  // True when a saved part has an image: parts then keep their saved keys
  // and cannot be added or removed.
  bool structureLocked = false;

  double get total {
    if (parts.isEmpty) {
      return double.tryParse(marks.text.trim()) ?? 0;
    }
    double sum = 0;
    for (final PartForm part in parts) {
      sum = sum + part.total;
    }
    return sum;
  }

  void dispose() {
    text.dispose();
    marks.dispose();
    for (final PartForm part in parts) {
      part.dispose();
    }
  }

  // "(a)", "(b)" for parts, "i", "ii" for sub-parts, "1", "2" below them.
  static String partLabel(int level, int index) {
    if (level == 0) {
      return '(${String.fromCharCode('a'.codeUnitAt(0) + index % 26)})';
    }
    const List<String> roman = [
      'i',
      'ii',
      'iii',
      'iv',
      'v',
      'vi',
      'vii',
      'viii',
      'ix',
      'x',
    ];
    if (level == 1 && index < roman.length) {
      return roman[index];
    }
    return '${index + 1}';
  }

  static String levelName(String apiLevel) {
    if (apiLevel == 'EASY') {
      return 'Easy';
    }
    if (apiLevel == 'HARD') {
      return 'Hard';
    }
    return 'Medium';
  }

  // Fills the form from a saved question.
  static QuestionForm from(WorkspaceItem item) {
    final QuestionForm form = QuestionForm();
    form.difficulty = levelName(item.difficulty);
    for (final CloMapping mapping in item.cloMappings) {
      if (mapping.partKey == null || item.isSimple) {
        form.cloIds.add(mapping.examCloId);
      }
    }
    if (item.isSimple) {
      final QuestionPart only = item.parts.first;
      form.text.text = item.fullText;
      form.topicId = only.topicId;
      form.marks.text = marksText(only.marks ?? 0);
    } else {
      form.text.text = item.prompt;
      form.parts.addAll(_children(item, null));
      form.topicId = _firstTopic(form.parts);
    }
    for (final QuestionAttachment file in item.attachments) {
      if (file.partKey != null && !item.isSimple) {
        form.structureLocked = true;
      }
    }
    return form;
  }

  static List<PartForm> _children(WorkspaceItem item, int? parentKey) {
    final List<PartForm> found = [];
    for (final QuestionPart part in item.parts) {
      if (part.parentKey != parentKey) {
        continue;
      }
      final Set<int> clos = <int>{};
      for (final CloMapping mapping in item.cloMappings) {
        if (mapping.partKey == part.key) {
          clos.add(mapping.examCloId);
        }
      }
      String? level;
      final String? saved = part.difficulty;
      if (saved != null) {
        level = levelName(saved);
      }
      final PartForm form = PartForm(
        topicId: part.topicId,
        difficulty: level,
        cloIds: clos,
        savedKey: part.key,
      );
      form.text.text = part.text;
      final double? marks = part.marks;
      if (marks != null) {
        form.marks.text = marksText(marks);
      }
      form.subParts.addAll(_children(item, part.key));
      found.add(form);
    }
    return found;
  }

  static int? _firstTopic(List<PartForm> parts) {
    for (final PartForm part in parts) {
      final int? topic = part.topicId ?? _firstTopic(part.subParts);
      if (topic != null) {
        return topic;
      }
    }
    return null;
  }

  // Everything typed, to notice unsaved changes.
  String snapshot() {
    return [
      text.text,
      marks.text,
      topicId,
      difficulty,
      cloIds.toList()..sort(),
      for (final PartForm part in parts) part.snapshot(),
    ].toString();
  }

  // The first thing still missing, or null when the question can be saved.
  String? problem() {
    if (text.text.trim().isEmpty) {
      return 'Write the question.';
    }
    if (difficulty == null) {
      return 'Choose the difficulty of the question.';
    }
    if (parts.isEmpty) {
      return _scoreProblem('The question', topicId, difficulty, marks.text);
    }
    return _partsProblem(parts, 0, 'Part ');
  }

  String? _partsProblem(List<PartForm> list, int level, String prefix) {
    for (int index = 0; index < list.length; index++) {
      final PartForm part = list[index];
      final String name = '$prefix${partLabel(level, index)}';
      if (part.text.text.trim().isEmpty) {
        return '$name: write its text.';
      }
      String? found;
      if (part.subParts.isEmpty) {
        found = _scoreProblem(
          name,
          part.topicId,
          part.difficulty,
          part.marks.text,
        );
      } else {
        found = _partsProblem(part.subParts, level + 1, '$name ');
      }
      if (found != null) {
        return found;
      }
    }
    return null;
  }

  String? _scoreProblem(
    String name,
    int? topic,
    String? level,
    String marksTyped,
  ) {
    if (topic == null) {
      return '$name: choose a topic.';
    }
    if (level == null) {
      return '$name: choose a difficulty.';
    }
    final String typed = marksTyped.trim();
    final double? value = double.tryParse(typed);
    final bool twoDecimals = RegExp(r'^\d+(\.\d{1,2})?$').hasMatch(typed);
    if (value == null || !twoDecimals || value <= 0 || value > 1000) {
      return '$name: enter marks above 0, with at most two decimals.';
    }
    return null;
  }

  // The request body. Call only when problem() is null.
  Map<String, dynamic> request(String rowVersion, String placement) {
    final List<Map<String, dynamic>> saved = [];
    final List<Map<String, dynamic>> mappings = [];
    final String prompt = text.text.trim();
    if (parts.isEmpty) {
      saved.add({
        'key': 1,
        'kind': 'ITEM',
        'label': 'Q',
        'text': prompt,
        'topicId': topicId,
        'marks': double.parse(marks.text.trim()),
        'difficulty': difficulty?.toUpperCase(),
      });
    } else {
      _addParts(parts, 0, null, saved, mappings);
    }
    for (final int id in cloIds) {
      mappings.add({'partKey': null, 'examCloId': id});
    }
    return {
      'expectedRowVersion': rowVersion,
      'prompt': prompt,
      'difficulty': difficulty?.toUpperCase(),
      'placement': placement,
      'parts': saved,
      'cloMappings': mappings,
    };
  }

  // Keys follow the order of the parts, so a parent is always smaller.
  void _addParts(
    List<PartForm> list,
    int level,
    int? parentKey,
    List<Map<String, dynamic>> saved,
    List<Map<String, dynamic>> mappings,
  ) {
    for (int index = 0; index < list.length; index++) {
      final PartForm part = list[index];
      int key = saved.length + 1;
      final int? old = part.savedKey;
      if (structureLocked && old != null) {
        key = old;
      }
      final Map<String, dynamic> json = {
        'key': key,
        'parentKey': parentKey,
        'kind': 'GROUP',
        'label': partLabel(level, index),
        'text': part.text.text.trim(),
      };
      saved.add(json);
      if (part.subParts.isEmpty) {
        json['kind'] = 'ITEM';
        json['topicId'] = part.topicId;
        json['marks'] = double.parse(part.marks.text.trim());
        json['difficulty'] = part.difficulty?.toUpperCase();
        for (final int id in part.cloIds) {
          mappings.add({'partKey': key, 'examCloId': id});
        }
      } else {
        _addParts(part.subParts, level + 1, key, saved, mappings);
      }
    }
  }
}
