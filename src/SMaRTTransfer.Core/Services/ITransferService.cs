using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Core.Services;

public interface ITransferService
{
    Task<TransferResult> ExecuteTransferAsync(TransferJob job, CancellationToken cancellationToken = default);
    Task<bool> TestConnectionAsync(Guid connectionId);
}