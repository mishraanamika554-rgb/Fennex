using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using RigApi.Models;

namespace RigApi.Services;

/// <summary>OpenXML se Word (.docx): title, generated time aur saare data ki table.</summary>
public static class WordExporter
{
    private const int PageWidth = 16838;   // A4 landscape, twips
    private const int Margin = 720;
    private const int UsableWidth = PageWidth - (Margin * 2);

    public static byte[] Build(IReadOnlyList<CustomerRig> rows, IReadOnlyList<ExportField> fields)
    {
        using var stream = new MemoryStream();

        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var mainPart = document.AddMainDocumentPart();
            var body = new Body();
            mainPart.Document = new Document(body);

            var generated = DateTime.UtcNow.AddMinutes(330).ToString("dd-MM-yyyy HH:mm:ss", CultureInfo.InvariantCulture);

            body.Append(CreateParagraph("Customer Rig Report", true, 36, true));
            body.Append(CreateParagraph("Generated: " + generated + " IST   |   Records: " + rows.Count, false, 20, true));
            body.Append(BuildTable(rows, fields));
            body.Append(new Paragraph());

            body.Append(new SectionProperties(
                new PageSize { Width = 16838U, Height = 11906U, Orient = PageOrientationValues.Landscape },
                new PageMargin { Top = 720, Right = 720U, Bottom = 720, Left = 720U, Header = 720U, Footer = 720U, Gutter = 0U }));

            mainPart.Document.Save();
        }

        return stream.ToArray();
    }

    private static Table BuildTable(IReadOnlyList<CustomerRig> rows, IReadOnlyList<ExportField> fields)
    {
        // Jyada columns ho to font chhota, taaki page par fit ho.
        var fontSize = fields.Count > 10 ? "14" : fields.Count > 7 ? "16" : "18";

        // Har column ki width uske Weight ke hisaab se.
        var totalWeight = fields.Sum(f => f.Weight);
        var widths = fields.Select(f => Math.Max(300, UsableWidth * f.Weight / totalWeight)).ToList();
        var tableWidth = widths.Sum();

        var table = new Table();

        table.Append(new TableProperties(
            new TableWidth { Width = tableWidth.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
            new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 4U, Space = 0U, Color = "808080" },
                new LeftBorder { Val = BorderValues.Single, Size = 4U, Space = 0U, Color = "808080" },
                new BottomBorder { Val = BorderValues.Single, Size = 4U, Space = 0U, Color = "808080" },
                new RightBorder { Val = BorderValues.Single, Size = 4U, Space = 0U, Color = "808080" },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4U, Space = 0U, Color = "808080" },
                new InsideVerticalBorder { Val = BorderValues.Single, Size = 4U, Space = 0U, Color = "808080" }),
            new TableLayout { Type = TableLayoutValues.Fixed }));

        var grid = new TableGrid();
        foreach (var width in widths)
        {
            grid.Append(new GridColumn { Width = width.ToString(CultureInfo.InvariantCulture) });
        }
        table.Append(grid);

        var headerRow = new TableRow(new TableRowProperties(new TableHeader()));
        for (var i = 0; i < fields.Count; i++)
        {
            headerRow.Append(CreateCell(fields[i].Header, widths[i], true, fontSize));
        }
        table.Append(headerRow);

        foreach (var row in rows)
        {
            var tableRow = new TableRow();
            for (var i = 0; i < fields.Count; i++)
            {
                tableRow.Append(CreateCell(fields[i].Value(row) ?? "", widths[i], false, fontSize));
            }
            table.Append(tableRow);
        }

        return table;
    }

    private static TableCell CreateCell(string text, int width, bool isHeader, string fontSize)
    {
        var cellProperties = new TableCellProperties(
            new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = width.ToString(CultureInfo.InvariantCulture) });

        if (isHeader)
        {
            cellProperties.Append(new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = "1F4E79" });
        }

        cellProperties.Append(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center });

        var runProperties = new RunProperties();
        if (isHeader)
        {
            runProperties.Append(new Bold());
            runProperties.Append(new Color { Val = "FFFFFF" });
        }
        runProperties.Append(new FontSize { Val = fontSize });

        var paragraph = new Paragraph(
            new ParagraphProperties(new SpacingBetweenLines { Before = "40", After = "40" }),
            new Run(runProperties, new Text(ExportFields.CleanText(text)) { Space = SpaceProcessingModeValues.Preserve }));

        return new TableCell(cellProperties, paragraph);
    }

    private static Paragraph CreateParagraph(string text, bool bold, int fontSize, bool centered)
    {
        var runProperties = new RunProperties();
        if (bold)
        {
            runProperties.Append(new Bold());
        }
        runProperties.Append(new FontSize { Val = fontSize.ToString(CultureInfo.InvariantCulture) });

        var paragraphProperties = new ParagraphProperties(new SpacingBetweenLines { After = "120" });
        if (centered)
        {
            paragraphProperties.Append(new Justification { Val = JustificationValues.Center });
        }

        return new Paragraph(
            paragraphProperties,
            new Run(runProperties, new Text(ExportFields.CleanText(text)) { Space = SpaceProcessingModeValues.Preserve }));
    }
}