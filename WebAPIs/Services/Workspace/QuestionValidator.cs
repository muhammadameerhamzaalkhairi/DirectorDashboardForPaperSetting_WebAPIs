using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Models.Workspace;

namespace WebAPIs.Services.Workspace;

// * Question rules shared by the workspace editor and archive Paste
// ? The same rules the procedures enforce, checked first so mistakes return readable messages
// ? instead of a procedure error or a CHECK-constraint failure.
public class QuestionValidator
{
    private readonly BiitDbContext _db;

    public QuestionValidator(BiitDbContext db)
    {
        _db = db;
    }

    // * Problems with one question's parts and CLO mappings for this course exam (empty = valid)
    public async Task<List<string>> ValidateAsync(int courseExamId, IReadOnlyList<QuestionPartRequest> partList, IReadOnlyList<CloMappingRequest> mappingList)
    {
        List<string> problems = new List<string>();
        if (partList.Count == 0)
        {
            problems.Add("Add at least one part.");
            return problems;
        }

        Dictionary<int, QuestionPartRequest> parts = new Dictionary<int, QuestionPartRequest>();
        foreach (QuestionPartRequest part in partList)
        {
            if (!parts.TryAdd(part.Key, part))
            {
                problems.Add($"Part key {part.Key} is used more than once.");
            }
        }

        // ORIGINAL LINQ (kept for reference)
        // HashSet<int> commonTopics = (await _db.ExamCommonTopics.AsNoTracking()
        //     .Where(t => t.CourseExamId == courseExamId)
        //     .Select(t => t.TopicId)
        //     .ToListAsync()).ToHashSet();
        HashSet<int> commonTopics = (await _db.Database
            .SqlQuery<int>($@"
                SELECT topic_id AS Value
                FROM dbo.EXAM_COMMON_TOPIC
                WHERE course_exam_id = {courseExamId}")
            .ToListAsync()).ToHashSet();

        foreach (QuestionPartRequest part in partList)
        {
            string name = $"Part '{part.Label}'";
            if (part.ParentKey != null)
            {
                // ? A parent must be a GROUP listed before the child (smaller key)
                if (!parts.TryGetValue(part.ParentKey.Value, out QuestionPartRequest? parent) || parent.Kind != "GROUP" || part.ParentKey >= part.Key)
                {
                    problems.Add($"{name}: its parent must be a GROUP with a smaller key.");
                }
            }

            if (part.Kind == "GROUP")
            {
                if (part.Marks != null || part.TopicId != null || part.Difficulty != null)
                {
                    problems.Add($"{name}: a GROUP holds sub-parts; put marks, topic and difficulty on its ITEM parts.");
                }

                if (!partList.Any(child => child.ParentKey == part.Key))
                {
                    problems.Add($"{name}: a GROUP needs at least one sub-part.");
                }
            }
            else
            {
                // ! Marks belong to scored ITEM parts
                if (part.Marks == null || part.Marks <= 0 || part.Marks > 1000 || decimal.Round(part.Marks.Value, 2) != part.Marks)
                {
                    problems.Add($"{name}: marks must be greater than 0 with at most two decimals.");
                }

                if (part.Difficulty == null)
                {
                    problems.Add($"{name}: choose EASY, MEDIUM or HARD.");
                }

                if (part.TopicId == null || !commonTopics.Contains(part.TopicId.Value))
                {
                    problems.Add($"{name}: choose one of this exam's common topics.");
                }
            }
        }

        if (!partList.Any(p => p.Kind == "ITEM"))
        {
            problems.Add("Add at least one ITEM part that carries marks.");
        }

        // ORIGINAL LINQ (kept for reference)
        // HashSet<int> examClos = (await _db.ExamClos.AsNoTracking()
        //     .Where(e => e.CourseExamId == courseExamId)
        //     .Select(e => e.ExamCloId)
        //     .ToListAsync()).ToHashSet();
        HashSet<int> examClos = (await _db.Database
            .SqlQuery<int>($@"
                SELECT exam_clo_id AS Value
                FROM dbo.EXAM_CLO
                WHERE course_exam_id = {courseExamId}")
            .ToListAsync()).ToHashSet();
        HashSet<string> seenMappings = new HashSet<string>();
        foreach (CloMappingRequest mapping in mappingList)
        {
            if (!examClos.Contains(mapping.ExamCloId))
            {
                problems.Add($"CLO mapping {mapping.ExamCloId} is not one of this exam's confirmed CLOs.");
            }

            if (mapping.PartKey != null && !parts.ContainsKey(mapping.PartKey.Value))
            {
                problems.Add($"CLO mapping refers to part key {mapping.PartKey}, which does not exist.");
            }

            if (!seenMappings.Add($"{mapping.PartKey}:{mapping.ExamCloId}"))
            {
                problems.Add("The same CLO is mapped twice to the same part.");
            }
        }

        return problems.Distinct().ToList();
    }

    // * Procedure JSON for parts: {k, parent_k, kind, label, body, topic, marks, difficulty}
    public static object ToProcedureParts(IEnumerable<QuestionPartRequest> parts)
    {
        return parts.Select(p => new
        {
            k = p.Key,
            parent_k = p.ParentKey,
            kind = p.Kind,
            label = p.Label.Trim(),
            body = p.Text,
            topic = p.Kind == "ITEM" ? p.TopicId : null,
            marks = p.Kind == "ITEM" ? p.Marks : null,
            difficulty = p.Kind == "ITEM" ? p.Difficulty : null
        }).ToList();
    }

    // * Procedure JSON for mappings: {k, exam_clo_id}
    public static object ToProcedureMappings(IEnumerable<CloMappingRequest> mappings)
    {
        return mappings.Select(m => new { k = m.PartKey, exam_clo_id = m.ExamCloId }).ToList();
    }
}
