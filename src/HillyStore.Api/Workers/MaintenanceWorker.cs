using HillyStore.Application.Common;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Finance;
using HillyStore.Application.Orders;

namespace HillyStore.Api.Workers;

/// <summary>Tareas que corren al arrancar y cada hora.</summary>
public class MaintenanceWorker(IServiceScopeFactory scopeFactory, ILogger<MaintenanceWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                await RunAsync("Gastos fijos registrados", (db, token) => RecurringExpenseGenerator.GenerateDueAsync(db, StoreClock.Today, token), stoppingToken);
                await RunAsync("Pedidos web antiguos borrados", (db, token) => WebOrderCleanup.DeleteOldAsync(db, DateTime.UtcNow, token), stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // La API se está apagando
        }
    }

    private async Task RunAsync(string description, Func<IAppDbContext, CancellationToken, Task<int>> task, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var count = await task(scope.ServiceProvider.GetRequiredService<IAppDbContext>(), cancellationToken);
            if (count > 0)
            {
                logger.LogInformation("{Task}: {Count}.", description, count);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Un fallo aquí no debe tumbar la API; se reintenta en la próxima vuelta
            logger.LogError(ex, "Falló la tarea '{Task}'.", description);
        }
    }
}
