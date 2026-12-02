using ChoppBook.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ChoppBook.Api.Infrastructure;

/// <summary>
/// Hub de tempo real. O servidor envia apenas o evento "selectionChanged" com o Id da seleção;
/// cada cliente recarrega os dados pela API REST, que aplica as regras de visibilidade.
/// Assim nenhum conteúdo sensível (votos, indicações) trafega pelo hub.
/// </summary>
[Authorize]
public sealed class SelectionHub : Hub
{
    public const string Path = "/hubs/selections";
    public const string SelectionChangedEvent = "selectionChanged";
}

public sealed class SignalRSelectionNotifier(IHubContext<SelectionHub> hub, ILogger<SignalRSelectionNotifier> logger)
    : ISelectionNotifier
{
    public async Task SelectionChangedAsync(Guid selectionId, CancellationToken cancellationToken = default)
    {
        try
        {
            await hub.Clients.All.SendAsync(SelectionHub.SelectionChangedEvent, new { selectionId }, cancellationToken);
        }
        catch (Exception ex)
        {
            // A notificação é melhor esforço: a operação já foi persistida.
            logger.LogWarning(ex, "Falha ao notificar clientes sobre a seleção {SelectionId}.", selectionId);
        }
    }
}
