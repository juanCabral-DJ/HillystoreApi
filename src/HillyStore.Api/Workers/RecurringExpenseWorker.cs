using HillyStore.Application.Common;
using HillyStore.Application.Common.Interfaces;
using HillyStore.Application.Finance;

namespace HillyStore.Api.Workers;

/// <summary>Revisa al arrancar y cada hora si algún gasto fijo venció.</summary>
public class RecurringExpenseWorker(IServiceScopeFactory scopeFactory, ILogger<RecurringExpenseWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                await GenerateAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // La API se está apagando
        }
    }

    private async Task GenerateAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var created = await RecurringExpenseGenerator.GenerateDueAsync(context, StoreClock.Today, cancellationToken);
            if (created > 0)
            {
                logger.LogInformation("Gastos fijos registrados: {Count}.", created);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Un fallo aquí no debe tumbar la API; se reintenta en la próxima vuelta
            logger.LogError(ex, "No se pudieron registrar los gastos fijos.");
        }
    }
}
