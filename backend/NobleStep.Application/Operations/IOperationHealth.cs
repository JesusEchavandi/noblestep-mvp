namespace NobleStep.Application.Operations;
public sealed record OperationHealth(DateTime CheckedUtc, int ExpiredReservations, int OrderNotificationsPending,
    int OrderNotificationsExhausted, int IdentityNotificationsPending, int IdentityNotificationsExhausted,
    int PaidOrdersWaitingPreparation, DateTime? OldestNotificationUtc);
public interface IOperationHealth { Task<OperationHealth> ReadAsync(CancellationToken ct); }
