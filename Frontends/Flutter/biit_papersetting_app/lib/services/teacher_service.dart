import '../models/coverage.dart';
import '../models/exam_planning.dart';
import 'api_client.dart';

// The teacher's work on one course exam: CLOs and topic coverage.
class TeacherService {
  TeacherService({required this.client});

  final ApiClient client;

  // The course's CLOs with this teacher's proposal.
  Future<ExamPlanning> loadClos(int examId) async {
    return _readClos(
      await client.get('/api/teacher/course-exams/$examId/clos'),
    );
  }

  // Adds a CLO to the course outline and answers with the new list.
  Future<ExamPlanning> addClo(int examId, String code, String statement) async {
    return _readClos(
      await client.post(
        '/api/teacher/course-exams/$examId/clos',
        body: {'cloCode': code, 'cloStatement': statement},
      ),
    );
  }

  // Rewords a CLO. The server refuses wording an HOD has already confirmed.
  Future<void> updateClo(int cloId, String code, String statement) async {
    await client.put('/api/teacher/clos/$cloId', {
      'cloCode': code,
      'cloStatement': statement,
    });
  }

  // Replaces this teacher's proposal for the exam.
  Future<void> proposeClos(int examId, Set<int> cloIds) async {
    await client.put('/api/teacher/course-exams/$examId/clo-proposal', {
      'cloIds': cloIds.toList(),
    });
  }

  // The outline and the coverage of the teacher's own sections.
  Future<TeacherCoverage> loadCoverage(int examId) async {
    return TeacherCoverage.fromJson(
      await client.get('/api/teacher/course-exams/$examId/coverage'),
    );
  }

  // Submits one section. Topics left out count as not started.
  Future<void> submitCoverage(
    int examId,
    int teachingAssignmentId,
    Map<int, String> statuses,
  ) async {
    final List<Map<String, dynamic>> topics = [];
    for (final MapEntry<int, String> entry in statuses.entries) {
      topics.add({'topicId': entry.key, 'status': entry.value});
    }
    await client.put(
      '/api/teacher/course-exams/$examId/coverage/$teachingAssignmentId',
      {'topics': topics, 'submit': true},
    );
  }

  // Every section's coverage, for the course details.
  Future<CoverageMatrix> loadMatrix(int examId) async {
    return CoverageMatrix.fromJson(
      await client.get('/api/course-exams/$examId/coverage'),
    );
  }

  // The teacher's answer has the same exam and CLO fields as the HOD's, but
  // no setter choices.
  ExamPlanning _readClos(Map<String, dynamic> json) {
    json['setterChoices'] = <dynamic>[];
    return ExamPlanning.fromJson(json);
  }
}
