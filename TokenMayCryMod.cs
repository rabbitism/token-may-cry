using Everywhere.Modding.Abstractions;

namespace Rabbitism.TokenMayCry;

public sealed class TokenMayCryMod : IMod, IAsyncDisposable
{
    private TokenMayCrySession? _session;

    public async ValueTask InitializeAsync(IModContext context, CancellationToken cancellationToken)
    {
        var session = new TokenMayCrySession(context);
        _session = session;
        context.Register(session);
        await session.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        var session = Interlocked.Exchange(ref _session, null);
        if (session is not null) await session.DisposeAsync().ConfigureAwait(false);
    }
}