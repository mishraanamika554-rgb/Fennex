using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using RigApi.Models;

namespace RigApi.Services;

/// <summary>OpenXML se Excel (.xlsx): ek sheet, bold header row, aur saare data ki rows.</summary>
public static class ExcelExporter
{
    private const uint HeaderStyle = 1U;

    public static byte[] Build(IReadOnlyList<CustomerRig> rows, IReadOnlyList<ExportField> fields)
    {
        using var stream = new MemoryStream();

        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();

            var stylesPart = workbookPart.AddNewPart<WorkbookStylesPart>();
            stylesPart.Stylesheet = BuildStylesheet();
            stylesPart.Stylesheet.Save();

            var sheetData = new SheetData();

            // header row
            var headerRow = new Row { RowIndex = 1U };
            for (var c = 0; c < fields.Count; c++)
            {
                headerRow.Append(TextCell(CellRef(c, 1), fields[c].Header, HeaderStyle));
            }
            sheetData.Append(headerRow);

            // data rows
            for (var r = 0; r < rows.Count; r++)
            {
                var rowNumber = r + 2;
                var dataRow = new Row { RowIndex = (uint)rowNumber };

                for (var c = 0; c < fields.Count; c++)
                {
                    var field = fields[c];
                    var value = field.Value(rows[r]);
                    var reference = CellRef(c, rowNumber);

                    if (field.IsNumber && !string.IsNullOrEmpty(value))
                    {
                        dataRow.Append(NumberCell(reference, value));
                    }
                    else
                    {
                        dataRow.Append(TextCell(reference, value ?? "", 0U));
                    }
                }

                sheetData.Append(dataRow);
            }

            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            worksheetPart.Worksheet = new Worksheet(BuildColumns(fields), sheetData);
            worksheetPart.Worksheet.Save();

            var sheets = workbookPart.Workbook.AppendChild(new Sheets());
            sheets.Append(new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = 1U,
                Name = "Customers"
            });

            workbookPart.Workbook.Save();
        }

        return stream.ToArray();
    }

    private static Columns BuildColumns(IReadOnlyList<ExportField> fields)
    {
        var columns = new Columns();

        for (var i = 0; i < fields.Count; i++)
        {
            columns.Append(new Column
            {
                Min = (uint)(i + 1),
                Max = (uint)(i + 1),
                Width = Math.Max(10D, fields[i].Weight * 2D),
                CustomWidth = true
            });
        }

        return columns;
    }

    private static Stylesheet BuildStylesheet()
    {
        return new Stylesheet(
            new Fonts(
                new Font(
                    new FontSize { Val = 11D },
                    new FontName { Val = "Calibri" }),
                new Font(
                    new Bold(),
                    new FontSize { Val = 11D },
                    new Color { Rgb = "FFFFFFFF" },
                    new FontName { Val = "Calibri" }))
            { Count = 2U },
            new Fills(
                new Fill(new PatternFill { PatternType = PatternValues.None }),
                new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
                new Fill(new PatternFill(
                    new ForegroundColor { Rgb = "FF1F4E79" },
                    new BackgroundColor { Indexed = 64U })
                { PatternType = PatternValues.Solid }))
            { Count = 3U },
            new Borders(
                new Border(
                    new LeftBorder(),
                    new RightBorder(),
                    new TopBorder(),
                    new BottomBorder(),
                    new DiagonalBorder()))
            { Count = 1U },
            new CellFormats(
                new CellFormat { FontId = 0U, FillId = 0U, BorderId = 0U },
                new CellFormat { FontId = 1U, FillId = 2U, BorderId = 0U, ApplyFont = true, ApplyFill = true })
            { Count = 2U });
    }

    private static Cell TextCell(string reference, string text, uint style)
    {
        return new Cell
        {
            CellReference = reference,
            DataType = CellValues.InlineString,
            StyleIndex = style,
            InlineString = new InlineString(
                new Text(ExportFields.CleanText(text)) { Space = SpaceProcessingModeValues.Preserve })
        };
    }

    private static Cell NumberCell(string reference, string value)
    {
        return new Cell
        {
            CellReference = reference,
            DataType = CellValues.Number,
            CellValue = new CellValue(value)
        };
    }

    /// <summary>columnIndex 0 se shuru, rowNumber 1 se shuru. Jaise (0, 1) -> "A1".</summary>
    private static string CellRef(int columnIndex, int rowNumber)
    {
        var index = columnIndex + 1;
        var name = "";

        while (index > 0)
        {
            var remainder = (index - 1) % 26;
            name = (char)('A' + remainder) + name;
            index = (index - 1) / 26;
        }

        return name + rowNumber.ToString(CultureInfo.InvariantCulture);
    }
}