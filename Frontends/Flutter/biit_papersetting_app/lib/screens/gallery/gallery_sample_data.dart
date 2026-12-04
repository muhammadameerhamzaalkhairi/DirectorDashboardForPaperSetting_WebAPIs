import 'dart:convert';
import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/clo_multi_select.dart';
import '../../widgets/shared/question_content.dart';

// Made-up data for the widget gallery. Nothing here comes from the database
// and nothing is sent to the server.

const String sampleTeacher = 'Ayesha Khan';
const String sampleLongName = 'Professor Muhammad Abdullah Zafar-ul-Hassan';

const List<CloOption> sampleClos = [
  CloOption(1, 'CLO-1', 'Explain the main object oriented concepts.'),
  CloOption(2, 'CLO-2', 'Apply inheritance and polymorphism in a program.'),
  CloOption(3, 'CLO-3', 'Design classes for a small real world problem.'),
];

const List<DropdownOption<int>> sampleTeachers = [
  DropdownOption<int>(1, sampleTeacher),
  DropdownOption<int>(2, 'Bilal Ahmed'),
  DropdownOption<int>(3, sampleLongName),
];

const List<DropdownOption<int>> sampleTopics = [
  DropdownOption<int>(1, 'Polymorphism'),
  DropdownOption<int>(2, 'Encapsulation'),
];

const QuestionContent sampleQuestion = QuestionContent(
  text: 'Explain polymorphism with a suitable real world example.',
  parts: [
    QuestionPartText(
      'a)',
      'Define method overloading and method overriding.',
      detail: '[4] • CLO-1',
    ),
    QuestionPartText(
      'b)',
      'Write a short program that shows overriding.',
      detail: '[6] • CLO-2',
    ),
  ],
  marksLabel: '10 marks • CLO-1, CLO-2',
  difficulty: 'Medium',
  similarityNote: 'Similar with Spring 2026 · Final Exam · Q2',
);

// Shows a message for buttons that will do real work in a later step.
void saySample(BuildContext context, String action) {
  showAppSnackBar(context, 'Sample only: $action');
}

// Pretends to save and succeeds after a short wait.
Future<String?> fakeSuccess() async {
  await Future<void>.delayed(const Duration(milliseconds: 800));
  return null;
}

// Pretends to save and fails, to show the error message inside a window.
Future<String?> fakeFailure() async {
  await Future<void>.delayed(const Duration(milliseconds: 800));
  return 'Sample error: the server could not be reached. Try again.';
}

// Builds a one page PDF in memory so the preview can be shown without the API.
Uint8List samplePdf() {
  const String page =
      'BT /F1 18 Tf 40 340 Td (BIIT sample paper) Tj ET\n'
      'BT /F1 12 Tf 40 310 Td (Q1. Explain polymorphism.) Tj ET';
  final List<String> objects = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] /Contents 4 0 R '
        '/Resources << /Font << /F1 5 0 R >> >> >>',
    '<< /Length ${page.length} >>\nstream\n$page\nendstream',
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
  ];
  String pdf = '%PDF-1.4\n';
  final List<int> offsets = [];
  for (int index = 0; index < objects.length; index++) {
    offsets.add(pdf.length);
    pdf = '$pdf${index + 1} 0 obj\n${objects[index]}\nendobj\n';
  }
  // The cross reference table tells the reader where each object starts.
  final int tableStart = pdf.length;
  pdf = '${pdf}xref\n0 6\n0000000000 65535 f \n';
  for (final int offset in offsets) {
    pdf = '$pdf${offset.toString().padLeft(10, '0')} 00000 n \n';
  }
  pdf = '${pdf}trailer\n<< /Size 6 /Root 1 0 R >>\n';
  pdf = '${pdf}startxref\n$tableStart\n%%EOF';
  return Uint8List.fromList(ascii.encode(pdf));
}
