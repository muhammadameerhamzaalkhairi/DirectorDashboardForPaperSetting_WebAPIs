import 'dart:typed_data';

import '../models/workspace.dart';
import 'api_client.dart';
import 'api_exception.dart';

// The paper workspace: the draft, its questions, order, Trash and images.
// Every change sends the row version last seen and answers with the new one.
class WorkspaceService {
  WorkspaceService({required this.client});

  // The server's limit for one question image.
  static const int maxImageBytes = 5 * 1024 * 1024;

  final ApiClient client;

  // The newest draft version of a paper, or null before drafting started.
  Future<int?> latestVersionId(int paperId) async {
    try {
      final List<dynamic> versions = await client.getList(
        '/api/papers/$paperId/versions',
      );
      if (versions.isEmpty) {
        return null;
      }
      final Map<String, dynamic> first = versions.first as Map<String, dynamic>;
      return first['paperVersionId'] as int;
    } on ApiException catch (error) {
      if (error.statusCode == 404) {
        return null;
      }
      rethrow;
    }
  }

  // Locks the common topics and creates the first draft (setter only).
  Future<int> startDrafting(int paperId) async {
    final Map<String, dynamic> json = await client.post(
      '/api/teacher/papers/$paperId/drafts',
      body: {},
    );
    return json['paperVersionId'] as int;
  }

  Future<Workspace> load(int versionId) async {
    return Workspace.fromJson(
      await client.get('/api/paper-versions/$versionId/workspace'),
    );
  }

  // Adds a question (paperItemId null) or saves a new revision of one.
  // Answers with the saved item's id and the new row version.
  Future<DraftChange> saveQuestion(
    int versionId,
    int? paperItemId,
    Map<String, dynamic> body,
  ) async {
    if (paperItemId == null) {
      return DraftChange.fromJson(
        await client.post(
          '/api/paper-versions/$versionId/questions',
          body: body,
        ),
      );
    }
    return DraftChange.fromJson(
      await client.put(
        '/api/paper-versions/$versionId/questions/$paperItemId',
        body,
      ),
    );
  }

  // Gives the next Full Paper position to a teacher (assignmentId null), or
  // changes who writes an open one. Answers with the assignment's id.
  Future<int> assign(
    int versionId,
    int? assignmentId,
    int teacherUserId,
    String rowVersion,
  ) async {
    final String path = '/api/paper-versions/$versionId/question-assignments';
    final Map<String, dynamic> body = {
      'expectedRowVersion': rowVersion,
      'teacherUserId': teacherUserId,
    };
    Map<String, dynamic> json;
    if (assignmentId == null) {
      json = await client.post(path, body: body);
    } else {
      json = await client.put('$path/$assignmentId', body);
    }
    return json['questionAssignmentId'] as int;
  }

  // Removes an assigned position that has not been written.
  Future<void> cancelAssignment(
    int versionId,
    int assignmentId,
    String rowVersion,
  ) async {
    final String token = Uri.encodeQueryComponent(rowVersion);
    await client.delete(
      '/api/paper-versions/$versionId/question-assignments/$assignmentId'
      '?expectedRowVersion=$token',
    );
  }

  // Moves a question between "MAIN" and "EXTRA".
  Future<void> move(
    int versionId,
    int paperItemId,
    String placement,
    String rowVersion,
  ) async {
    await client.put(
      '/api/paper-versions/$versionId/items/$paperItemId/placement',
      {'expectedRowVersion': rowVersion, 'placement': placement},
    );
  }

  // The new order of one tab; every item of that tab must be listed.
  Future<void> reorder(
    int versionId,
    String placement,
    List<int> paperItemIds,
    String rowVersion,
  ) async {
    await client.put('/api/paper-versions/$versionId/order', {
      'expectedRowVersion': rowVersion,
      'placement': placement,
      'paperItemIds': paperItemIds,
    });
  }

  Future<void> trash(int versionId, int paperItemId, String rowVersion) async {
    await client.post(
      '/api/paper-versions/$versionId/items/$paperItemId/trash',
      body: {'expectedRowVersion': rowVersion},
    );
  }

  Future<void> restore(
    int versionId,
    int paperItemId,
    String rowVersion,
  ) async {
    await client.post(
      '/api/paper-versions/$versionId/items/$paperItemId/restore',
      body: {'expectedRowVersion': rowVersion},
    );
  }

  Future<List<TrashItem>> loadTrash(int versionId) async {
    final List<TrashItem> items = [];
    for (final dynamic item in await client.getList(
      '/api/paper-versions/$versionId/trash',
    )) {
      items.add(TrashItem.fromJson(item as Map<String, dynamic>));
    }
    return items;
  }

  Future<DraftChange> addImage(
    int versionId,
    int paperItemId,
    String fileName,
    Uint8List bytes,
    String rowVersion,
  ) async {
    return DraftChange.fromJson(
      await client.upload(
        '/api/paper-versions/$versionId/items/$paperItemId/attachments',
        fileName,
        bytes,
        fields: {'expectedRowVersion': rowVersion},
      ),
    );
  }

  Future<DraftChange> removeImage(
    int versionId,
    int attachmentId,
    String rowVersion,
  ) async {
    final String token = Uri.encodeQueryComponent(rowVersion);
    return DraftChange.fromJson(
      await client.delete(
        '/api/paper-versions/$versionId/attachments/$attachmentId'
        '?expectedRowVersion=$token',
      ),
    );
  }

  Future<Uint8List> imageBytes(String url) async {
    return client.getBytes(url);
  }
}

// The answer to a draft change.
class DraftChange {
  DraftChange({required this.rowVersion, this.paperItemId});

  final String rowVersion;
  final int? paperItemId;

  factory DraftChange.fromJson(Map<String, dynamic> json) {
    return DraftChange(
      rowVersion: json['rowVersion'] as String,
      paperItemId: json['paperItemId'] as int?,
    );
  }
}
