using Beacon.Core.Abstractions;
using Beacon.Core.Models;
using Beacon.Core.Services;

namespace Beacon.Connections;

/// <summary>claude 连接：本机会话目录探测（零网络零凭据）。Endpoint 可填自定义会话目录，可空取默认 ~/.claude/projects。</summary>
public sealed class ClaudeConnectionProvider : IConnectionProvider
{
    public string ConnectionType => "claude";

    public Task<ConnectionTestResult> TestAsync(ConnectionConfig connection, ConnectionContext context, CancellationToken cancellationToken)
        => Task.FromResult(Directory.Exists(ClaudeUsageProvider.ResolveDir(connection))
            ? ConnectionTestResult.Ok()
            : new ConnectionTestResult(ConnectionHealthState.Degraded, UiStrings.Get("conn.err.claude.test_no_session_dir")));
}
