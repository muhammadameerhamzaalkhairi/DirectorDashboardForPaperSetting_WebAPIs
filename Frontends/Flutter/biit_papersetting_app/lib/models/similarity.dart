// One check of a draft against approved past papers.

// The score against one past paper.
class SimilaritySource {
  SimilaritySource({
    required this.sourceVersionId,
    required this.sessionName,
    required this.examType,
    required this.percent,
  });

  final int sourceVersionId;
  final String sessionName;
  final String examType;
  final double percent;

  factory SimilaritySource.fromJson(Map<String, dynamic> json) {
    return SimilaritySource(
      sourceVersionId: json['sourceVersionId'] as int,
      sessionName: json['sessionName'] as String,
      examType: json['examType'] as String,
      percent: (json['similarityPercent'] as num).toDouble(),
    );
  }
}

// One current question that matches one past question.
class QuestionMatch {
  QuestionMatch({
    required this.currentItemId,
    required this.currentNumber,
    required this.sourceVersionId,
    required this.sourceSessionName,
    required this.sourceExamType,
    required this.sourceNumber,
    required this.sourceQuestion,
    required this.percent,
    required this.summary,
  });

  final int currentItemId;
  final int currentNumber;
  final int sourceVersionId;
  final String sourceSessionName;
  final String sourceExamType;
  final int sourceNumber;
  final String sourceQuestion;
  final double percent;
  // For example "Q3 is 78% similar to Q5 from Fall 2025 Mid."
  final String summary;

  // The sentence of the report. The paper shows its questions by position,
  // so the caller gives the number the setter sees.
  String sentence(int number, bool exact) {
    final String from =
        'Q$sourceNumber from $sourceSessionName $sourceExamType';
    if (exact) {
      return 'Q$number is an exact match of $from.';
    }
    final String score = percent.toStringAsFixed(percent % 1 == 0 ? 0 : 1);
    return 'Q$number is $score% similar to $from.';
  }

  // The note under a workspace question.
  String get note {
    return 'Similar with $sourceSessionName · $sourceExamType · '
        'Q$sourceNumber';
  }

  factory QuestionMatch.fromJson(Map<String, dynamic> json) {
    return QuestionMatch(
      currentItemId: json['currentItemId'] as int,
      currentNumber: json['currentQuestionNumber'] as int,
      sourceVersionId: json['sourceVersionId'] as int,
      sourceSessionName: json['sourceSessionName'] as String,
      sourceExamType: json['sourceExamType'] as String,
      sourceNumber: json['sourceQuestionNumber'] as int,
      sourceQuestion: json['sourceQuestion'] as String,
      percent: (json['similarityPercent'] as num).toDouble(),
      summary: json['summary'] as String,
    );
  }
}

class SimilarityReport {
  SimilarityReport({
    required this.runId,
    required this.mode,
    required this.status,
    required this.sources,
    required this.matches,
  });

  final int runId;
  // "EXACT" or "SEMANTIC".
  final String mode;
  // "PENDING", "COMPLETED" or "FAILED".
  final String status;
  final List<SimilaritySource> sources;
  final List<QuestionMatch> matches;

  factory SimilarityReport.fromJson(Map<String, dynamic> json) {
    final List<SimilaritySource> sources = [];
    for (final dynamic source in json['sources'] as List<dynamic>) {
      sources.add(SimilaritySource.fromJson(source as Map<String, dynamic>));
    }
    final List<QuestionMatch> matches = [];
    for (final dynamic match in json['matches'] as List<dynamic>) {
      matches.add(QuestionMatch.fromJson(match as Map<String, dynamic>));
    }
    return SimilarityReport(
      runId: json['runId'] as int,
      mode: json['mode'] as String,
      status: json['status'] as String,
      sources: sources,
      matches: matches,
    );
  }
}
