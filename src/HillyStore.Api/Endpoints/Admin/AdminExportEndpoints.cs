using HillyStore.Application.Common;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.DTOs;
using HillyStore.Application.Exports;
using HillyStore.Application.Finance;
using Microsoft.AspNetCore.Mvc;

namespace HillyStore.Api.Endpoints.Admin;

public static class AdminExportEndpoints
{
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static RouteGroupBuilder MapAdminExportEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/exports/excel", DownloadExcel)
            .WithTags("Admin - Salud Financiera")
            .WithName("DownloadExcel")
            .WithSummary("Libro de Excel con ventas, cobros, gastos, deudas e inventario")
            .Produces(StatusCodes.Status200OK, contentType: ExcelType);
        return group;
    }

    private static async Task<IResult> DownloadExcel(
        [AsParameters] FinancePeriodParams request,
        [FromServices] IAppDbContext context,
        [FromServices] ISpreadsheetWriter writer,
        CancellationToken cancellationToken)
    {
        var period = FinancePeriod.Resolve(request, StoreClock.Today);
        var sheets = await StoreExport.BuildAsync(context, period, cancellationToken);
        return TypedResults.File(writer.Write(sheets), ExcelType, $"hillystore_{period.From:yyyy-MM-dd}_{period.To:yyyy-MM-dd}.xlsx");
    }
}
