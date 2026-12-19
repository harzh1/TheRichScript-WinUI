using System.Text.Json;

namespace TheRichScript_WinUI.Models;

internal sealed record ExpensePolicy(string AssetId, string Currency, string PerExpense, string Daily);
internal sealed record AgentGrant(string Id, string ClientName, string[] Scopes, DateTimeOffset ActivatedAt,
    DateTimeOffset ExpiresAt, ExpensePolicy? Policy, DateTimeOffset? LastUsedAt = null, bool? Registered = null);
internal sealed record AgentRequest(string Id, string Tool, string ConnectionId, JsonElement[] Preview,
    DateTimeOffset ExpiresAt, string Fingerprint);
internal sealed record AgentName(string ClientName);
internal sealed record AgentActivity(AgentName Connection, string Tool, string Event, DateTimeOffset CreatedAt, string? Amount = null);
internal sealed record ConnectOverview(string Resource, AgentGrant[] Connections, Dictionary<string, string> Permissions,
    AgentRequest[] Pending, AgentActivity[] History);
internal sealed record ConnectChanges(string Revision, string PostedRevision, int Pending, bool SupportsWait = false);
