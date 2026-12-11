using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace NPlusOne.Tests;

public sealed class QueryCountingInterceptor : DbCommandInterceptor
{
    private int _commandCount;
    public int CommandCount => _commandCount;
    public void Reset() => _commandCount = 0;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _commandCount);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}

