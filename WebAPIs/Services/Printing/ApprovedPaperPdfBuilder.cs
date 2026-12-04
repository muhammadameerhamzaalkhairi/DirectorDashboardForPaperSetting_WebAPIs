using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using SkiaSharp;

namespace WebAPIs.Services.Printing;

// * Content of an approved revision, read from dbo.usp_GetApprovedPrintContent
public class PrintContent
{
    public string CourseCode { get; set; } = "";
    public string CourseTitle { get; set; } = "";
    public string SessionName { get; set; } = "";
    public string ExamType { get; set; } = "";
    public string? Instructions { get; set; }
    public decimal Marks { get; set; }
    public int Minutes { get; set; }
    public List<PrintQuestion> Questions { get; set; } = new List<PrintQuestion>();
}

public class PrintQuestion
{
    public int QuestionVersionId { get; set; }
    public string Prompt { get; set; } = "";
    public List<PrintPart> Parts { get; set; } = new List<PrintPart>();

    // ? Images in display order; PartId null = images of the whole question
    public List<PrintImage> Images { get; set; } = new List<PrintImage>();
}

public class PrintPart
{
    public int PartId { get; set; }
    public int? ParentPartId { get; set; }
    public string Label { get; set; } = "";
    public string Text { get; set; } = "";

    // ? Null for a GROUP heading
    public decimal? Marks { get; set; }
}

public class PrintImage
{
    public int? PartId { get; set; }
    public byte[] Bytes { get; set; } = Array.Empty<byte>();
}

// * Lays out the approved paper as a PDF (MigraDoc / PDFsharp 6.2.4, MIT)
// ? Order: header, marks and time, instructions, then each MAIN question in its approved order:
// ? stem, question images, then parts (sub-parts indented) each followed by its own images.
public class ApprovedPaperPdfBuilder
{
    private const string FontName = "Arial";
    private static readonly object FontSetupLock = new object();
    private static bool _fontsReady;

