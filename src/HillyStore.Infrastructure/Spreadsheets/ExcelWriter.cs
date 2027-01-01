using ClosedXML.Excel;
using HillyStore.Application.Common.Interfaces;

namespace HillyStore.Infrastructure.Spreadsheets;

public class ExcelWriter : ISpreadsheetWriter
{
    // Ancho fijo por tipo: calcularlo por contenido exige fuentes instaladas, que el contenedor no tiene
    private const double TextWidth = 26;
    private const double ValueWidth = 15;

    public byte[] Write(IEnumerable<SheetData> sheets)
    {
        using var workbook = new XLWorkbook();
        foreach (var data in sheets)
        {
            var sheet = workbook.Worksheets.Add(data.Name);
            for (var column = 0; column < data.Headers.Count; column++)
            {
                sheet.Cell(1, column + 1).Value = data.Headers[column];
                var isText = data.Rows.Any(r => r[column] is string);
                sheet.Column(column + 1).Width = isText ? TextWidth : ValueWidth;
            }

            for (var row = 0; row < data.Rows.Count; row++)
            {
                for (var column = 0; column < data.Headers.Count; column++)
                {
                    SetValue(sheet.Cell(row + 2, column + 1), data.Rows[row][column]);
                }
            }

            sheet.Row(1).Style.Font.Bold = true;
            sheet.SheetView.FreezeRows(1);
            if (data.Rows.Count > 0)
            {
                sheet.Range(1, 1, data.Rows.Count + 1, data.Headers.Count).SetAutoFilter();
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void SetValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                break;
            case string text:
                cell.Value = text; // se guarda como texto: un nombre que empiece por "=" no se ejecuta
                break;
            case int number:
                cell.Value = number;
                break;
            case decimal amount:
                cell.Value = amount;
                cell.Style.NumberFormat.Format = "#,##0.00";
                break;
            case DateOnly day:
                cell.Value = day.ToDateTime(TimeOnly.MinValue);
                cell.Style.NumberFormat.Format = "dd/mm/yyyy";
                break;
            default:
                throw new ArgumentException($"Tipo no admitido en la hoja: {value.GetType().Name}.", nameof(value));
        }
    }
}
