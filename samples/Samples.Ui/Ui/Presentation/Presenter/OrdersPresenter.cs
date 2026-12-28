using Anarchy.Toolkit.Runtime.Web.Ui.Presentation.Model;
using Anarchy.Toolkit.Runtime.Web.Ui.Presentation.Service;
using Anarchy.Toolkit.Samples.Ui.Core.Entity;
using Anarchy.Toolkit.Samples.Ui.Core.Service;

namespace Anarchy.Toolkit.Samples.Ui.Ui.Presentation.Presenter;

/// <summary>
/// State of the orders page: loading, client-side filtering and pagination, and cancellation.
/// </summary>
public sealed class OrdersPresenter(IOrdersApiClient ordersApiClient, NotificationService notifications)
{
    public const string AllStatuses = "All";

    private IReadOnlyCollection<Order> _orders = [];
    private int _loadGeneration;

    public PaginationState Pagination { get; } = new();
    public IReadOnlyCollection<Order> PageOrders { get; private set; } = [];
    public IReadOnlyCollection<string> StatusOptions { get; private set; } = [AllStatuses];

    public bool IsLoading { get; private set; }
    public string SearchText { get; set; } = string.Empty;
    public string SelectedStatus { get; set; } = AllStatuses;

    /// <summary>The order awaiting confirmation; priority orders need the typed confirmation.</summary>
    public Order? PendingCancellation { get; private set; }

    public bool IsConfirmationOpen => PendingCancellation is { IsPriority: false };
    public bool IsTypedConfirmationOpen => PendingCancellation is { IsPriority: true };

    public Task LoadAsync() => LoadAsync(cancellationToken: null);

    public async Task LoadAsync(CancellationToken? cancellationToken)
    {
        var generation = ++_loadGeneration;
        IsLoading = true;

        try
        {
            var orders = await ordersApiClient.GetOrdersAsync(cancellationToken ?? CancellationToken.None);
            if (generation != _loadGeneration || cancellationToken?.IsCancellationRequested == true)
            {
                return;
            }

            _orders = orders;
            StatusOptions = [AllStatuses, .. orders.Select(x => x.Status).Distinct().Order()];
            ApplyFilters();
        }
        catch (OperationCanceledException) when (cancellationToken?.IsCancellationRequested == true)
        {
            // Leaving the view cancels its pending requests without a notification.
        }
        catch (Exception ex)
        {
            if (generation == _loadGeneration && cancellationToken?.IsCancellationRequested != true)
            {
                notifications.Error(ex);
            }
        }
        finally
        {
            if (generation == _loadGeneration)
            {
                IsLoading = false;
            }
        }
    }

    public void ApplyFilters()
    {
        Pagination.Reset();
        Refresh();
    }

    /// <summary>Recomputes the visible page; call after any pagination change.</summary>
    public void Refresh()
    {
        var filtered = _orders
            .Where(x => SelectedStatus == AllStatuses || x.Status == SelectedStatus)
            .Where(x => string.IsNullOrWhiteSpace(SearchText)
                        || x.Id.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                        || x.Customer.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        PageOrders = Pagination.Paginate(filtered);
    }

    public void RequestCancellation(Order order) => PendingCancellation = order;

    public void CloseCancellation() => PendingCancellation = null;

    public Task ConfirmCancellationAsync() => ConfirmCancellationAsync(cancellationToken: null);

    public async Task ConfirmCancellationAsync(CancellationToken? cancellationToken)
    {
        if (PendingCancellation is not { } order)
        {
            return;
        }

        PendingCancellation = null;

        try
        {
            var token = cancellationToken ?? CancellationToken.None;
            await ordersApiClient.CancelOrderAsync(order.Id, token);
            if (token.IsCancellationRequested)
            {
                return;
            }

            notifications.Success($"Order {order.Id} cancelled.");
            await LoadAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken?.IsCancellationRequested == true)
        {
            // Leaving the view cancels its pending requests without a notification.
        }
        catch (Exception ex)
        {
            // A refused cancellation (e.g. a shipped order) shows the API's problem details under "More details".
            notifications.Error(ex);
        }
    }
}
