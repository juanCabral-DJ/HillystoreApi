namespace HillyStore.Application.Common.Interfaces;

/// <param name="Rows">Valores string, int, decimal, DateOnly o null.</param>
public record SheetData(string Name, IReadOnlyList<string> Headers, IReadOnlyList<object?[]> Rows);

public interface ISpreadsheetWriter
{
    byte[] Write(IEnumerable<SheetData> sheets);
}
