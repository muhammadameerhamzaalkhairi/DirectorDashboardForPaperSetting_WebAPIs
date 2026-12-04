import '../models/course_exam.dart';
import '../models/exam_planning.dart';
import 'api_client.dart';

// Course exams and the HOD's planning: setters and CLOs.
class PlanningService {
  PlanningService({required this.client});

  final ApiClient client;

  // The exams of the current session that the active role may see. For an HOD
  // these are the courses of that role's department.
  Future<List<CourseExam>> listExams() async {
    final List<dynamic> items = await client.getList(
      '/api/planning/course-exams',
    );
    final List<CourseExam> exams = [];
    for (final dynamic item in items) {
      exams.add(CourseExam.fromJson(item as Map<String, dynamic>));
    }
    return exams;
  }

  Future<ExamPlanning> load(int examId) async {
    return ExamPlanning.fromJson(
      await client.get('/api/hod/course-exams/$examId/planning'),
    );
  }

  Future<ExamPlanning> assignSetter(int examId, int teacherUserId) async {
    return ExamPlanning.fromJson(
      await client.put('/api/hod/course-exams/$examId/setter', {
        'teacherUserId': teacherUserId,
      }),
    );
  }

  // Confirms exactly these CLOs for the exam.
  Future<ExamPlanning> confirmClos(int examId, Set<int> cloIds) async {
    return ExamPlanning.fromJson(
      await client.put('/api/hod/course-exams/$examId/clos', {
        'cloIds': cloIds.toList(),
      }),
    );
  }

  // Plans an exam the academic workbook did not contain, usually the Final.
  Future<void> planExam(
    int offeringId,
    String examType,
    num totalMarks,
    int durationMinutes,
  ) async {
    await client.post(
      '/api/hod/offerings/$offeringId/course-exams',
      body: {
        'examType': examType,
        'requiredMarks': totalMarks,
        'durationMinutes': durationMinutes,
      },
    );
  }
}