    public byte[] Build(PrintContent content)
    {
        EnsureFonts();

        Document document = new Document();
        document.Info.Title = $"{content.CourseCode} {content.SessionName} {content.ExamType}";
        document.Info.Author = "BIIT Paper Setting";

        Style normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontName;
        normal.Font.Size = 11;
        normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(4);

        Section section = document.AddSection();
        section.PageSetup = document.DefaultPageSetup.Clone();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.TopMargin = Unit.FromCentimeter(2);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(2);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(2);
        section.PageSetup.RightMargin = Unit.FromCentimeter(2);

        // * Footer: page x of y
        Paragraph footer = section.Footers.Primary.AddParagraph();
        footer.Format.Alignment = ParagraphAlignment.Center;
        footer.Format.Font.Size = 9;
        footer.AddText("Page ");
        footer.AddPageField();
        footer.AddText(" of ");
        footer.AddNumPagesField();

        // * Header
        Paragraph title = section.AddParagraph($"{content.CourseCode}  {content.CourseTitle}");
        title.Format.Alignment = ParagraphAlignment.Center;
        title.Format.Font.Size = 15;
        title.Format.Font.Bold = true;
        Paragraph exam = section.AddParagraph($"{content.SessionName} {content.ExamType} Examination");
        exam.Format.Alignment = ParagraphAlignment.Center;
        exam.Format.Font.Size = 12;

        Table facts = section.AddTable();
        facts.AddColumn(Unit.FromCentimeter(8.5));
        facts.AddColumn(Unit.FromCentimeter(8.5));
        Row row = facts.AddRow();
        row.Cells[0].AddParagraph($"Total Marks: {FormatMarks(content.Marks)}");
        Paragraph time = row.Cells[1].AddParagraph($"Time Allowed: {content.Minutes} minutes");
        time.Format.Alignment = ParagraphAlignment.Right;
        row.Borders.Bottom.Width = Unit.FromPoint(0.75);
        section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(2);

        // * Instructions
        if (!string.IsNullOrWhiteSpace(content.Instructions))
        {
            Paragraph heading = section.AddParagraph("Instructions");
            heading.Format.Font.Bold = true;
            foreach (string line in content.Instructions.Replace("\r", "").Split('\n'))
            {
                section.AddParagraph(line);
            }

            section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(4);
        }

        // * MAIN questions in the approved order
        int number = 1;
        foreach (PrintQuestion question in content.Questions)
        {
            decimal questionMarks = question.Parts.Where(p => p.Marks != null).Sum(p => p.Marks!.Value);
            Paragraph stem = section.AddParagraph();
            stem.Format.SpaceBefore = Unit.FromPoint(8);
            stem.Format.KeepWithNext = true;
            stem.AddFormattedText($"Q{number}. ", TextFormat.Bold);
            stem.AddText(question.Prompt);
            stem.AddFormattedText($"   [{FormatMarks(questionMarks)}]", TextFormat.Bold);

            AddImages(section, question.Images.Where(i => i.PartId == null), 0.5);

            Dictionary<int, int> depth = new Dictionary<int, int>();
            // ? A question without parts is stored as one part repeating the question; print it once
            bool single = question.Parts.Count == 1 && question.Parts[0].Text.Trim() == question.Prompt.Trim();
            if (single)
            {
                AddImages(section, question.Images.Where(i => i.PartId == question.Parts[0].PartId), 0.5);
            }

            foreach (PrintPart part in single ? new List<PrintPart>() : question.Parts)
            {
                int level = part.ParentPartId != null && depth.TryGetValue(part.ParentPartId.Value, out int parentLevel) ? parentLevel + 1 : 1;
                depth[part.PartId] = level;

                Paragraph line = section.AddParagraph();
                line.Format.LeftIndent = Unit.FromCentimeter(0.75 * level);
                line.AddFormattedText($"{part.Label} ", TextFormat.Bold);
                line.AddText(part.Text);
                if (part.Marks != null)
                {
                    line.AddText($"   ({FormatMarks(part.Marks.Value)} marks)");
                }

                AddImages(section, question.Images.Where(i => i.PartId == part.PartId), 0.75 * level + 0.25);
            }

            number++;
        }

        PdfDocumentRenderer renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using MemoryStream stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    // ? Largest printed image box; smaller images keep their natural size (96 dpi) and are never enlarged
    private const double MaxImageWidthCm = 14;
    private const double MaxImageHeightCm = 10;
    private const double CmPerPixel = 2.54 / 96;

    private static void AddImages(Section section, IEnumerable<PrintImage> images, double indentCm)
    {
        foreach (PrintImage image in images)
        {
            byte[] bytes = ToEmbeddableImage(image.Bytes);
            Paragraph holder = section.AddParagraph();
            holder.Format.LeftIndent = Unit.FromCentimeter(indentCm);
            Image picture = holder.AddImage("base64:" + Convert.ToBase64String(bytes));

            // * Fit inside the box while keeping the aspect ratio
            using SKCodec? codec = SKCodec.Create(new SKMemoryStream(bytes));
            if (codec != null)
            {
                double widthCm = codec.Info.Width * CmPerPixel;
                double heightCm = codec.Info.Height * CmPerPixel;
                double maxWidth = Math.Min(MaxImageWidthCm, 17 - indentCm);
                double scale = Math.Min(1, Math.Min(maxWidth / widthCm, MaxImageHeightCm / heightCm));
                picture.LockAspectRatio = false;
                picture.Width = Unit.FromCentimeter(widthCm * scale);
                picture.Height = Unit.FromCentimeter(heightCm * scale);
            }
        }
    }

    // ? PDFsharp embeds PNG and JPEG; WebP is converted to PNG first
    private static byte[] ToEmbeddableImage(byte[] bytes)
    {
        bool isWebp = bytes.Length >= 12 && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P';
        if (!isWebp)
        {
            return bytes;
        }

        using SKBitmap bitmap = SKBitmap.Decode(bytes);
        using SKData png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static string FormatMarks(decimal marks)
    {
        return marks.ToString("0.##", CultureInfo.InvariantCulture);
    }

    // ? PDFsharp 6 needs a font source; on Windows it can read the installed fonts
    private static void EnsureFonts()
    {
        lock (FontSetupLock)
        {
            if (_fontsReady)
            {
                return;
            }

            GlobalFontSettings.UseWindowsFontsUnderWindows = true;
            _fontsReady = true;
        }
    }
}
